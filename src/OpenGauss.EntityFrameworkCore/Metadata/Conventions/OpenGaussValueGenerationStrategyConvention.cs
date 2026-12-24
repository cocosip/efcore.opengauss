using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using OpenGauss.EntityFrameworkCore.Metadata;

namespace OpenGauss.EntityFrameworkCore.Metadata.Conventions
{
    internal sealed class OpenGaussValueGenerationStrategyConvention : IModelFinalizingConvention
    {
        public const string SerialStrategy = "SerialColumn";
        public const string HiLoStrategy = "SequenceHiLo";

        public void ProcessModelFinalizing(
            IConventionModelBuilder modelBuilder,
            IConventionContext<IConventionModelBuilder> context)
        {
            foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
            {
                foreach (var property in entityType.GetDeclaredProperties())
                {
                    var strategy = GetStrategy(property);
                    if (strategy is not null)
                    {
                        property.Builder.HasAnnotation(OpenGaussAnnotationNames.ValueGenerationStrategy, strategy);
                    }
                }
            }
        }

        private static string? GetStrategy(IConventionProperty property)
        {
            if (property.FindAnnotation(OpenGaussAnnotationNames.HiLoSequenceName)?.Value is string)
            {
                return HiLoStrategy;
            }

            if (property.ValueGenerated != ValueGenerated.OnAdd
                || !property.IsKey()
                || property.IsForeignKey()
                || property.TryGetDefaultValue(out _)
                || property.GetDefaultValueSql() is not null
                || property.GetComputedColumnSql() is not null)
            {
                return null;
            }

            var clrType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (property.GetValueConverter() is { } converter)
            {
                clrType = Nullable.GetUnderlyingType(converter.ProviderClrType) ?? converter.ProviderClrType;
            }

            if (clrType.IsEnum)
            {
                clrType = Enum.GetUnderlyingType(clrType);
            }

            if (clrType == typeof(ulong))
            {
                // numeric(20,0) is not an openGauss serial type; never claim it is
                // database-generated unless the application supplied a value generator.
                if (property.GetValueGeneratorFactory() is null)
                {
                    property.Builder.ValueGenerated(ValueGenerated.Never);
                }

                return null;
            }

            return clrType == typeof(short) || clrType == typeof(byte) || clrType == typeof(sbyte)
                || clrType == typeof(int) || clrType == typeof(ushort)
                || clrType == typeof(long) || clrType == typeof(uint)
                ? SerialStrategy
                : null;
        }
    }
}
