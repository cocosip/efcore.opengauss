using System;
using System.Collections;
using System.Data.Common;
using OpenGaussConnector;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    // Query parameter mapping for primitive collections. EF10 expands the default and
    // EF.MultipleParameters modes into scalar parameters; EF.Parameter keeps one array
    // parameter, which the connector sends using its public array type support.
    internal sealed class OpenGaussPrimitiveCollectionTypeMapping : RelationalTypeMapping
    {
        public OpenGaussPrimitiveCollectionTypeMapping(
            Type collectionType,
            RelationalTypeMapping elementMapping)
            : base(CreateParameters(collectionType, elementMapping))
        {
        }

        private static RelationalTypeMappingParameters CreateParameters(
            Type collectionType,
            RelationalTypeMapping elementMapping)
            => new(
                new CoreTypeMappingParameters(
                    collectionType,
                    converter: CreateCollectionConverter(collectionType, elementMapping),
                    elementMapping: elementMapping,
                    jsonValueReaderWriter: elementMapping.JsonValueReaderWriter),
                elementMapping.StoreType + "[]",
                dbType: null,
                unicode: elementMapping.IsUnicode,
                size: elementMapping.Size,
                precision: elementMapping.Precision,
                scale: elementMapping.Scale);

        private static ValueConverter? CreateCollectionConverter(
            Type collectionType,
            RelationalTypeMapping elementMapping)
        {
            if (elementMapping.Converter is not { } elementConverter
                || !collectionType.IsArray
                || collectionType.GetArrayRank() != 1)
            {
                return null;
            }

            var converterType = typeof(OpenGaussArrayConverter<,>)
                .MakeGenericType(collectionType.GetElementType()!, elementConverter.ProviderClrType);
            return (ValueConverter)Activator.CreateInstance(converterType, elementConverter)!;
        }

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenGaussPrimitiveCollectionTypeMapping(
                ClrType,
                (RelationalTypeMapping)parameters.CoreParameters.ElementTypeMapping!);

        protected override void ConfigureParameter(DbParameter parameter)
        {
            if (parameter is not OpenGaussParameter openGaussParameter)
            {
                throw new InvalidOperationException(
                    $"OpenGauss array type mapping cannot configure parameter type '{parameter.GetType().Name}'.");
            }

            base.ConfigureParameter(parameter);
            openGaussParameter.DataTypeName = StoreType;
        }

        private sealed class OpenGaussArrayConverter<TModel, TProvider> : ValueConverter<TModel[], TProvider[]>
        {
            public OpenGaussArrayConverter(ValueConverter elementConverter)
                : base(
                    values => ToProvider(values, elementConverter),
                    values => FromProvider(values, elementConverter))
            {
            }

            private static TProvider[] ToProvider(TModel[] values, ValueConverter converter)
            {
                var result = new TProvider[values.Length];
                for (var index = 0; index < values.Length; index++)
                {
                    result[index] = (TProvider)converter.ConvertToProvider(values[index])!;
                }

                return result;
            }

            private static TModel[] FromProvider(TProvider[] values, ValueConverter converter)
            {
                var result = new TModel[values.Length];
                for (var index = 0; index < values.Length; index++)
                {
                    result[index] = (TModel)converter.ConvertFromProvider(values[index])!;
                }

                return result;
            }
        }
    }
}
