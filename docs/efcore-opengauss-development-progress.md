# efcore.opengauss Development Progress

Current EF Core 8 status, remaining work and evidence. Feature definitions, stable IDs,
states and the complete deferred-capability backlog are owned by the
[feature inventory](efcore-opengauss-feature-inventory.md). Architecture contracts are in
the [design baseline](efcore-opengauss-design.md).

| Item | Value |
| --- | --- |
| Branch / target / release version | `efcore/8.0` / `net8.0` (`LangVersion` 12.0), release version **`8.0.0`** |
| Dependencies | EF Core `[8.0.0, 9.0.0)` (restores 8.0.0), `OpenGaussConnector`/`OpenGaussConnector.NodaTime` exact `[0.2.2]`, .NET SDK 10.0.403 |
| Acceptance environment | openGauss 7.0.0 LTS single-node (`7.0.0`, build `2397a86f`), PG/A/B/C/D dedicated databases, TLS required, Windows NT 10.0.26300.0 |
| Last updated | 2026-12-24 |

## 1. Current Status

- **EF Core 8 port is implemented and verified against a real openGauss 7.0.0 LTS
  instance.** The branch was created from `master` and ports the EF Core 9 provider branch
  and EF10 design to `net8.0` and EF Core 8 APIs. The branch is **release-ready at
  version `8.0.0`**; the authorized `v8.0.0` tag and NuGet publication remain pending.
- **Offline:** default solution builds with 0 warnings / 0 errors and passes
  **245 passed / 0 failed / 0 skipped** (unit 219, functional 17, specification 9). Packed
  `Sharp.OpenGauss.EntityFrameworkCore.8.0.0` (`lib/net8.0`, EF Core `[8.0.0, 9.0.0)`,
  exact `OpenGaussConnector [0.2.2]`, walkthrough build nupkg 91456 bytes / snupkg 32594 bytes) passes
  shape and isolated offline consumer checks in PG/A/B/C/D; `dotnet-ef` 8.0.34
  generate-only and sample dry-run pass. Commit `e0febfc` passed remote Windows/Linux
  GitHub Actions CI (run `51505859355`) with the `efcore.oceanbase`-aligned workflow; no
  tag or NuGet package has been published.
- **Live (real openGauss 7.0.0 LTS build `2397a86f`, PG/A/B/C/D):**
  - Provider live matrix: **PG 199 passed / 0 failed / 1 skipped** (create and delete
    fixtures included; restricted-permission fixture skipped), **A/B/C/D each 192 passed /
    0 failed / 2 skipped** (optional permission/delete fixtures skipped). Versions:
    EF Core 8.0.0.0, Connector 0.2.2.0, runtime 8.0.33, server 9.2.4.
  - Official EF8 query/store-backed specification suite: **179 passed / 10 skipped /
    0 failed per mode** (189 total). EF8's NuGet package omits EF9's AdHoc query bases
    and EF8's Relational package omits the source-only ModelBuilder test bases.
  - Packed isolated package consumer: **PACKAGE_CONSUMER_OK live** in PG/A/B/C/D
    (`live-crud-transaction-migration-ok`) against fresh empty databases.
  - CLI `dotnet-ef` 8.0.34 against the packed provider: `migrations add` (PG),
    `database update` and rollback to 0 in PG/A/B/C/D, plus `dbcontext scaffold` of schema
    `gaussdb` and compilation of generated contexts in PG/A/B/C/D (0 errors).
  - Samples live: migration validation sample PASS in all five modes (apply, upgrade,
    rollback, reapply, rollback to zero, cleanup); feature probe **60 passed / 0 failed**
    (12 scenarios × 5 modes).
- **Release walkthrough (2026-12-24, clean clones, `NuGetAuditMode=all`):** offline
  **245 passed / 0 failed / 0 skipped**; pack + isolated offline consumer 5/5 modes;
  official query-spec **179 passed / 10 skipped / 0 failed per mode**; base live provider
  matrix **192 passed / 0 failed / 2 skipped per mode** (optional permission/delete
  fixtures not supplied in this walkthrough; the earlier full-fixture run above recorded
  PG 199/0/1 and A/B/C/D 192/0/2); sample probe **60 passed / 0 failed** in dry-run and
  live modes; migration sample **PASS** in generate-only and live modes (apply, upgrade,
  rollback preserve/reapply, rollback to zero, cleanup). All `efwalk_ef8_*` temporary
  databases were dropped.
