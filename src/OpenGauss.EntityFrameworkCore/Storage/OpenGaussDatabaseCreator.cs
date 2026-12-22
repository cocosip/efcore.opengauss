using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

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
            => throw new NotSupportedException(
                "The openGauss EF Core provider does not create databases automatically. Provision the database outside EF first.");

        public override Task CreateAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException(
                "The openGauss EF Core provider does not create databases automatically. Provision the database outside EF first.");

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
            using var command = adminConnection.CreateCommand();
            command.CommandText = $"DROP DATABASE {Dependencies.SqlGenerationHelper.DelimitIdentifier(database)}";
            command.CommandTimeout = connection.CommandTimeout ?? 0;
            adminConnection.Open();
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
            await using var command = adminConnection.CreateCommand();
            command.CommandText = $"DROP DATABASE {Dependencies.SqlGenerationHelper.DelimitIdentifier(database)}";
            command.CommandTimeout = connection.CommandTimeout ?? 0;
            await adminConnection.OpenAsync(cancellationToken).ConfigureAwait(false);
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        private OpenGaussConnection CreateAdminConnection(string database)
        {
            var builder = new OpenGaussConnectionStringBuilder(GetValidatedConnectionString())
            {
                Multiplexing = false,
                Database = string.Equals(database, DefaultDatabase, StringComparison.OrdinalIgnoreCase)
                    ? "template1"
                    : DefaultDatabase
            };
            return new OpenGaussConnection(builder.ConnectionString);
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
