using System;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Query
{
    internal sealed class OpenGaussQuerySqlGenerator : QuerySqlGenerator
    {
        private readonly OpenGaussCompatibilityMode _compatibilityMode;

        public OpenGaussQuerySqlGenerator(
            QuerySqlGeneratorDependencies dependencies,
            OpenGaussCompatibilityMode compatibilityMode)
            : base(dependencies)
        {
            _compatibilityMode = compatibilityMode;
        }

        protected override Expression VisitSqlBinary(SqlBinaryExpression binaryExpression)
        {
            if (_compatibilityMode == OpenGaussCompatibilityMode.B
                && binaryExpression.OperatorType == ExpressionType.Add
                && IsStringConcat(binaryExpression))
            {
                Sql.Append("CONCAT(");
                Visit(binaryExpression.Left);
                Sql.Append(", ");
                Visit(binaryExpression.Right);
                Sql.Append(")");
                return binaryExpression;
            }

            return base.VisitSqlBinary(binaryExpression);
        }

        protected override Expression VisitSqlConstant(SqlConstantExpression constantExpression)
        {
            if (constantExpression.Value is null && constantExpression.TypeMapping is { } mapping)
            {
                Sql.Append("CAST(NULL AS ").Append(mapping.StoreType).Append(")");
                return constantExpression;
            }

            return base.VisitSqlConstant(constantExpression);
        }

        protected override Expression VisitSqlUnary(SqlUnaryExpression sqlUnaryExpression)
        {
            if (sqlUnaryExpression.OperatorType is ExpressionType.Negate
                    or ExpressionType.OnesComplement
                    or ExpressionType.Not
                && sqlUnaryExpression.Operand is SqlUnaryExpression
                {
                    OperatorType: ExpressionType.Negate
                        or ExpressionType.OnesComplement
                        or ExpressionType.Not
                })
            {
                Sql.Append(sqlUnaryExpression.OperatorType switch
                {
                    ExpressionType.Negate => "-(",
                    ExpressionType.Not when sqlUnaryExpression.Type == typeof(bool) => "NOT (",
                    _ => "~("
                });
                Visit(sqlUnaryExpression.Operand);
                Sql.Append(")");
                return sqlUnaryExpression;
            }

            return base.VisitSqlUnary(sqlUnaryExpression);
        }

        protected override string GetOperator(SqlBinaryExpression binaryExpression)
            => binaryExpression.OperatorType switch
            {
                ExpressionType.Add when IsStringConcat(binaryExpression)
                    => " || ",

                ExpressionType.And when binaryExpression.Type == typeof(bool) => " AND ",
                ExpressionType.Or when binaryExpression.Type == typeof(bool) => " OR ",
                ExpressionType.ExclusiveOr when binaryExpression.Type == typeof(bool) => " <> ",
                ExpressionType.ExclusiveOr => " # ",
                _ => base.GetOperator(binaryExpression)
            };

        private static bool IsStringConcat(SqlBinaryExpression binaryExpression)
            => binaryExpression.Type == typeof(string)
                || binaryExpression.Left.TypeMapping?.ClrType == typeof(string)
                || binaryExpression.Right.TypeMapping?.ClrType == typeof(string);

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

        protected override Expression VisitTableValuedFunction(TableValuedFunctionExpression tableValuedFunctionExpression)
        {
            if (tableValuedFunctionExpression.IsBuiltIn
                && string.Equals(tableValuedFunctionExpression.Name, "unnest", StringComparison.OrdinalIgnoreCase)
                && tableValuedFunctionExpression.Arguments.Count == 1)
            {
                Sql.Append("unnest(");
                Visit(tableValuedFunctionExpression.Arguments[0]);
                Sql
                    .Append(") AS ")
                    .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(tableValuedFunctionExpression.Alias))
                    .Append("(unnest)");
                return tableValuedFunctionExpression;
            }

            return base.VisitTableValuedFunction(tableValuedFunctionExpression);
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
        private readonly OpenGaussCompatibilityMode _compatibilityMode;

        public OpenGaussQuerySqlGeneratorFactory(
            QuerySqlGeneratorDependencies dependencies,
            OpenGaussCompatibilityMode compatibilityMode)
        {
            Dependencies = dependencies;
            _compatibilityMode = compatibilityMode;
        }

        private QuerySqlGeneratorDependencies Dependencies { get; }

        public QuerySqlGenerator Create() => new OpenGaussQuerySqlGenerator(Dependencies, _compatibilityMode);
    }
}
