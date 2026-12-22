# Sharp.OpenGauss.EntityFrameworkCore

Entity Framework Core 10 provider for openGauss 7.0.0 LTS across the single-node
compatibility modes exposed by `OpenGaussConnector`: **PG, A, B, C and D**.
One provider package and one provider branch support every mode; there are no per-mode
packages or branches.

## Install

```powershell
dotnet add package Sharp.OpenGauss.EntityFrameworkCore --version 10.0.0
```

Target framework: `net10.0`. The EF Core dependency is bounded to
`[10.0.0, 11.0.0)` and `OpenGaussConnector` is pinned to `[0.2.0]`.

## Configure

The mode comes from the connection string when `CompatibilityMode` is an explicit mode;
`Auto` lets the Connector resolve the server mode and defaults the provider SQL mode to
`PG` only when no concrete mode is needed. To make the SQL mode explicit (recommended
with `Auto`, and required when the server resolves a non-PG mode), pass
`CompatibilityMode(...)` in the callback:

```csharp
using Microsoft.EntityFrameworkCore;
using OpenGaussConnector;

protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    => optionsBuilder.UseOpenGauss(
        "Host=127.0.0.1;Port=5432;Database=app;Username=app;Password=***;CompatibilityMode=PG",
        options => options.CompatibilityMode(OpenGaussCompatibilityMode.PG));
```

Supported SQL modes are `PG`, `A`, `B`, `C` and `D`. `Auto` is never accepted as the
provider SQL mode. After opening, the Connector-resolved mode must equal the configured
SQL mode or the provider throws and closes any connection it created. `Multiplexing=true`
is rejected in every mode. Identifier quoting is mode-aware: mode B uses backticks and
PG/A/C/D use double quotes. The provider does not infer capabilities from
`server_version`; integer generated keys use `smallserial`/`serial`/`bigserial` and
`RETURNING` readback.

## Options and behavior

`OpenGaussDbContextOptionsBuilder` exposes `CompatibilityMode`, `CommandTimeout`,
`EnableRetryOnFailure`, `MigrationsAssembly`, `MigrationsHistoryTable`,
`UseQuerySplittingBehavior` and `UseRelationalNulls`. Retry is opt-in and filters
SQLSTATEs through five-character uppercase alphanumeric validation; cancellation and
non-transient errors are not retried. Modification batches contain one command.

The provider supports relational model building, mode-aware SQL generation, scalar
type mappings (boolean, signed/unsigned integers including `ulong` as `numeric(20,0)`,
decimal, floating point, strings, binary, Guid, temporal values and `interval`), string/
mathematical/temporal translations, migrations and design-time services/reverse
engineering. Migrations history is unqualified unless a schema is configured; the EF9/10
migration lock is transaction-scoped `LOCK TABLE ... IN EXCLUSIVE MODE`.

Simple one-dimensional primitive array columns and query parameters are mapped using
openGauss array store types; nested/multi-dimensional arrays, JSON/JSONB, ranges,
spatial types and other extension or unmapped types are rejected clearly rather than
silently falling back. Live database,
concurrency, cancellation and per-mode round-trip verification require an authorized
openGauss environment; see the repository documentation for the current feature
inventory and verification evidence. `EnsureDeleted` follows EF's standard semantics
and may drop the target database; provision databases outside EF, as automatic database
creation is not supported.

Repository documentation:
[docs index](https://github.com/cocosip/efcore.opengauss/blob/efcore/10.0/docs/README.md) ·
[design](https://github.com/cocosip/efcore.opengauss/blob/efcore/10.0/docs/efcore-opengauss-design.md) ·
[feature inventory](https://github.com/cocosip/efcore.opengauss/blob/efcore/10.0/docs/efcore-opengauss-feature-inventory.md) ·
[progress](https://github.com/cocosip/efcore.opengauss/blob/efcore/10.0/docs/efcore-opengauss-development-progress.md).
