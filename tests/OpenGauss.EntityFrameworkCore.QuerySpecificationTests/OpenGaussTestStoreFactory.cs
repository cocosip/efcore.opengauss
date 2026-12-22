using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;
using OpenGauss.EntityFrameworkCore.Internal;

namespace OpenGauss.EntityFrameworkCore.QuerySpecificationTests;

internal sealed class OpenGaussTestStoreFactory : RelationalTestStoreFactory
{
    internal static OpenGaussTestStoreFactory Instance { get; } = new();

    public override TestStore Create(string storeName)
        => new OpenGaussTestStore(storeName, shared: false);

    public override TestStore GetOrCreate(string storeName)
        => new OpenGaussTestStore(storeName, shared: true);

    public override IServiceCollection AddProviderServices(IServiceCollection serviceCollection)
    {
        new OpenGaussOptionsExtension()
            .WithCompatibilityMode(QuerySpecificationEnvironment.Mode)
            .ApplyServices(serviceCollection);
        return serviceCollection;
    }
}
