using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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
    var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
    var dbConnection = context.Database.GetDbConnection();
    await dbConnection.OpenAsync();
    try
    {
        foreach (var table in new[] { "OpenGaussProviderConsumerMigrated", "__ConsumerMigrationsHistory", "Items" })
        {
            await using var cleanup = dbConnection.CreateCommand();
            cleanup.CommandText = "DROP TABLE IF EXISTS " + quote + table + quote;
            await cleanup.ExecuteNonQueryAsync();
        }
    }
    finally
    {
        await dbConnection.CloseAsync();
    }

    await context.Database.EnsureCreatedAsync();

    var migrationOptions = new DbContextOptionsBuilder<ConsumerMigrationContext>()
        .UseOpenGauss(cs, builder => builder
            .CompatibilityMode(mode)
            .MigrationsHistoryTable("__ConsumerMigrationsHistory"))
        .Options;
    await using var migrationContext = new ConsumerMigrationContext(migrationOptions);
    var migrator = migrationContext.GetService<IMigrator>();
    await migrator.MigrateAsync();
    var migrated = new ConsumerMigratedItem { Name = "consumer-migrated-" + Guid.NewGuid().ToString("N") };
    migrationContext.Items.Add(migrated);
    await migrationContext.SaveChangesAsync();
    if (migrated.Id <= 0)
    {
        throw new InvalidOperationException("Migration-created serial key was not read back.");
    }

    var historySql = "SELECT count(*) AS " + quote + "Value" + quote
        + " FROM " + quote + "__ConsumerMigrationsHistory" + quote;
    if (await migrationContext.Database.SqlQueryRaw<int>(historySql).SingleAsync() != 1)
    {
        throw new InvalidOperationException("Migration history did not record the consumer migration.");
    }

    await migrator.MigrateAsync("0");
    if (await migrationContext.Database.SqlQueryRaw<int>(historySql).SingleAsync() != 0)
    {
        throw new InvalidOperationException("Migration history did not record the consumer rollback.");
    }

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
    liveSummary = "live-crud-transaction-migration-ok";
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

public sealed class ConsumerMigratedItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public sealed class ConsumerMigrationContext(DbContextOptions<ConsumerMigrationContext> options) : DbContext(options)
{
    public DbSet<ConsumerMigratedItem> Items => Set<ConsumerMigratedItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<ConsumerMigratedItem>()
            .ToTable("OpenGaussProviderConsumerMigrated")
            .Property(item => item.Name)
            .HasMaxLength(160);
}

[DbContext(typeof(ConsumerMigrationContext))]
[Migration("20261222_01_ConsumerLiveMigration")]
public sealed class ConsumerLiveMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.CreateTable(
            name: "OpenGaussProviderConsumerMigrated",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("OpenGauss:ValueGenerationStrategy", "SerialColumn"),
                Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false)
            },
            constraints: table => table.PrimaryKey(
                name: "PK_OpenGaussProviderConsumerMigrated",
                columns: key => key.Id));

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "OpenGaussProviderConsumerMigrated");
}
