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

Verified mode differences include backtick identifiers and `CONCAT` string
concatenation in B; A treats an empty string as NULL and maps `DateOnly` through a
timestamp mapping with an explicit converter; unconstrained decimal is `numeric` and
`ulong` is `numeric(20,0)` consistently. The same SQL/type rules are exercised in
PG/A/B/C/D; full per-mode SQL details and verification evidence are in the repository
design and progress documents.

## Options and behavior

`OpenGaussDbContextOptionsBuilder` exposes `CompatibilityMode`, `CommandTimeout`,
`EnableRetryOnFailure`, `MigrationsAssembly`, `MigrationsHistoryTable`,
`UseQuerySplittingBehavior` and `UseRelationalNulls`. Retry is opt-in and filters
SQLSTATEs through five-character uppercase alphanumeric validation; cancellation and
non-transient errors are not retried. Modification batches contain one command. Split
queries buffer earlier result sets because the Connector permits one active command per
connection; typed null constants in projections and unions are emitted as
`CAST(NULL AS <store type>)`.

The provider supports relational model building, mode-aware SQL generation, scalar
type mappings (boolean, signed/unsigned integers including `ulong` as `numeric(20,0)`,
decimal, floating point, strings, binary, Guid, temporal values and `interval`), string/
mathematical/temporal translations, migrations and design-time services/reverse
engineering. Migrations history is unqualified unless a schema is configured; the EF9/10
migration lock is transaction-scoped `LOCK TABLE ... IN EXCLUSIVE MODE`.

Simple one-dimensional primitive array columns and query parameters are mapped using
openGauss array store types; nested/multi-dimensional arrays, JSON/JSONB, ranges,
spatial types and other extension or unmapped types are rejected clearly rather than
silently falling back. `rowversion` values are unsupported (openGauss has no rowversion
column type); distributed transaction promotion, `EF.Functions.Collate`, optional HiLo
value generation and stored-procedure mapping are not claimed.

## Verification status

Offline validation passes 816 tests with 0 failures and 2 documented specification skips
(unit 186, functional 17, official Relational model-builder families 613 passed / 2 skipped).
The packed provider and an isolated `PackageConsumer` also pass offline. The opt-in official
query/store-backed specification families report 383 passed, 16 documented skips and 0 failed
in each of PG/A/B/C/D.

| Mode | Live provider scenario (openGauss 7.0.0 LTS, Windows, .NET 10.0.14, EF Core 10.0.0, Connector 0.2.0) |
| --- | --- |
| PG | Passed: 151 assertions, 0 failed, 2 skipped (optional permission/delete fixtures skipped in final run; previously passed with 161/0/0) |
| A | Passed: 151 assertions, 0 failed, 2 skipped (optional PG-only permission/delete fixtures skipped) |
| B | Passed: 151 assertions, 0 failed, 2 skipped (optional PG-only permission/delete fixtures skipped) |
| C | Passed: 151 assertions, 0 failed, 2 skipped (optional PG-only permission/delete fixtures skipped) |
| D | Passed: 151 assertions, 0 failed, 2 skipped (optional PG-only permission/delete fixtures skipped) |

The live scenario covers CRUD, scalar/array/temporal values, translated queries, set-based
DML, graph saves and rollback, unique/check constraint errors, savepoints, `UseTransaction`,
local `TransactionScope`, READ COMMITTED isolation, cancellation, migrations/history
rollback, catalog reverse engineering, seeding hooks, diagnostics/interceptors and database
creator checks and a live retry scenario (`attempts=2 retried=1`). Packed `PackageConsumer`
and isolated `dotnet ef` CLI runs also passed in PG/A/B/C/D. The CI/CD workflow is written
and locally syntax/pack validated; Linux CI, remote GitHub Actions, other EF major branches
and release gates remain pending; Connector issue CONN-ISSUE-09 remains open. See the repository
progress document for commands, artifacts and environment records.

`EnsureDeleted` follows EF's standard semantics and may drop the target database;
provision databases outside EF, as automatic database creation is not supported.

Repository documentation:
[docs index](https://github.com/cocosip/efcore.opengauss/blob/efcore/10.0/docs/README.md) ·
[design](https://github.com/cocosip/efcore.opengauss/blob/efcore/10.0/docs/efcore-opengauss-design.md) ·
[feature inventory](https://github.com/cocosip/efcore.opengauss/blob/efcore/10.0/docs/efcore-opengauss-feature-inventory.md) ·
[progress](https://github.com/cocosip/efcore.opengauss/blob/efcore/10.0/docs/efcore-opengauss-development-progress.md).
