# efcore.opengauss Development Progress

Current EF Core 9 status, remaining work and evidence. Feature definitions, stable IDs,
states and the complete deferred-capability backlog are owned by the
[feature inventory](efcore-opengauss-feature-inventory.md). Architecture contracts are in
the [design baseline](efcore-opengauss-design.md).

| Item | Value |
| --- | --- |
| Branch / target | `efcore/9.0` / `net9.0` (`LangVersion` 13.0), provider version `9.0.0` (current source) |
| Dependencies | EF Core `[9.0.0, 10.0.0)` (restores 9.0.0), `OpenGaussConnector` exact `[0.2.2]`, .NET SDK 10.0.403 |
| Acceptance environment | openGauss 7.0.0 LTS single-node (`172.16.2.101`, build `2397a86f`), PG/A/B/C/D databases, TLS required, Windows NT 10.0.26300.0 |
| Last updated | 2026-12-24 |

## 1. Current Status

- **EF Core 9 port is implemented and verified against a real openGauss 7.0.0 LTS
  instance.** The branch was created from `master` and ports the EF Core 10 provider design
  to `net9.0` and EF Core 9 APIs.
- **Offline:** default solution builds with 0 warnings / 0 errors and passes
  **849 passed / 0 failed / 2 skipped** (unit 219, functional 17, specification 613 passed /
  2 skipped). Packed `Sharp.OpenGauss.EntityFrameworkCore.9.0.0` (`lib/net9.0`, EF Core
  `[9.0.0, 10.0.0)`, exact `OpenGaussConnector [0.2.2]`) passes shape/isolated offline
  consumer checks in PG/A/B/C/D; `dotnet-ef` 9.0.0 generate-only and sample dry-run pass.
- **Live (real openGauss 7.0.0 LTS, PG/A/B/C/D):**
  - Provider live matrix: **PG 217 passed / 0 failed / 1 skipped** (create and delete
    optional fixtures included; restricted-permission fixture skipped), **A/B/C/D each
    210 passed / 0 failed / 2 skipped** (optional PG-only permission/delete fixtures
    skipped). Versions: EF Core 9.0.0, Connector 0.2.2, runtime 9.0.22, server 9.2.4.
  - Official query/store-backed specification suite: **363 passed / 8 skipped / 0 failed
    per mode**. One official A-mode assertion
    (`AdHocQueryFiltersQueryTests.GroupJoin_SelectMany_gets_flattened`) is adapted to
    openGauss A-mode semantics where the empty string is `NULL`; PG/B/C/D run the official
    assertion unchanged.
  - Packed isolated package consumer: **PACKAGE_CONSUMER_OK live** in PG/A/B/C/D
    (`live-crud-transaction-migration-ok`) against fresh databases.
  - CLI `dotnet-ef` 9.0.0 against the packed provider: `migrations add` (PG),
    `database update` and rollback to 0 in PG/A/B/C/D, plus `dbcontext scaffold` of schema
    `gaussdb` and compilation of generated contexts in PG/A/B/C/D (0 errors).
  - Samples live: migration validation sample PASS in all five modes (apply, upgrade,
    rollback, reapply, rollback to zero, cleanup); feature probe **60 passed / 0 failed**
    (12 scenarios × 5 modes).
