using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using OpenGauss.EntityFrameworkCore;
using OpenGaussConnector;

var modeText = Environment.GetEnvironmentVariable("OPENGAUSS_TEST_COMPAT_MODE") ?? "PG";
if (!Enum.TryParse<OpenGaussCompatibilityMode>(modeText, ignoreCase: true, out var mode)
    || mode == OpenGaussCompatibilityMode.Auto)
{
    throw new InvalidOperationException($"Unsupported test compatibility mode '{modeText}'.");
}

var connectionString = Environment.GetEnvironmentVariable("OPENGAUSS_TEST_CONNECTION_STRING");
var useLive = string.Equals(
    Environment.GetEnvironmentVariable("OPENGAUSS_CONSUMER_LIVE"), "1", StringComparison.Ordinal);
if (useLive && string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "OPENGAUSS_TEST_CONNECTION_STRING is required when OPENGAUSS_CONSUMER_LIVE=1.");
}

var cs = connectionString ?? new OpenGaussConnectionStringBuilder
{
    Host = "localhost",
    Port = 5432,
    Database = "consumer",
    Username = "consumer",
    Password = "consumer",
    CompatibilityMode = mode
}.ConnectionString;

var options = new DbContextOptionsBuilder<ConsumerContext>()
    .UseOpenGauss(cs, builder => builder.CompatibilityMode(mode))
    .Options;
await using var context = new ConsumerContext(options);
if (!context.Database.IsOpenGauss())
{
    throw new InvalidOperationException("IsOpenGauss() must return true.");
}

var script = context.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalDatabaseCreator>()
    .GenerateCreateScript();
var querySql = context.Items.Where(i => i.Name.StartsWith("a%b")).ToQueryString();
if (!script.Contains("CREATE TABLE", StringComparison.OrdinalIgnoreCase)
    || !querySql.Contains("LIKE", StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException("Generated SQL smoke checks failed.");
}

var liveSummary = "offline";
if (useLive)
{
    await context.Database.EnsureCreatedAsync();
    await using var transaction = await context.Database.BeginTransactionAsync();
    var item = new Item { Name = "consumer-" + Guid.NewGuid().ToString("N") };
    context.Items.Add(item);
    await context.SaveChangesAsync();
    if (item.Id <= 0)
    {
        throw new InvalidOperationException("Database-generated serial key was not read back.");
    }

    await context.SaveChangesAsync();
    await transaction.RollbackAsync();
    await using var check = await context.Database.BeginTransactionAsync();
    if (await context.Items.AnyAsync(i => i.Id == item.Id))
    {
        throw new InvalidOperationException("Rolled-back insert is still visible.");
    }

    await check.RollbackAsync();
    liveSummary = "live-crud-transaction-ok";
}

Console.WriteLine(
    $"PACKAGE_CONSUMER_OK mode={mode} provider={context.Database.ProviderName} tables={context.Model.GetEntityTypes().Count()} sqlLength={script.Length} live={liveSummary}");

public sealed class ConsumerContext(DbContextOptions<ConsumerContext> options) : DbContext(options)
{
    public DbSet<Item> Items => Set<Item>();
}

public sealed class Item
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
