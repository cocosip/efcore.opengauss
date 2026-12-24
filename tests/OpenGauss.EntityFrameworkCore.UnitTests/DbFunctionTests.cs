using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class DbFunctionTests
    {
        [Fact]
        public void HasDbFunction_scalar_function_translates()
        {
            using var context = new FunctionContext();
            var sql = context.Items
                .Where(item => LiveFunctions.Add(item.Left, item.Right) == 3)
                .ToQueryString();
            Assert.Contains("\"gaussdb\".\"live_add\"", sql, StringComparison.Ordinal);
        }

        public static class LiveFunctions
        {
            public static int Add(int left, int right)
                => throw new NotSupportedException("Translated only.");
        }

        private sealed class FunctionContext : DbContext
        {
            public DbSet<FunctionItem> Items => Set<FunctionItem>();

            protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
                => optionsBuilder.UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG));

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<FunctionItem>(entity =>
                {
                    entity.ToTable("FunctionItems");
                    entity.HasKey(item => item.Id);
                });
                modelBuilder.HasDbFunction(typeof(LiveFunctions).GetMethod(nameof(LiveFunctions.Add))!)
                    .HasName("live_add")
                    .HasSchema("gaussdb");
            }
        }

        private sealed class FunctionItem
        {
            public int Id { get; set; }
            public int Left { get; set; }
            public int Right { get; set; }
        }
    }
}
