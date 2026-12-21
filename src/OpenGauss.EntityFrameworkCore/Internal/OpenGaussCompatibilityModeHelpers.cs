using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Internal
{
    internal static class OpenGaussCompatibilityModeHelpers
    {
        public static OpenGaussCompatibilityMode? DeriveFromConnectionString(string connectionString)
        {
            var builder = new OpenGaussConnectionStringBuilder(connectionString);
            return builder.CompatibilityMode == OpenGaussCompatibilityMode.Auto
                ? null
                : builder.CompatibilityMode;
        }

        public static OpenGaussCompatibilityMode? DeriveFromConnection(OpenGaussConnection connection)
        {
            if (connection.Settings.CompatibilityMode != OpenGaussCompatibilityMode.Auto)
            {
                return connection.Settings.CompatibilityMode;
            }

            return connection.State == System.Data.ConnectionState.Open
                && connection.CompatibilityMode is { } resolved
                && resolved != OpenGaussCompatibilityMode.Auto
                ? resolved
                : null;
        }
    }
}
