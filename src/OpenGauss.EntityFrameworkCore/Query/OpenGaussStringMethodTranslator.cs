using System.Reflection;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;
using ExpressionExtensions = Microsoft.EntityFrameworkCore.Query.ExpressionExtensions;

namespace OpenGauss.EntityFrameworkCore.Query
{
    internal sealed class OpenGaussStringMethodTranslator : IMethodCallTranslator
    {
        private static readonly MethodInfo IndexOfChar
            = typeof(string).GetRuntimeMethod(nameof(string.IndexOf), [typeof(char)])!;

        private static readonly MethodInfo IndexOfString
            = typeof(string).GetRuntimeMethod(nameof(string.IndexOf), [typeof(string)])!;

        private static readonly MethodInfo ContainsChar
            = typeof(string).GetRuntimeMethod(nameof(string.Contains), [typeof(char)])!;

        private static readonly MethodInfo StartsWithChar
            = typeof(string).GetRuntimeMethod(nameof(string.StartsWith), [typeof(char)])!;

        private static readonly MethodInfo EndsWithChar
            = typeof(string).GetRuntimeMethod(nameof(string.EndsWith), [typeof(char)])!;

        private static readonly MethodInfo Replace
            = typeof(string).GetRuntimeMethod(nameof(string.Replace), [typeof(string), typeof(string)])!;

        private static readonly MethodInfo ReplaceChar
            = typeof(string).GetRuntimeMethod(nameof(string.Replace), [typeof(char), typeof(char)])!;

        private static readonly MethodInfo Substring
            = typeof(string).GetRuntimeMethod(nameof(string.Substring), [typeof(int)])!;

        private static readonly MethodInfo SubstringWithLength
            = typeof(string).GetRuntimeMethod(nameof(string.Substring), [typeof(int), typeof(int)])!;

        private static readonly MethodInfo ToLower
            = typeof(string).GetRuntimeMethod(nameof(string.ToLower), Type.EmptyTypes)!;

        private static readonly MethodInfo ToUpper
            = typeof(string).GetRuntimeMethod(nameof(string.ToUpper), Type.EmptyTypes)!;

        private static readonly MethodInfo IsNullOrWhiteSpace
            = typeof(string).GetRuntimeMethod(nameof(string.IsNullOrWhiteSpace), [typeof(string)])!;

        private static readonly MethodInfo TrimNoArgs
            = typeof(string).GetRuntimeMethod(nameof(string.Trim), Type.EmptyTypes)!;

        private static readonly MethodInfo TrimChars
            = typeof(string).GetRuntimeMethod(nameof(string.Trim), [typeof(char[])])!;

        private static readonly MethodInfo TrimChar
            = typeof(string).GetRuntimeMethod(nameof(string.Trim), [typeof(char)])!;

        private static readonly MethodInfo TrimStartNoArgs
            = typeof(string).GetRuntimeMethod(nameof(string.TrimStart), Type.EmptyTypes)!;

        private static readonly MethodInfo TrimStartChars
            = typeof(string).GetRuntimeMethod(nameof(string.TrimStart), [typeof(char[])])!;

        private static readonly MethodInfo TrimStartChar
            = typeof(string).GetRuntimeMethod(nameof(string.TrimStart), [typeof(char)])!;

        private static readonly MethodInfo TrimEndNoArgs
            = typeof(string).GetRuntimeMethod(nameof(string.TrimEnd), Type.EmptyTypes)!;

        private static readonly MethodInfo TrimEndChars
            = typeof(string).GetRuntimeMethod(nameof(string.TrimEnd), [typeof(char[])])!;

        private static readonly MethodInfo TrimEndChar
            = typeof(string).GetRuntimeMethod(nameof(string.TrimEnd), [typeof(char)])!;

        private readonly ISqlExpressionFactory _sqlExpressionFactory;
        private readonly RelationalTypeMapping _stringMapping;
        private readonly SqlExpression _whitespace;

        public OpenGaussStringMethodTranslator(
            IRelationalTypeMappingSource typeMappingSource,
            ISqlExpressionFactory sqlExpressionFactory)
        {
            _sqlExpressionFactory = sqlExpressionFactory;
            _stringMapping = typeMappingSource.FindMapping(typeof(string))!;
            _whitespace = _sqlExpressionFactory.Constant(" \t\n\r", _stringMapping);
        }

