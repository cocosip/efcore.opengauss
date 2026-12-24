using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Query
{
    internal sealed class OpenGaussMethodCallTranslatorProvider : RelationalMethodCallTranslatorProvider
    {
        public OpenGaussMethodCallTranslatorProvider(
            RelationalMethodCallTranslatorProviderDependencies dependencies,
            OpenGaussCompatibilityMode compatibilityMode)
            : base(dependencies)
        {
            var sqlExpressionFactory = dependencies.SqlExpressionFactory;
            var typeMappingSource = dependencies.RelationalTypeMappingSource;

            AddTranslators(
            [
                new OpenGaussLikeTranslator(sqlExpressionFactory, compatibilityMode),
                new OpenGaussStringMethodTranslator(typeMappingSource, sqlExpressionFactory),
                new OpenGaussDateTimeMethodTranslator(typeMappingSource, sqlExpressionFactory),
                new OpenGaussMathTranslator(typeMappingSource, sqlExpressionFactory)
            ]);
        }
    }

    internal sealed class OpenGaussMemberTranslatorProvider : RelationalMemberTranslatorProvider
    {
        public OpenGaussMemberTranslatorProvider(
            RelationalMemberTranslatorProviderDependencies dependencies,
            IRelationalTypeMappingSource typeMappingSource)
            : base(dependencies)
        {
            var sqlExpressionFactory = dependencies.SqlExpressionFactory;
            AddTranslators(
            [
                new OpenGaussStringMemberTranslator(sqlExpressionFactory),
                new OpenGaussDateTimeMemberTranslator(typeMappingSource, sqlExpressionFactory),
                new OpenGaussTimeSpanMemberTranslator(sqlExpressionFactory)
            ]);
        }
    }
}
