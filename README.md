# openGauss Entity Framework Core provider

[![CI/CD](https://github.com/cocosip/efcore.opengauss/actions/workflows/ci-cd.yml/badge.svg?branch=efcore/8.0)](https://github.com/cocosip/efcore.opengauss/actions/workflows/ci-cd.yml)
[![NuGet](https://img.shields.io/badge/nuget-v8.0.1-orange.svg?logo=nuget)](https://www.nuget.org/packages/Sharp.OpenGauss.EntityFrameworkCore/8.0.1)
[![NuGet downloads](https://img.shields.io/badge/nuget/dt/Sharp.OpenGauss.EntityFrameworkCore.svg)](https://www.nuget.org/packages/Sharp.OpenGauss.EntityFrameworkCore/)
[![License](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

Entity Framework Core 8 provider for openGauss 7.0.0 LTS single-node deployments, built on
the public [OpenGaussConnector](https://www.nuget.org/packages/OpenGaussConnector) ADO.NET
API. One provider package supports the **PG, A, B, C and D** compatibility modes with
mode-aware SQL, type mappings, migrations and reverse engineering.

## Current status

| EF Core | Branch | Package version | Target | EF Core dependency | Status |
| --- | --- | --- | --- | --- | --- |
| 10 | `efcore/10.0` | `10.0.1` | `net10.0` | `[10.0.0, 11.0.0)` | Prepared for release (`10.0.0` published) |
| 9 | `efcore/9.0` | `9.0.1` | `net9.0` | `[9.0.0, 10.0.0)` | Prepared for release (`9.0.0` published) |
| 8 | `efcore/8.0` (this branch) | `8.0.1` | `net8.0` | `[8.0.0, 9.0.0)` | Prepared for release (`8.0.0` published) |

- EF Core 8, 9 and 10 are separate long-lived branches with independent source, tests and
  acceptance evidence; binaries are not shared across majors. `dev` is reserved for the
  next EF major (11), and `master` is the shared documentation and policy baseline.
- The provider passes offline tests, package verification, live openGauss 7.0.0 LTS
  PG/A/B/C/D acceptance, migrations, scaffolding and sample probes on this branch. See
  the [feature inventory](docs/efcore-opengauss-feature-inventory.md) for the per-feature
  state and the [development progress](docs/efcore-opengauss-development-progress.md) for
  the current verification summary.
- `OpenGaussConnector` versions are managed centrally in
  [Directory.Packages.props](Directory.Packages.props); the provider uses only its public
  API.
- `10.0.1` / `9.0.1` / `8.0.1` are maintenance releases that refresh the centrally managed
  Connector dependency and migrate unit/functional tests to `xunit.v3` with
  Microsoft.Testing.Platform; official EF relational specification suites remain on
  VSTest. Public provider APIs and EF Core dependency ranges are unchanged.

## Install

```shell
dotnet add package Sharp.OpenGauss.EntityFrameworkCore --version 8.0.1
```

Install the provider matching your EF Core major. Use the branch/version table above to
select the matching release.

## Quick start

Keep the connection string in application configuration and choose the expected mode
explicitly:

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

// EnsureCreated creates a missing target database and model schemas when the connection
// user has CREATEDB/CREATE privileges, then creates the current model's tables.
await context.Database.EnsureCreatedAsync();
context.Orders.Add(new Order { Number = "SO-1001" });
await context.SaveChangesAsync();
```

`CompatibilityMode` accepts `PG`, `A`, `B`, `C` or `D`. `Auto` is resolved by the Connector
when the connection opens and is validated against the configured mode. Connection
authentication, TLS, pooling and routing remain `OpenGaussConnector` settings and are never
rewritten by the provider. `Multiplexing=true` is rejected in every mode. See the
[package guide](src/OpenGauss.EntityFrameworkCore/README.md) for options, migrations,
scaffolding, retries and mode differences.

## Supported scope

- EF Core relational modeling: keys, relationships, inheritance (TPH/TPT/TPC), owned types,
  table splitting and complex types.
- Scalar mappings and parameters across PG/A/B/C/D: numeric, decimal, floating point,
  string, binary, Guid, temporal and `interval` types, one-dimensional primitive/enum
  arrays, rectangular rank-2 arrays (`T[,]`), built-in range types via `OpenGaussRange<T>`,
  and JSON-backed jagged arrays (`T[][]`, except native `byte[][]`). Nonzero-offset
  `DateTimeOffset` values normalize to UTC.
- LINQ query translation for filtering, projection, joins, aggregates, grouping, set
  operations, paging, raw SQL, set-based `ExecuteUpdate`/`ExecuteDelete`,
  `EF.Functions.Collate` and scalar/schema-qualified `HasDbFunction` mappings.
- Writes and concurrency: `serial`/`bigserial` keys with `RETURNING`, defaults, generated
  values, optimistic concurrency, graph saves, opt-in `MaxBatchSize` batching and Connector
  `ReWriteBatchedInserts` compatibility.
- Transactions, savepoints, local `TransactionScope` and opt-in retrying execution strategy
  (including transient server termination SQLSTATE `57P01`).
- Schema creation, database existence checks, migrations (history, `HasPendingModelChanges`
  detection, `HasData` seeding and idempotent scripts), reverse engineering, compiled
  models, `dotnet ef` design-time tooling, caller-owned `OpenGaussDataSource` overloads
  and opt-in NodaTime mappings through the public `OpenGaussConnector.NodaTime` plugin.
- JSON/JSONB scalar columns, `OwnsOne(...).ToJson()` owned objects,
  `OwnsMany(...).ToJson()`/primitive collections inside JSON, native enum/composite/domain
  mappings, EF stored-procedure mappings, the `OpenGaussStoredProcedureScaffolder` routine
  extension, `DbContext.BulkCopy`/`BulkCopyAsync<TEntity>` over Connector binary COPY and
  automatic database/schema creation in `EnsureCreated`.
- Diagnostics, interceptors and a package/CLI consumer verification path.

### EF Core 8 notes

- Parameterized primitive collections default to one array parameter; `EF.Constant` is
  unavailable and empty inline collection roots fail with EF's standard error.
- Integer bitwise XOR has no SQL representation in EF8's SQL expression tree and is not
  translated to SQL.
- EF8 has no migration database-lock API; serialize `Migrate`/`MigrateAsync` calls
  externally and apply targeted rollback through `IMigrator.MigrateAsync(target)`.
- `HasPendingModelChanges()` is available, but automatic `PendingModelChangesWarning`
  rejection and `UseSeeding`/`UseAsyncSeeding` are EF9+ APIs. Compiled models require
  public mapping types with a public static `Default`.

The provider consumes only public `OpenGaussConnector` APIs. Protocol, authentication, TLS,
pooling and wire codecs belong to the connector; EF modeling, translation, updates,
schema/migrations and reverse engineering belong here.

## Not implemented yet

The following are deliberately outside the first-release scope. None is a claim that
openGauss itself cannot do the corresponding operation; the
[inventory decisions](docs/efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features)
record ownership and reopening conditions.

| Capability | Current status / reason |
| --- | --- |
| Multiranges (`int4multirange`, etc.) | Absent from the fixed openGauss 7.0.0 server (`42704`); not live-accepted. |
| PostGIS and other optional extensions | No provider integration or dependency is included; PostGIS is absent from the fixed server image (`42883`). |
| Precompiled queries, Native AOT and trimming | Deferred while official EF Core tooling and Connector trim/AOT metadata remain unstable; compiled models are supported. |
| EF multiplexing; distributed transaction promotion | Multiplexing is rejected in every mode; distributed transaction promotion is unsupported. |
| openGauss 6.0.6, HA/primary-standby, other compatibility modes | Outside the single-node openGauss 7.0.0 PG/A/B/C/D acceptance scope; no claim is made. EF Core 9/10 have separate branches and evidence. |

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

## Building and testing

Build with a .NET SDK that supports the branch target framework (`net8.0` on this branch):

```powershell
dotnet build OpenGauss.EntityFrameworkCore.slnx -c Release --nologo
dotnet test OpenGauss.EntityFrameworkCore.slnx -c Release --nologo -v:minimal
dotnet vstest tests/OpenGauss.EntityFrameworkCore.SpecificationTests/bin/Release/net8.0/OpenGauss.EntityFrameworkCore.SpecificationTests.dll
dotnet pack src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release -o artifacts/release --nologo
./tests/OpenGauss.EntityFrameworkCore.PackageConsumer/Verify-Package.ps1 `
  -PackagePath artifacts/release/Sharp.OpenGauss.EntityFrameworkCore.8.0.1.nupkg -RunConsumer
```

The default solution is offline. Live provider tests are explicit opt-in:

```powershell
$env:OPENGAUSS_RUN_LIVE_TESTS = '1'
$env:OPENGAUSS_TEST_CONNECTION_STRING = '<authorized dedicated test connection>'
$env:OPENGAUSS_TEST_COMPAT_MODE = 'PG' # or A, B, C, D
dotnet run --project tests/OpenGauss.EntityFrameworkCore.LiveTests/OpenGauss.EntityFrameworkCore.LiveTests.csproj -c Release
```

`global.json` selects `Microsoft.Testing.Platform` for `dotnet test`. Provider-owned unit
and functional tests use `xunit.v3`. The official EF relational specification packages
still target xUnit 2, so those projects are built by the solution and run with
`dotnet vstest` instead of the MTP `dotnet test` command.

The opt-in official query/store-backed specification suite reads its connection string
from a mode-specific variable:

```powershell
$env:OPENGAUSS_TEST_COMPAT_MODE = 'PG'
$env:OPENGAUSS_QUERY_SPEC_CONNECTION_STRING_PG = '<authorized connection>'
dotnet build tests/OpenGauss.EntityFrameworkCore.QuerySpecificationTests/OpenGauss.EntityFrameworkCore.QuerySpecificationTests.csproj -c Release --nologo
dotnet vstest tests/OpenGauss.EntityFrameworkCore.QuerySpecificationTests/bin/Release/net8.0/OpenGauss.EntityFrameworkCore.QuerySpecificationTests.dll
```

Live tests create and remove only authorized objects; temporary databases/schemas must be
cleaned up. Never commit credentials or connection strings. `EnsureDeleted` follows EF's
destructive semantics and may drop the target database. `EnsureCreated` automatically
creates a missing target database and model schemas only when the connection user has
`CREATEDB`/`CREATE` privileges; otherwise the server error (for example SQLSTATE `42501`)
is propagated. See the [progress document](docs/efcore-opengauss-development-progress.md)
for current results.

## Contributing

Read [AGENTS.md](AGENTS.md) and the [repository guidelines](docs/repository-guidelines.md)
before changing behavior. Keep feature IDs stable, update the owning document in place,
separate implementation from live acceptance, and name the affected feature IDs in reviews.
No push, tag or package publish occurs without explicit user authorization.
