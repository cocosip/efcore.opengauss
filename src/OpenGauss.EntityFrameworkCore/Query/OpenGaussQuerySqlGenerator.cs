using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace OpenGauss.EntityFrameworkCore.Query
{
    internal sealed class OpenGaussQuerySqlGenerator : QuerySqlGenerator
    {
        public OpenGaussQuerySqlGenerator(QuerySqlGeneratorDependencies dependencies)
            : base(dependencies)
        {
        }

        protected override string GetOperator(SqlBinaryExpression binaryExpression)
            => binaryExpression.OperatorType switch
            {
                ExpressionType.Add when binaryExpression.Type == typeof(string)
                    || binaryExpression.Left.TypeMapping?.ClrType == typeof(string)
                    || binaryExpression.Right.TypeMapping?.ClrType == typeof(string)
                    => " || ",

                ExpressionType.And when binaryExpression.Type == typeof(bool) => " AND ",
                ExpressionType.Or when binaryExpression.Type == typeof(bool) => " OR ",
                ExpressionType.ExclusiveOr when binaryExpression.Type == typeof(bool) => " <> ",
                ExpressionType.ExclusiveOr => " # ",
                _ => base.GetOperator(binaryExpression)
            };

        protected override void GenerateTop(SelectExpression selectExpression)
        {
        }

        protected override void GenerateLimitOffset(SelectExpression selectExpression)
        {
            if (selectExpression.Limit is not null)
            {
                Sql.AppendLine().Append("LIMIT ");
                Visit(selectExpression.Limit);
            }

            if (selectExpression.Offset is not null)
            {
                if (selectExpression.Limit is null)
                {
                    Sql.AppendLine();
                }
                else
                {
                    Sql.Append(" ");
                }

                Sql.Append("OFFSET ");
                Visit(selectExpression.Offset);
            }
        }

        protected override Expression VisitCrossApply(CrossApplyExpression crossApplyExpression)
        {
            Sql.Append("JOIN LATERAL ");

            if (crossApplyExpression.Table is TableExpression table)
            {
                Sql
                    .Append("(SELECT * FROM ")
                    .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(table.Name, table.Schema))
                    .Append(")")
                    .Append(AliasSeparator)
                    .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(table.Alias));
            }
            else
            {
                Visit(crossApplyExpression.Table);
            }

            Sql.Append(" ON TRUE");
            return crossApplyExpression;
        }

        protected override Expression VisitOuterApply(OuterApplyExpression outerApplyExpression)
        {
            Sql.Append("LEFT JOIN LATERAL ");

            if (outerApplyExpression.Table is TableExpression table)
            {
                Sql
                    .Append("(SELECT * FROM ")
                    .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(table.Name, table.Schema))
                    .Append(")")
                    .Append(AliasSeparator)
                    .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(table.Alias));
            }
            else
            {
                Visit(outerApplyExpression.Table);
            }

            Sql.Append(" ON TRUE");
            return outerApplyExpression;
        }
    }

    internal sealed class OpenGaussQuerySqlGeneratorFactory : IQuerySqlGeneratorFactory
    {
        public OpenGaussQuerySqlGeneratorFactory(QuerySqlGeneratorDependencies dependencies)
            => Dependencies = dependencies;

        private QuerySqlGeneratorDependencies Dependencies { get; }

        public QuerySqlGenerator Create() => new OpenGaussQuerySqlGenerator(Dependencies);
    }
}
