using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using NodaTime;
using OpenGaussConnector;
using OpenGauss.EntityFrameworkCore.Internal;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class NodaTimeTests
    {
        [Fact]
        public void Opt_in_NodaTime_maps_supported_scalar_types_and_parameters()
        {
            var disabledOptions = new DbContextOptionsBuilder()
                .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG))
                .Options;
            Assert.False(disabledOptions.FindExtension<OpenGaussOptionsExtension>()!.UseNodaTime);

            using var disabledContext = new TestContext(OpenGaussCompatibilityMode.PG);
            var disabledSource = disabledContext.GetService<IRelationalTypeMappingSource>();
            Assert.Null(disabledSource.FindMapping(typeof(Instant)));

            using var context = new NodaTimeContext(OpenGaussCompatibilityMode.PG);
            Assert.True(context.GetService<IDbContextOptions>()
                .FindExtension<OpenGaussOptionsExtension>()!.UseNodaTime);
            var source = context.GetService<IRelationalTypeMappingSource>();

            var instant = source.FindMapping(typeof(Instant));
            Assert.NotNull(instant);
            Assert.Equal("timestamp with time zone", instant!.StoreType);
            using var command = new OpenGaussCommand();
            var parameter = Assert.IsType<OpenGaussParameter>(
                instant.CreateParameter(command, "@instant", NodaTime.Instant.FromUtc(2026, 1, 2, 3, 4, 5)));
            Assert.Equal("timestamp with time zone", parameter.DataTypeName);
            Assert.Equal(
                "TIMESTAMPTZ '2026-01-02 03:04:05+00:00'",
                instant.GenerateSqlLiteral(NodaTime.Instant.FromUtc(2026, 1, 2, 3, 4, 5)));

            Assert.Equal("date", source.FindMapping(typeof(LocalDate))!.StoreType);
            Assert.Equal("time without time zone", source.FindMapping(typeof(LocalTime))!.StoreType);
            Assert.Equal("time with time zone", source.FindMapping(typeof(OffsetTime))!.StoreType);
            Assert.Equal("timestamp without time zone", source.FindMapping(typeof(LocalDateTime))!.StoreType);
            Assert.Equal("timestamp with time zone", source.FindMapping(typeof(OffsetDateTime))!.StoreType);
            Assert.Equal("timestamp with time zone", source.FindMapping(typeof(ZonedDateTime))!.StoreType);
            Assert.Equal("interval", source.FindMapping(typeof(Duration))!.StoreType);
            Assert.Equal("interval", source.FindMapping(typeof(Period))!.StoreType);

            Assert.Null(source.FindMapping(typeof(Instant), "date"));
            Assert.Null(source.FindMapping(typeof(LocalDate), "timestamp with time zone"));
        }

        [Fact]
        public void NodaTime_option_participates_in_service_provider_cache_key()
        {
            var without = new DbContextOptionsBuilder()
                .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG))
                .Options;
            var with = new DbContextOptionsBuilder()
                .UseOpenGauss(
                    TestContext.ConnectionString(OpenGaussCompatibilityMode.PG),
                    builder => builder.UseNodaTime())
                .Options;
            Assert.NotEqual(
                without.FindExtension<OpenGaussOptionsExtension>()!.Info.GetServiceProviderHashCode(),
                with.FindExtension<OpenGaussOptionsExtension>()!.Info.GetServiceProviderHashCode());
        }

        [Fact]
        public void NodaTime_LocalDate_uses_timestamp_conversion_in_A_mode()
        {
            using var context = new NodaTimeContext(OpenGaussCompatibilityMode.A);
            var source = context.GetService<IRelationalTypeMappingSource>();
            var mapping = source.FindMapping(typeof(LocalDate));
            Assert.NotNull(mapping);
            Assert.Equal("timestamp without time zone", mapping!.StoreType);
            Assert.Equal(
                "TIMESTAMP '2026-01-02 00:00:00'",
                mapping.GenerateSqlLiteral(new LocalDate(2026, 1, 2)));

            using var command = new OpenGaussCommand();
            var parameter = Assert.IsType<OpenGaussParameter>(
                mapping.CreateParameter(command, "@date", new LocalDate(2026, 1, 2)));
            Assert.Equal("timestamp without time zone", parameter.DataTypeName);
        }

        private sealed class NodaTimeContext(OpenGaussCompatibilityMode mode)
            : DbContext(new DbContextOptionsBuilder<NodaTimeContext>()
                .UseOpenGauss(
                    TestContext.ConnectionString(mode),
                    builder => builder.CompatibilityMode(mode).UseNodaTime())
                .Options)
        {
        }
    }
}
