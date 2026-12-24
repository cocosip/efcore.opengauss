# openGauss Entity Framework Core provider

[![CI/CD](https://github.com/cocosip/efcore.opengauss/actions/workflows/ci-cd.yml/badge.svg?branch=efcore/8.0)](https://github.com/cocosip/efcore.opengauss/actions/workflows/ci-cd.yml)
[![NuGet](https://img.shields.io/nuget/v/Sharp.OpenGauss.EntityFrameworkCore.svg)](https://www.nuget.org/packages/Sharp.OpenGauss.EntityFrameworkCore/)
[![NuGet downloads](https://img.shields.io/nuget/dt/Sharp.OpenGauss.EntityFrameworkCore.svg)](https://www.nuget.org/packages/Sharp.OpenGauss.EntityFrameworkCore/)
[![OpenGaussConnector](https://img.shields.io/nuget/v/OpenGaussConnector.svg?label=OpenGaussConnector)](https://www.nuget.org/packages/OpenGaussConnector/)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)

Entity Framework Core provider for openGauss 7.0.0 LTS single-node deployments, built on the
public [OpenGaussConnector](https://www.nuget.org/packages/OpenGaussConnector) ADO.NET API.
It supports the **PG, A, B, C and D** compatibility modes in one provider package and one
version branch, with mode-aware SQL, type mappings, migrations and reverse engineering.

## Release status

EF Core 8 on `efcore/8.0` is ported from the EF Core 9 provider branch to `net8.0`
against openGauss 7.0.0 LTS with `OpenGaussConnector` 0.2.2. EF8 results on 2026-12-24
include **live openGauss PG/A/B/C/D acceptance**: the full-fixture provider run reached PG
199 passed / 1 skipped and A/B/C/D 192 passed / 2 skipped; the base-fixture release
walkthrough reached 192 passed / 0 failed / 2 skipped per mode; official query-spec
**179 passed / 10 skipped / 0 failed per mode**; packed isolated consumer live in all
modes; `dotnet-ef` 8.0.34 live update/rollback and scaffold-compile in all modes; live
migration sample PASS and feature probe 60/60; plus **245 offline tests passed / 0 failed /
0 skipped** (unit 219, functional 17, specification 9).

**Release version: `8.0.0` (`net8.0`).** A clean-clone walkthrough on 2026-12-24
re-verified audited offline tests, pack/isolated consumer, official query-spec, base live
provider matrix, sample probe (60/0 dry-run and live) and migration sample (PASS
generate-only and live) against fresh PG/A/B/C/D databases. Commit `e0febfc` passed remote
Windows/Linux GitHub Actions CI (run `51505859355`); branch head `5cc2ae1` passed both
operating systems in run `51521677999` with the `efcore.oceanbase`-aligned workflow. Tag
`v8.0.0` passed tag CI run `51532004258` (attempt 2): Release tests, pack and package-shape
validation, the isolated package consumer in PG/A/B/C/D, artifact upload and the NuGet
Trusted Publishing publish job. **`Sharp.OpenGauss.EntityFrameworkCore` `8.0.0` is
published on NuGet; the published package matches the tagged CI artifact entry-for-entry,
with only NuGet's added `.signature.p7s` differing.**

This is a first-release scope claim, not "all of EF Core" or "all openGauss
capabilities". The [feature inventory](docs/efcore-opengauss-feature-inventory.md)
records **68 Verified / 1 Not applicable on EF8 (MIG-07)** features; PKG-04 tag-run
consumer and PKG-09 release execution are closed. EF Core 8 includes JSON-backed jagged arrays
(`T[][]`), native enum/composite/domain mappings, a stored-procedure/function scaffolder
extension, EF bulk copy over Connector binary COPY and automatic database/schema creation
in `EnsureCreated`. **Multiranges, PostGIS, precompiled/AOT, EF multiplexing, distributed
transaction promotion and openGauss versions/HA/modes outside the fixed scope remain
outside this increment.** See [Not implemented yet](#not-implemented-yet) and the
[remaining work](docs/efcore-opengauss-development-progress.md).

EF8 uses the EF Core 8 API surface: default parameterized collections translate to one
array parameter with `unnest(...) WITH ORDINALITY` (no `EF.Constant`; empty inline
collection roots fail with EF's standard error), integer bitwise XOR has no SQL
representation in EF8's relational expression tree, migrations have no database-lock API
(serialize external migrate calls), `UseSeeding`/`UseAsyncSeeding` and
`PendingModelChangesWarning` are EF9+ APIs while `HasPendingModelChanges()` remains
available, and compiled models require public mapping types with static `Default`.
EF Core 8's NuGet specification package omits the source-only ModelBuilder test bases;
provider model/DDL/CRUD tests cover that family on this branch.

EF Core 9 on `efcore/9.0` (release `9.0.0`, tag `v9.0.0`, tag run `51532005359`) and
EF Core 10 on `efcore/10.0` (release `10.0.0`, tag `v10.0.0`, tag run `51532005014`) are
independently released on their own branches with separate local/live/sample evidence,
Windows/Linux CI and published NuGet packages.

## Packages

| Package | Version | Purpose |
| --- | --- | --- |
| `Sharp.OpenGauss.EntityFrameworkCore` | [![NuGet](https://img.shields.io/nuget/v/Sharp.OpenGauss.EntityFrameworkCore.svg)](https://www.nuget.org/packages/Sharp.OpenGauss.EntityFrameworkCore/) | EF Core provider for openGauss PG/A/B/C/D. |
| `OpenGaussConnector` | [![NuGet](https://img.shields.io/nuget/v/OpenGaussConnector.svg)](https://www.nuget.org/packages/OpenGaussConnector/) | ADO.NET connector dependency (pinned exact `[0.2.2]`). |
| `OpenGaussConnector.NodaTime` | [![NuGet](https://img.shields.io/nuget/v/OpenGaussConnector.NodaTime.svg)](https://www.nuget.org/packages/OpenGaussConnector.NodaTime/) | NodaTime type plugin dependency (pinned exact `[0.2.2]`). |

## Install

```shell
dotnet add package Sharp.OpenGauss.EntityFrameworkCore --version 8.0.0
```

| EF Core major | Release version | Target framework | EF Core dependency | Branch state |
| --- | --- | --- | --- | --- |
| 10 | 10.0.0 | `net10.0` | `[10.0.0, 11.0.0)` | `efcore/10.0` — released from tag `v10.0.0`; tag CI run `51532005014` verify+publish passed; published on NuGet |
| 9 | 9.0.0 | `net9.0` | `[9.0.0, 10.0.0)` | `efcore/9.0` — released from tag `v9.0.0`; tag CI run `51532005359` verify+publish passed; published on NuGet |
| 8 | 8.0.0 (this branch) | `net8.0` | `[8.0.0, 9.0.0)` | `efcore/8.0` — released from tag `v8.0.0`; tag CI run `51532004258` verify+publish passed; published on NuGet |

`OpenGaussConnector` is pinned to exact `[0.2.2]` on `efcore/8.0` (and on the other EF
major branches). Each EF major is a
separate long-lived branch with its own source, tests and acceptance record; binaries are
not shared across majors. `dev` is reserved for the next EF major (11), and `master` is the
shared documentation/policy baseline.

## Quick start

Choose the mode explicitly and keep the connection string in configuration:

```csharp
using Microsoft.EntityFrameworkCore;
using OpenGaussConnector;

public sealed class AppDbContext(string connectionString) : DbContext
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseOpenGauss(
            connectionString,
            options => options.CompatibilityMode(OpenGaussCompatibilityMode.PG));
}
```

```csharp
var connectionString = configuration.GetConnectionString("OpenGauss")
    ?? throw new InvalidOperationException("Connection string 'OpenGauss' is not configured.");
await using var context = new AppDbContext(connectionString);

// Provision the database/schema outside EF. EnsureCreated creates the current model's tables.
await context.Database.EnsureCreatedAsync();
context.Orders.Add(new Order { Number = "SO-1001" });
await context.SaveChangesAsync();
```

`CompatibilityMode` must match the resolved server mode (`PG`, `A`, `B`, `C` or `D`; `Auto`
is resolved and validated when the connection opens). Connection authentication, TLS,
pooling and routing remain `OpenGaussConnector` settings and are not rewritten by the
provider. See the [package guide](src/OpenGauss.EntityFrameworkCore/README.md) for options,
migrations, scaffolding, retries and mode differences.

## Supported scope

- EF Core relational modeling: keys, relationships (one-to-many, many-to-one, one-to-one,
  many-to-many), inheritance (TPH/TPT/TPC), owned types, table splitting and complex types.
- Scalar mappings and parameters across PG/A/B/C/D: numeric, decimal, floating point,
  string, binary, Guid, temporal and `interval` types, one-dimensional primitive/enum
  arrays, rectangular rank-2 multidimensional arrays (`T[,]`), and built-in
  `int4range`/`int8range`/`numrange`/`daterange`/`tsrange`/`tstzrange` types via
  `OpenGaussRange<T>`. Nonzero-offset `DateTimeOffset` values normalize to UTC.
- LINQ query translation for filtering, projection, joins, aggregates, grouping, set
  operations, paging, raw SQL, set-based `ExecuteUpdate`/`ExecuteDelete` and
  `EF.Functions.Collate` (server-supported collations).
- Writes and concurrency: `serial`/`bigserial` keys with `RETURNING`, defaults, generated
  values, optimistic concurrency, graph saves, opt-in `MaxBatchSize` batching and
  Connector `ReWriteBatchedInserts` compatibility.
- Transactions, savepoints, local `TransactionScope` and opt-in retrying execution strategy
  (including real server termination SQLSTATE `57P01`).
- Schema creation, database existence checks, migrations (history, pending-model detection,
  `HasData` seed operations and idempotent scripts; EF8 serializes migrations externally,
  while EF9/10 branches add transaction-scoped history locks), reverse
  engineering, compiled models, `dotnet ef` design-time tooling, `OpenGaussDataSource`
  overloads (caller-owned pool) and opt-in NodaTime mappings through the public
  `OpenGaussConnector.NodaTime` plugin.
- JSON-backed jagged arrays (`T[][]` and nested jagged shapes), preserving inner lengths including empty arrays;
  rectangular `T[,]` remains a native openGauss array and `byte[][]` remains native
  `bytea[]`.
- Native openGauss enum, composite and domain mappings through `MapEnum<TEnum>`,
  `MapComposite<T>` and `MapDomain<TUnderlying>` options plus `HasColumnType` (whole values;
  types must exist before the mapped context opens).
- JSON/JSONB scalar columns, `OwnsOne(...).ToJson()` owned objects and
  `OwnsMany(...).ToJson()`/primitive collections inside JSON; path predicates, `Any`/`Contains`
  queries, partial updates and owned-collection persistence (with Connector-supported APIs).
- Scalar/schema-qualified database function mapping through EF `HasDbFunction` in
  projections and predicates.
- EF stored-procedure insert/update/delete mapping through
  `InsertUsingStoredProcedure`/`UpdateUsingStoredProcedure`/`DeleteUsingStoredProcedure`,
  including output key and rows-affected parameters in PG/A/C/D.
- Stored-procedure/function metadata scaffolding through
  `OpenGaussStoredProcedureScaffolder`; input-only functions emit compilable `HasDbFunction`
  mappings, while entity CRUD mappings for procedures remain explicit.
- EF bulk-copy extension `DbContext.BulkCopy` / `BulkCopyAsync<TEntity>` over Connector's
  public binary COPY for mapped scalar table rows, including transaction participation.
- Automatic creation of a missing target database and missing model schemas during
  `EnsureCreated` (requires `CREATEDB`/`CREATE` privileges; no silent privilege bypass).
- Diagnostics/interceptors and a package/CLI consumer verification path.

Exact feature IDs, acceptance criteria and evidence are in the
[feature inventory](docs/efcore-opengauss-feature-inventory.md). Default tests are offline;
live tests are opt-in and use externally supplied connection strings.

## Not implemented yet

The following are deliberately outside the first-release scope. None is a claim that
openGauss itself cannot do the corresponding operation; the
[inventory decisions](docs/efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features)
record ownership, recommendation and reopening conditions.

| Capability | Current status / reason |
| --- | --- |
| Multiranges (`int4multirange`, etc.) | Absent from the fixed openGauss 7.0.0 server (`42704`); not live-accepted. |
| PostGIS and other optional extensions | No provider integration or dependency is included; PostGIS is absent from the fixed server image (`42883`). |
| Precompiled queries, Native AOT and trimming | Deferred at user request while official EF Core tooling and Connector trim/AOT metadata remain unstable; compiled models are supported. |
| EF multiplexing; distributed transaction promotion | Multiplexing is rejected in every mode; distributed transaction promotion is unsupported. |
| openGauss 6.0.6, HA/primary-standby, other compatibility modes | Outside the fixed EF8 single-node PG/A/B/C/D acceptance scope; no claim is made. EF9/10 have separate branches and evidence. |

Confirmed limitations of the fixed openGauss 7.0.0 target:

- `rowversion` has no openGauss column type.
- Temporal precision is limited to `0..6`; precision 7/12 tests are not supported.
- In B mode, savepoint names containing a backtick are rejected by the server (the
  Connector surfaces a clear `NotSupportedException`).
- The server reports `server_version` 9.2.4; the provider never uses that number to infer
  PostgreSQL feature parity.

## Documentation

| Topic | Document |
| --- | --- |
| Package usage, options, examples and mode differences | [Package guide](src/OpenGauss.EntityFrameworkCore/README.md) |
| Architecture, contracts, type mappings and branch policy | [Design baseline](docs/efcore-opengauss-design.md) |
| Feature IDs, status, evidence and deferred capability decisions | [Feature inventory](docs/efcore-opengauss-feature-inventory.md) |
| Current results, release gates and remaining work | [Development progress](docs/efcore-opengauss-development-progress.md) |
| Repository rules and provider/Connector boundary | [Repository guidelines](docs/repository-guidelines.md) |
| Runnable console and migration probes | [Samples](samples/README.md) |
| Documentation index | [docs/README.md](docs/README.md) |

## Repository layout

    src/OpenGauss.EntityFrameworkCore/          EF Core provider
    tests/                                      Unit, functional, specification, query-spec, live and package consumers
    samples/                                    Feature probe and migration validation consoles
    docs/                                       Architecture, feature inventory, progress and repository rules
    .github/workflows/                          CI/CD workflow

The provider consumes only public `OpenGaussConnector` APIs. Protocol, authentication, TLS,
pooling and wire codecs belong to the connector; EF modeling, translation, updates,
schema/migrations and reverse engineering belong here.

## Building and testing

Builds the `net8.0` provider with .NET SDK 10.0.403 (or another SDK supporting `net8.0`)
on `efcore/8.0`:

```powershell
dotnet build OpenGauss.EntityFrameworkCore.slnx -c Release --nologo
dotnet test OpenGauss.EntityFrameworkCore.slnx -c Release --nologo -v:minimal -m:1 -nr:false
dotnet pack src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release -o artifacts/release --nologo
./tests/OpenGauss.EntityFrameworkCore.PackageConsumer/Verify-Package.ps1 `
  -PackagePath artifacts/release/Sharp.OpenGauss.EntityFrameworkCore.8.0.0.nupkg -RunConsumer
```

The default solution is offline. Live provider tests are explicit opt-in:

```powershell
$env:OPENGAUSS_RUN_LIVE_TESTS = '1'
$env:OPENGAUSS_TEST_CONNECTION_STRING = '<authorized dedicated test connection>'
$env:OPENGAUSS_TEST_COMPAT_MODE = 'PG' # or A, B, C, D
dotnet run --project tests/OpenGauss.EntityFrameworkCore.LiveTests/OpenGauss.EntityFrameworkCore.LiveTests.csproj -c Release
```

The opt-in official query/store-backed specification suite uses mode-specific variables:

```powershell
$env:OPENGAUSS_TEST_COMPAT_MODE = 'PG'
$env:OPENGAUSS_QUERY_SPEC_CONNECTION_STRING = '<authorized connection>'
dotnet test tests/OpenGauss.EntityFrameworkCore.QuerySpecificationTests/OpenGauss.EntityFrameworkCore.QuerySpecificationTests.csproj -c Release --nologo -v:minimal
```

Live tests create and remove only authorized objects; temporary databases/schemas must be
cleaned up. Never commit credentials or connection strings. `EnsureDeleted` follows EF's
destructive semantics and may drop the target database. `EnsureCreated` automatically
creates a missing target database and model schemas only when the connection user has
`CREATEDB`/`CREATE` privileges; otherwise the server error (for example SQLSTATE `42501`)
is propagated. See the [progress document](docs/efcore-opengauss-development-progress.md)
for current results, log paths and release gates.

## Contributing

Read [AGENTS.md](AGENTS.md) and the [repository guidelines](docs/repository-guidelines.md)
before changing behavior. Keep feature IDs stable, update the owning document in place,
separate implementation from live acceptance, and name the affected feature IDs in reviews.
No push, tag or package publish occurs without explicit user authorization.
