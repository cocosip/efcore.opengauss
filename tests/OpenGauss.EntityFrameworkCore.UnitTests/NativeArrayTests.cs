using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public enum ArrayColor
    {
        Red,
        Green
    }

    public sealed class ArrayEntity
    {
        public int Id { get; set; }
        public int[] Values { get; set; } = [];
        public string[] Names { get; set; } = [];
        public Guid[] Keys { get; set; } = [];
        public string[] Labels { get; set; } = [];
        public int?[] NullableValues { get; set; } = [];
        public ArrayColor[] Colors { get; set; } = [];
        public DateOnly[] Dates { get; set; } = [];
    }

    public sealed class ArrayContext : DbContext
    {
        private readonly OpenGaussCompatibilityMode _mode;

        public ArrayContext(OpenGaussCompatibilityMode mode)
            => _mode = mode;

        public DbSet<ArrayEntity> Entities => Set<ArrayEntity>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseOpenGauss(
                TestContext.ConnectionString(OpenGaussCompatibilityMode.Auto),
                options => options.CompatibilityMode(_mode));

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<ArrayEntity>()
                .Property(e => e.Labels)
                .HasColumnType("character varying(20)[]");
    }

    public sealed class NativeArrayTests
    {
        public static TheoryData<OpenGaussCompatibilityMode> Modes
            => OptionsAndMappingsTests.Modes;

        [Fact]
        public void Store_type_only_array_lookup_resolves_primitive_element_types()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var source = context.GetService<IRelationalTypeMappingSource>();
            Assert.Equal(typeof(int[]), source.FindMapping("integer[]")?.ClrType);
            Assert.Equal("integer[]", source.FindMapping("integer[]")?.StoreType);
            Assert.Equal(typeof(string[]), source.FindMapping("character varying(20)[]")?.ClrType);
            Assert.Equal("character varying(20)[]", source.FindMapping("character varying(20)[]")?.StoreType);
            Assert.Equal(typeof(Guid[]), source.FindMapping("uuid[]")?.ClrType);
            Assert.Null(source.FindMapping("integer[][]"));
            Assert.Null(source.FindMapping("bytea[]"));
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Primitive_array_columns_map_and_generate_mode_aware_ddl(OpenGaussCompatibilityMode mode)
        {
            using var context = new ArrayContext(mode);
            var entity = context.Model.FindEntityType(typeof(ArrayEntity))!;
            Assert.True(entity.FindProperty(nameof(ArrayEntity.Values))!.IsPrimitiveCollection);
            Assert.Equal("integer[]", entity.FindProperty(nameof(ArrayEntity.Values))!.GetRelationalTypeMapping().StoreType);
            Assert.Equal("text[]", entity.FindProperty(nameof(ArrayEntity.Names))!.GetRelationalTypeMapping().StoreType);
            Assert.Equal("uuid[]", entity.FindProperty(nameof(ArrayEntity.Keys))!.GetRelationalTypeMapping().StoreType);
            var labels = entity.FindProperty(nameof(ArrayEntity.Labels))!.GetRelationalTypeMapping();
            Assert.Equal("character varying(20)[]", labels.StoreType);
            var nullableValues = entity.FindProperty(nameof(ArrayEntity.NullableValues))!;
            Assert.True(nullableValues.IsPrimitiveCollection);
            Assert.Equal("integer[]", nullableValues.GetRelationalTypeMapping().StoreType);
            var colors = entity.FindProperty(nameof(ArrayEntity.Colors))!;
            var colorsMapping = colors.GetRelationalTypeMapping();
            Assert.Equal("integer[]", colorsMapping.StoreType);
            Assert.Equal(typeof(ArrayColor[]), colorsMapping.ClrType);
            Assert.NotNull(colorsMapping.Converter);
            Assert.Equal(typeof(int[]), colorsMapping.Converter!.ProviderClrType);
            var dates = entity.FindProperty(nameof(ArrayEntity.Dates))!;
            var datesMapping = dates.GetRelationalTypeMapping();
            Assert.Equal(typeof(DateOnly[]), datesMapping.ClrType);
            if (mode == OpenGaussCompatibilityMode.A)
            {
                Assert.NotNull(datesMapping.Converter);
                Assert.Equal(typeof(DateTime[]), datesMapping.Converter!.ProviderClrType);
                Assert.Equal("timestamp without time zone[]", datesMapping.StoreType);
            }
            else
            {
                Assert.Null(datesMapping.Converter);
                Assert.Equal("date[]", datesMapping.StoreType);
            }

            var script = context.Database.GenerateCreateScript();
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            Assert.Contains($"{quote}Values{quote} integer[] NOT NULL", script, StringComparison.Ordinal);
            Assert.Contains($"{quote}Names{quote} text[] NOT NULL", script, StringComparison.Ordinal);
            Assert.Contains($"{quote}Keys{quote} uuid[] NOT NULL", script, StringComparison.Ordinal);
            Assert.Contains($"{quote}Labels{quote} character varying(20)[] NOT NULL", script, StringComparison.Ordinal);
            Assert.Contains($"{quote}NullableValues{quote} integer[] NOT NULL", script, StringComparison.Ordinal);
            Assert.Contains($"{quote}Colors{quote} integer[] NOT NULL", script, StringComparison.Ordinal);

            var labelsMapping = entity.FindProperty(nameof(ArrayEntity.Labels))!.GetRelationalTypeMapping();
            using var command = new OpenGaussCommand();
            var labelsParameter = Assert.IsType<OpenGaussParameter>(
                labelsMapping.CreateParameter(command, "@labels", new[] { "ab", "cd" }));
            Assert.Equal("character varying(20)[]", labelsParameter.DataTypeName);
            var nullableParameter = Assert.IsType<OpenGaussParameter>(
                nullableValues.GetRelationalTypeMapping().CreateParameter(
                    command,
                    "@nullable",
                    new int?[] { 1, null }));
            Assert.Equal("integer[]", nullableParameter.DataTypeName);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Primitive_array_queries_use_unnest_and_preserve_array_projection(OpenGaussCompatibilityMode mode)
        {
            using var context = new ArrayContext(mode);
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            var value = 2;
            var name = "a";

            var containsSql = context.Entities
                .Where(e => e.Values.Contains(value) && e.Names.Contains(name))
                .ToQueryString();
            Assert.Contains("FROM unnest(", containsSql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("WITH ORDINALITY", containsSql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains($"{quote}Values{quote}", containsSql, StringComparison.Ordinal);
            Assert.Contains($"{quote}Names{quote}", containsSql, StringComparison.Ordinal);
            Assert.Contains("@", containsSql, StringComparison.Ordinal);
            Assert.DoesNotContain("$1", containsSql, StringComparison.Ordinal);

            var projectionSql = context.Entities
                .Select(e => new { e.Values, e.Names })
                .ToQueryString();
            Assert.Contains($"{quote}Values{quote}", projectionSql, StringComparison.Ordinal);
            Assert.Contains($"{quote}Names{quote}", projectionSql, StringComparison.Ordinal);
        }
    }
}
