using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public abstract class Vehicle
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public sealed class Car : Vehicle
    {
        public int Doors { get; set; }
    }

    public sealed class Truck : Vehicle
    {
        public int Capacity { get; set; }
    }

    public sealed class Order
    {
        public int Id { get; set; }
        public string Number { get; set; } = string.Empty;
        public OrderDetails? Details { get; set; }
    }

    public sealed class OrderDetails
    {
        public int Id { get; set; }
        public string Notes { get; set; } = string.Empty;
    }

    public sealed class Address
    {
        public string City { get; set; } = string.Empty;
        public string? Zip { get; set; }
    }

    public sealed class Customer
    {
        public int Id { get; set; }
        public Address Address { get; set; } = new();
    }

    public sealed class TptContext : DbContext
    {
        public TptContext(OpenGaussCompatibilityMode mode)
            : base(CreateOptions(mode))
        {
        }

        public DbSet<Car> Cars => Set<Car>();
        public DbSet<Truck> Trucks => Set<Truck>();

        private static DbContextOptions<TptContext> CreateOptions(OpenGaussCompatibilityMode mode)
            => new DbContextOptionsBuilder<TptContext>()
                .UseOpenGauss(
                    TestContext.ConnectionString(OpenGaussCompatibilityMode.Auto),
                    builder => builder.CompatibilityMode(mode))
                .Options;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Vehicle>().UseTptMappingStrategy();
    }

    public sealed class SplitAndComplexContext : DbContext
    {
        public SplitAndComplexContext(OpenGaussCompatibilityMode mode)
            : base(CreateOptions(mode))
        {
        }

        public DbSet<Order> Orders => Set<Order>();
        public DbSet<Customer> Customers => Set<Customer>();

        private static DbContextOptions<SplitAndComplexContext> CreateOptions(OpenGaussCompatibilityMode mode)
            => new DbContextOptionsBuilder<SplitAndComplexContext>()
                .UseOpenGauss(
                    TestContext.ConnectionString(OpenGaussCompatibilityMode.Auto),
                    builder => builder.CompatibilityMode(mode))
                .Options;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().ToTable("Orders");
            modelBuilder.Entity<OrderDetails>().ToTable("Orders");
            modelBuilder.Entity<Order>()
                .HasOne(order => order.Details)
                .WithOne()
                .HasForeignKey<OrderDetails>(details => details.Id);
            modelBuilder.Entity<OrderDetails>().Property(details => details.Id).ValueGeneratedNever();
            modelBuilder.Entity<Customer>().ComplexProperty(customer => customer.Address);
        }
    }

    public sealed class TpcContext : DbContext
    {
        public TpcContext(OpenGaussCompatibilityMode mode)
            : base(CreateOptions(mode))
        {
        }

        public DbSet<Car> Cars => Set<Car>();
        public DbSet<Truck> Trucks => Set<Truck>();
        public DbSet<Vehicle> Vehicles => Set<Vehicle>();

        private static DbContextOptions<TpcContext> CreateOptions(OpenGaussCompatibilityMode mode)
            => new DbContextOptionsBuilder<TpcContext>()
                .UseOpenGauss(
                    TestContext.ConnectionString(OpenGaussCompatibilityMode.Auto),
                    builder => builder.CompatibilityMode(mode))
                .Options;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Vehicle>().UseTpcMappingStrategy();
    }

    public sealed class AdvancedMappingTests
    {
        public static TheoryData<OpenGaussCompatibilityMode> Modes
            => OptionsAndMappingsTests.Modes;

        [Theory]
        [MemberData(nameof(Modes))]
        public void Tpt_hierarchy_generates_joined_tables_and_queries(OpenGaussCompatibilityMode mode)
        {
            using var context = new TptContext(mode);
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            var script = context.Database.GenerateCreateScript();
            Assert.Contains($"CREATE TABLE {quote}Vehicle{quote}", script, StringComparison.Ordinal);
            Assert.Contains($"CREATE TABLE {quote}Cars{quote}", script, StringComparison.Ordinal);
            Assert.Contains($"CREATE TABLE {quote}Trucks{quote}", script, StringComparison.Ordinal);

            var sql = context.Cars.Where(car => car.Doors > 2).ToQueryString();
            Assert.Contains($"{quote}Cars{quote}", sql, StringComparison.Ordinal);
            Assert.Contains($"{quote}Vehicle{quote}", sql, StringComparison.Ordinal);
            Assert.Contains("JOIN", sql, StringComparison.OrdinalIgnoreCase);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Table_splitting_and_complex_properties_generate_shared_columns(OpenGaussCompatibilityMode mode)
        {
            using var context = new SplitAndComplexContext(mode);
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            var script = context.Database.GenerateCreateScript();
            Assert.Contains($"CREATE TABLE {quote}Orders{quote}", script, StringComparison.Ordinal);
            Assert.Contains($"{quote}Notes{quote}", script, StringComparison.Ordinal);
            Assert.DoesNotContain($"CREATE TABLE {quote}OrderDetails{quote}", script, StringComparison.Ordinal);
            Assert.Contains($"CREATE TABLE {quote}Customers{quote}", script, StringComparison.Ordinal);
            Assert.Contains("Address_City", script, StringComparison.Ordinal);

            var splitSql = context.Orders
                .Select(order => new { order.Id, Notes = order.Details!.Notes })
                .ToQueryString();
            Assert.Contains($"{quote}Orders{quote}", splitSql, StringComparison.Ordinal);
            Assert.Contains($"{quote}Notes{quote}", splitSql, StringComparison.Ordinal);

            var complexSql = context.Customers
                .Where(customer => customer.Address.City.Contains("x"))
                .ToQueryString();
            Assert.Contains("Address_City", complexSql, StringComparison.Ordinal);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Tpc_hierarchy_creates_independent_tables(OpenGaussCompatibilityMode mode)
        {
            using var context = new TpcContext(mode);
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            var script = context.Database.GenerateCreateScript();
            Assert.Contains($"CREATE TABLE {quote}Cars{quote}", script, StringComparison.Ordinal);
            Assert.Contains($"CREATE TABLE {quote}Trucks{quote}", script, StringComparison.Ordinal);
            Assert.DoesNotContain($"CREATE TABLE {quote}Vehicle{quote}", script, StringComparison.Ordinal);
            Assert.Contains($"{quote}Name{quote}", script, StringComparison.Ordinal);

            var sql = context.Cars.Where(car => car.Doors > 2).ToQueryString();
            Assert.Contains($"{quote}Cars{quote}", sql, StringComparison.Ordinal);
            Assert.DoesNotContain($"{quote}Vehicle{quote}", sql, StringComparison.Ordinal);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Tpc_union_casts_untyped_nulls_to_property_store_types(OpenGaussCompatibilityMode mode)
        {
            using var context = new TpcContext(mode);
            var sql = context.Set<Vehicle>().OrderBy(vehicle => vehicle.Id).ToQueryString();

            Assert.Contains("CAST(NULL AS integer)", sql, StringComparison.Ordinal);
        }
    }
}
