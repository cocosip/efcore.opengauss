using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;
using OpenGauss.EntityFrameworkCore.Internal;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    internal sealed class OpenGaussDatabaseCreator : RelationalDatabaseCreator
    {
        internal const string HasTablesSql = """
            SELECT EXISTS (
                SELECT 1
                FROM pg_class AS c
                JOIN pg_namespace AS n ON n.oid = c.relnamespace
                WHERE c.relkind IN ('r', 'p')
                  AND n.nspname = ANY(current_schemas(false))
            )
            """;

        private const string DefaultDatabase = "postgres";
        private readonly IRawSqlCommandBuilder _rawSqlCommandBuilder;

        public OpenGaussDatabaseCreator(
            RelationalDatabaseCreatorDependencies dependencies,
            IRawSqlCommandBuilder rawSqlCommandBuilder)
            : base(dependencies)
        {
            _rawSqlCommandBuilder = rawSqlCommandBuilder;
        }

        public override bool Exists()
            => Dependencies.ExecutionStrategy.Execute(
                this,
                static creator => creator.ExistsCore());

        public override Task<bool> ExistsAsync(CancellationToken cancellationToken = default)
            => Dependencies.ExecutionStrategy.ExecuteAsync(
                this,
                static async (creator, ct) => await creator.ExistsCoreAsync(ct).ConfigureAwait(false),
                cancellationToken);

        private bool ExistsCore()
        {
            var connection = Dependencies.Connection;
            var opened = false;
            try
            {
                opened = connection.Open(errorsExpected: true);
                return true;
            }
            catch (Exception exception) when (IsDatabaseDoesNotExist(exception))
            {
                return false;
            }
            finally
            {
                if (opened)
                {
                    connection.Close();
                }
            }
        }

        private async Task<bool> ExistsCoreAsync(CancellationToken cancellationToken)
        {
            var connection = Dependencies.Connection;
            var opened = false;
            try
            {
                opened = await connection.OpenAsync(cancellationToken, errorsExpected: true).ConfigureAwait(false);
                return true;
            }
            catch (Exception exception) when (IsDatabaseDoesNotExist(exception))
            {
                return false;
            }
            finally
            {
                if (opened)
                {
                    await connection.CloseAsync().ConfigureAwait(false);
                }
            }
        }

        public override void Create()
            => CreateDatabaseAsync(async: false, CancellationToken.None).GetAwaiter().GetResult();

        public override Task CreateAsync(CancellationToken cancellationToken = default)
            => CreateDatabaseAsync(async: true, cancellationToken);

        private async Task CreateDatabaseAsync(bool async, CancellationToken cancellationToken)
        {
            var connectionString = GetValidatedConnectionString();
            var builder = new OpenGaussConnectionStringBuilder(connectionString);
            var database = builder.Database;
            if (string.IsNullOrWhiteSpace(database))
            {
                throw new InvalidOperationException("The connection string does not specify a database to create.");
            }

            var owner = builder.Username;
            if (string.IsNullOrWhiteSpace(owner))
            {
                throw new InvalidOperationException("The connection string does not specify a database owner.");
            }

            var mode = Dependencies.CurrentContext.Context.GetService<IDbContextOptions>()
                .FindExtension<OpenGaussOptionsExtension>()?.CompatibilityMode ?? OpenGaussCompatibilityMode.PG;
            await using var adminConnection = CreateAdminConnection(database);
            if (async)
            {
                await adminConnection.OpenAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                adminConnection.Open();
            }

            var quote = adminConnection.CompatibilityMode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            var databaseId = quote + database.Replace(quote, quote + quote, StringComparison.Ordinal) + quote;
            var ownerId = quote + owner.Replace(quote, quote + quote, StringComparison.Ordinal) + quote;
            await using var command = adminConnection.CreateCommand();
            command.CommandText = $"CREATE DATABASE {databaseId} OWNER {ownerId} DBCOMPATIBILITY '{mode}'";
            command.CommandTimeout = Dependencies.Connection.CommandTimeout ?? 0;
            if (async)
            {
                await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                command.ExecuteNonQuery();
            }
        }

        public override void CreateTables()
        {
            EnsureModelSchemasAsync(async: false, CancellationToken.None).GetAwaiter().GetResult();
            base.CreateTables();
        }

        public override Task CreateTablesAsync(CancellationToken cancellationToken = default)
            => CreateTablesAsync(async: true, cancellationToken);

        private async Task CreateTablesAsync(bool async, CancellationToken cancellationToken)
        {
            await EnsureModelSchemasAsync(async, cancellationToken).ConfigureAwait(false);
            if (async)
            {
                await base.CreateTablesAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                base.CreateTables();
            }
        }

        private async Task EnsureModelSchemasAsync(bool async, CancellationToken cancellationToken)
        {
            var schemas = Dependencies.CurrentContext.Context.Model.GetEntityTypes()
                .Select(entityType => entityType.GetSchema())
                .Where(schema => !string.IsNullOrWhiteSpace(schema))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (schemas.Length == 0)
            {
                return;
            }

            var connection = Dependencies.Connection;
            var wasOpen = connection.DbConnection.State == ConnectionState.Open;
            if (!wasOpen)
            {
                if (async)
                {
                    await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    connection.Open();
                }
            }

            try
            {
                var quote = connection.DbConnection is OpenGaussConnection { CompatibilityMode: OpenGaussCompatibilityMode.B }
                    ? "`"
                    : "\"";
                await using var command = connection.DbConnection.CreateCommand();
                foreach (var schema in schemas)
                {
                    var literal = schema!.Replace("'", "''", StringComparison.Ordinal);
                    command.CommandText = $"SELECT EXISTS (SELECT 1 FROM pg_namespace WHERE nspname = '{literal}')";
                    var exists = async
                        ? (bool)(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!
                        : (bool)command.ExecuteScalar()!;
                    if (exists)
                    {
                        continue;
                    }

                    var identifier = schema.Replace(quote, quote + quote, StringComparison.Ordinal);
                    command.CommandText = $"CREATE SCHEMA {quote}{identifier}{quote}";
                    if (async)
                    {
                        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                    }
                    else
                    {
                        command.ExecuteNonQuery();
                    }
                }
            }
            finally
            {
                if (!wasOpen)
                {
                    await connection.CloseAsync().ConfigureAwait(false);
                }
            }
        }

        public override bool HasTables()
            => Dependencies.ExecutionStrategy.Execute(
                this,
                static creator => (bool)creator.CreateHasTablesCommand()
                    .ExecuteScalar(creator.CreateRelationalCommandParameters())!);

        public override Task<bool> HasTablesAsync(CancellationToken cancellationToken = default)
            => Dependencies.ExecutionStrategy.ExecuteAsync(
                this,
                static async (creator, ct) => (bool)(await creator.CreateHasTablesCommand()
                    .ExecuteScalarAsync(creator.CreateRelationalCommandParameters(), cancellationToken: ct)
                    .ConfigureAwait(false))!,
                cancellationToken);

        private IRelationalCommand CreateHasTablesCommand()
            => _rawSqlCommandBuilder.Build(HasTablesSql);

        private RelationalCommandParameterObject CreateRelationalCommandParameters()
            => new(
                Dependencies.Connection,
                null,
                null,
                Dependencies.CurrentContext.Context,
                Dependencies.CommandLogger,
                CommandSource.Migrations);

        public override void Delete()
        {
            var connection = Dependencies.Connection;
            var database = connection.DbConnection.Database;
            if (string.IsNullOrWhiteSpace(database))
            {
                throw new InvalidOperationException("The connection string does not specify a database to delete.");
            }

            ClearTargetPool(connection);
            using var adminConnection = CreateAdminConnection(database);
            adminConnection.Open();
            using var command = adminConnection.CreateCommand();
            command.CommandText = $"DROP DATABASE {DelimitDatabase(adminConnection, database)}";
            command.CommandTimeout = connection.CommandTimeout ?? 0;
            command.ExecuteNonQuery();
        }

        public override async Task DeleteAsync(CancellationToken cancellationToken = default)
        {
            var connection = Dependencies.Connection;
            var database = connection.DbConnection.Database;
            if (string.IsNullOrWhiteSpace(database))
            {
                throw new InvalidOperationException("The connection string does not specify a database to delete.");
            }

            ClearTargetPool(connection);
            await using var adminConnection = CreateAdminConnection(database);
            await adminConnection.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using var command = adminConnection.CreateCommand();
            command.CommandText = $"DROP DATABASE {DelimitDatabase(adminConnection, database)}";
            command.CommandTimeout = connection.CommandTimeout ?? 0;
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        private OpenGaussConnection CreateAdminConnection(string database)
        {
            var builder = new OpenGaussConnectionStringBuilder(GetValidatedConnectionString())
            {
                Multiplexing = false,
                // The maintenance database (for example postgres) can have a different
                // compatibility mode than the database being dropped on the same server.
                // Let the Connector resolve the maintenance session mode, then quote the
                // target name for that session below.
                CompatibilityMode = OpenGaussCompatibilityMode.Auto,
                Database = string.Equals(database, DefaultDatabase, StringComparison.OrdinalIgnoreCase)
                    ? "template1"
                    : DefaultDatabase
            };
            return new OpenGaussConnection(builder.ConnectionString);
        }

        private static string DelimitDatabase(OpenGaussConnection adminConnection, string database)
        {
            var quote = adminConnection.CompatibilityMode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            return quote + database.Replace(quote, quote + quote, StringComparison.Ordinal) + quote;
        }

        private static void ClearTargetPool(IRelationalConnection connection)
        {
            if (connection.DbConnection is OpenGaussConnection openGaussConnection)
            {
                OpenGaussConnection.ClearPool(openGaussConnection);
            }
        }

        private string GetValidatedConnectionString()
        {
            var connectionString = Dependencies.Connection.ConnectionString;
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("The openGauss connection string cannot be empty.");
            }

            return connectionString;
        }

        private static bool IsDatabaseDoesNotExist(Exception exception)
            => exception is PostgresException { SqlState: "3D000" }
                || exception is OpenGaussException { SqlState: "3D000" }
                || exception.InnerException is not null && IsDatabaseDoesNotExist(exception.InnerException);
    }
}
