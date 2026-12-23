using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class MappingParameterTests
    {
        public static TheoryData<OpenGaussCompatibilityMode> Modes
            => OptionsAndMappingsTests.Modes;

        [Fact]
        public void Parameters_carry_explicit_types_nulls_and_converted_values()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var source = context.GetService<IRelationalTypeMappingSource>();
            using var command = new OpenGaussCommand();

            var stringMapping = source.FindMapping(typeof(string))!;
            var stringParameter = stringMapping.CreateParameter(command, "@s", "O'Reilly");
            var typedStringParameter = Assert.IsType<OpenGaussParameter>(stringParameter);
            Assert.Equal("text", typedStringParameter.DataTypeName);
            Assert.Equal(DbType.String, stringParameter.DbType);
            Assert.Equal("O'Reilly", stringParameter.Value);

            var fixedStringMapping = source.FindMapping("character(5)")!;
            var fixedStringParameter = Assert.IsType<OpenGaussParameter>(
                fixedStringMapping.CreateParameter(command, "@fixed", "ab"));
            Assert.Equal(DbType.StringFixedLength, fixedStringParameter.DbType);
            Assert.Equal("character(5)", fixedStringParameter.DataTypeName);
            Assert.Equal(5, fixedStringParameter.Size);
            var varyingStringParameter = source.FindMapping("character varying(100)")!
                .CreateParameter(command, "@varying", "text");
            Assert.Equal(DbType.String, varyingStringParameter.DbType);
            Assert.Equal("character varying(100)", Assert.IsType<OpenGaussParameter>(varyingStringParameter).DataTypeName);
            Assert.Equal(100, varyingStringParameter.Size);

            var intMapping = source.FindMapping(typeof(int))!;
            Assert.IsAssignableFrom<IntTypeMapping>(intMapping);
            var nullParameter = intMapping.CreateParameter(command, "@n", null, nullable: true);
            Assert.Equal(DbType.Int32, nullParameter.DbType);
            Assert.Equal(DBNull.Value, nullParameter.Value);
            Assert.True(nullParameter.IsNullable);

            var ulongMapping = source.FindMapping(typeof(ulong))!;
            Assert.Equal("numeric(20,0)", ulongMapping.StoreType);
            var ulongParameter = ulongMapping.CreateParameter(command, "@u", ulong.MaxValue);
            Assert.Equal(DbType.Decimal, ulongParameter.DbType);
            Assert.Equal("numeric(20,0)", Assert.IsType<OpenGaussParameter>(ulongParameter).DataTypeName);
            Assert.Equal(18446744073709551615m, ulongParameter.Value);

            Assert.Equal(DbType.Boolean, source.FindMapping(typeof(bool))!.CreateParameter(command, "@b", true).DbType);
            Assert.Equal(DbType.Binary, source.FindMapping(typeof(byte[]))!.CreateParameter(command, "@bin", new byte[] { 1, 2 }).DbType);
            Assert.Equal(DbType.Guid, source.FindMapping(typeof(Guid))!.CreateParameter(command, "@g", Guid.Empty).DbType);
            Assert.Equal(DbType.Date, source.FindMapping(typeof(DateOnly))!.CreateParameter(command, "@date", new DateOnly(2026, 1, 2)).DbType);
            Assert.Equal(DbType.Time, source.FindMapping(typeof(TimeOnly))!.CreateParameter(command, "@time", new TimeOnly(3, 4, 5)).DbType);

            var intervalParameter = source.FindMapping(typeof(TimeSpan))!.CreateParameter(command, "@i", TimeSpan.FromMinutes(2));
            Assert.Equal("interval", Assert.IsType<OpenGaussParameter>(intervalParameter).DataTypeName);

            var timestampMapping = source.FindMapping(typeof(DateTime))!;
            var timestampParameter = timestampMapping.CreateParameter(command, "@ts", new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Unspecified));
            Assert.Equal(DbType.DateTime2, timestampParameter.DbType);
            Assert.Equal("timestamp without time zone", Assert.IsType<OpenGaussParameter>(timestampParameter).DataTypeName);
            Assert.Throws<InvalidCastException>(() =>
                timestampMapping.CreateParameter(command, "@bad_utc", new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)));

            var offsetMapping = source.FindMapping(typeof(DateTimeOffset))!;
            var offsetParameter = offsetMapping.CreateParameter(command, "@dto", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
            Assert.Equal("timestamp with time zone", Assert.IsType<OpenGaussParameter>(offsetParameter).DataTypeName);
            var normalizedOffset = offsetMapping.CreateParameter(
                command,
                "@offset",
                new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(8)));
            Assert.Equal(
                new DateTimeOffset(2026, 1, 1, 19, 4, 5, TimeSpan.Zero),
                Assert.IsType<OpenGaussParameter>(normalizedOffset).Value);
        }

        [Fact]
        public void Sql_literals_escape_strings_and_validate_temporal_kinds()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var source = context.GetService<IRelationalTypeMappingSource>();

            Assert.Equal("TRUE", source.FindMapping(typeof(bool))!.GenerateSqlLiteral(true));
            Assert.Equal("42", source.FindMapping(typeof(int))!.GenerateSqlLiteral(42));
            Assert.Equal("'O''Reilly'", source.FindMapping(typeof(string))!.GenerateSqlLiteral("O'Reilly"));
            Assert.Throws<ArgumentException>(() =>
                source.FindMapping(typeof(string))!.GenerateSqlLiteral("bad\0text"));
            Assert.Equal("BYTEA E'\\\\x0102'", source.FindMapping(typeof(byte[]))!.GenerateSqlLiteral(new byte[] { 1, 2 }));
            Assert.Equal("'00000000-0000-0000-0000-000000000000'::uuid",
                source.FindMapping(typeof(Guid))!.GenerateSqlLiteral(Guid.Empty));
            Assert.Equal("DATE '2026-01-02'",
                source.FindMapping(typeof(DateOnly))!.GenerateSqlLiteral(new DateOnly(2026, 1, 2)));
            Assert.Equal("TIME '03:04:05'",
                source.FindMapping(typeof(TimeOnly))!.GenerateSqlLiteral(new TimeOnly(3, 4, 5)));
            Assert.Equal("INTERVAL '120 seconds'",
                source.FindMapping(typeof(TimeSpan))!.GenerateSqlLiteral(TimeSpan.FromMinutes(2)));

            var timestamp = source.FindMapping(typeof(DateTime))!;
            Assert.Equal("TIMESTAMP '2026-01-02 03:04:05'",
                timestamp.GenerateSqlLiteral(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Unspecified)));
            Assert.Throws<ArgumentException>(() =>
                timestamp.GenerateSqlLiteral(new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)));

            var offset = source.FindMapping(typeof(DateTimeOffset))!;
            Assert.Equal("TIMESTAMPTZ '2026-01-02 03:04:05+00:00'",
                offset.GenerateSqlLiteral(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero)));
            Assert.Equal("TIMESTAMPTZ '2026-01-01 19:04:05+00:00'",
                offset.GenerateSqlLiteral(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(8))));
        }

        [Fact]
        public void Precision_and_scale_are_preserved_on_mappings_and_parameters()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var source = context.GetService<IRelationalTypeMappingSource>();
            using var command = new OpenGaussCommand();

            var numeric = source.FindMapping("numeric(4,2)")!;
            var numericParameter = Assert.IsType<OpenGaussParameter>(
                numeric.CreateParameter(command, "@n", 12.34m));
            Assert.Equal("numeric(4,2)", numeric.StoreType);
            Assert.Equal(DbType.Decimal, numericParameter.DbType);
            Assert.Equal("numeric(4,2)", numericParameter.DataTypeName);
            Assert.Equal(4, numericParameter.Precision);
            Assert.Equal(2, numericParameter.Scale);

            var timestamp = source.FindMapping("timestamp(3) without time zone")!;
            var timestampParameter = Assert.IsType<OpenGaussParameter>(
                timestamp.CreateParameter(command, "@ts", new DateTime(2026, 1, 2, 3, 4, 5, 123, DateTimeKind.Unspecified)));
            Assert.Equal("timestamp(3) without time zone", timestamp.StoreType);
            Assert.Equal("timestamp(3) without time zone", timestampParameter.DataTypeName);
            Assert.Equal(3, timestampParameter.Precision);

            var offset = source.FindMapping("timestamp(3) with time zone")!;
            var offsetParameter = Assert.IsType<OpenGaussParameter>(
                offset.CreateParameter(command, "@tstz", new DateTimeOffset(2026, 1, 2, 3, 4, 5, 123, TimeSpan.Zero)));
            Assert.Equal("timestamp(3) with time zone", offset.StoreType);
            Assert.Equal("timestamp(3) with time zone", offsetParameter.DataTypeName);
            Assert.Equal(3, offsetParameter.Precision);

            var time = source.FindMapping("time(2) without time zone")!;
            var timeParameter = Assert.IsType<OpenGaussParameter>(
                time.CreateParameter(command, "@t", new TimeOnly(3, 4, 5, 123)));
            Assert.Equal("time(2) without time zone", time.StoreType);
            Assert.Equal("time(2) without time zone", timeParameter.DataTypeName);
            Assert.Equal(2, timeParameter.Precision);

            var interval = source.FindMapping("interval(2)")!;
            var intervalParameter = Assert.IsType<OpenGaussParameter>(
                interval.CreateParameter(command, "@i", TimeSpan.FromSeconds(2)));
            Assert.Equal("interval(2)", interval.StoreType);
            Assert.Equal("interval(2)", intervalParameter.DataTypeName);
            Assert.Equal(2, intervalParameter.Precision);
        }

        [Fact]
        public void B_mode_interval_precision_uses_supported_syntax()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.B);
            var source = context.GetService<IRelationalTypeMappingSource>();
            using var command = new OpenGaussCommand();

            var interval = source.FindMapping("interval(2)")!;
            var parameter = Assert.IsType<OpenGaussParameter>(
                interval.CreateParameter(command, "@i", TimeSpan.FromSeconds(2)));

            Assert.Equal("interval", interval.StoreType);
            Assert.Equal("interval", parameter.DataTypeName);
            Assert.Null(interval.Precision);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Mode_specific_date_and_decimal_mappings_match_server_semantics(
            OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode);
            var source = context.GetService<IRelationalTypeMappingSource>();
            using var command = new OpenGaussCommand();

            var dateMapping = source.FindMapping(typeof(DateOnly))!;
            var dateParameter = Assert.IsType<OpenGaussParameter>(
                dateMapping.CreateParameter(command, "@d", new DateOnly(2026, 12, 22)));
            if (mode == OpenGaussCompatibilityMode.A)
            {
                Assert.Equal("timestamp without time zone", dateMapping.StoreType);
                Assert.Equal("timestamp without time zone", dateParameter.DataTypeName);
                Assert.Equal(DbType.DateTime2, dateParameter.DbType);
                Assert.Equal(
                    new DateTime(2026, 12, 22, 0, 0, 0, DateTimeKind.Unspecified),
                    dateParameter.Value);
            }
            else
            {
                Assert.Equal("date", dateMapping.StoreType);
                Assert.Equal("date", dateParameter.DataTypeName);
                Assert.Equal(DbType.Date, dateParameter.DbType);
                Assert.Equal(new DateOnly(2026, 12, 22), dateParameter.Value);
            }

            var decimalMapping = source.FindMapping(typeof(decimal))!;
            var decimalParameter = Assert.IsType<OpenGaussParameter>(
                decimalMapping.CreateParameter(command, "@m", 30.25m));
            if (mode == OpenGaussCompatibilityMode.B)
            {
                Assert.Equal("numeric(38,18)", decimalMapping.StoreType);
                Assert.Equal("numeric(38,18)", decimalParameter.DataTypeName);
                Assert.Equal(38, decimalParameter.Precision);
                Assert.Equal(18, decimalParameter.Scale);
            }
            else
            {
                Assert.Equal("numeric", decimalMapping.StoreType);
                Assert.Equal("numeric", decimalParameter.DataTypeName);
            }
        }

        [Fact]
        public void Scaffolding_precision_probe_accepts_unconstrained_precision_with_scale()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var source = context.GetService<IRelationalTypeMappingSource>();
            var probe = source.FindMapping(
                typeof(decimal),
                storeTypeName: null,
                precision: null,
                scale: 4);
            Assert.NotNull(probe);
            Assert.Null(probe.Precision);
            Assert.Equal("numeric", probe.StoreType);
        }

        [Fact]
        public void Primitive_collection_contains_and_tag_comments_generate_sql()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var ids = new[] { 1, 2, 3 };
            var sql = context.Blogs
                .TagWith("provider-test")
                .Where(b => ids.Contains(b.Id))
                .ToQueryString();

            Assert.Contains("-- provider-test", sql, StringComparison.Ordinal);
            Assert.Contains("IN (", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("@", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("$1", sql, StringComparison.Ordinal);
        }

        [Fact]
        public void Primitive_collection_parameters_use_explicit_connector_array_type_names()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var source = context.GetService<IRelationalTypeMappingSource>();
            using var command = new OpenGaussCommand();

            var intArrayMapping = source.FindMapping(typeof(int[]))!;
            Assert.Equal("integer[]", intArrayMapping.StoreType);
            var intParameter = Assert.IsType<OpenGaussParameter>(
                intArrayMapping.CreateParameter(command, "@ids", new[] { 1, 2 }));
            Assert.Equal("integer[]", intParameter.DataTypeName);
            Assert.Equal(new[] { 1, 2 }, Assert.IsType<int[]>(intParameter.Value));

            var listMapping = source.FindMapping(typeof(List<int>))!;
            Assert.Equal("integer[]", listMapping.StoreType);
            var listParameter = Assert.IsType<OpenGaussParameter>(
                listMapping.CreateParameter(command, "@ids", new List<int> { 3, 4 }));
            Assert.Equal("integer[]", listParameter.DataTypeName);

            var stringArrayMapping = source.FindMapping(typeof(string[]))!;
            Assert.Equal("text[]", stringArrayMapping.StoreType);
            var stringParameter = Assert.IsType<OpenGaussParameter>(
                stringArrayMapping.CreateParameter(command, "@names", new[] { "a", "b" }));
            Assert.Equal("text[]", stringParameter.DataTypeName);
        }

        [Fact]
        public void Collection_parameter_modes_generate_in_predicates()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var ids = new[] { 1, 2, 3 };

            var constantSql = context.Blogs
                .Where(b => EF.Constant(ids).Contains(b.Id))
                .ToQueryString();
            Assert.Contains("IN (1, 2, 3)", constantSql, StringComparison.Ordinal);

            var multipleSql = context.Blogs
                .Where(b => EF.MultipleParameters(ids).Contains(b.Id))
                .ToQueryString();
            Assert.Contains("IN (", multipleSql, StringComparison.Ordinal);
            Assert.Contains("@", multipleSql, StringComparison.Ordinal);
            Assert.DoesNotContain("$1", multipleSql, StringComparison.Ordinal);

            var emptySql = context.Blogs
                .Where(b => Array.Empty<int>().Contains(b.Id))
                .ToQueryString();
            Assert.Contains("WHERE", emptySql, StringComparison.OrdinalIgnoreCase);
        }
    }
}
