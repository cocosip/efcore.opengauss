using System.Globalization;
using System.Reflection;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace OpenGauss.EntityFrameworkCore.Query
{
    internal sealed class OpenGaussDateTimeMethodTranslator : IMethodCallTranslator
    {
        private static readonly Dictionary<MethodInfo, string> DatePartMethods = new()
        {
            { typeof(DateTime).GetRuntimeMethod(nameof(DateTime.AddYears), [typeof(int)])!, "years" },
            { typeof(DateTime).GetRuntimeMethod(nameof(DateTime.AddMonths), [typeof(int)])!, "months" },
            { typeof(DateTime).GetRuntimeMethod(nameof(DateTime.AddDays), [typeof(double)])!, "days" },
            { typeof(DateTime).GetRuntimeMethod(nameof(DateTime.AddHours), [typeof(double)])!, "hours" },
            { typeof(DateTime).GetRuntimeMethod(nameof(DateTime.AddMinutes), [typeof(double)])!, "mins" },
            { typeof(DateTime).GetRuntimeMethod(nameof(DateTime.AddSeconds), [typeof(double)])!, "secs" },
            { typeof(DateTimeOffset).GetRuntimeMethod(nameof(DateTimeOffset.AddYears), [typeof(int)])!, "years" },
            { typeof(DateTimeOffset).GetRuntimeMethod(nameof(DateTimeOffset.AddMonths), [typeof(int)])!, "months" },
            { typeof(DateTimeOffset).GetRuntimeMethod(nameof(DateTimeOffset.AddDays), [typeof(double)])!, "days" },
            { typeof(DateTimeOffset).GetRuntimeMethod(nameof(DateTimeOffset.AddHours), [typeof(double)])!, "hours" },
            { typeof(DateTimeOffset).GetRuntimeMethod(nameof(DateTimeOffset.AddMinutes), [typeof(double)])!, "mins" },
            { typeof(DateTimeOffset).GetRuntimeMethod(nameof(DateTimeOffset.AddSeconds), [typeof(double)])!, "secs" },
            { typeof(DateOnly).GetRuntimeMethod(nameof(DateOnly.AddDays), [typeof(int)])!, "days" },
            { typeof(DateOnly).GetRuntimeMethod(nameof(DateOnly.AddMonths), [typeof(int)])!, "months" },
            { typeof(DateOnly).GetRuntimeMethod(nameof(DateOnly.AddYears), [typeof(int)])!, "years" },
            { typeof(TimeOnly).GetRuntimeMethod(nameof(TimeOnly.AddHours), [typeof(int)])!, "hours" },
            { typeof(TimeOnly).GetRuntimeMethod(nameof(TimeOnly.AddMinutes), [typeof(int)])!, "mins" }
        };

        private static readonly MethodInfo DateOnlyAddDays
            = typeof(DateOnly).GetRuntimeMethod(nameof(DateOnly.AddDays), [typeof(int)])!;

        private static readonly MethodInfo DateOnlyAddMonths
            = typeof(DateOnly).GetRuntimeMethod(nameof(DateOnly.AddMonths), [typeof(int)])!;

        private static readonly MethodInfo DateOnlyAddYears
            = typeof(DateOnly).GetRuntimeMethod(nameof(DateOnly.AddYears), [typeof(int)])!;

        private readonly ISqlExpressionFactory _sqlExpressionFactory;
        private readonly RelationalTypeMapping _intervalMapping;
        private readonly RelationalTypeMapping _timestampMapping;
        private readonly RelationalTypeMapping _textMapping;

        public OpenGaussDateTimeMethodTranslator(
            IRelationalTypeMappingSource typeMappingSource,
            ISqlExpressionFactory sqlExpressionFactory)
        {
            _sqlExpressionFactory = sqlExpressionFactory;
            _intervalMapping = typeMappingSource.FindMapping(typeof(TimeSpan), "interval")!;
            _timestampMapping = typeMappingSource.FindMapping(typeof(DateTime), "timestamp without time zone")!;
            _textMapping = typeMappingSource.FindMapping(typeof(string))!;
        }

        public SqlExpression? Translate(
            SqlExpression? instance,
            MethodInfo method,
            IReadOnlyList<SqlExpression> arguments,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            if (instance is null || !DatePartMethods.TryGetValue(method, out var datePart))
            {
                return null;
            }

            if (method == DateOnlyAddDays)
            {
                var days = _sqlExpressionFactory.ApplyDefaultTypeMapping(arguments[0]);
                return new SqlBinaryExpression(
                    System.Linq.Expressions.ExpressionType.Add,
                    instance,
                    days,
                    instance.Type,
                    instance.TypeMapping);
            }

            if (CreateIntervalExpression(arguments[0], datePart) is not { } interval)
            {
                return null;
            }

            var added = new SqlBinaryExpression(
                System.Linq.Expressions.ExpressionType.Add,
                instance,
                interval,
                instance.Type,
                instance.TypeMapping);
            if (method == DateOnlyAddMonths || method == DateOnlyAddYears)
            {
                return _sqlExpressionFactory.Convert(added, typeof(DateOnly));
            }

            return added;
        }

        private SqlExpression? CreateIntervalExpression(SqlExpression amount, string datePart)
        {
            if (amount is SqlConstantExpression constant)
            {
                if (constant.Value is null or DBNull)
                {
                    return _sqlExpressionFactory.Constant(null, typeof(TimeSpan), _intervalMapping);
                }

                if (constant.Value is double doubleValue
                    && (doubleValue >= int.MaxValue || doubleValue <= int.MinValue))
                {
                    return null;
                }

                return _sqlExpressionFactory.Fragment(
                    $"INTERVAL '{Convert.ToString(constant.Value, CultureInfo.InvariantCulture)} {datePart}'");
            }

            var textConcat = new SqlBinaryExpression(
                System.Linq.Expressions.ExpressionType.Add,
                _sqlExpressionFactory.Convert(amount, typeof(string), _textMapping),
                _sqlExpressionFactory.Constant(" " + datePart, _textMapping),
                typeof(string),
                _textMapping);

            return _sqlExpressionFactory.Convert(textConcat, typeof(TimeSpan), _intervalMapping);
        }
    }
}
