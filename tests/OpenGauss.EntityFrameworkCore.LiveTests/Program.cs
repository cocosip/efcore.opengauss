using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OpenGaussConnector;

var enabled = string.Equals(
    Environment.GetEnvironmentVariable("OPENGAUSS_RUN_LIVE_TESTS"), "1", StringComparison.Ordinal);
if (!enabled)
{
    Console.WriteLine(
        "LIVE_TESTS_SKIPPED: set OPENGAUSS_RUN_LIVE_TESTS=1, OPENGAUSS_TEST_CONNECTION_STRING and OPENGAUSS_TEST_COMPAT_MODE (PG/A/B/C/D) to run against an authorized dedicated database.");
    return;
}

var connectionString = Environment.GetEnvironmentVariable("OPENGAUSS_TEST_CONNECTION_STRING");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("OPENGAUSS_TEST_CONNECTION_STRING is required for live tests.");
}

var modeText = Environment.GetEnvironmentVariable("OPENGAUSS_TEST_COMPAT_MODE") ?? "PG";
if (!Enum.TryParse<OpenGaussCompatibilityMode>(modeText, ignoreCase: true, out var mode)
    || mode == OpenGaussCompatibilityMode.Auto)
{
    throw new InvalidOperationException($"Unsupported mode '{modeText}'.");
}

var options = new DbContextOptionsBuilder<LiveContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .Options;
await using var context = new LiveContext(options);
if (!context.Database.IsOpenGauss())
{
    throw new InvalidOperationException("Provider identity check failed.");
}

var canConnect = await context.Database.CanConnectAsync();
if (!canConnect)
{
    throw new InvalidOperationException("CanConnectAsync returned false for the configured live database.");
}

await context.Database.EnsureCreatedAsync();
var marker = "live-" + Guid.NewGuid().ToString("N");
await using (var transaction = await context.Database.BeginTransactionAsync())
{
    var item = new LiveItem { Name = marker, Score = 1.25m };
    context.Items.Add(item);
    await context.SaveChangesAsync();
    if (item.Id <= 0)
    {
        throw new InvalidOperationException("Generated key was not read back.");
    }

    item.Name = marker + "-updated";
    await context.SaveChangesAsync();
    var polled = await context.Items.SingleAsync(i => i.Id == item.Id);
    if (polled.Name != item.Name || polled.Score != 1.25m)
    {
        throw new InvalidOperationException("Live round-trip mismatch.");
    }

    await transaction.RollbackAsync();
}

if (await context.Items.AnyAsync(i => i.Name == marker || i.Name == marker + "-updated"))
{
    throw new InvalidOperationException("Rollback verification failed.");
}

Console.WriteLine(
    $"LIVE_TESTS_OK mode={mode} provider={context.Database.ProviderName} ef={typeof(DbContext).Assembly.GetName().Version} runtime={Environment.Version} os={Environment.OSVersion} server={context.Database.GetDbConnection().ServerVersion}");

public sealed class LiveContext(DbContextOptions<LiveContext> options) : DbContext(options)
{
    public DbSet<LiveItem> Items => Set<LiveItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LiveItem>()
            .ToTable("OpenGaussProviderLiveItems")
            .Property(i => i.Name)
            .HasMaxLength(120);
    }
}

public sealed class LiveItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Score { get; set; }
}
