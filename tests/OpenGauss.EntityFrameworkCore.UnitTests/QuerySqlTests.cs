using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class QuerySqlTests
    {
        public static TheoryData<OpenGaussConnector.OpenGaussCompatibilityMode> Modes
            => OptionsAndMappingsTests.Modes;

        [Theory]
        [MemberData(nameof(Modes))]
        public void Like_and_pattern_matches_are_escaped_and_mode_quoted(
            OpenGaussConnector.OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var quote = mode == OpenGaussConnector.OpenGaussCompatibilityMode.B ? "`" : "\"";
            var prefix = "a%b_c\\";

            var sql = context.Blogs
                .Where(b => b.Name.StartsWith(prefix)
                    && b.Name.EndsWith("z")
                    && b.Name.Contains("_")
                    && EF.Functions.Like(b.Name, "%x_y%")
                    && EF.Functions.Like(b.Name, "%x_y%", "!"))
                .ToQueryString();

            Assert.Contains($"{quote}Name{quote}", sql, StringComparison.Ordinal);
            Assert.Contains($"FROM {quote}Blogs{quote} AS {quote}b{quote}", sql, StringComparison.Ordinal);
            Assert.Contains(@"LIKE @__prefix_0_startswith ESCAPE '\'", sql, StringComparison.Ordinal);
            Assert.Contains(
                mode == OpenGaussConnector.OpenGaussCompatibilityMode.A ? "ESCAPE chr(1)" : @"ESCAPE ''",
                sql,
                StringComparison.Ordinal);
            Assert.Contains("ESCAPE '!'", sql, StringComparison.Ordinal);

            var literalSql = context.Blogs
                .Where(b => b.Name.StartsWith("50%_") && b.Name.EndsWith("z_"))
                .ToQueryString();
            Assert.Contains(@"LIKE '50\%\_%' ESCAPE '\'", literalSql, StringComparison.Ordinal);
            Assert.Contains(@"LIKE '%z\_' ESCAPE '\'", literalSql, StringComparison.Ordinal);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Two_argument_like_disables_default_backslash_escape(
            OpenGaussConnector.OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var sql = context.Blogs
                .Where(b => EF.Functions.Like(b.Name, "%a\\b%"))
                .ToQueryString();
            var escape = mode == OpenGaussConnector.OpenGaussCompatibilityMode.A ? "ESCAPE chr(1)" : @"ESCAPE ''";
            Assert.Contains($@"LIKE '%a\b%' {escape}", sql, StringComparison.Ordinal);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void String_methods_translate_to_postgres_compatible_functions(
            OpenGaussConnector.OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var sql = context.Blogs
                .Select(b => new
                {
                    Lower = b.Name.ToLower(),
                    Upper = b.Name.ToUpper(),
                    Len = b.Name.Length,
                    Rep = b.Name.Replace("a", "b"),
                    Sub = b.Name.Substring(1, 2),
                    Trim = b.Name.Trim(),
                    TrimStart = b.Name.TrimStart('x'),
                    TrimEnd = b.Name.TrimEnd('y'),
                    Index = b.Name.IndexOf("q"),
                    CharIndex = b.Name.IndexOf('q'),
                    Blank = string.IsNullOrWhiteSpace(b.Url),
                    Cat = b.Name + b.Url
                })
                .ToQueryString();

            Assert.Contains("lower(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("upper(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("length(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("replace(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("substring(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("btrim(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("ltrim(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("rtrim(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("strpos(", sql, StringComparison.OrdinalIgnoreCase);
            if (mode == OpenGaussConnector.OpenGaussCompatibilityMode.B)
            {
                Assert.Contains("CONCAT(", sql, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(" || ", sql, StringComparison.Ordinal);
            }
            else
            {
                Assert.Contains(" || ", sql, StringComparison.Ordinal);
            }
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Date_time_and_math_expressions_translate_without_client_evaluation(
            OpenGaussConnector.OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var sql = context.Blogs
                .Select(b => new
                {
                    CreatedYear = b.Created.Year,
                    CreatedMonth = b.Created.Month,
                    CreatedDay = b.Created.Day,
                    CreatedHour = b.Created.Hour,
                    CreatedMinute = b.Created.Minute,
                    CreatedSecond = b.Created.Second,
                    CreatedMillisecond = b.Created.Millisecond,
                    CreatedDayOfYear = b.Created.DayOfYear,
                    CreatedDate = b.Created.Date,
                    CreatedTimeOfDay = b.Created.TimeOfDay,
                    AddedDays = b.Created.AddDays(1),
                    AddedMonths = b.Created.AddMonths(2),
                    UpdatedUtc = b.Updated.UtcDateTime,
                    DayYear = b.Day.Year,
                    DayAdded = b.Day.AddDays(2),
                    AtHour = b.At.Hour,
                    AtAdded = b.At.AddMinutes(5),
                    Abs = Math.Abs(b.Score),
                    Rounded = Math.Round(b.Score, 2),
                    RoundedDouble = Math.Round((double)b.Score, 2),
                    RoundedFloat = Math.Round((float)b.Score, 2),
                    Power = Math.Pow((double)b.Score, 2.0),
                    Log10 = Math.Log10((double)b.Score),
                    Root = Math.Sqrt((double)b.Score)
                })
                .ToQueryString();

            Assert.Contains("date_part(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("date_trunc(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("AT TIME ZONE", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("INTERVAL", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("abs(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("round(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("AS numeric", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("AS double precision", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("AS real", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("power(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("log(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("sqrt(", sql, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Limit_offset_and_runtime_pattern_parameters_are_rendered()
        {
            using var context = new TestContext(OpenGaussConnector.OpenGaussCompatibilityMode.PG);
            var term = "needle";
            var sql = context.Blogs
                .Where(b => b.Name.Contains(term))
                .OrderByDescending(b => b.Id)
                .Skip(2)
                .Take(5)
                .ToQueryString();

            Assert.Contains("ORDER BY", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("LIMIT @", sql, StringComparison.Ordinal);
            Assert.Contains("OFFSET @", sql, StringComparison.Ordinal);
            Assert.Contains("ESCAPE '\\'", sql, StringComparison.Ordinal);
        }

        [Fact]
        public void TimeSpan_members_on_interval_translate()
        {
            using var context = new TestContext(OpenGaussConnector.OpenGaussCompatibilityMode.PG);
            var sql = context.Blogs
                .Select(b => new
                {
                    b.Duration.Days,
                    b.Duration.Hours,
                    b.Duration.TotalMinutes,
                    b.Duration.TotalSeconds
                })
                .ToQueryString();
            Assert.Contains("date_part('epoch'", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("date_part('day'", sql, StringComparison.OrdinalIgnoreCase);
        }
    }
}
