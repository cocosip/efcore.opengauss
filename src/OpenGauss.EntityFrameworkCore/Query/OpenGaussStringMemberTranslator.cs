using System.Reflection;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace OpenGauss.EntityFrameworkCore.Query
{
    internal sealed class OpenGaussStringMemberTranslator : IMemberTranslator
    {
        private readonly ISqlExpressionFactory _sqlExpressionFactory;

        public OpenGaussStringMemberTranslator(ISqlExpressionFactory sqlExpressionFactory)
            => _sqlExpressionFactory = sqlExpressionFactory;

        public SqlExpression? Translate(
            SqlExpression? instance,
            MemberInfo member,
            Type returnType,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            if (instance is null
                || member.Name != nameof(string.Length)
                || member.DeclaringType != typeof(string))
            {
                return null;
            }

            return _sqlExpressionFactory.Function(
                "length",
                [instance],
                nullable: true,
                argumentsPropagateNullability: [true],
                returnType: typeof(int));
        }
    }
}
