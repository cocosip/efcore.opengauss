using System.Data.Common;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OpenGaussConnector;
using OpenGauss.EntityFrameworkCore.Metadata.Conventions;
using OpenGauss.EntityFrameworkCore.Metadata;
using OpenGauss.EntityFrameworkCore.Migrations;
using OpenGauss.EntityFrameworkCore.Query;
using OpenGauss.EntityFrameworkCore.Storage;
using OpenGauss.EntityFrameworkCore.Update;

namespace OpenGauss.EntityFrameworkCore.Internal
{
    internal sealed class OpenGaussOptionsExtension : RelationalOptionsExtension
    {
        private sealed class ExtensionInfo : RelationalExtensionInfo
        {
            private readonly OpenGaussOptionsExtension _extension;

            public ExtensionInfo(OpenGaussOptionsExtension extension)
                : base(extension)
            {
                _extension = extension;
            }

            public override string LogFragment
                => $"{base.LogFragment}CompatibilityMode={_extension.CompatibilityMode} ";

            public override int GetServiceProviderHashCode()
                => _extension.CompatibilityMode.GetHashCode();

            public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other)
                => other is ExtensionInfo info
                    && _extension.CompatibilityMode == info._extension.CompatibilityMode;

            public override void PopulateDebugInfo(IDictionary<string, string> debugInfo)
            {
                debugInfo["OpenGauss.EntityFrameworkCore:CompatibilityMode"] = _extension.CompatibilityMode.ToString();
            }
        }

        private DbContextOptionsExtensionInfo? _info;
        private OpenGaussCompatibilityMode? _compatibilityMode;

        public OpenGaussOptionsExtension()
        {
        }

        internal OpenGaussOptionsExtension(OpenGaussOptionsExtension copyFrom)
            : base(copyFrom)
        {
            _compatibilityMode = copyFrom._compatibilityMode;
        }

        public OpenGaussCompatibilityMode CompatibilityMode
            => _compatibilityMode ?? OpenGaussCompatibilityMode.PG;

        public OpenGaussOptionsExtension WithCompatibilityMode(OpenGaussCompatibilityMode? compatibilityMode)
        {
            if (compatibilityMode is { } mode
                && (!Enum.IsDefined(mode) || mode == OpenGaussCompatibilityMode.Auto))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(compatibilityMode),
                    compatibilityMode,
                    "The provider SQL mode must be PG, A, B, C, or D.");
            }

            var clone = (OpenGaussOptionsExtension)Clone();
            clone._compatibilityMode = compatibilityMode;
            return clone;
        }

        public override DbContextOptionsExtensionInfo Info
            => _info ??= new ExtensionInfo(this);

        protected override RelationalOptionsExtension Clone()
            => new OpenGaussOptionsExtension(this);

        public override void ApplyServices(IServiceCollection services)
        {
            var builder = new EntityFrameworkRelationalServicesBuilder(services)
                .TryAdd<LoggingDefinitions, OpenGaussLoggingDefinitions>()
                .TryAdd<IDatabaseProvider, DatabaseProvider<OpenGaussOptionsExtension>>()
                .TryAdd<IProviderConventionSetBuilder, OpenGaussConventionSetBuilder>()
                .TryAdd<IRelationalTypeMappingSource>(serviceProvider => new OpenGaussTypeMappingSource(
                    serviceProvider.GetRequiredService<TypeMappingSourceDependencies>(),
                    serviceProvider.GetRequiredService<RelationalTypeMappingSourceDependencies>(),
                    CompatibilityMode))
                .TryAdd<IRelationalAnnotationProvider, OpenGaussAnnotationProvider>()
                .TryAdd<ISqlGenerationHelper>(serviceProvider => new OpenGaussSqlGenerationHelper(
                    serviceProvider.GetRequiredService<RelationalSqlGenerationHelperDependencies>(),
                    CompatibilityMode))
                .TryAdd<IUpdateSqlGenerator, OpenGaussUpdateSqlGenerator>()
                .TryAdd<IModificationCommandBatchFactory, OpenGaussModificationCommandBatchFactory>()
                .TryAdd<IQuerySqlGeneratorFactory>(serviceProvider => new OpenGaussQuerySqlGeneratorFactory(
                    serviceProvider.GetRequiredService<QuerySqlGeneratorDependencies>(),
                    CompatibilityMode))
                .TryAdd<IQueryableMethodTranslatingExpressionVisitorFactory, OpenGaussQueryableMethodTranslatingExpressionVisitorFactory>()
                .TryAdd<IRelationalSqlTranslatingExpressionVisitorFactory, OpenGaussSqlTranslatingExpressionVisitorFactory>()
                .TryAdd<IMethodCallTranslatorProvider, OpenGaussMethodCallTranslatorProvider>()
                .TryAdd<IMemberTranslatorProvider, OpenGaussMemberTranslatorProvider>()
                .TryAdd<IQueryCompilationContextFactory, OpenGaussQueryCompilationContextFactory>()
                .TryAdd<IRelationalConnection, OpenGaussRelationalConnection>()
                .TryAdd<IRelationalTransactionFactory, RelationalTransactionFactory>()
                .TryAdd<IRelationalDatabaseCreator, OpenGaussDatabaseCreator>()
                .TryAdd<IHistoryRepository, OpenGaussHistoryRepository>()
                .TryAdd<IMigrationsSqlGenerator, OpenGaussMigrationsSqlGenerator>();

            builder.TryAddCoreServices();
        }
    }
}
