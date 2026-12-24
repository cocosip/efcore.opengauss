using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Query
{
    internal sealed class OpenGaussLikeTranslator : IMethodCallTranslator
    {
        private static readonly MethodInfo LikeMethod
            = typeof(DbFunctionsExtensions).GetRuntimeMethod(
                nameof(DbFunctionsExtensions.Like),
                [typeof(DbFunctions), typeof(string), typeof(string)])!;

        private static readonly MethodInfo LikeWithEscapeMethod
            = typeof(DbFunctionsExtensions).GetRuntimeMethod(
                nameof(DbFunctionsExtensions.Like),
                [typeof(DbFunctions), typeof(string), typeof(string), typeof(string)])!;

        private readonly ISqlExpressionFactory _sqlExpressionFactory;
        private readonly OpenGaussCompatibilityMode _compatibilityMode;

        public OpenGaussLikeTranslator(
            ISqlExpressionFactory sqlExpressionFactory,
            OpenGaussCompatibilityMode compatibilityMode)
        {
            _sqlExpressionFactory = sqlExpressionFactory;
            _compatibilityMode = compatibilityMode;
        }

        public SqlExpression? Translate(
            SqlExpression? instance,
            MethodInfo method,
            IReadOnlyList<SqlExpression> arguments,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            if (method == LikeWithEscapeMethod)
            {
                if (_compatibilityMode == OpenGaussCompatibilityMode.A
                    && arguments[3] is SqlConstantExpression { Value: string { Length: 0 } })
                {
                    return _sqlExpressionFactory.Like(
                        arguments[1],
                        arguments[2],
                        NoEscapeExpression());
                }

                return _sqlExpressionFactory.Like(arguments[1], arguments[2], arguments[3]);
            }

            if (method == LikeMethod)
            {
                // PostgreSQL treats backslash as the default LIKE escape character. EF's two-argument
                // Like has no escape character, so disable it explicitly with ESCAPE ''. A mode treats
                // '' as NULL, so use a non-NUL control character that acts as an inert escape marker.
                return _sqlExpressionFactory.Like(
                    arguments[1],
                    arguments[2],
                    NoEscapeExpression());
            }

            return null;
        }

        private SqlExpression NoEscapeExpression()
            => _compatibilityMode == OpenGaussCompatibilityMode.A
                ? _sqlExpressionFactory.Function(
                    "chr",
                    [_sqlExpressionFactory.Constant(1)],
                    nullable: false,
                    argumentsPropagateNullability: [false],
                    returnType: typeof(string),
                    typeMapping: null)
                : _sqlExpressionFactory.Constant(string.Empty);
    }
}
