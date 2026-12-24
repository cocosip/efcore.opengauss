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
                var yielded = false;
                if (mapping.Property[OpenGaussAnnotationNames.ValueGenerationStrategy] is string strategy)
                {
                    yield return new Annotation(OpenGaussAnnotationNames.ValueGenerationStrategy, strategy);
                    yielded = true;
                }

                if (mapping.Property[OpenGaussAnnotationNames.HiLoSequenceName] is string hiLoSequenceName)
                {
                    yield return new Annotation(OpenGaussAnnotationNames.HiLoSequenceName, hiLoSequenceName);
                    yielded = true;
                }

                if (mapping.Property[OpenGaussAnnotationNames.HiLoSequenceSchema] is string hiLoSequenceSchema)
                {
                    yield return new Annotation(OpenGaussAnnotationNames.HiLoSequenceSchema, hiLoSequenceSchema);
                    yielded = true;
                }

                if (yielded)
                {
                    yield break;
                }
            }
        }
    }
}
