using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Transactions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using OpenGaussConnector;
using OpenGauss.EntityFrameworkCore.Design;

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

var optionsBuilder = new DbContextOptionsBuilder<LiveContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode));
if (string.Equals(Environment.GetEnvironmentVariable("OPENGAUSS_LIVE_LOG_SQL"), "1", StringComparison.Ordinal))
{
    optionsBuilder.LogTo(Console.WriteLine);
}
var options = optionsBuilder.Options;
await using var context = new LiveContext(options);
var liveChecks = 0;
var liveSkips = 0;
Require(context.Database.IsOpenGauss(), "Provider identity check failed.");
Require(await context.Database.CanConnectAsync(), "CanConnectAsync returned false for the configured live database.");

var quote = mode == OpenGaussCompatibilityMode.B ? "`" : "\"";
var cleanupConnection = context.Database.GetDbConnection();
await cleanupConnection.OpenAsync();
try
{
    foreach (var table in new[]
             {
                 "OpenGaussProviderLiveChildren",
                 "OpenGaussProviderLiveParents",
                 "OpenGaussProviderLiveTypedItems",
                 "OpenGaussProviderLiveItems",
                 "OpenGaussProviderLiveMigrated",
                 "OpenGaussProviderLiveSequenceItems",
                 "OpenGaussProviderLiveSeedingItems",
                 "OpenGaussProviderLiveGraphItemTags",
                 "OpenGaussProviderLiveGraphItems",
                 "OpenGaussProviderLiveGraphTags",
                 "OpenGaussProviderLiveGraphChildren",
                 "OpenGaussProviderLiveGraphParents",
                 "__LiveMigrationsHistory"
             })
    {
        await using var command = cleanupConnection.CreateCommand();
        command.CommandText = "DROP TABLE IF EXISTS " + quote + table + quote;
        await command.ExecuteNonQueryAsync();
    }

    await using var sequenceCleanup = cleanupConnection.CreateCommand();
    sequenceCleanup.CommandText = "DROP SEQUENCE IF EXISTS "
        + quote + "gaussdb" + quote + "." + quote + "live_sequence_seq" + quote;
    await sequenceCleanup.ExecuteNonQueryAsync();
}
finally
{
    await cleanupConnection.CloseAsync();
}

var databaseCreator = context.GetService<IRelationalDatabaseCreator>();
Require(await databaseCreator.ExistsAsync(), "ExistsAsync returned false for the dedicated live database.");
Require(await context.Database.CanConnectAsync(), "CanConnectAsync returned false for the dedicated live database.");
Require(!await databaseCreator.HasTablesAsync(), "HasTablesAsync returned true before test tables existed.");

var missingDatabaseBuilder = new OpenGaussConnectionStringBuilder(connectionString)
{
    Database = "eflive_missing_" + Guid.NewGuid().ToString("N")
};
await using var missingDatabaseContext = new LiveContext(
    new DbContextOptionsBuilder<LiveContext>()
        .UseOpenGauss(missingDatabaseBuilder.ConnectionString, builder => builder.CompatibilityMode(mode))
        .Options);
var missingDatabaseCreator = missingDatabaseContext.GetService<IRelationalDatabaseCreator>();
Require(!await missingDatabaseCreator.ExistsAsync(), "ExistsAsync returned true for a missing database.");
Require(!await missingDatabaseContext.Database.CanConnectAsync(), "CanConnectAsync returned true for a missing database.");
var missingDatabaseCreateRejected = false;
try
{
    await missingDatabaseContext.Database.EnsureCreatedAsync();
}
catch (NotSupportedException)
{
    missingDatabaseCreateRejected = true;
}
Require(missingDatabaseCreateRejected, "EnsureCreatedAsync on a missing database did not fail with NotSupportedException.");
Require(
    missingDatabaseContext.Database.GetDbConnection().State == ConnectionState.Closed,
    "Missing database EnsureCreatedAsync left the connection open.");

var authDatabaseBuilder = new OpenGaussConnectionStringBuilder(connectionString)
{
    Password = "invalid-password-for-auth-test"
};
await using var authFailureContext = new LiveContext(
    new DbContextOptionsBuilder<LiveContext>()
        .UseOpenGauss(authDatabaseBuilder.ConnectionString, builder => builder.CompatibilityMode(mode))
        .Options);
Exception? authFailure = null;
try
{
    _ = await authFailureContext.GetService<IRelationalDatabaseCreator>().ExistsAsync();
}
catch (Exception exception)
{
    authFailure = exception;
}
Require(authFailure is not null, "ExistsAsync did not propagate an authentication failure.");
Require(!ContainsSqlState(authFailure!, "3D000"), "Authentication failure was reported as a missing database.");
Require(ContainsSqlState(authFailure!, "28P01"), "Authentication failure did not preserve SQLSTATE 28P01.");
Require(
    !await authFailureContext.Database.CanConnectAsync(),
    "CanConnectAsync returned true for an authentication failure.");
Require(
    authFailureContext.Database.GetDbConnection().State == ConnectionState.Closed,
    "Authentication failure left the connection open.");

var networkDatabaseBuilder = new OpenGaussConnectionStringBuilder(connectionString)
{
    Host = "127.0.0.1",
    Port = 65533
};
await using var networkFailureContext = new LiveContext(
    new DbContextOptionsBuilder<LiveContext>()
        .UseOpenGauss(networkDatabaseBuilder.ConnectionString, builder => builder.CompatibilityMode(mode))
        .Options);
Exception? networkFailure = null;
try
{
    _ = await networkFailureContext.GetService<IRelationalDatabaseCreator>().ExistsAsync();
}
catch (Exception exception)
{
    networkFailure = exception;
}
Require(networkFailure is not null, "ExistsAsync did not propagate a network failure.");
Require(!ContainsSqlState(networkFailure!, "3D000"), "Network failure was reported as a missing database.");
Require(
    !await networkFailureContext.Database.CanConnectAsync(),
    "CanConnectAsync returned true for a network failure.");
Require(
    networkFailureContext.Database.GetDbConnection().State == ConnectionState.Closed,
    "Network failure left the connection open.");
Console.WriteLine($"LIVE_CREATOR_OK mode={mode} exists=1 canConnect=1 missing=1 auth=1 network=1 cleanup=1");

var seedRuns = 0;
var seedingOptions = new DbContextOptionsBuilder<SeedingContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .UseAsyncSeeding(async (seedingContext, operationsPerformed, cancellationToken) =>
    {
        cancellationToken.ThrowIfCancellationRequested();
        seedRuns++;
        seedingContext.Set<SeededItem>().Add(
            new SeededItem { Name = $"seed-{seedRuns}-{operationsPerformed}" });
        await seedingContext.SaveChangesAsync(cancellationToken);
    })
    .Options;
await using var seedingContext = new SeedingContext(seedingOptions);
Require(
    await seedingContext.Database.EnsureCreatedAsync(),
    "First seeding EnsureCreatedAsync did not report operations performed.");
Require(seedRuns == 1, "Async seeding did not run exactly once on first EnsureCreatedAsync.");
Require(await seedingContext.SeedItems.CountAsync() == 1, "Async seeding did not persist its first row.");
Require(
    !await seedingContext.Database.EnsureCreatedAsync(),
    "Second seeding EnsureCreatedAsync reported operations performed.");
Require(seedRuns == 2, "Async seeding did not run again when EnsureCreatedAsync made no changes.");
Require(await seedingContext.SeedItems.CountAsync() == 2, "Async seeding did not persist its second row.");

using var seedingCancellation = new CancellationTokenSource();
var canceledSeedEntered = false;
var canceledSeedingOptions = new DbContextOptionsBuilder<SeedingContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .UseAsyncSeeding((_, _, cancellationToken) =>
    {
        canceledSeedEntered = true;
        seedingCancellation.Cancel();
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    })
    .Options;
