# efcore.opengauss Development Progress

Current EF Core 9 status, remaining work and evidence. Feature definitions, stable IDs,
states and the complete deferred-capability backlog are owned by the
[feature inventory](efcore-opengauss-feature-inventory.md). Architecture contracts are in
the [design baseline](efcore-opengauss-design.md).

| Item | Value |
| --- | --- |
| Branch / target | `efcore/9.0` / `net9.0` (`LangVersion` 13.0), provider version `9.0.0` (current source) |
| Dependencies | EF Core `[9.0.0, 10.0.0)` (restores 9.0.0), `OpenGaussConnector` exact `[0.2.2]`, .NET SDK 10.0.403 |
| Acceptance environment | openGauss 7.0.0 LTS single-node, PG/A/B/C/D, TLS required (live runs not yet executed on this branch) |
| Last updated | 2026-12-24 |

## 1. Current Status

- **EF Core 9 port is implemented and offline-verified.** The branch was created from
  `master` and ports the EF Core 10 provider design to `net9.0` and EF Core 9 APIs. The
  default solution builds with 0 warnings / 0 errors and passes offline:
  **849 passed / 0 failed / 2 skipped** (unit 219, functional 17, specification 613
  passed / 2 skipped).
- **Offline tooling and package checks pass:** `Sharp.OpenGauss.EntityFrameworkCore.9.0.0`
  packs with a `lib/net9.0` asset, EF Core `[9.0.0, 10.0.0)` and exact
  `OpenGaussConnector [0.2.2]`; the isolated offline consumer reports
  `PACKAGE_CONSUMER_OK` in PG/A/B/C/D. Migration generation with `dotnet-ef` 9.0.0
  (`-GenerateOnly`) and the feature-probe dry run (60 model/DDL scenarios) pass offline.
- **EF9 live acceptance is not run yet.** No authorized openGauss environment was supplied
  for this increment (`OPENGAUSS_TEST_CONNECTION_STRING*` variables are unset), so the
  live provider matrix, query/store-backed specification suite, live package consumer and
  live CLI/scaffolding checks remain pending. EF Core 10 live evidence on `efcore/10.0`
  is not reused as EF9 acceptance.
