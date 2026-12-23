using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query;
using OpenGaussConnector;
using OpenGauss.EntityFrameworkCore.Query;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class QuerySqlAdvancedTests
    {
        public static TheoryData<OpenGaussCompatibilityMode> Modes
            => OptionsAndMappingsTests.Modes;

        [Theory]
        [MemberData(nameof(Modes))]
        public void Nested_bitwise_not_and_negation_are_parenthesized(OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);

            var sql = context.Posts
                .Select(p => ~(-(-(p.Id + 2))))
                .ToQueryString();

            var binarySql = context.Posts
                .Select(p => (~(-(-(p.Id + 2)))) % 3)
                .ToQueryString();

            if (mode == OpenGaussCompatibilityMode.B)
            {
                Assert.Contains("CAST((-1 - CAST(", sql, StringComparison.Ordinal);
                Assert.Contains(") AS bigint)", sql, StringComparison.Ordinal);
                Assert.DoesNotContain("~", sql, StringComparison.Ordinal);
            }
            else
            {
                Assert.Contains("~(-(-(", sql, StringComparison.Ordinal);
                Assert.Contains("(~(-(-(", binarySql, StringComparison.Ordinal);
            }
        }

        [Fact]
        public void B_mode_integer_division_xor_and_not_use_signed_sql()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.B, viaCallback: true);

            var sql = context.Posts
                .Select(p => new
                {
                    Division = p.Id / 2,
                    Xor = p.Id ^ 3,
                    Not = ~p.Id
                })
                .ToQueryString();

            Assert.Contains(") DIV (", sql, StringComparison.Ordinal);
            Assert.Contains(") ^ (", sql, StringComparison.Ordinal);
            Assert.Contains("CAST((-1 - CAST(", sql, StringComparison.Ordinal);
            Assert.Contains(") AS bigint)", sql, StringComparison.Ordinal);
            Assert.DoesNotContain(" # ", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("~", sql, StringComparison.Ordinal);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Joins_subqueries_and_set_operations_translate_with_mode_quotes(OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";

            var innerJoin = context.Blogs
                .Join(context.Posts, b => b.Id, p => p.BlogId, (b, p) => new { b.Name, p.Title })
                .ToQueryString();
            Assert.Contains("INNER JOIN", innerJoin, StringComparison.OrdinalIgnoreCase);
            Assert.Contains($"{quote}Blogs{quote}", innerJoin, StringComparison.Ordinal);
            Assert.Contains($"{quote}Posts{quote}", innerJoin, StringComparison.Ordinal);

            var leftJoin = context.Blogs
                .GroupJoin(context.Posts, b => b.Id, p => p.BlogId, (b, posts) => new { b, posts })
                .SelectMany(x => x.posts.DefaultIfEmpty(), (x, post) => new { x.b.Name, PostTitle = post!.Title })
                .ToQueryString();
            Assert.Contains("LEFT JOIN", leftJoin, StringComparison.OrdinalIgnoreCase);

            var correlated = context.Blogs
                .Where(b => context.Posts.Any(p => p.BlogId == b.Id))
                .ToQueryString();
            Assert.Contains("EXISTS", correlated, StringComparison.OrdinalIgnoreCase);
            Assert.Contains($"{quote}b{quote}.{quote}Id{quote}", correlated, StringComparison.Ordinal);

            var concat = context.Blogs.Select(b => new { Name = b.Name })
                .Concat(context.Blogs.Where(b => b.Id > 5).Select(b => new { Name = b.Name }))
                .ToQueryString();
            Assert.Contains("UNION ALL", concat, StringComparison.OrdinalIgnoreCase);

            var except = context.Blogs.Select(b => b.Name)
                .Except(context.Blogs.Where(b => b.Id > 8).Select(b => b.Name))
                .ToQueryString();
            Assert.Contains("EXCEPT", except, StringComparison.OrdinalIgnoreCase);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Include_grouping_aggregates_and_owned_shapes_translate(OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";

            var include = context.Blogs
                .Include(b => b.Posts)
                .Where(b => b.Posts.Count > 0)
                .ToQueryString();
            Assert.Contains($"{quote}Posts{quote}", include, StringComparison.Ordinal);
            Assert.Contains("LEFT JOIN", include, StringComparison.OrdinalIgnoreCase);

            var grouped = context.Posts
                .GroupBy(p => p.BlogId)
                .Select(g => new
                {
                    BlogId = g.Key,
                    Count = g.Count(),
                    MaxTitle = g.Max(p => p.Title),
                    TotalBig = g.Sum(p => (decimal)p.Big)
                })
                .ToQueryString();
            Assert.Contains("GROUP BY", grouped, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("count(*)", grouped, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("max(", grouped, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("sum(", grouped, StringComparison.OrdinalIgnoreCase);

            var nullAndNullOrEmpty = context.Blogs
                .Where(b => b.Url == null || string.IsNullOrEmpty(b.Url) && b.Name != "")
                .ToQueryString();
            Assert.Contains("IS NULL", nullAndNullOrEmpty, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("<> ''", nullAndNullOrEmpty, StringComparison.Ordinal);

            var aggregatedEmpty = context.Blogs
                .GroupBy(b => b.Active)
                .Select(g => new { g.Key, Count = g.Count(), DistinctNames = g.Select(b => b.Name).Distinct().Count() })
                .ToQueryString();
            Assert.Contains("GROUP BY", aggregatedEmpty, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void FromSqlRaw_and_ef_parameter_modes_work_offline()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var raw = context.Blogs
                .FromSqlRaw("SELECT * FROM \"Blogs\" WHERE \"Id\" > {0}", 3)
                .Where(b => b.Active)
                .ToQueryString();
            Assert.Contains("SELECT * FROM \"Blogs\"", raw, StringComparison.Ordinal);
            Assert.Contains("WHERE", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("$1", raw, StringComparison.Ordinal);

            var ids = new[] { 4, 5 };
            var multi = context.Blogs
                .Where(b => EF.MultipleParameters(ids).Contains(b.Id))
                .ToQueryString();
            Assert.Contains("IN (", multi, StringComparison.Ordinal);
            Assert.Contains("@", multi, StringComparison.Ordinal);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Ef_parameter_single_array_mode_uses_unnest_with_array_parameter(OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var ids = new[] { 4, 5 };
            var sql = context.Blogs
                .Where(b => EF.Parameter(ids).Contains(b.Id))
                .ToQueryString();
            Assert.Contains("FROM unnest(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("IN (", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("@", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("$1", sql, StringComparison.Ordinal);

            var listSql = context.Blogs
                .Where(b => EF.Parameter(new List<int> { 6, 7 }).Contains(b.Id))
                .ToQueryString();
            Assert.Contains("FROM unnest(", listSql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("IN (", listSql, StringComparison.OrdinalIgnoreCase);

            var stringSql = context.Blogs
                .Where(b => EF.Parameter(new[] { "x", "y" }).Contains(b.Name))
                .ToQueryString();
            Assert.Contains("FROM unnest(", stringSql, StringComparison.OrdinalIgnoreCase);

            var emptySql = context.Blogs
                .Where(b => EF.Parameter(Array.Empty<int>()).Contains(b.Id))
                .ToQueryString();
            Assert.Contains("FROM unnest(", emptySql, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Provider_queryable_translator_factory_is_active()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var factory = context.GetService<IQueryableMethodTranslatingExpressionVisitorFactory>();
            Assert.IsType<OpenGaussQueryableMethodTranslatingExpressionVisitorFactory>(factory);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Temporal_members_and_interval_components_translate(OpenGaussCompatibilityMode mode)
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
                    CreatedDate = b.Created.Date,
                    CreatedTime = b.Created.TimeOfDay,
                    AddedHours = b.Created.AddHours(2),
                    AddedMinutes = b.Created.AddMinutes(3),
                    AddedSeconds = b.Created.AddSeconds(4),
                    UpdatedYear = b.Updated.Year,
                    UpdatedDate = b.Updated.Date,
                    UpdatedDays = b.Updated.AddDays(1),
                    MonthDay = b.Day.AddMonths(1),
                    YearDay = b.Day.AddYears(1),
                    AtHour = b.At.AddHours(1),
                    AtMinute = b.At.AddMinutes(2),
                    DurationMinutes = b.Duration.Minutes,
                    DurationSeconds = b.Duration.Seconds,
                    DurationMilliseconds = b.Duration.Milliseconds,
                    DurationTotalDays = b.Duration.TotalDays,
                    DurationTotalHours = b.Duration.TotalHours,
                    DurationTotalMilliseconds = b.Duration.TotalMilliseconds
                })
                .ToQueryString();

            Assert.Contains("date_part('year'", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("date_part('month'", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("date_part('day'", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("date_part('hour'", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("date_part('minute'", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("date_part('second'", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("date_part('milliseconds'", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("date_part('epoch'", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("date_trunc(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("INTERVAL '", sql, StringComparison.OrdinalIgnoreCase);
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Unsupported_string_overloads_fail_translation_without_client_evaluation(
            OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            Assert.Throws<InvalidOperationException>(
                () => context.Blogs
                    .Where(b => b.Name.Equals("seed", StringComparison.OrdinalIgnoreCase))
                    .ToQueryString());
            Assert.Throws<InvalidOperationException>(
                () => context.Blogs
                    .Where(b => b.Name.Contains("seed", StringComparison.OrdinalIgnoreCase))
                    .ToQueryString());
            Assert.Throws<InvalidOperationException>(
                () => context.Blogs
                    .Where(b => b.Name.ToUpperInvariant() == "SEED")
                    .ToQueryString());
            Assert.Throws<InvalidOperationException>(
                () => context.Blogs
                    .Where(b => b.Name.Normalize() == "seed")
                    .ToQueryString());
            Assert.Throws<InvalidOperationException>(
                () => context.Blogs
                    .Where(b => new Dictionary<string, int>().ContainsKey(b.Name))
                    .ToQueryString());
        }

        [Theory]
        [MemberData(nameof(Modes))]
        public void Collate_translates_with_mode_quoted_identifier(OpenGaussCompatibilityMode mode)
        {
            using var context = new TestContext(mode, viaCallback: true);
            var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
            var sql = context.Blogs
                .Where(b => EF.Functions.Collate(b.Name, "C") == "seed")
                .GroupBy(b => new { Collated = EF.Functions.Collate(b.Name, "C"), b.Id })
                .Select(g => g.Key)
                .ToQueryString();

            Assert.Contains($"COLLATE {quote}C{quote}", sql, StringComparison.Ordinal);
        }

        [Fact]
        public void String_char_overloads_translate()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var sql = context.Blogs
                .Where(b => b.Name.Contains('_')
                    && b.Name.StartsWith('a')
                    && b.Name.EndsWith('z')
                    && b.Name.Replace('a', 'b') == "x")
                .Select(b => b.Name.IndexOf('q'))
                .ToQueryString();
            Assert.Contains("strpos(", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("replace(", sql, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Raw_sql_interpolation_and_scalar_query_translate_without_marker_generation()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.B);
            var interpolated = context.Blogs
                .FromSqlInterpolated($"SELECT * FROM `Blogs` WHERE `Id` > {3}")
                .Where(b => b.Active)
                .ToQueryString();
            Assert.Contains("SELECT * FROM `Blogs` WHERE `Id` >", interpolated, StringComparison.Ordinal);
            Assert.Contains("@", interpolated, StringComparison.Ordinal);
            Assert.DoesNotContain("$1", interpolated, StringComparison.Ordinal);

            var scalar = context.Database
                .SqlQueryRaw<int>("SELECT @p0", new OpenGaussConnector.OpenGaussParameter("@p0", 3))
                .ToQueryString();
            Assert.Contains("SELECT @p0", scalar, StringComparison.Ordinal);
        }

        [Fact]
        public void Temporal_parameters_keep_explicit_type_mapping_metadata()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var day = new DateOnly(2026, 1, 2);
            var time = new TimeOnly(3, 4, 5);
            var timestamp = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Unspecified);
            var offset = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
            var sql = context.Blogs
                .Where(b => b.Day == day
                    && b.At == time
                    && b.Created == timestamp
                    && b.Updated == offset)
                .ToQueryString();
            Assert.Contains("@day", sql, StringComparison.Ordinal);
            Assert.Contains("@time", sql, StringComparison.Ordinal);
            Assert.Contains("@timestamp", sql, StringComparison.Ordinal);
            Assert.Contains("@offset", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("$1", sql, StringComparison.Ordinal);
        }

    }
}
