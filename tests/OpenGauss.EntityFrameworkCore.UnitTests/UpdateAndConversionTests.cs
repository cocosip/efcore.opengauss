using System;
using System.Data;
using System.Numerics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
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
