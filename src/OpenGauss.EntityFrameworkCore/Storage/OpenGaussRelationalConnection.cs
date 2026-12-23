using System.Data;
using System.Data.Common;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGauss.EntityFrameworkCore.Internal;
using OpenGaussConnector;
using OpenGaussConnector.TypeMapping;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    internal sealed class OpenGaussRelationalConnection : RelationalConnection
    {
        private readonly OpenGaussCompatibilityMode _compatibilityMode;
        private readonly OpenGaussDataSource? _dataSource;
        private readonly bool _useNodaTime;
        private readonly IReadOnlyDictionary<Type, string> _enumMappings;
        private readonly IReadOnlyDictionary<Type, string> _compositeMappings;

        protected override bool SupportsAmbientTransactions => true;

        public OpenGaussRelationalConnection(RelationalConnectionDependencies dependencies)
            : base(dependencies)
        {
            var options = dependencies.ContextOptions.FindExtension<OpenGaussOptionsExtension>();
            _compatibilityMode = options?.CompatibilityMode
                ?? OpenGaussCompatibilityMode.PG;
            _dataSource = options?.DataSource;
            _useNodaTime = options?.UseNodaTime ?? false;
            _enumMappings = options?.EnumMappings ?? new Dictionary<Type, string>();
            _compositeMappings = options?.CompositeMappings ?? new Dictionary<Type, string>();
        }

        protected override DbConnection CreateDbConnection()
        {
            var connection = _dataSource is not null
                ? (OpenGaussConnection)_dataSource.CreateConnection()
                : new OpenGaussConnection(GetValidatedConnectionString());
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
                ConfigureNodaTime(connection);
                ConfigureUserTypeMappings(connection);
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
                ConfigureNodaTime(connection);
                ConfigureUserTypeMappings(connection);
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
                ConfigureNodaTime(connection);
                ConfigureUserTypeMappings(connection);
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
                ConfigureNodaTime(connection);
                ConfigureUserTypeMappings(connection);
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

        private void ConfigureNodaTime(OpenGaussConnection connection)
        {
            if (!_useNodaTime)
            {
                return;
            }

            // Connector connection-specific type mapper customizations are reset on
            // close, so configure the plugin each time the connection is opened.
            connection.TypeMapper.UseNodaTime();
        }

        private void ConfigureUserTypeMappings(OpenGaussConnection connection)
        {
            if (_enumMappings.Count == 0 && _compositeMappings.Count == 0)
            {
                return;
            }

            connection.ReloadTypes();
            foreach (var mapping in _enumMappings)
            {
                try
                {
                    typeof(IOpenGaussTypeMapper)
                        .GetMethod(nameof(IOpenGaussTypeMapper.MapEnum))!
                        .MakeGenericMethod(mapping.Key)
                        .Invoke(connection.TypeMapper, [mapping.Value, null]);
                }
                catch (System.Reflection.TargetInvocationException exception) when (exception.InnerException is not null)
                {
                    ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
                }
            }

            foreach (var mapping in _compositeMappings)
            {
                try
                {
                    typeof(IOpenGaussTypeMapper)
                        .GetMethods()
                        .Single(method => method.Name == nameof(IOpenGaussTypeMapper.MapComposite)
                            && method.IsGenericMethodDefinition
                            && method.GetParameters().Length == 2)
                        .MakeGenericMethod(mapping.Key)
                        .Invoke(connection.TypeMapper, [mapping.Value, null]);
                }
                catch (System.Reflection.TargetInvocationException exception) when (exception.InnerException is not null)
                {
                    ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
                }
            }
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
