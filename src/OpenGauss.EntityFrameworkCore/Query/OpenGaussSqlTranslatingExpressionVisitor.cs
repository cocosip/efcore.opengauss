using System.Linq.Expressions;
using System.Reflection;
using System.Linq;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using OpenGauss.EntityFrameworkCore.Storage;
using ExpressionExtensions = Microsoft.EntityFrameworkCore.Query.ExpressionExtensions;

namespace OpenGauss.EntityFrameworkCore.Query
{
    internal sealed class OpenGaussSqlTranslatingExpressionVisitor : RelationalSqlTranslatingExpressionVisitor
    {
        private enum PatternMatchKind
        {
            StartsWith,
            EndsWith,
            Contains
        }

        private static readonly MethodInfo StartsWithMethod
            = typeof(string).GetRuntimeMethod(nameof(string.StartsWith), [typeof(string)])!;

        private static readonly MethodInfo EndsWithMethod
            = typeof(string).GetRuntimeMethod(nameof(string.EndsWith), [typeof(string)])!;

        private static readonly MethodInfo ContainsMethod
            = typeof(string).GetRuntimeMethod(nameof(string.Contains), [typeof(string)])!;

        private static readonly MethodInfo CollateMethodDefinition
            = typeof(RelationalDbFunctionsExtensions).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(method => method.Name == nameof(RelationalDbFunctionsExtensions.Collate)
                    && method.IsGenericMethodDefinition);

        private static readonly MethodInfo ConstructPatternMethod
            = typeof(OpenGaussSqlTranslatingExpressionVisitor).GetMethod(
                nameof(ConstructPatternParameter),
                BindingFlags.NonPublic | BindingFlags.Static)!;

        private readonly ISqlExpressionFactory _sqlExpressionFactory;
        private readonly QueryCompilationContext _queryCompilationContext;

        public OpenGaussSqlTranslatingExpressionVisitor(
            RelationalSqlTranslatingExpressionVisitorDependencies dependencies,
            QueryCompilationContext queryCompilationContext,
            QueryableMethodTranslatingExpressionVisitor queryableMethodTranslatingExpressionVisitor)
            : base(dependencies, queryCompilationContext, queryableMethodTranslatingExpressionVisitor)
        {
            _sqlExpressionFactory = dependencies.SqlExpressionFactory;
            _queryCompilationContext = queryCompilationContext;
        }

        protected override Expression VisitMethodCall(MethodCallExpression methodCallExpression)
        {
            if (methodCallExpression.Method.IsGenericMethod
                && methodCallExpression.Method.GetGenericMethodDefinition() == CollateMethodDefinition)
            {
                return QueryCompilationContext.NotTranslatedExpression;
            }

            var method = methodCallExpression.Method;
            PatternMatchKind? kind = method == StartsWithMethod
                ? PatternMatchKind.StartsWith
                : method == EndsWithMethod
                    ? PatternMatchKind.EndsWith
                    : method == ContainsMethod
                        ? PatternMatchKind.Contains
                        : null;

            if (kind is { } patternKind
                && methodCallExpression.Object is not null
                && methodCallExpression.Arguments.Count == 1
                && TryTranslatePatternMatch(
                    methodCallExpression.Object,
                    methodCallExpression.Arguments[0],
                    patternKind,
                    out var translation))
            {
                return translation;
            }

            return base.VisitMethodCall(methodCallExpression);
        }

