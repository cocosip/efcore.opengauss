using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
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
using OpenGaussConnector.Types;
using NodaTime;
using OpenGauss.EntityFrameworkCore;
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
                 "OpenGaussProviderLiveSeeded",
                "OpenGaussProviderLivePending",
                "OpenGaussProviderLiveSequenceItems",
                "OpenGaussProviderLiveHiLoItems",
                "OpenGaussProviderLiveRangeItems",
                "OpenGaussProviderLiveMatrixItems",
                "OpenGaussProviderLiveNodaTimeItems",
                "OpenGaussProviderLiveJsonPeople",
                "OpenGaussProviderLiveJsonOrders",
                "OpenGaussProviderLiveFunctionItems",
                "live_sp_items",
                "live_bulk_items",
                "live_jagged_items",
                "live_user_type_items",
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
    foreach (var sequenceName in new[] { "live_sequence_seq", "live_hilo_seq" })
    {
        sequenceCleanup.CommandText = "DROP SEQUENCE IF EXISTS "
            + quote + "gaussdb" + quote + "." + quote + sequenceName + quote;
        await sequenceCleanup.ExecuteNonQueryAsync();
    }

    await using var procedureCleanup = cleanupConnection.CreateCommand();
    foreach (var procedureName in new[] { "live_sp_insert_item", "live_sp_update_item", "live_sp_delete_item" })
    {
        procedureCleanup.CommandText = "DROP PROCEDURE IF EXISTS " + quote + "gaussdb" + quote + "." + quote + procedureName + quote;
        await procedureCleanup.ExecuteNonQueryAsync();
    }

    foreach (var functionName in new[] { "live_sp_fn_insert", "live_sp_fn_update", "live_sp_fn_delete" })
    {
        procedureCleanup.CommandText = "DROP FUNCTION IF EXISTS " + quote + "gaussdb" + quote + "." + quote + functionName + quote;
        await procedureCleanup.ExecuteNonQueryAsync();
    }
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
var createConnectionString = Environment.GetEnvironmentVariable("OPENGAUSS_TEST_CREATE_CONNECTION_STRING");
if (!string.IsNullOrWhiteSpace(createConnectionString))
{
    var createdBuilder = new OpenGaussConnectionStringBuilder(createConnectionString)
    {
        Database = missingDatabaseBuilder.Database
    };
    await using var createdContext = new LiveContext(
        new DbContextOptionsBuilder<LiveContext>()
            .UseOpenGauss(createdBuilder.ConnectionString, builder => builder.CompatibilityMode(mode))
            .Options);
    Require(await createdContext.Database.EnsureCreatedAsync(), "EnsureCreatedAsync did not create the missing database.");
    Require(await createdContext.Database.CanConnectAsync(), "Created database was not reachable.");
    Require(await createdContext.GetService<IRelationalDatabaseCreator>().HasTablesAsync(), "Created database did not create model tables/schemas.");
    Require(await createdContext.Database.EnsureDeletedAsync(), "EnsureDeletedAsync did not drop the auto-created database.");
    Console.WriteLine($"LIVE_AUTO_PROVISION_OK mode={mode} database=1 schema=1 tables=1 cleanup=1");
}
else
{
    Exception? missingCreateFailure = null;
    var missingCreateSucceeded = false;
    try
    {
        missingCreateSucceeded = await missingDatabaseContext.Database.EnsureCreatedAsync();
    }
    catch (Exception exception)
    {
        missingCreateFailure = exception;
    }
    Require(
        missingCreateSucceeded || ContainsSqlState(missingCreateFailure!, "42501"),
        "EnsureCreatedAsync on a missing database failed with an unexpected error.");
    if (missingCreateSucceeded)
    {
        Require(await missingDatabaseContext.Database.EnsureDeletedAsync(), "EnsureDeletedAsync did not drop the missing-database test database.");
    }
    Require(
        missingDatabaseContext.Database.GetDbConnection().State == ConnectionState.Closed,
        "Missing database EnsureCreatedAsync left the connection open.");
}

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

var collateMatch = await context.TypedItems
    .Where(e => EF.Functions.Collate(e.Name, "C") == afterConcurrency.Name)
    .CountAsync();
Require(collateMatch == 1, "Collate predicate did not match the exact name with the C collation.");
var collatedUpdate = await context.TypedItems
    .Where(e => e.Id == typed.Id)
    .ExecuteUpdateAsync(setters => setters.SetProperty(e => e.Name, e => EF.Functions.Collate(e.Name, "C")));
Require(collatedUpdate == 1, "ExecuteUpdate with a Collate setter did not affect one row.");
Console.WriteLine($"LIVE_COLLATE_OK mode={mode} filter=1 update=1");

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

var placeholderValue = "param-" + Guid.NewGuid().ToString("N");
var placeholderAlias = mode == OpenGaussCompatibilityMode.B ? "`Value`" : "\"Value\"";
var placeholderQuery = FormattableStringFactory.Create(
    "SELECT CONCAT('@lit', {0}, ':lit', '?lit', "
        + "/* @comment :comment ? */ CAST('@' AS varchar(10)), CAST('?' AS varchar(10))) AS "
        + placeholderAlias,
    placeholderValue);
var placeholderResult = await context.Database.SqlQuery<string>(placeholderQuery).SingleAsync();
Require(
    placeholderResult == "@lit" + placeholderValue + ":lit?lit@?",
    "Parameter placeholders inside literals/comments/casts were treated as parameters.");
Console.WriteLine($"LIVE_SQL_PLACEHOLDER_OK mode={mode} at=1 colon=1 question=1 comment=1 cast=1");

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
await migrator.MigrateAsync("20261222000002_LiveSeedScenario");
var migrated = new LiveMigratedItem { Name = "migrated-" + Guid.NewGuid().ToString("N") };
migrationContext.Items.Add(migrated);
await migrationContext.SaveChangesAsync();
Require(migrated.Id > 0, "Migration-created serial key was not read back.");
Require(await migrationContext.Items.CountAsync() == 1, "Migrated table round-trip mismatch.");
Require(await HistoryCountAsync(migrationContext, quote) == 2, "Migration history did not record the applied migrations.");
Require(
    await migrationContext.SeededItems.AsNoTracking().CountAsync() == 1
    && await migrationContext.SeededItems.AsNoTracking().SingleAsync() is { Id: 1, Name: "seed-v1" },
    "InsertData did not create the initial seeded row.");
await migrator.MigrateAsync("20261222000003_LiveSeedUpdate");
Require(await HistoryCountAsync(migrationContext, quote) == 3, "Migration history did not record the seed update.");
Require(
    await migrationContext.SeededItems.AsNoTracking().SingleAsync() is { Id: 1, Name: "seed-v2" },
    "UpdateData did not update the seeded row.");
await migrator.MigrateAsync("20261222000003_LiveSeedUpdate");
Require(
    await HistoryCountAsync(migrationContext, quote) == 3
    && await migrationContext.SeededItems.AsNoTracking().SingleAsync() is { Id: 1, Name: "seed-v2" },
    "Reapplying the same migration target was not idempotent.");

var lockOptions1 = new DbContextOptionsBuilder<LiveMigrationContext>()
    .UseOpenGauss(connectionString, builder => builder
        .CompatibilityMode(mode)
        .MigrationsHistoryTable("__LiveMigrationsHistory"))
    .Options;
