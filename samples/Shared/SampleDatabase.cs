using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGaussSamples;

internal static class SampleDatabase
{
    internal static string Connection(OpenGaussCompatibilityMode mode)
    {
        var modeVariable = $"OPENGAUSS_TEST_CONNECTION_STRING_{mode}";
        var configured = Environment.GetEnvironmentVariable(modeVariable);
        if (string.IsNullOrWhiteSpace(configured))
        {
            configured = Environment.GetEnvironmentVariable("OPENGAUSS_TEST_CONNECTION_STRING");
        }

        if (string.IsNullOrWhiteSpace(configured))
        {
            throw new SampleFailure(
                $"Missing '{modeVariable}' or 'OPENGAUSS_TEST_CONNECTION_STRING' for mode {mode}.");
        }

        return configured;
    }

    internal static string OfflineConnection(OpenGaussCompatibilityMode mode)
        => new OpenGaussConnectionStringBuilder
        {
            Host = "offline.invalid",
            Port = 5432,
            Database = "offline",
            Username = "offline",
            Password = "offline",
            CompatibilityMode = mode
        }.ConnectionString;

    internal static string NewPrefix() => "EFG_" + Guid.NewGuid().ToString("N")[..20].ToUpperInvariant();

    internal static string Describe(Exception error)
    {
        if (error is SampleFailure) return error.Message;
        if (error is AggregateException multiple)
        {
            return string.Join(" | ", multiple.InnerExceptions.Select(Describe));
        }

        var details = new List<string>();
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            details.Add(current is DbException database
                ? $"{current.GetType().Name} (SQLSTATE {database.SqlState})"
                : current.GetType().Name);
        }

        return string.Join(" / ", details);
    }

    internal static async Task WithOwnedTables(
        string connection,
        OpenGaussCompatibilityMode mode,
        string[] names,
        Func<Task> run)
    {
        var options = new DbContextOptionsBuilder<DbContext>()
            .UseOpenGauss(connection, builder => builder.CompatibilityMode(mode))
            .Options;
        await using var catalog = new DbContext(options);
        foreach (var name in names)
        {
            if (await Exists(catalog, mode, name))
            {
                throw new SampleFailure($"Sample object {name} already exists. Use a fresh prefix.");
            }
        }

        Exception? primaryFailure = null;
        try
        {
            await run();
        }
        catch (Exception error)
        {
            primaryFailure = error;
            throw;
        }
        finally
        {
            var cleanupFailures = new List<Exception>();
            var helper = catalog.GetService<ISqlGenerationHelper>();
            foreach (var name in names.Reverse())
            {
                try
                {
                    var drop = "DROP TABLE IF EXISTS " + helper.DelimitIdentifier(name) + " CASCADE";
                    await catalog.Database.ExecuteSqlRawAsync(drop);
                    if (await Exists(catalog, mode, name))
                    {
                        throw new SampleFailure("Table still exists after cleanup.");
                    }
                }
                catch (Exception error)
                {
                    cleanupFailures.Add(new SampleFailure($"Cleanup failed for {name}: {Describe(error)}"));
                }
            }

            if (cleanupFailures.Count != 0)
            {
                if (primaryFailure is not null)
                {
                    cleanupFailures.Insert(0, primaryFailure);
                }

                throw new AggregateException(cleanupFailures);
            }
        }
    }

    internal static async Task<bool> Exists(
        DbContext context,
        OpenGaussCompatibilityMode mode,
        string name)
    {
        var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
        var sql = "SELECT c.relname AS " + quote + "Value" + quote
            + " FROM pg_class AS c JOIN pg_namespace AS n ON n.oid = c.relnamespace"
            + " WHERE c.relkind IN ('r', 'p') AND n.nspname = ANY(current_schemas(false)) AND c.relname = {0}";
        return (await context.Database.SqlQueryRaw<string>(sql, name).ToListAsync()).Count != 0;
    }
}

internal sealed class SampleFailure(string message) : Exception(message);
