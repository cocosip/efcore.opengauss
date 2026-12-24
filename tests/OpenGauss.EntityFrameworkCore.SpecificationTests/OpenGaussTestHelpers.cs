using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;
using OpenGaussConnector;
using OpenGauss.EntityFrameworkCore.Internal;

namespace OpenGauss.EntityFrameworkCore.SpecificationTests
{
    public sealed class OpenGaussTestHelpers : TestHelpers
    {
        public override LoggingDefinitions LoggingDefinitions => new OpenGaussLoggingDefinitions();

        public override IServiceCollection AddProviderServices(IServiceCollection services)
        {
            new OpenGaussOptionsExtension().ApplyServices(services);
            return services;
        }

        public override DbContextOptionsBuilder UseProviderOptions(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseOpenGauss(
                new OpenGaussConnectionStringBuilder
                {
                    Host = "localhost",
                    Database = "testdb",
                    Username = "tester",
                    Password = "secret",
                    CompatibilityMode = OpenGaussCompatibilityMode.PG
                }.ConnectionString,
                options => options.CompatibilityMode(OpenGaussCompatibilityMode.PG));
    }
}