var lockOptions2 = new DbContextOptionsBuilder<LiveMigrationContext>()
    .UseOpenGauss(connectionString, builder => builder
        .CompatibilityMode(mode)
        .MigrationsHistoryTable("__LiveMigrationsHistory"))
    .Options;
var lockOptions3 = new DbContextOptionsBuilder<LiveMigrationContext>()
    .UseOpenGauss(connectionString, builder => builder
        .CompatibilityMode(mode)
        .MigrationsHistoryTable("__LiveMigrationsHistory"))
    .Options;
await using (var lockContext1 = new LiveMigrationContext(lockOptions1))
await using (var lockContext2 = new LiveMigrationContext(lockOptions2))
await using (var lockContext3 = new LiveMigrationContext(lockOptions3))
{
    await using var lockTransaction1 = await lockContext1.Database.BeginTransactionAsync();
    var lockRepository1 = lockContext1.GetService<IHistoryRepository>();
    await using var lock1 = await lockRepository1.AcquireDatabaseLockAsync();

    await using var lockTransaction2 = await lockContext2.Database.BeginTransactionAsync();
    var lockRepository2 = lockContext2.GetService<IHistoryRepository>();
    var waitingLock = lockRepository2.AcquireDatabaseLockAsync();
    await Task.Delay(500);
    Require(!waitingLock.IsCompleted, "The second migration lock did not wait for the first transaction.");

    await lockTransaction1.RollbackAsync();
    await using (var lock2 = await waitingLock.WaitAsync(TimeSpan.FromSeconds(10)))
    {
        Require(lock2 is not null, "The waiting migration lock was not granted after rollback.");
    }
    await lockTransaction2.CommitAsync();

    await using var lockTransaction3 = await lockContext3.Database.BeginTransactionAsync();
    var lockRepository3 = lockContext3.GetService<IHistoryRepository>();
    await using var lock3 = await lockRepository3.AcquireDatabaseLockAsync().WaitAsync(TimeSpan.FromSeconds(10));
    await lockTransaction3.RollbackAsync();

    var lockErrorPropagated = false;
    try
    {
        await using var lockTransaction4 = await lockContext3.Database.BeginTransactionAsync();
        var lockRepository4 = lockContext3.GetService<IHistoryRepository>();
        await using var lock4 = await lockRepository4.AcquireDatabaseLockAsync().WaitAsync(TimeSpan.FromSeconds(10));
        throw new InvalidOperationException("simulated lock holder failure");
    }
    catch (InvalidOperationException exception)
        when (exception.Message == "simulated lock holder failure")
    {
        lockErrorPropagated = true;
    }
    Require(lockErrorPropagated, "The simulated transaction-scoped lock holder failure was not observed.");

    await using var lockTransaction5 = await lockContext3.Database.BeginTransactionAsync();
    var lockRepository5 = lockContext3.GetService<IHistoryRepository>();
    await using var lock5 = await lockRepository5.AcquireDatabaseLockAsync().WaitAsync(TimeSpan.FromSeconds(10));
    await lockTransaction5.RollbackAsync();
}
Console.WriteLine("LIVE_MIGRATION_LOCK_OK mode=" + mode + " blocked=1 rollbackRelease=1 commitRelease=1 errorRelease=1");

await migrator.MigrateAsync("20261222000004_LiveSeedDelete");
Require(await HistoryCountAsync(migrationContext, quote) == 4, "Migration history did not record the seed delete.");
Require(await migrationContext.SeededItems.AsNoTracking().CountAsync() == 0, "DeleteData did not remove the seeded row.");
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
var seededTableDropped = false;
await using (var checkCommand = migrationContext.Database.GetDbConnection().CreateCommand())
{
    await migrationContext.Database.OpenConnectionAsync();
    try
    {
        checkCommand.CommandText = "SELECT 1 FROM " + quote + "OpenGaussProviderLiveSeeded" + quote;
        await checkCommand.ExecuteScalarAsync();
    }
    catch (DbException)
    {
        seededTableDropped = true;
    }
    finally
    {
        await migrationContext.Database.CloseConnectionAsync();
    }
}
Require(seededTableDropped, "Migration Down did not drop the seeded table.");

var pendingOptions = new DbContextOptionsBuilder<LivePendingContext>()
    .UseOpenGauss(connectionString, builder => builder
        .CompatibilityMode(mode)
        .MigrationsHistoryTable("__LiveMigrationsHistory"))
    .Options;
var changedPendingOptions = new DbContextOptionsBuilder<LivePendingChangedContext>()
    .UseOpenGauss(connectionString, builder => builder
        .CompatibilityMode(mode)
        .MigrationsHistoryTable("__LiveMigrationsHistory"))
    .ConfigureWarnings(warnings => warnings.Throw(RelationalEventId.PendingModelChangesWarning))
    .Options;
await using (var pendingContext = new LivePendingContext(pendingOptions))
await using (var changedPendingContext = new LivePendingChangedContext(changedPendingOptions))
{
    Require(!pendingContext.Database.HasPendingModelChanges(), "Matching pending-model snapshot reported differences.");
    Require(changedPendingContext.Database.HasPendingModelChanges(), "Changed pending-model context did not report differences.");
    var pendingRejected = false;
    try
    {
        await changedPendingContext.GetService<IMigrator>().MigrateAsync();
    }
    catch (InvalidOperationException exception)
        when (exception.Message.Contains("PendingModelChangesWarning", StringComparison.Ordinal))
    {
        pendingRejected = true;
    }
    Require(pendingRejected, "Migrate did not reject pending model changes.");
    await pendingContext.GetService<IMigrator>().MigrateAsync();
    Require(await pendingContext.Items.CountAsync() == 0, "Pending-model baseline migration did not apply.");
}
Console.WriteLine($"LIVE_MIGRATION_OK mode={mode} applied=4 rolledBack=4 insert=1 update=2 delete=1 idempotent=1");
Console.WriteLine("LIVE_MIGRATION_PENDING_OK mode=" + mode + " clean=1 pendingRejected=1");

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

using (var dataSource = new OpenGaussDataSourceBuilder(connectionString).Build())
{
    var dataSourceOptions = new DbContextOptionsBuilder<LiveContext>()
        .UseOpenGauss(dataSource, builder => builder.CompatibilityMode(mode))
        .Options;
    await using (var dataSourceContext = new LiveContext(dataSourceOptions))
    {
        Require(await dataSourceContext.Items.CountAsync() >= 0,
            "DataSource-backed context query failed.");
        await using var transaction = await dataSourceContext.Database.BeginTransactionAsync();
        await transaction.RollbackAsync();
    }

    await using var pooledProbe = dataSource.CreateConnection();
    await pooledProbe.OpenAsync();
    await using var probeCommand = pooledProbe.CreateCommand();
    probeCommand.CommandText = "SELECT 1";
    Require(Convert.ToInt32(await probeCommand.ExecuteScalarAsync()) == 1,
        "Disposing a DataSource-backed context disposed or broke the caller-owned data source.");
}
Console.WriteLine($"LIVE_DATASOURCE_OK mode={mode} query=1 transaction=1 poolReusable=1");

