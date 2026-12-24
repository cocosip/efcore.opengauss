using System.Data.Common;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OpenGaussConnector;
using OpenGauss.EntityFrameworkCore.Metadata.Conventions;
using OpenGauss.EntityFrameworkCore.Metadata;
using OpenGauss.EntityFrameworkCore.Migrations;
using OpenGauss.EntityFrameworkCore.Query;
using OpenGauss.EntityFrameworkCore.Storage;
using OpenGauss.EntityFrameworkCore.Update;
using OpenGauss.EntityFrameworkCore.ValueGeneration;
using Microsoft.EntityFrameworkCore.ValueGeneration;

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
            {
                get
                {
                    var fragment = $"{base.LogFragment}CompatibilityMode={_extension.CompatibilityMode} ";
                    if (_extension._enumMappings.Count > 0)
                    {
                        fragment += $"EnumMappings={_extension._enumMappings.Count} ";
                    }
                    if (_extension._compositeMappings.Count > 0)
                    {
                        fragment += $"CompositeMappings={_extension._compositeMappings.Count} ";
                    }
                    if (_extension._domainMappings.Count > 0)
                    {
                        fragment += $"DomainMappings={_extension._domainMappings.Count} ";
                    }
                    return fragment;
                }
            }

            public override int GetServiceProviderHashCode()
            {
                var hash = _extension.UseNodaTime
                    ? HashCode.Combine(_extension.CompatibilityMode, true)
                    : _extension.CompatibilityMode.GetHashCode();
                foreach (var mapping in _extension._enumMappings)
                {
                    hash = HashCode.Combine(hash, mapping.Key, mapping.Value);
                }
                foreach (var mapping in _extension._compositeMappings)
                {
                    hash = HashCode.Combine(hash, mapping.Key, mapping.Value);
                }
                foreach (var mapping in _extension._domainMappings)
                {
                    hash = HashCode.Combine(hash, mapping.Key, mapping.Value);
                }
                return hash;
            }

            public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other)
                => other is ExtensionInfo info
                    && _extension.CompatibilityMode == info._extension.CompatibilityMode
                    && _extension.UseNodaTime == info._extension.UseNodaTime
                    && _extension._enumMappings.Count == info._extension._enumMappings.Count
                    && _extension._enumMappings.All(pair => info._extension._enumMappings.TryGetValue(pair.Key, out var value) && value == pair.Value)
                    && _extension._compositeMappings.Count == info._extension._compositeMappings.Count
                    && _extension._compositeMappings.All(pair => info._extension._compositeMappings.TryGetValue(pair.Key, out var value) && value == pair.Value)
                    && _extension._domainMappings.Count == info._extension._domainMappings.Count
                    && _extension._domainMappings.All(pair => info._extension._domainMappings.TryGetValue(pair.Key, out var value) && value == pair.Value);

            public override void PopulateDebugInfo(IDictionary<string, string> debugInfo)
            {
                debugInfo["OpenGauss.EntityFrameworkCore:CompatibilityMode"] = _extension.CompatibilityMode.ToString();
                debugInfo["OpenGauss.EntityFrameworkCore:UseNodaTime"] = _extension.UseNodaTime.ToString();
                debugInfo["OpenGauss.EntityFrameworkCore:EnumMappings"] = _extension._enumMappings.Count.ToString();
                debugInfo["OpenGauss.EntityFrameworkCore:CompositeMappings"] = _extension._compositeMappings.Count.ToString();
                debugInfo["OpenGauss.EntityFrameworkCore:DomainMappings"] = _extension._domainMappings.Count.ToString();
            }
        }

        private DbContextOptionsExtensionInfo? _info;
        private OpenGaussCompatibilityMode? _compatibilityMode;
        private OpenGaussDataSource? _dataSource;
        private bool _useNodaTime;
        private Dictionary<Type, string> _enumMappings = new();
        private Dictionary<Type, string> _compositeMappings = new();
        private Dictionary<Type, string> _domainMappings = new();

        public OpenGaussOptionsExtension()
        {
        }

        internal OpenGaussOptionsExtension(OpenGaussOptionsExtension copyFrom)
            : base(copyFrom)
        {
            _compatibilityMode = copyFrom._compatibilityMode;
            _dataSource = copyFrom._dataSource;
            _useNodaTime = copyFrom._useNodaTime;
            _enumMappings = new Dictionary<Type, string>(copyFrom._enumMappings);
            _compositeMappings = new Dictionary<Type, string>(copyFrom._compositeMappings);
            _domainMappings = new Dictionary<Type, string>(copyFrom._domainMappings);
        }

        public OpenGaussCompatibilityMode CompatibilityMode
            => _compatibilityMode ?? OpenGaussCompatibilityMode.PG;

        public OpenGaussDataSource? DataSource => _dataSource;

        public bool UseNodaTime => _useNodaTime;

        public IReadOnlyDictionary<Type, string> EnumMappings => _enumMappings;

        public IReadOnlyDictionary<Type, string> CompositeMappings => _compositeMappings;

        public IReadOnlyDictionary<Type, string> DomainMappings => _domainMappings;

        public OpenGaussOptionsExtension WithEnumMapping(Type enumType, string storeType)
        {
            var clone = (OpenGaussOptionsExtension)Clone();
            clone._enumMappings = new Dictionary<Type, string>(_enumMappings) { [enumType] = storeType };
            return clone;
        }

        public OpenGaussOptionsExtension WithCompositeMapping(Type compositeType, string storeType)
        {
            var clone = (OpenGaussOptionsExtension)Clone();
            clone._compositeMappings = new Dictionary<Type, string>(_compositeMappings) { [compositeType] = storeType };
            return clone;
        }

        public OpenGaussOptionsExtension WithDomainMapping(Type clrType, string storeType)
        {
            var clone = (OpenGaussOptionsExtension)Clone();
            clone._domainMappings = new Dictionary<Type, string>(_domainMappings) { [clrType] = storeType };
            return clone;
        }

        public OpenGaussOptionsExtension WithUseNodaTime(bool useNodaTime)
        {
            var clone = (OpenGaussOptionsExtension)Clone();
            clone._useNodaTime = useNodaTime;
            return clone;
        }

        public OpenGaussOptionsExtension WithDataSource(OpenGaussDataSource? dataSource)
        {
            var clone = (OpenGaussOptionsExtension)Clone();
            clone._dataSource = dataSource;
            return clone;
        }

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
            services.TryAddSingleton<OpenGaussHiLoValueGeneratorStateCache>();

            var builder = new EntityFrameworkRelationalServicesBuilder(services)
                .TryAdd<LoggingDefinitions, OpenGaussLoggingDefinitions>()
                .TryAdd<IDatabaseProvider, DatabaseProvider<OpenGaussOptionsExtension>>()
                .TryAdd<IProviderConventionSetBuilder, OpenGaussConventionSetBuilder>()
                .TryAdd<IRelationalTypeMappingSource>(serviceProvider => new OpenGaussTypeMappingSource(
                    serviceProvider.GetRequiredService<TypeMappingSourceDependencies>(),
                    serviceProvider.GetRequiredService<RelationalTypeMappingSourceDependencies>(),
                    CompatibilityMode,
                    UseNodaTime,
                    EnumMappings,
                    CompositeMappings,
                    DomainMappings))
                .TryAdd<IRelationalAnnotationProvider, OpenGaussAnnotationProvider>()
                .TryAdd<ISqlGenerationHelper>(serviceProvider => new OpenGaussSqlGenerationHelper(
                    serviceProvider.GetRequiredService<RelationalSqlGenerationHelperDependencies>(),
                    CompatibilityMode))
                .TryAdd<IUpdateSqlGenerator>(serviceProvider => new OpenGaussUpdateSqlGenerator(
                    serviceProvider.GetRequiredService<UpdateSqlGeneratorDependencies>(),
                    CompatibilityMode))
                .TryAdd<IModificationCommandBatchFactory, OpenGaussModificationCommandBatchFactory>()
                .TryAdd<IValueGeneratorSelector, OpenGaussValueGeneratorSelector>()
                .TryAdd<IQuerySqlGeneratorFactory>(serviceProvider => new OpenGaussQuerySqlGeneratorFactory(
                    serviceProvider.GetRequiredService<QuerySqlGeneratorDependencies>(),
                    CompatibilityMode))
                .TryAdd<IQueryableMethodTranslatingExpressionVisitorFactory, OpenGaussQueryableMethodTranslatingExpressionVisitorFactory>()
                .TryAdd<IRelationalSqlTranslatingExpressionVisitorFactory, OpenGaussSqlTranslatingExpressionVisitorFactory>()
                .TryAdd<IMethodCallTranslatorProvider>(serviceProvider => new OpenGaussMethodCallTranslatorProvider(
                    serviceProvider.GetRequiredService<RelationalMethodCallTranslatorProviderDependencies>(),
                    CompatibilityMode))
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
