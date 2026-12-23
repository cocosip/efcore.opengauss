using System.Data.Common;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    internal sealed class OpenGaussJaggedArrayTypeMapping : RelationalTypeMapping
    {
        public OpenGaussJaggedArrayTypeMapping(Type clrType, string storeType)
            : base(CreateParameters(clrType, storeType))
        {
        }

        private OpenGaussJaggedArrayTypeMapping(RelationalTypeMappingParameters parameters)
            : base(parameters)
        {
        }

        private static RelationalTypeMappingParameters CreateParameters(Type clrType, string storeType)
        {
            var converterType = typeof(OpenGaussJaggedArrayConverter<>).MakeGenericType(clrType);
            var converter = (ValueConverter)Activator.CreateInstance(converterType)!;
            return new RelationalTypeMappingParameters(
                new CoreTypeMappingParameters(clrType, converter: converter),
                storeType,
                StoreTypePostfix.None);
        }

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenGaussJaggedArrayTypeMapping(parameters);

        protected override void ConfigureParameter(DbParameter parameter)
        {
            if (parameter is not OpenGaussParameter openGaussParameter)
            {
                throw new InvalidOperationException(
                    $"OpenGauss jagged array type mapping cannot configure parameter type '{parameter.GetType().Name}'.");
            }

            base.ConfigureParameter(parameter);
            openGaussParameter.DataTypeName = StoreType;
        }

        protected override string GenerateNonNullSqlLiteral(object value)
        {
            var text = value as string ?? JsonSerializer.Serialize(value);
            return "'" + text.Replace("'", "''", StringComparison.Ordinal) + "'::" + StoreType;
        }
    }

    internal sealed class OpenGaussJaggedArrayConverter<T> : ValueConverter<T, string>
        where T : class
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            IncludeFields = true
        };

        public OpenGaussJaggedArrayConverter()
            : base(
                value => JsonSerializer.Serialize(value, Options),
                value => JsonSerializer.Deserialize<T>(value, Options)!)
        {
        }
    }
}
