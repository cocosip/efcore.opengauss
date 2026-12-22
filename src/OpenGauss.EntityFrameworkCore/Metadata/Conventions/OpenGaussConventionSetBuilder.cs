using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;

namespace OpenGauss.EntityFrameworkCore.Metadata.Conventions
{
    internal sealed class OpenGaussConventionSetBuilder : RelationalConventionSetBuilder
    {
        public OpenGaussConventionSetBuilder(
            ProviderConventionSetBuilderDependencies dependencies,
            RelationalConventionSetBuilderDependencies relationalDependencies)
            : base(dependencies, relationalDependencies)
        {
        }

        public override ConventionSet CreateConventionSet()
        {
            var conventionSet = base.CreateConventionSet();
            conventionSet.ModelInitializedConventions.Add(
                new RelationalMaxIdentifierLengthConvention(63, Dependencies, RelationalDependencies));
            conventionSet.ModelFinalizingConventions.Add(new OpenGaussValueGenerationStrategyConvention());
            return conventionSet;
        }
    }
}
