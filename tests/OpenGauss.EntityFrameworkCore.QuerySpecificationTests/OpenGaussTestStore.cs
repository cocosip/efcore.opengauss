#pragma warning disable EF1003
using System;
using System.Data.Common;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.TestUtilities;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.QuerySpecificationTests;

internal sealed class OpenGaussTestStore : RelationalTestStore
{
    private static readonly OpenGaussCompatibilityMode Mode = QuerySpecificationEnvironment.Mode;

    internal string SchemaName { get; }

    protected override string OpenDelimiter => Mode == OpenGaussCompatibilityMode.B ? "`" : "\"";

    protected override string CloseDelimiter => OpenDelimiter;

    public OpenGaussTestStore(string name, bool shared)
        : base(name, shared)
    {
        SchemaName = SchemaFor(name);
        var connection = CreateConnection(name);
        ConnectionString = connection.ConnectionString;
        Connection = connection;
    }

    public override DbContextOptionsBuilder AddProviderOptions(DbContextOptionsBuilder builder)
    {
        builder = builder.UseOpenGauss(ConnectionString, options => options.CompatibilityMode(Mode));
        return string.Equals(
            Environment.GetEnvironmentVariable("OPENGAUSS_QUERY_SPEC_LOG_SQL"),
            "1",
            StringComparison.Ordinal)
            ? builder.LogTo(Console.WriteLine, Microsoft.Extensions.Logging.LogLevel.Information)
            : builder;
    }

    protected override void Initialize(
        Func<DbContext> createContext,
        Action<DbContext> seed,
        Action<DbContext> clean)
    {
        using var context = createContext();
        clean?.Invoke(context);
        Clean(context);
        context.Database.EnsureCreated();
        seed?.Invoke(context);
    }

    public override void Clean(DbContext context)
    {
        var helper = context.GetService<ISqlGenerationHelper>();
        var schema = helper.DelimitIdentifier(SchemaName);
        context.Database.ExecuteSqlRaw("DROP SCHEMA IF EXISTS " + schema + " CASCADE");
        context.Database.ExecuteSqlRaw("CREATE SCHEMA " + schema);
    }

    public override async Task DisposeAsync()
    {
        try
        {
            var builder = new OpenGaussConnectionStringBuilder(QuerySpecificationEnvironment.ConnectionString)
            {
                SearchPath = SchemaName
            };
            await using var connection = new OpenGaussConnection(builder.ConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "DROP SCHEMA IF EXISTS " + Quote(SchemaName) + " CASCADE";
            await command.ExecuteNonQueryAsync();
        }
        catch
        {
            // Best-effort cleanup; the store connection is still released below.
        }
        finally
        {
            await base.DisposeAsync();
        }
    }

    private static OpenGaussConnection CreateConnection(string name)
    {
        var builder = new OpenGaussConnectionStringBuilder(QuerySpecificationEnvironment.ConnectionString)
        {
            SearchPath = SchemaFor(name)
        };
        return new OpenGaussConnection(builder.ConnectionString);
    }

    private static string SchemaFor(string name)
    {
        var normalized = new string(name.ToLowerInvariant()
            .Select(character => char.IsLetterOrDigit(character) ? character : '_')
            .ToArray());
        var prefix = "efq_" + Mode.ToString().ToLowerInvariant() + "_";
        if (prefix.Length + normalized.Length <= 63)
        {
            return prefix + normalized;
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name)))[..8].ToLowerInvariant();
        var length = 63 - prefix.Length - hash.Length - 1;
        return prefix + normalized[..length] + "_" + hash;
    }

    private static string Quote(string identifier)
    {
        var delimiter = Mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
        return delimiter + identifier.Replace(delimiter, delimiter + delimiter, StringComparison.Ordinal) + delimiter;
    }
}
