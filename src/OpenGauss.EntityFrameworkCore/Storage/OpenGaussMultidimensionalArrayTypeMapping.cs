using System.Data.Common;
using System.Text;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    /// <summary>
    /// Rectangular rank-2 CLR arrays are a single PostgreSQL/openGauss array value.
    /// Jagged arrays are rejected by the Connector and are not mapped here.
    /// </summary>
    internal sealed class OpenGaussMultidimensionalArrayTypeMapping : RelationalTypeMapping
    {
        private readonly RelationalTypeMapping _elementMapping;

        public OpenGaussMultidimensionalArrayTypeMapping(
            Type clrType,
            RelationalTypeMapping elementMapping)
            : base(new RelationalTypeMappingParameters(
                new CoreTypeMappingParameters(clrType, elementMapping: elementMapping),
                elementMapping.StoreType + "[]",
                StoreTypePostfix.None))
        {
            _elementMapping = elementMapping;
        }

        private OpenGaussMultidimensionalArrayTypeMapping(RelationalTypeMappingParameters parameters)
            : base(parameters)
        {
            _elementMapping = (RelationalTypeMapping)parameters.CoreParameters.ElementTypeMapping!;
        }

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new OpenGaussMultidimensionalArrayTypeMapping(parameters);

        protected override void ConfigureParameter(DbParameter parameter)
        {
            if (parameter is not OpenGaussParameter openGaussParameter)
            {
                throw new InvalidOperationException(
                    $"OpenGauss multidimensional array mapping '{GetType().Name}' cannot configure parameter type '{parameter.GetType().Name}'.");
            }

            base.ConfigureParameter(parameter);
            openGaussParameter.DataTypeName = StoreType;
        }

        protected override string GenerateNonNullSqlLiteral(object value)
        {
            if (value is not Array array || array.Rank != 2)
            {
                throw new NotSupportedException(
                    "A multidimensional array literal requires a rectangular rank-2 CLR array.");
            }

            var builder = new StringBuilder("ARRAY[");
            AppendDimension(builder, array, 0, new int[array.Rank]);
            builder.Append("]::").Append(StoreType);
            return builder.ToString();
        }

        private void AppendDimension(
            StringBuilder builder,
            Array array,
            int dimension,
            int[] indices)
        {
            for (var index = 0; index < array.GetLength(dimension); index++)
            {
                if (index > 0)
                {
                    builder.Append(',');
                }

                indices[dimension] = index;
                if (dimension == array.Rank - 1)
                {
                    builder.Append(_elementMapping.GenerateSqlLiteral(array.GetValue(indices)!));
                }
                else
                {
                    builder.Append('[');
                    AppendDimension(builder, array, dimension + 1, indices);
                    builder.Append(']');
                }
            }
        }
    }
}
