using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using OpenGauss.EntityFrameworkCore.Internal;
using OpenGauss.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Infrastructure
{
    /// <summary>Configures provider-specific relational options through <c>UseOpenGauss</c>.</summary>
    public sealed class OpenGaussDbContextOptionsBuilder
    {
        private readonly DbContextOptionsBuilder _optionsBuilder;

        internal OpenGaussDbContextOptionsBuilder(DbContextOptionsBuilder optionsBuilder)
            => _optionsBuilder = optionsBuilder;

        private OpenGaussOptionsExtension Options
            => _optionsBuilder.Options.FindExtension<OpenGaussOptionsExtension>()
                ?? new OpenGaussOptionsExtension();

        /// <summary>Sets the command timeout. A null value restores the Connector default.</summary>
        public OpenGaussDbContextOptionsBuilder CommandTimeout(int? commandTimeout)
        {
            if (commandTimeout is < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(commandTimeout));
            }

            Update((OpenGaussOptionsExtension)Options.WithCommandTimeout(commandTimeout));
            return this;
        }

        /// <summary>
        /// Selects the SQL mode used to generate provider SQL. PG is the default when the
        /// connection settings do not specify a concrete mode. Auto is resolved by the
        /// Connector and must not be passed here.
        /// </summary>
        public OpenGaussDbContextOptionsBuilder CompatibilityMode(OpenGaussCompatibilityMode compatibilityMode)
        {
            if (!Enum.IsDefined(compatibilityMode) || compatibilityMode == OpenGaussCompatibilityMode.Auto)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(compatibilityMode),
                    compatibilityMode,
                    "The provider SQL mode must be PG, A, B, C, or D.");
            }

            Update(Options.WithCompatibilityMode(compatibilityMode));
            return this;
        }

        /// <summary>Enables operation-level retries for Connector-confirmed transient failures.</summary>
        public OpenGaussDbContextOptionsBuilder EnableRetryOnFailure(
            int maxRetryCount = 6,
            TimeSpan? maxRetryDelay = null,
            IEnumerable<string>? additionalErrorCodes = null)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(maxRetryCount);
            if (maxRetryDelay is { } delay && delay < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(maxRetryDelay));
            }

            var codes = OpenGaussRetryingExecutionStrategy.ValidateErrorCodes(additionalErrorCodes);
            Update((OpenGaussOptionsExtension)Options.WithExecutionStrategyFactory(
                dependencies => new OpenGaussRetryingExecutionStrategy(
                    dependencies,
                    maxRetryCount,
                    maxRetryDelay ?? TimeSpan.FromSeconds(30),
                    codes)));
            return this;
        }

        /// <summary>Selects the assembly containing migrations; null restores the context assembly default.</summary>
        public OpenGaussDbContextOptionsBuilder MigrationsAssembly(string? assemblyName)
        {
            if (assemblyName is not null && string.IsNullOrWhiteSpace(assemblyName))
            {
                throw new ArgumentException("The migrations assembly name cannot be whitespace.", nameof(assemblyName));
            }

            Update((OpenGaussOptionsExtension)Options.WithMigrationsAssembly(assemblyName));
            return this;
        }

        /// <summary>Selects the assembly containing migrations.</summary>
        public OpenGaussDbContextOptionsBuilder MigrationsAssembly(Assembly assembly)
        {
            ArgumentNullException.ThrowIfNull(assembly);
            Update((OpenGaussOptionsExtension)Options.WithMigrationsAssembly(assembly));
            return this;
        }

        /// <summary>Selects the migrations history table name and optional schema.</summary>
        public OpenGaussDbContextOptionsBuilder MigrationsHistoryTable(string tableName, string? schema = null)
        {
            if (string.IsNullOrWhiteSpace(tableName))
            {
                throw new ArgumentException("The migrations history table name cannot be blank.", nameof(tableName));
            }

            if (schema is not null && string.IsNullOrWhiteSpace(schema))
            {
                throw new ArgumentException("The migrations history schema cannot be whitespace.", nameof(schema));
            }

            Update((OpenGaussOptionsExtension)Options
                .WithMigrationsHistoryTableName(tableName)
                .WithMigrationsHistoryTableSchema(schema));
            return this;
        }

        /// <summary>Selects single-query or split-query loading for related collections.</summary>
        public OpenGaussDbContextOptionsBuilder UseQuerySplittingBehavior(QuerySplittingBehavior querySplittingBehavior)
        {
            if (!Enum.IsDefined(querySplittingBehavior))
            {
                throw new ArgumentOutOfRangeException(nameof(querySplittingBehavior));
            }

            Update((OpenGaussOptionsExtension)Options.WithUseQuerySplittingBehavior(querySplittingBehavior));
            return this;
        }

        /// <summary>Uses relational null semantics instead of C# null semantics.</summary>
        public OpenGaussDbContextOptionsBuilder UseRelationalNulls(bool useRelationalNulls = true)
        {
            Update((OpenGaussOptionsExtension)Options.WithUseRelationalNulls(useRelationalNulls));
            return this;
        }

        private void Update(OpenGaussOptionsExtension extension)
            => ((IDbContextOptionsBuilderInfrastructure)_optionsBuilder).AddOrUpdateExtension(extension);
    }
}