await using var canceledSeedingContext = new SeedingContext(canceledSeedingOptions);
var seedingCanceled = false;
try
{
    await canceledSeedingContext.Database.EnsureCreatedAsync(seedingCancellation.Token);
}
catch (OperationCanceledException)
{
    seedingCanceled = true;
}
Require(seedingCanceled && canceledSeedEntered, "Async seeding cancellation did not propagate.");
Require(await seedingContext.SeedItems.CountAsync() == 2, "Canceled async seeding committed a row.");

var failingSeedingOptions = new DbContextOptionsBuilder<SeedingContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .UseAsyncSeeding(async (_, _, _) =>
    {
        await Task.Yield();
        throw new InvalidOperationException("seed-failure");
    })
    .Options;
await using var failingSeedingContext = new SeedingContext(failingSeedingOptions);
var seedErrorPropagated = false;
try
{
    await failingSeedingContext.Database.EnsureCreatedAsync();
}
catch (InvalidOperationException exception)
    when (exception.Message == "seed-failure")
{
    seedErrorPropagated = true;
}
Require(seedErrorPropagated, "Async seeding error did not propagate.");
Require(await seedingContext.SeedItems.CountAsync() == 2, "Failed async seeding committed a row.");
Require(
    failingSeedingContext.Database.GetDbConnection().State == ConnectionState.Closed,
    "Failed async seeding left the provider connection open.");

var syncSeedRuns = 0;
var syncSeedingOptions = new DbContextOptionsBuilder<SeedingContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .UseSeeding((syncSeedingContext, _) =>
    {
        syncSeedRuns++;
        syncSeedingContext.Set<SeededItem>().Add(new SeededItem { Name = $"sync-seed-{syncSeedRuns}" });
        syncSeedingContext.SaveChanges();
    })
    .Options;
await using var syncSeedingContext = new SeedingContext(syncSeedingOptions);
Require(!syncSeedingContext.Database.EnsureCreated(), "Synchronous seeding EnsureCreated reported changes.");
Require(syncSeedRuns == 1, "Synchronous seeding did not run exactly once.");
Require(await seedingContext.SeedItems.CountAsync() == 3, "Synchronous seeding did not persist its row.");
Console.WriteLine($"LIVE_SEEDING_OK mode={mode} async=2 sync=1 cancel=1 error=1");
var seedingConnection = seedingContext.Database.GetDbConnection();
await seedingConnection.OpenAsync();
try
{
    await using var seedingCleanup = seedingConnection.CreateCommand();
    seedingCleanup.CommandText = "DROP TABLE IF EXISTS " + quote + "OpenGaussProviderLiveSeedingItems" + quote;
    await seedingCleanup.ExecuteNonQueryAsync();
}
finally
{
    await seedingConnection.CloseAsync();
}

Require(!await databaseCreator.HasTablesAsync(), "HasTablesAsync returned true after seeding tables were dropped.");
Require(await context.Database.EnsureCreatedAsync(), "EnsureCreatedAsync did not create the live test tables.");
Require(!await context.Database.EnsureCreatedAsync(), "Second EnsureCreatedAsync was not idempotent.");
Require(await databaseCreator.HasTablesAsync(), "HasTablesAsync returned false after EnsureCreatedAsync created tables.");

var mismatchMode = mode == OpenGaussCompatibilityMode.PG
    ? OpenGaussCompatibilityMode.A
    : OpenGaussCompatibilityMode.PG;
await using var mismatchContext = new LiveContext(
    new DbContextOptionsBuilder<LiveContext>()
        .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mismatchMode))
        .Options);
var mismatchRejected = false;
try
{
    await mismatchContext.Database.OpenConnectionAsync();
}
catch (InvalidOperationException exception)
    when (exception.Message.Contains("CompatibilityMode", StringComparison.OrdinalIgnoreCase))
{
    mismatchRejected = true;
}
finally
{
    if (mismatchContext.Database.GetDbConnection().State == ConnectionState.Open)
    {
        await mismatchContext.Database.CloseConnectionAsync();
    }
}

Require(mismatchRejected, "Mismatched compatibility mode was not rejected.");
Require(
    mismatchContext.Database.GetDbConnection().State == ConnectionState.Closed,
    "Mismatched connection was left open.");

var autoConnectionString = new OpenGaussConnectionStringBuilder(connectionString)
{
    CompatibilityMode = OpenGaussCompatibilityMode.Auto
}.ConnectionString;
await using var autoModeContext = new LiveContext(
    new DbContextOptionsBuilder<LiveContext>()
        .UseOpenGauss(autoConnectionString, builder => builder.CompatibilityMode(mode))
        .Options);
await autoModeContext.Database.OpenConnectionAsync();
Require(
    autoModeContext.Database.GetDbConnection().State == ConnectionState.Open,
    "Auto compatibility resolution did not open the connection.");
await autoModeContext.Database.CloseConnectionAsync();
Require(
    autoModeContext.Database.GetDbConnection().State == ConnectionState.Closed,
    "Auto compatibility resolution left the connection open.");
Console.WriteLine($"LIVE_COMPATIBILITY_OK mode={mode} matrix=1 mismatchRejected=1 autoResolved=1 cleanup=1");

var basicMarker = "live-" + Guid.NewGuid().ToString("N");
await using (var transaction = await context.Database.BeginTransactionAsync())
{
    var item = new LiveItem { Name = basicMarker, Score = 1.25m };
    context.Items.Add(item);
    await context.SaveChangesAsync();
    Require(item.Id > 0, "Generated key was not read back.");

    item.Name = basicMarker + "-updated";
    await context.SaveChangesAsync();
    var polled = await context.Items.SingleAsync(i => i.Id == item.Id);
    Require(polled.Name == item.Name && polled.Score == 1.25m, "Live round-trip mismatch.");

    await transaction.RollbackAsync();
}

Require(!await context.Items.AnyAsync(i => i.Name == basicMarker || i.Name == basicMarker + "-updated"),
    "Rollback verification failed.");

var now = new DateTime(2026, 12, 22, 12, 34, 56, DateTimeKind.Unspecified);
var day = DateOnly.FromDateTime(now);
var at = new TimeOnly(12, 34, 56);
var duration = TimeSpan.FromMinutes(90);
var key = Guid.NewGuid();
var typedName = "live-" + Guid.NewGuid().ToString("N") + "-typed";
var typed = new LiveTypedItem
{
    Name = typedName,
    Note = "note",
    Amount = 12.3456m,
    Active = true,
    Created = now,
    Updated = new DateTimeOffset(2026, 12, 22, 12, 34, 56, TimeSpan.Zero),
    Day = day,
    At = at,
    Duration = duration,
    Key = key,
    Numbers = [1, 2, 3],
    Tags = ["alpha", "beta"],
    Payload = [1, 2, 3, 4]
};
context.TypedItems.Add(typed);
await context.SaveChangesAsync();
Require(typed.Id > 0, "Typed generated key was not read back.");

var roundTrip = await context.TypedItems.SingleAsync(e => e.Id == typed.Id);
Require(roundTrip.Name == typed.Name && roundTrip.Note == typed.Note && roundTrip.Amount == typed.Amount,
    "Typed scalar round-trip mismatch.");
Require(roundTrip.Active && roundTrip.Key == key && roundTrip.Day == day && roundTrip.At == at,
    "Typed value round-trip mismatch.");
Require(roundTrip.Duration == duration, "Typed interval round-trip mismatch.");
Require(roundTrip.Numbers.SequenceEqual([1, 2, 3]) && roundTrip.Tags.SequenceEqual(["alpha", "beta"]),
    "Typed array round-trip mismatch.");
Require(roundTrip.Payload is [1, 2, 3, 4],
    "Typed binary round-trip mismatch.");