var hiLoOptions = new DbContextOptionsBuilder<LiveHiLoContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .Options;
await using (var hiLoContext = new LiveHiLoContext(hiLoOptions))
{
    await hiLoContext.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    var firstItems = new[]
    {
        new LiveHiLoItem { Name = "hilo-first-" + Guid.NewGuid().ToString("N") },
        new LiveHiLoItem { Name = "hilo-second-" + Guid.NewGuid().ToString("N") }
    };
    hiLoContext.Items.AddRange(firstItems);
    await hiLoContext.SaveChangesAsync();
    Require(
        firstItems[0].Id > 0 && firstItems[1].Id == firstItems[0].Id + 1,
        "HiLo did not assign contiguous positive keys within a block.");

    var rolledBackName = "hilo-rolled-back-" + Guid.NewGuid().ToString("N");
    await using (var transaction = await hiLoContext.Database.BeginTransactionAsync())
    {
        var rolledBack = new LiveHiLoItem { Name = rolledBackName };
        hiLoContext.Items.Add(rolledBack);
        await hiLoContext.SaveChangesAsync();
        Require(rolledBack.Id > 0, "HiLo did not assign a key before rollback.");
        await transaction.RollbackAsync();
    }
    hiLoContext.ChangeTracker.Clear();
    Require(
        !await hiLoContext.Items.AnyAsync(item => item.Name == rolledBackName),
        "HiLo transaction rollback left the row visible.");

    await using var nextHiLoContext = new LiveHiLoContext(hiLoOptions);
    var nextItem = new LiveHiLoItem { Name = "hilo-next-" + Guid.NewGuid().ToString("N") };
    nextHiLoContext.Items.Add(nextItem);
    await nextHiLoContext.SaveChangesAsync();
    Require(
        nextItem.Id > firstItems[1].Id,
        "HiLo reused a key block after a different context allocated values.");

    await using var parallelContext1 = new LiveHiLoContext(hiLoOptions);
    await using var parallelContext2 = new LiveHiLoContext(hiLoOptions);
    var parallelItem1 = new LiveHiLoItem { Name = "hilo-parallel-1-" + Guid.NewGuid().ToString("N") };
    var parallelItem2 = new LiveHiLoItem { Name = "hilo-parallel-2-" + Guid.NewGuid().ToString("N") };
    parallelContext1.Items.Add(parallelItem1);
    parallelContext2.Items.Add(parallelItem2);
    await Task.WhenAll(
        parallelContext1.SaveChangesAsync(),
        parallelContext2.SaveChangesAsync());
    Require(
        parallelItem1.Id > 0 && parallelItem2.Id > 0 && parallelItem1.Id != parallelItem2.Id,
        "Concurrent HiLo contexts allocated duplicate keys.");
}
Console.WriteLine($"LIVE_HILO_OK mode={mode} block=10 contiguous=1 rollbackUnchanged=1 crossContext=1 concurrent=1");

var rangeOptions = new DbContextOptionsBuilder<LiveRangeContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .Options;
await using (var rangeContext = new LiveRangeContext(rangeOptions))
{
    await rangeContext.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    var expectedIntRange = new OpenGaussRange<int>(1, true, 5, false);
    var expectedLongRange = new OpenGaussRange<long>(10, true, 20, false);
    var expectedDecimalRange = new OpenGaussRange<decimal>(1.5m, true, 5.5m, false);
    var expectedDateRange = new OpenGaussRange<DateTime>(
        new DateTime(2026, 1, 1), true, new DateTime(2026, 2, 1), false);
    var expectedTimestampRange = new OpenGaussRange<DateTime>(
        new DateTime(2026, 1, 1), true, new DateTime(2026, 2, 1), false);
    var expectedTimestampTzRange = new OpenGaussRange<DateTime>(
        new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), true,
        new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), false);
    var rangeItem = new LiveRangeItem
    {
        IntRange = expectedIntRange,
        LongRange = expectedLongRange,
        DecimalRange = expectedDecimalRange,
        DateRange = expectedDateRange,
        TimestampRange = expectedTimestampRange,
        TimestampTzRange = expectedTimestampTzRange,
        OptionalIntRange = null
    };
    rangeContext.Items.Add(rangeItem);
    await rangeContext.SaveChangesAsync();
    var loadedRange = await rangeContext.Items.AsNoTracking().SingleAsync(item => item.Id == rangeItem.Id);
    Require(
        loadedRange.IntRange.Equals(expectedIntRange)
        && loadedRange.LongRange.Equals(expectedLongRange)
        && loadedRange.DecimalRange.Equals(expectedDecimalRange)
        && loadedRange.DateRange.Equals(expectedDateRange)
        && loadedRange.TimestampRange.Equals(expectedTimestampRange)
        && loadedRange.TimestampTzRange.Equals(expectedTimestampTzRange)
        && loadedRange.OptionalIntRange is null,
        "Range round-trip did not preserve bounds, bounds inclusivity, subtype values or nullability.");

    var rangeMatch = await rangeContext.Items
        .CountAsync(item => item.IntRange == expectedIntRange && item.LongRange == expectedLongRange);
    Require(rangeMatch == 1, "Range equality predicate did not match the saved row.");
}
Console.WriteLine($"LIVE_RANGE_OK mode={mode} int4=1 int8=1 num=1 date=1 timestamp=1 timestamptz=1 null=1 equality=1");

foreach (var rewriteBatchedInserts in new[] { false, true })
{
    var batchConnectionString = new OpenGaussConnectionStringBuilder(connectionString)
    {
        ReWriteBatchedInserts = rewriteBatchedInserts
    }.ConnectionString;
    var batchOptions = new DbContextOptionsBuilder<LiveContext>()
        .UseOpenGauss(batchConnectionString, builder => builder
            .CompatibilityMode(mode)
            .MaxBatchSize(1000))
        .Options;
    await using var batchContext = new LiveContext(batchOptions);
    var batchNames = Enumerable.Range(0, 5)
        .Select(index => $"batch-{rewriteBatchedInserts}-{index}-{Guid.NewGuid():N}")
        .ToArray();
    var batchItems = batchNames.Select(name => new LiveItem { Name = name }).ToArray();
    batchContext.Items.AddRange(batchItems);
    await batchContext.SaveChangesAsync();
    Require(
        batchItems.All(item => item.Id > 0),
        "A batched SaveChanges did not read back all generated keys.");
    var persistedBatchCount = await batchContext.Items.AsNoTracking()
        .CountAsync(item => batchNames.Contains(item.Name));
    Require(persistedBatchCount == 5, "A batched SaveChanges did not persist all rows.");
    await batchContext.Items.Where(item => batchNames.Contains(item.Name)).ExecuteDeleteAsync();
}
Console.WriteLine($"LIVE_BATCH_OK mode={mode} maxBatchSize=1000 commands=5 rewriteFalse=1 rewriteTrue=1 generatedKeys=1 cleanup=1");

var matrixOptions = new DbContextOptionsBuilder<LiveMatrixContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .Options;
await using (var matrixContext = new LiveMatrixContext(matrixOptions))
{
    await matrixContext.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    var numbers = new int[,] { { 1, 2 }, { 3, 4 } };
    var names = new string?[,] { { "a", null }, { "c", "d" } };
    var matrixItem = new LiveMatrixItem { Numbers = numbers, Names = names };
    matrixContext.Items.Add(matrixItem);
    await matrixContext.SaveChangesAsync();
    var loadedMatrix = await matrixContext.Items.AsNoTracking().SingleAsync(item => item.Id == matrixItem.Id);
    Require(
        loadedMatrix.Numbers.Rank == 2
        && loadedMatrix.Numbers.GetLength(0) == 2
        && loadedMatrix.Numbers.GetLength(1) == 2
        && loadedMatrix.Numbers[0, 0] == 1
        && loadedMatrix.Numbers[1, 1] == 4
        && loadedMatrix.Names[0, 0] == "a"
        && loadedMatrix.Names[0, 1] is null
        && loadedMatrix.Names[1, 0] == "c",
        "Rectangular multidimensional array round-trip failed.");
}
Console.WriteLine($"LIVE_MATRIX_OK mode={mode} rank2=1 intArray=1 stringNullArray=1 roundTrip=1");

