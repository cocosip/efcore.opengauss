using Microsoft.EntityFrameworkCore.Update;

namespace OpenGauss.EntityFrameworkCore.Update
{
    internal sealed class OpenGaussModificationCommandBatchFactory : IModificationCommandBatchFactory
    {
        private readonly ModificationCommandBatchFactoryDependencies _dependencies;

        public OpenGaussModificationCommandBatchFactory(ModificationCommandBatchFactoryDependencies dependencies)
            => _dependencies = dependencies;

        // D6: one modification command per batch maps each command's RETURNING results to one reader.
        public ModificationCommandBatch Create()
            => new SingularModificationCommandBatch(_dependencies);
    }
}
