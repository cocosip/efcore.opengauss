# efcore.opengauss Development Progress

Current EF Core 9 status, remaining work and evidence. Feature definitions, stable IDs,
states and the complete deferred-capability backlog are owned by the
[feature inventory](efcore-opengauss-feature-inventory.md). Architecture contracts are in
the [design baseline](efcore-opengauss-design.md).

| Item | Value |
| --- | --- |
| Branch / target / release version | `efcore/9.0` / `net9.0` (`LangVersion` 13.0), release version **`9.0.0`** |
| Dependencies | EF Core `[9.0.0, 10.0.0)` (restores 9.0.0), `OpenGaussConnector` exact `[0.2.2]`, .NET SDK 10.0.403 |
| Acceptance environment | openGauss 7.0.0 LTS single-node (`7.0.0`, build `2397a86f`), PG/A/B/C/D databases, TLS required, Windows NT 10.0.26300.0 |
| Last updated | 2026-12-24 |

## 1. Current Status

- **EF Core 9 `9.0.0` is released** against a real openGauss 7.0.0 LTS instance. Tag
  `v9.0.0` points at branch commit `374073e`. Tag workflow run `51532005359` (attempt 2)
  passed on `windows-latest`: Release tests, pack and package-shape verification, the
  isolated package consumer in PG/A/B/C/D, artifact upload and the NuGet Trusted
  Publishing `publish` job. `Sharp.OpenGauss.EntityFrameworkCore` `9.0.0` is published on
  NuGet; the published package matches the tagged CI artifact entry-for-entry, with only
  NuGet's added `.signature.p7s` differing. Branch head `374073e` passed Windows/Linux
  branch CI in run `51524010554`.
- **Offline:** default solution builds with 0 warnings / 0 errors and passes
  **849 passed / 0 failed / 2 skipped** (unit 219, functional 17, specification 613 passed /
  2 skipped). Packed `Sharp.OpenGauss.EntityFrameworkCore.9.0.0` (`lib/net9.0`, EF Core
  `[9.0.0, 10.0.0)`, exact `OpenGaussConnector [0.2.2]`) passes shape/isolated offline
  consumer checks in PG/A/B/C/D (walkthrough build nupkg 90958 bytes / snupkg 32617 bytes);
  `dotnet-ef` 9.0.0 generate-only and sample dry-run pass. Branch head `374073e` passed
  remote Windows/Linux GitHub Actions CI (run `51524010554`) with the
  `efcore.oceanbase`-aligned workflow; tag run `51532005359` passed verify, isolated
  consumer and publish.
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
- **Release walkthrough (2026-12-24, clean clones, `NuGetAuditMode=all`):** offline
  **849 passed / 0 failed / 2 skipped**; pack + isolated offline consumer 5/5 modes;
  official query-spec **363 passed / 8 skipped / 0 failed per mode**; base live provider
  matrix **210 passed / 0 failed / 2 skipped per mode** (optional permission/delete
  fixtures not supplied in this walkthrough; the earlier full-fixture run above recorded
  PG 217/0/1 and A/B/C/D 210/0/2); sample probe **60 passed / 0 failed** in dry-run and
  live modes; migration sample **PASS** in generate-only and live modes (apply, upgrade,
  rollback preserve/reapply, rollback to zero, cleanup). All `efwalk_ef9_*` temporary
  databases were dropped.
