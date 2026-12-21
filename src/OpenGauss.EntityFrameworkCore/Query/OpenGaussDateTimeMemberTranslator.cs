using System.Reflection;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace OpenGauss.EntityFrameworkCore.Query
{
    internal sealed class OpenGaussDateTimeMemberTranslator : IMemberTranslator
    {
        private readonly ISqlExpressionFactory _sqlExpressionFactory;
        private readonly RelationalTypeMapping _timestampMapping;
        private readonly RelationalTypeMapping _timeMapping;
        private readonly RelationalTypeMapping _timeSpanTimeMapping;
        private readonly RelationalTypeMapping _textMapping;

        public OpenGaussDateTimeMemberTranslator(
            IRelationalTypeMappingSource typeMappingSource,
            ISqlExpressionFactory sqlExpressionFactory)
        {
            _sqlExpressionFactory = sqlExpressionFactory;
            _timestampMapping = typeMappingSource.FindMapping(typeof(DateTime), "timestamp without time zone")!;
            _timeMapping = typeMappingSource.FindMapping(typeof(TimeOnly), "time without time zone")!;
            _timeSpanTimeMapping = typeMappingSource.FindMapping(typeof(TimeSpan), "time without time zone")!;
            _textMapping = typeMappingSource.FindMapping(typeof(string))!;
        }

        public SqlExpression? Translate(
            SqlExpression? instance,
            MemberInfo member,
            Type returnType,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            var declaringType = member.DeclaringType;
            if (instance is null
                || declaringType is null
                || declaringType != typeof(DateTime)
                    && declaringType != typeof(DateTimeOffset)
                    && declaringType != typeof(DateOnly)
                    && declaringType != typeof(TimeOnly))
            {
                return null;
            }

            if (declaringType == typeof(DateTimeOffset))
            {
                if (member.Name == nameof(DateTimeOffset.DateTime))
                {
                    return ToUtcTimestamp(instance);
                }

                if (member.Name == nameof(DateTimeOffset.UtcDateTime))
                {
                    return ToUtcTimestamp(instance);
                }

                if (member.Name == nameof(DateTimeOffset.Date))
                {
                    return DateTruncDay(ToUtcTimestamp(instance));
                }
            }

            if (declaringType == typeof(DateTime))
            {
                if (member.Name == nameof(DateTime.Date))
                {
                    return DateTruncDay(ToUtcTimestamp(instance));
                }

                if (member.Name == nameof(DateTime.TimeOfDay))
                {
                    return _sqlExpressionFactory.Convert(
                        ToUtcTimestamp(instance),
                        typeof(TimeSpan),
                        _timeSpanTimeMapping);
                }
            }

            if (declaringType == typeof(DateOnly) && member.Name == nameof(DateOnly.DayNumber))
            {
                return _sqlExpressionFactory.Convert(
                    _sqlExpressionFactory.Subtract(
                        instance,
                        _sqlExpressionFactory.Constant(new DateOnly(1, 1, 1))),
                    typeof(int));
            }

            var timestamp = declaringType == typeof(TimeOnly)
                ? instance
                : ToUtcTimestamp(instance);

            return member.Name switch
            {
                nameof(DateTime.Year) or nameof(DateTimeOffset.Year) or nameof(DateOnly.Year)
                    => DatePart(timestamp, "year"),
                nameof(DateTime.Month) or nameof(DateTimeOffset.Month) or nameof(DateOnly.Month)
                    => DatePart(timestamp, "month"),
                nameof(DateTime.Day) or nameof(DateTimeOffset.Day) or nameof(DateOnly.Day)
                    => DatePart(timestamp, "day"),
                nameof(DateTime.DayOfYear) or nameof(DateTimeOffset.DayOfYear) or nameof(DateOnly.DayOfYear)
                    => DatePart(timestamp, "doy"),
                nameof(DateTime.DayOfWeek) or nameof(DateTimeOffset.DayOfWeek) or nameof(DateOnly.DayOfWeek)
                    => DatePart(timestamp, "dow"),
                nameof(DateTime.Hour) or nameof(DateTimeOffset.Hour) or nameof(TimeOnly.Hour)
                    => DatePart(timestamp, "hour"),
                nameof(DateTime.Minute) or nameof(DateTimeOffset.Minute) or nameof(TimeOnly.Minute)
                    => DatePart(timestamp, "minute"),
                nameof(DateTime.Second) or nameof(DateTimeOffset.Second) or nameof(TimeOnly.Second)
                    => DatePart(timestamp, "second"),
                nameof(DateTime.Millisecond) or nameof(DateTimeOffset.Millisecond) or nameof(TimeOnly.Millisecond)
                    => _sqlExpressionFactory.Modulo(
                        _sqlExpressionFactory.Convert(
                            _sqlExpressionFactory.Function(
                                "date_part",
                                [_sqlExpressionFactory.Constant("milliseconds"), timestamp],
                                nullable: true,
                                argumentsPropagateNullability: [true, true],
                                returnType: typeof(double)),
                            typeof(int)),
                        _sqlExpressionFactory.Constant(1000)),
                _ => null
            };
        }

        private SqlExpression DatePart(SqlExpression instance, string part)
            => _sqlExpressionFactory.Convert(
                _sqlExpressionFactory.Function(
                    "date_part",
                    [_sqlExpressionFactory.Constant(part), instance],
                    nullable: true,
                    argumentsPropagateNullability: [true, true],
                    returnType: typeof(double)),
                typeof(int));

        private SqlExpression DateTruncDay(SqlExpression instance)
            => _sqlExpressionFactory.Function(
                "date_trunc",
                [_sqlExpressionFactory.Constant("day"), instance],
                nullable: true,
                argumentsPropagateNullability: [true, true],
                returnType: typeof(DateTime),
                typeMapping: _timestampMapping);

        private SqlExpression ToUtcTimestamp(SqlExpression instance)
        {
            var mapping = instance.TypeMapping;
            if (mapping is not null
                && (mapping.StoreType.StartsWith("timestamp with time zone", StringComparison.OrdinalIgnoreCase)
                    || mapping.StoreType.StartsWith("timestamptz", StringComparison.OrdinalIgnoreCase)))
            {
                return new AtTimeZoneExpression(
                    instance,
                    _sqlExpressionFactory.Constant("UTC", _textMapping),
                    typeof(DateTime),
                    _timestampMapping);
            }

            return instance;
        }
    }

    internal sealed class OpenGaussTimeSpanMemberTranslator : IMemberTranslator
    {
        private readonly ISqlExpressionFactory _sqlExpressionFactory;

        public OpenGaussTimeSpanMemberTranslator(ISqlExpressionFactory sqlExpressionFactory)
            => _sqlExpressionFactory = sqlExpressionFactory;

        public SqlExpression? Translate(
            SqlExpression? instance,
            MemberInfo member,
            Type returnType,
            IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            if (instance is null
                || member.DeclaringType != typeof(TimeSpan)
                || instance.TypeMapping?.StoreType != "interval")
            {
                return null;
            }

            return member.Name switch
            {
                nameof(TimeSpan.Days) => Component("day"),
                nameof(TimeSpan.Hours) => Component("hour"),
                nameof(TimeSpan.Minutes) => Component("minute"),
                nameof(TimeSpan.Seconds) => Component("second"),
                nameof(TimeSpan.Milliseconds) => _sqlExpressionFactory.Modulo(
                    _sqlExpressionFactory.Convert(EpochMilliseconds(instance), typeof(int)),
                    _sqlExpressionFactory.Constant(1000)),
                nameof(TimeSpan.TotalDays) => _sqlExpressionFactory.Divide(Epoch(instance), _sqlExpressionFactory.Constant(86400.0)),
                nameof(TimeSpan.TotalHours) => _sqlExpressionFactory.Divide(Epoch(instance), _sqlExpressionFactory.Constant(3600.0)),
                nameof(TimeSpan.TotalMinutes) => _sqlExpressionFactory.Divide(Epoch(instance), _sqlExpressionFactory.Constant(60.0)),
                nameof(TimeSpan.TotalSeconds) => Epoch(instance),
                nameof(TimeSpan.TotalMilliseconds) => _sqlExpressionFactory.Multiply(Epoch(instance), _sqlExpressionFactory.Constant(1000.0)),
                _ => null
            };

            SqlExpression Epoch(SqlExpression value)
                => _sqlExpressionFactory.Function(
                    "date_part",
                    [_sqlExpressionFactory.Constant("epoch"), value],
                    nullable: true,
                    argumentsPropagateNullability: [true, true],
                    returnType: typeof(double));

            SqlExpression EpochMilliseconds(SqlExpression value)
                => _sqlExpressionFactory.Function(
                    "date_part",
                    [_sqlExpressionFactory.Constant("milliseconds"), value],
                    nullable: true,
                    argumentsPropagateNullability: [true, true],
                    returnType: typeof(double));

            SqlExpression Component(string part)
                => _sqlExpressionFactory.Convert(
                    _sqlExpressionFactory.Function(
                        "date_part",
                        [_sqlExpressionFactory.Constant(part), instance],
                        nullable: true,
                        argumentsPropagateNullability: [true, true],
                        returnType: typeof(double)),
                    typeof(int));
        }
    }
}
