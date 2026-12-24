using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Update
{
    internal sealed class OpenGaussModificationCommandBatch : AffectedCountModificationCommandBatch
    {
        private readonly OpenGaussCompatibilityMode _compatibilityMode;

        public OpenGaussModificationCommandBatch(
            ModificationCommandBatchFactoryDependencies dependencies,
            int maxBatchSize,
            OpenGaussCompatibilityMode compatibilityMode)
            : base(dependencies, maxBatchSize)
        {
            _compatibilityMode = compatibilityMode;
        }

        protected override void Consume(RelationalDataReader reader)
        {
            if (_compatibilityMode != OpenGaussCompatibilityMode.B
                || !ModificationCommands.Any(command => command.StoreStoredProcedure is not null))
            {
                base.Consume(reader);
                return;
            }

            var commandIndex = 0;
            try
            {
                bool? hasResultSet = null;
                var hasOutputParameters = false;
                while (commandIndex < ResultSetMappings.Count)
                {
                    var resultSetMapping = ResultSetMappings[commandIndex];
                    if (resultSetMapping.HasFlag(ResultSetMapping.HasResultRow))
                    {
                        if (hasResultSet == false)
                        {
                            throw new InvalidOperationException(RelationalStrings.MissingResultSetWhenSaving);
                        }

                        commandIndex = (resultSetMapping.HasFlag(ResultSetMapping.ResultSetWithRowsAffectedOnly)
                            ? ConsumeResultSetWithRowsAffectedOnly(commandIndex, reader)
                            : ConsumeResultSet(commandIndex, reader)) + 1;
                        hasResultSet = reader.DbDataReader.NextResult();
                    }
                    else
                    {
                        commandIndex++;
                    }

                    if (resultSetMapping.HasFlag(ResultSetMapping.HasOutputParameters))
                    {
                        hasOutputParameters = true;
                    }
                }

                if (hasResultSet == true)
                {
                    Dependencies.UpdateLogger.UnexpectedTrailingResultSetWhenSaving();
                }

                reader.Close();
                if (!hasOutputParameters)
                {
                    return;
                }

                ConvertBOutputParameters(reader.DbCommand.Parameters);
                var parameterCounter = 0;
                commandIndex = 0;
                while (commandIndex < ResultSetMappings.Count)
                {
                    var command = ModificationCommands[commandIndex];
                    if (ResultSetMappings[commandIndex].HasFlag(ResultSetMapping.HasOutputParameters))
                    {
                        DbParameter? rowsAffectedParameter;
                        if (command.RowsAffectedColumn is IStoreStoredProcedureParameter storedProcedureParameter)
                        {
                            rowsAffectedParameter = reader.DbCommand.Parameters[parameterCounter + storedProcedureParameter.Position];
                        }
                        else
                        {
                            rowsAffectedParameter = command.StoreStoredProcedure!.ReturnValue is not null
                                ? reader.DbCommand.Parameters[parameterCounter++]
                                : null;
                        }

                        if (rowsAffectedParameter is not null)
                        {
                            if (rowsAffectedParameter.Value is not int rowsAffected)
                            {
                                throw new InvalidOperationException(
                                    RelationalStrings.StoredProcedureRowsAffectedNotPopulated(
                                        command.StoreStoredProcedure!.SchemaQualifiedName));
                            }

                            if (rowsAffected != 1)
                            {
                                ThrowAggregateUpdateConcurrencyException(reader, commandIndex + 1, 1, 0);
                            }
                        }

                        command.PropagateOutputParameters(reader.DbCommand.Parameters, parameterCounter);
                    }

                    commandIndex++;
                    parameterCounter += ParameterCount(command);
                }
            }
            catch (Exception exception) when (exception is not DbUpdateException and not OperationCanceledException)
            {
                throw new DbUpdateException(
                    RelationalStrings.UpdateStoreException,
                    exception,
                    ModificationCommands[commandIndex < ModificationCommands.Count ? commandIndex : ModificationCommands.Count - 1].Entries);
            }
        }

        protected override async Task ConsumeAsync(
            RelationalDataReader reader,
            CancellationToken cancellationToken = default)
        {
            if (_compatibilityMode != OpenGaussCompatibilityMode.B
                || !ModificationCommands.Any(command => command.StoreStoredProcedure is not null))
            {
                await base.ConsumeAsync(reader, cancellationToken).ConfigureAwait(false);
                return;
            }

            var commandIndex = 0;
            try
            {
                bool? hasResultSet = null;
                var hasOutputParameters = false;
                while (commandIndex < ResultSetMappings.Count)
                {
                    var resultSetMapping = ResultSetMappings[commandIndex];
                    if (resultSetMapping.HasFlag(ResultSetMapping.HasResultRow))
                    {
                        if (hasResultSet == false)
                        {
                            throw new InvalidOperationException(RelationalStrings.MissingResultSetWhenSaving);
                        }

                        commandIndex = (resultSetMapping.HasFlag(ResultSetMapping.ResultSetWithRowsAffectedOnly)
                            ? await ConsumeResultSetWithRowsAffectedOnlyAsync(commandIndex, reader, cancellationToken).ConfigureAwait(false)
                            : await ConsumeResultSetAsync(commandIndex, reader, cancellationToken).ConfigureAwait(false)) + 1;
                        hasResultSet = await reader.DbDataReader.NextResultAsync(cancellationToken).ConfigureAwait(false);
                    }
                    else
                    {
                        commandIndex++;
                    }

                    if (resultSetMapping.HasFlag(ResultSetMapping.HasOutputParameters))
                    {
                        hasOutputParameters = true;
                    }
                }

                if (hasResultSet == true)
                {
                    Dependencies.UpdateLogger.UnexpectedTrailingResultSetWhenSaving();
                }

                await reader.CloseAsync().ConfigureAwait(false);
                if (!hasOutputParameters)
                {
                    return;
                }

                ConvertBOutputParameters(reader.DbCommand.Parameters);
                var parameterCounter = 0;
                commandIndex = 0;
                while (commandIndex < ResultSetMappings.Count)
                {
                    var command = ModificationCommands[commandIndex];
                    if (ResultSetMappings[commandIndex].HasFlag(ResultSetMapping.HasOutputParameters))
                    {
                        DbParameter? rowsAffectedParameter;
                        if (command.RowsAffectedColumn is IStoreStoredProcedureParameter storedProcedureParameter)
                        {
                            rowsAffectedParameter = reader.DbCommand.Parameters[parameterCounter + storedProcedureParameter.Position];
                        }
                        else
                        {
                            rowsAffectedParameter = command.StoreStoredProcedure!.ReturnValue is not null
                                ? reader.DbCommand.Parameters[parameterCounter++]
                                : null;
                        }

                        if (rowsAffectedParameter is not null)
                        {
                            if (rowsAffectedParameter.Value is not int rowsAffected)
                            {
                                throw new InvalidOperationException(
                                    RelationalStrings.StoredProcedureRowsAffectedNotPopulated(
                                        command.StoreStoredProcedure!.SchemaQualifiedName));
                            }

                            if (rowsAffected != 1)
                            {
                                await ThrowAggregateUpdateConcurrencyExceptionAsync(
                                    reader, commandIndex + 1, 1, 0, cancellationToken).ConfigureAwait(false);
                            }
                        }

                        command.PropagateOutputParameters(reader.DbCommand.Parameters, parameterCounter);
                    }

                    commandIndex++;
                    parameterCounter += ParameterCount(command);
                }
            }
            catch (Exception exception) when (exception is not DbUpdateException and not OperationCanceledException)
            {
                throw new DbUpdateException(
                    RelationalStrings.UpdateStoreException,
                    exception,
                    ModificationCommands[commandIndex < ModificationCommands.Count ? commandIndex : ModificationCommands.Count - 1].Entries);
            }
        }

        private static void ConvertBOutputParameters(DbParameterCollection parameters)
        {
            // Connector exposes B-mode OUT uservar values as strings; normalize them to the
            // DbType EF expects before output/rows-affected propagation.
            foreach (DbParameter parameter in parameters)
            {
                if (parameter.Direction == ParameterDirection.Input || parameter.Value is not string text)
                {
                    continue;
                }

                parameter.Value = parameter.DbType switch
                {
                    DbType.Int16 => short.Parse(text, CultureInfo.InvariantCulture),
                    DbType.Int32 => int.Parse(text, CultureInfo.InvariantCulture),
                    DbType.Int64 => long.Parse(text, CultureInfo.InvariantCulture),
                    DbType.Decimal => decimal.Parse(text, CultureInfo.InvariantCulture),
                    DbType.Double => double.Parse(text, CultureInfo.InvariantCulture),
                    DbType.Single => float.Parse(text, CultureInfo.InvariantCulture),
                    DbType.Boolean => text is "1" or "t" or "true" or "TRUE",
                    _ => text
                };
            }
        }

        private static int ParameterCount(IReadOnlyModificationCommand command)
        {
            if (command.StoreStoredProcedure is not null)
            {
                return command.StoreStoredProcedure.Parameters.Count;
            }

            var count = 0;
            foreach (var columnModification in command.ColumnModifications)
            {
                if (columnModification.UseCurrentValueParameter)
                {
                    count++;
                }

                if (columnModification.UseOriginalValueParameter)
                {
                    count++;
                }
            }

            return count;
        }
    }
}
