#pragma warning disable EF1001 // Relational query pipeline extension uses EF's SQL expression seam.
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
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
            var ordinalityMapping = RelationalDependencies.TypeMappingSource.FindMapping(typeof(long))!;
            select.AppendOrdering(new OrderingExpression(
                new ColumnExpression("__ord", tableAlias, typeof(long), ordinalityMapping, nullable: false),
                ascending: true));
            return new ShapedQueryExpression(
                select,
                new ProjectionBindingExpression(select, new ProjectionMember(), elementType));
        }

        protected override ShapedQueryExpression? TransformJsonQueryToTable(JsonQueryExpression jsonQueryExpression)
        {
            if (!jsonQueryExpression.IsCollection
                || jsonQueryExpression.StructuralType.GetContainerColumnName() is not null
                && jsonQueryExpression.JsonColumn.TypeMapping is not OpenGauss.EntityFrameworkCore.Storage.OpenGaussStructuralJsonTypeMapping)
            {
                return base.TransformJsonQueryToTable(jsonQueryExpression);
            }

            var jsonMapping = jsonQueryExpression.JsonColumn.TypeMapping;
            if (jsonMapping is null
                || jsonMapping.StoreType is not ("json" or "jsonb"))
            {
                return null;
            }

            var propertySegment = jsonQueryExpression.Path
                .LastOrDefault(segment => segment.PropertyName is not null);
            var propertyName = propertySegment.PropertyName ?? jsonQueryExpression.JsonColumn.Name;
            var alias = _sqlAliasManager.GenerateTableAlias(propertyName);
            var jsonArray = new JsonScalarExpression(
                jsonQueryExpression.JsonColumn,
                jsonQueryExpression.Path,
                typeof(string),
                jsonMapping,
                jsonQueryExpression.IsNullable);
            var columns = new List<(string Name, string StoreType)>();
            foreach (var property in jsonQueryExpression.StructuralType.GetPropertiesInHierarchy())
            {
                var jsonPropertyName = property.GetJsonPropertyName();
                if (jsonPropertyName is null)
                {
                    continue;
                }

                var mapping = property.GetRelationalTypeMapping();
                columns.Add((jsonPropertyName, mapping.StoreType));
            }

            var table = new OpenGaussJsonCollectionTableExpression(
                alias,
                jsonArray,
                columns,
                jsonMapping.StoreType);
            var identifierMapping = RelationalDependencies.TypeMappingSource.FindMapping(typeof(long))!;
            var select = CreateSelect(
                jsonQueryExpression,
                table,
                "__ord",
                typeof(long),
                identifierMapping);
            return new ShapedQueryExpression(
                select,
                new RelationalStructuralTypeShaperExpression(
                    jsonQueryExpression.StructuralType,
                    new ProjectionBindingExpression(select, new ProjectionMember(), typeof(ValueBuffer)),
                    nullable: false));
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
