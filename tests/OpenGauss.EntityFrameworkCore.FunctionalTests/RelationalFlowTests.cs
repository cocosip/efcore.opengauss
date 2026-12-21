using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGauss.EntityFrameworkCore.Internal;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.FunctionalTests
{
    public sealed class RelationalFlowTests
    {
        public static TheoryData<OpenGaussCompatibilityMode> Modes
            => new(
                OpenGaussCompatibilityMode.PG,
                OpenGaussCompatibilityMode.A,
                OpenGaussCompatibilityMode.B,
                OpenGaussCompatibilityMode.C,
                OpenGaussCompatibilityMode.D);

        [Theory]
        [MemberData(nameof(Modes))]
        public void Six_model_families_build_and_generate_mode_aware_ddl(OpenGaussCompatibilityMode mode)
        {
            using var context = new FunctionalContext(mode, viaCallback: true);
            var model = context.Model;
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";

            Assert.NotNull(model.FindEntityType(typeof(Author)));
            Assert.NotNull(model.FindEntityType(typeof(Passport)));
            Assert.NotNull(model.FindEntityType(typeof(Book)));
            Assert.NotNull(model.FindEntityType(typeof(Tag)));
            Assert.NotNull(model.FindEntityType(typeof(Article)));
            Assert.NotNull(model.FindEntityType(typeof(Video)));
            Assert.Equal("Publications", model.FindEntityType(typeof(Article))!.GetTableName());
            Assert.Equal("Publications", model.FindEntityType(typeof(Video))!.GetTableName());
            Assert.Contains(model.GetEntityTypes(), e => e.ClrType == typeof(Address) && e.IsOwned());

            var book = model.FindEntityType(typeof(Book))!;
            var authorFk = book.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(Author));
            Assert.Equal(DeleteBehavior.Cascade, authorFk.DeleteBehavior);
            Assert.Contains(book.GetIndexes(), i => i.IsUnique == false && i.GetFilter() == "1 = 1");
            var tag = model.FindEntityType(typeof(Tag))!;
            Assert.Contains(tag.GetIndexes(), i => i.IsUnique);
            Assert.NotNull(model.FindEntityType("BookTag") ?? model.GetEntityTypes()
                .FirstOrDefault(e => e.GetTableName() == "BookTag"));

            var script = context.GetService<IRelationalDatabaseCreator>().GenerateCreateScript();
            Assert.Contains($"CREATE TABLE {quote}Authors{quote}", script, StringComparison.Ordinal);
            Assert.Contains($"CREATE TABLE {quote}Books{quote}", script, StringComparison.Ordinal);
            Assert.Contains($"CREATE TABLE {quote}Tags{quote}", script, StringComparison.Ordinal);
            Assert.Contains($"CREATE TABLE {quote}Publications{quote}", script, StringComparison.Ordinal);
            Assert.Contains($"{quote}Id{quote} serial", script, StringComparison.Ordinal);
            Assert.Contains($"{quote}address_city{quote}", script, StringComparison.Ordinal);
            Assert.Contains($"{quote}kind{quote}", script, StringComparison.Ordinal);
            Assert.Contains("character varying(200)", script, StringComparison.Ordinal);
            Assert.Contains("numeric(4,2)", script, StringComparison.Ordinal);
            Assert.Contains("DEFAULT", script, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("FOREIGN KEY", script, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("CREATE INDEX", script, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("CREATE UNIQUE INDEX", script, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("ON DELETE CASCADE", script, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("COMMENT ON TABLE", script, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("COMMENT ON COLUMN", script, StringComparison.OrdinalIgnoreCase);
            if (mode == OpenGaussCompatibilityMode.B)
            {
                Assert.DoesNotContain("\"Authors\"", script, StringComparison.Ordinal);
            }
            else
            {
                Assert.DoesNotContain("`Authors`", script, StringComparison.Ordinal);
            }
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Options_flow_resolves_provider_services_and_connection_ownership(OpenGaussCompatibilityMode mode)
        {
            using var context = new FunctionalContext(mode, viaCallback: true);
            var extension = context.GetService<IDbContextOptions>().FindExtension<OpenGaussOptionsExtension>();
            Assert.NotNull(extension);
            Assert.Equal("OpenGauss.EntityFrameworkCore", context.Database.ProviderName);
            Assert.True(context.Database.IsOpenGauss());
            Assert.Equal(23, context.Database.GetCommandTimeout());
            Assert.Equal(mode, extension!.CompatibilityMode);
            var strategy = context.Database.CreateExecutionStrategy();
            Assert.NotNull(strategy);

            var connection = context.Database.GetDbConnection();
            Assert.IsType<OpenGaussConnection>(connection);
            Assert.Equal(connection, context.Database.GetDbConnection());
            var builder = new OpenGaussConnectionStringBuilder(connection.ConnectionString);
            Assert.Equal(OpenGaussCompatibilityMode.Auto, builder.CompatibilityMode);

            using var supplied = new OpenGaussConnection(new OpenGaussConnectionStringBuilder
            {
                Host = "localhost",
                Database = "testdb",
                Username = "tester",
                Password = "secret",
                CompatibilityMode = mode
            }.ConnectionString);
            var options = new DbContextOptionsBuilder<PassThroughContext>()
                .UseOpenGauss(supplied, o => o.CompatibilityMode(mode))
                .Options;
            using var suppliedContext = new PassThroughContext(options);
            Assert.Same(supplied, suppliedContext.Database.GetDbConnection());
        }

        [Fact]
        public void Programmatic_migrations_model_generates_constraints_indexes_and_comments()
        {
            using var context = new FunctionalContext(OpenGaussCompatibilityMode.PG);
            var sql = context.GetService<IRelationalDatabaseCreator>().GenerateCreateScript();
            Assert.Contains("CONSTRAINT \"PK_Authors\" PRIMARY KEY", sql, StringComparison.Ordinal);
            Assert.Contains("CONSTRAINT \"PK_Books\" PRIMARY KEY", sql, StringComparison.Ordinal);
            Assert.Contains("IX_Books_Title", sql, StringComparison.Ordinal);
            Assert.Contains("IX_Tags_Label", sql, StringComparison.Ordinal);
            Assert.Contains("WHERE 1 = 1", sql, StringComparison.Ordinal);
        }

        [Fact]
        public void Generic_builder_overload_returns_typed_builder_and_preserves_connection_string()
        {
            var connectionString = new OpenGaussConnectionStringBuilder
            {
                Host = "localhost",
                Port = 5432,
                Database = "testdb",
                Username = "tester",
                Password = "secret",
                CompatibilityMode = OpenGaussCompatibilityMode.D
            }.ConnectionString;
            var builder = new DbContextOptionsBuilder<PassThroughContext>();
            var returned = builder.UseOpenGauss(connectionString);
            Assert.Same(builder, returned);
            var extension = builder.Options.FindExtension<OpenGaussOptionsExtension>();
            Assert.NotNull(extension);
            Assert.Equal(OpenGaussCompatibilityMode.D, extension!.CompatibilityMode);
            Assert.Equal(connectionString, extension.ConnectionString);

            using var context = new PassThroughContext(builder.Options);
            var connection = context.Database.GetDbConnection();
            Assert.Equal(connectionString, connection.ConnectionString);
            var parsed = new OpenGaussConnectionStringBuilder(connection.ConnectionString);
            Assert.Equal(OpenGaussCompatibilityMode.D, parsed.CompatibilityMode);
            Assert.Equal("testdb", parsed.Database);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Tph_owned_and_many_to_many_queries_translate_with_mode_quotes(OpenGaussCompatibilityMode mode)
        {
            using var context = new FunctionalContext(mode, viaCallback: true);
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";

            var tph = context.Articles
                .Where(a => a.Body != "empty")
                .ToQueryString();
            Assert.Contains($"{quote}Publications{quote}", tph, StringComparison.Ordinal);
            Assert.Contains($"{quote}kind{quote}", tph, StringComparison.Ordinal);
            Assert.Contains("Article", tph, StringComparison.Ordinal);

            var owned = context.Authors
                .Select(a => new { a.Address.City, a.Address.Street })
                .ToQueryString();
            Assert.Contains($"{quote}address_city{quote}", owned, StringComparison.Ordinal);
            Assert.Contains($"{quote}address_street{quote}", owned, StringComparison.Ordinal);

            var manyToMany = context.Books
                .Include(b => b.Tags)
                .ToQueryString();
            Assert.Contains($"{quote}BookTag{quote}", manyToMany, StringComparison.Ordinal);
            Assert.Contains($"{quote}Tags{quote}", manyToMany, StringComparison.Ordinal);
            Assert.Contains("INNER JOIN", manyToMany, StringComparison.OrdinalIgnoreCase);
        }

        private sealed class PassThroughContext : DbContext
        {
            public PassThroughContext(DbContextOptions options)
                : base(options)
            {
            }
        }
    }
}
