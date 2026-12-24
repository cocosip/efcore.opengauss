using Microsoft.EntityFrameworkCore.Migrations;

namespace OpenGauss.EntityFrameworkCore.Migrations
{
    internal sealed class OpenGaussHistoryRepository : HistoryRepository, IHistoryRepository
    {
        public OpenGaussHistoryRepository(HistoryRepositoryDependencies dependencies)
            : base(dependencies)
        {
        }

        protected override string ExistsSql
            => BuildExistsSql(TableName, TableSchema);

        internal static string BuildExistsSql(string tableName, string? tableSchema)
        {
            var table = tableName.Replace("'", "''", StringComparison.Ordinal);
            var schema = tableSchema is null
                ? "current_schema()"
                : $"'{tableSchema.Replace("'", "''", StringComparison.Ordinal)}'";
            return $"""
                SELECT EXISTS (
                    SELECT 1
                    FROM pg_catalog.pg_class AS c
                    JOIN pg_catalog.pg_namespace AS n ON n.oid = c.relnamespace
                    WHERE c.relname = '{table}'
                      AND n.nspname = {schema}
                )
                """;
        }

        protected override bool InterpretExistsResult(object? value)
            => value is true;

        public override string GetCreateIfNotExistsScript()
        {
            var script = GetCreateScript();
            return script.Replace("CREATE TABLE ", "CREATE TABLE IF NOT EXISTS ", StringComparison.Ordinal);
        }

        public override string GetBeginIfNotExistsScript(string migrationId)
        {
            var table = SqlGenerationHelper.DelimitIdentifier(TableName, TableSchema);
            var migrationIdColumn = SqlGenerationHelper.DelimitIdentifier(MigrationIdColumnName);
            var id = migrationId.Replace("'", "''", StringComparison.Ordinal);
            return $"""
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM {table} WHERE {migrationIdColumn} = '{id}') THEN
""";
        }

        public override string GetBeginIfExistsScript(string migrationId)
        {
            var table = SqlGenerationHelper.DelimitIdentifier(TableName, TableSchema);
            var migrationIdColumn = SqlGenerationHelper.DelimitIdentifier(MigrationIdColumnName);
            var id = migrationId.Replace("'", "''", StringComparison.Ordinal);
            return $"""
DO $EF$
BEGIN
    IF EXISTS(SELECT 1 FROM {table} WHERE {migrationIdColumn} = '{id}') THEN
""";
        }

        public override string GetEndIfScript()
            => """
    END IF;
END $EF$;
""";

    }
}