var filtered = await context.TypedItems
    .Where(e => e.Name.StartsWith("live-")
        && e.Name.Contains("typed")
        && e.Amount > 0m
        && e.Active
        && e.Day > new DateOnly(2000, 1, 1)
        && e.Numbers.Contains(3)
        && e.Tags.Contains("alpha"))
    .Select(e => new { e.Id, e.Name })
    .SingleAsync();
Require(filtered.Id == typed.Id && filtered.Name == typed.Name, "Translated query returned the wrong row.");

typed.Name = typedName + "-updated";
typed.Amount = 20.5m;
await context.SaveChangesAsync();
var updatedRow = await context.TypedItems.SingleAsync(e => e.Id == typed.Id);
Require(updatedRow.Name == typed.Name && updatedRow.Amount == 20.5m, "Typed update round-trip mismatch.");

var updatedCount = await context.TypedItems
    .Where(e => e.Id == typed.Id)
    .ExecuteUpdateAsync(setters => setters
        .SetProperty(e => e.Name, e => e.Name + "-set")
        .SetProperty(e => e.Amount, 30.25m));
Require(updatedCount == 1, $"ExecuteUpdate affected {updatedCount} rows.");
context.ChangeTracker.Clear();
var afterSet = await context.TypedItems.AsNoTracking().SingleAsync(e => e.Id == typed.Id);
Require(afterSet.Name == typed.Name + "-set" && afterSet.Amount == 30.25m,
    $"ExecuteUpdate result mismatch: expected '{typed.Name}-set'/30.25, got '{afterSet.Name}'/{afterSet.Amount}.");

var concurrencyCount = await context.TypedItems
    .Where(e => e.Id == typed.Id && e.Amount == 999m)
    .ExecuteUpdateAsync(setters => setters.SetProperty(e => e.Name, "should-not-apply"));
Require(concurrencyCount == 0, $"Concurrency predicate ExecuteUpdate affected {concurrencyCount} rows.");
context.ChangeTracker.Clear();
var afterConcurrency = await context.TypedItems.AsNoTracking().SingleAsync(e => e.Id == typed.Id);
Require(afterConcurrency.Name == afterSet.Name, "Concurrency predicate ExecuteUpdate modified the row.");

var unsupportedShapeRejected = false;
try
{
    await context.TypedItems
        .Where(e => e.Id == typed.Id)
        .ExecuteUpdateAsync(setters => setters.SetProperty(e => e.Name, e => EF.Functions.Collate(e.Name, "C")));
}
catch (InvalidOperationException)
{
    unsupportedShapeRejected = true;
}
Require(unsupportedShapeRejected, "ExecuteUpdate with unsupported Collate setter did not fail clearly.");

var nullNoteName = "null-note-" + Guid.NewGuid().ToString("N");
var nullNote = new LiveTypedItem
{
    Name = nullNoteName,
    Note = null,
    Amount = 1m,
    Active = false,
    Created = now,
    Updated = new DateTimeOffset(2026, 12, 22, 12, 34, 56, TimeSpan.Zero),
    Day = day,
    At = at,
    Duration = duration,
    Key = Guid.NewGuid(),
    Numbers = [],
    Tags = [],
    Payload = null
};
context.TypedItems.Add(nullNote);
await context.SaveChangesAsync();
var nullPredicateCount = await context.TypedItems
    .Where(e => e.Note == null && e.Name == nullNoteName)
    .ExecuteUpdateAsync(setters => setters
        .SetProperty(e => e.Note, "filled")
        .SetProperty(e => e.Amount, 7.5m));
Require(nullPredicateCount == 1, $"Null predicate ExecuteUpdate affected {nullPredicateCount} rows.");
context.ChangeTracker.Clear();
var afterNullPredicate = await context.TypedItems.AsNoTracking().SingleAsync(e => e.Id == nullNote.Id);
Require(
    afterNullPredicate.Note == "filled" && afterNullPredicate.Amount == 7.5m,
    "Null predicate ExecuteUpdate did not write the expected values.");
var nullPredicateDeleteCount = await context.TypedItems
    .Where(e => e.Id == nullNote.Id && e.Note == "filled")
    .ExecuteDeleteAsync();
Require(nullPredicateDeleteCount == 1, $"Null predicate ExecuteDelete affected {nullPredicateDeleteCount} rows.");
context.ChangeTracker.Clear();
Require(!await context.TypedItems.AnyAsync(e => e.Id == nullNote.Id), "Null predicate ExecuteDelete did not delete the row.");

var deletedCount = await context.TypedItems
    .Where(e => e.Id == typed.Id)
    .ExecuteDeleteAsync();
Require(deletedCount == 1, $"ExecuteDelete affected {deletedCount} rows.");
Require(!await context.TypedItems.AnyAsync(e => e.Id == typed.Id), "ExecuteDelete did not delete the row.");
Console.WriteLine($"LIVE_DML_OK mode={mode} update=1 delete=1 null=1 concurrency=1 unsupported=1");

var parent = new LiveParent
{
    Name = "parent-" + Guid.NewGuid().ToString("N"),
    Children =
    [
        new LiveChild { Label = "first" },
        new LiveChild { Label = "second" }
    ]
};
context.Parents.Add(parent);
await context.SaveChangesAsync();
Require(parent.Id > 0 && parent.Children.Count == 2 && parent.Children.All(child => child.Id > 0),
    "Graph insert did not generate keys.");
var parentId = parent.Id;
var children = await context.Children.Where(c => c.ParentId == parentId).OrderBy(c => c.Label).ToListAsync();
Require(children.Count == 2 && children[0].Label == "first" && children[1].Label == "second",
    "Graph query mismatch.");
children[0].Label = "first-updated";
await context.SaveChangesAsync();
Require(await context.Children.AnyAsync(c => c.Id == children[0].Id && c.Label == "first-updated"),
    "Graph update mismatch.");
context.Children.RemoveRange(children);
await context.SaveChangesAsync();
context.Parents.Remove(parent);
await context.SaveChangesAsync();
Require(!await context.Parents.AnyAsync(p => p.Id == parentId)
    && !await context.Children.AnyAsync(c => c.ParentId == parentId),
    "Graph delete mismatch.");

var savepointName = "sp_" + Guid.NewGuid().ToString("N");
await using (var savepointTransaction = await context.Database.BeginTransactionAsync())
{
    var kept = new LiveItem { Name = "kept-" + Guid.NewGuid().ToString("N"), Score = 2m };
    context.Items.Add(kept);
    await context.SaveChangesAsync();

    await savepointTransaction.CreateSavepointAsync(savepointName);
    var discarded = new LiveItem { Name = "discard-" + Guid.NewGuid().ToString("N"), Score = 3m };
    context.Items.Add(discarded);
    await context.SaveChangesAsync();
    var discardedId = discarded.Id;
    await savepointTransaction.RollbackToSavepointAsync(savepointName);
    Require(!await context.Items.AnyAsync(i => i.Id == discardedId), "Savepoint rollback left the row visible.");
    await savepointTransaction.ReleaseSavepointAsync(savepointName);
    kept.Name = kept.Name + "-committed";
    await context.SaveChangesAsync();
    await savepointTransaction.CommitAsync();
}

Require(await context.Items.AnyAsync(i => i.Name.EndsWith("-committed")), "Committed savepoint work was not persisted.");

var duplicateName = "duplicate-" + Guid.NewGuid().ToString("N");
await using (var failureTransaction = await context.Database.BeginTransactionAsync())
{
    var original = new LiveItem { Name = duplicateName, Score = 1m };
    context.Items.Add(original);
    await context.SaveChangesAsync();
    var duplicate = new LiveItem { Name = duplicateName, Score = 2m };
    context.Items.Add(duplicate);
    DbUpdateException? failure = null;
    try
    {
        await context.SaveChangesAsync();
    }
    catch (DbUpdateException caught)
    {
        failure = caught;
    }

    Require(failure is not null, "Unique-key failure did not raise DbUpdateException.");
    Require(failure!.Entries.Count == 1, "DbUpdateException did not expose the failing entry.");
    Require(ContainsUniqueViolation(failure), "DbUpdateException did not preserve connector SQLSTATE 23505.");
    await failureTransaction.RollbackAsync();
    context.ChangeTracker.Clear();
    Require(!await context.Items.AnyAsync(i => i.Name == duplicateName), "Rollback after unique-key failure did not remove rows.");
}

