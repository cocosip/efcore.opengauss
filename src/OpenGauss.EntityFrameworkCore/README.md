# Sharp.OpenGauss.EntityFrameworkCore

[![CI/CD](https://github.com/cocosip/efcore.opengauss/actions/workflows/ci-cd.yml/badge.svg?branch=efcore/8.0)](https://github.com/cocosip/efcore.opengauss/actions/workflows/ci-cd.yml)
[![NuGet](https://img.shields.io/badge/nuget-v8.0.0-orange.svg?logo=nuget)](https://www.nuget.org/packages/Sharp.OpenGauss.EntityFrameworkCore/8.0.0)
[![NuGet downloads](https://img.shields.io/nuget/dt/Sharp.OpenGauss.EntityFrameworkCore.svg)](https://www.nuget.org/packages/Sharp.OpenGauss.EntityFrameworkCore/)
[![License](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/cocosip/efcore.opengauss/blob/efcore/8.0/LICENSE)

Entity Framework Core 8 provider for openGauss 7.0.0 LTS single-node deployments across
the **PG, A, B, C and D** compatibility modes exposed by `OpenGaussConnector`. One package
and one branch support every mode; there are no per-mode packages or branches. **Release
version: `8.0.0` (`net8.0`, EF Core `[8.0.0, 9.0.0)`).**

## Packages

| Package | Version | Purpose |
| --- | --- | --- |
| `Sharp.OpenGauss.EntityFrameworkCore` | [![NuGet](https://img.shields.io/badge/nuget-v8.0.0-orange.svg?logo=nuget)](https://www.nuget.org/packages/Sharp.OpenGauss.EntityFrameworkCore/8.0.0) | EF Core 8 provider for openGauss PG/A/B/C/D. |

## Install

```shell
dotnet add package Sharp.OpenGauss.EntityFrameworkCore --version 8.0.0
```

Target framework: `net8.0`. EF Core dependency: `[8.0.0, 9.0.0)`.
`OpenGaussConnector` is pinned to exact `[0.2.2]`. EF Core 9 and 10 are released on
`efcore/9.0` and `efcore/10.0` as `9.0.0` (tag `v9.0.0`) and `10.0.0` (tag `v10.0.0`)
with their own branch evidence. See the
[root README](../../README.md) for branch status.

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

Mode-aware behavior includes backtick identifiers and `CONCAT` in B; B-mode integer `~`
and `/` use signed casts and unary parentheses, with `DIV` for integer division; A-mode
empty strings/NULL behavior, DateOnly
conversion and `ESCAPE chr(1)` for two-argument `LIKE`; decimal uses `numeric` and `ulong`
uses `numeric(20,0)` consistently. `DateTimeOffset` maps to `timestamp with time zone` and
normalizes nonzero offsets to the same UTC instant for scalar parameters, literals and
one-dimensional array elements. `EnsureDeleted` opens its maintenance connection in `Auto`
mode and quotes the target name for that session, so the target database may use a
different compatibility mode from the maintenance database. EF8's Relational SQL
expression tree does not represent integer bitwise XOR, so `^` is not translated to SQL
(top-level projection may evaluate it on the client; predicates fail translation).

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
unqualified unless a schema is configured. EF Core 8 exposes no migration database-lock
API: serialize `Migrate`/`MigrateAsync` calls externally and apply targeted rollback via
`IMigrator.MigrateAsync(target)` (the `Database.MigrateAsync` facade has no target overload
in EF8). EF9/10 branches add transaction-scoped `LOCK TABLE ... IN EXCLUSIVE MODE`.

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

EF8 acceptance and API differences from EF9/10:

- Parameterized primitive collections default to one array parameter translated with
  `unnest(...) WITH ORDINALITY`; `EF.Constant` is unavailable and empty inline collection
  roots fail with EF's standard "Empty collections are not supported" error.
- `HasPendingModelChanges()` detects model/snapshot differences, but EF8 has no
  `PendingModelChangesWarning` automatic `Migrate` rejection and no `UseSeeding`/
  `UseAsyncSeeding` runtime hooks.
- Compiled models require public mapping types exposing a public static `Default`;
  `OpenGaussIntTypeMapping.Default` and `OpenGaussScalarTypeMapping.Default` satisfy that
  contract. EF8's JSON collection reader/writers are used for array JSON payloads.
- EF8's NuGet `Relational.Specification.Tests` package does not ship the source-only
  ModelBuilder test bases, and its query-spec package omits EF9's AdHoc base classes;
  provider unit tests cover model building and live query specs record the branch's
  actual pass/skip counts.

### Provider extension usage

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
- openGauss 6.0.6, HA/primary-standby or modes outside PG/A/B/C/D (EF9/10 are separate
  branches with their own evidence).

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

Generated migration code configures `UseOpenGauss` with the resolved mode. Offline
`dotnet ef` 8.0.34 migration `add`/`script` generation and compilation, plus live
`database update`/rollback and `dbcontext scaffold` compilation were verified in
PG/A/B/C/D with the packed provider 8.0.0 and Connector 0.2.2. Scaffolding emits warnings
and skips unsupported store types rather than inventing CLR mappings. EnsureCreated can
create missing schemas and databases; migrations themselves do not create schemas
automatically.

## Verification

The current EF8 evidence is recorded in the
[progress document](../../docs/efcore-opengauss-development-progress.md): offline solution
245 passed / 0 failed / 0 skipped; live provider matrix on openGauss 7.0.0 LTS PG 199
passed / 1 skipped and A/B/C/D 192 passed / 2 skipped; official query-spec 179 passed /
10 skipped / 0 failed per mode; packed isolated consumer live in PG/A/B/C/D; `dotnet-ef`
8.0.34 live
update/rollback/scaffold-compile in PG/A/B/C/D; live migration sample PASS and feature
probe 60/60. The clean-clone release walkthrough on 2026-12-24 re-verified audited offline
tests (245/0/0), pack/isolated offline consumer (5/5 modes), base live provider matrix
(192/0/2 per mode), query-spec (179/10/0 per mode), and samples dry-run/live (probe 60/0;
migration sample PASS all modes). Remote Windows/Linux GitHub Actions branch CI run
`51521677999` passed on `5cc2ae1` with the `efcore.oceanbase`-aligned workflow. Tag
`v8.0.0` passed tag workflow run `51532004258` (attempt 2): Release tests, pack/shape
validation, isolated package consumer in PG/A/B/C/D, artifact upload and NuGet Trusted
Publishing publish. **`Sharp.OpenGauss.EntityFrameworkCore` `8.0.0` is published on
NuGet; the published package matches the tagged CI artifact entry-for-entry, with only
NuGet's added `.signature.p7s` differing.** EF9/10 separate evidence does not replace EF8
acceptance.

For architecture, branch rules, feature IDs and the release checklist see the
[documentation index](../../docs/README.md), [design](../../docs/efcore-opengauss-design.md),
[feature inventory](../../docs/efcore-opengauss-feature-inventory.md) and
[repository guidelines](../../docs/repository-guidelines.md).
