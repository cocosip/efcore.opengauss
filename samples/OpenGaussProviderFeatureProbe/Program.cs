using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;
using OpenGaussSamples;

namespace OpenGaussProviderFeatureProbe;

internal static class Program
{
    private const string Usage =
        "Options: --list | [--mode PG|A|B|C|D|all] [--only text] [--dry-run] [--sync]";

    private static async Task<int> Main(string[] args)
    {
        var modeFilter = Environment.GetEnvironmentVariable("OPENGAUSS_TEST_COMPAT_MODE");
        var only = "";
        var list = false;
        var dryRun = false;
        var useAsync = true;
        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--list": list = true; break;
                case "--dry-run": dryRun = true; break;
                case "--sync": useAsync = false; break;
                case "--mode" when index + 1 < args.Length: modeFilter = args[++index]; break;
                case "--only" when index + 1 < args.Length: only = args[++index]; break;
                case "--help": Console.WriteLine(Usage); return 0;
                default: Console.Error.WriteLine(Usage); return 2;
            }
        }

        if (string.IsNullOrWhiteSpace(modeFilter))
        {
            modeFilter = "all";
        }

        OpenGaussCompatibilityMode[] allModes =
        [
            OpenGaussCompatibilityMode.PG,
            OpenGaussCompatibilityMode.A,
            OpenGaussCompatibilityMode.B,
            OpenGaussCompatibilityMode.C,
            OpenGaussCompatibilityMode.D
        ];
        var modes = modeFilter.Equals("all", StringComparison.OrdinalIgnoreCase)
            ? allModes
            : allModes.Where(mode => mode.ToString().Equals(modeFilter, StringComparison.OrdinalIgnoreCase)).ToArray();
        var steps = Scenarios.Steps.Where(step => step.Name.Contains(only, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (modes.Length == 0 || steps.Length == 0)
        {
            Console.Error.WriteLine(
                "Select a valid mode and at least one matching scenario. Use --list to see scenario names.");
            return 2;
        }

        if (list)
        {
            foreach (var step in steps) Console.WriteLine(step.Name);
            return 0;
        }

        Console.WriteLine(
            $"openGauss EF Core feature sample ({(dryRun ? "offline DDL" : useAsync ? "live async" : "live sync")})");
        var passed = 0;
        var failed = 0;
        foreach (var mode in modes)
        foreach (var step in steps)
        {
            var stage = "connection and schema";
            try
            {
                var root = SampleDatabase.NewPrefix();
                var tableNames = Scenarios.TableSuffixes(step.Model).Select(suffix => root + suffix).ToArray();
                var connection = dryRun ? SampleDatabase.OfflineConnection(mode) : SampleDatabase.Connection(mode);
                var options = new DbContextOptionsBuilder<Scenarios.Context>()
                    .UseOpenGauss(connection, builder => builder.CompatibilityMode(mode));
                if (dryRun)
                {
                    stage = "generate DDL";
                    using var context = Scenarios.Create(options.Options, root, step.Model);
                    var sql = context.Database.GenerateCreateScript();
                    foreach (var name in tableNames)
                    {
                        Assert.True(sql.Contains(name, StringComparison.Ordinal));
                    }
                }
                else
                {
                    await SampleDatabase.WithOwnedTables(connection, mode, tableNames, async () =>
                    {
                        stage = "create tables";
                        await using var context = Scenarios.Create(options.Options, root, step.Model);
                        var creator = context.GetService<IRelationalDatabaseCreator>();
                        if (useAsync) await creator.CreateTablesAsync();
                        else creator.CreateTables();
                        foreach (var name in tableNames)
                        {
                            Assert.True(await SampleDatabase.Exists(context, mode, name));
                        }

                        stage = "run scenario";
                        await step.Run(context, useAsync, value => stage = value);
                        stage = "cleanup";
                    });
                }

                Console.WriteLine($"PASS {mode} {step.Name}");
                passed++;
            }
            catch (Exception error)
            {
                var description = error is CheckFailedException
                    ? error.Message
                    : SampleDatabase.Describe(error);
                Console.Error.WriteLine($"FAIL {mode} {step.Name} [{stage}] {description}");
                failed++;
            }
        }

        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }
}