context.ChangeTracker.Clear();
var rawConnection = context.Database.GetDbConnection();
await rawConnection.OpenAsync();
try
{
    await using var rawTransaction = await rawConnection.BeginTransactionAsync();
    var rawMarker = "use-tx-" + Guid.NewGuid().ToString("N");
    await context.Database.UseTransactionAsync(rawTransaction);
    var rawItem = new LiveItem { Name = rawMarker, Score = 4m };
    context.Items.Add(rawItem);
    await context.SaveChangesAsync();
    Require(rawItem.Id > 0, "UseTransaction insert did not read back the serial key.");
    await rawTransaction.RollbackAsync();
    await context.Database.UseTransactionAsync(null);
    context.ChangeTracker.Clear();
    Require(!await context.Items.AnyAsync(i => i.Name == rawMarker), "UseTransaction rollback did not remove the row.");
}
finally
{
    await context.Database.CloseConnectionAsync();
    if (rawConnection.State != ConnectionState.Closed)
    {
        await rawConnection.CloseAsync();
    }
}
Require(
    rawConnection.State == ConnectionState.Closed,
    "UseTransaction block left the provider connection open.");

context.ChangeTracker.Clear();
var commitConnection = context.Database.GetDbConnection();
var rawCommitMarker = "use-tx-commit-" + Guid.NewGuid().ToString("N");
await commitConnection.OpenAsync();
try
{
    await using (var rawCommit = await commitConnection.BeginTransactionAsync())
    {
        await context.Database.UseTransactionAsync(rawCommit);
        var rawCommitItem = new LiveItem { Name = rawCommitMarker, Score = 8m };
        context.Items.Add(rawCommitItem);
        await context.SaveChangesAsync();
        Require(rawCommitItem.Id > 0, "UseTransaction commit insert did not read back the serial key.");
        await rawCommit.CommitAsync();
        await context.Database.UseTransactionAsync(null);
    }
}
finally
{
    await context.Database.CloseConnectionAsync();
    if (commitConnection.State != ConnectionState.Closed)
    {
        await commitConnection.CloseAsync();
    }
}
context.ChangeTracker.Clear();
Require(
    await context.Items.AnyAsync(i => i.Name == rawCommitMarker),
    "UseTransaction commit did not persist the row.");
Require(
    commitConnection.State == ConnectionState.Closed,
    "UseTransaction commit block left the provider connection open.");

var isolationMarker = "isolation-" + Guid.NewGuid().ToString("N");
await using (var isolationTransaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted))
{
    var isolationSql = mode == OpenGaussCompatibilityMode.B
        ? "SELECT current_setting('transaction_isolation') AS `Value`"
        : "SELECT current_setting('transaction_isolation') AS \"Value\"";
    var observedIsolation = await context.Database.SqlQueryRaw<string>(isolationSql).SingleAsync();
    Require(
        string.Equals(observedIsolation, "read committed", StringComparison.OrdinalIgnoreCase),
        $"Expected READ COMMITTED isolation, observed '{observedIsolation}'.");
    var isolatedItem = new LiveItem { Name = isolationMarker, Score = 7m };
    context.Items.Add(isolatedItem);
    await context.SaveChangesAsync();
    Require(isolatedItem.Id > 0, "Isolation transaction insert did not read back the serial key.");
    await isolationTransaction.CommitAsync();
}
context.ChangeTracker.Clear();
Require(
    await context.Items.AnyAsync(i => i.Name == isolationMarker),
    "READ COMMITTED transaction commit did not persist the row.");
Require(
    context.Database.GetDbConnection().State == ConnectionState.Closed,
    "Isolation transaction left the provider connection open.");

using (var canceledTransaction = new CancellationTokenSource())
{
    canceledTransaction.Cancel();
    var observedCanceledBegin = false;
    try
    {
        await context.Database.BeginTransactionAsync(canceledTransaction.Token);
    }
    catch (OperationCanceledException)
    {
        observedCanceledBegin = true;
    }

    Require(observedCanceledBegin, "Pre-canceled BeginTransactionAsync did not throw OperationCanceledException.");
}
Require(
    context.Database.GetDbConnection().State == ConnectionState.Closed,
    "Canceled BeginTransactionAsync left the provider connection open.");
Require(await context.Items.CountAsync() >= 0, "Context was not reusable after canceled BeginTransactionAsync.");
Require(
    context.Database.GetDbConnection().State == ConnectionState.Closed,
    "Reuse after canceled BeginTransactionAsync left the provider connection open.");

using (var canceled = new CancellationTokenSource())
{
    canceled.Cancel();
    var observedCancellation = false;
    try
    {
        await context.Items.CountAsync(canceled.Token);
    }
    catch (OperationCanceledException)
    {
        observedCancellation = true;
    }

    Require(observedCancellation, "Pre-canceled query did not throw OperationCanceledException.");
}
Require(
    context.Database.GetDbConnection().State == ConnectionState.Closed,
    "Pre-canceled query left the provider connection open.");

using (var canceledOpen = new CancellationTokenSource())
{
    canceledOpen.Cancel();
    var observedCanceledOpen = false;
    try
    {
        await context.Database.OpenConnectionAsync(canceledOpen.Token);
    }
    catch (OperationCanceledException)
    {
        observedCanceledOpen = true;
    }

    Require(observedCanceledOpen, "Pre-canceled OpenConnectionAsync did not throw OperationCanceledException.");
}
Require(
    context.Database.GetDbConnection().State == ConnectionState.Closed,
    "Pre-canceled OpenConnectionAsync left the provider connection open.");

var slowReadSql = "SELECT 1 AS " + quote + "Value" + quote
    + " FROM (SELECT pg_sleep(5)) AS sleep_source";
using (var readCancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(150)))
{
    var observedInFlightReadCancellation = false;
    try
    {
        await context.Database.SqlQueryRaw<int>(slowReadSql).ToListAsync(readCancellation.Token);
    }
    catch (OperationCanceledException)
    {
        observedInFlightReadCancellation = true;
    }

    Require(observedInFlightReadCancellation, "In-flight read cancellation did not throw OperationCanceledException.");
}
Require(
    context.Database.GetDbConnection().State == ConnectionState.Closed,
    "In-flight read cancellation left the provider connection open.");
Require(await context.Items.CountAsync() >= 0, "Context was not reusable after in-flight read cancellation.");
Require(
    context.Database.GetDbConnection().State == ConnectionState.Closed,
    "Reuse after in-flight read cancellation left the provider connection open.");

var slowWriteMarker = "slow-write-" + Guid.NewGuid().ToString("N");
var slowWriteItem = new LiveItem { Name = slowWriteMarker, Score = 9m };
context.Items.Add(slowWriteItem);
await context.SaveChangesAsync();
context.ChangeTracker.Clear();
var slowWriteSql = "UPDATE " + quote + "OpenGaussProviderLiveItems" + quote
    + " SET " + quote + "Name" + quote + " = 'should-not-commit'"
    + " WHERE " + quote + "Id" + quote + " = " + slowWriteItem.Id
    + " AND (SELECT count(*) FROM (SELECT pg_sleep(5)) AS sleep_source) = 1";
using (var writeCancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(150)))
{
    var observedInFlightWriteCancellation = false;
    try
    {
        await context.Database.ExecuteSqlRawAsync(slowWriteSql, writeCancellation.Token);
    }
    catch (OperationCanceledException)
    {
        observedInFlightWriteCancellation = true;
    }

    Require(observedInFlightWriteCancellation, "In-flight write cancellation did not throw OperationCanceledException.");
}
Require(
    context.Database.GetDbConnection().State == ConnectionState.Closed,
    "In-flight write cancellation left the provider connection open.");
