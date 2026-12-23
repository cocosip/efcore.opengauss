using System.Net.Sockets;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Storage
{
    internal sealed class OpenGaussRetryingExecutionStrategy : ExecutionStrategy
    {
        private readonly HashSet<string> _additionalErrorCodes;

        public OpenGaussRetryingExecutionStrategy(
            ExecutionStrategyDependencies dependencies,
            int maxRetryCount,
            TimeSpan maxRetryDelay,
            IReadOnlyCollection<string> additionalErrorCodes)
            : base(dependencies, maxRetryCount, maxRetryDelay)
            => _additionalErrorCodes = new HashSet<string>(additionalErrorCodes, StringComparer.Ordinal);

        internal static IReadOnlyCollection<string> ValidateErrorCodes(IEnumerable<string>? errorCodes)
        {
            if (errorCodes is null)
            {
                return Array.Empty<string>();
            }

            var result = new List<string>();
            foreach (var code in errorCodes)
            {
                if (code is null
                    || code.Length != 5
                    || code.Any(c => !(c is >= '0' and <= '9' or >= 'A' and <= 'Z')))
                {
                    throw new ArgumentException(
                        $"SQLSTATE '{code}' must contain exactly five uppercase alphanumeric characters.",
                        nameof(errorCodes));
                }

                result.Add(code);
            }

            return result;
        }

        protected override bool ShouldRetryOn(Exception exception)
        {
            if (exception is OperationCanceledException)
            {
                return false;
            }

            if (exception is PostgresException postgresException)
            {
                return postgresException.IsTransient
                    || postgresException.SqlState == "57P01"
                    || postgresException.SqlState is { } sqlState
                    && _additionalErrorCodes.Contains(sqlState);
            }

            if (exception is OpenGaussException openGaussException)
            {
                return openGaussException.IsTransient
                    || exception.InnerException is IOException or SocketException or TimeoutException;
            }

            return exception is TimeoutException;
        }
    }
}