        private bool TryTranslatePatternMatch(
            Expression instance,
            Expression pattern,
            PatternMatchKind kind,
            out SqlExpression translation)
        {
            translation = null!;
            if (Visit(instance) is not SqlExpression translatedInstance
                || Visit(pattern) is not SqlExpression translatedPattern)
            {
                return false;
            }

            var stringMapping = ExpressionExtensions.InferTypeMapping(translatedInstance, translatedPattern)
                ?? Dependencies.TypeMappingSource.FindMapping(typeof(string));
            translatedInstance = _sqlExpressionFactory.ApplyTypeMapping(translatedInstance, stringMapping);
            translatedPattern = _sqlExpressionFactory.ApplyTypeMapping(translatedPattern, stringMapping);

            switch (translatedPattern)
            {
                case SqlConstantExpression constant:
                {
                    var patternValue = constant.Value as string;
                    if (constant.Value is not null && patternValue is null)
                    {
                        return false;
                    }

                    var likePattern = patternValue switch
                    {
                        null => null,
                        "" => "%",
                        _ => kind switch
                        {
                            PatternMatchKind.StartsWith =>
                                OpenGaussSqlGenerationHelper.EscapeLikePattern(patternValue) + "%",
                            PatternMatchKind.EndsWith =>
                                "%" + OpenGaussSqlGenerationHelper.EscapeLikePattern(patternValue),
                            PatternMatchKind.Contains =>
                                "%" + OpenGaussSqlGenerationHelper.EscapeLikePattern(patternValue) + "%",
                            _ => throw new ArgumentOutOfRangeException(nameof(kind))
                        }
                    };

                    translation = _sqlExpressionFactory.Like(
                        translatedInstance,
                        _sqlExpressionFactory.Constant(likePattern, typeof(string), stringMapping),
                        _sqlExpressionFactory.Constant("\\"));
                    return true;
                }

                case SqlParameterExpression parameter:
                {
                    var lambda = Expression.Lambda(
                        Expression.Call(
                            ConstructPatternMethod,
                            QueryCompilationContext.QueryContextParameter,
                            Expression.Constant(parameter.Name),
                            Expression.Constant(kind)),
                        QueryCompilationContext.QueryContextParameter);
                    var escapedPatternParameter = _queryCompilationContext.RegisterRuntimeParameter(
                        $"{parameter.Name}_{kind.ToString().ToLowerInvariant()}",
                        lambda);

                    translation = _sqlExpressionFactory.Like(
                        translatedInstance,
                        new SqlParameterExpression(
                            escapedPatternParameter.Name!,
                            escapedPatternParameter.Type,
                            stringMapping),
                        _sqlExpressionFactory.Constant("\\"));
                    return true;
                }

                default:
                {
                    if (kind is PatternMatchKind.StartsWith or PatternMatchKind.EndsWith)
                    {
                        var substring = _sqlExpressionFactory.Function(
                            kind == PatternMatchKind.StartsWith ? "left" : "right",
                            [
                                translatedInstance,
                                _sqlExpressionFactory.Function(
                                    "length",
                                    [translatedPattern],
                                    nullable: true,
                                    argumentsPropagateNullability: [true],
                                    returnType: typeof(int))
                            ],
                            nullable: true,
                            argumentsPropagateNullability: [true, true],
                            returnType: typeof(string),
                            typeMapping: stringMapping);

                        if (translatedInstance.TypeMapping is { StoreType: not "text" })
                        {
                            substring = _sqlExpressionFactory.Convert(substring, typeof(string), translatedInstance.TypeMapping);
                        }

                        translation = _sqlExpressionFactory.AndAlso(
                            _sqlExpressionFactory.IsNotNull(translatedInstance),
                            _sqlExpressionFactory.AndAlso(
                                _sqlExpressionFactory.IsNotNull(translatedPattern),
                                _sqlExpressionFactory.Equal(substring, translatedPattern)));
                        return true;
                    }

                    translation = _sqlExpressionFactory.AndAlso(
                        _sqlExpressionFactory.IsNotNull(translatedInstance),
                        _sqlExpressionFactory.AndAlso(
                            _sqlExpressionFactory.IsNotNull(translatedPattern),
                            _sqlExpressionFactory.GreaterThan(
                                _sqlExpressionFactory.Function(
                                    "strpos",
                                    [translatedInstance, translatedPattern],
                                    nullable: true,
                                    argumentsPropagateNullability: [true, true],
                                    returnType: typeof(int)),
                                _sqlExpressionFactory.Constant(0))));
                    return true;
                }
            }
        }

        private static string? ConstructPatternParameter(
            QueryContext queryContext,
            string baseParameterName,
            PatternMatchKind kind)
            => queryContext.Parameters[baseParameterName] switch
            {
                null => null,
                "" => "%",
                string value => kind switch
                {
                    PatternMatchKind.StartsWith =>
                        OpenGaussSqlGenerationHelper.EscapeLikePattern(value) + "%",
                    PatternMatchKind.EndsWith =>
                        "%" + OpenGaussSqlGenerationHelper.EscapeLikePattern(value),
                    PatternMatchKind.Contains =>
                        "%" + OpenGaussSqlGenerationHelper.EscapeLikePattern(value) + "%",
                    _ => throw new ArgumentOutOfRangeException(nameof(kind))
                },
                _ => throw new InvalidOperationException($"Expected a string parameter named '{baseParameterName}'.")
            };
    }

    internal sealed class OpenGaussSqlTranslatingExpressionVisitorFactory : IRelationalSqlTranslatingExpressionVisitorFactory
    {
        public OpenGaussSqlTranslatingExpressionVisitorFactory(
            RelationalSqlTranslatingExpressionVisitorDependencies dependencies)
            => Dependencies = dependencies;

        private RelationalSqlTranslatingExpressionVisitorDependencies Dependencies { get; }

        public RelationalSqlTranslatingExpressionVisitor Create(
            QueryCompilationContext queryCompilationContext,
            QueryableMethodTranslatingExpressionVisitor queryableMethodTranslatingExpressionVisitor)
            => new OpenGaussSqlTranslatingExpressionVisitor(
                Dependencies,
                queryCompilationContext,
                queryableMethodTranslatingExpressionVisitor);
    }
}