Require(
    await context.Items.AnyAsync(item => item.Id == slowWriteItem.Id && item.Name == slowWriteMarker),
    "Canceled write modified the row.");
Require(await context.Items.CountAsync() >= 1, "Context was not reusable after in-flight write cancellation.");
Require(
    await context.Items.Where(item => item.Id == slowWriteItem.Id).ExecuteDeleteAsync() == 1,
    "Cleanup after in-flight write cancellation did not delete the marker row.");
Console.WriteLine($"LIVE_CANCELLATION_OK mode={mode} preOpen=1 preQuery=1 inFlightRead=1 inFlightWrite=1 reusable=1");

var ambientOptions = new TransactionOptions
{
    IsolationLevel = System.Transactions.IsolationLevel.ReadCommitted,
    Timeout = TimeSpan.FromSeconds(30)
};
var ambientRollbackMarker = "ambient-rollback-" + Guid.NewGuid().ToString("N");
using (var scope = new TransactionScope(
           TransactionScopeOption.Required,
           ambientOptions,
           TransactionScopeAsyncFlowOption.Enabled))
{
    var ambientItem = new LiveItem { Name = ambientRollbackMarker, Score = 5m };
    context.Items.Add(ambientItem);
    await context.SaveChangesAsync();
    Require(ambientItem.Id > 0, "TransactionScope insert did not read back the serial key.");
}
context.ChangeTracker.Clear();
Require(
    !await context.Items.AnyAsync(i => i.Name == ambientRollbackMarker),
    "TransactionScope rollback left the row visible.");

var ambientCommitMarker = "ambient-commit-" + Guid.NewGuid().ToString("N");
using (var scope = new TransactionScope(
           TransactionScopeOption.Required,
           ambientOptions,
           TransactionScopeAsyncFlowOption.Enabled))
{
    var ambientItem = new LiveItem { Name = ambientCommitMarker, Score = 6m };
    context.Items.Add(ambientItem);
    await context.SaveChangesAsync();
    Require(ambientItem.Id > 0, "TransactionScope commit insert did not read back the serial key.");
    scope.Complete();
}
context.ChangeTracker.Clear();
Require(
    await context.Items.AnyAsync(i => i.Name == ambientCommitMarker),
    "TransactionScope commit did not persist the row.");
Require(
    context.Database.GetDbConnection().State == ConnectionState.Closed,
    "TransactionScope left the provider connection open.");

var designServices = new ServiceCollection();
designServices.AddLogging();
designServices.AddEntityFrameworkDesignTimeServices();
new OpenGaussDesignTimeServices().ConfigureDesignTimeServices(designServices);
using var designProvider = designServices.BuildServiceProvider();
var modelFactory = designProvider.GetRequiredService<IDatabaseModelFactory>();
var catalog = modelFactory.Create(
    connectionString,
    new DatabaseModelFactoryOptions(
        tables:
        [
            "gaussdb.OpenGaussProviderLiveItems",
            "gaussdb.OpenGaussProviderLiveTypedItems",
            "gaussdb.OpenGaussProviderLiveParents",
            "gaussdb.OpenGaussProviderLiveChildren"
        ],
        schemas: ["gaussdb"]));
Require(catalog.Tables.Count == 4, $"Reverse engineering found {catalog.Tables.Count} selected tables instead of 4.");
var catalogTyped = catalog.Tables.Single(table => table.Name == "OpenGaussProviderLiveTypedItems");
Require(
    catalogTyped.Columns.Any(column => column.Name == "Id" && column.ValueGenerated == ValueGenerated.OnAdd),
    "Reverse engineering did not preserve the serial key metadata.");
Require(
    catalogTyped.Columns.Any(column =>
        column.Name == "Numbers" && column.StoreType?.Contains("[]", StringComparison.Ordinal) == true),
    "Reverse engineering did not preserve the primitive array store type.");
var allCatalog = modelFactory.Create(connectionString, new DatabaseModelFactoryOptions());
Require(
    allCatalog.Tables.Any(table => table.Schema == "gaussdb" && table.Name == "OpenGaussProviderLiveItems"),
    "Unfiltered reverse engineering did not include the provider test table.");
Console.WriteLine(
    $"LIVE_CATALOG_OK mode={mode} selectedTables={catalog.Tables.Count} allTables={allCatalog.Tables.Count}");

var migrationOptions = new DbContextOptionsBuilder<LiveMigrationContext>()
    .UseOpenGauss(connectionString, builder => builder
        .CompatibilityMode(mode)
        .MigrationsHistoryTable("__LiveMigrationsHistory"))
    .Options;
await using var migrationContext = new LiveMigrationContext(migrationOptions);
var migrator = migrationContext.GetService<IMigrator>();
var migrationScript = migrator.GenerateScript(options: MigrationsSqlGenerationOptions.Idempotent);
Require(
    migrationScript.Contains("OpenGaussProviderLiveMigrated", StringComparison.Ordinal)
    && migrationScript.Contains("__LiveMigrationsHistory", StringComparison.Ordinal)
    && migrationScript.Contains("IF NOT EXISTS", StringComparison.Ordinal)
    && migrationScript.Contains("DO $EF$", StringComparison.Ordinal),
    "Idempotent migration script is missing expected openGauss guards or history SQL.");
await migrator.MigrateAsync();
var migrated = new LiveMigratedItem { Name = "migrated-" + Guid.NewGuid().ToString("N") };
migrationContext.Items.Add(migrated);
await migrationContext.SaveChangesAsync();
Require(migrated.Id > 0, "Migration-created serial key was not read back.");
Require(await migrationContext.Items.CountAsync() == 1, "Migrated table round-trip mismatch.");
Require(await HistoryCountAsync(migrationContext, quote) == 1, "Migration history did not record the applied migration.");
await migrator.MigrateAsync("0");
Require(await HistoryCountAsync(migrationContext, quote) == 0, "Migration history did not record the rollback.");
var tableDropped = false;
await using (var checkCommand = migrationContext.Database.GetDbConnection().CreateCommand())
{
    await migrationContext.Database.OpenConnectionAsync();
    try
    {
        checkCommand.CommandText = "SELECT 1 FROM " + quote + "OpenGaussProviderLiveMigrated" + quote;
        await checkCommand.ExecuteScalarAsync();
    }
    catch (DbException)
    {
        tableDropped = true;
    }
    finally
    {
        await migrationContext.Database.CloseConnectionAsync();
    }
}
Require(tableDropped, "Migration Down did not drop the migrated table.");
Console.WriteLine($"LIVE_MIGRATION_OK mode={mode} applied=1 rolledBack=1");

var sequenceOptions = new DbContextOptionsBuilder<LiveSequenceContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .Options;
await using var sequenceContext = new LiveSequenceContext(sequenceOptions);
await sequenceContext.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
var sequenceRollbackName = "sequence-rollback-" + Guid.NewGuid().ToString("N");
await using (var transaction = await sequenceContext.Database.BeginTransactionAsync())
{
    var rolledBack = new LiveSequenceItem { Name = sequenceRollbackName };
    sequenceContext.Items.Add(rolledBack);
    await sequenceContext.SaveChangesAsync();
    Require(rolledBack.Id > 0, "Sequence default did not assign a positive rollback key.");
    await transaction.RollbackAsync();
    sequenceContext.ChangeTracker.Clear();
    Require(
        !await sequenceContext.Items.AnyAsync(item => item.Name == sequenceRollbackName),
        "Sequence transaction rollback left the row visible.");
}

