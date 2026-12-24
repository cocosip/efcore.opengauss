# efcore.opengauss Development Progress

Current EF Core 10 status, release gates and evidence. Feature definitions, stable IDs,
states and the complete deferred-capability backlog are owned by the
[feature inventory](efcore-opengauss-feature-inventory.md). Architecture contracts are in
the [design baseline](efcore-opengauss-design.md).

| Item | Value |
| --- | --- |
| Branch / target / release version | `efcore/10.0` / `net10.0`, release version **`10.0.0`** |
| Dependencies | EF Core `10.0.0`, `OpenGaussConnector` exact `[0.2.2]`, .NET SDK 10.0.403/runtime 10.0.14 |
| Acceptance environment | openGauss 7.0.0 LTS single-node, PG/A/B/C/D, TLS required, Windows NT 10.0.26300.0 |
| Last updated | 2026-12-24 |

## 1. Current Status

- **EF Core 10 `10.0.0` is released.** Tag `v10.0.0` points at branch commit `78b7ce3`.
  Tag workflow run `51532005014` (attempt 3) passed on `windows-latest`: Release tests,
  pack and package-shape verification, the isolated package consumer in PG/A/B/C/D,
  artifact upload and the NuGet Trusted Publishing `publish` job.
  `Sharp.OpenGauss.EntityFrameworkCore` `10.0.0` is published on NuGet; the published
  package matches the tagged CI artifact entry-for-entry, with only NuGet's added
  `.signature.p7s` differing. Local tests, live matrix, package, CLI and samples pass
  with `OpenGaussConnector` 0.2.2. Branch head `78b7ce3` passed Windows/Linux branch CI
  in run `51527514881`.
- **Offline:** default solution builds with 0 warnings / 0 errors and passes
  **849 passed / 0 failed / 2 skipped** (unit 219, functional 17, specification 613 passed /
  2 skipped). Walkthrough build `Sharp.OpenGauss.EntityFrameworkCore.10.0.0` (`lib/net10.0`,
  EF Core `[10.0.0, 11.0.0)`, exact `OpenGaussConnector [0.2.2]`) is 90819 bytes (`snupkg`
  33259 bytes) and passes package-shape and isolated offline consumer checks in 5/5 modes.
- **Live (real openGauss 7.0.0 LTS, PG/A/B/C/D):** the earlier full-fixture provider run
  reached **PG 224 passed / 0 failed / 0 skipped** and **A/B/C/D 210 passed / 0 failed /
  2 skipped** (optional PG-only permission/delete fixtures skipped); the clean-clone
  base-fixture walkthrough reached **210 passed / 0 failed / 2 skipped per mode**. Official
  query-spec passed **398 / 9 skipped / 0 failed per mode**. Earlier isolated live packed
  consumer passed 5/5 modes and `dotnet-ef` 10.0.15 live update/rollback/scaffold-compile
  passed in all modes. EF Core 10.0.0, Connector 0.2.2, runtime 10.0.14, server 9.2.4.
- **Release walkthrough (2026-12-24, clean clone @ `eb80ccc`, `NuGetAuditMode=all`):**
  offline **849 passed / 0 failed / 2 skipped**; pack 90819 bytes (`snupkg` 33259) plus
  isolated offline consumer 5/5 modes; official query-spec **398 passed / 9 skipped /
  0 failed per mode**; base live provider **210 passed / 0 failed / 2 skipped per mode**;
  sample feature probe **60 passed / 0 failed** dry-run and live; migration sample PASS
  in generate-only and live modes for all five modes; all temporary `efwalk_ef10_*`
  databases dropped. Raw logs stay under ignored `artifacts/evidence/walkthrough-ef10-*.log`.
