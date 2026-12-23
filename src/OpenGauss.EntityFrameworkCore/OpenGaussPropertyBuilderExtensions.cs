using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OpenGauss.EntityFrameworkCore.Metadata;

namespace Microsoft.EntityFrameworkCore
{
    /// <summary>Configures openGauss-specific property value generation.</summary>
    public static class OpenGaussPropertyBuilderExtensions
    {
        /// <summary>
        /// Configures a key property to use sequence-based hi-lo value generation.
        /// The default sequence name is <c>EntityFrameworkHiLoSequence</c> and the block
        /// size is 10. Hi-lo generates unique values per context; values skipped when a
        /// context is discarded are not reused.
        /// </summary>
        public static PropertyBuilder UseHiLo(
            this PropertyBuilder propertyBuilder,
            string? name = null,
            string? schema = null)
        {
            ArgumentNullException.ThrowIfNull(propertyBuilder);
            name ??= "EntityFrameworkHiLoSequence";
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("The hi-lo sequence name cannot be empty or whitespace.", nameof(name));
            }

            if (schema is not null && string.IsNullOrWhiteSpace(schema))
            {
                throw new ArgumentException("The hi-lo sequence schema cannot be whitespace.", nameof(schema));
            }

            var metadata = propertyBuilder.Metadata;
            var model = metadata.DeclaringType.Model;
            if (model.FindSequence(name, schema) is null)
            {
                var sequence = model.AddSequence(name, schema);
                sequence.IncrementBy = 10;
            }

            propertyBuilder.ValueGeneratedOnAdd();
            metadata.SetAnnotation(OpenGaussAnnotationNames.HiLoSequenceName, name);
            metadata.SetAnnotation(OpenGaussAnnotationNames.HiLoSequenceSchema, schema);
            return propertyBuilder;
        }

        /// <summary>Configures a key property to use sequence-based hi-lo value generation.</summary>
        public static PropertyBuilder<TProperty> UseHiLo<TProperty>(
            this PropertyBuilder<TProperty> propertyBuilder,
            string? name = null,
            string? schema = null)
            => (PropertyBuilder<TProperty>)(object)((PropertyBuilder)propertyBuilder).UseHiLo(name, schema);
    }
}
