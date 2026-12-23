# efcore.opengauss Development Progress

Current EF Core 10 status, release gates and evidence. Feature definitions, stable IDs,
states and the complete deferred-capability backlog are owned by the
[feature inventory](efcore-opengauss-feature-inventory.md). Architecture contracts are in
the [design baseline](efcore-opengauss-design.md).

| Item | Value |
| --- | --- |
| Branch / target | `efcore/10.0` / `net10.0`, provider version `10.0.0` (current source) |
| Dependencies | EF Core `10.0.0`, `OpenGaussConnector` exact `[0.2.2]`, .NET SDK 10.0.403/runtime 10.0.14 |
| Acceptance environment | openGauss 7.0.0 LTS single-node, PG/A/B/C/D, TLS required, Windows NT 10.0.26300.0 |
| Last updated | 2026-12-23 |

## 1. Current Status

- **EF10 implementation and local acceptance are complete.** Local tests, live matrix,
  package, CLI and samples pass with Connector 0.2.2.
- **Feature state:** 64 of 69 feature rows are `Verified`; PKG-02, PKG-03, PKG-04 and
  PKG-05 are `Implemented` awaiting remote CI/tag evidence; PKG-09 release execution is
  `Not started`. See the [inventory summary](efcore-opengauss-feature-inventory.md#1-status-summary).
- **This is a first-release scope claim, not full EF Core/openGauss parity.** Deferred
  capabilities are explicitly listed in the
  [inventory](efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features).
  Opt-in provider/catalog/migration/tooling/query-spec/sample evidence is recorded below.
- **EF Core 8 and 9 branches are not started.** `efcore/8.0` and `efcore/9.0` are reserved
  for independent ports; EF10 evidence cannot be reused as their acceptance.

### Milestones

| Milestone | State | Summary |
| --- | --- | --- |
| M1 EF10 vertical slice | Locally complete | Offline suite, package, live matrix, query specs, CLI and samples pass |
| M2 EF9/EF8 vertical slices | Not started | Reserved branches; no port or package yet |
| M3 All-branch core complete | Not started for EF8/9 | EF10 core implemented; EF8/9 must adapt version-local APIs and run their own gates |
| M4 Live-database acceptance | EF10 passed | PG/A/B/C/D provider, query-spec, consumer and samples passed; EF8/9 not run |
| M5 Release readiness | Pending | Remote CI/tag/release gates and explicit authorization remain |

## 2. Release Gates and Remaining Work

| Gate / task | State | What remains and done condition |
| --- | --- | --- |
| CI-01 / PKG-05 — remote CI | Not run remotely | Workflow `.github/workflows/ci-cd.yml` is written and locally YAML/prerelease validated; push/PR must pass the Windows/Linux matrix and package checks. No push has been performed. |
| PKG-02 / PKG-03 — Linux test evidence | Windows local only | Offline and query-spec results below are from Windows; Linux CI must produce the matching branch evidence. |
| TST-04 / PKG-04 — tag package consumer | Local pass; tag run pending | Local isolated offline/live consumers pass; the tag workflow must run the consumer against the exact packed artifact. |
| REL-02 / PKG-09 — release execution | Not started | Commit the working tree, choose the new package version (current source is still `10.0.0`), verify package ID/license/README/symbols/OIDC, pass tag CI, then tag/publish only with explicit authorization. |
| EF8/EF9 branches | Not started | Separate branches must port feature groups and rerun offline/live/package gates; not part of EF10 local closure. |

### Immediate release order

1. Commit the working tree; decide the release version and update the package version if it
   is not `10.0.0`.
2. Rerun the default solution and package verification, then push/PR for remote CI.
3. Confirm Linux CI and the tag-run `PackageConsumer` pass on the exact release commit.
4. Verify package identity/licenses/OIDC and create the tag/publish only after explicit
   authorization. Current work was not pushed, tagged or published.

## 3. Ordered Gaps Closed in This Increment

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

## 4. Current Evidence (EF10, 2026-12-23)

Commands run on the local Windows acceptance environment. Raw logs are under ignored
`artifacts/evidence/`; connection strings and credentials are not stored in tracked files.

| Scope | Command / trigger | Result | Evidence log |
| --- | --- | --- | --- |
| Offline gate | `dotnet test OpenGauss.EntityFrameworkCore.slnx -c Release --nologo -v:minimal -m:1 -nr:false` | 849 passed / 0 failed / 2 skipped (unit 219, functional 17, specification 613/2) | `offline-solution-test-023-final.log` |
| Official query specs | `OPENGAUSS_TEST_COMPAT_MODE=<m>` and `OPENGAUSS_QUERY_SPEC_CONNECTION_STRING=<authorized>`; `dotnet test tests/OpenGauss.EntityFrameworkCore.QuerySpecificationTests/... -c Release --nologo -v:minimal` | 398 passed / 9 skipped / 0 failed per mode across all families; all JSON tests enabled/passing; `byte[][]` stays native `bytea[]` | `queryspec-{pg,a,b,c,d}-newfeatures.log` |
| Live provider matrix | `OPENGAUSS_RUN_LIVE_TESTS=1`, `OPENGAUSS_TEST_CONNECTION_STRING`, `OPENGAUSS_TEST_COMPAT_MODE`; `dotnet run --project tests/OpenGauss.EntityFrameworkCore.LiveTests/... -c Release` | PG 224 passed / 0 failed / 0 skipped (optional permission/delete/create fixtures included); A/B/C/D 210 passed / 0 failed / 2 skipped; new features: `LIVE_AUTO_PROVISION_OK`, `LIVE_BULKCOPY_OK`, `LIVE_JAGGED_OK`, `LIVE_USERTYPES_OK`, `LIVE_STOREDPROCEDURE_OK ... scaffoldRoutines=1` | `live-{pg,a,b,c,d}-newfeatures.log` |
| Pack | `dotnet pack src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release -o artifacts/release --nologo -v:minimal` | `Sharp.OpenGauss.EntityFrameworkCore.10.0.0.nupkg` 89819 bytes; `.snupkg` 33395 bytes | `pack-023-newfeatures.log` |
| Package shape + offline consumer | `./tests/OpenGauss.EntityFrameworkCore.PackageConsumer/Verify-Package.ps1 -PackagePath ... -RunConsumer` | Shape OK; isolated feed restore and consumer pass in PG/A/B/C/D | `package-verify-023-newfeatures.log` |
| Live package consumer | Packed consumer with `OPENGAUSS_CONSUMER_LIVE=1`, dedicated mode databases | Pass 5/5 modes: `live=live-crud-transaction-migration-ok` | `package-consumer-live-{pg,a,b,c,d}-023.log` |
| Isolated CLI | Packed feed + `dotnet ef` 10.0.15 in PG/A/B/C/D | Migrations add/script/update/rollback/scaffold pass; scaffold builds 0 warnings/0 errors | `ef022-*` logs |
| Samples | `OpenGaussProviderFeatureProbe --mode all`; `Run-Migrations.ps1 -Mode All` | Feature probe 60 passed / 0 failed; migration sample PASS in all five modes | `sample-probe-022.log`, `sample-migrations-022.log` |
| Local CI validation | YAML parse and prerelease pack/verify with expected version/revision | Prerelease pack and isolated consumer pass; remote CI not run | `ci-pack-prerelease-022.log`, `ci-verify-prerelease-022.log` |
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
  this is not a provider blocker. A Connector-side usability improvement to accept nonzero
  offsets directly is optional and would not change the provider contract.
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
  modes, distributed transactions and EF8/9 are not claimed.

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