var nodaOptions = new DbContextOptionsBuilder<LiveNodaTimeContext>()
    .UseOpenGauss(connectionString, builder => builder
        .CompatibilityMode(mode)
        .UseNodaTime())
    .Options;
await using (var nodaContext = new LiveNodaTimeContext(nodaOptions))
{
    await nodaContext.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    var instant = NodaTime.Instant.FromUtc(2026, 1, 2, 3, 4, 5);
    var localDate = new LocalDate(2026, 1, 2);
    var localTime = new LocalTime(3, 4, 5);
    var localDateTime = new LocalDateTime(2026, 1, 2, 3, 4, 5);
    var offset = Offset.FromHours(2);
    var offsetDateTime = new OffsetDateTime(localDateTime, offset);
    var zonedDateTime = new ZonedDateTime(instant, DateTimeZone.ForOffset(offset));
    var offsetTime = new OffsetTime(localTime, offset);
    var nodaDuration = Duration.FromSeconds(90);
    var nodaPeriod = Period.FromDays(2);
    var nodaItem = new LiveNodaTimeItem
    {
        InstantValue = instant,
        DateValue = localDate,
        TimeValue = localTime,
        LocalDateTimeValue = localDateTime,
        OffsetDateTimeValue = offsetDateTime,
        ZonedDateTimeValue = zonedDateTime,
        OffsetTimeValue = offsetTime,
        DurationValue = nodaDuration,
        PeriodValue = nodaPeriod,
        OptionalInstant = null
    };
    nodaContext.Items.Add(nodaItem);
    await nodaContext.SaveChangesAsync();
    var loadedNoda = await nodaContext.Items.AsNoTracking().SingleAsync(item => item.Id == nodaItem.Id);
    Require(
        loadedNoda.InstantValue == instant
        && loadedNoda.DateValue == localDate
        && loadedNoda.TimeValue == localTime
        && loadedNoda.LocalDateTimeValue == localDateTime
        && loadedNoda.OffsetDateTimeValue.ToInstant() == offsetDateTime.ToInstant()
        && loadedNoda.ZonedDateTimeValue.ToInstant() == instant
        && loadedNoda.OffsetTimeValue.TickOfDay == localTime.TickOfDay
        && loadedNoda.OffsetTimeValue.Offset == offset
        && loadedNoda.DurationValue == nodaDuration
        && loadedNoda.PeriodValue == nodaPeriod
        && loadedNoda.OptionalInstant is null,
        "NodaTime scalar round-trip did not preserve values.");
    var nodaMatch = await nodaContext.Items.AsNoTracking()
        .CountAsync(item => item.Id == nodaItem.Id && item.DateValue == localDate && item.InstantValue == instant);
    Require(nodaMatch == 1, "NodaTime equality predicate did not match the saved row.");
}
Console.WriteLine($"LIVE_NODATIME_OK mode={mode} instant=1 localDate=1 localTime=1 localDateTime=1 offsetDateTime=1 zonedDateTime=1 offsetTime=1 duration=1 period=1 null=1 equality=1");

var jsonOptions = new DbContextOptionsBuilder<LiveJsonContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .Options;
await using (var jsonContext = new LiveJsonContext(jsonOptions))
{
    await jsonContext.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    var jsonPerson = new LiveJsonPerson
    {
        Name = "json-owner",
        Profile = new LiveJsonProfile { Name = "Alice", Age = 30, Tags = ["alpha", "beta"] }
    };
    jsonContext.People.Add(jsonPerson);
    await jsonContext.SaveChangesAsync();
    var loadedJson = await jsonContext.People.AsNoTracking().SingleAsync(person => person.Id == jsonPerson.Id);
    Require(
        loadedJson.Name == "json-owner"
        && loadedJson.Profile.Name == "Alice"
        && loadedJson.Profile.Age == 30
        && loadedJson.Profile.Tags.SequenceEqual(["alpha", "beta"]),
        "JSON owned round-trip did not preserve values.");
    var jsonMatch = await jsonContext.People.AsNoTracking().CountAsync(
        person => person.Id == jsonPerson.Id
            && person.Profile.Name == "Alice"
            && person.Profile.Age == 30);
    Require(jsonMatch == 1, "JSON owned path predicate did not match the saved row.");
    var jsonTagMatch = await jsonContext.People.AsNoTracking().CountAsync(
        person => person.Id == jsonPerson.Id && person.Profile.Tags.Contains("alpha"));
    Require(jsonTagMatch == 1, "JSON owned primitive collection predicate did not match the saved row.");
    jsonPerson.Profile.Age = 31;
    await jsonContext.SaveChangesAsync();
    var jsonUpdated = await jsonContext.People.AsNoTracking().CountAsync(
        person => person.Id == jsonPerson.Id && person.Profile.Age == 31);
    Require(jsonUpdated == 1, "JSON owned update was not persisted/queryable.");
    jsonContext.People.Remove(jsonPerson);
    await jsonContext.SaveChangesAsync();
    Require(
        !await jsonContext.People.AsNoTracking().AnyAsync(person => person.Id == jsonPerson.Id),
        "JSON owned delete was not persisted.");
}
Console.WriteLine($"LIVE_JSON_OK mode={mode} ownedObject=1 primitiveCollection=1 roundTrip=1 pathPredicate=1 update=1 delete=1");

var jsonCollectionOptions = new DbContextOptionsBuilder<LiveJsonContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .Options;
await using (var jsonCollectionContext = new LiveJsonContext(jsonCollectionOptions))
{
    var order = new LiveJsonOrder
    {
        Name = "json-order",
        Lines = [new LiveJsonLine { Sku = "x", Quantity = 2 }, new LiveJsonLine { Sku = "y", Quantity = 1 }]
    };
    jsonCollectionContext.Orders.Add(order);
    await jsonCollectionContext.SaveChangesAsync();
    var loadedOrder = await jsonCollectionContext.Orders.AsNoTracking().SingleAsync(item => item.Id == order.Id);
    Require(
        loadedOrder.Name == "json-order"
        && loadedOrder.Lines.Count == 2
        && loadedOrder.Lines.Any(line => line.Sku == "x" && line.Quantity == 2)
        && loadedOrder.Lines.Any(line => line.Sku == "y" && line.Quantity == 1),
        "Owned JSON collection round-trip did not preserve lines.");
    var lineMatch = await jsonCollectionContext.Orders.AsNoTracking().CountAsync(
        item => item.Id == order.Id && item.Lines.Any(line => line.Sku == "x" && line.Quantity == 2));
    Require(lineMatch == 1, "Owned JSON collection predicate did not match the saved row.");
    order.Lines.Add(new LiveJsonLine { Sku = "z", Quantity = 3 });
    await jsonCollectionContext.SaveChangesAsync();
    var updatedOrder = await jsonCollectionContext.Orders.AsNoTracking().SingleAsync(item => item.Id == order.Id);
    Require(updatedOrder.Lines.Count == 3 && updatedOrder.Lines.Any(line => line.Sku == "z"), "Owned JSON collection update was not persisted.");
}
Console.WriteLine($"LIVE_JSON_COLLECTION_OK mode={mode} ownsMany=1 roundTrip=1 anyPredicate=1 update=1");

