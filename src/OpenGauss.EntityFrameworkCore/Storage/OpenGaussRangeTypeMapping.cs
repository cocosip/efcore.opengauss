using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;
using OpenGaussConnector.Types;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    internal sealed class OpenGaussRangeTypeMapping : RelationalTypeMapping
    {
        public OpenGaussRangeTypeMapping(Type clrType, string storeType)
            : base(new RelationalTypeMappingParameters(
                new CoreTypeMappingParameters(clrType),
                storeType,
                StoreTypePostfix.None))
        {
        }

        private OpenGaussRangeTypeMapping(RelationalTypeMappingParameters parameters)
            : base(parameters)
        {
        }

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenGaussRangeTypeMapping(parameters);

        protected override void ConfigureParameter(DbParameter parameter)
        {
            if (parameter is not OpenGaussParameter openGaussParameter)
            {
                throw new InvalidOperationException(
                    $"OpenGauss range type mapping '{GetType().Name}' cannot configure parameter type '{parameter.GetType().Name}'.");
            }

            base.ConfigureParameter(parameter);
            openGaussParameter.DataTypeName = StoreType;
        }

        protected override string GenerateNonNullSqlLiteral(object value)
        {
            string bounds;
            switch (StoreType)
            {
                case "int4range":
                    bounds = FormatRange((OpenGaussRange<int>)value, static item => item.ToString(CultureInfo.InvariantCulture), quoteBounds: false);
                    break;
                case "int8range":
                    bounds = FormatRange((OpenGaussRange<long>)value, static item => item.ToString(CultureInfo.InvariantCulture), quoteBounds: false);
                    break;
                case "numrange":
                    bounds = FormatRange((OpenGaussRange<decimal>)value, static item => item.ToString(CultureInfo.InvariantCulture), quoteBounds: false);
                    break;
                case "daterange":
                    bounds = FormatRange((OpenGaussRange<DateTime>)value, static item => item.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), quoteBounds: true);
                    break;
                case "tsrange":
                    bounds = FormatRange((OpenGaussRange<DateTime>)value, static item => item.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture), quoteBounds: true);
                    break;
                case "tstzrange":
                    bounds = FormatRange((OpenGaussRange<DateTime>)value, static item => item.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF+00:00", CultureInfo.InvariantCulture), quoteBounds: true);
                    break;
                default:
                    throw new NotSupportedException($"Range store type '{StoreType}' is not supported.");
            }

            return "'" + bounds.Replace("'", "''", StringComparison.Ordinal) + "'::" + StoreType;
        }

        private static string FormatRange<T>(
            OpenGaussRange<T> range,
            Func<T, string> format,
            bool quoteBounds)
        {
            if (range.IsEmpty)
            {
                return "empty";
            }

            static string Bound(string formatted, bool quote)
                => quote ? "\"" + formatted + "\"" : formatted;

            var lower = range.LowerBoundInfinite
                ? string.Empty
                : Bound(format(range.LowerBound!), quoteBounds);
            var upper = range.UpperBoundInfinite
                ? string.Empty
                : Bound(format(range.UpperBound!), quoteBounds);
            var lowerBracket = range.LowerBoundInfinite || !range.LowerBoundIsInclusive ? "(" : "[";
            var upperBracket = range.UpperBoundInfinite || !range.UpperBoundIsInclusive ? ")" : "]";
            return lowerBracket + lower + "," + upper + upperBracket;
        }
    }
}