- **Feature state (EF9 branch):** 64 of 69 rows are `Verified`; PKG-02 (Linux CI pending),
  PKG-03 (Linux CI pending), PKG-04 (tag-run consumer pending) and PKG-05 (remote CI
  pending) are `Implemented`; PKG-09 release execution is `Not started`. See the
  [inventory summary](efcore-opengauss-feature-inventory.md#1-status-summary).
- **Remaining EF9 gates:** push `efcore/9.0` (explicit authorization) and pass remote
  Windows/Linux CI; confirm version `9.0.0`, NuGet Trusted Publishing/OIDC, tag `v9.0.0`
  and publish only with explicit authorization; confirm the tag-run consumer and published
  artifact.
- **Other branches:** EF Core 10 on `efcore/10.0` is implemented and passed local plus
  Windows/Linux remote CI on `774771c`; its tag/publish execution remains pending. EF Core 8
  on `efcore/8.0` is not started. Branch evidence is not shared.
- **This is a first-release scope claim, not full EF Core/openGauss parity.** Deferred
  capabilities are in the
  [inventory](efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features).

### Milestones

| Milestone | State | Summary |
| --- | --- | --- |
| M1 EF9 vertical slice | Complete locally and live | Offline suite, live matrix, query specs, package/consumer, CLI/scaffold and samples pass; remote CI/tag pending |
| M2 EF8 vertical slice | Not started | Reserved branch; no port or package yet |
| M3 All-branch core complete | EF10/EF9 implemented; EF8 not started | EF9 remote CI and EF10 release execution remain |
| M4 Real-database acceptance | EF9 passed | openGauss 7.0.0 LTS PG/A/B/C/D provider 217/210, query-spec 363/8/0, consumer, CLI and samples pass |
| M5 Release readiness | Pending | Remote CI, tag-run consumer, publish and explicit authorization remain |

## 2. Release Gates and Remaining Work (EF9)

| Gate / task | State | What remains and done condition |
| --- | --- | --- |
| EF9 remote CI | Not run for `efcore/9.0` | Push the branch only with explicit authorization; pass Windows/Linux matrix and package checks |
| PKG-03 / PKG-02 Linux evidence | Windows live/offline complete | Linux CI must rerun the default solution, package checks and (where run) acceptance on the EF9 commit |
| EF9 live acceptance | **Passed (Windows)** | Provider live matrix, query-spec, live package consumer, CLI generate/update/rollback/scaffold and live samples recorded below |
| Tag-run consumer / PKG-04 | Local/live pass; tag run pending | Tag CI must run the isolated consumer against the exact tagged artifact |
| PKG-05 workflow | Implemented | Remote CI proof pending; local workflow is branch-aware for `efcore/9.0` |
| REL/PKG-09 release execution | Not started | Confirm `9.0.0` is unpublished; configure NuGet Trusted Publishing/OIDC; tag `v9.0.0` and publish only after explicit authorization |
| EF8 branch | Not started | Separate branch, source, tests and evidence |
| EF10 release execution | Pending on `efcore/10.0` | EF10 passed Windows/Linux CI on `774771c`; `v10.0.0` tag/publish still needs explicit authorization |

## 3. EF9 Port Notes (Differences from EF Core 10)

- **Project settings:** `net9.0`, `LangVersion` 13.0, version `9.0.0`; EF Core packages
  `[9.0.0, 10.0.0)`; `OpenGaussConnector`/`OpenGaussConnector.NodaTime` exact `[0.2.2]`.
- **Provider API adaptation:** EF9 has no `JsonTypePlaceholder`; structural JSON mapping is
  keyed to `JsonElement`. `JsonQueryExpression` exposes `EntityType` (not EF10's
  `StructuralType`); `QueryContext.ParameterValues` replaces EF10's `Parameters`; nullable
  EF9 `GetColumnType` results are guarded with clear provider errors.
- **EF10-only APIs removed from EF9 code/tests:** `ParameterTranslationMode`,
  `EF.Parameter`, `EF.MultipleParameters`, named query filters (`HasQueryFilter(name, ...)`,
  selective `IgnoreQueryFilters([...])`), EF10 lambda `ExecuteUpdate` setters and the EF10
  complex-type JSON model. EF9 uses its own APIs: parameterized collections translate to
  one array parameter with `unnest(...) WITH ORDINALITY`; `EF.Constant` inlines constants
  (covered by `Ef9_parameterized_and_constant_collection_predicates_translate`). The sample
  feature probe uses a combined query filter and `IgnoreQueryFilters()`.
- **Query-spec test adaptation:** EF9 specification bases take no `NonSharedFixture`
  constructor argument; `RelationalTestStore.DisposeAsync` returns `Task`; the primitive
  collections base requires
  `SetTranslateParameterizedCollectionsToConstants/Parameters` hooks (implemented as
  pass-through defaults); the EF10-only
  `Complex_type_equality_with_non_default_type_mapping` override was removed. The A-mode
  `GroupJoin_SelectMany_gets_flattened` override asserts `NULL` for the unmatched left-join
  row because openGauss A mode maps `''` to `NULL`.
- **Not claimed on EF9:** EF10-only APIs above; live behavior of branches other than this
  commit is not implied.

## 4. Current Evidence (EF9, 2026-12-24)

Commands run locally on Windows NT 10.0.26300.0 with .NET SDK 10.0.403; live databases were
created for this run (`eflive_ef9_*`) and dropped afterwards. Raw logs are under ignored
`artifacts/evidence/`; no credentials or connection strings are stored in tracked files.

| Scope | Command / trigger | Result | Evidence log |
| --- | --- | --- | --- |
| Offline gate | `dotnet test OpenGauss.EntityFrameworkCore.slnx -c Release --nologo -v:minimal -m:1 -nr:false` | 849 passed / 0 failed / 2 skipped (unit 219, functional 17, specification 613/2) | `ef9-offline-solution-03.log` |
| Pack | `dotnet pack src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release -o artifacts/release --nologo -v:minimal` | `9.0.0.nupkg` 90748 bytes; `.snupkg` 32749 bytes; `lib/net9.0` | `ef9-pack-01.log` |
| Package shape + isolated offline consumer | `Verify-Package.ps1 -PackagePath artifacts/release/Sharp.OpenGauss.EntityFrameworkCore.9.0.0.nupkg -RunConsumer` | `PACKAGE_SHAPE_OK ... assets=lib/net9.0`; `PACKAGE_CONSUMER_OK` PG/A/B/C/D (`live=offline`) | `ef9-package-verify-01.log` |
| Live provider matrix | `OPENGAUSS_RUN_LIVE_TESTS=1`, `OPENGAUSS_TEST_CONNECTION_STRING=<dedicated mode db>`, `OPENGAUSS_TEST_COMPAT_MODE=<mode>`; `dotnet run --project tests/OpenGauss.EntityFrameworkCore.LiveTests/... -c Release` | PG 217 passed / 0 failed / 1 skipped (`LIVE_AUTO_PROVISION_OK`, `LIVE_DELETE_OK`, permission fixture skipped); A/B/C/D 210 / 0 / 2 each; connector 0.2.2, EF 9.0.0.0, runtime 9.0.22, server version 9.2.4 | `ef9-live-{pg,a,b,c,d}.log` |
| Official query specs | `dotnet test tests/OpenGauss.EntityFrameworkCore.QuerySpecificationTests/... -c Release --no-build` with `OPENGAUSS_QUERY_SPEC_CONNECTION_STRING` and mode | 363 passed / 8 skipped / 0 failed per mode on final test code; A-mode adapted assertion noted in §3 | `ef9-queryspec-{pg,a,b,c,d}.log` |
| Live packed consumer | isolated `PackageConsumer` from `artifacts/package-consumer/app` with `OPENGAUSS_CONSUMER_LIVE=1` on fresh consumer DBs | `PACKAGE_CONSUMER_OK mode=<m> ... live=live-crud-transaction-migration-ok` in PG/A/B/C/D | `ef9-package-consumer-live-{pg,a,b,c,d}.log` |
| Isolated CLI | `dotnet-ef` 9.0.0 tool, package `Sharp.OpenGauss.EntityFrameworkCore 9.0.0` from local feed; `migrations add`, `database update`, `dbcontext scaffold --schema gaussdb`, build, `database update 0` | PASS in PG/A/B/C/D; scaffold outputs `ScaffoldContext.cs`, `OpenGaussProviderCliItem.cs`, `CliMigrationsHistory.cs` compile with 0 errors | `ef9-cli-{migrations-add,update,scaffold,build-scaffold,rollback}-*.log`, `artifacts/tooling-consumer-ef9/Scaffold*` |
| Live migration sample | `Run-Migrations.ps1 -Mode All` with mode connection variables and `dotnet-ef` 9.0.0 | PASS all modes: initial apply, insert, upgrade, rollback upgrade, reapply twice, rollback to zero, cleanup | `ef9-sample-migrations-live.log` |
| Live feature probe | `dotnet run --project samples/OpenGaussProviderFeatureProbe -c Release --no-build -- --mode all` | 60 passed / 0 failed | `ef9-sample-probe-live.log` |
| Offline CLI/sample dry-run | `Run-Migrations.ps1 -Mode All -GenerateOnly`; `OpenGaussProviderFeatureProbe --dry-run --mode all` | CLI PASS all modes; probe 60 passed / 0 failed | `ef9-sample-migrations-all.log`, `ef9-sample-probe-dryrun.log` |

Environment note: one intermediate B-mode query-spec attempt failed with connector
connection `EndOfStream`/timeout while the shared openGauss instance was stopped; the
instance was restarted from `/opt/opengauss-start.sh` and the clean rerun passed. The failed
attempt is not counted as a pass. The restricted-permission live fixture was not supplied;
it is recorded as skipped, never as passed.

### Query-spec skip profile (EF9)

8 skipped per mode on the final run: two upstream provider-applicable boundaries
(`Multidimensional_array_is_not_supported`, `Parameter_with_inferred_value_converter`),
`Projecting_correlated_collection_property_for_owned_entity`,
`Reference_include_on_derived_type_with_sibling_works`,
`Can_use_shared_type_entity_type_in_query_filter_with_from_sql`,
`Entity_type_with_navigation_mapped_to_SqlQuery`,
`SaveChangesAsync_accepts_changes_with_ConfigureAwait_true` and
`StoreType_for_UDF_used`. All skips are recorded boundaries; none counts as a pass.

### Connector and environment notes (for the Connector project owner)

- **No Connector change is requested.** HiLo, `OpenGaussDataSource`, `Collate`, built-in
  ranges, rectangular rank-2 arrays, NodaTime, owned JSON, native user types, bulk copy,
  routine scaffolding, auto-provisioning and transactional DDL/rollback pass live using
  public Connector 0.2.2 APIs in all five modes (except the documented skipped permission
  fixture).
- **NodaTime non-UTC offsets:** `timestamptz` stores a UTC instant. The provider converts
  non-UTC `DateTimeOffset`/`OffsetDateTime`/`ZonedDateTime` values to UTC before the
  Connector boundary; the Connector plugin's UTC-only parameter contract matches Npgsql
  9/10 NodaTime converters. No Connector change is requested.
- **Fixed-server limits:** PostGIS is not installed (`42883`) and multirange types are absent
  (`42704`) on the fixed openGauss 7.0.0 target; these are deferred server capabilities, not
  Connector gaps.
- **Precompiled/AOT/trimming:** deferred; EF Core tooling remains experimental and
  Connector marks Native AOT/trimming as not a target.

## 5. Known Boundaries and Backlog

The complete missing-feature list with cause and reopen condition is the
[inventory deferred table](efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features).

Confirmed limitations of the fixed target (EF9 live runs re-confirmed the live matrix and
query-spec boundaries above):

- `rowversion` has no openGauss column type; `IsRowVersion` is rejected.
- Temporal precision is limited to `0..6`; precision 7/12 tests are not supported.
- In B mode, savepoint names containing a backtick are rejected by the server (Connector
  surfaces a clear `NotSupportedException`).
- openGauss A mode treats the empty string as `NULL`; the official query-filter test
  expectation is adapted as documented in §3.
- Only single-node openGauss 7.0.0 in PG/A/B/C/D is in scope; openGauss 6.0.6, HA, other
  modes, distributed transactions and EF8 are not claimed.
- Deferred: modes outside PG/A/B/C/D, other openGauss versions/HA/distributed
  transactions, multiranges, PostGIS, precompiled/AOT/trimming and EF multiplexing.

## 6. Evidence and Maintenance Rules

- Default tests and the default solution stay offline. Live tests require external opt-in
  environment variables and authorized, cleanable objects; never commit credentials.
- A test result records provider/EF/Connector/runtime/server versions and pass/fail/skip
  counts. Skipped or unexecuted checks are never reported as passes.
- EF Core 9, 10 and 8 evidence is branch-local; do not copy another branch's live results
  into this document as EF9 acceptance.
- Update feature state in the inventory only with corresponding code and EF9 evidence; update
  release gates here. Keep raw logs under `artifacts/` and do not add duplicate status files.
- No push, tag or package publish without explicit user authorization.
