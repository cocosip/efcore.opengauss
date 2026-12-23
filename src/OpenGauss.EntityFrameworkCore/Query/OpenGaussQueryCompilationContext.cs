using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace OpenGauss.EntityFrameworkCore.Query
{
    internal sealed class OpenGaussQueryCompilationContext : RelationalQueryCompilationContext
    {
        public OpenGaussQueryCompilationContext(
            QueryCompilationContextDependencies dependencies,
            RelationalQueryCompilationContextDependencies relationalDependencies,
            bool async)
            : base(dependencies, relationalDependencies, async)
        {
        }

        // EF Core 10 split queries keep the root reader open while collection queries run.
        // The connector permits only one active command per connection, so buffer earlier
        // result sets as providers without multiple active result sets do.
        public override bool IsBuffering
            => base.IsBuffering || QuerySplittingBehavior == Microsoft.EntityFrameworkCore.QuerySplittingBehavior.SplitQuery;

    }

    internal sealed class OpenGaussQueryCompilationContextFactory : IQueryCompilationContextFactory
    {
        private readonly QueryCompilationContextDependencies _dependencies;
        private readonly RelationalQueryCompilationContextDependencies _relationalDependencies;

        public OpenGaussQueryCompilationContextFactory(
            QueryCompilationContextDependencies dependencies,
            RelationalQueryCompilationContextDependencies relationalDependencies)
        {
            _dependencies = dependencies;
            _relationalDependencies = relationalDependencies;
        }

        public QueryCompilationContext Create(bool async)
            => new OpenGaussQueryCompilationContext(_dependencies, _relationalDependencies, async);
    }
}