- **Feature state (EF9 branch):** **69 of 69 rows are `Verified`**; PKG-04 tag-run
  consumer and PKG-09 release execution are closed. See the
  [inventory summary](efcore-opengauss-feature-inventory.md#1-status-summary).
- **Release closure:** tag `v9.0.0` at `374073e` passed tag run `51532005359` (attempt 2)
  and published `Sharp.OpenGauss.EntityFrameworkCore` `9.0.0` on NuGet; published entries
  and SHA-256 hashes match the tag CI artifact, with only NuGet's `.signature.p7s` added.
- **Other branches:** EF Core 10 on `efcore/10.0` released `10.0.0` from tag `v10.0.0`
  (tag run `51532005014`); EF Core 8 on `efcore/8.0` released `8.0.0` from tag `v8.0.0`
  (tag run `51532004258`). Both packages are published on NuGet; branch evidence is not
  shared.
- **This is a first-release scope claim, not full EF Core/openGauss parity.** Deferred
  capabilities are in the
  [inventory](efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features).

### Milestones

| Milestone | State | Summary |
| --- | --- | --- |
| M1 EF9 vertical slice | Complete locally, live and in remote CI | Offline suite, live matrix, query specs, package/consumer, CLI/scaffold, samples and release walkthrough pass; Windows/Linux CI run `51524010554` passed; tag run `51532005359` verify+publish passed |
| M2 EF8 vertical slice | Released and CI verified on `efcore/8.0` | Branch-local offline/live acceptance, Windows/Linux CI and tag run `51532004258` verify+publish passed; release version `8.0.0` published on NuGet |
| M3 All-branch core complete | Released on all three branches | Core verified on all three branches; tags `v10.0.0`/`v9.0.0`/`v8.0.0` passed tag verify+consumer+publish |
| M4 Real-database acceptance | EF9 passed | openGauss 7.0.0 LTS PG/A/B/C/D provider 217/210, query-spec 363/8/0, consumer, CLI and samples pass |
| M5 Release readiness | Complete | Code, offline, live, samples and pack gates passed; tag-run consumer, Trusted Publishing publish and published-artifact verification passed |

## 2. Release Gates and Remaining Work (EF9)

| Gate / task | State | What remains and done condition |
| --- | --- | --- |
| EF9 remote CI | Passed | Branch run `51524010554` on `efcore/9.0` @ `374073e`: `verify` on `windows-latest` and `ubuntu-latest` both succeeded (.NET 10/9/8 SDKs, Release tests, pack and `Verify-Package.ps1` shape validation). Tag run `51532005359` @ `v9.0.0`: verify, isolated consumer and publish succeeded. |
| PKG-03 / PKG-02 Linux evidence | Passed | Linux and Windows CI run `51524010554` reran the Release default solution and package checks. Live and query-spec acceptance remains local Windows evidence as recorded below. |
| EF9 live acceptance | **Passed (Windows)** | Provider live matrix, query-spec, live package consumer, CLI generate/update/rollback/scaffold and live samples recorded below |
| Tag-run consumer / PKG-04 | Verified | Tag run `51532005359` restored and ran the isolated package consumer against the tagged artifact in PG/A/B/C/D; local offline/live consumer checks also passed 5/5 modes |
| EF9 release walkthrough (2026-12-24) | **Passed** | Clean-clone offline 849/0/2, pack/consumer 5/5, QuerySpec 363/8/0 per mode, base live provider 210/0/2 per mode, sample probe 60/0 dry-run+live, migration sample PASS all modes; evidence `walkthrough-ef9-*.log` |
| PKG-05 workflow | Verified | Runs `51524010554` (Windows/Linux branch) and `51532005359` (tag verify+publish) passed; workflow mirrors `efcore.oceanbase` and remains branch-aware for `efcore/9.0` |
| REL/PKG-09 release execution | Verified | Tag `v9.0.0` at `374073e` passed tag workflow `51532005359` (attempt 2) and published `Sharp.OpenGauss.EntityFrameworkCore` `9.0.0` on NuGet; published entries/hashes match the tag CI artifact, with only NuGet's `.signature.p7s` added |
| EF8 branch | Released | Tag `v8.0.0` at `5cc2ae1`; tag run `51532004258` verify+publish passed; `8.0.0` published on NuGet |
| EF10 branch | Released | Tag `v10.0.0` at `78b7ce3`; tag run `51532005014` verify+publish passed; `10.0.0` published on NuGet |

### Release execution record (2026-12-24)

1. `Directory.Build.props` already carried `Version` `9.0.0`; the package was absent from
   NuGet before tagging.
2. Branch head `374073e` passed Windows/Linux CI in run `51524010554`.
3. Tags `v10.0.0`, `v9.0.0` and `v8.0.0` were pushed at their branch heads. Tag runs
   `51532005014` (EF10, attempt 3), `51532005359` (EF9, attempt 2) and `51532004258` (EF8,
   attempt 2) passed Release tests, pack/shape validation, isolated PackageConsumer in
   PG/A/B/C/D, artifact upload and Trusted Publishing publish. The first publish attempts
   failed with HTTP 401 until the repository's NuGet Trusted Publishing policy was
   corrected; reruns succeeded.
4. NuGet flat-container versions `8.0.0`, `9.0.0` and `10.0.0` were downloaded and
   compared with the tag CI artifacts: every entry and SHA-256 hash matches, except
   NuGet's added `.signature.p7s`.

## 3. EF9 Port Notes (Differences from EF Core 10)

- **Project settings:** `net9.0`, `LangVersion` 13.0, version `9.0.0`; EF Core packages
  `[9.0.0, 10.0.0)`; `OpenGaussConnector`/`OpenGaussConnector.NodaTime` exact `[0.2.2]`.
  The NuGet audit fix keeps net9 packages: `System.Security.Cryptography.Pkcs`/`.Xml`
  9.0.23 and `Microsoft.Build.Tasks.Core` 17.8.43 (`VersionOverride`, `PrivateAssets=all`)
  for specification tests. EF8 uses net8 8.x packages and EF10 uses net10 10.x packages;
  no version pins are shared across majors.
- **CI/CD alignment:** `.github/workflows/ci-cd.yml` mirrors `efcore.oceanbase` across
  EF8/EF9/EF10: branch/PR runs install .NET 10/9/8 SDKs, run Release tests, pack and
  validate package shape on Windows/Linux; matching release tags run the isolated package
  consumer in PG/A/B/C/D and upload one `*.nupkg` for the protected Trusted Publishing
  job. EF9 remote run: `51509258741` on `bc7d84d`.
- **Walkthrough test audit/version cleanup:** the independent `QuerySpecificationTests`
  project now also pins `Microsoft.Build.Tasks.Core` `17.8.43` (`VersionOverride`,
  `PrivateAssets=all`), so non-default test projects restore cleanly under
  `NuGetAuditMode=all`. `HistoryAndMigrationSqlTests` asserts the EF9 history product
  version `9.0.0` and the owned-projection skip reason refers to EF 9.0.0.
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
| Offline gate | `dotnet test OpenGauss.EntityFrameworkCore.slnx -c Release --nologo -v:minimal -m:1 -nr:false` with `NuGetAuditMode=all` | 849 passed / 0 failed / 2 skipped (unit 219, functional 17, specification 613/2) | `walkthrough-ef9-offline.log`, `ci-ef9-net9pkgs-latest.log` |
| Pack | `dotnet pack src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release -o artifacts/release --nologo -v:minimal` (walkthrough build) | `9.0.0.nupkg` 90958 bytes; `.snupkg` 32617 bytes; `lib/net9.0` | `walkthrough-ef9-pack.log` |
| Package shape + isolated offline consumer | `Verify-Package.ps1 -PackagePath artifacts/release/Sharp.OpenGauss.EntityFrameworkCore.9.0.0.nupkg -RunConsumer` | `PACKAGE_SHAPE_OK ... assets=lib/net9.0`; `PACKAGE_CONSUMER_OK` PG/A/B/C/D (`live=offline`) | `walkthrough-ef9-package-verify.log` |
| Live provider matrix | `OPENGAUSS_RUN_LIVE_TESTS=1`, `OPENGAUSS_TEST_CONNECTION_STRING=<dedicated mode db>`, `OPENGAUSS_TEST_COMPAT_MODE=<mode>`; `dotnet run --project tests/OpenGauss.EntityFrameworkCore.LiveTests/... -c Release` | PG 217 passed / 0 failed / 1 skipped (`LIVE_AUTO_PROVISION_OK`, `LIVE_DELETE_OK`, permission fixture skipped); A/B/C/D 210 / 0 / 2 each; connector 0.2.2, EF 9.0.0.0, runtime 9.0.22, server version 9.2.4 | `ef9-live-{pg,a,b,c,d}.log` |
| Official query specs | `dotnet test tests/OpenGauss.EntityFrameworkCore.QuerySpecificationTests/... -c Release --no-build` with `OPENGAUSS_QUERY_SPEC_CONNECTION_STRING` and mode | 363 passed / 8 skipped / 0 failed per mode on final test code; A-mode adapted assertion noted in §3 | `ef9-queryspec-{pg,a,b,c,d}.log` |
| Live packed consumer | isolated `PackageConsumer` from `artifacts/package-consumer/app` with `OPENGAUSS_CONSUMER_LIVE=1` on fresh consumer DBs | `PACKAGE_CONSUMER_OK mode=<m> ... live=live-crud-transaction-migration-ok` in PG/A/B/C/D | `ef9-package-consumer-live-{pg,a,b,c,d}.log` |
| Isolated CLI | `dotnet-ef` 9.0.0 tool, package `Sharp.OpenGauss.EntityFrameworkCore 9.0.0` from local feed; `migrations add`, `database update`, `dbcontext scaffold --schema gaussdb`, build, `database update 0` | PASS in PG/A/B/C/D; scaffold outputs `ScaffoldContext.cs`, `OpenGaussProviderCliItem.cs`, `CliMigrationsHistory.cs` compile with 0 errors | `ef9-cli-{migrations-add,update,scaffold,build-scaffold,rollback}-*.log`, `artifacts/tooling-consumer-ef9/Scaffold*` |
| Live migration sample | `Run-Migrations.ps1 -Mode All` with mode connection variables and `dotnet-ef` 9.0.0 | PASS all modes: initial apply, insert, upgrade, rollback upgrade, reapply twice, rollback to zero, cleanup | `ef9-sample-migrations-live.log` |
| Live feature probe | `dotnet run --project samples/OpenGaussProviderFeatureProbe -c Release --no-build -- --mode all` | 60 passed / 0 failed | `ef9-sample-probe-live.log` |
| Offline CLI/sample dry-run | `Run-Migrations.ps1 -Mode All -GenerateOnly`; `OpenGaussProviderFeatureProbe --dry-run --mode all` | CLI PASS all modes; probe 60 passed / 0 failed | `ef9-sample-migrations-all.log`, `ef9-sample-probe-dryrun.log` |
| Release walkthrough | Clean clone at `bc7d84d`, `NuGetAuditMode=all`; offline, pack/consumer, QuerySpec, LiveTests base fixtures, samples dry-run/generate-only and live | Offline **849/0/2**; consumer 5/5; QuerySpec **363/8/0 per mode**; live base **210/0/2 per mode**; samples **60/0** dry-run/live; migration sample PASS all modes | `walkthrough-ef9-*.log` |
| Remote CI | GitHub Actions run `51509258741` on push `efcore/9.0` @ `bc7d84d`; `.github/workflows/ci-cd.yml` | `verify` on `windows-latest` and `ubuntu-latest` both success: .NET 10/9/8 SDKs, Release tests, pack + `Verify-Package.ps1` shape validation; tag-only consumer and upload skipped because the ref is not a tag; `publish` skipped | `ci-github-run-51509258741.log` |
| Sibling branch CI | GitHub Actions runs `51506001764` (`efcore/10.0` @ `bcd091d`) and `51505859355` (`efcore/8.0` @ `e0febfc`); shared aligned workflow | `verify` on `windows-latest` and `ubuntu-latest` both success with branch-local net10/net8 package lines; tag-only consumer skipped | `ci-github-run-51506001764.log`, `ci-github-run-51505859355.log` |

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
  modes, distributed transactions and cross-branch binaries are not claimed. EF8/10 have
  their own branch-local evidence and CI runs.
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
