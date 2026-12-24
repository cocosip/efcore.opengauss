using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore
{
    /// <summary>
    /// Provider extension for high-throughput inserts through Connector's public binary COPY API.
    /// </summary>
    public static class OpenGaussBulkCopyExtensions
    {
        /// <summary>Copies entities into their mapped table using Connector binary COPY.</summary>
        public static long BulkCopy<TEntity>(
            this DbContext context,
            IEnumerable<TEntity> entities,
            CancellationToken cancellationToken = default)
            where TEntity : class
            => BulkCopyAsync(context, entities, cancellationToken).GetAwaiter().GetResult();

        /// <summary>Asynchronously copies entities into their mapped table using Connector binary COPY.</summary>
        public static async Task<long> BulkCopyAsync<TEntity>(
            this DbContext context,
            IEnumerable<TEntity> entities,
            CancellationToken cancellationToken = default)
            where TEntity : class
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(entities);

            var entityType = context.Model.FindEntityType(typeof(TEntity))
                ?? throw new InvalidOperationException(
                    $"Entity type '{typeof(TEntity).FullName}' is not part of this DbContext model.");
            var tableName = entityType.GetTableName()
                ?? throw new InvalidOperationException(
                    $"Entity type '{typeof(TEntity).FullName}' is not mapped to a table.");
            var schema = entityType.GetSchema();
            var columns = entityType.GetProperties()
                .Where(property => property.GetColumnName() is not null
                    && !property.IsShadowProperty()
                    && property.PropertyInfo is not null
                    && property.ValueGenerated != ValueGenerated.OnAdd
                    && property.ValueGenerated != ValueGenerated.OnAddOrUpdate)
                .Select(property => new
                {
                    Property = property,
                    Column = property.GetColumnName()!,
                    Mapping = property.GetRelationalTypeMapping()
                })
                .GroupBy(item => item.Column, StringComparer.Ordinal)
                .Select(group => group.First())
                .ToArray();
            if (columns.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Entity type '{typeof(TEntity).FullName}' has no insertable scalar columns for bulk copy.");
            }

            var helper = context.GetService<ISqlGenerationHelper>();
            var columnList = string.Join(", ", columns.Select(column => helper.DelimitIdentifier(column.Column)));
            var copyCommand = $"COPY {helper.DelimitIdentifier(tableName, schema)} ({columnList}) FROM STDIN BINARY";
            var dbConnection = context.Database.GetDbConnection();
            if (dbConnection is not OpenGaussConnection connection)
            {
                throw new InvalidOperationException(
                    $"Bulk copy requires an {nameof(OpenGaussConnection)} connection.");
            }

            var wasOpen = connection.State == ConnectionState.Open;
            if (!wasOpen)
            {
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            }

            try
            {
                await using var importer = await connection
                    .BeginBinaryImportAsync(copyCommand, cancellationToken).ConfigureAwait(false);
                foreach (var entity in entities)
                {
                    await importer.StartRowAsync(cancellationToken).ConfigureAwait(false);
                    foreach (var column in columns)
                    {
                        var value = column.Property.PropertyInfo!.GetValue(entity);
                        if (value is null)
                        {
                            await importer.WriteNullAsync(cancellationToken).ConfigureAwait(false);
                            continue;
                        }

                        var providerValue = column.Mapping.Converter?.ConvertToProvider(value) ?? value;
                        await importer.WriteAsync<object?>(
                            providerValue,
                            column.Mapping.StoreType,
                            cancellationToken).ConfigureAwait(false);
                    }
                }

                var count = await importer.CompleteAsync(cancellationToken).ConfigureAwait(false);
                return checked((long)count);
            }
            finally
            {
                if (!wasOpen)
                {
                    await connection.CloseAsync().ConfigureAwait(false);
                }
            }
        }
    }
}
