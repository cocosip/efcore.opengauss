using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace OpenGauss.EntityFrameworkCore.Metadata
{
    internal sealed class OpenGaussAnnotationProvider : RelationalAnnotationProvider
    {
        public OpenGaussAnnotationProvider(RelationalAnnotationProviderDependencies dependencies)
            : base(dependencies)
        {
        }

        public override IEnumerable<IAnnotation> For(IColumn column, bool designTime)
        {
            if (!designTime)
            {
                yield break;
            }

            foreach (var mapping in column.PropertyMappings)
            {
                if (mapping.Property[OpenGaussAnnotationNames.ValueGenerationStrategy] is string strategy)
                {
                    yield return new Annotation(OpenGaussAnnotationNames.ValueGenerationStrategy, strategy);
                    yield break;
                }
            }
        }
    }
}
