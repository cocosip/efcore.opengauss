using System.Collections;
using System.Data.Common;
using OpenGaussConnector;
using Microsoft.EntityFrameworkCore.Storage;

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
            : base(new RelationalTypeMappingParameters(
                new CoreTypeMappingParameters(
                    collectionType,
                    elementMapping: elementMapping,
                    jsonValueReaderWriter: elementMapping.JsonValueReaderWriter),
                elementMapping.StoreType + "[]",
                dbType: null,
                unicode: elementMapping.IsUnicode,
                size: elementMapping.Size,
                precision: elementMapping.Precision,
                scale: elementMapping.Scale))
        {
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
    }
}
