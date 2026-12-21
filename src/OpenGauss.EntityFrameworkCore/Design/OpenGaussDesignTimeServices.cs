using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Design.Internal;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.Extensions.DependencyInjection;
using OpenGauss.EntityFrameworkCore.Internal;

[assembly: DesignTimeProviderServices("OpenGauss.EntityFrameworkCore.Design.OpenGaussDesignTimeServices")]

namespace OpenGauss.EntityFrameworkCore.Design
{
    /// <summary>Registers design-time services for migrations and reverse engineering.</summary>
    public sealed class OpenGaussDesignTimeServices : IDesignTimeServices
    {
        /// <summary>Registers provider design-time services in the supplied service collection.</summary>
        public void ConfigureDesignTimeServices(IServiceCollection serviceCollection)
        {
            ArgumentNullException.ThrowIfNull(serviceCollection);

            new OpenGaussOptionsExtension().ApplyServices(serviceCollection);

#pragma warning disable EF1001 // Provider seam for design-time services.
            new EntityFrameworkRelationalDesignServicesBuilder(serviceCollection)
                .TryAdd<IDatabaseModelFactory, OpenGaussDatabaseModelFactory>()
                .TryAdd<IProviderConfigurationCodeGenerator, OpenGaussCodeGenerator>()
                .TryAddCoreServices();
#pragma warning restore EF1001
        }
    }
}