        public SqlExpression? Translate(
            SqlExpression? instance,
            MethodInfo method,
            IReadOnlyList<SqlExpression> arguments,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            if (instance is null)
            {
                if (method == IsNullOrWhiteSpace)
                {
                    var argument = arguments[0];
                    return _sqlExpressionFactory.OrElse(
                        _sqlExpressionFactory.IsNull(argument),
                        _sqlExpressionFactory.Equal(
                            _sqlExpressionFactory.Function(
                                "btrim",
                                [argument, _whitespace],
                                nullable: true,
                                argumentsPropagateNullability: [true, true],
                                returnType: typeof(string),
                                typeMapping: argument.TypeMapping),
                            _sqlExpressionFactory.Constant(string.Empty, argument.TypeMapping)));
                }

                return null;
            }

            if (method == IndexOfString || method == IndexOfChar)
            {
                var argument = arguments[0];
                var stringMapping = ExpressionExtensions.InferTypeMapping(instance, argument);
                if (method == IndexOfChar)
                {
                    argument = argument is SqlConstantExpression { Value: char character }
                        ? _sqlExpressionFactory.Constant(character.ToString(), stringMapping)
                        : _sqlExpressionFactory.Convert(argument, typeof(string), stringMapping);
                }

                return _sqlExpressionFactory.Subtract(
                    _sqlExpressionFactory.Function(
                        "strpos",
                        [
                            _sqlExpressionFactory.ApplyTypeMapping(instance, stringMapping),
                            _sqlExpressionFactory.ApplyTypeMapping(argument, stringMapping)
                        ],
                        nullable: true,
                        argumentsPropagateNullability: [true, true],
                        returnType: typeof(int)),
                    _sqlExpressionFactory.Constant(1));
            }

            if (method == ContainsChar || method == StartsWithChar || method == EndsWithChar)
            {
                var stringMapping = ExpressionExtensions.InferTypeMapping(instance) ?? _stringMapping;
                var text = _sqlExpressionFactory.ApplyTypeMapping(instance, stringMapping);
                var character = CharToString(arguments[0], stringMapping);
                SqlExpression comparison;
                if (method == ContainsChar)
                {
                    comparison = _sqlExpressionFactory.GreaterThan(
                        _sqlExpressionFactory.Function(
                            "strpos",
                            [text, character],
                            nullable: true,
                            argumentsPropagateNullability: [true, true],
                            returnType: typeof(int)),
                        _sqlExpressionFactory.Constant(0));
                }
                else
                {
                    comparison = _sqlExpressionFactory.Equal(
                        _sqlExpressionFactory.Function(
                            method == StartsWithChar ? "left" : "right",
                            [text, _sqlExpressionFactory.Constant(1)],
                            nullable: true,
                            argumentsPropagateNullability: [true, true],
                            returnType: typeof(string),
                            typeMapping: stringMapping),
                        character);
                }

                return _sqlExpressionFactory.AndAlso(
                    _sqlExpressionFactory.IsNotNull(text),
                    comparison);
            }

            if (method == Replace)
            {
                var oldValue = arguments[0];
                var newValue = arguments[1];
                var stringMapping = ExpressionExtensions.InferTypeMapping(instance, oldValue, newValue);
                return _sqlExpressionFactory.Function(
                    "replace",
                    [
                        _sqlExpressionFactory.ApplyTypeMapping(instance, stringMapping),
                        _sqlExpressionFactory.ApplyTypeMapping(oldValue, stringMapping),
                        _sqlExpressionFactory.ApplyTypeMapping(newValue, stringMapping)
                    ],
                    nullable: true,
                    argumentsPropagateNullability: [true, true, true],
                    returnType: typeof(string),
                    typeMapping: stringMapping);
            }

            if (method == ReplaceChar)
            {
                var stringMapping = ExpressionExtensions.InferTypeMapping(instance) ?? _stringMapping;
                return _sqlExpressionFactory.Function(
                    "replace",
                    [
                        _sqlExpressionFactory.ApplyTypeMapping(instance, stringMapping),
                        CharToString(arguments[0], stringMapping),
                        CharToString(arguments[1], stringMapping)
                    ],
                    nullable: true,
                    argumentsPropagateNullability: [true, true, true],
                    returnType: typeof(string),
                    typeMapping: stringMapping);
            }

            if (method == ToLower || method == ToUpper)
            {
                return _sqlExpressionFactory.Function(
                    method == ToLower ? "lower" : "upper",
                    [instance],
                    nullable: true,
                    argumentsPropagateNullability: [true],
                    returnType: typeof(string),
                    typeMapping: instance.TypeMapping);
            }

            if (method == Substring || method == SubstringWithLength)
            {
                SqlExpression oneBasedStart = arguments[0] is SqlConstantExpression constantStart
                    ? _sqlExpressionFactory.Constant(Convert.ToInt32(constantStart.Value) + 1, constantStart.TypeMapping)
                    : _sqlExpressionFactory.Add(arguments[0], _sqlExpressionFactory.Constant(1));

                var functionArguments = method == Substring
                    ? new SqlExpression[] { instance, oneBasedStart }
                    : new SqlExpression[] { instance, oneBasedStart, arguments[1] };

                return _sqlExpressionFactory.Function(
                    "substring",
                    functionArguments,
                    nullable: true,
                    argumentsPropagateNullability: functionArguments.Select(_ => true),
                    returnType: typeof(string),
                    typeMapping: instance.TypeMapping);
            }

            var isTrimStart = method == TrimStartNoArgs || method == TrimStartChars || method == TrimStartChar;
            var isTrimEnd = method == TrimEndNoArgs || method == TrimEndChars || method == TrimEndChar;
            var isTrim = method == TrimNoArgs || method == TrimChars || method == TrimChar;
            if (isTrimStart || isTrimEnd || isTrim)
            {
                var trimCharacters = _whitespace;
                if (arguments.Count > 0)
                {
                    if (arguments[0] is not SqlConstantExpression constant)
                    {
                        return null;
                    }

                    var chars = constant.Value switch
                    {
                        char c => new[] { c },
                        char[] array => array,
                        string text => text.ToCharArray(),
                        _ => null
                    };
                    if (chars is null)
                    {
                        return null;
                    }

                    trimCharacters = _sqlExpressionFactory.Constant(new string(chars), instance.TypeMapping);
                }

                return _sqlExpressionFactory.Function(
                    isTrimStart ? "ltrim" : isTrimEnd ? "rtrim" : "btrim",
                    [instance, trimCharacters],
                    nullable: true,
                    argumentsPropagateNullability: [true, true],
                    returnType: typeof(string),
                    typeMapping: instance.TypeMapping);
            }

            return null;
        }

        private SqlExpression CharToString(SqlExpression argument, RelationalTypeMapping stringMapping)
            => argument is SqlConstantExpression { Value: char character }
                ? _sqlExpressionFactory.Constant(character.ToString(), stringMapping)
                : _sqlExpressionFactory.Convert(argument, typeof(string), stringMapping);
    }
}