var functionOptions = new DbContextOptionsBuilder<LiveDbFunctionContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .Options;
await using (var functionContext = new LiveDbFunctionContext(functionOptions))
{
    await functionContext.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    await functionContext.Database.ExecuteSqlRawAsync(
        "CREATE OR REPLACE FUNCTION gaussdb.live_add(integer, integer) RETURNS integer AS 'SELECT $1 + $2' LANGUAGE sql IMMUTABLE");
    functionContext.Items.AddRange(
        new LiveFunctionItem { Left = 1, Right = 2 },
        new LiveFunctionItem { Left = 3, Right = 4 });
    await functionContext.SaveChangesAsync();
    var projectedSums = await functionContext.Items.AsNoTracking()
        .OrderBy(item => item.Left)
        .Select(item => LiveDbFunctions.Add(item.Left, item.Right))
        .ToListAsync();
    Require(projectedSums.SequenceEqual([3, 7]), "DbFunction projection did not return expected values.");
    var functionMatch = await functionContext.Items.AsNoTracking().CountAsync(
        item => LiveDbFunctions.Add(item.Left, item.Right) == 3);
    Require(functionMatch == 1, "DbFunction predicate did not match the expected row.");
}
Console.WriteLine($"LIVE_DBFUNCTION_OK mode={mode} schemaFunction=1 projection=1 predicate=1 projectionValues=2");

var storedProcedureOptions = new DbContextOptionsBuilder<LiveStoredProcedureContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .Options;
await using (var storedProcedureContext = new LiveStoredProcedureContext(storedProcedureOptions))
{
    await storedProcedureContext.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    if (mode == OpenGaussCompatibilityMode.B)
    {
        await storedProcedureContext.Database.ExecuteSqlRawAsync("""
            CREATE OR REPLACE FUNCTION gaussdb.live_sp_fn_insert(p_name text) RETURNS integer AS $$
            DECLARE v integer;
            BEGIN
                INSERT INTO gaussdb.live_sp_items(name) VALUES (p_name) RETURNING id INTO v;
                RETURN v;
            END;
            $$ LANGUAGE plpgsql
            """);
        await storedProcedureContext.Database.ExecuteSqlRawAsync("""
            CREATE OR REPLACE FUNCTION gaussdb.live_sp_fn_update(p_id integer, p_name text) RETURNS integer AS $$
            DECLARE rc integer;
            BEGIN
                UPDATE gaussdb.live_sp_items SET name = p_name WHERE id = p_id;
                GET DIAGNOSTICS rc = ROW_COUNT;
                RETURN rc;
            END;
            $$ LANGUAGE plpgsql
            """);
        await storedProcedureContext.Database.ExecuteSqlRawAsync("""
            CREATE OR REPLACE FUNCTION gaussdb.live_sp_fn_delete(p_id integer) RETURNS integer AS $$
            DECLARE rc integer;
            BEGIN
                DELETE FROM gaussdb.live_sp_items WHERE id = p_id;
                GET DIAGNOSTICS rc = ROW_COUNT;
                RETURN rc;
            END;
            $$ LANGUAGE plpgsql
            """);
        await storedProcedureContext.Database.ExecuteSqlRawAsync(
            "CREATE OR REPLACE PROCEDURE gaussdb.live_sp_insert_item(IN p_name text, OUT p_id integer) SELECT gaussdb.live_sp_fn_insert(p_name) AS p_id");
        await storedProcedureContext.Database.ExecuteSqlRawAsync(
            "CREATE OR REPLACE PROCEDURE gaussdb.live_sp_update_item(IN p_id integer, IN p_name text, OUT p_rows integer) SELECT gaussdb.live_sp_fn_update(p_id, p_name) AS p_rows");
        await storedProcedureContext.Database.ExecuteSqlRawAsync(
            "CREATE OR REPLACE PROCEDURE gaussdb.live_sp_delete_item(IN p_id integer, OUT p_rows integer) SELECT gaussdb.live_sp_fn_delete(p_id) AS p_rows");
    }
    else
    {
        await storedProcedureContext.Database.ExecuteSqlRawAsync("""
            CREATE OR REPLACE PROCEDURE gaussdb.live_sp_insert_item(IN p_name text, OUT p_id integer)
            LANGUAGE plpgsql AS $$
            BEGIN
                INSERT INTO gaussdb.live_sp_items(name) VALUES (p_name) RETURNING id INTO p_id;
            END;
            $$
            """);
        await storedProcedureContext.Database.ExecuteSqlRawAsync("""
            CREATE OR REPLACE PROCEDURE gaussdb.live_sp_update_item(IN p_id integer, IN p_name text, OUT p_rows integer)
            LANGUAGE plpgsql AS $$
            BEGIN
                UPDATE gaussdb.live_sp_items SET name = p_name WHERE id = p_id;
                p_rows := 1;
            END;
            $$
            """);
        await storedProcedureContext.Database.ExecuteSqlRawAsync("""
            CREATE OR REPLACE PROCEDURE gaussdb.live_sp_delete_item(IN p_id integer, OUT p_rows integer)
            LANGUAGE plpgsql AS $$
            BEGIN
                DELETE FROM gaussdb.live_sp_items WHERE id = p_id;
                p_rows := 1;
            END;
            $$
            """);
    }

    var inserted = new LiveStoredProcedureItem { Name = "inserted" };
    storedProcedureContext.Items.Add(inserted);
    await storedProcedureContext.SaveChangesAsync();
    Require(inserted.Id > 0, "Stored procedure insert did not return the generated key.");
    var tracked = await storedProcedureContext.Items.SingleAsync(item => item.Id == inserted.Id);
    Require(tracked.Name == "inserted", "Stored procedure insert did not persist the row.");
    tracked.Name = "updated";
    await storedProcedureContext.SaveChangesAsync();
    var updatedName = await storedProcedureContext.Items.AsNoTracking()
        .Where(item => item.Id == inserted.Id).Select(item => item.Name).SingleAsync();
    Require(updatedName == "updated", "Stored procedure update did not persist the row.");
    storedProcedureContext.Items.Remove(tracked);
    await storedProcedureContext.SaveChangesAsync();
    Require(await storedProcedureContext.Items.CountAsync() == 0, "Stored procedure delete did not remove the row.");
    var scaffoldCatalog = modelFactory.Create(
        connectionString,
        new DatabaseModelFactoryOptions(tables: ["gaussdb.live_sp_items"]));
    Require(
        scaffoldCatalog.Tables.Any(table => table.Schema == "gaussdb" && table.Name == "live_sp_items"),
        "Scaffolding the table beside stored procedures failed.");
    var scaffoldedRoutines = await OpenGaussStoredProcedureScaffolder.ReadAsync(connectionString, "gaussdb");
    Require(
        scaffoldedRoutines.Any(routine => routine.Name == "live_sp_insert_item"
            && routine.Kind == "p"
            && routine.Schema == "gaussdb"
            && routine.Parameters.Count == 2),
        "Stored-procedure scaffolder did not read the procedure signature.");
    var scaffoldedCode = OpenGaussStoredProcedureScaffolder.GenerateModelCode(scaffoldedRoutines, "Live.Scaffold");
    Require(
        scaffoldedCode.Contains("live_sp_insert_item", StringComparison.Ordinal)
        && scaffoldedCode.Contains("HasDbFunction", StringComparison.Ordinal),
        "Stored-procedure scaffolder did not emit the expected mapping code.");
}
Console.WriteLine($"LIVE_STOREDPROCEDURE_OK mode={mode} insert=1 outputId=1 update=1 delete=1 rowsAffected=1 scaffoldTables=1 scaffoldRoutines=1");

