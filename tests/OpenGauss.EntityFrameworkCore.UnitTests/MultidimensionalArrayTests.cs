using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class MultidimensionalArrayTests
    {
        [Fact]
        public void Rectangular_array_mapping_and_literal_are_supported()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var source = context.GetService<IRelationalTypeMappingSource>();
            var mapping = source.FindMapping(typeof(int[,]));

            Assert.NotNull(mapping);
            Assert.Equal("integer[]", mapping!.StoreType);
            using var command = new OpenGaussCommand();
            var parameter = Assert.IsType<OpenGaussParameter>(
                mapping.CreateParameter(command, "@matrix", new int[,] { { 1, 2 }, { 3, 4 } }));
            Assert.Equal("integer[]", parameter.DataTypeName);
            Assert.Equal(
                "ARRAY[[1,2],[3,4]]::integer[]",
                mapping.GenerateSqlLiteral(new int[,] { { 1, 2 }, { 3, 4 } }));

            Assert.Null(source.FindMapping(typeof(int[,]), "bigint[]"));
        }

        [Fact]
        public void Rectangular_array_property_builds_model_and_ddl()
        {
            using var context = new MatrixContext();
            var property = context.Model.FindEntityType(typeof(MatrixItem))!
                .FindProperty(nameof(MatrixItem.Numbers))!;
            Assert.Equal("integer[]", property.GetColumnType());
            var script = context.Database.GenerateCreateScript();
            Assert.Contains("integer[]", script, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Names", script, StringComparison.Ordinal);
        }

        private sealed class MatrixContext : DbContext
        {
            public MatrixContext()
                : base(new DbContextOptionsBuilder<MatrixContext>()
                    .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG))
                    .Options)
            {
            }

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<MatrixItem>(entity =>
                {
                    entity.ToTable("MatrixItems");
                    entity.Property(item => item.Numbers).HasColumnName("Numbers");
                    entity.Property(item => item.Names).HasColumnName("Names");
                });
            }
        }

        private sealed class MatrixItem
        {
            public int Id { get; set; }
            public int[,] Numbers { get; set; } = new int[0, 0];
            public string?[,] Names { get; set; } = new string?[0, 0];
        }
    }
}
