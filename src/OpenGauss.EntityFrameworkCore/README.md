# Sharp.OpenGauss.EntityFrameworkCore

[![CI/CD](https://github.com/cocosip/efcore.opengauss/actions/workflows/ci-cd.yml/badge.svg?branch=efcore/10.0)](https://github.com/cocosip/efcore.opengauss/actions/workflows/ci-cd.yml)
[![NuGet](https://img.shields.io/badge/nuget-v10.0.0-orange.svg?logo=nuget)](https://www.nuget.org/packages/Sharp.OpenGauss.EntityFrameworkCore/10.0.0)
[![NuGet downloads](https://img.shields.io/nuget/dt/Sharp.OpenGauss.EntityFrameworkCore.svg)](https://www.nuget.org/packages/Sharp.OpenGauss.EntityFrameworkCore/)
[![License](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/cocosip/efcore.opengauss/blob/efcore/10.0/LICENSE)

Entity Framework Core 10 provider for openGauss 7.0.0 LTS single-node deployments across
the **PG, A, B, C and D** compatibility modes exposed by `OpenGaussConnector`. One package
and one branch support every mode; there are no per-mode packages or branches. **Release
version: `10.0.0` (`net10.0`, EF Core `[10.0.0, 11.0.0)`).**

## Packages

| Package | Version | Purpose |
| --- | --- | --- |
| `Sharp.OpenGauss.EntityFrameworkCore` | [![NuGet](https://img.shields.io/badge/nuget-v10.0.0-orange.svg?logo=nuget)](https://www.nuget.org/packages/Sharp.OpenGauss.EntityFrameworkCore/10.0.0) | EF Core 10 provider for openGauss PG/A/B/C/D. |

## Install

```shell
dotnet add package Sharp.OpenGauss.EntityFrameworkCore --version 10.0.0
```

Target framework: `net10.0`. EF Core dependency: `[10.0.0, 11.0.0)`.
`OpenGaussConnector` is pinned to exact `[0.2.2]`. EF Core 8 and 9 are released on
their own branches with branch-local package ranges and evidence at `8.0.0` (tag
`v8.0.0`) and `9.0.0` (tag `v9.0.0`). See the [root README](../../README.md) for branch
status.

## Configure

Keep the connection string in configuration. Choose the mode explicitly with
`CompatibilityMode(...)`; the resolved server mode must match it after open.

```csharp
using Microsoft.EntityFrameworkCore;
using OpenGaussConnector;

protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    => optionsBuilder.UseOpenGauss(
        connectionString,
        options => options.CompatibilityMode(OpenGaussCompatibilityMode.PG));
```

`CompatibilityMode` accepts `PG`, `A`, `B`, `C` or `D`; it is never `Auto`. `Auto` is
available in the connection string/Connector settings and is resolved and validated when the
connection opens. Configure the expected mode when it is not PG. Connection authentication,
TLS, pooling and routing stay `OpenGaussConnector` settings and are never rewritten by the
provider. `Multiplexing=true` is rejected in every mode.

Mode-aware behavior includes backtick identifiers and `CONCAT` in B; B-mode integer `~`,
`^` and `/` use signed casts and `DIV`; A-mode empty strings/NULL behavior, DateOnly
conversion and `ESCAPE chr(1)` for two-argument `LIKE`; decimal uses `numeric` and `ulong`
uses `numeric(20,0)` consistently. `DateTimeOffset` maps to `timestamp with time zone` and
normalizes nonzero offsets to the same UTC instant for scalar parameters, literals and
one-dimensional array elements. `EnsureDeleted` opens its maintenance connection in `Auto`
mode and quotes the target name for that session, so the target database may use a
different compatibility mode from the maintenance database.

## Options and behavior

`OpenGaussDbContextOptionsBuilder` exposes:

- `CompatibilityMode`, `CommandTimeout`
- `EnableRetryOnFailure` (opt-in; transient SQLSTATE/connection failures including `57P01`;
  cancellation, unknown commit outcomes, migrations and destructive schema operations are
  not retried)
- `MaxBatchSize` (default one; opt-in larger modification batches)
- `UseNodaTime` (opt-in NodaTime scalar mappings through the public
  `OpenGaussConnector.NodaTime` plugin; disabled by default)
- `MapEnum<TEnum>`, `MapComposite<T>` and `MapDomain<TUnderlying>` for native openGauss
  types named `schema.type` (configure each mapped property with the same `HasColumnType`)
- `MigrationsAssembly`, `MigrationsHistoryTable`
- `UseQuerySplittingBehavior`, `UseRelationalNulls`

Modification batches contain one command by default; `MaxBatchSize(n)` is opt-in and is
compatible with Connector `ReWriteBatchedInserts=true`. Split queries buffer earlier result
sets because the Connector permits one active command per connection. Typed null constants
in projections/unions are emitted as `CAST(NULL AS <store type>)`. Migrations history is
unqualified unless a schema is configured; EF9/10 migration locks are transaction-scoped
`LOCK TABLE ... IN EXCLUSIVE MODE`.

The provider supports relational model building (relationships, TPH/TPT/TPC, owned/split
types, complex types), scalar mappings and explicit parameters, common LINQ translations,
raw SQL, `EF.Functions.Collate`, set-based `ExecuteUpdate`/`ExecuteDelete`, writes/concurrency,
transactions and savepoints, local `TransactionScope`, schema creation, migrations,
`HasData` seeding, reverse engineering/scaffolding, compiled models, diagnostics and
interceptors. One-dimensional primitive/enum arrays, rectangular rank-2 multidimensional
arrays (`T[,]`) and `DateTimeOffset[]` are supported across PG/A/B/C/D. Built-in range types
(`int4range`, `int8range`, `numrange`, `daterange`,
`tsrange`, `tstzrange`) map through `OpenGaussRange<T>`. `UseHiLo` configures a sequence-
backed hi-lo generator (default block 10). `UseOpenGauss(OpenGaussDataSource, ...)` accepts a
caller-owned data source and uses its pool without disposing it. With `UseNodaTime()`, the
public Connector plugin maps `Instant`, `LocalDate`, `LocalTime`, `LocalDateTime`,
`OffsetTime`, `OffsetDateTime`, `ZonedDateTime`, `Duration` and `Period`; non-UTC timestamp
values are normalized to UTC before parameters reach the Connector, and A-mode `LocalDate`
uses the server's timestamp compatibility representation.
JSON/JSONB scalar string columns, EF `OwnsOne(...).ToJson()` owned objects, and
`OwnsMany(...).ToJson()`/primitive `List<T>` properties inside JSON are supported, including
path predicates, `Any`/`Contains` collection queries and partial updates. Scalar
schema-qualified database functions map through `HasDbFunction` in projections and
predicates. EF stored-procedure insert/update/delete mappings generate mode-aware `CALL`
statements, including output key and rows-affected parameters in PG/A/B/C/D; B-mode
single-query wrapper procedures normalize their string OUT uservars before EF propagation.
JSON-backed jagged arrays (`T[][]`, except native `byte[][]`), native enum/composite/domain
values, binary COPY through `DbContext.BulkCopy`/`BulkCopyAsync<TEntity>`, the
`OpenGaussStoredProcedureScaffolder` catalog/code-generation extension, and automatic
database/schema creation in `EnsureCreated` are also available.

### EF Core 10 extension usage

```csharp
// Jagged arrays are stored as JSONB by default (or explicit json/jsonb via HasColumnType).
public int[][] Shape { get; set; } = [];

// Native user types: options and model store type must use the same name.
optionsBuilder.UseOpenGauss(connectionString, b => b
    .MapEnum<Mood>("gaussdb.mood")
    .MapComposite<Pair>("gaussdb.pair")
    .MapDomain<int>("gaussdb.positive_int"));
modelBuilder.Entity<Item>().Property(x => x.Mood).HasColumnType("gaussdb.mood");
modelBuilder.Entity<Item>().Property(x => x.Score).HasColumnType("gaussdb.positive_int");
modelBuilder.Entity<Item>().Property(x => x.Pair).HasColumnType("gaussdb.pair");

// Bulk insert of mapped scalar rows through the Connector binary COPY API.
long copied = await context.BulkCopyAsync(items);

// Read routines and generate model code at design time.
var routines = await OpenGaussStoredProcedureScaffolder.ReadAsync(
    connectionString, schema: "gaussdb");
string source = OpenGaussStoredProcedureScaffolder.GenerateModelCode(routines);
```

Jagged arrays preserve inner lengths including empty arrays; LINQ translation of their
elements is not provided because the column is a JSON document. Native user types must
exist before a context with those mappings opens, and Connector's public enum name
translator determines labels. Composites map as whole values, not decomposed SQL fields.
The routine scaffolder emits compilable `HasDbFunction` mappings for input-only functions
and entity-mapping templates/comments for procedures and OUT parameters; EF's relational
model has no automatic procedure/entity association, so entity CRUD mappings remain
explicit. Bulk copy covers mapped scalar table rows and skips generated `OnAdd`/
`OnAddOrUpdate` keys; it is not a graph/owned/TPH bulk API.

## Not supported or not yet implemented

This is not a full EF Core/openGauss parity claim. The complete list with ownership and
reopening conditions is in the
[deferred capability table](../../docs/efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features).

Not implemented by the provider (not a server-unsupported claim):

- Rectangular rank-3+ arrays, multiranges (absent from the fixed openGauss 7.0.0 server), PostGIS,
  precompiled queries/Native AOT/trimming claims, EF multiplexing and distributed
  transaction promotion.
- openGauss 6.0.6, HA/primary-standby or modes outside PG/A/B/C/D; binaries or evidence
  from another EF Core major branch.

Confirmed limits of the fixed openGauss 7.0.0 target: `rowversion` is unavailable;
temporal precision is `0..6` (precision 7/12 tests are unsupported); B-mode savepoint names
containing a backtick are rejected by the server. The server reports `server_version` 9.2.4;
the provider never uses that number to infer PostgreSQL parity.

`EnsureCreated` automatically creates a missing target database and missing model schemas
before creating tables when the connection user has `CREATEDB`/`CREATE` privileges. The
database owner is the connection username and `DBCOMPATIBILITY` is the configured provider
mode; permission failures such as SQLSTATE `42501` are propagated. `EnsureDeleted` follows
EF's destructive semantics.

## Migrations and scaffolding

Use the normal EF design-time commands with a design-time factory or application startup
and an externally supplied connection string. The isolated consumer verification covers:

```powershell
dotnet ef migrations add InitialCreate
dotnet ef migrations script --idempotent --output migrations.sql
dotnet ef database update
dotnet ef database update 0
dotnet ef dbcontext scaffold "<connection string>" OpenGauss.EntityFrameworkCore --no-onconfiguring
```

Generated migration code configures `UseOpenGauss` with the resolved mode. Migration
`add/script/update/rollback/scaffold` and compile were verified in PG/A/B/C/D with
`dotnet ef` 10.0.15, packed provider 10.0.0 and Connector 0.2.2. Scaffolding emits warnings
and skips unsupported store types rather than inventing CLR mappings. EnsureCreated can
create missing schemas and databases; migrations themselves do not create schemas
automatically.

## Verification

The EF10 release version is **`10.0.0`**, released from tag `v10.0.0` and published on
NuGet. The clean-clone release walkthrough on 2026-12-24 is recorded in the
[progress document](../../docs/efcore-opengauss-development-progress.md): offline solution
**849 passed / 0 failed / 2 skipped** (unit 219, functional 17, specification 613/2);
walkthrough build `Sharp.OpenGauss.EntityFrameworkCore.10.0.0.nupkg` 90819 bytes
(`.snupkg` 33259 bytes, `lib/net10.0`) passed shape and isolated offline consumer checks
in **5/5 modes**; base live provider suite **210 passed / 0 failed / 2 skipped per mode**
(optional PG-only permission/delete fixtures not supplied); official query-spec
**398 passed / 9 skipped / 0 failed per mode**; feature probe **60 passed / 0 failed**
dry-run and live; migration validation sample **PASS** generate-only and live in all five
modes (apply, insert, upgrade, rollback preserve/reapply twice, rollback to zero and
cleanup). The earlier full-fixture live provider run reached PG 224/0/0 and A/B/C/D
210/0/2; earlier isolated live packed consumer 5/5 modes and `dotnet-ef` 10.0.15 live
update/rollback/scaffold-compile all modes also passed.

Remote GitHub Actions CI run `51527514881` on commit `78b7ce3` passed on `windows-latest`
and `ubuntu-latest` with the `efcore.oceanbase`-aligned workflow (.NET 10/9/8 SDKs,
Release tests, pack and package-shape validation). Tag workflow run `51532005014`
(attempt 3) passed on `windows-latest` with Release tests, pack/shape validation, the
isolated package consumer in PG/A/B/C/D, artifact upload and NuGet Trusted Publishing
publish. `Sharp.OpenGauss.EntityFrameworkCore` `10.0.0` is published on NuGet; the
published package matches the tag CI artifact entry-for-entry, with only NuGet's added
`.signature.p7s` differing.

For architecture, branch rules, feature IDs and the release checklist see the
[documentation index](../../docs/README.md), [design](../../docs/efcore-opengauss-design.md),
[feature inventory](../../docs/efcore-opengauss-feature-inventory.md) and
[repository guidelines](../../docs/repository-guidelines.md).
