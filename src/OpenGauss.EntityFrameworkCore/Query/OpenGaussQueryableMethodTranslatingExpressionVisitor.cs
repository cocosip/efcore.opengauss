#pragma warning disable EF1001 // Relational query pipeline extension uses EF's SQL expression seam.
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGauss.EntityFrameworkCore.Storage;

namespace OpenGauss.EntityFrameworkCore.Query
{
    internal sealed class OpenGaussQueryableMethodTranslatingExpressionVisitor
        : RelationalQueryableMethodTranslatingExpressionVisitor
    {
        private readonly SqlAliasManager _sqlAliasManager;

        public OpenGaussQueryableMethodTranslatingExpressionVisitor(
            QueryableMethodTranslatingExpressionVisitorDependencies dependencies,
            RelationalQueryableMethodTranslatingExpressionVisitorDependencies relationalDependencies,
            RelationalQueryCompilationContext queryCompilationContext)
            : base(dependencies, relationalDependencies, queryCompilationContext)
            => _sqlAliasManager = queryCompilationContext.SqlAliasManager;

        private OpenGaussQueryableMethodTranslatingExpressionVisitor(
            OpenGaussQueryableMethodTranslatingExpressionVisitor parent)
            : base(parent)
            => _sqlAliasManager = parent._sqlAliasManager;

        protected override QueryableMethodTranslatingExpressionVisitor CreateSubqueryVisitor()
            => new OpenGaussQueryableMethodTranslatingExpressionVisitor(this);

        protected override ShapedQueryExpression? TranslatePrimitiveCollection(
            SqlExpression sqlExpression,
            IProperty? property,
            string tableAlias)
        {
            OpenGaussPrimitiveCollectionTypeMapping? collectionMapping;
            if (property is null)
            {
                if (sqlExpression is not SqlParameterExpression parameter
                    || RelationalDependencies.TypeMappingSource.FindMapping(
                        parameter.Type,
                        RelationalDependencies.Model) is not OpenGaussPrimitiveCollectionTypeMapping resolved)
                {
                    return null;
                }

                collectionMapping = resolved;
                sqlExpression = (SqlParameterExpression)parameter.ApplyTypeMapping(collectionMapping);
            }
            else if (sqlExpression.TypeMapping is OpenGaussPrimitiveCollectionTypeMapping resolved)
            {
                collectionMapping = resolved;
            }
            else
            {
                return null;
            }

            if (collectionMapping.ElementTypeMapping is not RelationalTypeMapping elementMapping)
            {
                return null;
            }

            var elementType = collectionMapping.ClrType.IsArray
                ? collectionMapping.ClrType.GetElementType()!
                : collectionMapping.ClrType.GetGenericArguments()[0];
            var table = new TableValuedFunctionExpression(tableAlias, "unnest", [sqlExpression]);
            var valueColumn = new ColumnExpression(
                "unnest",
                tableAlias,
                elementType,
                elementMapping,
                nullable: true);
            var select = new SelectExpression(
                [table],
                valueColumn,
                identifier: [],
                _sqlAliasManager);
            return new ShapedQueryExpression(
                select,
                new ProjectionBindingExpression(select, new ProjectionMember(), elementType));
        }
    }

    internal sealed class OpenGaussQueryableMethodTranslatingExpressionVisitorFactory
        : IQueryableMethodTranslatingExpressionVisitorFactory
    {
        private readonly QueryableMethodTranslatingExpressionVisitorDependencies _dependencies;
        private readonly RelationalQueryableMethodTranslatingExpressionVisitorDependencies _relationalDependencies;

        public OpenGaussQueryableMethodTranslatingExpressionVisitorFactory(
            QueryableMethodTranslatingExpressionVisitorDependencies dependencies,
            RelationalQueryableMethodTranslatingExpressionVisitorDependencies relationalDependencies)
        {
            _dependencies = dependencies;
            _relationalDependencies = relationalDependencies;
        }

        public QueryableMethodTranslatingExpressionVisitor Create(QueryCompilationContext queryCompilationContext)
            => new OpenGaussQueryableMethodTranslatingExpressionVisitor(
                _dependencies,
                _relationalDependencies,
                (RelationalQueryCompilationContext)queryCompilationContext);
    }
}
#pragma warning restore EF1001
