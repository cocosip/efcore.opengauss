using Microsoft.EntityFrameworkCore.Infrastructure;
using OpenGauss.EntityFrameworkCore;

namespace Microsoft.EntityFrameworkCore
{
    /// <summary>Provides openGauss checks for <see cref="DatabaseFacade" />.</summary>
    public static class OpenGaussDatabaseFacadeExtensions
    {
        /// <summary>Returns whether the context is configured with the openGauss provider.</summary>
        public static bool IsOpenGauss(this DatabaseFacade databaseFacade)
        {
            ArgumentNullException.ThrowIfNull(databaseFacade);
            return string.Equals(
                databaseFacade.ProviderName,
                OpenGaussProviderConstants.ProviderName,
                StringComparison.Ordinal);
        }
    }
}
