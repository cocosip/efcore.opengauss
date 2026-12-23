using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using OpenGauss.EntityFrameworkCore.Metadata;
using OpenGauss.EntityFrameworkCore.ValueGeneration;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class HiLoTests
    {
        [Fact]
        public void UseHiLo_configures_shared_sequence_annotations_and_generator()
        {
            using var context = new HiLoContext(OpenGaussCompatibilityMode.PG);
            var entity = context.Model.FindEntityType(typeof(HiLoItem))!;
            var property = entity.FindProperty(nameof(HiLoItem.Id))!;
            var sequence = context.Model.FindSequence("hi_lo_seq", "gaussdb");

            Assert.NotNull(sequence);
            Assert.Equal(10, sequence!.IncrementBy);
            Assert.Equal("hi_lo_seq", property[OpenGaussAnnotationNames.HiLoSequenceName]);
            Assert.Equal("gaussdb", property[OpenGaussAnnotationNames.HiLoSequenceSchema]);
            Assert.Equal("SequenceHiLo", property[OpenGaussAnnotationNames.ValueGenerationStrategy]);

            var selector = context.GetService<IValueGeneratorSelector>();
            Assert.True(selector.TrySelect(property, entity, out var generator));
            var hiLoGenerator = Assert.IsType<OpenGaussSequenceHiLoValueGenerator<int>>(generator);
            Assert.False(hiLoGenerator.GeneratesTemporaryValues);

            var script = context.Database.GenerateCreateScript();
            Assert.Contains("hi_lo_seq", script, StringComparison.Ordinal);
            Assert.Contains("INCREMENT BY 10", script, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("serial", script, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void UseHiLo_validates_sequence_name_and_schema()
        {
            Assert.Throws<ArgumentException>(() =>
                new ModelBuilder().Entity<HiLoItem>().Property(item => item.Id).UseHiLo(" "));
            Assert.Throws<ArgumentException>(() =>
                new ModelBuilder().Entity<HiLoItem>().Property(item => item.Id).UseHiLo("seq", " "));
        }

        [Fact]
        public void HiLo_sequence_is_reused_for_multiple_properties()
        {
            var modelBuilder = new ModelBuilder();
            modelBuilder.Entity<HiLoItem>().Property(item => item.Id).UseHiLo("shared_seq");
            modelBuilder.Entity<OtherHiLoItem>().Property(item => item.Id).UseHiLo("shared_seq");

            var sequences = modelBuilder.Model.GetSequences().ToList();
            Assert.Single(sequences);
            Assert.Equal(10, sequences[0].IncrementBy);
        }

        private sealed class HiLoContext : DbContext
        {
            public HiLoContext(OpenGaussCompatibilityMode mode)
                : base(new DbContextOptionsBuilder<HiLoContext>()
                    .UseOpenGauss(TestContext.ConnectionString(mode), builder => builder.CompatibilityMode(mode))
                    .Options)
            {
            }

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<HiLoItem>(entity =>
                {
                    entity.ToTable("HiLoItems");
                    entity.Property(item => item.Id).UseHiLo("hi_lo_seq", "gaussdb");
                });
            }
        }

        private sealed class HiLoItem
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
        }

        private sealed class OtherHiLoItem
        {
            public int Id { get; set; }
        }
    }
}
