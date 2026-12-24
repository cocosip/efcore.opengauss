using System.Text;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Migrations
{
    internal sealed class OpenGaussHistoryRepository : HistoryRepository, IHistoryRepository
    {
        public OpenGaussHistoryRepository(HistoryRepositoryDependencies dependencies)
            : base(dependencies)
        {
        }

        public override LockReleaseBehavior LockReleaseBehavior => LockReleaseBehavior.Transaction;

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

        public override IMigrationsDatabaseLock AcquireDatabaseLock()
        {
            Dependencies.RawSqlCommandBuilder
                .Build($"LOCK TABLE {SqlGenerationHelper.DelimitIdentifier(TableName, TableSchema)} IN EXCLUSIVE MODE")
                .ExecuteNonQuery(CreateRelationalCommandParameters());

            return new OpenGaussMigrationDatabaseLock(this);
        }

        public override async Task<IMigrationsDatabaseLock> AcquireDatabaseLockAsync(
            CancellationToken cancellationToken = default)
        {
            await Dependencies.RawSqlCommandBuilder
                .Build($"LOCK TABLE {SqlGenerationHelper.DelimitIdentifier(TableName, TableSchema)} IN EXCLUSIVE MODE")
                .ExecuteNonQueryAsync(CreateRelationalCommandParameters(), cancellationToken)
                .ConfigureAwait(false);

            return new OpenGaussMigrationDatabaseLock(this);
        }

        private RelationalCommandParameterObject CreateRelationalCommandParameters()
            => new(
                Dependencies.Connection,
                null,
                null,
                Dependencies.CurrentContext.Context,
                Dependencies.CommandLogger,
                CommandSource.Migrations);

        private sealed class OpenGaussMigrationDatabaseLock : IMigrationsDatabaseLock
        {
            public OpenGaussMigrationDatabaseLock(IHistoryRepository historyRepository)
                => HistoryRepository = historyRepository;

            public IHistoryRepository HistoryRepository { get; }

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
