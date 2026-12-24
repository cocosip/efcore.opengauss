using System;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.QuerySpecificationTests;

internal static class QuerySpecificationEnvironment
{
    internal static OpenGaussCompatibilityMode Mode { get; } = ParseMode();

    internal static string ConnectionString { get; } = ReadConnectionString();

    private static OpenGaussCompatibilityMode ParseMode()
    {
        var value = Environment.GetEnvironmentVariable("OPENGAUSS_TEST_COMPAT_MODE") ?? "PG";
        if (!Enum.TryParse<OpenGaussCompatibilityMode>(value, ignoreCase: true, out var mode)
            || mode == OpenGaussCompatibilityMode.Auto
            || !Enum.IsDefined(mode))
        {
            throw new InvalidOperationException($"Unsupported openGauss compatibility mode '{value}'.");
        }

        return mode;
    }

    private static string ReadConnectionString()
    {
        var configured = Environment.GetEnvironmentVariable($"OPENGAUSS_QUERY_SPEC_CONNECTION_STRING_{Mode}")
            ?? Environment.GetEnvironmentVariable("OPENGAUSS_QUERY_SPEC_CONNECTION_STRING")
            ?? Environment.GetEnvironmentVariable($"OPENGAUSS_TEST_CONNECTION_STRING_{Mode}")
            ?? Environment.GetEnvironmentVariable("OPENGAUSS_TEST_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(configured))
        {
            throw new InvalidOperationException(
                "Set OPENGAUSS_QUERY_SPEC_CONNECTION_STRING_<MODE> (or OPENGAUSS_QUERY_SPEC_CONNECTION_STRING) "
                + "to an authorized test database before running the query specification tests.");
        }

        return configured;
    }
}
