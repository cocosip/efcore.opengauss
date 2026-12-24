using System;
using System.Collections.Generic;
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

            if (_compatibilityMode == OpenGaussCompatibilityMode.B
                && binaryExpression.OperatorType == ExpressionType.Divide
                && GetIntegerCastType(binaryExpression.Type) is { } divisionCast)
            {
                Sql.Append("CAST(((");
                Visit(binaryExpression.Left);
                Sql.Append(") DIV (");
                Visit(binaryExpression.Right);
                Sql.Append(")) AS ").Append(divisionCast).Append(")");
                return binaryExpression;
            }

            return base.VisitSqlBinary(binaryExpression);
        }

        protected override Expression VisitCollate(CollateExpression collateExpression)
        {
            Visit(collateExpression.Operand);
            Sql.Append(" COLLATE ")
                .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(collateExpression.Collation));
            return collateExpression;
        }

        protected override Expression VisitJsonScalar(JsonScalarExpression jsonScalarExpression)
        {
            var path = jsonScalarExpression.Path;
            if (path.Count == 0)
            {
                Visit(jsonScalarExpression.Json);
                return jsonScalarExpression;
            }

            if (jsonScalarExpression.TypeMapping is OpenGauss.EntityFrameworkCore.Storage.OpenGaussPrimitiveCollectionTypeMapping collectionMapping
                && collectionMapping.ElementTypeMapping is RelationalTypeMapping elementMapping)
            {
                Sql.Append("CAST(ARRAY(SELECT ");
                if (elementMapping.ClrType == typeof(string))
                {
                    Sql.Append("jsonb_array_elements_text(");
                    VisitJsonPath(jsonScalarExpression.Json, path, finalAsText: false);
                    Sql.Append(")");
                }
                else
                {
                    Sql.Append("CAST(jsonb_array_elements_text(");
                    VisitJsonPath(jsonScalarExpression.Json, path, finalAsText: false);
                    Sql.Append(") AS ").Append(elementMapping.StoreType).Append(")");
                }

                Sql.Append(") AS ").Append(jsonScalarExpression.TypeMapping.StoreType).Append(")");
                return jsonScalarExpression;
            }

            var returnsJson = jsonScalarExpression.TypeMapping is OpenGauss.EntityFrameworkCore.Storage.OpenGaussStructuralJsonTypeMapping;
            if (!returnsJson)
            {
                Sql.Append("CAST(");
            }

            VisitJsonPath(jsonScalarExpression.Json, path, finalAsText: !returnsJson);
            if (!returnsJson)
            {
                var storeType = jsonScalarExpression.TypeMapping?.StoreType
                    ?? throw new InvalidOperationException(
                        "A JSON scalar expression used for extraction must have a relational type mapping.");
                Sql.Append(" AS ").Append(storeType).Append(")");
            }

            return jsonScalarExpression;
        }

        private void VisitJsonPath(
            SqlExpression json,
            IReadOnlyList<PathSegment> path,
            bool finalAsText)
        {
            Visit(json);
            for (var index = 0; index < path.Count; index++)
            {
                var segment = path[index];
                var isLast = index == path.Count - 1;
                Sql.Append(isLast && finalAsText ? " ->> " : " -> ");
                if (segment.PropertyName is not null)
                {
                    Sql.Append("'")
                        .Append(segment.PropertyName.Replace("'", "''", StringComparison.Ordinal))
                        .Append("'");
                }
                else if (segment.ArrayIndex is not null)
                {
                    Visit(segment.ArrayIndex);
                }
                else
                {
                    throw new InvalidOperationException(
                        "A JSON scalar path segment must contain a property name or an array index.");
                }
            }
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
            if (_compatibilityMode == OpenGaussCompatibilityMode.B
                && IsBitwiseNot(sqlUnaryExpression)
                && GetIntegerCastType(sqlUnaryExpression.Type) is { } notCast)
            {
                // MySQL-compatible B mode returns an unsigned 64-bit value for '~' (even for
                // narrow integers). Use the equivalent signed arithmetic and cast to the CLR type.
                Sql.Append("CAST((-1 - CAST(");
                Visit(sqlUnaryExpression.Operand);
                Sql.Append(" AS bigint)) AS ").Append(notCast).Append(")");
                return sqlUnaryExpression;
            }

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

        private static bool IsBitwiseNot(SqlUnaryExpression expression)
            => expression.OperatorType == ExpressionType.OnesComplement
                || (expression.OperatorType == ExpressionType.Not
                    && NormalizeType(expression.Type) != typeof(bool));

        private static string? GetIntegerCastType(Type type)
            => NormalizeType(type) switch
            {
                Type t when t == typeof(long) => "bigint",
                Type t when t == typeof(int) => "integer",
                Type t when t == typeof(short) => "smallint",
                _ => null
            };

        private static Type NormalizeType(Type type)
            => Nullable.GetUnderlyingType(type) ?? type;

        protected override bool RequiresParentheses(SqlExpression outerExpression, SqlExpression innerExpression)
        {
            if (outerExpression is SqlBinaryExpression outerLogical
                && innerExpression is SqlBinaryExpression innerLogical
                && IsBooleanLogical(outerLogical)
                && IsBooleanLogical(innerLogical))
            {
                var outerIsAnd = outerLogical.OperatorType is ExpressionType.And or ExpressionType.AndAlso;
                var innerIsAnd = innerLogical.OperatorType is ExpressionType.And or ExpressionType.AndAlso;
                return outerIsAnd != innerIsAnd;
            }

            // openGauss parses unary '~' with lower precedence than arithmetic/bitwise
            // binary operators, so '~a + 1' means '~(a + 1)'. Keep EF's operands explicit.
            if (outerExpression is SqlBinaryExpression
                && innerExpression is SqlUnaryExpression
                {
                    OperatorType: ExpressionType.OnesComplement or ExpressionType.Not
                })
            {
                return true;
            }

            return base.RequiresParentheses(outerExpression, innerExpression);

            static bool IsBooleanLogical(SqlBinaryExpression expression)
                => expression.Type == typeof(bool)
                    && expression.OperatorType is ExpressionType.And
                        or ExpressionType.AndAlso
                        or ExpressionType.Or
                        or ExpressionType.OrElse;
        }

        protected override string GetOperator(SqlBinaryExpression binaryExpression)
            => binaryExpression.OperatorType switch
            {
                ExpressionType.Add when IsStringConcat(binaryExpression)
                    => " || ",

                ExpressionType.And when binaryExpression.Type == typeof(bool) => " AND ",
                ExpressionType.Or when binaryExpression.Type == typeof(bool) => " OR ",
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
            if (tableValuedFunctionExpression is OpenGaussJsonCollectionTableExpression jsonTable)
            {
                var sqlHelper = Dependencies.SqlGenerationHelper;
                var elementAlias = sqlHelper.DelimitIdentifier(jsonTable.Alias + "_elem");
                var valueColumn = sqlHelper.DelimitIdentifier("value");
                var ordinalityColumn = sqlHelper.DelimitIdentifier("ordinality");
                Sql.Append("(SELECT ");
                for (var index = 0; index < jsonTable.Columns.Count; index++)
                {
                    if (index > 0)
                    {
                        Sql.Append(", ");
                    }

                    var column = jsonTable.Columns[index];
                    Sql
                        .Append("CAST(")
                        .Append(elementAlias)
                        .Append(".")
                        .Append(valueColumn)
                        .Append(" ->> '")
                        .Append(column.Name.Replace("'", "''", StringComparison.Ordinal))
                        .Append("' AS ")
                        .Append(column.StoreType)
                        .Append(") AS ")
                        .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(column.Name));
                }

                if (jsonTable.Columns.Count > 0)
                {
                    Sql.Append(", ");
                }

                Sql
                    .Append(elementAlias)
                    .Append(".")
                    .Append(ordinalityColumn)
                    .Append(" AS ")
                    .Append(sqlHelper.DelimitIdentifier("__ord"))
                    .Append(" FROM LATERAL ")
                    .Append(jsonTable.Name)
                    .Append("(");
                Visit(jsonTable.Arguments[0]);
                Sql
                    .Append(") WITH ORDINALITY AS ")
                    .Append(elementAlias)
                    .Append("(")
                    .Append(valueColumn)
                    .Append(", ")
                    .Append(ordinalityColumn)
                    .Append(")) AS ")
                    .Append(sqlHelper.DelimitIdentifier(jsonTable.Alias));
                return tableValuedFunctionExpression;
            }

            if (tableValuedFunctionExpression.IsBuiltIn
                && string.Equals(tableValuedFunctionExpression.Name, "unnest", StringComparison.OrdinalIgnoreCase)
                && tableValuedFunctionExpression.Arguments.Count == 1)
            {
                Sql.Append("unnest(");
                Visit(tableValuedFunctionExpression.Arguments[0]);
                var sqlHelper = Dependencies.SqlGenerationHelper;
                Sql
                    .Append(") WITH ORDINALITY AS ")
                    .Append(sqlHelper.DelimitIdentifier(tableValuedFunctionExpression.Alias))
                    .Append("(")
                    .Append(sqlHelper.DelimitIdentifier("unnest"))
                    .Append(", ")
                    .Append(sqlHelper.DelimitIdentifier("__ord"))
                    .Append(")");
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
