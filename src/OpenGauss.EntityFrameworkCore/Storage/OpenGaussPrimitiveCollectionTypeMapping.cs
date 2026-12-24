using System;
using System.Collections;
using System.Data.Common;
using OpenGaussConnector;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    // Query parameter mapping for primitive collections. EF Core 9 translates parameterized
    // collections to one array parameter by default and EF.Constant to inline constants;
    // the connector sends the array using its public array type support.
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
                    jsonValueReaderWriter: CreateCollectionJsonReaderWriter(collectionType, elementMapping)),
                elementMapping.StoreType + "[]",
                dbType: null,
                unicode: elementMapping.IsUnicode,
                size: elementMapping.Size,
                precision: elementMapping.Precision,
                scale: elementMapping.Scale);

        private static JsonValueReaderWriter? CreateCollectionJsonReaderWriter(
            Type collectionType,
            RelationalTypeMapping elementMapping)
        {
            var elementReaderWriter = elementMapping.JsonValueReaderWriter;
            if (elementReaderWriter is null || collectionType == elementMapping.ClrType)
            {
                return null;
            }

            var elementType = elementMapping.ClrType;
            JsonValueReaderWriter? readerWriter;
            if (elementType.IsValueType && Nullable.GetUnderlyingType(elementType) is null)
            {
                var readerWriterType = typeof(JsonCollectionOfStructsReaderWriter<,>)
                    .MakeGenericType(collectionType, elementType);
                readerWriter = (JsonValueReaderWriter?)Activator.CreateInstance(
                    readerWriterType,
                    elementReaderWriter);
            }
            else
            {
                var readerWriterType = typeof(JsonCollectionOfReferencesReaderWriter<,>)
                    .MakeGenericType(collectionType, elementType);
                readerWriter = (JsonValueReaderWriter?)Activator.CreateInstance(
                    readerWriterType,
                    elementReaderWriter);
            }

            return readerWriter;
        }

        private static ValueConverter? CreateCollectionConverter(
            Type collectionType,
            RelationalTypeMapping elementMapping)
        {
            if (!collectionType.IsArray || collectionType.GetArrayRank() != 1)
            {
                return null;
            }

            var elementConverter = elementMapping.Converter;
            if (elementConverter is null && elementMapping.ClrType == typeof(DateTimeOffset))
            {
                elementConverter = new ValueConverter<DateTimeOffset, DateTimeOffset>(
                    value => value.ToUniversalTime(),
                    value => value);
            }

            if (elementConverter is null)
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
