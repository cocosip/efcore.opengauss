using System;
using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;
#pragma warning disable CS1591 // EF Core 8 compiled models require public mapping types with a Default property.

namespace OpenGauss.EntityFrameworkCore.Storage
{
    public sealed class OpenGaussIntTypeMapping : IntTypeMapping
    {
        public new static OpenGaussIntTypeMapping Default { get; } = new("integer");

        public OpenGaussIntTypeMapping(string storeType)
            : base(storeType, System.Data.DbType.Int32)
        {
        }

        private OpenGaussIntTypeMapping(RelationalTypeMappingParameters parameters)
            : base(parameters)
        {
        }

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenGaussIntTypeMapping(parameters);

        protected override void ConfigureParameter(DbParameter parameter)
        {
            if (parameter is not OpenGaussParameter openGaussParameter)
            {
                throw new InvalidOperationException(
                    $"openGauss integer mapping cannot configure parameter type '{parameter.GetType().Name}'.");
            }

            base.ConfigureParameter(parameter);
            openGaussParameter.DataTypeName = StoreType;
        }
    }
}
