using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query;
using OpenGaussConnector;
using OpenGauss.EntityFrameworkCore.Query;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class QuerySplittingTests
    {
        [Fact]
        public void Split_query_compilation_buffers_earlier_result_sets()
        {
            using var context = new SplitContext(OpenGaussCompatibilityMode.PG, split: true);
            var compilationContext = Assert.IsType<OpenGaussQueryCompilationContext>(
                context.GetService<IQueryCompilationContextFactory>().Create(async: false));

            Assert.Equal(QuerySplittingBehavior.SplitQuery, compilationContext.QuerySplittingBehavior);
            Assert.True(compilationContext.IsBuffering);
        }

        [Fact]
        public void Single_query_compilation_does_not_buffer()
        {
            using var context = new SplitContext(OpenGaussCompatibilityMode.PG, split: false);
            var compilationContext = Assert.IsType<OpenGaussQueryCompilationContext>(
                context.GetService<IQueryCompilationContextFactory>().Create(async: false));

            Assert.False(compilationContext.IsBuffering);
        }

        private sealed class SplitContext : DbContext
        {
            public SplitContext(OpenGaussCompatibilityMode mode, bool split)
                : base(CreateOptions(mode, split))
            {
            }

            private static DbContextOptions<SplitContext> CreateOptions(
                OpenGaussCompatibilityMode mode,
                bool split)
                => new DbContextOptionsBuilder<SplitContext>()
                    .UseOpenGauss(TestContext.ConnectionString(mode), builder =>
                    {
                        builder.CompatibilityMode(mode);
                        if (split)
                        {
                            builder.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                        }
                    })
                    .Options;
        }
    }
}
