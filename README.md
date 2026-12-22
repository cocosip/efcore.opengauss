# efcore.opengauss

Entity Framework Core provider for openGauss, built on the public
`OpenGaussConnector` API. The EF Core 10 implementation is developed on
`efcore/10.0`; the single provider supports the Connector-exposed openGauss
compatibility modes PG, A, B, C and D together.

## Current status

- EF Core 10 provider on `efcore/10.0` builds with 0 warnings / 0 errors.
- Default solution offline tests: 816 passed, 0 failed, 2 documented skips (unit 186,
  functional 17, specification 613 passed / 2 skipped). The specification project includes
  seven selected official Relational model-builder families; skipped rowversion and
  temporal-precision-12 cases are recorded in the progress document.
- `Sharp.OpenGauss.EntityFrameworkCore` `10.0.0` packs with a `net10.0` asset and a bounded
  EF Core `[10.0.0, 11.0.0)` dependency plus an exact `OpenGaussConnector` `[0.2.0]` pin; the isolated
  package consumer restores published `OpenGaussConnector` `0.2.0` and passes offline shape/consumer checks.
- Live verification passed on openGauss 7.0.0 LTS in PG, A, B, C and D with final assertion
  counts 151 passed / 0 failed / 2 skipped each; the two optional permission/delete fixtures
  were previously passed in PG and were skipped in the final run. This covers provider CRUD,
  query/DML, transactions/savepoints, cancellation, migrations, catalog reverse engineering,
  creator, diagnostics and a live retry scenario (`attempts=2 retried=1`). The packed consumer
  and `dotnet ef` CLI also passed in all five modes.
- The opt-in official query/store-backed specification families report 383 passed, 16 skipped
  and 0 failed in each of PG/A/B/C/D (including `EntitySplittingQueryTests` at 114/114); the skipped boundaries are recorded in the progress
  document. The CI/CD workflow is written and locally syntax/pack validated; remote GitHub
  Actions, Linux CI, other EF major branches and release authorization/tagging/publishing
  remain pending. Connector issue CONN-ISSUE-09 (cross-join integer decoding) remains open. See the
  [feature inventory](docs/efcore-opengauss-feature-inventory.md) and
  [progress record](docs/efcore-opengauss-development-progress.md).

## Branches

| EF Core major | Branch | State |
| --- | --- | --- |
| 10 | `efcore/10.0` | Current implementation line |
| 9 | `efcore/9.0` | Reserved for an independent port |
| 8 | `efcore/8.0` | Reserved for an independent port |
| 11 | `dev` | Reserved for the next EF major, matching `efcore.oceanbase` |
| shared baseline | `master` | Documentation/shared-policy baseline |

Do not merge EF Core 10 provider work into `dev` or `master`, and never merge one
version branch's provider source into another.

## Build, test, pack

```powershell
dotnet test OpenGauss.EntityFrameworkCore.slnx -c Release -m:1 -nr:false
dotnet pack src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release -o artifacts/release
./tests/OpenGauss.EntityFrameworkCore.PackageConsumer/Verify-Package.ps1 `
  -PackagePath artifacts/release/Sharp.OpenGauss.EntityFrameworkCore.10.0.0.nupkg -RunConsumer
```

Default tests and the package consumer are offline. Live tests are opt-in:

```powershell
$env:OPENGAUSS_RUN_LIVE_TESTS = '1'
$env:OPENGAUSS_TEST_CONNECTION_STRING = '<authorized test connection string>'
$env:OPENGAUSS_TEST_COMPAT_MODE = 'PG' # or A, B, C, D
dotnet run --project tests/OpenGauss.EntityFrameworkCore.LiveTests/OpenGauss.EntityFrameworkCore.LiveTests.csproj -c Release
```

Never commit credentials or connection strings. Automatic database creation is not
supported; `EnsureDeleted` follows EF semantics and may drop the target database.

The official query/store-backed specification families are also opt-in live and live
outside the default solution:

```powershell
$env:OPENGAUSS_TEST_COMPAT_MODE = 'PG' # or A, B, C, D
$env:OPENGAUSS_TEST_CONNECTION_STRING_PG = '<authorized connection string>'
dotnet test tests/OpenGauss.EntityFrameworkCore.QuerySpecificationTests/OpenGauss.EntityFrameworkCore.QuerySpecificationTests.csproj -c Release
```

## Samples

Manual feature probe and migration validation consoles live under [samples/](samples/README.md).
The feature probe defines entities covering the supported scalar type matrix, relationships,
owned/split mappings, inheritance, LINQ queries, raw SQL, bulk DML, concurrency and savepoints.
Its `--dry-run` mode renders DDL for all five compatibility modes without connecting; live runs
use externally injected `OPENGAUSS_TEST_CONNECTION_STRING*` variables.

## Documentation

- [Documentation index](docs/README.md)
- [Design baseline](docs/efcore-opengauss-design.md)
- [Feature inventory](docs/efcore-opengauss-feature-inventory.md)
- [Development progress](docs/efcore-opengauss-development-progress.md)
- [Repository guidelines](docs/repository-guidelines.md)
- [Provider package guide](src/OpenGauss.EntityFrameworkCore/README.md)
