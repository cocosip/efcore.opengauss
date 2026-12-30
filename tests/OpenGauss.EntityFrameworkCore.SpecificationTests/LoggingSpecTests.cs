using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;
using OpenGaussConnector;
using OpenGauss.EntityFrameworkCore.Internal;

namespace OpenGauss.EntityFrameworkCore.SpecificationTests
{
    public sealed partial class LoggingSpecTests : LoggingTestBase
    {
        protected override TestLogger CreateTestLogger()
            => new TestLogger<OpenGaussLoggingDefinitions>();

        protected override string ProviderName
            => "OpenGauss.EntityFrameworkCore";

        protected override string ProviderVersion
            => typeof(OpenGaussOptionsExtension).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion!;

        protected override string? DefaultOptions
            => "CompatibilityMode=PG ";

        protected override DbContextOptionsBuilder CreateOptionsBuilder(IServiceCollection services)
        {
            var builder = new DbContextOptionsBuilder();

            if (services.BuildServiceProvider().GetService<Microsoft.Extensions.Logging.ILoggerFactory>() is { } loggerFactory)
            {
                builder.UseLoggerFactory(loggerFactory);
            }

            return builder.UseOpenGauss(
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
}