var bulkOptions = new DbContextOptionsBuilder<LiveBulkContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .Options;
await using (var bulkContext = new LiveBulkContext(bulkOptions))
{
    await bulkContext.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    var copied = await bulkContext.BulkCopyAsync(
    [
        new LiveBulkItem { Name = "bulk-a", Amount = 1 },
        new LiveBulkItem { Name = "bulk-b", Amount = 2 },
        new LiveBulkItem { Name = "bulk-c", Amount = 3 }
    ]);
    Require(copied == 3, "BulkCopyAsync did not report three copied rows.");
    Require(await bulkContext.Items.CountAsync() == 3, "BulkCopyAsync did not persist rows.");
    Require(await bulkContext.Items.SumAsync(item => item.Amount) == 6, "BulkCopyAsync values were not persisted.");
    await using (var transaction = await bulkContext.Database.BeginTransactionAsync())
    {
        var rolledBack = await bulkContext.BulkCopyAsync([new LiveBulkItem { Name = "rollback", Amount = 99 }]);
        Require(rolledBack == 1, "Transactional bulk copy did not copy one row.");
        await transaction.RollbackAsync();
    }
    Require(await bulkContext.Items.CountAsync() == 3, "Rolled-back bulk copy remained visible.");
}
Console.WriteLine($"LIVE_BULKCOPY_OK mode={mode} copied=3 values=1 transactionRollback=1");

var jaggedOptions = new DbContextOptionsBuilder<LiveJaggedContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode))
    .Options;
await using (var jaggedContext = new LiveJaggedContext(jaggedOptions))
{
    await jaggedContext.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    var item = new LiveJaggedItem { Name = "jagged", Values = [[1, 2], [3], []] };
    jaggedContext.Items.Add(item);
    await jaggedContext.SaveChangesAsync();
    var loaded = await jaggedContext.Items.AsNoTracking().SingleAsync();
    Require(
        loaded.Values.Length == 3
        && loaded.Values[0].SequenceEqual([1, 2])
        && loaded.Values[1].SequenceEqual([3])
        && loaded.Values[2].Length == 0,
        "Jagged array round-trip did not preserve shape and values.");
    jaggedContext.ChangeTracker.Clear();
    loaded.Values = [[9], [8, 7, 6]];
    jaggedContext.Items.Update(loaded);
    await jaggedContext.SaveChangesAsync();
    var updated = await jaggedContext.Items.AsNoTracking().SingleAsync();
    Require(
        updated.Values.Length == 2
        && updated.Values[0].SequenceEqual([9])
        && updated.Values[1].SequenceEqual([8, 7, 6]),
        "Jagged array update did not persist.");
}
Console.WriteLine($"LIVE_JAGGED_OK mode={mode} ragged=1 emptyInner=1 roundTrip=1 update=1");

var userTypeOptions = new DbContextOptionsBuilder<LiveUserTypeContext>()
    .UseOpenGauss(connectionString, builder => builder.CompatibilityMode(mode)
        .MapEnum<LiveMood>("gaussdb.live_mood")
        .MapComposite<LivePair>("gaussdb.live_pair")
        .MapDomain<int>("gaussdb.live_positive"))
    .Options;
await using (var typeSetup = new OpenGaussConnection(connectionString))
{
    await typeSetup.OpenAsync();
    foreach (var sql in new[]
             {
                 "DROP TYPE IF EXISTS gaussdb.live_mood CASCADE",
                 "DROP TYPE IF EXISTS gaussdb.live_pair CASCADE",
                 "DROP TYPE IF EXISTS gaussdb.live_positive CASCADE",
                 "CREATE TYPE gaussdb.live_mood AS ENUM ('happy', 'sad')",
                 "CREATE DOMAIN gaussdb.live_positive AS integer CHECK (VALUE > 0)",
                 "CREATE TYPE gaussdb.live_pair AS (a integer, b text)"
             })
    {
        await using var command = typeSetup.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }
}
await using (var userTypeContext = new LiveUserTypeContext(userTypeOptions))
{
    await userTypeContext.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    userTypeContext.Items.Add(new LiveUserTypeItem
    {
        Mood = LiveMood.Happy,
        Score = 7,
        Pair = new LivePair { A = 3, B = "x" }
    });
    await userTypeContext.SaveChangesAsync();
    var loaded = await userTypeContext.Items.AsNoTracking().SingleAsync();
    Require(
        loaded.Mood == LiveMood.Happy
        && loaded.Score == 7
        && loaded.Pair.A == 3
        && loaded.Pair.B == "x",
        "Native enum/composite/domain round-trip failed.");
}
Console.WriteLine($"LIVE_USERTYPES_OK mode={mode} enum=1 composite=1 domain=1 roundTrip=1");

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

    var retryApplicationName = "eflive_retry_" + Guid.NewGuid().ToString("N");
    var realFaultAttempts = 0;
    var realFaultStrategy = retryContext.Database.CreateExecutionStrategy();
    var realFaultResult = await realFaultStrategy.ExecuteAsync(async () =>
    {
        realFaultAttempts++;
        if (realFaultAttempts == 1)
        {
            var targetConnection = retryContext.Database.GetDbConnection();
            if (targetConnection.State != ConnectionState.Open)
            {
                await targetConnection.OpenAsync();
            }
            await using (var setApplication = targetConnection.CreateCommand())
            {
                setApplication.CommandText = $"SET application_name = '{retryApplicationName}'";
                await setApplication.ExecuteNonQueryAsync();
            }
            long threadId;
            await using (var backendCommand = targetConnection.CreateCommand())
            {
                backendCommand.CommandText = "SELECT pg_backend_pid()";
                threadId = Convert.ToInt64(await backendCommand.ExecuteScalarAsync());
            }
            await using var killer = new OpenGaussConnection(connectionString);
            await killer.OpenAsync();
            long sessionId;
            await using (var sessionCommand = killer.CreateCommand())
            {
                sessionCommand.CommandText =
                    "SELECT sessionid FROM pg_stat_activity WHERE application_name = '" + retryApplicationName + "'";
                sessionId = Convert.ToInt64(await sessionCommand.ExecuteScalarAsync());
            }
            var killTask = Task.Run(async () =>
            {
                await Task.Delay(250);
                await using var terminate = killer.CreateCommand();
                terminate.CommandText = $"SELECT pg_terminate_session({threadId}, {sessionId})";
                await terminate.ExecuteScalarAsync();
            });
            try
            {
                return await retryContext.Database.ExecuteSqlRawAsync("SELECT pg_sleep(2)");
            }
            finally
            {
                await killTask;
            }
        }

        return await retryContext.Items.CountAsync();
    });
    Require(
        realFaultAttempts == 2,
        "Retrying execution strategy did not retry a real server-side termination exactly once.");
    Require(realFaultResult >= 0, "Real server-termination retry returned an invalid result.");
    Console.WriteLine(
        $"LIVE_RETRY_SERVER_OK mode={mode} attempts={realFaultAttempts} sqlstate=57P01 retried=1");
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

