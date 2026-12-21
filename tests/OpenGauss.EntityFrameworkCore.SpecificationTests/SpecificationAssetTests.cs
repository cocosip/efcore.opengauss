using System.Reflection;
using Microsoft.EntityFrameworkCore;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.SpecificationTests
{
    public sealed class SpecificationAssetTests
    {
        [Fact]
        public void Official_relational_specification_package_is_compatible_with_this_branch()
        {
            var assembly = Assembly.Load("Microsoft.EntityFrameworkCore.Relational.Specification.Tests");
            Assert.NotNull(assembly);
            Assert.Equal(10, assembly.GetName().Version!.Major);
        }

        [Fact]
        public void Provider_model_builds_with_specification_package_present()
        {
            var options = new DbContextOptionsBuilder<SpecContext>()
                .UseOpenGauss(new OpenGaussConnectionStringBuilder
                {
                    Host = "localhost",
                    Database = "testdb",
                    Username = "tester",
                    Password = "secret",
                    CompatibilityMode = OpenGaussCompatibilityMode.PG
                }.ConnectionString)
                .Options;
            using var context = new SpecContext(options);
            Assert.NotNull(context.Model.FindEntityType(typeof(SpecEntity)));
            Assert.Equal("OpenGauss.EntityFrameworkCore", context.Database.ProviderName);
        }

        private sealed class SpecContext : DbContext
        {
            public SpecContext(DbContextOptions<SpecContext> options)
                : base(options)
            {
            }

            public DbSet<SpecEntity> Entities => Set<SpecEntity>();
        }

        private sealed class SpecEntity
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
        }
    }
}
