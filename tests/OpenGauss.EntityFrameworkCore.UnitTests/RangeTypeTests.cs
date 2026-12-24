using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;
using OpenGaussConnector.Types;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class RangeTypeTests
    {
        [Fact]
        public void Range_mappings_cover_supported_store_types_and_subtypes()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var source = context.GetService<IRelationalTypeMappingSource>();

            Assert.Equal("int4range", source.FindMapping(typeof(OpenGaussRange<int>))!.StoreType);
            Assert.Equal("int8range", source.FindMapping(typeof(OpenGaussRange<long>))!.StoreType);
            Assert.Equal("numrange", source.FindMapping(typeof(OpenGaussRange<decimal>))!.StoreType);
            Assert.Equal("tsrange", source.FindMapping(typeof(OpenGaussRange<DateTime>))!.StoreType);
            Assert.Equal("daterange", source.FindMapping(typeof(OpenGaussRange<DateTime>), "daterange")!.StoreType);
            Assert.Equal("tstzrange", source.FindMapping(typeof(OpenGaussRange<DateTime>), "tstzrange")!.StoreType);

            Assert.Null(source.FindMapping(typeof(OpenGaussRange<double>)));
            Assert.Null(source.FindMapping(typeof(OpenGaussRange<int>), "int8range"));
            Assert.Null(source.FindMapping(typeof(OpenGaussRange<DateTime>), "int4range"));
        }

        [Fact]
        public void Range_literals_and_parameters_preserve_bounds()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var source = context.GetService<IRelationalTypeMappingSource>();
            using var command = new OpenGaussCommand();
            var mapping = source.FindMapping(typeof(OpenGaussRange<int>))!;
            var range = new OpenGaussRange<int>(1, true, 5, false);

            var parameter = Assert.IsType<OpenGaussParameter>(
                mapping.CreateParameter(command, "@range", range));
            Assert.Equal("int4range", parameter.DataTypeName);
            Assert.Equal("'[1,5)'::int4range", mapping.GenerateSqlLiteral(range));
            Assert.Equal("'empty'::int4range", mapping.GenerateSqlLiteral(OpenGaussRange<int>.Empty));
            Assert.Equal(
                "'(,)'::int4range",
                mapping.GenerateSqlLiteral(new OpenGaussRange<int>(0, false, true, 0, false, true)));

            var dateMapping = source.FindMapping(typeof(OpenGaussRange<DateTime>), "daterange")!;
            Assert.Equal(
                "'[\"2026-01-01\",\"2026-02-01\")'::daterange",
                dateMapping.GenerateSqlLiteral(
                    new OpenGaussRange<DateTime>(new DateTime(2026, 1, 1), true, new DateTime(2026, 2, 1), false)));
        }
    }
}
