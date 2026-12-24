using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class JsonCollectionTests
    {
        [Fact]
        public void OwnsMany_ToJson_model_and_any_query_translate()
        {
            using var context = new OrderContext();
            var sql = context.Orders
                .Where(order => order.Lines.Any(line => line.Sku == "x"))
                .ToQueryString();
            Assert.Contains("jsonb_array_elements", sql, StringComparison.Ordinal);
            Assert.Contains("LATERAL", sql, StringComparison.Ordinal);
        }

        private sealed class OrderContext : DbContext
        {
            public DbSet<JsonOrder> Orders => Set<JsonOrder>();

            protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
                => optionsBuilder.UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG));

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<JsonOrder>(entity =>
                {
                    entity.ToTable("JsonOrders");
                    entity.HasKey(order => order.Id);
                    entity.OwnsMany(order => order.Lines, lines => lines.ToJson());
                });
            }
        }

        private sealed class JsonOrder
        {
            public int Id { get; set; }
            public string? Name { get; set; }
            public List<JsonLine> Lines { get; set; } = [];
        }

        private sealed class JsonLine
        {
            public string Sku { get; set; } = string.Empty;
            public int Quantity { get; set; }
        }
    }
}