- **Feature state (EF8 branch):** 66 of 69 rows are `Verified`; PKG-04 (tag-run consumer
  pending) is `Implemented`; MIG-07 is `Not applicable on EF8` (EF9+ `UseSeeding`/
  `UseAsyncSeeding` API); PKG-09 release execution is `Not started`. See the
  [inventory summary](efcore-opengauss-feature-inventory.md#1-status-summary).
- **Remaining EF8 gates:** the branch is release-ready at `8.0.0`; confirm NuGet Trusted
  Publishing/OIDC, then push tag `v8.0.0` and publish only with explicit authorization;
  confirm the tag-run consumer and published artifact. Windows/Linux offline/package CI
  passed; Linux-side live evidence and the tag/package gates are not yet executed on EF8.
- **Other branches:** EF Core 9 on `efcore/9.0` is implemented and live-verified
  (release version `9.0.0`, offline 849/2, live PG 217/1 and A/B/C/D 210/2, query-spec
  363/8/0 per mode) with Windows/Linux CI; its tag/publish execution is pending. EF Core
  10 on `efcore/10.0` is implemented and verified (release version `10.0.0`, local/live
  and Windows/Linux CI); its tag/publish execution remains pending. Branch evidence is
  not shared.
- **CI/CD and dependency alignment:** `.github/workflows/ci-cd.yml` mirrors
  `efcore.oceanbase` across the three branches: .NET 10/9/8 SDK setup, Windows/Linux
  Release tests, pack and package-shape validation on push/PR, and tag-only isolated
  consumer plus protected Trusted Publishing job. EF8 keeps net8 packages inside EF Core
  `[8.0.0, 9.0.0)` (`System.Security.Cryptography.Pkcs` 8.0.2, `.Xml` 8.0.5,
  `Microsoft.Extensions.Caching.Memory` 8.0.1, `System.Text.Json` 8.0.6). EF9 uses net9
  packages (9.0.23 crypto, MSBuild 17.8.43 override) and EF10 keeps net10 10.0.16; no
  package pins are shared across majors.
- **This is a first-release scope claim, not full EF Core/openGauss parity.** Deferred
  capabilities are in the
  [inventory](efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features).

### EF8 API and acceptance differences from EF9/10

- **No migration database-lock API:** EF8 has no `LockReleaseBehavior`,
  `IMigrationsDatabaseLock` or `AcquireDatabaseLock[Async]`; the provider's history
  repository exposes none and migrations run without DB locks. Serialize migrate calls
  externally. `Database.MigrateAsync` has no target overload; the sample uses
  `IMigrator.MigrateAsync(target)` for targeted rollback.
- **No SQL XOR translation:** EF8 `SqlBinaryExpression.IsValidOperator` excludes
  `ExpressionType.ExclusiveOr`. Integer `^` is not translated to SQL (top-level projection
  client-evaluates it; predicate translation fails). B-mode SQL generation therefore keeps
  `CONCAT`, `DIV`, signed casts for `~`/`/` and unary parentheses without XOR handling.
- **Boolean logical parentheses:** EF8 represents bool `|`/`&` as `ExpressionType.Or`/`And`
  while `&&`/`||` may be `AndAlso`/`OrElse`; the SQL generator's `RequiresParentheses`
  now parenthesizes mixed boolean AND/OR trees explicitly. Without this, the official
  `Or_on_two_nested_binaries_and_another_simple_comparison` test returned 35 rows instead
  of 17.
- **Primitive collections/constants:** EF8 parameterized collections use one array
  parameter with `unnest(...) WITH ORDINALITY`; EF8 has no `EF.Constant`, and empty inline
  collection roots raise EF's standard `Empty collections are not supported` translation
  error. Tests assert those EF8 contracts.
- **Runtime seeding/pending model changes:** EF8 has no `UseSeeding`, `UseAsyncSeeding` or
  `RelationalEventId.PendingModelChangesWarning`; `HasPendingModelChanges()` detection
  remains supported. EF9+ seeding tests and pending-warning rejection were removed from
  EF8 LiveTests; pending detection is still live-tested.
- **Compiled models/mapping types:** EF8 compiled-model code generation requires public
  mapping types exposing a public static `Default` property. `OpenGaussIntTypeMapping`
  and `OpenGaussScalarTypeMapping` are public with `Default`; scalar `Clone` infers its
  kind from cloned parameters. EF8's `JsonCollectionReaderWriter<,,>`/
  `JsonNullableStructCollectionReaderWriter<,,>` replace EF9's internal JSON collection
  reader/writer types.
- **Relational provider seams:** EF8 has no `SqlAliasManager` (JSON alias derives from the
  property's first character); `SelectExpression` uses table and JSON constructors plus
  `CreateColumnExpression`; value generator selection overrides `Create` (not `TrySelect`);
  `TableValuedFunctionExpression` uses `CreateWithAnnotations` (no `Clone(alias, visitor)`,
  `WithAlias` or `Quote`); `RelationalDatabaseCreatorDependencies` has no `ContextOptions`
  (resolve `IDbContextOptions` from `CurrentContext`); `MigrationsAssembly(Assembly)` maps
  to the EF8 string option via `assembly.GetName().Name`.
- **Test packages:** EF8 `Microsoft.EntityFrameworkCore.Relational.Specification.Tests`
  8.0.0 does not ship the `ModelBuilderTest` base classes (source-only in the EF repo);
  `OpenGaussRelationalModelBuilderTests.cs` and its helper were removed on this branch.
  Provider unit/model tests cover model building. EF8 query-spec skips: five
  provider-boundary overrides (`Array_of_array_is_not_supported` and
  `Multidimensional_array_is_not_supported` because the provider intentionally supports
  jagged/rank-2 arrays; `Projecting_correlated_collection_property_for_owned_entity`;
  `Can_use_shared_type_entity_type_in_query_filter_with_from_sql`;
  `Entity_type_with_navigation_mapped_to_SqlQuery`) and five upstream/package skips
  (`Column_collection_inside_json_owned_entity` #28688,
  `Parameter_with_inferred_value_converter`, and three Operators bitwise/negation cases).

## 2. Verification Evidence (EF8, 2026-12-24)

| Stage | Command / profile | Result | Evidence |
| --- | --- | --- | --- |
| Provider build | `dotnet build src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release --nologo -v:minimal` | 0 warnings / 0 errors | `artifacts/evidence/ef8-provider-build-04.log` |
| Offline solution | `dotnet test OpenGauss.EntityFrameworkCore.slnx -c Release --no-build --nologo -v:minimal -m:1 -nr:false` with `NuGetAuditMode=all` | **245 passed / 0 failed / 0 skipped** (unit 219, functional 17, spec 9) | `artifacts/evidence/ef8-offline-solution-final.log`, `ci-ef8-net8pkgs-latest.log` |
| Pack | `dotnet pack src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release -o artifacts/release --nologo -v:minimal` (walkthrough build) | `Sharp.OpenGauss.EntityFrameworkCore.8.0.0.nupkg` 91456 bytes; `.snupkg` 32594 bytes; `lib/net8.0` | `artifacts/evidence/walkthrough-ef8-pack.log` |
| Package shape + isolated offline consumer | `Verify-Package.ps1 -PackagePath artifacts/release/Sharp.OpenGauss.EntityFrameworkCore.8.0.0.nupkg -RunConsumer` | `PACKAGE_SHAPE_OK ... assets=lib/net8.0`; `PACKAGE_CONSUMER_OK ... live=offline` PG/A/B/C/D | `artifacts/evidence/ef8-package-verify-02.log` |
| Offline CLI/sample gates | `Run-Migrations.ps1 -Mode All -GenerateOnly` with `dotnet-ef` 8.0.34; `OpenGaussProviderFeatureProbe --dry-run --mode all` | CLI migration generation PASS all modes; probe 60 passed / 0 failed | `artifacts/evidence/ef8-sample-migrations-generate-only.log`, `ef8-sample-probe-dryrun.log` |
| Live provider matrix | `dotnet run --project tests/OpenGauss.EntityFrameworkCore.LiveTests -c Release --no-build` with real openGauss PG/A/B/C/D | PG **199 passed / 0 failed / 1 skipped**; A/B/C/D **192 / 0 / 2**; `ef=8.0.0.0`, `connector=0.2.2.0`, runtime 8.0.33, server 9.2.4 | `artifacts/evidence/ef8-live-{pg,a,b,c,d}.log` |
| Live official query-spec | `dotnet test tests/OpenGauss.EntityFrameworkCore.QuerySpecificationTests -c Release --no-build` with real openGauss PG/A/B/C/D | **179 passed / 10 skipped / 0 failed per mode** (189 total) | `artifacts/evidence/ef8-queryspec-{pg,a,b,c,d}.log` |
| Live packed consumer | isolated `PackageConsumer` with `OPENGAUSS_CONSUMER_LIVE=1` on fresh PG/A/B/C/D databases | `PACKAGE_CONSUMER_OK mode=<mode> ... live=live-crud-transaction-migration-ok` 5/5 | `artifacts/evidence/ef8-package-consumer-live-{pg,a,b,c,d}.log` |
| Live CLI/scaffold | `dotnet ef migrations add/database update/dbcontext scaffold/database update 0` with `dotnet-ef` 8.0.34 and packed provider 8.0.0 | apply + rollback PG/A/B/C/D; scaffold compile 0 errors in all modes; generated files under `artifacts/tooling-consumer-ef8/Scaffold*` | `artifacts/evidence/ef8-cli-{update,scaffold,build-scaffold,rollback}-*.log`, `artifacts/evidence/ef8-cli-restore.log` |
| Live samples | `samples/OpenGaussProviderValidation/Run-Migrations.ps1 -Mode All`; `OpenGaussProviderFeatureProbe --mode all` | Migration sample all stages PASS in PG/A/B/C/D; probe **60 passed / 0 failed** | `artifacts/evidence/ef8-sample-migrations-live.log`, `ef8-sample-probe-live.log` |
| Release walkthrough | Clean clone at `7aade57`, `NuGetAuditMode=all`; offline, pack/consumer, QuerySpec, LiveTests base fixtures, samples dry-run/generate-only and live | Offline **245/0/0**; consumer 5/5; QuerySpec **179/10/0 per mode**; live base **192/0/2 per mode**; samples **60/0** dry-run/live; migration sample PASS all modes | `artifacts/evidence/walkthrough-ef8-*.log` |
| Cleanup | dropped all `eflive_ef8_*` databases and auto-provisioned missing test databases | no EF8 temporary databases remain; openGauss left running | live run records; no committed connection strings |
| Remote CI | GitHub Actions run `51505859355` on push `efcore/8.0` @ `e0febfc`; `.github/workflows/ci-cd.yml` | `verify` on `windows-latest` and `ubuntu-latest` both success: .NET 10/9/8 SDKs, Release tests, pack + `Verify-Package.ps1` shape validation; tag-only consumer and upload skipped because the ref is not a tag; `publish` skipped | `ci-github-run-51505859355.log` |
| Sibling branch CI | GitHub Actions runs `51505749565` (`efcore/9.0` @ `5144a11`) and `51506001764` (`efcore/10.0` @ `bcd091d`); shared aligned workflow | `verify` on `windows-latest` and `ubuntu-latest` both success with branch-local net9/net10 package lines; tag-only consumer skipped | `ci-github-run-51505749565.log`, `ci-github-run-51506001764.log` |

Raw logs stay under ignored `artifacts/`; credentials and full connection strings are not
stored in evidence logs. All temporary databases created for this EF8 run were dropped.

### Live profile details

- EF8-verified single-node openGauss 7.0.0 LTS (`7.0.0`, build `2397a86f`,
  server-reported `9.2.4`) was used over TLS with dedicated `appuser`-owned databases for
  PG/A/B/C/D. Admin (`ogadmin`) was used only for `CREATE DATABASE`; the live auto-provision
  check used the separately supplied create connection string and dropped its generated
  database. The delete fixture used a dedicated empty database that the test dropped.
- Skipped live checks are optional restricted-permission fixture (PG and all modes) and
  delete fixture (A/B/C/D); their environment variables were intentionally not supplied.
  Query-spec skipped counts are listed in the section 1 difference bullet and in
  `ef8-queryspec-*.log`.
- No EF8 provider code calls Connector internals or adds runtime dependencies on
  Npgsql/OceanBase; the Connector pin is exact `[0.2.2]`.

### Milestones

| Milestone | State | Summary |
| --- | --- | --- |
| M1 EF8 vertical slice | Complete locally, live and in remote CI | Offline suite, live matrix, query specs, package/consumer, CLI/scaffold and samples pass; Windows/Linux CI run `51505859355` passed; tag pending |
| M2 EF9 vertical slice | Implemented and CI verified on `efcore/9.0` | Branch-local offline/live acceptance and Windows/Linux CI run `51505749565` passed; tag/publish execution pending |
| M3 All-branch core complete | EF10/EF9/EF8 implemented independently | Core verified on all three branches; tag consumer and publish execution remain |
| M4 Real-database acceptance | EF8 passed | openGauss 7.0.0 LTS PG/A/B/C/D: provider 199/192 and query-spec 179 passed per mode; consumer, CLI and samples pass |
| M5 Release readiness | Ready for release at `8.0.0`; tag/publish pending | Code, offline, live, samples and pack gates passed; authorized tag-run consumer and publication remain |

## 3. Release Gates and Remaining Work (EF8)

| Gate / task | State | What remains and done condition |
| --- | --- | --- |
| EF8 remote CI | Passed | GitHub Actions run `51505859355` on push to `efcore/8.0` @ `e0febfc`: `verify` jobs on `windows-latest` and `ubuntu-latest` both succeeded (.NET 10/9/8 SDKs, Release tests, pack and `Verify-Package.ps1` shape validation); tag-only consumer and `publish` skipped because the run was not a tag. |
| PKG-02 / PKG-03 Linux evidence | Passed | Linux and Windows CI run `51505859355` reran the Release default solution and package checks. Live and query-spec acceptance remains local Windows evidence as recorded above. |
| EF8 live acceptance | **Passed (Windows)** | Provider live matrix, query-spec, live package consumer, CLI generate/update/rollback/scaffold and live samples recorded above |
| EF8 release walkthrough (2026-12-24) | **Passed** | Clean-clone offline 245/0/0, pack/consumer 5/5, QuerySpec 179/10/0 per mode, base live provider 192/0/2 per mode, sample probe 60/0 dry-run+live, migration sample PASS all modes; evidence `walkthrough-ef8-*.log` |
| Tag-run consumer / PKG-04 | Local/live pass; tag run pending | Tag CI must run the isolated consumer against the exact tagged artifact |
| PKG-05 workflow | Verified | Run `51505859355` passed Windows/Linux jobs on `e0febfc`; workflow mirrors `efcore.oceanbase` and remains branch-aware for `efcore/8.0` |
| REL/PKG-09 release execution | Not started | `8.0.0` confirmed unpublished on NuGet; configure NuGet Trusted Publishing/OIDC; tag `v8.0.0` and publish only after explicit authorization |
| EF9 branch | Implemented and CI passed | Release version `9.0.0`; separate branch/source/tests with branch-local evidence and Windows/Linux CI; `v9.0.0` tag/publish still needs explicit authorization |
| EF10 branch | Implemented and CI passed | Release version `10.0.0`; separate branch with branch-local evidence and Windows/Linux CI; `v10.0.0` tag/publish and explicit authorization pending |

## 4. Evidence and Maintenance Rules

- Default tests and the default solution stay offline. Live tests require external opt-in
  environment variables and authorized, cleanable objects; never commit credentials.
- A test result records provider/EF/Connector/runtime/server versions and pass/fail/skip
  counts. Skipped or unexecuted checks are never reported as passes.
- EF Core 8, 9 and 10 evidence is branch-local; do not copy another branch's live results
  into this document as EF8 acceptance.
- Update feature state in the inventory only with corresponding code and EF8 evidence;
  update release gates here. Keep raw logs under `artifacts/` and do not add duplicate
  status files.
- No push, tag or package publish without explicit user authorization.
