using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.Json;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    internal enum OpenGaussScalarKind
    {
        Boolean,
        SmallInt,
        Integer,
        BigInt,
        Decimal,
        Real,
        Double,
        String,
        ByteArray,
        Guid,
        Timestamp,
        TimestampTzDate,
        TimestampTzOffset,
        Date,
        Time,
        TimeSpanTime,
        Interval
    }

    internal sealed class OpenGaussScalarTypeMapping : RelationalTypeMapping
    {
        private readonly OpenGaussScalarKind _kind;

        private OpenGaussScalarTypeMapping(
            OpenGaussScalarKind kind,
            RelationalTypeMappingParameters parameters)
            : base(parameters)
            => _kind = kind;

        internal static OpenGaussScalarTypeMapping Create(
            OpenGaussScalarKind kind,
            Type clrType,
            JsonValueReaderWriter readerWriter,
            string storeType,
            DbType? dbType,
            int? size = null,
            int? precision = null,
            int? scale = null,
            bool fixedLength = false,
            StoreTypePostfix postfix = StoreTypePostfix.None)
            => new(
                kind,
                new RelationalTypeMappingParameters(
                    new CoreTypeMappingParameters(clrType, jsonValueReaderWriter: readerWriter),
                    storeType,
                    postfix,
                    dbType,
                    unicode: true,
                    size: size,
                    fixedLength: fixedLength,
                    precision: precision,
                    scale: scale));

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenGaussScalarTypeMapping(_kind, parameters);

        protected override string ProcessStoreType(
            RelationalTypeMappingParameters parameters,
            string storeType,
            string storeTypeNameBase)
            => _kind switch
            {
                OpenGaussScalarKind.Decimal => parameters.Precision is null
                    ? storeType
                    : parameters.Scale is null
                        ? $"numeric({parameters.Precision})"
                        : $"numeric({parameters.Precision},{parameters.Scale})",
                OpenGaussScalarKind.Timestamp => parameters.Precision is { } timestampPrecision
                    ? $"timestamp({timestampPrecision}) without time zone"
                    : storeType,
                OpenGaussScalarKind.TimestampTzDate or OpenGaussScalarKind.TimestampTzOffset =>
                    parameters.Precision is { } timestamptzPrecision
                        ? $"timestamp({timestamptzPrecision}) with time zone"
                        : storeType,
                OpenGaussScalarKind.Time or OpenGaussScalarKind.TimeSpanTime => parameters.Precision is { } timePrecision
                    ? $"time({timePrecision}) without time zone"
                    : storeType,
                OpenGaussScalarKind.Interval => parameters.Precision is { } intervalPrecision
                    ? $"interval({intervalPrecision})"
                    : storeType,
                _ => base.ProcessStoreType(parameters, storeType, storeTypeNameBase)
            };

        protected override void ConfigureParameter(DbParameter parameter)
        {
            if (parameter is not OpenGaussParameter openGaussParameter)
            {
                throw new InvalidOperationException(
                    $"OpenGauss type mapping '{GetType().Name}' cannot configure parameter type '{parameter.GetType().Name}'.");
            }

            base.ConfigureParameter(parameter);

            if (Parameters.DbType is null)
            {
                switch (_kind)
                {
                    case OpenGaussScalarKind.TimestampTzDate:
                    case OpenGaussScalarKind.TimestampTzOffset:
                        openGaussParameter.DataTypeName = "timestamp with time zone";
                        break;
                    case OpenGaussScalarKind.Interval:
                        openGaussParameter.DataTypeName = "interval";
                        break;
                }
            }

            if (Precision is { } precision)
            {
                openGaussParameter.Precision = checked((byte)precision);
            }

            if (Size is { } size)
            {
                openGaussParameter.Size = size;
            }

            if (Scale is { } scale)
            {
                openGaussParameter.Scale = checked((byte)scale);
            }

            ValidateTemporalValue(openGaussParameter.Value);
        }

        private void ValidateTemporalValue(object? value)
        {
            if (value is null or DBNull)
            {
                return;
            }

            switch (_kind)
            {
                case OpenGaussScalarKind.Timestamp
                    when value is DateTime dateTime
                    && dateTime.Kind != DateTimeKind.Unspecified:
                    throw new InvalidCastException(
                        $"Cannot write DateTime with Kind={dateTime.Kind} to 'timestamp without time zone'; use a timestamp with time zone mapping for UTC values.");

                case OpenGaussScalarKind.TimestampTzDate
                    when value is DateTime dateTime
                    && dateTime.Kind != DateTimeKind.Utc:
                    throw new InvalidCastException(
                        $"Cannot write DateTime with Kind={dateTime.Kind} to 'timestamp with time zone'; only UTC DateTime values are supported.");

                case OpenGaussScalarKind.TimestampTzDate or OpenGaussScalarKind.TimestampTzOffset
                    when value is DateTimeOffset dateTimeOffset
                    && dateTimeOffset.Offset != TimeSpan.Zero:
                    throw new InvalidCastException(
                        $"Cannot write DateTimeOffset with Offset={dateTimeOffset.Offset} to 'timestamp with time zone'; only offset zero (UTC) is supported.");
            }
        }

        protected override string GenerateNonNullSqlLiteral(object value)
            => _kind switch
            {
                OpenGaussScalarKind.Boolean => (bool)value ? "TRUE" : "FALSE",
                OpenGaussScalarKind.SmallInt or OpenGaussScalarKind.Integer or OpenGaussScalarKind.BigInt =>
                    Convert.ToString(value, CultureInfo.InvariantCulture)!,
                OpenGaussScalarKind.Decimal =>
                    Convert.ToDecimal(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
                OpenGaussScalarKind.Real => FormatFloatingPoint(Convert.ToSingle(value, CultureInfo.InvariantCulture)),
                OpenGaussScalarKind.Double => FormatFloatingPoint(Convert.ToDouble(value, CultureInfo.InvariantCulture)),
                OpenGaussScalarKind.String => FormatString((string)value),
                OpenGaussScalarKind.ByteArray => FormatByteArray((byte[])value),
                OpenGaussScalarKind.Guid => $"'{((Guid)value):D}'::uuid",
                OpenGaussScalarKind.Timestamp => FormatTimestamp((DateTime)value),
                OpenGaussScalarKind.TimestampTzDate => FormatTimestampTz((DateTime)value),
                OpenGaussScalarKind.TimestampTzOffset => FormatTimestampTz((DateTimeOffset)value),
                OpenGaussScalarKind.Date => $"DATE '{((DateOnly)value):yyyy-MM-dd}'",
                OpenGaussScalarKind.Time => FormatTime((TimeOnly)value),
                OpenGaussScalarKind.TimeSpanTime => FormatTime((TimeSpan)value),
                OpenGaussScalarKind.Interval => FormatInterval((TimeSpan)value),
                _ => throw new NotSupportedException($"Unsupported scalar kind '{_kind}'.")
            };

        private static string FormatString(string value)
        {
            if (value.IndexOf('\0') >= 0)
            {
                throw new ArgumentException("PostgreSQL text values cannot contain NUL characters.", nameof(value));
            }

            return "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
        }

        private static string FormatByteArray(byte[] value)
        {
            var builder = new StringBuilder(value.Length * 2 + 11);
            builder.Append("BYTEA E'\\\\x");
            foreach (var b in value)
            {
                builder.Append(b.ToString("X2", CultureInfo.InvariantCulture));
            }

            builder.Append('\'');
            return builder.ToString();
        }

        private static string FormatFloatingPoint(double value)
        {
            if (double.IsNaN(value))
            {
                return "'NaN'";
            }

            if (double.IsPositiveInfinity(value))
            {
                return "'Infinity'";
            }

            if (double.IsNegativeInfinity(value))
            {
                return "'-Infinity'";
            }

            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string FormatTimestamp(DateTime value)
        {
            if (value.Kind != DateTimeKind.Unspecified)
            {
                throw new ArgumentException(
                    $"A 'timestamp without time zone' literal cannot be generated for DateTimeKind.{value.Kind}; use an Unspecified DateTime.");
            }

            return $"TIMESTAMP '{value.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture)}'";
        }

        private static string FormatTimestampTz(DateTime value)
        {
            if (value.Kind != DateTimeKind.Utc)
            {
                throw new ArgumentException(
                    $"A 'timestamp with time zone' literal cannot be generated for DateTimeKind.{value.Kind}; use a UTC DateTime.");
            }

            return $"TIMESTAMPTZ '{value.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture)}+00:00'";
        }

        private static string FormatTimestampTz(DateTimeOffset value)
        {
            if (value.Offset != TimeSpan.Zero)
            {
                throw new ArgumentException(
                    $"A 'timestamp with time zone' literal cannot be generated for DateTimeOffset with offset {value.Offset}; only offset zero is supported.");
            }

            return $"TIMESTAMPTZ '{value.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture)}+00:00'";
        }

        private static string FormatTime(TimeOnly value)
            => $"TIME '{value.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture)}'";

        private static string FormatTime(TimeSpan value)
            => $"TIME '{value.ToString("hh\\:mm\\:ss\\.FFFFFFF", CultureInfo.InvariantCulture)}'";

        private static string FormatInterval(TimeSpan value)
        {
            var seconds = (decimal)value.Ticks / TimeSpan.TicksPerSecond;
            return $"INTERVAL '{seconds.ToString(CultureInfo.InvariantCulture)} seconds'";
        }
    }
}