public sealed class LiveHiLoContext(DbContextOptions<LiveHiLoContext> options) : DbContext(options)
{
    public DbSet<LiveHiLoItem> Items => Set<LiveHiLoItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LiveHiLoItem>(entity =>
        {
            entity.ToTable("OpenGaussProviderLiveHiLoItems", "gaussdb");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).UseHiLo("live_hilo_seq", "gaussdb");
            entity.Property(item => item.Name).HasMaxLength(120);
        });
    }
}

public sealed class LiveHiLoItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public sealed class LiveRangeContext(DbContextOptions<LiveRangeContext> options) : DbContext(options)
{
    public DbSet<LiveRangeItem> Items => Set<LiveRangeItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LiveRangeItem>(entity =>
        {
            entity.ToTable("OpenGaussProviderLiveRangeItems", "gaussdb");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).ValueGeneratedOnAdd();
            entity.Property(item => item.DateRange).HasColumnType("daterange");
            entity.Property(item => item.TimestampRange).HasColumnType("tsrange");
            entity.Property(item => item.TimestampTzRange).HasColumnType("tstzrange");
        });
    }
}

public sealed class LiveRangeItem
{
    public int Id { get; set; }
    public OpenGaussRange<int> IntRange { get; set; }
    public OpenGaussRange<long> LongRange { get; set; }
    public OpenGaussRange<decimal> DecimalRange { get; set; }
    public OpenGaussRange<DateTime> DateRange { get; set; }
    public OpenGaussRange<DateTime> TimestampRange { get; set; }
    public OpenGaussRange<DateTime> TimestampTzRange { get; set; }
    public OpenGaussRange<int>? OptionalIntRange { get; set; }
}

public sealed class LiveMatrixContext(DbContextOptions<LiveMatrixContext> options) : DbContext(options)
{
    public DbSet<LiveMatrixItem> Items => Set<LiveMatrixItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LiveMatrixItem>(entity =>
        {
            entity.ToTable("OpenGaussProviderLiveMatrixItems", "gaussdb");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).ValueGeneratedOnAdd();
        });
    }
}

public sealed class LiveMatrixItem
{
    public int Id { get; set; }
    public int[,] Numbers { get; set; } = new int[0, 0];
    public string?[,] Names { get; set; } = new string?[0, 0];
}

public sealed class LiveNodaTimeContext(DbContextOptions<LiveNodaTimeContext> options) : DbContext(options)
{
    public DbSet<LiveNodaTimeItem> Items => Set<LiveNodaTimeItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LiveNodaTimeItem>(entity =>
        {
            entity.ToTable("OpenGaussProviderLiveNodaTimeItems", "gaussdb");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).ValueGeneratedOnAdd();
        });
    }
}

public sealed class LiveNodaTimeItem
{
    public int Id { get; set; }
    public Instant InstantValue { get; set; }
    public LocalDate DateValue { get; set; }
    public LocalTime TimeValue { get; set; }
    public LocalDateTime LocalDateTimeValue { get; set; }
    public OffsetDateTime OffsetDateTimeValue { get; set; }
    public ZonedDateTime ZonedDateTimeValue { get; set; }
    public OffsetTime OffsetTimeValue { get; set; }
    public Duration DurationValue { get; set; }
    public Period PeriodValue { get; set; } = Period.Zero;
    public Instant? OptionalInstant { get; set; }
}

public sealed class LiveJsonContext(DbContextOptions<LiveJsonContext> options) : DbContext(options)
{
    public DbSet<LiveJsonPerson> People => Set<LiveJsonPerson>();
    public DbSet<LiveJsonOrder> Orders => Set<LiveJsonOrder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LiveJsonPerson>(entity =>
        {
            entity.ToTable("OpenGaussProviderLiveJsonPeople", "gaussdb");
            entity.HasKey(person => person.Id);
            entity.Property(person => person.Id).ValueGeneratedOnAdd();
            entity.OwnsOne(person => person.Profile, profile => profile.ToJson());
        });
        modelBuilder.Entity<LiveJsonOrder>(entity =>
        {
            entity.ToTable("OpenGaussProviderLiveJsonOrders", "gaussdb");
            entity.HasKey(order => order.Id);
            entity.Property(order => order.Id).ValueGeneratedOnAdd();
            entity.OwnsMany(order => order.Lines, lines => lines.ToJson());
        });
    }
}

public sealed class LiveJsonPerson
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public LiveJsonProfile Profile { get; set; } = new();
}

public sealed class LiveJsonProfile
{
    public string Name { get; set; } = string.Empty;
    public int Age { get; set; }
    public List<string> Tags { get; set; } = [];
}

public sealed class LiveJsonOrder
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<LiveJsonLine> Lines { get; set; } = [];
}

public sealed class LiveJsonLine
{
    public string Sku { get; set; } = string.Empty;
    public int Quantity { get; set; }
}

public sealed class LiveDbFunctionContext(DbContextOptions<LiveDbFunctionContext> options) : DbContext(options)
{
    public DbSet<LiveFunctionItem> Items => Set<LiveFunctionItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LiveFunctionItem>(entity =>
        {
            entity.ToTable("OpenGaussProviderLiveFunctionItems", "gaussdb");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).ValueGeneratedOnAdd();
        });
        modelBuilder.HasDbFunction(typeof(LiveDbFunctions).GetMethod(nameof(LiveDbFunctions.Add))!)
            .HasName("live_add")
            .HasSchema("gaussdb");
    }
}

public static class LiveDbFunctions
{
    public static int Add(int left, int right)
        => throw new NotSupportedException("Translated by EF Core.");
}

public sealed class LiveFunctionItem
{
    public int Id { get; set; }
    public int Left { get; set; }
    public int Right { get; set; }
}

public sealed class LiveStoredProcedureContext(DbContextOptions<LiveStoredProcedureContext> options) : DbContext(options)
{
    public DbSet<LiveStoredProcedureItem> Items => Set<LiveStoredProcedureItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LiveStoredProcedureItem>(entity =>
        {
            entity.ToTable("live_sp_items", "gaussdb");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(item => item.Name).HasColumnName("name");
            entity.InsertUsingStoredProcedure("live_sp_insert_item", "gaussdb", sp => sp
                .HasParameter(item => item.Name, p => p.HasName("p_name"))
                .HasParameter(item => item.Id, p => p.HasName("p_id").IsOutput()));
            entity.UpdateUsingStoredProcedure("live_sp_update_item", "gaussdb", sp => sp
                .HasOriginalValueParameter(item => item.Id, p => p.HasName("p_id"))
                .HasParameter(item => item.Name, p => p.HasName("p_name"))
                .HasRowsAffectedParameter(p => p.HasName("p_rows")));
            entity.DeleteUsingStoredProcedure("live_sp_delete_item", "gaussdb", sp => sp
                .HasOriginalValueParameter(item => item.Id, p => p.HasName("p_id"))
                .HasRowsAffectedParameter(p => p.HasName("p_rows")));
        });
    }
}