var sequenceCommitName = "sequence-commit-" + Guid.NewGuid().ToString("N");
var committed = new LiveSequenceItem { Name = sequenceCommitName };
sequenceContext.Items.Add(committed);
await sequenceContext.SaveChangesAsync();
Require(committed.Id > 0, "Sequence default did not assign a positive commit key.");
Require(await sequenceContext.Items.CountAsync() == 1, "Sequence committed table count mismatch.");
Console.WriteLine($"LIVE_SEQUENCE_OK mode={mode} explicit=1 rollback=1 commit=1");

var defaultLogs = new List<string>();
var defaultLogOptions = new DbContextOptionsBuilder<LiveContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .LogTo(line => defaultLogs.Add(line))
    .Options;
await using var defaultLogContext = new LiveContext(defaultLogOptions);
Require(
    !defaultLogContext.GetService<IDbContextOptions>()
        .FindExtension<CoreOptionsExtension>()!
        .IsSensitiveDataLoggingEnabled,
    "Sensitive data logging must be disabled by default.");
var defaultLogSecret = "log-secret-" + Guid.NewGuid().ToString("N");
Require(
    await defaultLogContext.Items.CountAsync(item => item.Name == defaultLogSecret) == 0,
    "Default logging query returned an unexpected match.");
Require(defaultLogs.Count > 0, "Default logging captured no messages.");
Require(
    !defaultLogs.Any(line => line.Contains(defaultLogSecret, StringComparison.Ordinal)),
    "Default EF logs leaked a parameter value.");
var connectorPassword = new OpenGaussConnectionStringBuilder(connectionString).Password;
if (!string.IsNullOrEmpty(connectorPassword))
{
    Require(
        !defaultLogs.Any(line => line.Contains(connectorPassword, StringComparison.Ordinal)),
        "Default EF logs leaked the connection password.");
}
Require(
    defaultLogContext.Database.GetDbConnection().State == ConnectionState.Closed,
    "Default logging query left the provider connection open.");

var sensitiveLogs = new List<string>();
var sensitiveSecret = "sensitive-log-" + Guid.NewGuid().ToString("N");
var sensitiveLogOptions = new DbContextOptionsBuilder<LiveContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .LogTo(line => sensitiveLogs.Add(line))
    .EnableSensitiveDataLogging()
    .Options;
await using var sensitiveLogContext = new LiveContext(sensitiveLogOptions);
Require(
    await sensitiveLogContext.Items.CountAsync(item => item.Name == sensitiveSecret) == 0,
    "Sensitive logging query returned an unexpected match.");
Require(
    sensitiveLogs.Any(line => line.Contains(sensitiveSecret, StringComparison.Ordinal)),
    "EnableSensitiveDataLogging did not delegate parameter logging to EF Core.");

var interceptor = new LiveCommandInterceptor();
var interceptorOptions = new DbContextOptionsBuilder<LiveContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .AddInterceptors(interceptor)
    .Options;
await using var interceptorContext = new LiveContext(interceptorOptions);
Require(await interceptorContext.Items.CountAsync() >= 0, "Async interceptor query returned an unexpected negative count.");
Require(interceptor.ReaderAsyncCalls > 0, "Async reader interceptor was not invoked.");
Require(interceptorContext.Items.Count() >= 0, "Sync interceptor query returned an unexpected negative count.");
Require(interceptor.ReaderSyncCalls > 0, "Sync reader interceptor was not invoked.");
var syncDeleteMarker = "no-match-sync-" + Guid.NewGuid().ToString("N");
Require(
    interceptorContext.Items.Where(item => item.Name == syncDeleteMarker).ExecuteDelete() == 0,
    "Sync interceptor delete affected unexpected rows.");
Require(interceptor.NonQuerySyncCalls > 0, "Sync non-query interceptor was not invoked.");
var asyncDeleteMarker = "no-match-async-" + Guid.NewGuid().ToString("N");
Require(
    await interceptorContext.Items.Where(item => item.Name == asyncDeleteMarker).ExecuteDeleteAsync() == 0,
    "Async interceptor delete affected unexpected rows.");
Require(interceptor.NonQueryAsyncCalls > 0, "Async non-query interceptor was not invoked.");
Require(
    interceptorContext.Database.GetDbConnection().State == ConnectionState.Closed,
    "Interceptor commands left the provider connection open.");
Console.WriteLine(
    $"LIVE_DIAGNOSTICS_OK mode={mode} defaultLogSafe=1 sensitive=1 readerSync={interceptor.ReaderSyncCalls} readerAsync={interceptor.ReaderAsyncCalls} nonQuerySync={interceptor.NonQuerySyncCalls} nonQueryAsync={interceptor.NonQueryAsyncCalls}");

var graphOptions = new DbContextOptionsBuilder<LiveGraphContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .Options;
await using var graphContext = new LiveGraphContext(graphOptions);
await graphContext.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
var graphCheckConnection = graphContext.Database.GetDbConnection();
await graphContext.Database.OpenConnectionAsync();
try
{
    await using var checkConstraint = graphCheckConnection.CreateCommand();
    checkConstraint.CommandText = "ALTER TABLE " + quote + "OpenGaussProviderLiveGraphParents" + quote
        + " ADD CONSTRAINT " + quote + "CK_OpenGaussProviderLiveGraphParents_Name" + quote
        + " CHECK (length(name) >= 3)";
    await checkConstraint.ExecuteNonQueryAsync();
}
finally
{
    await graphContext.Database.CloseConnectionAsync();
}

var graphParent = new LiveGraphParent
{
    Name = "graph-parent-" + Guid.NewGuid().ToString("N"),
    Children =
    [
        new LiveGraphChild { Label = "child-a-" + Guid.NewGuid().ToString("N") },
        new LiveGraphChild { Label = "child-b-" + Guid.NewGuid().ToString("N") }
    ]
};
var graphTagOne = new LiveGraphTag { Name = "tag-one-" + Guid.NewGuid().ToString("N") };
var graphTagTwo = new LiveGraphTag { Name = "tag-two-" + Guid.NewGuid().ToString("N") };
var graphItem = new LiveGraphItem
{
    Name = "graph-item-" + Guid.NewGuid().ToString("N"),
    ItemTags =
    [
        new LiveGraphItemTag { Tag = graphTagOne },
        new LiveGraphItemTag { Tag = graphTagTwo }
    ]
};
graphContext.AddRange(graphParent, graphItem);
await graphContext.SaveChangesAsync();
Require(
    graphParent.Id > 0 && graphParent.Children.All(child => child.Id > 0),
    "Graph insert did not assign parent/child keys.");
Require(
    graphItem.Id > 0 && graphTagOne.Id > 0 && graphTagTwo.Id > 0,
    "Many-to-many insert did not assign entity keys.");
Require(await graphContext.ItemTags.CountAsync() == 2, "Many-to-many insert did not persist two links.");

var removedChild = graphParent.Children.Single(child => child.Label.StartsWith("child-b-", StringComparison.Ordinal));
graphParent.Name += "-updated";
graphParent.Children.Remove(removedChild);
graphParent.Children.Add(new LiveGraphChild { Label = "child-c-" + Guid.NewGuid().ToString("N") });
graphItem.Name += "-updated";
var removedLink = graphItem.ItemTags.Single(link => link.TagId == graphTagOne.Id || link.Tag == graphTagOne);
graphItem.ItemTags.Remove(removedLink);
var graphTagThree = new LiveGraphTag { Name = "tag-three-" + Guid.NewGuid().ToString("N") };
graphItem.ItemTags.Add(new LiveGraphItemTag { Tag = graphTagThree });
await graphContext.SaveChangesAsync();
graphContext.ChangeTracker.Clear();

var loadedGraphParent = await graphContext.Parents
    .Include(parent => parent.Children)
    .SingleAsync(parent => parent.Id == graphParent.Id);
Require(
    loadedGraphParent.Name.EndsWith("-updated", StringComparison.Ordinal),
    "Mixed save did not update the parent.");
