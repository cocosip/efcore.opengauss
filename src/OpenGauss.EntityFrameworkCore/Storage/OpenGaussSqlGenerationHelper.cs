using System.Text;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    internal sealed class OpenGaussSqlGenerationHelper : RelationalSqlGenerationHelper
    {
        private readonly string _identifierQuote;

        public OpenGaussSqlGenerationHelper(
            RelationalSqlGenerationHelperDependencies dependencies,
            OpenGaussCompatibilityMode compatibilityMode)
            : base(dependencies)
        {
            _identifierQuote = compatibilityMode == OpenGaussCompatibilityMode.B ? "`" : "\"";
        }

        public override string EscapeIdentifier(string identifier)
            => identifier.Replace(_identifierQuote, _identifierQuote + _identifierQuote, StringComparison.Ordinal);

        public override void EscapeIdentifier(StringBuilder builder, string identifier)
        {
            var initialLength = builder.Length;
            builder.Append(identifier);
            builder.Replace(_identifierQuote, _identifierQuote + _identifierQuote, initialLength, identifier.Length);
        }

        public override string DelimitIdentifier(string identifier)
            => _identifierQuote + EscapeIdentifier(identifier) + _identifierQuote;

        public override void DelimitIdentifier(StringBuilder builder, string identifier)
        {
            builder.Append(_identifierQuote);
            EscapeIdentifier(builder, identifier);
            builder.Append(_identifierQuote);
        }

        /// <summary>Escapes LIKE wildcards and the escape character with a backslash.</summary>
        public static string EscapeLikePattern(string pattern)
        {
            var builder = new StringBuilder(pattern.Length);
            foreach (var c in pattern)
            {
                if (c is '\\' or '%' or '_')
                {
                    builder.Append('\\');
                }

                builder.Append(c);
            }

            return builder.ToString();
        }
    }
}
