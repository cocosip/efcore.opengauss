using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore.Storage;
using NodaTime;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    internal enum OpenGaussNodaTimeKind
    {
        Instant,
        LocalDateTime,
        LocalDate,
        LocalDateAsTimestamp,
        LocalTime,
        OffsetTime,
        OffsetDateTime,
        ZonedDateTime,
        Duration,
        Period
    }

    internal sealed class OpenGaussNodaTimeTypeMapping : RelationalTypeMapping
    {
        private readonly OpenGaussNodaTimeKind _kind;

        private OpenGaussNodaTimeTypeMapping(
            OpenGaussNodaTimeKind kind,
            Type clrType,
            string storeType,
            Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter? converter = null)
            : base(new RelationalTypeMappingParameters(
                new CoreTypeMappingParameters(clrType, converter: converter),
                storeType,
                StoreTypePostfix.None))
            => _kind = kind;

        private OpenGaussNodaTimeTypeMapping(
            OpenGaussNodaTimeKind kind,
            RelationalTypeMappingParameters parameters)
            : base(parameters)
            => _kind = kind;

        public static OpenGaussNodaTimeTypeMapping CreateInstant()
            => new(OpenGaussNodaTimeKind.Instant, typeof(Instant), "timestamp with time zone");

        public static OpenGaussNodaTimeTypeMapping CreateLocalDateTime()
            => new(OpenGaussNodaTimeKind.LocalDateTime, typeof(LocalDateTime), "timestamp without time zone");

        public static OpenGaussNodaTimeTypeMapping CreateLocalDate()
            => new(OpenGaussNodaTimeKind.LocalDate, typeof(LocalDate), "date");

        public static OpenGaussNodaTimeTypeMapping CreateLocalDateAsTimestamp()
            => new(
                OpenGaussNodaTimeKind.LocalDateAsTimestamp,
                typeof(LocalDate),
                "timestamp without time zone",
                new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<LocalDate, LocalDateTime>(
                    date => date.AtMidnight(),
                    dateTime => dateTime.Date));

        public static OpenGaussNodaTimeTypeMapping CreateLocalTime()
            => new(OpenGaussNodaTimeKind.LocalTime, typeof(LocalTime), "time without time zone");

        public static OpenGaussNodaTimeTypeMapping CreateOffsetTime()
            => new(OpenGaussNodaTimeKind.OffsetTime, typeof(OffsetTime), "time with time zone");

        public static OpenGaussNodaTimeTypeMapping CreateTimestampTz(Type clrType)
            => clrType == typeof(ZonedDateTime)
                ? new(OpenGaussNodaTimeKind.ZonedDateTime, clrType, "timestamp with time zone")
                : new(OpenGaussNodaTimeKind.OffsetDateTime, clrType, "timestamp with time zone");

        public static OpenGaussNodaTimeTypeMapping CreateInterval(Type clrType)
            => clrType == typeof(Duration)
                ? new(OpenGaussNodaTimeKind.Duration, clrType, "interval")
                : new(OpenGaussNodaTimeKind.Period, clrType, "interval");

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenGaussNodaTimeTypeMapping(_kind, parameters);

        protected override void ConfigureParameter(DbParameter parameter)
        {
            if (parameter is not OpenGaussParameter openGaussParameter)
            {
                throw new InvalidOperationException(
                    $"OpenGauss NodaTime type mapping '{GetType().Name}' cannot configure parameter type '{parameter.GetType().Name}'.");
            }

            base.ConfigureParameter(parameter);
            if (_kind == OpenGaussNodaTimeKind.OffsetDateTime
                && openGaussParameter.Value is OffsetDateTime offsetDateTime
                && offsetDateTime.Offset != Offset.Zero)
            {
                // The Connector only sends UTC-offset timestamptz values. Preserve
                // the instant while normalizing the parameter value to UTC.
                openGaussParameter.Value = offsetDateTime.WithOffset(Offset.Zero);
            }
            else if (_kind == OpenGaussNodaTimeKind.ZonedDateTime
                && openGaussParameter.Value is ZonedDateTime zonedDateTime
                && zonedDateTime.Zone != DateTimeZone.Utc)
            {
                openGaussParameter.Value = zonedDateTime.ToInstant().InUtc();
            }
            else if (_kind == OpenGaussNodaTimeKind.LocalDateAsTimestamp
                && openGaussParameter.Value is LocalDate localDate)
            {
                openGaussParameter.Value = localDate.AtMidnight();
            }

            openGaussParameter.DataTypeName = StoreType;
        }

        protected override string GenerateNonNullSqlLiteral(object value)
        {
            switch (_kind)
            {
                case OpenGaussNodaTimeKind.Instant:
                    return FormatTimestampTz(((Instant)value).ToDateTimeUtc());
                case OpenGaussNodaTimeKind.OffsetDateTime:
                    return FormatTimestampTz(((OffsetDateTime)value).ToInstant().ToDateTimeUtc());
                case OpenGaussNodaTimeKind.ZonedDateTime:
                    return FormatTimestampTz(((ZonedDateTime)value).ToInstant().ToDateTimeUtc());
                case OpenGaussNodaTimeKind.LocalDateTime:
                    return "TIMESTAMP '" + ((LocalDateTime)value).ToString(
                        "yyyy-MM-dd HH:mm:ss.FFFFFFF",
                        CultureInfo.InvariantCulture) + "'";
                case OpenGaussNodaTimeKind.LocalDate:
                    return "DATE '" + ((LocalDate)value).ToString(
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture) + "'";
                case OpenGaussNodaTimeKind.LocalDateAsTimestamp:
                {
                    var localDate = value switch
                    {
                        LocalDate date => date,
                        LocalDateTime dateTime => dateTime.Date,
                        _ => throw new NotSupportedException("A LocalDate timestamp literal requires a LocalDate or LocalDateTime value.")
                    };
                    return "TIMESTAMP '" + new LocalDateTime(localDate.Year, localDate.Month, localDate.Day, 0, 0)
                        .ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture) + "'";
                }
                case OpenGaussNodaTimeKind.LocalTime:
                    return "TIME '" + FormatTime(((LocalTime)value).TickOfDay) + "'";
                case OpenGaussNodaTimeKind.OffsetTime:
                {
                    var offsetTime = (OffsetTime)value;
                    var offset = offsetTime.Offset.ToTimeSpan();
                    var sign = offset < TimeSpan.Zero ? "-" : "+";
                    return "TIME '" + FormatTime(offsetTime.TickOfDay)
                        + sign + offset.Duration().ToString("hh\\:mm", CultureInfo.InvariantCulture) + "'";
                }
                case OpenGaussNodaTimeKind.Duration:
                {
                    var seconds = (decimal)((Duration)value).ToTimeSpan().Ticks / TimeSpan.TicksPerSecond;
                    return "INTERVAL '" + seconds.ToString(CultureInfo.InvariantCulture) + " seconds'";
                }
                case OpenGaussNodaTimeKind.Period:
                    return "INTERVAL '" + ((Period)value).ToString() + "'";
                default:
                    throw new NotSupportedException($"Unsupported NodaTime mapping kind '{_kind}'.");
            }
        }

        private static string FormatTimestampTz(DateTime value)
            => "TIMESTAMPTZ '" + value.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture) + "+00:00'";

        private static string FormatTime(long tickOfDay)
            => TimeSpan.FromTicks(tickOfDay).ToString("hh\\:mm\\:ss\\.FFFFFFF", CultureInfo.InvariantCulture);
    }
}