Require(
    loadedGraphParent.Children.Count == 2
    && loadedGraphParent.Children.All(child => !child.Label.StartsWith("child-b-", StringComparison.Ordinal))
    && loadedGraphParent.Children.Any(child => child.Label.StartsWith("child-c-", StringComparison.Ordinal)),
    "Mixed save did not orphan-delete and insert the expected children.");
var loadedGraphItem = await graphContext.Items
    .Include(item => item.ItemTags)
    .ThenInclude(link => link.Tag)
    .SingleAsync(item => item.Id == graphItem.Id);
Require(
    loadedGraphItem.Name.EndsWith("-updated", StringComparison.Ordinal),
    "Mixed save did not update the many-to-many owner.");
Require(
    loadedGraphItem.ItemTags.Count == 2
    && loadedGraphItem.ItemTags.Any(link => link.Tag.Name.StartsWith("tag-two-", StringComparison.Ordinal))
    && loadedGraphItem.ItemTags.Any(link => link.Tag.Name.StartsWith("tag-three-", StringComparison.Ordinal)),
    "Mixed save did not update many-to-many links.");
Require(
    !await graphContext.Children.AnyAsync(child => child.Id == removedChild.Id),
    "Orphan delete left the removed child row.");
Require(
    await graphContext.Tags.CountAsync() == 3,
    "Mixed save inserted or deleted the wrong number of tags.");

await using (var constraintTransaction = await graphContext.Database.BeginTransactionAsync())
{
    graphContext.Parents.Add(new LiveGraphParent { Name = "x" });
    DbUpdateException? constraintFailure = null;
    try
    {
        await graphContext.SaveChangesAsync();
    }
    catch (DbUpdateException caught)
    {
        constraintFailure = caught;
    }

    Require(constraintFailure is not null, "Check constraint failure did not raise DbUpdateException.");
    Require(constraintFailure!.Entries.Count == 1, "Check constraint DbUpdateException entries mismatch.");
    Require(
        ContainsSqlState(constraintFailure, "23514"),
        "Check constraint failure did not preserve connector SQLSTATE 23514.");
    await constraintTransaction.RollbackAsync();
    graphContext.ChangeTracker.Clear();
    Require(
        await graphContext.Parents.CountAsync() == 1,
        "Rollback after check constraint failure left an unexpected parent row.");
}
Require(
    graphContext.Database.GetDbConnection().State == ConnectionState.Closed,
    "Graph scenario left the provider connection open.");
Console.WriteLine($"LIVE_GRAPH_OK mode={mode} orphan=1 manyToMany=1 mixed=1 check=1");

var retryInterceptor = new TransientFailureInterceptor();
var retryOptions = new DbContextOptionsBuilder<LiveContext>()
    .UseOpenGauss(
        connectionString,
        builder => builder
            .CompatibilityMode(mode)
            .EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromMilliseconds(10)))
    .AddInterceptors(retryInterceptor)
    .Options;
await using (var retryContext = new LiveContext(retryOptions))
{
    var retryCount = await retryContext.Items.CountAsync();
    Require(
        retryInterceptor.Attempts == 2,
        "Retrying execution strategy did not retry a transient failure exactly once.");
    Require(retryCount >= 0, "Retried live query returned an invalid count.");
    Console.WriteLine(
        $"LIVE_RETRY_OK mode={mode} attempts={retryInterceptor.Attempts} retried=1");
}

var permissionConnectionString = Environment.GetEnvironmentVariable("OPENGAUSS_TEST_PERMISSION_CONNECTION_STRING");
if (string.IsNullOrWhiteSpace(permissionConnectionString))
{
    liveSkips++;
    Console.WriteLine($"LIVE_PERMISSION_SKIPPED mode={mode}");
}
else
{
    var permissionOptions = new DbContextOptionsBuilder<LiveContext>()
        .UseOpenGauss(permissionConnectionString, builder => builder.CompatibilityMode(OpenGaussCompatibilityMode.PG))
        .Options;
    await using var permissionContext = new LiveContext(permissionOptions);
    var permissionCreator = permissionContext.GetService<IRelationalDatabaseCreator>();
    Require(await permissionCreator.ExistsAsync(), "ExistsAsync returned false for the restricted-permission database.");
    Require(
        await permissionContext.Database.CanConnectAsync(),
        "CanConnectAsync returned false for the restricted-permission database.");
    Require(
        !await permissionCreator.HasTablesAsync(),
        "HasTablesAsync returned true for the empty restricted-permission database.");
    Exception? permissionFailure = null;
    try
    {
        await permissionContext.Database.EnsureCreatedAsync();
    }
    catch (Exception exception)
    {
        permissionFailure = exception;
    }
    Require(permissionFailure is not null, "EnsureCreatedAsync did not fail without table-creation permission.");
    Require(
        ContainsSqlState(permissionFailure!, "42501"),
        "Permission failure did not preserve SQLSTATE 42501.");
    Require(!await permissionCreator.HasTablesAsync(), "Permission failure left tables behind.");
    Require(
        permissionContext.Database.GetDbConnection().State == ConnectionState.Closed,
        "Permission failure left the connection open.");
    Console.WriteLine($"LIVE_PERMISSION_OK mode={mode} canConnect=1 createRejected=1 state=42501 cleanup=1");
}

var deleteConnectionString = Environment.GetEnvironmentVariable("OPENGAUSS_TEST_DELETE_CONNECTION_STRING");
if (string.IsNullOrWhiteSpace(deleteConnectionString))
{
    liveSkips++;
    Console.WriteLine($"LIVE_DELETE_SKIPPED mode={mode}");
}
else
{
    var deleteOptions = new DbContextOptionsBuilder<LiveContext>()
        .UseOpenGauss(deleteConnectionString, builder => builder.CompatibilityMode(OpenGaussCompatibilityMode.PG))
        .Options;
    await using var deleteContext = new LiveContext(deleteOptions);
    var deleteCreator = deleteContext.GetService<IRelationalDatabaseCreator>();
    Require(await deleteCreator.ExistsAsync(), "ExistsAsync returned false for the dedicated delete database.");
    Require(
        await deleteContext.Database.EnsureDeletedAsync(),
        "EnsureDeletedAsync returned false for the dedicated delete database.");
    Require(
        !await deleteCreator.ExistsAsync(),
        "EnsureDeletedAsync did not drop the dedicated delete database.");
    Require(
        !await deleteContext.Database.EnsureDeletedAsync(),
        "Second EnsureDeletedAsync returned true for an already deleted database.");
    Require(
        deleteContext.Database.GetDbConnection().State == ConnectionState.Closed,
        "EnsureDeletedAsync left the connection open.");
    Console.WriteLine($"LIVE_DELETE_OK mode={mode} existsBefore=1 dropped=1 idempotent=1 cleanup=1");
}

var connection = context.Database.GetDbConnection();
if (connection.State != ConnectionState.Open)
{
    await connection.OpenAsync();
}
var serverVersion = connection.ServerVersion;
await connection.CloseAsync();
Console.WriteLine(
    $"LIVE_TESTS_OK mode={mode} provider={context.Database.ProviderName} ef={typeof(DbContext).Assembly.GetName().Version} connector={typeof(OpenGaussConnection).Assembly.GetName().Version} runtime={Environment.Version} os={Environment.OSVersion} server={serverVersion} passed={liveChecks} failed=0 skipped={liveSkips}");

void Require(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }

    liveChecks++;
}

static bool ContainsUniqueViolation(Exception exception)
    => ContainsSqlState(exception, "23505");

static bool ContainsSqlState(Exception exception, string sqlState)
{
    for (Exception? current = exception; current is not null; current = current.InnerException)
    {
        if (current is DbException dbException
            && string.Equals(dbException.SqlState, sqlState, StringComparison.Ordinal))
        {
            return true;
        }
    }

    return false;
}

static async Task<int> HistoryCountAsync(LiveMigrationContext context, string quote)
{
    var sql = "SELECT count(*) AS " + quote + "Value" + quote
        + " FROM " + quote + "__LiveMigrationsHistory" + quote;
    return await context.Database.SqlQueryRaw<int>(sql).SingleAsync();
}

