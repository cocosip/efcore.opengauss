using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using OpenGauss.EntityFrameworkCore.Design;
using OpenGauss.EntityFrameworkCore.Infrastructure;
using OpenGauss.EntityFrameworkCore.Internal;
using OpenGauss.EntityFrameworkCore.Metadata;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class OptionsAndMappingsTests
    {
        private static readonly OpenGaussCompatibilityMode[] ConcreteModes =
        [
            OpenGaussCompatibilityMode.PG,
            OpenGaussCompatibilityMode.A,
            OpenGaussCompatibilityMode.B,
            OpenGaussCompatibilityMode.C,
            OpenGaussCompatibilityMode.D
        ];

        [Theory]
        [MemberData(nameof(Modes))]
        public void UseOpenGauss_derives_explicit_mode_from_callback(OpenGaussCompatibilityMode mode)
        {
            var options = new DbContextOptionsBuilder()
                .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.Auto), o => o.CompatibilityMode(mode))
                .Options;

            var extension = options.FindExtension<OpenGaussOptionsExtension>();
            Assert.NotNull(extension);
            Assert.Equal(mode, extension!.CompatibilityMode);
            Assert.Contains($"CompatibilityMode={mode}", extension.Info.LogFragment, StringComparison.Ordinal);
            using var context = new TestContext(mode, viaCallback: true);
            Assert.True(context.Database.IsOpenGauss());

            var debugInfo = new Dictionary<string, string>();
            extension.Info.PopulateDebugInfo(debugInfo);
            Assert.Equal(mode.ToString(), debugInfo["OpenGauss.EntityFrameworkCore:CompatibilityMode"]);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void UseOpenGauss_derives_mode_from_connection_string(OpenGaussCompatibilityMode mode)
        {
            var options = new DbContextOptionsBuilder()
                .UseOpenGauss(TestContext.ConnectionString(mode))
                .Options;

            Assert.Equal(mode, options.FindExtension<OpenGaussOptionsExtension>()!.CompatibilityMode);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void UseOpenGauss_derives_mode_from_supplied_connection(OpenGaussCompatibilityMode mode)
        {
            var options = new DbContextOptionsBuilder()
                .UseOpenGauss(new OpenGaussConnection(TestContext.ConnectionString(mode)))
                .Options;

            Assert.Equal(mode, options.FindExtension<OpenGaussOptionsExtension>()!.CompatibilityMode);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void UseOpenGauss_accepts_data_source_and_creates_connections_from_it(OpenGaussCompatibilityMode mode)
        {
            using var dataSource = new OpenGaussDataSourceBuilder(TestContext.ConnectionString(mode)).Build();
            var options = new DbContextOptionsBuilder()
                .UseOpenGauss(dataSource)
                .Options;
            var extension = options.FindExtension<OpenGaussOptionsExtension>()!;

            Assert.Same(dataSource, extension.DataSource);
            Assert.Equal(mode, extension.CompatibilityMode);

            using (var context = new DbContext(options))
            {
                var connection = context.Database.GetDbConnection();
                Assert.IsType<OpenGaussConnection>(connection);
                Assert.Equal(ConnectionState.Closed, connection.State);
            }

            using var replacement = dataSource.CreateConnection();
            Assert.Equal(ConnectionState.Closed, replacement.State);
        }

        [Fact]
        public void UseOpenGauss_validates_and_replaces_data_source()
        {
            Assert.Throws<ArgumentNullException>(() =>
                new DbContextOptionsBuilder().UseOpenGauss((OpenGaussDataSource)null!));

            using var dataSource = new OpenGaussDataSourceBuilder(
                TestContext.ConnectionString(OpenGaussCompatibilityMode.PG)).Build();
            var options = new DbContextOptionsBuilder()
                .UseOpenGauss(dataSource)
                .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.B))
                .Options;
            var extension = options.FindExtension<OpenGaussOptionsExtension>()!;
            Assert.Null(extension.DataSource);
            Assert.Equal(OpenGaussCompatibilityMode.B, extension.CompatibilityMode);
        }

        [Fact]
        public void MaxBatchSize_is_opt_in_and_validated()
        {
            var defaultOptions = new DbContextOptionsBuilder()
                .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG))
                .Options;
            Assert.Null(defaultOptions.FindExtension<OpenGaussOptionsExtension>()!.MaxBatchSize);

            var batchedOptions = new DbContextOptionsBuilder()
                .UseOpenGauss(
                    TestContext.ConnectionString(OpenGaussCompatibilityMode.PG),
                    options => options.MaxBatchSize(25))
                .Options;
            Assert.Equal(25, batchedOptions.FindExtension<OpenGaussOptionsExtension>()!.MaxBatchSize);

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new DbContextOptionsBuilder().UseOpenGauss(
                    TestContext.ConnectionString(OpenGaussCompatibilityMode.PG),
                    options => options.MaxBatchSize(0)));
        }

        [Fact]
        public void UseOpenGauss_defaults_to_pg_for_auto()
        {
            var options = new DbContextOptionsBuilder()
                .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.Auto))
                .Options;
            Assert.Equal(OpenGaussCompatibilityMode.PG, options.FindExtension<OpenGaussOptionsExtension>()!.CompatibilityMode);
        }

        [Fact]
        public void CompatibilityMode_is_immutable_and_validated()
        {
            var builder = new DbContextOptionsBuilder();
            builder.UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.Auto), o =>
            {
                o.CompatibilityMode(OpenGaussCompatibilityMode.B);
                o.CommandTimeout(17);
            });
            var options = builder.Options;
            var extension = options.FindExtension<OpenGaussOptionsExtension>()!;
            Assert.Equal(OpenGaussCompatibilityMode.B, extension.CompatibilityMode);
            Assert.Equal(17, extension.CommandTimeout);

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new DbContextOptionsBuilder().UseOpenGauss(
                    TestContext.ConnectionString(OpenGaussCompatibilityMode.Auto),
                    o => o.CompatibilityMode(OpenGaussCompatibilityMode.Auto)));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new DbContextOptionsBuilder().UseOpenGauss(
                    TestContext.ConnectionString(OpenGaussCompatibilityMode.Auto),
                    o => o.CompatibilityMode((OpenGaussCompatibilityMode)999)));
        }

        [Fact]
        public void Service_provider_key_includes_mode()
        {
            var pg = new DbContextOptionsBuilder()
                .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG)).Options
                .FindExtension<OpenGaussOptionsExtension>()!;
            var pg2 = new DbContextOptionsBuilder()
                .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG)).Options
                .FindExtension<OpenGaussOptionsExtension>()!;
            var b = new DbContextOptionsBuilder()
                .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.B)).Options
                .FindExtension<OpenGaussOptionsExtension>()!;

            Assert.True(pg.Info.ShouldUseSameServiceProvider(pg2.Info));
            Assert.False(pg.Info.ShouldUseSameServiceProvider(b.Info));
            Assert.Equal(pg.CompatibilityMode.GetHashCode(), pg.Info.GetServiceProviderHashCode());
            Assert.Equal(b.CompatibilityMode.GetHashCode(), b.Info.GetServiceProviderHashCode());
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Sql_generation_helper_uses_mode_identifier_quotes(OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var helper = context.GetService<ISqlGenerationHelper>();
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";

            Assert.Equal($"{quote}a{quote}{quote}b{quote}", helper.DelimitIdentifier("a" + quote + "b"));
            Assert.Equal($"{quote}schema{quote}.{quote}table{quote}",
                helper.DelimitIdentifier("table", "schema"));

            var builder = new System.Text.StringBuilder();
            helper.DelimitIdentifier(builder, "x" + quote + "y");
            Assert.Equal($"{quote}x{quote}{quote}y{quote}", builder.ToString());
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Create_script_is_mode_aware_and_uses_serial_keys(OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var script = context.GetService<IRelationalDatabaseCreator>().GenerateCreateScript();
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";

            Assert.Contains($"{quote}Blogs{quote}", script, StringComparison.Ordinal);
            Assert.Contains($"{quote}Posts{quote}", script, StringComparison.Ordinal);
            Assert.Contains("serial", script, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("bigserial", script, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("numeric(20,0)", script, StringComparison.OrdinalIgnoreCase);
            if (mode != OpenGaussCompatibilityMode.B)
            {
                Assert.DoesNotContain("`Blogs`", script, StringComparison.Ordinal);
            }
        }

        [Fact]
        public void Type_mappings_match_contract()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var model = context.Model;
            var blog = model.FindEntityType(typeof(Blog))!;
            var post = model.FindEntityType(typeof(Post))!;

            var idMapping = blog.FindProperty(nameof(Blog.Id))!.GetRelationalTypeMapping();
            Assert.Equal("integer", idMapping.StoreType);
            Assert.Equal(
                OpenGaussValueGenerationStrategyConventionSerial(),
                blog.FindProperty(nameof(Blog.Id))![OpenGaussAnnotationNames.ValueGenerationStrategy]);

            var bigMapping = post.FindProperty(nameof(Post.Id))!.GetRelationalTypeMapping();
            Assert.Equal("bigint", bigMapping.StoreType);

            var unsigned = post.FindProperty(nameof(Post.Big))!.GetRelationalTypeMapping();
            Assert.Equal("numeric(20,0)", unsigned.StoreType);
            Assert.Equal(System.Data.DbType.Decimal, unsigned.DbType);

            Assert.Equal("character varying(100)", blog.FindProperty(nameof(Blog.Name))!.GetRelationalTypeMapping().StoreType);
            Assert.Equal("bytea", blog.FindProperty(nameof(Blog.Blob))!.GetRelationalTypeMapping().StoreType);
            Assert.Equal("uuid", blog.FindProperty(nameof(Blog.Key))!.GetRelationalTypeMapping().StoreType);

            var tag = model.FindEntityType(typeof(Tag))!;
            Assert.Equal("smallint", tag.FindProperty(nameof(Tag.Id))!.GetRelationalTypeMapping().StoreType);
            Assert.Equal(ValueGenerated.OnAdd, post.FindProperty(nameof(Post.Id))!.ValueGenerated);

            var helper = context.GetService<ISqlGenerationHelper>();
            var unsignedLiteral = unsigned.GenerateSqlLiteral(ulong.MaxValue);
            Assert.Equal("18446744073709551615", unsignedLiteral);
            Assert.Contains("numeric", unsigned.StoreType, StringComparison.Ordinal);
        }

        [Fact]
        public void Design_time_services_resolve_and_generate_mode_aware_configuration()
        {
            var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
            services.AddLogging();
            services.AddEntityFrameworkDesignTimeServices();
            new OpenGaussDesignTimeServices().ConfigureDesignTimeServices(services);
            using var provider = services.BuildServiceProvider();

            var factory = provider.GetService<Microsoft.EntityFrameworkCore.Scaffolding.IDatabaseModelFactory>();
            var generator = provider.GetService<Microsoft.EntityFrameworkCore.Scaffolding.IProviderConfigurationCodeGenerator>();
            Assert.NotNull(factory);
            Assert.NotNull(generator);

            var connectionString = TestContext.ConnectionString(OpenGaussCompatibilityMode.B);
            var fragment = generator!.GenerateUseProvider(connectionString, null);
            var closure = Assert.IsType<Microsoft.EntityFrameworkCore.Design.NestedClosureCodeFragment>(fragment.Arguments[1]);
            Assert.Equal("options", closure.Parameter);
            Assert.Equal(nameof(OpenGaussDbContextOptionsBuilder.CompatibilityMode), closure.MethodCalls[0].Method);
            Assert.Equal(OpenGaussCompatibilityMode.B, closure.MethodCalls[0].Arguments[0]);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Identifier_escaping_handles_embedded_quotes_and_reserved_words(
            OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var helper = context.GetService<Microsoft.EntityFrameworkCore.Storage.ISqlGenerationHelper>();
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            var embedded = "a" + quote + "b";

            Assert.Equal($"{quote}a{quote}{quote}b{quote}", helper.DelimitIdentifier(embedded));
            Assert.Equal($"{quote}select{quote}", helper.DelimitIdentifier("select"));
            Assert.Equal($"{quote}MyTable{quote}", helper.DelimitIdentifier("MyTable"));
            Assert.Equal(
                $"{quote}s{quote}.{quote}{quote}{quote}{quote}",
                helper.DelimitIdentifier(quote, "s"));
            Assert.Equal($"{quote}s{quote}.{quote}t{quote}", helper.DelimitIdentifier("t", "s"));

            var builder = new System.Text.StringBuilder("prefix:");
            helper.DelimitIdentifier(builder, embedded);
            Assert.Equal($"prefix:{quote}a{quote}{quote}b{quote}", builder.ToString());
        }

        [Fact]
        public void Command_timeout_history_table_and_query_options_propagate()
        {
            var connectionString = TestContext.ConnectionString(OpenGaussCompatibilityMode.PG);
            var options = new DbContextOptionsBuilder()
                .UseOpenGauss(connectionString, builder => builder
                    .CommandTimeout(17)
                    .MigrationsHistoryTable("History", "app")
                    .UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)
                    .UseRelationalNulls())
                .Options;
            using var context = new DbContext(options);

            var contextOptions = context.GetService<IDbContextOptions>();
            var extension = contextOptions.FindExtension<OpenGaussOptionsExtension>()!;
            Assert.Equal(connectionString, extension.ConnectionString);
            var relational = contextOptions.Extensions
                .OfType<RelationalOptionsExtension>()
                .Single();
            Assert.Equal(17, relational.CommandTimeout);
            Assert.Equal(QuerySplittingBehavior.SplitQuery, relational.QuerySplittingBehavior);
            Assert.True(relational.UseRelationalNulls);
            Assert.Equal(17, context.GetService<IRelationalConnection>().CommandTimeout);

            var history = context.GetService<IHistoryRepository>();
            Assert.Contains("\"app\".\"History\"", history.GetCreateScript(), StringComparison.Ordinal);
        }

        [Fact]
        public void Relational_connection_declares_ambient_transaction_support()
        {
            var options = new DbContextOptionsBuilder()
                .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG))
                .Options;
            using var context = new DbContext(options);
            var connection = context.GetService<IRelationalConnection>();
            PropertyInfo? property = null;
            for (var type = connection.GetType(); type is not null && property is null; type = type.BaseType)
            {
                property = type.GetProperty(
                    "SupportsAmbientTransactions",
                    BindingFlags.Instance | BindingFlags.NonPublic);
            }

            Assert.NotNull(property);
            Assert.True((bool)property!.GetValue(connection)!);
        }

        [Fact]
        public void Model_identifier_length_matches_openGauss_limit_and_truncates_constraints()
        {
            var options = new DbContextOptionsBuilder<LongIdentifierContext>()
                .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG))
                .Options;
            using var context = new LongIdentifierContext(options);
            Assert.Equal(63, context.Model.GetMaxIdentifierLength());
            var foreignKeys = context.Model.GetEntityTypes()
                .SelectMany(entityType => entityType.GetForeignKeys())
                .ToList();
            Assert.Equal(2, foreignKeys.Count);
            var names = foreignKeys.Select(foreignKey => foreignKey.GetConstraintName()).ToList();
            Assert.All(names, name => Assert.True(name is not null && name.Length <= 63));
            Assert.Equal(names.Count, names.Distinct().Count());
        }

        private sealed class LongIdentifierContext(DbContextOptions<LongIdentifierContext> options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<LongIdentifierPrincipalOneEntityWithAnExtremelyLongName>()
                    .ToTable("OpenGaussLongIdentifierPrincipalOne");
                modelBuilder.Entity<LongIdentifierPrincipalTwoEntityWithAnExtremelyLongName>()
                    .ToTable("OpenGaussLongIdentifierPrincipalTwo");
                modelBuilder.Entity<LongIdentifierJoinEntityWithAnExtremelyLongName>(entity =>
                {
                    entity.ToTable("OpenGaussLongIdentifierJoinEntity");
                    entity.HasOne(item => item.One)
                        .WithMany()
                        .HasForeignKey(item => item.OneId);
                    entity.HasOne(item => item.Two)
                        .WithMany()
                        .HasForeignKey(item => item.TwoId);
                });
            }
        }

        private sealed class LongIdentifierPrincipalOneEntityWithAnExtremelyLongName
        {
            public int Id { get; set; }
        }

        private sealed class LongIdentifierPrincipalTwoEntityWithAnExtremelyLongName
        {
            public int Id { get; set; }
        }

        private sealed class LongIdentifierJoinEntityWithAnExtremelyLongName
        {
            public int Id { get; set; }
            public int OneId { get; set; }
            public int TwoId { get; set; }
            public LongIdentifierPrincipalOneEntityWithAnExtremelyLongName One { get; set; } = null!;
            public LongIdentifierPrincipalTwoEntityWithAnExtremelyLongName Two { get; set; } = null!;
        }

        [Fact]
        public void Has_tables_query_is_scoped_to_tables_in_current_schemas()
        {
            Assert.Contains(
                "n.nspname = ANY(current_schemas(false))",
                OpenGauss.EntityFrameworkCore.Storage.OpenGaussDatabaseCreator.HasTablesSql,
                StringComparison.Ordinal);
            Assert.Contains(
                "c.relkind IN ('r', 'p')",
                OpenGauss.EntityFrameworkCore.Storage.OpenGaussDatabaseCreator.HasTablesSql,
                StringComparison.Ordinal);
            Assert.DoesNotContain(
                "'pg_catalog'",
                OpenGauss.EntityFrameworkCore.Storage.OpenGaussDatabaseCreator.HasTablesSql,
                StringComparison.Ordinal);
        }

        private static string OpenGaussValueGenerationStrategyConventionSerial()
            => OpenGauss.EntityFrameworkCore.Metadata.Conventions.OpenGaussValueGenerationStrategyConvention.SerialStrategy;

        public static TheoryData<OpenGaussCompatibilityMode> Modes => new(ConcreteModes);
    }
}
