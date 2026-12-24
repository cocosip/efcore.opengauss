using System.Data.Common;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGauss.EntityFrameworkCore.Infrastructure;
using OpenGauss.EntityFrameworkCore.Internal;
using OpenGaussConnector;

namespace Microsoft.EntityFrameworkCore
{
    /// <summary>Configures EF Core to use the openGauss provider.</summary>
    public static class OpenGaussDbContextOptionsBuilderExtensions
    {
        /// <summary>Configures openGauss using a connection string.</summary>
        public static DbContextOptionsBuilder UseOpenGauss(
            this DbContextOptionsBuilder optionsBuilder,
            string connectionString,
            Action<OpenGaussDbContextOptionsBuilder>? openGaussOptionsAction = null)
        {
            ArgumentNullException.ThrowIfNull(optionsBuilder);
            ValidateConnectionString(connectionString);

            var extension = GetOrCreateExtension(optionsBuilder)
                .WithDataSource(null)
                .WithCompatibilityMode(OpenGaussCompatibilityModeHelpers.DeriveFromConnectionString(connectionString));
            extension = (OpenGaussOptionsExtension)extension.WithConnectionString(connectionString);
            ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(extension);
            openGaussOptionsAction?.Invoke(new OpenGaussDbContextOptionsBuilder(optionsBuilder));
            return optionsBuilder;
        }

        /// <summary>Configures openGauss using a connection string on a typed options builder.</summary>
        public static DbContextOptionsBuilder<TContext> UseOpenGauss<TContext>(
            this DbContextOptionsBuilder<TContext> optionsBuilder,
            string connectionString,
            Action<OpenGaussDbContextOptionsBuilder>? openGaussOptionsAction = null)
            where TContext : DbContext
            => (DbContextOptionsBuilder<TContext>)(object)((DbContextOptionsBuilder)optionsBuilder)
                .UseOpenGauss(connectionString, openGaussOptionsAction);

        /// <summary>Configures openGauss using an existing <see cref="OpenGaussConnection" />.</summary>
        public static DbContextOptionsBuilder UseOpenGauss(
            this DbContextOptionsBuilder optionsBuilder,
            DbConnection connection,
            Action<OpenGaussDbContextOptionsBuilder>? openGaussOptionsAction = null)
        {
            ArgumentNullException.ThrowIfNull(optionsBuilder);
            ArgumentNullException.ThrowIfNull(connection);
            if (connection is not OpenGaussConnection)
            {
                throw new ArgumentException(
                    $"The connection must be an {nameof(OpenGaussConnection)} instance.",
                    nameof(connection));
            }

            var openGaussConnection = (OpenGaussConnection)connection;
            var extension = GetOrCreateExtension(optionsBuilder)
                .WithDataSource(null)
                .WithCompatibilityMode(OpenGaussCompatibilityModeHelpers.DeriveFromConnection(openGaussConnection));
            extension = (OpenGaussOptionsExtension)extension.WithConnection(connection);
            ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(extension);
            openGaussOptionsAction?.Invoke(new OpenGaussDbContextOptionsBuilder(optionsBuilder));
            return optionsBuilder;
        }

        /// <summary>Configures openGauss using an existing <see cref="OpenGaussConnection" /> on a typed options builder.</summary>
        public static DbContextOptionsBuilder<TContext> UseOpenGauss<TContext>(
            this DbContextOptionsBuilder<TContext> optionsBuilder,
            DbConnection connection,
            Action<OpenGaussDbContextOptionsBuilder>? openGaussOptionsAction = null)
            where TContext : DbContext
            => (DbContextOptionsBuilder<TContext>)(object)((DbContextOptionsBuilder)optionsBuilder)
                .UseOpenGauss(connection, openGaussOptionsAction);

        /// <summary>Configures openGauss using an <see cref="OpenGaussDataSource" />.</summary>
        public static DbContextOptionsBuilder UseOpenGauss(
            this DbContextOptionsBuilder optionsBuilder,
            OpenGaussDataSource dataSource,
            Action<OpenGaussDbContextOptionsBuilder>? openGaussOptionsAction = null)
        {
            ArgumentNullException.ThrowIfNull(optionsBuilder);
            ArgumentNullException.ThrowIfNull(dataSource);

            var mode = OpenGaussCompatibilityModeHelpers.DeriveFromConnectionString(dataSource.ConnectionString);
            var extension = (OpenGaussOptionsExtension)GetOrCreateExtension(optionsBuilder)
                .WithDataSource(dataSource)
                .WithCompatibilityMode(mode)
                .WithConnection(null)
                .WithConnectionString(null);
            ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(extension);
            openGaussOptionsAction?.Invoke(new OpenGaussDbContextOptionsBuilder(optionsBuilder));
            return optionsBuilder;
        }

        /// <summary>Configures openGauss using an <see cref="OpenGaussDataSource" /> on a typed options builder.</summary>
        public static DbContextOptionsBuilder<TContext> UseOpenGauss<TContext>(
            this DbContextOptionsBuilder<TContext> optionsBuilder,
            OpenGaussDataSource dataSource,
            Action<OpenGaussDbContextOptionsBuilder>? openGaussOptionsAction = null)
            where TContext : DbContext
            => (DbContextOptionsBuilder<TContext>)(object)((DbContextOptionsBuilder)optionsBuilder)
                .UseOpenGauss(dataSource, openGaussOptionsAction);

        private static OpenGaussOptionsExtension GetOrCreateExtension(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.Options.FindExtension<OpenGaussOptionsExtension>() is { } extension
                ? new OpenGaussOptionsExtension(extension)
                : new OpenGaussOptionsExtension();

        private static void ValidateConnectionString(string? connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new ArgumentException("The connection string cannot be null, empty, or whitespace.", nameof(connectionString));
            }
        }
    }
}