public sealed class LiveContext(DbContextOptions<LiveContext> options) : DbContext(options)
{
    public DbSet<LiveItem> Items => Set<LiveItem>();
    public DbSet<LiveTypedItem> TypedItems => Set<LiveTypedItem>();
    public DbSet<LiveParent> Parents => Set<LiveParent>();
    public DbSet<LiveChild> Children => Set<LiveChild>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LiveItem>().ToTable("OpenGaussProviderLiveItems");
        modelBuilder.Entity<LiveItem>().Property(item => item.Name).HasMaxLength(120);
        modelBuilder.Entity<LiveItem>().HasIndex(item => item.Name).IsUnique();
        modelBuilder.Entity<LiveTypedItem>().ToTable("OpenGaussProviderLiveTypedItems");
        modelBuilder.Entity<LiveTypedItem>().Property(item => item.Name).HasMaxLength(160);
        modelBuilder.Entity<LiveParent>().ToTable("OpenGaussProviderLiveParents");
        modelBuilder.Entity<LiveChild>().ToTable("OpenGaussProviderLiveChildren");
    }
}

public sealed class LiveItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Score { get; set; }
}

public sealed class LiveTypedItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Note { get; set; }
    public decimal Amount { get; set; }
    public bool Active { get; set; }
    public DateTime Created { get; set; }
    public DateTimeOffset Updated { get; set; }
    public DateOnly Day { get; set; }
    public TimeOnly At { get; set; }
    public TimeSpan Duration { get; set; }
    public Guid Key { get; set; }
    public int[] Numbers { get; set; } = [];
    public string[] Tags { get; set; } = [];
    public byte[]? Payload { get; set; }
}

public sealed class LiveParent
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<LiveChild> Children { get; set; } = [];
}

public sealed class LiveChild
{
    public int Id { get; set; }
    public int ParentId { get; set; }
    public string Label { get; set; } = string.Empty;
    public LiveParent Parent { get; set; } = null!;
}

public sealed class LiveSequenceContext(DbContextOptions<LiveSequenceContext> options) : DbContext(options)
{
    public DbSet<LiveSequenceItem> Items => Set<LiveSequenceItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>("live_sequence_seq", "gaussdb")
            .StartsAt(1)
            .IncrementsBy(1);
        modelBuilder.Entity<LiveSequenceItem>(entity =>
        {
            entity.ToTable("OpenGaussProviderLiveSequenceItems", "gaussdb");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id)
                .HasDefaultValueSql("nextval('gaussdb.live_sequence_seq')")
                .ValueGeneratedOnAdd();
            entity.Property(item => item.Name).HasMaxLength(120);
        });
    }
}

public sealed class LiveSequenceItem
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public sealed class SeedingContext(DbContextOptions<SeedingContext> options) : DbContext(options)
{
    public DbSet<SeededItem> SeedItems => Set<SeededItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SeededItem>().ToTable("OpenGaussProviderLiveSeedingItems");
        modelBuilder.Entity<SeededItem>().Property(item => item.Name).HasMaxLength(120);
    }
}

public sealed class SeededItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public sealed class LiveCommandInterceptor : DbCommandInterceptor
{
    public int ReaderSyncCalls { get; private set; }
    public int ReaderAsyncCalls { get; private set; }
    public int NonQuerySyncCalls { get; private set; }
    public int NonQueryAsyncCalls { get; private set; }

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        ReaderSyncCalls++;
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        ReaderAsyncCalls++;
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result)
    {
        NonQuerySyncCalls++;
        return result;
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        NonQueryAsyncCalls++;
        return ValueTask.FromResult(result);
    }
}

public sealed class TransientFailureInterceptor : DbCommandInterceptor
{
    private int _remainingFailures = 1;

    public int Attempts { get; private set; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Attempts++;
        if (Interlocked.Exchange(ref _remainingFailures, 0) == 1)
        {
            throw new OpenGaussException(
                "Simulated transient openGauss failure for live retry coverage.",
                new IOException("Simulated transient network failure."));
        }

        return ValueTask.FromResult(result);
    }
}

public sealed class LiveGraphContext(DbContextOptions<LiveGraphContext> options) : DbContext(options)
{
    public DbSet<LiveGraphParent> Parents => Set<LiveGraphParent>();
    public DbSet<LiveGraphChild> Children => Set<LiveGraphChild>();
    public DbSet<LiveGraphItem> Items => Set<LiveGraphItem>();
    public DbSet<LiveGraphTag> Tags => Set<LiveGraphTag>();
    public DbSet<LiveGraphItemTag> ItemTags => Set<LiveGraphItemTag>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LiveGraphParent>(entity =>
        {
            entity.ToTable("OpenGaussProviderLiveGraphParents");
            entity.Property(parent => parent.Name).HasColumnName("name").HasMaxLength(120);
            entity.HasMany(parent => parent.Children)
                .WithOne(child => child.Parent)
                .HasForeignKey(child => child.ParentId);
        });
        modelBuilder.Entity<LiveGraphChild>(entity =>
        {
            entity.ToTable("OpenGaussProviderLiveGraphChildren");
            entity.Property(child => child.Label).HasMaxLength(120);
        });
        modelBuilder.Entity<LiveGraphItem>(entity =>
        {
            entity.ToTable("OpenGaussProviderLiveGraphItems");
            entity.Property(item => item.Name).HasMaxLength(120);
        });
        modelBuilder.Entity<LiveGraphTag>(entity =>
        {
            entity.ToTable("OpenGaussProviderLiveGraphTags");
            entity.Property(tag => tag.Name).HasMaxLength(120);
        });
        modelBuilder.Entity<LiveGraphItemTag>(entity =>
        {
            entity.ToTable("OpenGaussProviderLiveGraphItemTags");
            entity.HasKey(link => new { link.ItemId, link.TagId });
            entity.HasOne(link => link.Item)
                .WithMany(item => item.ItemTags)
                .HasForeignKey(link => link.ItemId);
            entity.HasOne(link => link.Tag)
                .WithMany(tag => tag.ItemTags)
                .HasForeignKey(link => link.TagId);
        });
    }
}

public sealed class LiveGraphParent
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<LiveGraphChild> Children { get; set; } = [];
}

public sealed class LiveGraphChild
{
    public int Id { get; set; }
    public int ParentId { get; set; }
    public string Label { get; set; } = string.Empty;
    public LiveGraphParent Parent { get; set; } = null!;
}

public sealed class LiveGraphItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<LiveGraphItemTag> ItemTags { get; set; } = [];
}

public sealed class LiveGraphTag
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<LiveGraphItemTag> ItemTags { get; set; } = [];
}

public sealed class LiveGraphItemTag
{
    public int ItemId { get; set; }
    public int TagId { get; set; }
    public LiveGraphItem Item { get; set; } = null!;
    public LiveGraphTag Tag { get; set; } = null!;
}

public sealed class LiveMigratedItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public sealed class LiveMigrationContext(DbContextOptions<LiveMigrationContext> options) : DbContext(options)
{
    public DbSet<LiveMigratedItem> Items => Set<LiveMigratedItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LiveMigratedItem>()
            .ToTable("OpenGaussProviderLiveMigrated")
            .Property(item => item.Name)
            .HasMaxLength(120);
    }
}

[DbContext(typeof(LiveMigrationContext))]
[Migration("20261222_01_LiveMigrationScenario")]
public sealed class LiveMigrationScenario : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.CreateTable(
            name: "OpenGaussProviderLiveMigrated",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("OpenGauss:ValueGenerationStrategy", "SerialColumn"),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
            },
            constraints: table => table.PrimaryKey(
                name: "PK_OpenGaussProviderLiveMigrated",
                columns: key => key.Id));

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "OpenGaussProviderLiveMigrated");
}
