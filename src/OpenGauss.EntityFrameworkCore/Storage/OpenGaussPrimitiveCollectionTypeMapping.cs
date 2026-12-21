using System.Collections;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Storage;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    // Query-only mapping: EF10 expands primitive collection parameters into scalar
    // parameters before command creation; no openGauss array store type is claimed.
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
                elementMapping.StoreType,
                dbType: elementMapping.DbType,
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
            => throw new NotSupportedException(
                "Primitive collection parameters are expanded into scalar parameters before command creation.");
    }
}
