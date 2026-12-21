using System.Text;
using Microsoft.EntityFrameworkCore.Update;

namespace OpenGauss.EntityFrameworkCore.Update
{
    internal sealed class OpenGaussUpdateSqlGenerator : UpdateSqlGenerator
    {
        public OpenGaussUpdateSqlGenerator(UpdateSqlGeneratorDependencies dependencies)
            : base(dependencies)
        {
        }

        public override void AppendObtainNextSequenceValueOperation(
            StringBuilder commandStringBuilder,
            string name,
            string? schema)
        {
            var delimited = SqlGenerationHelper.DelimitIdentifier(name, schema)
                .Replace("'", "''", StringComparison.Ordinal);
            commandStringBuilder
                .Append("nextval('")
                .Append(delimited)
                .Append("')");
        }

    }
}
