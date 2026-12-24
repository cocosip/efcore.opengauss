using System.Data.Common;
using System.IO;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    internal sealed class OpenGaussStructuralJsonTypeMapping : JsonTypeMapping
    {
        private static readonly MethodInfo GetStringMethod =
            typeof(DbDataReader).GetRuntimeMethod(nameof(DbDataReader.GetString), new[] { typeof(int) })!;
        private static readonly PropertyInfo Utf8Property = typeof(Encoding).GetProperty(nameof(Encoding.UTF8))!;
        private static readonly MethodInfo GetBytesMethod =
            typeof(Encoding).GetRuntimeMethod(nameof(Encoding.GetBytes), new[] { typeof(string) })!;
        private static readonly ConstructorInfo MemoryStreamConstructor =
            typeof(MemoryStream).GetConstructor(new[] { typeof(byte[]) })!;

        public OpenGaussStructuralJsonTypeMapping(string storeType)
            : base(storeType, typeof(JsonElement), null)
        {
            if (storeType != "json" && storeType != "jsonb")
            {
                throw new ArgumentException("Only the json and jsonb store types are supported.", nameof(storeType));
            }
        }

        private OpenGaussStructuralJsonTypeMapping(RelationalTypeMappingParameters parameters)
            : base(parameters)
        {
        }

        public override MethodInfo GetDataReaderMethod() => GetStringMethod;

        public override Expression CustomizeDataReaderExpression(Expression expression)
            => Expression.New(
                MemoryStreamConstructor,
                Expression.Call(Expression.Property(null, Utf8Property), GetBytesMethod, expression));

        protected override void ConfigureParameter(DbParameter parameter)
        {
            if (parameter is not OpenGaussParameter openGaussParameter)
            {
                throw new InvalidOperationException(
                    $"OpenGauss JSON type mapping '{GetType().Name}' cannot configure parameter type '{parameter.GetType().Name}'.");
            }

            base.ConfigureParameter(parameter);
            openGaussParameter.DataTypeName = StoreType;
        }

        protected override string GenerateNonNullSqlLiteral(object value)
        {
            var literal = value switch
            {
                string text => text,
                _ => System.Text.Json.JsonSerializer.Serialize(value)
            };
            return "'" + literal.Replace("'", "''", StringComparison.Ordinal) + "'::" + StoreType;
        }

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenGaussStructuralJsonTypeMapping(parameters);
    }

    internal sealed class OpenGaussJsonStringTypeMapping : RelationalTypeMapping
    {
        public OpenGaussJsonStringTypeMapping(string storeType)
            : base(new RelationalTypeMappingParameters(
                new CoreTypeMappingParameters(typeof(string)),
                storeType,
                StoreTypePostfix.None))
        {
            if (storeType != "json" && storeType != "jsonb")
            {
                throw new ArgumentException("Only the json and jsonb store types are supported.", nameof(storeType));
            }
        }

        private OpenGaussJsonStringTypeMapping(RelationalTypeMappingParameters parameters)
            : base(parameters)
        {
        }

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenGaussJsonStringTypeMapping(parameters);

        protected override void ConfigureParameter(DbParameter parameter)
        {
            if (parameter is not OpenGaussParameter openGaussParameter)
            {
                throw new InvalidOperationException(
                    $"OpenGauss JSON type mapping '{GetType().Name}' cannot configure parameter type '{parameter.GetType().Name}'.");
            }

            base.ConfigureParameter(parameter);
            openGaussParameter.DataTypeName = StoreType;
        }

        protected override string GenerateNonNullSqlLiteral(object value)
            => "'" + ((string)value).Replace("'", "''", StringComparison.Ordinal) + "'::" + StoreType;
    }
}
