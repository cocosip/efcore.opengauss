using System;
using System.Data;
using System.Numerics;
using System.Linq;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class UpdateAndConversionTests
    {
        [Theory]
        [MemberData(nameof(QuerySqlTests.Modes), MemberType = typeof(QuerySqlTests))]
        public void Nextval_sequence_operation_uses_mode_quotes_and_escapes_single_quotes(
            OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var generator = context.GetService<IUpdateSqlGenerator>();
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            var sql = generator.GenerateObtainNextSequenceValueOperation("my'seq", "s");
            Assert.Equal($"nextval('{quote}s{quote}.{quote}my''seq{quote}')", sql);
        }

        [Fact]
        public void Converter_round_trips_through_the_provider_mapping()
        {
            using var context = new ConversionContext();
            var entity = context.Model.FindEntityType(typeof(ConvertedEntity))!;
            var property = entity.FindProperty(nameof(ConvertedEntity.TextAsInt))!;
            var mapping = context.GetService<IRelationalTypeMappingSource>().FindMapping(property)!;
            Assert.Equal("integer", mapping.StoreType);
            Assert.Equal(DbType.Int32, mapping.DbType);
            Assert.NotNull(mapping.Converter);

            using var command = new OpenGaussCommand();
            var parameter = Assert.IsType<OpenGaussParameter>(
                mapping.CreateParameter(command, "@converted", "42"));
            Assert.Equal(42, parameter.Value);
            Assert.Equal(DbType.Int32, parameter.DbType);
            Assert.Equal("integer", parameter.DataTypeName);

            var readBack = mapping.Converter!.ConvertFromProvider(42);
            Assert.Equal("42", readBack);
        }

        [Fact]
        public void Unsupported_clr_type_fails_model_validation_clearly()
        {
            using var context = new UnsupportedTypeContext();
            var exception = Assert.Throws<InvalidOperationException>(() => _ = context.Model);
            Assert.Contains("BigInteger", exception.Message, StringComparison.Ordinal);
        }

        [Fact]
        public void Update_sql_generator_emits_mode_quoted_cud_with_named_parameters()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.B, viaCallback: true);
            var generator = context.GetService<IUpdateSqlGenerator>();
            var table = context.Model.GetRelationalModel().Tables.Single(t => t.Name == "Blogs");
            var entity = context.Model.FindEntityType(typeof(Blog))!;
            var idProperty = entity.FindProperty(nameof(Blog.Id))!;
            var nameProperty = entity.FindProperty(nameof(Blog.Name))!;
            var idMapping = idProperty.GetRelationalTypeMapping();
            var nameMapping = nameProperty.GetRelationalTypeMapping();
            var counter = 0;
            string NextParameter() => $"p{counter++}";

            ModificationCommand Command(params ColumnModificationParameters[] columns)
            {
                var command = new ModificationCommand(new ModificationCommandParameters(
                    table, sensitiveLoggingEnabled: false, generateParameterName: NextParameter));
                foreach (var column in columns)
                {
                    command.AddColumnModification(column with { GenerateParameterName = NextParameter });
                }

                return command;
            }

            var insert = Command(
                new ColumnModificationParameters("Id", 0, 0, idProperty, "integer", idMapping,
                    read: true, write: false, key: true, condition: false, sensitiveLoggingEnabled: false, isNullable: false),
                new ColumnModificationParameters("Name", null, "seed", nameProperty, "character varying(100)", nameMapping,
                    read: false, write: true, key: false, condition: false, sensitiveLoggingEnabled: false, isNullable: false));
            var insertSql = new StringBuilder();
            var insertMapping = generator.AppendInsertOperation(insertSql, insert, 0);
            Assert.Contains("INSERT INTO `Blogs`", insertSql.ToString(), StringComparison.Ordinal);
            Assert.Contains("`Name`", insertSql.ToString(), StringComparison.Ordinal);
            Assert.Contains("@p", insertSql.ToString(), StringComparison.Ordinal);
            Assert.Contains("RETURNING `Id`", insertSql.ToString(), StringComparison.Ordinal);
            Assert.Equal(ResultSetMapping.LastInResultSet, insertMapping);

            var update = Command(
                new ColumnModificationParameters("Id", 1, 1, idProperty, "integer", idMapping,
                    read: false, write: false, key: true, condition: true, sensitiveLoggingEnabled: false, isNullable: false),
                new ColumnModificationParameters("Name", "old", "new", nameProperty, "character varying(100)", nameMapping,
                    read: false, write: true, key: false, condition: false, sensitiveLoggingEnabled: false, isNullable: false));
            var updateSql = new StringBuilder();
            generator.AppendUpdateOperation(updateSql, update, 0);
            Assert.Contains("UPDATE `Blogs`", updateSql.ToString(), StringComparison.Ordinal);
            Assert.Contains("SET `Name` = @p", updateSql.ToString(), StringComparison.Ordinal);
            Assert.Contains("WHERE `Id` = @p", updateSql.ToString(), StringComparison.Ordinal);

            var delete = Command(
                new ColumnModificationParameters("Id", 1, 1, idProperty, "integer", idMapping,
                    read: false, write: false, key: true, condition: true, sensitiveLoggingEnabled: false, isNullable: false));
            var deleteSql = new StringBuilder();
            generator.AppendDeleteOperation(deleteSql, delete, 0);
            Assert.Contains("DELETE FROM `Blogs`", deleteSql.ToString(), StringComparison.Ordinal);
            Assert.Contains("WHERE `Id` = @p", deleteSql.ToString(), StringComparison.Ordinal);
        }

        private sealed class ConvertedEntity
        {
            public int Id { get; set; }
            public string TextAsInt { get; set; } = string.Empty;
        }

        private sealed class UnsupportedEntity
        {
            public int Id { get; set; }
            public BigInteger Value { get; set; }
        }

        private sealed class ConversionContext : DbContext
        {
            protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
                => optionsBuilder.UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG));

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<ConvertedEntity>()
                    .Property(e => e.TextAsInt)
                    .HasConversion<int>();
        }

        private sealed class UnsupportedTypeContext : DbContext
        {
            public DbSet<UnsupportedEntity> Entities => Set<UnsupportedEntity>();

            protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
                => optionsBuilder.UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG));
        }
    }
}
