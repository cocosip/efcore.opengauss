using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Update;
using OpenGaussConnector;
using OpenGauss.EntityFrameworkCore.Internal;

namespace OpenGauss.EntityFrameworkCore.Update
{
    internal sealed class OpenGaussModificationCommandBatchFactory : IModificationCommandBatchFactory
    {
        private readonly ModificationCommandBatchFactoryDependencies _dependencies;
        private readonly int _maxBatchSize;
        private readonly OpenGaussCompatibilityMode _compatibilityMode;

        public OpenGaussModificationCommandBatchFactory(
            ModificationCommandBatchFactoryDependencies dependencies,
            IDbContextOptions options)
        {
            _dependencies = dependencies;
            var extension = options.FindExtension<OpenGaussOptionsExtension>();
            _maxBatchSize = extension?.MaxBatchSize ?? 1;
            _compatibilityMode = extension?.CompatibilityMode ?? OpenGaussCompatibilityMode.PG;
            if (_maxBatchSize <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options),
                    "OpenGauss MaxBatchSize must be greater than zero.");
            }
        }

        // The first-release default is one command per batch. Larger batches are
        // opt-in and let the Connector rewrite/execute multiple modification commands.
        public ModificationCommandBatch Create()
            => new OpenGaussModificationCommandBatch(_dependencies, _maxBatchSize, _compatibilityMode);
    }
}