- **Feature state:** **69 of 69 feature rows are `Verified`**; PKG-04 tag-run consumer
  and PKG-09 release execution are closed. See the
  [inventory summary](efcore-opengauss-feature-inventory.md#1-status-summary).
- **This is a first-release scope claim, not full EF Core/openGauss parity.** Deferred
  capabilities are explicitly listed in the
  [inventory](efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features).
  Opt-in provider/catalog/migration/tooling/query-spec/sample evidence is recorded below.
- **EF Core 9 and 8 branches are independently released on their own branches** at
  versions `9.0.0` (tag `v9.0.0`, tag run `51532005359`) and `8.0.0` (tag `v8.0.0`, tag
  run `51532004258`), with branch-local walkthrough evidence, Windows/Linux CI and their
  own published NuGet packages; EF10 evidence is not reused as their acceptance. Package
  lines stay major-specific: EF8 net8/EF Core `[8.0.0,9.0.0)`, EF9 net9/EF Core
  `[9.0.0,10.0.0)` and EF10 net10/EF Core `[10.0.0,11.0.0)`.

### Milestones

| Milestone | State | Summary |
| --- | --- | --- |
| M1 EF10 vertical slice | Complete locally, in walkthrough and in remote CI | Offline suite, package, live matrix, query specs, CLI, samples and clean-clone release walkthrough pass; Windows/Linux CI run `51527514881` passed; tag run `51532005014` verify+publish passed |
| M2 EF9/EF8 vertical slices | Released and CI verified on their branches | `efcore/9.0` (run `51532005359`) and `efcore/8.0` (run `51532004258`) passed branch-local offline/live/sample walkthroughs, Windows/Linux CI and tag verify+publish at versions `9.0.0`/`8.0.0` |
| M3 All-branch core complete | Released on all three branches | EF10, EF9 and EF8 core implemented, independently verified and published; tags `v10.0.0`/`v9.0.0`/`v8.0.0` passed tag workflows |
| M4 Live-database acceptance | Passed on all three branches (Windows) | PG/A/B/C/D provider, query-spec, consumer and samples passed per branch; Linux live proof remains branch-local gap |
| M5 Release readiness | Complete | Branch CI, tag-run consumer, Trusted Publishing publish and published-artifact content verification passed for all three versions |

## 2. Release Gates and Remaining Work

| Gate / task | State | What remains and done condition |
| --- | --- | --- |
| CI-01 / PKG-05 — remote CI | Passed | Branch run `51527514881` on `efcore/10.0` @ `78b7ce3`: `verify` on `windows-latest` and `ubuntu-latest` both succeeded (.NET 10/9/8 SDKs, Release tests, pack and `Verify-Package.ps1` shape validation). Tag run `51532005014` @ `v10.0.0`: verify, isolated consumer and publish succeeded. |
| PKG-02 / PKG-03 — Linux test evidence | Passed | Linux and Windows CI run `51527514881` ran the Release default solution and package checks. Live and query-spec acceptance remains local Windows evidence as recorded below. |
| TST-04 / PKG-04 — tag package consumer | Verified | Tag run `51532005014` restored and ran the isolated package consumer against the tagged artifact in PG/A/B/C/D; local offline/live consumer checks also passed 5/5 modes. |
| REL-02 / PKG-09 — release execution | Verified | Tag `v10.0.0` at `78b7ce3` passed tag workflow `51532005014` (attempt 3) and published `Sharp.OpenGauss.EntityFrameworkCore` `10.0.0` on NuGet. The published package shares every entry and hash with the tag CI artifact; only NuGet's `.signature.p7s` is added. |
| EF8/EF9 branches | Released | `efcore/8.0` @ `5cc2ae1` (tag `v8.0.0`, run `51532004258`) and `efcore/9.0` @ `374073e` (tag `v9.0.0`, run `51532005359`) passed branch Windows/Linux CI and tag verify+publish; `8.0.0` and `9.0.0` are published on NuGet. Neither is evidence for EF10 closure. |

### Release execution record (2026-12-24)

1. Release versions `10.0.0`, `9.0.0` and `8.0.0` were confirmed in
   `Directory.Build.props` (`Version`) on their own branches and absent from NuGet.
2. Branch heads passed Windows/Linux CI: EF10 run `51527514881` @ `78b7ce3`; EF9 run
   `51524010554` @ `374073e`; EF8 run `51521677999` @ `5cc2ae1`.
3. NuGet Trusted Publishing was configured for `cocosip/efcore.opengauss` workflow
   `ci-cd.yml` under profile `virtual`. The first publish attempts failed with HTTP 401
   until the policy was corrected; the reruns succeeded.
4. Tags `v10.0.0`, `v9.0.0` and `v8.0.0` were pushed at the matching branch heads. Tag
   workflows passed Release tests, pack/shape validation, the isolated consumer in
   PG/A/B/C/D, artifact upload and publish: EF10 run `51532005014` (attempt 3), EF9 run
   `51532005359` (attempt 2), EF8 run `51532004258` (attempt 2).
5. Published packages were verified on NuGet: versions `8.0.0`, `9.0.0` and `10.0.0`
   are available from the flat container; each published package contains the same
   entries and SHA-256 hashes as its tag CI artifact, with only `.signature.p7s` added
   by NuGet. PKG-04 and PKG-09 are `Verified`.

## 3. Ordered Gaps Closed in This Increment

- **CI/CD alignment and NuGet audit fixes (2026-12-24):** `.github/workflows/ci-cd.yml`
  mirrors `efcore.oceanbase` across `efcore/8.0`, `efcore/9.0` and `efcore/10.0`:
  branch/PR runs on Windows and Linux with .NET 10/9/8 SDK setup, Release tests, pack and
  package-shape verification; matching release tags run the isolated consumer in
  PG/A/B/C/D and upload one `*.nupkg` for the protected Trusted Publishing job. EF8 keeps
  net8 packages inside EF Core `[8.0.0,9.0.0)` (`System.Security.Cryptography.Pkcs`
  8.0.2, `.Xml` 8.0.5, `Microsoft.Extensions.Caching.Memory` 8.0.1, `System.Text.Json`
  8.0.6). EF9 keeps net9 packages inside EF Core `[9.0.0,10.0.0)` (Pkcs/Xml 9.0.23,
  `Microsoft.Build.Tasks.Core` 17.8.43 override for `SpecificationTests` and
  `QuerySpecificationTests`, plus EF9 test expectation fixes aligned to `9.0.0`). EF10
  keeps net10 packages inside EF Core `[10.0.0,11.0.0)` (Pkcs/Xml 10.0.16). Latest remote
  runs `51521677999` (EF8), `51524010554` (EF9) and `51506001764` (EF10) all passed
  Windows/Linux jobs.

- **Release walkthrough and branch audit cleanup (2026-12-24):** independent clean clones
  with `NuGetAuditMode=all` passed the full gates on all three branches: EF8 @ `7aade57`
  (offline 245/0/0, base live 192/0/2 per mode, QuerySpec 179/10/0 per mode), EF9 @
  `bc7d84d` (offline 849/0/2, base live 210/0/2 per mode, QuerySpec 363/8/0 per mode) and
  EF10 @ `eb80ccc` (offline 849/0/2, base live 210/0/2 per mode, QuerySpec 398/9/0 per
  mode). Each branch also passed pack/isolated offline consumer in 5/5 modes, feature
  probe 60/60 dry-run and live, and migration sample PASS in generate-only and live modes;
  all temporary `efwalk_*` databases were dropped. The EF9 walkthrough exposed test
  literals aligned to EF10 (`3f6d5f3`) and a missing audited `Microsoft.Build.Tasks.Core`
  override in the non-default `QuerySpecificationTests` project (`bc7d84d`), now aligned
  with `SpecificationTests`.

- **Optional PG permission/delete fixtures on Connector 0.2.2:** passed with the original
  `CompatibilityMode=PG` delete connection; PG live acceptance with optional fixtures
  passes (224/0/0 after the EF10 extension increment). The root cause was fixed: `EnsureDeleted` now opens its maintenance
  connection in `Auto` mode and quotes the target name for that session.
- **Isolated packed `dotnet ef` CLI:** migration add, idempotent script, update, rollback,
  scaffold and compile passed in PG/A/B/C/D under the packed provider and Connector 0.2.2.
- **Migration lock error release:** the live test now throws inside a transaction-scoped
  lock holder, verifies rollback, then reacquires the lock (`errorRelease=1`).
- **Real server transient retry:** a second connection terminates the EF backend during
  `pg_sleep(2)` via `pg_terminate_session`; SQLSTATE `57P01` is now classified as transient
  by default and the execution strategy retries once (`attempts=2 retried=1`). The earlier
  injected IO-wrapped failure retry remains covered.
- **Nonzero-offset DateTimeOffset:** provider normalizes scalar parameters, literals and
  primitive-array elements to the same UTC instant before the Connector boundary. The two
  official DateTimeOffset skip categories were removed; scalar/array tests pass in all modes.
- **Additional provider-only capabilities:** `UseHiLo` sequence-backed hi-lo generation
  (block 10, rollback gap preservation, cross-context/concurrent allocation), caller-owned
  `OpenGaussDataSource` overloads, `EF.Functions.Collate` with mode-quoted identifiers and
  live `COLLATE "C"` update/filter evidence, built-in ranges via `OpenGaussRange<T>`
  (`int4range`, `int8range`, `numrange`, `daterange`, `tsrange`, `tstzrange`), rectangular
  rank-2 multidimensional arrays (`T[,]`, including null string elements), and opt-in
  `MaxBatchSize` batching with Connector `ReWriteBatchedInserts` on/off all pass in PG/A/B/C/D.
  `UseNodaTime()` enables the public `OpenGaussConnector.NodaTime` plugin and maps
  `Instant`, `LocalDate`, `LocalTime`, `LocalDateTime`, `OffsetTime`, `OffsetDateTime`,
  `ZonedDateTime`, `Duration` and `Period`; round-trip, null and equality tests pass in
  PG/A/B/C/D, including A-mode `LocalDate` timestamp conversion and UTC normalization of
  non-UTC timestamp parameters.
  JSON/JSONB scalar string columns and single owned `OwnsOne(...).ToJson()` objects now save,
  materialize, path-query, partially update and delete through `jsonb_set`/`to_json`; live
  round-trip/query/update/delete pass in PG/A/B/C/D. `OwnsMany(...).ToJson()` owned
  collections and primitive `List<T>` properties inside JSON now use collection JSON
  reader/writers, `jsonb_array_elements` lateral table translation and array extraction;
  round-trip/`Any`/`Contains`/update pass in PG/A/B/C/D. Scalar schema-qualified
  `HasDbFunction` mapping passes projection/predicate live tests in PG/A/B/C/D.
  EF stored-procedure insert/update/delete mapping generates `CALL` with output-only
  parameters handled as `NULL` in PG/A/C/D and original-value key/rows-affected
  propagation. B-mode single-query wrapper procedures are supported too: Connector returns
  OUT uservar values as strings, and `OpenGaussModificationCommandBatch` normalizes them to
  EF's expected `DbType` before output propagation. Live insert generated-key, update,
  delete and table-scaffolding-beside-procedures checks pass in PG/A/B/C/D. EF relational
  scaffolding has no routine shape; the new `OpenGaussStoredProcedureScaffolder`
  catalog extension reads routine metadata and emits function mappings/templates without
  pretending that EF can infer an entity association.
- **EF Core 10 extension increment (not deferred to another version):** JSON-backed jagged
  arrays (`T[][]`, `byte[][]` kept native), native enum/composite/domain mapping through
  public Connector `TypeMapper.MapEnum`/`MapComposite` plus provider options,
  `BulkCopy`/`BulkCopyAsync` over Connector public binary COPY,
  `OpenGaussStoredProcedureScaffolder` catalog/code generation, and automatic
  database/schema creation in `EnsureCreated` all pass live tests in PG/A/B/C/D.
  Enum/composite mappings call `ReloadTypes()` after opening because Connector's
  connection type mapper is reset on close and database info is cached per connection
  string; types must exist before a mapped context opens. Non-privileged
  `appuser` receives server SQLSTATE `42501` when attempting `CREATE DATABASE`; a
  `CREATEDB` fixture verified database + schema + table creation and EnsureDeleted cleanup.
- **Server-side capability confirmation (openGauss 7.0.0 LTS, 2026-12-23):** `pg_proc`
  exposes procedures/functions with parameter modes and OIDs; standard PL/pgSQL
  procedures work in PG/A/C/D and single-query procedures in B; Connector public binary
  COPY is live-verified; native enums/composites/domains are accepted by the server and
  Connector after `ReloadTypes()` (domain arrays are rejected; multiranges absent);
  rectangular arrays are native while jagged arrays have no single native array value, so
  the provider uses a JSON payload for jagged arrays; `CREATE DATABASE`/`CREATE SCHEMA`
  and catalog reads succeed with the required privileges. No Connector source change was
  required.
- **Documentation cleanup:** the obsolete connector-issues document was removed; README,
  package guide, design, inventory and this progress record were consolidated, with missing
  capabilities and release gaps stated in one place.
- **EF10 deferred-capability decision rechecked (2026-12-24):** no maintained official
  openGauss EF Core 10 provider exists (`OpenGauss.EntityFrameworkCore.*` and
  `github.com/opengauss/efcore.pg` return 404; the only openGauss EF package on NuGet is
  third-party `Ericc.EntityFrameworkCore.OpenGauss` 2.0.0 for `net6.0`/EF Core 6.0.22).
  EF Core 10 references are PostgreSQL-only `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4
  (multiranges, NetTopologySuite PostGIS plugin 10.0.4 and NodaTime plugin 10.0.4) and
  `HuaweiCloud.EntityFrameworkCore.GaussDB` 0.0.1 for `net10.0`/EF Core 10.0.0, whose
  source contains GaussDB multirange, NetTopologySuite and NodaTime mappings but targets
  GaussDB and its own driver, with no EF10 plugin packages on NuGet. On the fixed openGauss
  7.0.0 server multiranges and PostGIS are absent, EF NativeAOT/precompiled queries remain
  experimental, and Connector trimming/AOT is not a target. Deferred items therefore stay
  out of EF10 scope; no provider or Connector change is requested.
- **NodaTime non-UTC offset boundary confirmed (2026-12-24):** `timestamptz` stores a UTC
  instant, and the provider normalizes non-UTC `OffsetDateTime`/`ZonedDateTime` values to
  UTC before the Connector boundary. The Connector plugin's UTC-only parameter contract
  matches Npgsql 10.0.4's NodaTime converters, which also reject non-zero offsets for
  `timestamptz`, so this is neither a provider gap nor a Connector change request.

## 4. Current Evidence (EF10, 2026-12-24)

### Clean-clone release walkthrough (2026-12-24)

An independent clean clone at `eb80ccc` on the Windows acceptance host was run
serially against fresh openGauss 7.0.0 LTS PG/A/B/C/D databases with
`NuGetAuditMode=all`, `OpenGaussPackagePrefix=Sharp` and external connection
variables. Raw logs are under ignored `artifacts/evidence/walkthrough-ef10-*.log`;
connection strings and credentials are not stored in tracked files.

| Scope | Command / trigger | Result | Evidence log |
| --- | --- | --- | --- |
| Offline gate | `dotnet test OpenGauss.EntityFrameworkCore.slnx -c Release -m:1 -nr:false` in the clean clone with `NuGetAuditMode=all` | **849 passed / 0 failed / 2 skipped** (unit 219, functional 17, specification 613/2) | `walkthrough-ef10-offline.log` |
| Feature builds | `dotnet build` of LiveTests, QuerySpecificationTests, samples and validation sample in Release | 0 warnings / 0 errors for each | `walkthrough-ef10-build-*.log` |
| Pack and package shape | `dotnet pack src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release -o artifacts/release` | `Sharp.OpenGauss.EntityFrameworkCore.10.0.0.nupkg` 90819 bytes; `.snupkg` 33259 bytes; `lib/net10.0` | `walkthrough-ef10-pack.log` |
| Isolated offline consumer | `Verify-Package.ps1 -PackagePath ... -RunConsumer` | `PACKAGE_SHAPE_OK`; `PACKAGE_CONSUMER_OK` in PG/A/B/C/D (`live=offline`) | `walkthrough-ef10-package-verify.log` |
| Base live provider matrix | `OPENGAUSS_RUN_LIVE_TESTS=1` per mode with fresh authorized databases | Each PG/A/B/C/D **210 passed / 0 failed / 2 skipped** (permission/delete optional fixtures not supplied); transient retry marker `LIVE_RETRY_SERVER_OK ... sqlstate=57P01 retried=1`; versions EF 10.0.0.0, Connector 0.2.2.0, runtime 10.0.14, server 9.2.4 | `walkthrough-ef10-live-{pg,a,b,c,d}.log` |
| Official query-spec | `OPENGAUSS_QUERY_SPEC_CONNECTION_STRING` per mode, full QuerySpecificationTests project | Each PG/A/B/C/D **398 passed / 9 skipped / 0 failed** | `walkthrough-ef10-queryspec-{pg,a,b,c,d}.log` |
| Sample feature probe | `OpenGaussProviderFeatureProbe --dry-run --mode all` and live `--mode all` | **60 passed / 0 failed** dry-run and **60 passed / 0 failed** live (12 scenarios × 5 modes) | `walkthrough-ef10-sample-probe-{dryrun,live}.log` |
| Migration validation sample | `Run-Migrations.ps1 -Mode All -GenerateOnly` and live `-Mode All` | **PASS** in all five modes generate-only and live: apply, insert, upgrade, rollback preserve/reapply twice, rollback to zero and cleanup | `walkthrough-ef10-sample-migrations-{generateonly,live}.log` |
| Remote CI | GitHub Actions run `51506001764` on push `efcore/10.0` @ `bcd091d` | `verify` on `windows-latest` and `ubuntu-latest` both success: .NET 10/9/8 SDKs, Release tests, pack and `Verify-Package.ps1` shape validation; tag-only consumer/upload skipped (not a tag); `publish` skipped | `ci-github-run-51506001764.log` |
| Cleanup | DBA query after the serial walkthrough | Zero `efwalk_ef10_*` databases remained; serial walkthrough logs show all temporary databases dropped | live acceptance query during walkthrough |

### Earlier acceptance evidence (2026-12-23, rechecked 2026-12-24)

Commands run on the local Windows acceptance environment. Raw logs are under ignored
`artifacts/evidence/`; connection strings and credentials are not stored in tracked files.

| Scope | Command / trigger | Result | Evidence log |
| --- | --- | --- | --- |
| Offline gate | `dotnet test OpenGauss.EntityFrameworkCore.slnx -c Release --nologo -v:minimal -m:1 -nr:false` | 849 passed / 0 failed / 2 skipped (unit 219, functional 17, specification 613/2); rerun 2026-12-24 on Windows/.NET SDK 10.0.403: 849 passed / 0 failed / 2 skipped | `offline-solution-test-023-final.log`, `offline-solution-test-verify.log` |
| Official query specs | `OPENGAUSS_TEST_COMPAT_MODE=<m>` and `OPENGAUSS_QUERY_SPEC_CONNECTION_STRING=<authorized>`; `dotnet test tests/OpenGauss.EntityFrameworkCore.QuerySpecificationTests/... -c Release --nologo -v:minimal` | 398 passed / 9 skipped / 0 failed per mode across all families; all JSON tests enabled/passing; `byte[][]` stays native `bytea[]` | `queryspec-{pg,a,b,c,d}-newfeatures.log` |
| Live provider matrix | `OPENGAUSS_RUN_LIVE_TESTS=1`, `OPENGAUSS_TEST_CONNECTION_STRING`, `OPENGAUSS_TEST_COMPAT_MODE`; `dotnet run --project tests/OpenGauss.EntityFrameworkCore.LiveTests/... -c Release` | PG 224 passed / 0 failed / 0 skipped (optional permission/delete/create fixtures included); A/B/C/D 210 passed / 0 failed / 2 skipped; new features: `LIVE_AUTO_PROVISION_OK`, `LIVE_BULKCOPY_OK`, `LIVE_JAGGED_OK`, `LIVE_USERTYPES_OK`, `LIVE_STOREDPROCEDURE_OK ... scaffoldRoutines=1` | `live-{pg,a,b,c,d}-newfeatures.log` |
| Pack | `dotnet pack src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release -o artifacts/release --nologo -v:minimal` | `Sharp.OpenGauss.EntityFrameworkCore.10.0.0.nupkg` 89819 bytes; `.snupkg` 33395 bytes | `pack-023-newfeatures.log` |
| Package shape + offline consumer | `./tests/OpenGauss.EntityFrameworkCore.PackageConsumer/Verify-Package.ps1 -PackagePath ... -RunConsumer` | Shape OK; isolated feed restore and consumer pass in PG/A/B/C/D | `package-verify-023-newfeatures.log` |
| Live package consumer | Packed consumer with `OPENGAUSS_CONSUMER_LIVE=1`, dedicated mode databases | Pass 5/5 modes: `live=live-crud-transaction-migration-ok` | `package-consumer-live-{pg,a,b,c,d}-023.log` |
| Isolated CLI | Packed feed + `dotnet ef` 10.0.15 in PG/A/B/C/D | Migrations add/script/update/rollback/scaffold pass; scaffold builds 0 warnings/0 errors | `ef022-*` logs |
| Samples | `OpenGaussProviderFeatureProbe --mode all`; `Run-Migrations.ps1 -Mode All` | Feature probe 60 passed / 0 failed; migration sample PASS in all five modes | `sample-probe-022.log`, `sample-migrations-022.log` |
| Remote CI | GitHub Actions run `51506001764` on push `efcore/10.0` @ `bcd091d`; `.github/workflows/ci-cd.yml` | `verify` on `windows-latest` and `ubuntu-latest` both success: .NET 10/9/8 SDKs, Release tests, pack + `Verify-Package.ps1` shape validation; tag-only consumer and upload skipped because the ref is not a tag; `publish` skipped | `ci-github-run-51506001764.log` |
| Sibling branch CI | Latest GitHub Actions runs `51524010554` (`efcore/9.0` @ `374073e`) and `51521677999` (`efcore/8.0` @ `5cc2ae1`); shared aligned workflow | `verify` on `windows-latest` and `ubuntu-latest` both success with branch-local net9/net8 package lines and release versions `9.0.0`/`8.0.0`; tag-only consumer skipped | `ci-github-run-51524010554.log`, `ci-github-run-51521677999.log` |
| Local CI validation (pre-remote) | YAML parse and prerelease pack/verify with expected version/revision | Prerelease pack and isolated consumer pass; superseded by the remote CI row above | `ci-pack-prerelease-022.log`, `ci-verify-prerelease-022.log` |
| Cleanup | DBA query/drop of temporary fixtures after runs | Zero `eflive_*`/`efq_*` databases remained; zero `efq_%` schemas in `appdb*` | `cleanup-022-final.log` |

### Query-spec skip profile (9 per mode)

Two skips are upstream-conditioned (`SaveChangesAsync_accepts_changes_with_ConfigureAwait_true`
and `Parameter_with_inferred_value_converter`). The other seven are documented boundaries,
not passes:

- SQL Server `datetime` complex-type and UDF store-type tests (2).
- Provider intentionally maps rectangular rank-2 arrays (`T[,]`, MAP-07), while the official
  multidimensional-array test asserts multidimensional arrays are unsupported (1).
- EF 10.0.0 owned-projection tie ordering (1).
- Local `DateTimeKind` official seed (1).
- Two raw-SQL tests using unquoted mixed-case identifiers that are incompatible with the
  PostgreSQL-compatible identifier folding (2).

### Connector and environment asks (for the Connector project owner)

- **No Connector code change is required for the completed increment:** HiLo, `OpenGaussDataSource`,
  `Collate`, built-in ranges, rectangular arrays, NodaTime, owned JSON and opt-in batching all work
  through existing public Connector 0.2.2 APIs. `ReWriteBatchedInserts=true` was exercised
  through EF in PG/A/B/C/D.
- **NodaTime package and behavior:** `OpenGaussConnector.NodaTime` 0.2.2 is published on
  NuGet and is now a provider runtime dependency used only when `UseNodaTime()` is enabled.
  The Connector plugin accepts only UTC-offset `OffsetDateTime`/`ZonedDateTime` parameters
  for timestamptz; the provider normalizes them to UTC before the Connector boundary, so
  this is not a provider blocker. No Connector change is requested: the UTC-only contract
  matches Npgsql 10.0.4's NodaTime converters, and direct ADO.NET callers should normalize
  offsets to UTC as documented.
- **Future extension packages:** confirm `OpenGaussConnector.NetTopologySuite` and
  `OpenGaussConnector.Json.NET` 0.2.2 availability before integrating PostGIS/Json.NET;
  they are not provider dependencies today.
- **No Connector source change required for this increment:** public `MapEnum<TEnum>`/
  `MapComposite<T>` (generic), `TypeMapper.ReloadTypes`, binary COPY
  (`BeginBinaryImport`/`BeginBinaryImportAsync`) and public catalog SQL/commands cover the
  five EF10 capabilities. The provider invokes the public generic composite mapper via
  reflection; its non-generic `MapComposite(Type, ...)` overload raised
  `MissingMethodException` in the Connector probe, so the provider avoids it and uses the
  public generic overload. `MapEnum`/`MapComposite` require the server type to exist and
  database info to be refreshed with `ReloadTypes()` after type creation.
- **Fixed-server blockers:** PostGIS is not installed (`postgis_full_version()` fails with
  `42883`), and multirange types are absent (`int4multirange` fails with `42704`). Connector
  has handlers for these features, so these are environment/version limits, not provider
  or Connector code gaps; they cannot be live-accepted on this server image.
- **Precompiled/AOT/trimming:** explicitly deferred at user request because official EF
  Core 10 precompiled/AOT tooling is still unstable. Checked Connector documentation also
  marks Native AOT/trimming temporarily not done and composite mapping as not trimming-safe.
  No provider claim is made; this is not part of the current EF10 acceptance target.
- **Connector support markers reviewed:** Connector docs mark text/binary/raw/CSV COPY as
  live-verified; multirange/ltree/special types temporarily not done where the server lacks
  types/extensions or rejects domain array construction; PostGIS/NetTopologySuite rows are
  offline-only because the server lacks PostGIS; named stored-procedure argument notation
  is documented as unsupported by openGauss. This matches the provider-side boundary and
  avoids treating those as provider implementation failures.
- **Stored-procedure boundary:** mapping uses EF's public stored-procedure builders and
  mode-aware `CALL` generation; live acceptance passes in PG/A/B/C/D. B-mode procedures use
  single-query wrapper functions and the provider normalizes Connector's string OUT uservar
  values in `OpenGaussModificationCommandBatch`. The separate
  `OpenGaussStoredProcedureScaffolder` reads `pg_proc` via public Connector commands and
  emits function mappings/templates; EF's `DatabaseModel` still has no routine shape, so
  automatic entity CRUD mapping remains explicit.

## 5. Known Boundaries and Backlog

The complete missing-feature list with cause and reopen condition is the
[inventory deferred table](efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features).

Confirmed limitations of the fixed server/Connector target:

- `rowversion` is not available as an openGauss column type.
- Temporal precision is limited to `0..6`; precision 7/12 tests are not supported.
- B-mode savepoint names containing a backtick are rejected by openGauss 7.0.0;
  Connector surfaces a clear `NotSupportedException`.
- Only single-node openGauss 7.0.0 in PG/A/B/C/D is accepted; openGauss 6.0.6, HA, other
  modes, distributed transactions and cross-branch binaries are not claimed. EF8/9 have
  their own branch-local evidence and CI runs.

Remaining deferred capabilities are: modes outside PG/A/B/C/D; versions/HA/distributed
transactions; multiranges; PostGIS; precompiled/AOT/trimming; and EF multiplexing. Their
exact ownership and reopening conditions are in the inventory; deferred means "not
implemented/verified here", not "server unsupported". The EF10 increment implements
JSON-backed jagged arrays, native enum/composite/domain mappings, EF bulk copy,
stored-procedure/function routine scaffolding and automatic database/schema creation;
JSON owned objects/collections, one-dimensional and rectangular rank-2 arrays, built-in
ranges, opt-in NodaTime, functions/DbFunctions, stored-procedure CALL mapping, Collate,
HiLo, opt-in batching and `OpenGaussDataSource` remain covered by current evidence.

## 6. Evidence and Maintenance Rules

- Default tests and the default solution stay offline. Live tests require external opt-in
  environment variables and authorized, cleanable objects; never commit credentials.
- A test result records the provider/EF/Connector/runtime/server versions and pass/fail/skip
  counts. Skipped or unexecuted checks are never reported as passes.
- Update feature state in the inventory only with corresponding code and evidence; update
  release gates here. Keep raw logs under `artifacts/` and do not add duplicate status files.
- No push, tag or package publish without explicit user authorization.