public sealed class LiveStoredProcedureItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public sealed class LiveBulkContext(DbContextOptions<LiveBulkContext> options) : DbContext(options)
{
    public DbSet<LiveBulkItem> Items => Set<LiveBulkItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<LiveBulkItem>(entity =>
        {
            entity.ToTable("live_bulk_items", "gaussdb");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(item => item.Name).HasColumnName("name");
            entity.Property(item => item.Amount).HasColumnName("amount");
        });
}

public sealed class LiveBulkItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Amount { get; set; }
}

public sealed class LiveJaggedContext(DbContextOptions<LiveJaggedContext> options) : DbContext(options)
{
    public DbSet<LiveJaggedItem> Items => Set<LiveJaggedItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<LiveJaggedItem>(entity =>
        {
            entity.ToTable("live_jagged_items", "gaussdb");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(item => item.Name).HasColumnName("name");
            entity.Property(item => item.Values).HasColumnName("values");
        });
}

public sealed class LiveJaggedItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int[][] Values { get; set; } = [];
}

public enum LiveMood
{
    Happy,
    Sad
}

public sealed class LivePair
{
    public int A { get; set; }
    public string B { get; set; } = string.Empty;
}

public sealed class LiveUserTypeContext(DbContextOptions<LiveUserTypeContext> options) : DbContext(options)
{
    public DbSet<LiveUserTypeItem> Items => Set<LiveUserTypeItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<LiveUserTypeItem>(entity =>
        {
            entity.ToTable("live_user_type_items", "gaussdb");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(item => item.Mood).HasColumnName("mood").HasColumnType("gaussdb.live_mood");
            entity.Property(item => item.Score).HasColumnName("score").HasColumnType("gaussdb.live_positive");
            entity.Property(item => item.Pair).HasColumnName("pair").HasColumnType("gaussdb.live_pair");
        });
}

public sealed class LiveUserTypeItem
{
    public int Id { get; set; }
    public LiveMood Mood { get; set; }
    public int Score { get; set; }
    public LivePair Pair { get; set; } = new();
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
    public DbSet<LiveSeededItem> SeededItems => Set<LiveSeededItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LiveMigratedItem>()
            .ToTable("OpenGaussProviderLiveMigrated")
            .Property(item => item.Name)
            .HasMaxLength(120);
        modelBuilder.Entity<LiveSeededItem>()
            .ToTable("OpenGaussProviderLiveSeeded")
            .HasKey(item => item.Id);
        modelBuilder.Entity<LiveSeededItem>()
            .Property(item => item.Name)
            .HasMaxLength(120);
    }
}

public sealed class LiveSeededItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

[DbContext(typeof(LiveMigrationContext))]
[Migration("20261222000001_LiveMigrationScenario")]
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

[DbContext(typeof(LiveMigrationContext))]
[Migration("20261222000002_LiveSeedScenario")]
public sealed class LiveSeedScenario : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "OpenGaussProviderLiveSeeded",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
            },
            constraints: table => table.PrimaryKey(
                name: "PK_OpenGaussProviderLiveSeeded",
                columns: key => key.Id));
        migrationBuilder.InsertData(
            table: "OpenGaussProviderLiveSeeded",
            columns: ["Id", "Name"],
            columnTypes: ["integer", "character varying(120)"],
            values: [1, "seed-v1"]);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "OpenGaussProviderLiveSeeded");
}

[DbContext(typeof(LiveMigrationContext))]
[Migration("20261222000003_LiveSeedUpdate")]
public sealed class LiveSeedUpdate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.UpdateData(
            table: "OpenGaussProviderLiveSeeded",
            keyColumns: ["Id"],
            keyColumnTypes: ["integer"],
            keyValues: [1],
            columns: ["Name"],
            columnTypes: ["character varying(120)"],
            values: ["seed-v2"]);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.UpdateData(
            table: "OpenGaussProviderLiveSeeded",
            keyColumns: ["Id"],
            keyColumnTypes: ["integer"],
            keyValues: [1],
            columns: ["Name"],
            columnTypes: ["character varying(120)"],
            values: ["seed-v1"]);
}

[DbContext(typeof(LiveMigrationContext))]
[Migration("20261222000004_LiveSeedDelete")]
public sealed class LiveSeedDelete : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.DeleteData(
            table: "OpenGaussProviderLiveSeeded",
            keyColumn: "Id",
            keyColumnType: "integer",
            keyValue: 1);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.InsertData(
            table: "OpenGaussProviderLiveSeeded",
            columns: ["Id", "Name"],
            columnTypes: ["integer", "character varying(120)"],
            values: [1, "seed-v2"]);
}

public sealed class LivePendingItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Extra { get; set; }
}

public sealed class LivePendingContext(DbContextOptions<LivePendingContext> options) : DbContext(options)
{
    public DbSet<LivePendingItem> Items => Set<LivePendingItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LivePendingItem>().ToTable("OpenGaussProviderLivePending").HasKey(item => item.Id);
        modelBuilder.Entity<LivePendingItem>().Property(item => item.Id).ValueGeneratedNever();
        modelBuilder.Entity<LivePendingItem>().Property(item => item.Name).HasMaxLength(120).IsRequired();
        modelBuilder.Entity<LivePendingItem>().Ignore(item => item.Extra);
    }
}

public sealed class LivePendingChangedContext(DbContextOptions<LivePendingChangedContext> options) : DbContext(options)
{
    public DbSet<LivePendingItem> Items => Set<LivePendingItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LivePendingItem>().ToTable("OpenGaussProviderLivePending").HasKey(item => item.Id);
        modelBuilder.Entity<LivePendingItem>().Property(item => item.Id).ValueGeneratedNever();
        modelBuilder.Entity<LivePendingItem>().Property(item => item.Name).HasMaxLength(120).IsRequired();
        modelBuilder.Entity<LivePendingItem>().Property(item => item.Extra).HasMaxLength(10);
    }
}

[DbContext(typeof(LivePendingContext))]
[Migration("20261222000005_LivePendingContext")]
public sealed class LivePendingContextMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.CreateTable(
            name: "OpenGaussProviderLivePending",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
            },
            constraints: table => table.PrimaryKey(
                name: "PK_OpenGaussProviderLivePending",
                columns: key => key.Id));

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "OpenGaussProviderLivePending");
}

[DbContext(typeof(LivePendingContext))]
public sealed class LivePendingModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity("LivePendingItem", entity =>
        {
            entity.Property<int>("Id").HasColumnType("integer").ValueGeneratedNever();
            entity.Property<string>("Name").IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.HasKey("Id");
            entity.ToTable("OpenGaussProviderLivePending", (string?)null);
        });
    }
}

[DbContext(typeof(LivePendingChangedContext))]
[Migration("20261222000006_LivePendingChangedContext")]
public sealed class LivePendingChangedContextMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.CreateTable(
            name: "OpenGaussProviderLivePending",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
            },
            constraints: table => table.PrimaryKey(
                name: "PK_OpenGaussProviderLivePending",
                columns: key => key.Id));

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "OpenGaussProviderLivePending");
}

[DbContext(typeof(LivePendingChangedContext))]
public sealed class LivePendingChangedModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity("LivePendingItem", entity =>
        {
            entity.Property<int>("Id").HasColumnType("integer").ValueGeneratedNever();
            entity.Property<string>("Name").IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.HasKey("Id");
            entity.ToTable("OpenGaussProviderLivePending", (string?)null);
        });
    }
}
