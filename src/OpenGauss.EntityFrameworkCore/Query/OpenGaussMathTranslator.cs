using System.Reflection;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace OpenGauss.EntityFrameworkCore.Query
{
    internal sealed class OpenGaussMathTranslator : IMethodCallTranslator
    {
        private static readonly Dictionary<MethodInfo, string> SupportedFunctions = new()
        {
            { typeof(Math).GetRuntimeMethod(nameof(Math.Abs), [typeof(decimal)])!, "abs" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Abs), [typeof(double)])!, "abs" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Abs), [typeof(float)])!, "abs" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Abs), [typeof(int)])!, "abs" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Abs), [typeof(long)])!, "abs" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Abs), [typeof(short)])!, "abs" },
            { typeof(MathF).GetRuntimeMethod(nameof(MathF.Abs), [typeof(float)])!, "abs" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Ceiling), [typeof(decimal)])!, "ceiling" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Ceiling), [typeof(double)])!, "ceiling" },
            { typeof(MathF).GetRuntimeMethod(nameof(MathF.Ceiling), [typeof(float)])!, "ceiling" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Floor), [typeof(decimal)])!, "floor" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Floor), [typeof(double)])!, "floor" },
            { typeof(MathF).GetRuntimeMethod(nameof(MathF.Floor), [typeof(float)])!, "floor" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Truncate), [typeof(decimal)])!, "trunc" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Truncate), [typeof(double)])!, "trunc" },
            { typeof(MathF).GetRuntimeMethod(nameof(MathF.Truncate), [typeof(float)])!, "trunc" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Round), [typeof(decimal)])!, "round" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Round), [typeof(double)])!, "round" },
            { typeof(MathF).GetRuntimeMethod(nameof(MathF.Round), [typeof(float)])!, "round" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Pow), [typeof(double), typeof(double)])!, "power" },
            { typeof(MathF).GetRuntimeMethod(nameof(MathF.Pow), [typeof(float), typeof(float)])!, "power" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Sqrt), [typeof(double)])!, "sqrt" },
            { typeof(MathF).GetRuntimeMethod(nameof(MathF.Sqrt), [typeof(float)])!, "sqrt" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Exp), [typeof(double)])!, "exp" },
            { typeof(MathF).GetRuntimeMethod(nameof(MathF.Exp), [typeof(float)])!, "exp" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Log), [typeof(double)])!, "ln" },
            { typeof(MathF).GetRuntimeMethod(nameof(MathF.Log), [typeof(float)])!, "ln" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Log10), [typeof(double)])!, "log" },
            { typeof(MathF).GetRuntimeMethod(nameof(MathF.Log10), [typeof(float)])!, "log" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Sin), [typeof(double)])!, "sin" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Cos), [typeof(double)])!, "cos" },
            { typeof(Math).GetRuntimeMethod(nameof(Math.Tan), [typeof(double)])!, "tan" }
        };

        private static readonly MethodInfo RoundDecimalWithDigits
            = typeof(Math).GetRuntimeMethod(nameof(Math.Round), [typeof(decimal), typeof(int)])!;

        private static readonly MethodInfo RoundDoubleWithDigits
            = typeof(Math).GetRuntimeMethod(nameof(Math.Round), [typeof(double), typeof(int)])!;

        private static readonly MethodInfo RoundFloatWithDigits
            = typeof(MathF).GetRuntimeMethod(nameof(MathF.Round), [typeof(float), typeof(int)])!;

        private readonly ISqlExpressionFactory _sqlExpressionFactory;
        private readonly RelationalTypeMapping _decimalMapping;
        private readonly RelationalTypeMapping _doubleMapping;
        private readonly RelationalTypeMapping _singleMapping;

        public OpenGaussMathTranslator(
            IRelationalTypeMappingSource typeMappingSource,
            ISqlExpressionFactory sqlExpressionFactory)
        {
            _sqlExpressionFactory = sqlExpressionFactory;
            _decimalMapping = typeMappingSource.FindMapping(typeof(decimal))!;
            _doubleMapping = typeMappingSource.FindMapping(typeof(double))!;
            _singleMapping = typeMappingSource.FindMapping(typeof(float))!;
        }

        public SqlExpression? Translate(
            SqlExpression? instance,
            MethodInfo method,
            IReadOnlyList<SqlExpression> arguments,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            if (SupportedFunctions.TryGetValue(method, out var sqlFunction))
            {
                var typeMapping = arguments.Count == 1
                    ? ExpressionExtensions.InferTypeMapping(arguments[0])
                    : ExpressionExtensions.InferTypeMapping(arguments[0], arguments[1]);

                var translatedArguments = new SqlExpression[arguments.Count];
                for (var i = 0; i < arguments.Count; i++)
                {
                    translatedArguments[i] = _sqlExpressionFactory.ApplyTypeMapping(arguments[i], typeMapping);
                }

                return _sqlExpressionFactory.Function(
                    sqlFunction,
                    translatedArguments,
                    nullable: true,
                    argumentsPropagateNullability: translatedArguments.Select(_ => true),
                    returnType: method.ReturnType,
                    typeMapping: typeMapping);
            }

            if (method == RoundDecimalWithDigits)
            {
                return _sqlExpressionFactory.Function(
                    "round",
                    [
                        _sqlExpressionFactory.ApplyDefaultTypeMapping(arguments[0]),
                        _sqlExpressionFactory.ApplyDefaultTypeMapping(arguments[1])
                    ],
                    nullable: true,
                    argumentsPropagateNullability: [true, true],
                    returnType: typeof(decimal),
                    typeMapping: _decimalMapping);
            }

            if (method == RoundDoubleWithDigits || method == RoundFloatWithDigits)
            {
                // PostgreSQL/openGauss only provide round(numeric, integer); cast back to
                // the CLR return type so the result materializes as double/real.
                var rounded = _sqlExpressionFactory.Function(
                    "round",
                    [
                        _sqlExpressionFactory.Convert(arguments[0], typeof(decimal), _decimalMapping),
                        _sqlExpressionFactory.ApplyDefaultTypeMapping(arguments[1])
                    ],
                    nullable: true,
                    argumentsPropagateNullability: [true, true],
                    returnType: typeof(decimal),
                    typeMapping: _decimalMapping);
                return _sqlExpressionFactory.Convert(
                    rounded,
                    method.ReturnType,
                    method == RoundDoubleWithDigits ? _doubleMapping : _singleMapping);
            }

            return null;
        }
    }
}
