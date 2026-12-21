using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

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

        public OpenGaussLikeTranslator(ISqlExpressionFactory sqlExpressionFactory)
            => _sqlExpressionFactory = sqlExpressionFactory;

        public SqlExpression? Translate(
            SqlExpression? instance,
            MethodInfo method,
            IReadOnlyList<SqlExpression> arguments,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            if (method == LikeWithEscapeMethod)
            {
                return _sqlExpressionFactory.Like(arguments[1], arguments[2], arguments[3]);
            }

            if (method == LikeMethod)
            {
                // PostgreSQL treats backslash as the default LIKE escape character. EF's two-argument
                // Like has no escape character, so disable it explicitly with ESCAPE ''.
                return _sqlExpressionFactory.Like(
                    arguments[1],
                    arguments[2],
                    _sqlExpressionFactory.Constant(string.Empty));
            }

            return null;
        }
    }
}
