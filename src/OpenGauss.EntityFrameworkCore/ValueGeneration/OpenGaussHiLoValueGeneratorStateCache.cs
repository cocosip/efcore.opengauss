using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace OpenGauss.EntityFrameworkCore.ValueGeneration
{
    /// <summary>
    /// Keeps the shared hi-lo block state per model property so that a context selector
    /// can allocate blocks without repeating values inside the context/shared provider.
    /// </summary>
    internal sealed class OpenGaussHiLoValueGeneratorStateCache
    {
        private readonly ConcurrentDictionary<(IProperty Property, int BlockSize), HiLoValueGeneratorState> _states = new();

        public HiLoValueGeneratorState GetOrAdd(IProperty property, int blockSize)
            => _states.GetOrAdd((property, blockSize), static key => new HiLoValueGeneratorState(key.BlockSize));
    }
}
