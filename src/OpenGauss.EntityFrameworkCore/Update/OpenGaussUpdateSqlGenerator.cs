using System.Data;
using System.Collections.Generic;
using System.Text;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Update
{
    internal sealed class OpenGaussUpdateSqlGenerator : UpdateSqlGenerator
    {
        private readonly OpenGaussCompatibilityMode _compatibilityMode;

        public OpenGaussUpdateSqlGenerator(
            UpdateSqlGeneratorDependencies dependencies,
            OpenGaussCompatibilityMode compatibilityMode)
            : base(dependencies)
        {
            _compatibilityMode = compatibilityMode;
        }

        public override void AppendObtainNextSequenceValueOperation(
            StringBuilder commandStringBuilder,
            string name,
            string? schema)
        {
            var delimited = SqlGenerationHelper.DelimitIdentifier(name, schema)
                .Replace("'", "''", StringComparison.Ordinal);
            commandStringBuilder
                .Append("nextval('")
                .Append(delimited)
                .Append("')");
        }

        public override ResultSetMapping AppendStoredProcedureCall(
            StringBuilder commandStringBuilder,
            IReadOnlyModificationCommand command,
            int commandPosition,
            out bool requiresTransaction)
        {
            var storedProcedure = command.StoreStoredProcedure!;
            var resultSetMapping = ResultSetMapping.NoResults;
            foreach (var resultColumn in storedProcedure.ResultColumns)
            {
                resultSetMapping = ResultSetMapping.LastInResultSet;
                if (resultColumn == command.RowsAffectedColumn)
                {
                    resultSetMapping |= ResultSetMapping.ResultSetWithRowsAffectedOnly;
                    continue;
                }

                resultSetMapping = ResultSetMapping.LastInResultSet;
                break;
            }

            commandStringBuilder.Append("CALL ");
            SqlGenerationHelper.DelimitIdentifier(commandStringBuilder, storedProcedure.Name, storedProcedure.Schema);
            commandStringBuilder.Append('(');
            var first = true;
            foreach (var columnModification in command.ColumnModifications)
            {
                if (columnModification.Column is not IStoreStoredProcedureParameter storedProcedureParameter)
                {
                    continue;
                }

                if (!first)
                {
                    commandStringBuilder.Append(", ");
                }

                first = false;
                if (storedProcedureParameter.Direction == ParameterDirection.Output)
                {
                    if (_compatibilityMode == OpenGaussCompatibilityMode.B)
                    {
                        // ponytail: B-mode Connector returns OUT uservar values as strings, so typed EF output
                        // propagation is not supported; reopen when Connector exposes typed B-mode outputs.
                        var parameterName = columnModification.ParameterName?.TrimStart('@') ?? "out";
                        commandStringBuilder.Append("@__ef_out_").Append(parameterName);
                    }
                    else
                    {
                        commandStringBuilder.Append("NULL");
                    }
                }
                else
                {
                    SqlGenerationHelper.GenerateParameterNamePlaceholder(
                        commandStringBuilder,
                        columnModification.UseOriginalValueParameter
                            ? columnModification.OriginalParameterName!
                            : columnModification.ParameterName!);
                }

                if (storedProcedureParameter.Direction.HasFlag(ParameterDirection.Output))
                {
                    resultSetMapping |= ResultSetMapping.HasOutputParameters;
                }
            }

            commandStringBuilder.Append(')');
            commandStringBuilder.AppendLine(SqlGenerationHelper.StatementTerminator);
            requiresTransaction = true;
            return resultSetMapping;
        }

        protected override void AppendUpdateColumnValue(
            Microsoft.EntityFrameworkCore.Storage.ISqlGenerationHelper updateSqlGeneratorHelper,
            IColumnModification columnModification,
            StringBuilder stringBuilder,
            string name,
            string? schema)
        {
            var jsonPath = columnModification.JsonPath;
            if (jsonPath is not null && jsonPath != "$")
            {
                var storeType = columnModification.ColumnType ?? columnModification.TypeMapping?.StoreType;
                if (storeType is not ("json" or "jsonb"))
                {
                    throw new NotSupportedException(
                        $"Partial JSON update requires a json/jsonb type mapping, not '{storeType ?? "(unknown)"}'.");
                }

                var column = updateSqlGeneratorHelper.DelimitIdentifier(columnModification.ColumnName);
                stringBuilder.Append("jsonb_set(");
                if (storeType == "json")
                {
                    stringBuilder.Append("CAST(").Append(column).Append(" AS jsonb)");
                }
                else
                {
                    stringBuilder.Append(column);
                }

                stringBuilder.Append(", ").Append(FormatJsonPath(jsonPath)).Append(", ");
                if (columnModification.Property is not null)
                {
                    stringBuilder.Append("COALESCE(CAST(to_json(");
                    base.AppendUpdateColumnValue(
                        updateSqlGeneratorHelper,
                        columnModification,
                        stringBuilder,
                        name,
                        schema);
                    stringBuilder.Append(") AS jsonb), 'null'::jsonb)");
                }
                else
                {
                    stringBuilder.Append("COALESCE(CAST(");
                    base.AppendUpdateColumnValue(
                        updateSqlGeneratorHelper,
                        columnModification,
                        stringBuilder,
                        name,
                        schema);
                    stringBuilder.Append(" AS jsonb), 'null'::jsonb)");
                }

                stringBuilder.Append(')');
                if (storeType == "json")
                {
                    stringBuilder.Append("::json");
                }

                return;
            }

            base.AppendUpdateColumnValue(updateSqlGeneratorHelper, columnModification, stringBuilder, name, schema);
        }

        private static string FormatJsonPath(string jsonPath)
        {
            var segments = new List<string>();
            foreach (var part in jsonPath.Split('.'))
            {
                if (part == "$" || part.Length == 0)
                {
                    continue;
                }

                var bracket = part.IndexOf('[');
                if (bracket < 0)
                {
                    segments.Add(EscapePathSegment(part));
                    continue;
                }

                var propertyName = part[..bracket];
                if (propertyName.Length > 0)
                {
                    segments.Add(EscapePathSegment(propertyName));
                }

                var close = part.IndexOf(']', bracket + 1);
                if (close < 0)
                {
                    throw new InvalidOperationException($"Invalid JSON path segment '{part}'.");
                }

                segments.Add(part[(bracket + 1)..close]);
            }

            return "'{" + string.Join(",", segments).Replace("'", "''", StringComparison.Ordinal) + "}'";
        }

        private static string EscapePathSegment(string segment)
            => segment.Replace("\"", "\\\"", StringComparison.Ordinal);
    }
}
