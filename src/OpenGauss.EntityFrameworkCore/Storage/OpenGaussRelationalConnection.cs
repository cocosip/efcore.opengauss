using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGauss.EntityFrameworkCore.Internal;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    internal sealed class OpenGaussRelationalConnection : RelationalConnection
    {
        private readonly OpenGaussCompatibilityMode _compatibilityMode;

        protected override bool SupportsAmbientTransactions => true;

        public OpenGaussRelationalConnection(RelationalConnectionDependencies dependencies)
            : base(dependencies)
        {
            _compatibilityMode = dependencies.ContextOptions
                .FindExtension<OpenGaussOptionsExtension>()?.CompatibilityMode
                ?? OpenGaussCompatibilityMode.PG;
        }

        protected override DbConnection CreateDbConnection()
        {
            var connection = new OpenGaussConnection(GetValidatedConnectionString());
            ValidateSettings(connection);
            return connection;
        }

        public override bool Open(bool errorsExpected = false)
        {
            var connection = GetOpenGaussConnection();
            ValidateSettings(connection);
            var wasOpen = connection.State == ConnectionState.Open;
            try
            {
                var opened = base.Open(errorsExpected);
                ValidateCompatibilityMode(connection);
                return opened;
            }
            catch
            {
                if (!wasOpen)
                {
                    CloseQuietly(connection);
                }

                throw;
            }
        }

        public override async Task<bool> OpenAsync(
            CancellationToken cancellationToken,
            bool errorsExpected = false)
        {
            var connection = GetOpenGaussConnection();
            ValidateSettings(connection);
            var wasOpen = connection.State == ConnectionState.Open;
            try
            {
                var opened = await base.OpenAsync(cancellationToken, errorsExpected).ConfigureAwait(false);
                ValidateCompatibilityMode(connection);
                return opened;
            }
            catch
            {
                if (!wasOpen)
                {
                    CloseQuietly(connection);
                }

                throw;
            }
        }

        protected override void OpenDbConnection(bool errorsExpected)
        {
            var connection = GetOpenGaussConnection();
            ValidateSettings(connection);
            try
            {
                base.OpenDbConnection(errorsExpected);
                ValidateCompatibilityMode(connection);
            }
            catch
            {
                CloseQuietly(connection);
                throw;
            }
        }

        protected override async Task OpenDbConnectionAsync(
            bool errorsExpected,
            CancellationToken cancellationToken)
        {
            var connection = GetOpenGaussConnection();
            ValidateSettings(connection);
            try
            {
                await base.OpenDbConnectionAsync(errorsExpected, cancellationToken).ConfigureAwait(false);
                ValidateCompatibilityMode(connection);
            }
            catch
            {
                CloseQuietly(connection);
                throw;
            }
        }

        protected override string GetValidatedConnectionString()
        {
            var connectionString = base.GetValidatedConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("The openGauss connection string cannot be empty.");
            }

            return connectionString;
        }

        private OpenGaussConnection GetOpenGaussConnection()
        {
            if (DbConnection is not OpenGaussConnection connection)
            {
                throw new InvalidOperationException(
                    $"The current connection must be an {nameof(OpenGaussConnection)} instance.");
            }

            return connection;
        }

        private static void ValidateSettings(OpenGaussConnection connection)
        {
            if (connection.Settings.Multiplexing)
            {
                throw new InvalidOperationException(
                    "OpenGaussConnector multiplexing is not supported by the EF Core provider because transactions and RETURNING require a bound connection.");
            }
        }

        private void ValidateCompatibilityMode(OpenGaussConnection connection)
        {
            var resolved = connection.CompatibilityMode;
            if (resolved is not { } mode
                || !Enum.IsDefined(mode)
                || mode == OpenGaussCompatibilityMode.Auto)
            {
                throw new InvalidOperationException(
                    "The Connector did not resolve an openGauss compatibility mode for this connection. Ensure the server reports sql_compatibility and configure a concrete CompatibilityMode.");
            }

            if (mode != _compatibilityMode)
            {
                throw new InvalidOperationException(
                    $"The connection resolved openGauss compatibility mode {mode}, but the provider SQL mode is {_compatibilityMode}. "
                    + $"Set CompatibilityMode={mode} in the connection string or call UseOpenGauss(..., options => options.CompatibilityMode(OpenGaussCompatibilityMode.{mode})).");
            }
        }

        private static void CloseQuietly(OpenGaussConnection connection)
        {
            try
            {
                if (connection.State != ConnectionState.Closed)
                {
                    connection.Close();
                }
            }
            catch
            {
                // Preserve the original open/validation failure.
            }
        }
    }
}