- **Feature state (EF9 branch):** 3 of 69 feature rows are `Verified` (offline/package/doc
  evidence only: DES-03, PKG-01, PKG-08); 65 are `Implemented` awaiting EF9 live, query,
  CLI or remote CI evidence; PKG-09 release execution is `Not started`. See the
  [inventory summary](efcore-opengauss-feature-inventory.md#1-status-summary).
- **This is a first-release scope claim, not full EF Core/openGauss parity.** Deferred
  capabilities are listed in the
  [inventory](efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features).
- **Other branches:** EF Core 10 on `efcore/10.0` is implemented and passed local and
  Windows/Linux remote CI on `774771c` (its tag/publish execution remains pending); EF Core
  8 on `efcore/8.0` is not started. Do not share binaries or evidence between branches.

### Milestones

| Milestone | State | Summary |
| --- | --- | --- |
| M1 EF9 vertical slice | Offline complete; live pending | Default solution, package shape/consumer, CLI generate-only and sample dry-run pass offline |
| M2 EF8 vertical slice | Not started | Reserved branch; no port or package yet |
| M3 All-branch core complete | EF10/EF9 implemented; EF8 not started | EF9 still needs live/query/CLI acceptance and remote CI before Verified |
| M4 Live-database acceptance | EF9 not run | Live provider, query-spec, live package consumer and live CLI checks pending an authorized environment |
| M5 Release readiness | Pending | EF9 live/CI/tag/release gates remain |

## 2. Release Gates and Remaining Work (EF9)

| Gate / task | State | What remains and done condition |
| --- | --- | --- |
| Live provider matrix | Not run on EF9 | Run `LiveTests` with `OPENGAUSS_RUN_LIVE_TESTS=1` in PG/A/B/C/D; record per-mode pass/skip counts, versions and cleanup under `artifacts/evidence/` |
| Official query/store-backed specs | Not run on EF9 | Run the EF9 query-spec project per mode with authorized mode databases; replace the EF9 skip profile with recorded counts and documented skips |
| Live package consumer | Offline pass only | With an authorized environment, run packed consumer with `OPENGAUSS_CONSUMER_LIVE=1` in PG/A/B/C/D |
| Live CLI/scaffolding | Generate-only pass offline | Run `dotnet ef database update`/rollback and `dbcontext scaffold` against an authorized environment in PG/A/B/C/D |
| Remote CI | Not run for `efcore/9.0` | Push/PR the branch (explicit authorization required) and confirm the Windows/Linux matrix and package checks pass on the EF9 commit |
| Live samples | Dry-run pass only | Run feature probe and migration sample live in PG/A/B/C/D and record evidence |
| Tag consumer / publish | Not started | Confirm version (`9.0.0`) and NuGet Trusted Publishing/OIDC; create tag after explicit authorization; tag CI must run the isolated consumer and publish the verified package |
| EF8 branch | Not started | Port feature groups separately and run its own offline/live/package gates |
| EF10 release execution | Pending on `efcore/10.0` | EF10 branch passed Windows/Linux CI on `774771c`; tag `v10.0.0`/publish still requires explicit authorization |

Suggested order: run EF9 live/query/CLI/sample acceptance in an authorized environment →
fix any EF9-specific failures → push branch and confirm remote CI → complete release
version/tag/publish gates; then start EF8.

## 3. EF9 Port Notes (Differences from the EF Core 10 Branch)

- **Project settings:** `Directory.Build.props` targets `net9.0`, `LangVersion` 13.0,
  version `9.0.0`; `Directory.Packages.props` binds EF Core packages to
  `[9.0.0, 10.0.0)` and keeps `OpenGaussConnector`/`OpenGaussConnector.NodaTime` at exact
  `[0.2.2]`. `Verify-Package.ps1`/PackageConsumer expect `lib/net9.0` and EF Core
  `[9.0.0, 10.0.0)`.
- **Provider API adaptation:** EF9 has no `JsonTypePlaceholder`; structural JSON mapping is
  keyed to `JsonElement`. `JsonQueryExpression` exposes `EntityType` (not EF10's
  `StructuralType`). `QueryContext.ParameterValues` replaces EF10's `Parameters`.
  `GetColumnType` is nullable in EF9; migrations throw a clear provider error instead of
  emitting null type names.
- **EF10-only APIs removed from EF9 code/tests:** `ParameterTranslationMode`,
  `EF.Parameter`, `EF.MultipleParameters`, named query filters (`HasQueryFilter(name, ...)`,
  selective `IgnoreQueryFilters([...])`), EF10 lambda `ExecuteUpdate` setters, and the EF10
  complex-type JSON model. EF9 version uses its own APIs: parameterized collections
  translate by default to one array parameter with `unnest(...) WITH ORDINALITY`, and
  `EF.Constant` expands inline constants (covered by
  `Ef9_parameterized_and_constant_collection_predicates_translate`). The sample feature
  probe uses a single combined query filter and `IgnoreQueryFilters()`.
- **Query-spec test adaptation:** EF9 specification bases no longer take `NonSharedFixture`
  constructor arguments; `RelationalTestStore.DisposeAsync` returns `Task`; the primitive
  collections base requires `SetTranslateParameterizedCollectionsToConstants/Parameters`
  hooks (implemented as pass-through defaults here); the EF10-only official
  `Complex_type_equality_with_non_default_type_mapping` override was removed.
- **Not yet validated on EF9:** live openGauss behavior, query-spec pass/skip profile,
  provider-specific `max`/`min` collection translations, EF9-specific scaffolding output and
  client-side behavior under real data. Treat the EF10 branch's live evidence as reference
  only, not EF9 acceptance.

## 4. Current Evidence (EF9, 2026-12-24)

Commands run on the local Windows environment (Windows NT 10.0.26300.0, .NET SDK 10.0.403,
`net9.0`). Raw logs are under ignored `artifacts/evidence/`; no credentials are stored in
tracked files.

| Scope | Command / trigger | Result | Evidence log |
| --- | --- | --- | --- |
| Default solution | `dotnet test OpenGauss.EntityFrameworkCore.slnx -c Release --nologo -v:minimal -m:1 -nr:false` | 849 passed / 0 failed / 2 skipped (unit 219, functional 17, specification 613/2); build 0 warnings / 0 errors | `ef9-offline-solution-03.log` |
| Provider build | `dotnet build src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release --nologo -v:minimal` | Success, `lib/net9.0`, 0 warnings / 0 errors against EF Core 9 | `ef9-build-01.log` |
| Pack | `dotnet pack src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release -o artifacts/release --nologo -v:minimal` | `Sharp.OpenGauss.EntityFrameworkCore.9.0.0.nupkg` 90748 bytes; `.snupkg` 32749 bytes | `ef9-pack-01.log` |
| Package shape + isolated offline consumer | `./tests/OpenGauss.EntityFrameworkCore.PackageConsumer/Verify-Package.ps1 -PackagePath artifacts/release/Sharp.OpenGauss.EntityFrameworkCore.9.0.0.nupkg -RunConsumer` | `PACKAGE_SHAPE_OK ... assets=lib/net9.0`; `PACKAGE_CONSUMER_OK` in PG/A/B/C/D (`live=offline`) | `ef9-package-verify-01.log` |
| Isolated CLI (generate-only) | `dotnet-ef` 9.0.0 tool + `./samples/OpenGaussProviderValidation/Run-Migrations.ps1 -Mode All -GenerateOnly` | PASS in PG/A/B/C/D: generated C# migrations, snapshot and forward/idempotent/rollback SQL; build 0 warnings / 0 errors | `ef9-sample-migrations-all.log` |
| Sample feature probe (offline) | `dotnet run --project samples/OpenGaussProviderFeatureProbe -c Release --no-build -- --dry-run --mode all` | 60 passed / 0 failed model/DDL scenarios (12 scenarios × 5 modes) | `ef9-sample-probe-dryrun.log` |
| Query spec / Live / live consumer | Not executed | No authorized environment variables were supplied on this branch run; pending, not pass | — |
| Remote CI | Not executed | EF9 branch not pushed; workflow is branch-aware and expects `efcore/9.0` for tag `v9.*` | — |

### Query-spec skip profile (EF9)

Not yet produced. The EF9 query-spec suite compiles against the EF Core 9 specification
packages and is kept outside the default solution; live per-mode runs must record their own
pass/skip profile before any row requiring query acceptance can move to `Verified`.

### Connector and environment notes (for the Connector project owner)

- **No Connector change is requested.** HiLo, `OpenGaussDataSource`, `Collate`, built-in
  ranges, rectangular rank-2 arrays, NodaTime, owned JSON and opt-in batching use existing
  public Connector 0.2.2 APIs on EF9 as on EF10.
- **NodaTime non-UTC offsets:** `timestamptz` stores a UTC instant. The provider converts
  non-UTC `DateTimeOffset`/`OffsetDateTime`/`ZonedDateTime` values to UTC before the
  Connector boundary for scalar parameters, literals and supported arrays. The Connector
  plugin's UTC-only parameter contract matches Npgsql 9/10 NodaTime converters, so no
  Connector change is requested; direct ADO.NET callers normalize to UTC as documented.
- **Fixed-server limits:** PostGIS is not installed (`postgis_full_version()` fails with
  `42883`) and multirange types are absent (`int4multirange` fails with `42704`); these
  are environment/version limits, not provider or Connector code gaps for the fixed target.
- **Precompiled/AOT/trimming:** deferred; EF Core 9/10 tooling remains experimental and
  Connector marks Native AOT/trimming as not a target. No provider claim is made.
- **Stored procedures:** EF9 mapping uses EF's stored-procedure builders and mode-aware
  `CALL`; B-mode OUT uservar normalization remains in the provider batch code. Live EF9
  verification is pending.

## 5. Known Boundaries and Backlog

The complete missing-feature list with cause and reopen condition is the
[inventory deferred table](efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features).

Confirmed limitations of the fixed server/Connector target (inherited design boundaries;
to be re-confirmed by EF9 live runs):

- `rowversion` is not available as an openGauss column type; `IsRowVersion` is rejected.
- Temporal precision is limited to `0..6`; precision 7/12 tests are not supported.
- B-mode savepoint names containing a backtick are rejected by openGauss 7.0.0; Connector
  surfaces a clear `NotSupportedException`.
- Only single-node openGauss 7.0.0 in PG/A/B/C/D is in scope; openGauss 6.0.6, HA, other
  modes, distributed transactions and EF8 are not claimed.
- Deferred: modes outside PG/A/B/C/D, other openGauss versions/HA/distributed
  transactions, multiranges, PostGIS, precompiled/AOT/trimming, EF multiplexing and
  distributed transaction promotion. Deferred means "not implemented/verified here", not
  "server unsupported".

## 6. Evidence and Maintenance Rules

- Default tests and the default solution stay offline. Live tests require external opt-in
  environment variables and authorized, cleanable objects; never commit credentials.
- A test result records the provider/EF/Connector/runtime/server versions and pass/fail/skip
  counts. Skipped or unexecuted checks are never reported as passes.
- EF Core 9, 10 and 8 evidence is branch-local; do not copy another branch's live results
  into this document as EF9 acceptance.
- Update feature state in the inventory only with corresponding code and EF9 evidence; update
  release gates here. Keep raw logs under `artifacts/` and do not add duplicate status files.
- No push, tag or package publish without explicit user authorization.
