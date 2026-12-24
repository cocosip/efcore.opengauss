using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using OpenGaussConnector;
#pragma warning disable CS1591 // EF Core 8 compiled models require public mapping types with a Default property.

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

    public sealed class OpenGaussScalarTypeMapping : RelationalTypeMapping
    {
        private readonly OpenGaussScalarKind _kind;

        public static OpenGaussScalarTypeMapping Default { get; } = Create(
            OpenGaussScalarKind.String,
            typeof(string),
            JsonStringReaderWriter.Instance,
            "text",
            System.Data.DbType.String);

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
            StoreTypePostfix postfix = StoreTypePostfix.None,
            ValueConverter? converter = null)
            => new(
                kind,
                new RelationalTypeMappingParameters(
                    new CoreTypeMappingParameters(
                        clrType,
                        converter: converter,
                        jsonValueReaderWriter: readerWriter),
                    storeType,
                    postfix,
                    dbType,
                    unicode: true,
                    size: size,
                    fixedLength: fixedLength,
                    precision: precision,
                    scale: scale));

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenGaussScalarTypeMapping(InferKind(parameters.CoreParameters.ClrType, parameters.StoreType), parameters);

        private static OpenGaussScalarKind InferKind(Type clrType, string storeType)
        {
            var normalized = storeType.ToLowerInvariant();
            if (normalized.StartsWith("timestamp", StringComparison.Ordinal))
            {
                if (!normalized.Contains("with time zone", StringComparison.Ordinal))
                {
                    return OpenGaussScalarKind.Timestamp;
                }

                return clrType == typeof(DateTimeOffset)
                    ? OpenGaussScalarKind.TimestampTzOffset
                    : OpenGaussScalarKind.TimestampTzDate;
            }

            if (normalized.StartsWith("time", StringComparison.Ordinal))
            {
                return clrType == typeof(TimeSpan)
                    ? OpenGaussScalarKind.TimeSpanTime
                    : OpenGaussScalarKind.Time;
            }

            if (normalized.StartsWith("interval", StringComparison.Ordinal))
            {
                return OpenGaussScalarKind.Interval;
            }

            return normalized.Split('(')[0].Trim() switch
            {
                "boolean" or "bool" => OpenGaussScalarKind.Boolean,
                "smallint" or "int2" => OpenGaussScalarKind.SmallInt,
                "integer" or "int" or "int4" => OpenGaussScalarKind.Integer,
                "bigint" or "int8" => OpenGaussScalarKind.BigInt,
                "numeric" or "decimal" or "money" => OpenGaussScalarKind.Decimal,
                "real" or "float4" => OpenGaussScalarKind.Real,
                "double precision" or "float8" => OpenGaussScalarKind.Double,
                "bytea" => OpenGaussScalarKind.ByteArray,
                "uuid" => OpenGaussScalarKind.Guid,
                "date" => OpenGaussScalarKind.Date,
                _ when clrType == typeof(bool) => OpenGaussScalarKind.Boolean,
                _ when clrType == typeof(short) => OpenGaussScalarKind.SmallInt,
                _ when clrType == typeof(int) => OpenGaussScalarKind.Integer,
                _ when clrType == typeof(long) => OpenGaussScalarKind.BigInt,
                _ when clrType == typeof(decimal) => OpenGaussScalarKind.Decimal,
                _ when clrType == typeof(float) => OpenGaussScalarKind.Real,
                _ when clrType == typeof(double) => OpenGaussScalarKind.Double,
                _ when clrType == typeof(Guid) => OpenGaussScalarKind.Guid,
                _ when clrType == typeof(byte[]) => OpenGaussScalarKind.ByteArray,
                _ when clrType == typeof(DateOnly) => OpenGaussScalarKind.Date,
                _ when clrType == typeof(TimeOnly) => OpenGaussScalarKind.Time,
                _ => OpenGaussScalarKind.String
            };
        }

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

            if (_kind is OpenGaussScalarKind.TimestampTzDate or OpenGaussScalarKind.TimestampTzOffset
                && openGaussParameter.Value is DateTimeOffset { Offset: var offset } dateTimeOffset
                && offset != TimeSpan.Zero)
            {
                // The Connector only sends UTC-offset DateTimeOffset parameters for
                // timestamp with time zone. Normalize to the same instant in UTC.
                openGaussParameter.Value = dateTimeOffset.ToUniversalTime();
            }

            openGaussParameter.DataTypeName = StoreType;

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
            => $"TIMESTAMPTZ '{value.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture)}+00:00'";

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
