# efcore.opengauss Development Progress

| Item | Value |
| --- | --- |
| Design baseline | [efcore.opengauss Design Document](efcore-opengauss-design.md) |
| Feature baseline | [efcore.opengauss Feature Inventory](efcore-opengauss-feature-inventory.md) |
| Baseline date | 2026-12-21 |
| Current state | Design/feature/progress baseline v1.3 (all compatibility modes in scope); M0 `[x]`; M1 EF Core 10 offline vertical slice builds/tests/packs on `efcore/10.0`; `OpenGaussConnector` 0.2.0 published and adopted; continuing with remaining P0/offline work and live acceptance |
| Milestone checklist | `[x]` M0 Design baseline · `[ ]` M1 EF10 vertical slice · `[ ]` M2 EF9/EF8 vertical slices · `[ ]` M3 all-branch core · `[ ]` M4 live acceptance · `[ ]` M5 release readiness |
| Applicable branches | EF Core 8 (`efcore/8.0`), EF Core 9 (`efcore/9.0`), EF Core 10 (`efcore/10.0`) |

> This document decomposes the design into ordered, verifiable work. It does not replace the design or the feature inventory. When a design decision changes, update the design first, then this plan. **A checkbox is marked only after the deliverable is merged and the stated verification evidence exists.** No unexecuted command or unavailable live environment counts as complete.

## 1. State and Maintenance Rules

- Task states are `Not started`, `In progress`, `Completed`, `Blocked` and `Deferred`. In the tables, `[ ]` means not complete, `[x]` means completed, and `—` means the column does not apply.
- **Update in place, never append a second completion record.** When work finishes, flip that task's existing checkbox `[ ]` to `[x]` and put the commit/command/evidence summary into that same row (prefix with `[EF8]`, `[EF9]` or `[EF10]` when it differs by branch). Do not add a new row, duplicate task, or new "done" list when work finishes.
- Keep `[ ]` while a task is in progress or blocked and prefix the affected row's evidence area with `In progress:` or `Blocked:` plus the reason; check it only after the row's completion condition is met.
- Never renumber or reuse task/feature IDs. If work must be split, design the split and add a new ID once; subsequent work updates the existing IDs in place.
- The Change Log is only for baseline/scope revisions (new decisions, new features, revised rules), never a per-task completion log. Current evidence lives in the task row or its linked feature inventory row.
- Each branch completes its own cells. An EF Core 8 pass does not close EF Core 9 or 10, and EF Core 10 live results never fill EF Core 8/9 live evidence.
- Before the branches exist, this table is the three-line plan on `master`. After splitting, `efcore/8.0`, `efcore/9.0` and `efcore/10.0` each own this file for their **own branch only** (remove or ignore the other branch columns). Do not aggregate version status on `master` and do not copy another branch's inventory as this branch's status.
- Completion evidence includes at least commit, command, runtime profile (OS, .NET SDK, TFM, EF/provider/connector versions, openGauss version and compatibility mode). Artifacts go under ignored `artifacts/` and are referenced by repository-relative paths. Credentials, full connection strings and User Secret values never appear in the table or evidence.
- An offline pass closes only offline tasks. Live, tooling and release tasks are tracked separately. A capability inherited from EF's base classes is not checked off unless its own provider test passes.
- Map each work item to stable feature IDs from the [Feature Inventory](efcore-opengauss-feature-inventory.md). Feature state (`Implemented`/`Verified`) is recorded in the branch inventory; task checkboxes track delivery work. A feature that needs live evidence cannot be `Verified` before its live row is recorded.

### Current Snapshot

| Item | State |
| --- | --- |
| Documentation | Design, feature inventory, progress, repository guidelines and corrected connector issue findings are written |
| Code and projects | Provider, unit/functional/specification tests, opt-in LiveTests and isolated `PackageConsumer` exist on `efcore/10.0`; EF8/EF9 branches are not started |
| Branches, tags and remotes | Local baseline `master`/`dev` and EF Core 10 branch `efcore/10.0` exist; `efcore/8.0` and `efcore/9.0` are not created yet; no tags or remotes are configured |
| CI and packages | `.github/workflows/ci-cd.yml` is committed but unexecuted; local pack produces `Sharp.OpenGauss.EntityFrameworkCore.10.0.0` nupkg/snupkg; no package is published and no push/tag was performed |
| Verified baseline | EF Core 10 offline with `OpenGaussConnector` 0.2.0: 189 tests passed (unit 163, functional 17, specification smoke/logging/DI 9), pack and isolated package-consumer PG check passed; live provider tests were skipped and are not claimed |
| Current wait / outstanding prerequisites | Live acceptance still requires authorized openGauss 7.0.0 LTS databases in PG/A/B/C/D, cleanup scope and package ID/prefix confirmation; continue provider-side native arrays/`EF.Parameter` and remaining P0 features against `OpenGaussConnector` 0.2.0 |

### Walkthrough Findings Closed in This Baseline (2026-12-21)

| Finding | Resolution in the documents |
| --- | --- |
| Package ID, assembly, provider name and namespaces were scattered and incomplete | Design §3.1 now fixes package ID, assembly, provider name, and the `Microsoft.EntityFrameworkCore` extension namespace versus `OpenGauss.EntityFrameworkCore.*` implementation namespaces |
| No explicit development/branch bootstrap order | Design §4.4.1–4.4.2 and progress §2 define the EF10-first-per-increment, then EF9, then EF8 order and how branches are cut without importing the wrong source |
| Model-building/conventions coverage was implicit | Added MOD-01 (P0) and MOD-02 (P1) to the inventory and MOD-01/MOD-02 tasks; design §5.5.1 states the six P0 model-building families |
| `EnsureCreated`/object creation was merged into existence checks | Split into SCH-01 and SCH-02 with separate acceptance criteria and updated task SCH-01 |
| Migration data operations for `HasData` were missing | Added MIG-06 (P0) and updated task DEF-01/design §5.7 |
| `EF.Functions.Like`, identity-resolution and filtered-include query coverage were missing | Added QRY-11 and broadened QRY-02/QRY-05; progress QRY-02/QRY-03 updated |
| EF9/10 runtime seeding hooks, local `TransactionScope`, TPT/TPC/table splitting and collations had no explicit state | Added P1 features MOD-02, MIG-07, TXN-03; deferred `EF.Functions.Collate`/non-default collations with an explicit boundary |
| Feature summary miscounted `DIAG-01` because its prefix has four letters | Corrected inventory arithmetic to 54 features: 47 P0, 7 P1 |

## 2. Milestones and Gates

| Milestone | Goal | State | Exit criteria |
| --- | --- | --- | --- |
| M0 Design baseline | Lock architecture, scope, feature IDs and verification strategy | [x] Completed (v1.3) | Design, feature inventory and this plan are saved and walked through; DOC-01–03 checked below; D3 updated to unified PG/A/B/C/D support; remaining open questions tracked |
| M1 EF10 engineering and vertical slice | Establish a restorable/packable EF10 project on `efcore/10.0` and complete one minimal CRUD path across mode-aware SQL generation | [ ] In progress (offline slice verified; live CRUD/mode acceptance pending) | BASE-01/02, CFG-01, CON-01, MOD-01 (minimum), mode-aware SQL-01, minimum MAP/UPD slices, TST-01/04 pass on EF10; artifacts/evidence are reproducible on `efcore/10.0` |
| M2 EF9/EF8 vertical slices | Immediately repeat the minimum vertical slice on EF Core 9 and then EF Core 8 | [ ] Not started | `efcore/9.0` and `efcore/8.0` exist from the shared documentation-only base with their own project trees; each builds, packs and runs its minimum CRUD/test slice; no EF10 source is imported |
| M3 All-branch core complete | Implement every P0 feature on all three branches, feature group by feature group | [ ] Not started | All P0 cells are checked on EF8, EF9 and EF10; per-group porting order 10 -> 9 -> 8 followed; version-porting checklist closed; unit/functional/specification/package-consumer tests pass offline; limits reflected in README/design |
| M4 Live-database acceptance | Verify all three branches against openGauss 7.0.0 LTS PG/A/B/C/D databases on a single node | [ ] Not started | TST-03 complete on all three branches and every mode; environment fingerprint, migration/rollback, reverse-engineering, transaction/concurrency/cancellation results recorded per mode; failed items or unavailable mode environments are blocked or explicit boundaries |
| M5 Release readiness | Bring all three branches to publishable state | [ ] Not started | Pre-release review, package verification, dual-OS CI, isolated consumer, README/version matrix/behavior limits complete; tag and publish only after explicit authorization |

### Authoritative Development Sequence

| Step | Work and branch order | Gate to leave the step |
| --- | --- | --- |
| 1 | On `efcore/10.0`: EF Core 10 minimum mode-aware vertical slice (PG/A/B/C/D together in one provider); keep `dev` and `master` reserved for EF Core 11/shared policy | M1 evidence on `efcore/10.0`; no EF Core 10 provider merge to `dev`/`master` |
| 2 | Create `efcore/9.0` from the documentation-only base commit (not from EF10 source); repeat the minimum slice; then create `efcore/8.0` and repeat | M2 evidence on each branch; no cross-branch code or project merges |
| 3 | Feature groups G1–G5, each implemented on EF10 first, then ported to EF9, then EF8 in the same increment | Each group's tasks closed on all three branches before the next group starts, unless a recorded risk decision allows overlap |
| 4 | P1 features (each independently tested on the branches where it applies) | P0 baseline stable; P1 either `Verified` or explicitly deferred with a documented boundary |
| 5 | Live matrix per branch, then release checklist/tag/publish after authorization | M4/M5 evidence; never copy live results across branches |

Feature groups for step 3:

| Group | Features and primary tasks |
| --- | --- |
| G1 Model, types and SQL foundation | MOD-01, MAP-01–05, SQL-01–02, completing CFG-01 and CON-01 |
| G2 Query pipeline and raw SQL | QRY-01–08, QRY-10–11 (with QRY-09 in G3) |
| G3 Writes, concurrency, transactions and retries | QRY-09, UPD-01–03, TXN-01–02 |
| G4 Schema, migrations and seed data | SCH-01–02, MIG-01–03, MIG-06 |
| G5 Design-time, diagnostics and documents | DES-01–02, DIAG-01, PKG-01–06/08, REL-01 |

**Not the chosen order:** finishing all EF Core 10 features first and only then starting a big-bang port to 9 and 8. EF Core 10 is the first implementation of each increment because it is the current API line and usually needs fewer legacy workarounds; EF9 and EF8 follow immediately so their API differences are discovered while the design is still small. EF Core 10 feature work must not be merged into EF9/8 branches.

## 3. Work Breakdown and Status

Priority: `P0` is required for the first stable release; `P1` becomes a commitment after tests and documentation exist; `P2` items are explicitly deferred and are not active checkboxes in this plan.

### 3.0 Shared Documentation and Review (completed; not branch-specific)

| Task | State | Deliverable and evidence |
| --- | --- | --- |
| DOC-01 (Done) | [x] | Reference research completed (2026-12-21): `efcore.oceanbase` layout/branches/CI; `OpenGaussConnector` public API and verified boundary; public `efcore.opengauss` availability check. Evidence: design §2.1 and §8 |
| DOC-02 (Done) | [x] | Architecture, package/namespace identity, branch policy and 54-item feature inventory written. Evidence: [design](efcore-opengauss-design.md) and [feature inventory](efcore-opengauss-feature-inventory.md) |
| DOC-03 (Done) | [x] | Development order, milestone gates, task-to-feature mapping, branch checklists and checkbox maintenance rules written and cross-checked on 2026-12-21; 47 P0 + 7 P1 rows reconciled; local links/table shapes validated. Evidence: this document, feature inventory and walkthrough notes |

### 3.1 Engineering and Configuration

| Task | Feature IDs | Work item and deliverable | Design § | EF8 | EF9 | EF10 | Done when (evidence) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| BASE-01 (P0) | — | Root metadata: `.gitignore` (VS/.NET template plus custom rules), `.gitattributes`, `Directory.Build.props`, `Directory.Packages.props` | 4.2–4.3 | [ ] | [ ] | [x] | Ignored files/build outputs stay untracked; central package management works; TFM/LangVersion/version match the branch matrix; `git check-ignore` and restore succeed |
| BASE-02 (P0) | PKG-01 | Provider project, `OpenGauss.EntityFrameworkCore.slnx`, in-solution test projects and `README.md` skeleton | 4.1–4.2 | [ ] | [ ] | [x] | `dotnet build <slnx> -c Release` has 0 warnings and 0 errors; package metadata targets this branch; `LiveTests`/consumer executables are outside the default solution |
| CFG-01 (P0) | CFG-01, CFG-02, CFG-03 | Public identity/namespaces and `UseOpenGauss` string/connection/callback plus generic/non-generic overloads; `OpenGaussDbContextOptionsBuilder` including `CommandTimeout`, retry, history/assembly and query-splitting options; options extension; service registration; `OpenGaussDatabaseFacadeExtensions` (`Microsoft.EntityFrameworkCore` namespace); input validation | 3.1, 5.3–5.4 | [ ] | [ ] | [x] | Configuration tests pass; extension methods require only the normal `using Microsoft.EntityFrameworkCore;`; a real EF service graph resolves provider name `OpenGauss.EntityFrameworkCore` and `Database.IsOpenGauss()`; command timeout propagates to commands; repeated configuration, blank strings and wrong connection types are asserted |
| CON-01 (P0) | CON-01, CON-02, CON-03 | Connection creation/ownership/open/close/cancellation; unified PG/A/B/C/D mode validation and mismatch rejection; reject `Multiplexing=true`; release resources on failure | 5.3 | [ ] | [ ] | [ ] | Tests cover provider-created versus caller-supplied ownership, all-mode acceptance, mismatch/unknown rejection, open/cancel cleanup, no connection-string rewrite and preserved caller settings; live matrix proves success in every mode and rejection of mismatches |
| CI-01 (P0) | PKG-05 | Branch-parameterized `ci-cd.yml`: push/PR matrix, Release tests, pack, package-shape check, tag version and branch-ancestor validation; `workflow_dispatch` for `dev` | 4.4–4.5 | [ ] | [ ] | [ ] | Non-tag Windows/Linux runs pass; invalid version or wrong-branch tag is rejected (can be simulated offline); `dev` push does not trigger while `workflow_dispatch` works; EF8/9/10 branch verification uses the matching target/assets |
| CI-02 (P0) | PKG-04 | Isolated `PackageConsumer` project and `Verify-Package.ps1`: local feed plus public NuGet only; verify TFM/assembly/dependency ranges/README/symbols | 4.5, 7 | [ ] | [ ] | [ ] | After packing, isolated-feed restore succeeds; consumer runs minimal CRUD/migration flow; missing/extra target assets or wrong dependency ranges fail verification |

### 3.2 Provider Capabilities

| Task | Feature IDs | Work item and deliverable | Design § | EF8 | EF9 | EF10 | Done when (evidence) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| MOD-01 (P0) | MOD-01 | Relational model-building baseline: tables/columns, keys, relationships and delete behaviors, indexes, six P0 model families (one-to-many, many-to-one, one-to-one, many-to-many, TPH inheritance, owned types) and necessary provider conventions/validation | 5.5.1 | [ ] | [ ] | [ ] | Specification-style model-building tests for all six families plus generated DDL and representative CRUD/query tests; unsupported or invalid mappings fail with standard EF validation errors |
| MOD-02 (P1) | MOD-02 | Advanced mapping shapes: TPT/TPC inheritance, table splitting, complex types and other non-default mappings | 5.5.1 | [ ] | [ ] | [ ] | Only checked when each shape has model-building, DDL, query and CRUD tests; unsupported shapes fail validation/translation explicitly, without being claimed as verified |
| MAP-01 (P0) | MAP-01, MAP-02, MAP-03 | Scalar type mappings and openGauss DDL type names for booleans, integer family, decimal, floating point, strings, binary, Guid, temporal types and TimeSpan across PG/A/B/C/D | 5.5 | [ ] | [ ] | [ ] | Each mapping has per-mode parameter-type, DDL and read assertions; `ulong`, `DateTime.Kind`, max/fixed length, decimal precision/scale, A-mode empty-string behavior and boundary cases have positive and negative tests |
| MAP-02 (P0) | MAP-04, MAP-05 | Parameter binding, typed NULL, reader materialization, nullable values, defaults/literals, `HasConversion`, explicit `HasColumnType` parsing and unknown-type rejection | 5.5 | [ ] | [ ] | [ ] | Nullable parameters, NULL comparisons, defaults, converter round-trips and unknown-type failure have tests; no reliance on server-side untyped NULL; no connector `Internal` API use |
| SQL-01 (P0) | SQL-01, SQL-02 | Mode-aware SQL generation helper: B backticks and PG/A/C/D double quotes, schema qualification/search_path default, parameter naming, literal and LIKE escaping | 5.6 | [ ] | [ ] | [ ] | Per-mode SQL assertions include embedded quotes/backticks, explicit/no schema, `%`/`_`/escape characters and parameter-name text in literals/comments/casts; connector placeholder compatibility including B-mode `?` handling is tested |
| QRY-01 (P0) | QRY-01, QRY-04, QRY-10 | Query SQL generator and baseline translation: projection, filtering, ordering, `Distinct`, `Skip`/`Take`, offset-only/empty pages, key lookup, query tags, boolean/arithmetic/nullable `CASE`/`COALESCE` | 5.6 | [ ] | [ ] | [ ] | SQL and result semantics have tests; empty pages, negative/out-of-range paging per EF semantics; `Find`/`FindAsync` and `TagWith` SQL comments; parameterized paging and nullable logic; unsupported forms throw standard translation errors |
| QRY-02 (P0) | QRY-02, QRY-03 | Joins (inner/left/cross), correlated subqueries, `Any`/`All`, aggregates/grouping, set operations, Include/ThenInclude (including filtered Include), `AsNoTracking`, `AsNoTrackingWithIdentityResolution`, query-splitting behavior | 5.6 | [ ] | [ ] | [ ] | Each expression family has SQL and functional evidence; grouped aggregates, empty aggregates, correlated subqueries and set operations covered; filtered Include and identity-resolution tests pass; unverified multi-level graph shapes are not claimed |
| QRY-03 (P0) | QRY-05, QRY-06, QRY-10, QRY-11 | String, math and temporal base translators: Length, case, trim family, Contains/StartsWith/EndsWith, Substring, Replace, Concat, IndexOf, `EF.Functions.Like` with `ESCAPE`; Round/truncation; date/time members and basic add/subtract | 5.6 | [ ] | [ ] | [ ] | Constants, parameters, nullable columns, NULL propagation, wildcard escaping, case sensitivity, empty strings, range/leap-year/month-end boundaries tested; `EF.Functions.Like` null/escape tests; culture-dependent, unsupported overloads or `EF.Functions.Collate` throw translation errors |
| QRY-04 (P0) | QRY-07, QRY-08 | Primitive collection `Contains` and parameter-mode adaptation; basic `FromSql`/`SqlQuery`/`ExecuteSql` raw SQL | 5.6, 6 | [ ] | [ ] | [ ] | EF8/9 tests use only their real collection APIs; EF10 covers default multi-scalar parameters plus `ParameterTranslationMode`, `EF.Constant`, `EF.Parameter`, `EF.MultipleParameters`; empty/null/duplicate collections and raw SQL parameterization/mapping asserted |
| QRY-05 (P0) | QRY-09 | `ExecuteUpdate`/`ExecuteDelete` single-table set-based DML adapted to each branch's setter API | 5.6, 6 | [ ] | [ ] | [ ] | Branch-appropriate setter shape compiles and passes functional tests; SQL assertions, null/concurrency predicates and unsupported-shape errors; EF10 lambda setters and older expression-tree setters are never shared as source |
| UPD-01 (P0) | UPD-01 | INSERT/defaults/database-generated keys/`RETURNING` readback across PG/A/B/C/D; `serial`/`bigserial` keys; EF client-side value generators (Guid); one-row modification command batch (`MaxBatchSize=1`) | 5.6, D5–D6 | [ ] | [ ] | [ ] | Per-mode explicit/default keys, defaults, client-generated Guid keys, non-integer database keys, multiple inserted entities and rollback tested; generated keys read on the same connection; no dependency on `ReWriteBatchedInserts` |
| UPD-02 (P0) | UPD-02 | UPDATE/DELETE with original values in WHERE, concurrency tokens, row-count/`RETURNING` conflict detection, `DbUpdateConcurrencyException` | 5.6 | [ ] | [ ] | [ ] | Hit/miss/nullable-token tests and SQL assertions; exception type and entries follow EF; zero affected rows never report success |
| UPD-03 (P0) | UPD-03 | `SaveChanges` graph orchestration, dependency order, relationship-fixup writes, failure rollback and inner-exception preservation, batch executor | 5.6, D6 | [ ] | [ ] | [ ] | Parent/child, many-to-many and orphan-delete functional tests; constraint violations become `DbUpdateException` containing the connector exception; a mid-save failure rolls back the EF-managed transaction |
| TXN-01 (P0) | TXN-01 | Explicit/implicit transactions, `UseTransaction`, savepoint create/rollback/release, isolation-level pass-through, cancellation/failure connection reuse | 5.6 | [ ] | [ ] | [ ] | Commit/rollback, nested savepoints, rollback to savepoint then continue, cancellation cleanup tested; only live-proven isolation levels are claimed; ownership and transaction release asserted |
| TXN-02 (P0) | TXN-02 | `EnableRetryOnFailure`, `OpenGaussRetryingExecutionStrategy`, SQLSTATE/connection transient classification, non-retryable list | 5.6 | [ ] | [ ] | [ ] | Retryable errors rerun per strategy; non-retryable, canceled and unknown-commit outcomes do not rerun; additional SQLSTATE format validated; migrations/`EnsureCreated` never auto-retried; default code list backed by driver/server evidence |
| SCH-01 (P0) | SCH-01, SCH-02 | Relational database creator: `CanConnect`, existence, `EnsureDeleted` destructive semantics, `EnsureCreated` and creation script for tables/keys/indexes/sequences | 5.7 | [ ] | [ ] | [ ] | Offline SQL/flow tests cover `EnsureCreated` script objects and creation flow; live tests on a dedicated database distinguish missing object/authentication/network failures, create supported objects once and are idempotent; destructive `EnsureDeleted` semantics documented in README |
| DEF-01 (P0) | MIG-01, MIG-02, MIG-06 | Migrations SQL generator and history/apply across PG/A/B/C/D: tables, columns, constraints, indexes/renames/options, sequences, comments, raw SQL, authorized schema drop, history table, applied-migration queries and migrator behavior; `HasData` migration operations `InsertData`/`UpdateData`/`DeleteData` | 5.7, 6 | [ ] | [ ] | [ ] | Every committed migration operation has per-mode SQL assertions and one live upgrade/rollback cycle; seed insert/update/delete migration diffs round-trip live; version-specific generator overloads implemented per branch; unsupported operations fail or are recorded boundaries |
| DEF-02 (P0) | MIG-03 | Migration lock and concurrency: EF9/10 `IMigrationsDatabaseLock` via transaction-scoped history-table lock; EF8 serialization contract and documentation | 5.7, 6 | [ ] | [ ] | [ ] | History-table DDL/query assertions; live concurrent migration mutual exclusion and release on commit/rollback/error verified for EF9/10; EF8 absence of lock API documented and covered by a boundary test |
| DEF-03 (P1) | MIG-04, MIG-05 | Standalone sequences/value generation/HiLo, idempotent scripts and sequence-backed keys | 5.7, 5.10 | [ ] | [ ] | [ ] | Only checked when implemented: sequence DDL with schema/start/step, idempotent script on fresh and already-migrated databases, sequence key allocation and rollback have tests |
| DEF-04 (P0) | DES-01, DES-02 | Design-time services, provider configuration code generator, database model factory, basic `dotnet ef dbcontext scaffold` loop across PG/A/B/C/D | 5.8 | [ ] | [ ] | [ ] | Public `GetSchema`/read-only catalog path tested; per-mode scaffold produces a compilable model configured with `UseOpenGauss` and the mode; serial/nextval identity restored; unsupported types reported through `IOperationReporter` |
| DEF-05 (P1) | DES-03 | Compiled models: `dbcontext optimize` generation, compile, runtime load and query on each branch | 5.8, 6 | [ ] | [ ] | [ ] | Each branch independently generates, compiles and runs a compiled model; provider annotations/value generation/type mappings are self-contained; no dependency on design-time reflection |
| DEF-06 (P1) | MIG-07 | Runtime seeding hooks `UseSeeding`/`UseAsyncSeeding` and EF9+ initialization behavior | 5.7, 6 | — | [ ] | [ ] | EF9/EF10 tests prove seeding runs on the expected initialization path and async cancellation/errors propagate; EF8 is documented as not applicable |
| DIAG-01 (P0) | DIAG-01 | Logging/sensitive-data defaults, error wrapping/inner preservation, cancellation propagation, interceptors/concurrency events, `DbUpdateException.Entries` | 5.9 | [ ] | [ ] | [ ] | Unit/SQL tests assert default logs contain no parameter values or connection strings; sensitive-data logging follows EF; exception chain and cancellation type tested; connector global logging/TLS/pool state untouched |
| TXN-03 (P1) | TXN-03 | Local ambient transaction enlistment (`TransactionScope`) through the connector; distributed promotion remains unsupported | 5.6 | [ ] | [ ] | [ ] | Only checked when a live test proves local `TransactionScope` commit/rollback and EF save/query behavior; distributed promotion is rejected or documented as unsupported |

### 3.3 Testing, Documentation and Delivery

| Task | Feature IDs | Work item and deliverable | Design § | EF8 | EF9 | EF10 | Done when (evidence) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| TST-01 (P0) | PKG-02 | Offline unit/functional tests: SQL assertions, options/types/services, CRUD/query/transaction orchestration without a real database | 7 | [ ] | [ ] | [ ] | Default solution passes; critical branches and error paths have minimal assertions; offline fixtures never fake real connections or credentials |
| TST-02 (P0) | PKG-03 | Official `Relational.Specification.Tests` matching the branch version: selected model-building/query families and provider fixtures parameterized across modes | 6–7 | [ ] | [ ] | [ ] | Selected/skipped tests recorded per branch and mode; offline families pass in default CI; store-backed families count only in live acceptance |
| TST-03 (P0) | PKG-06 | `LiveTests`: openGauss 7.0.0 LTS PG/A/B/C/D matrix for types, queries, concurrency, transactions/savepoints, migrations, reverse engineering and retries | 7, M4 | [ ] | [ ] | [ ] | Explicit opt-in; per-mode environment fingerprint, commands, pass/fail/skip counts and artifacts recorded; only authorized objects touched and cleaned; every live-dependent P0 feature has evidence or a documented unverified boundary |
| TST-04 (P0) | PKG-04 | `PackageConsumer` execution: packed provider plus public `OpenGaussConnector` only; minimal CRUD/transaction/migration run | 4.5, 7 | [ ] | [ ] | [ ] | Non-tag runs can restore/build and validate package shape; tag runs execute the consumer successfully; no project-reference leak |
| TST-05 (P1) | PKG-07 | `ToolingConsumer`: `dotnet ef migrations add/script/database update` and `dbcontext scaffold` executed from packed provider | 4.5, 5.7–5.8 | [ ] | [ ] | [ ] | Each branch runs an isolated new-database/upgrade/rollback/scaffold flow with its own package; if deferred, README states the boundary and reopening condition |
| REL-01 (P0) | PKG-08 | Branch README/package guide, version support matrix, feature/gap/acceptance inventories, limitations and examples | 4, 8 | [ ] | [ ] | [ ] | Install, version/TFM, unified mode configuration and per-mode verification status, connector range, breaking APIs, supported/unsupported items match actual tests; no credentials or machine-specific absolute paths; links valid |
| REL-02 (P0) | PKG-05, PKG-09 | Pre-release review: branch gates, package audit, license/README/symbols, tag and branch-ancestor validation | 4.4–4.5, M5 | [ ] | [ ] | [ ] | Each branch records its release checklist; do not create release tags, push or publish before explicit authorization; authorization is followed by repository CI evidence |

### 3.4 Branch Porting Checklist

Each version branch executes these checks independently. They complement, not replace, the work and test tasks above.

| Check | EF8 | EF9 | EF10 | Rule |
| --- | --- | --- | --- | --- |
| `Directory.Build.props`, package versions, TFM and LangVersion are correct; only the matching EF major is referenced | [ ] | [ ] | [x] | EF8 `net8.0`/C# 12; EF9 `net9.0`/C# 13; EF10 `net10.0`/latest; EF range ends at 9.0/10.0/11.0 exclusive |
| Options and DI registration compile on the target branch; service graph and option-replacement tests pass | [ ] | [ ] | [x] | Do not copy `ApplyServices` signatures blindly between branches |
| Query pipeline and `QuerySqlGenerator` cover target-version internal/semi-public API changes | [ ] | [ ] | [x] | Check `Visit*`, parameter and predicate handling per branch; no reflection workarounds |
| Collection parameters and `ExecuteUpdate`/`ExecuteDelete` setters use target-version APIs and are tested | [ ] | [ ] | [ ] | Multiple scalar-parameter mode and normal lambda setters are EF10-only; never fake EF10 APIs on EF8 |
| `MigrationsSqlGenerator` covers target-version overloads and parameter types | [ ] | [ ] | [ ] | EF9 signature changes and EF10 idempotent/generated-column behaviors are not copy-paste compatible |
| Migration locking matches the target-version interface | [ ] | [ ] | [ ] | EF8 has no lock interface: document plus serialization; EF9/10 implement and verify live |
| Specification Tests package matches the target EF major and passes | [ ] | [ ] | [x] | Each branch pins its own selected patch version |
| `PackageConsumer`/`Verify-Package.ps1` TFM, package ID, dependency ranges and expectations match the branch | [ ] | [ ] | [x] | Verify script must not hardcode `net10.0`; parameterize it or keep a branch-local copy |
| `LiveTests` pass independently on the target branch/runtime | [ ] | [ ] | [ ] | Never reuse another branch's live pass; record TFM and server environment |
| Feature groups were ported in the recorded 10 -> 9 -> 8 order to this branch without merging another version's source; each increment has its own commit/tests | [ ] | [ ] | [ ] | EF10 is the reference implementation, EF9/8 adapt version-local APIs; a missing port leaves the next group blocked |

### 3.5 Raw Evidence and Command Template

> The offline commands below were re-executed on 2026-12-22 on Windows with .NET SDK 10.0.403, EF Core 10.0.0 and published OpenGaussConnector 0.2.0; logs are under ignored `artifacts/evidence/`. Live and Linux CI commands have not run yet. `dev` is reserved for EF Core 11 and excluded from push CI; run the local Release gate on `efcore/10.0` before committing or recording evidence.

#### Executed offline evidence (2026-12-22, `efcore/10.0`)

| Purpose | Exact command (repository root) | Result and artifact |
| --- | --- | --- |
| Default offline validation | `dotnet test OpenGauss.EntityFrameworkCore.slnx -c Release --nologo -v:minimal -m:1 -nr:false` | 189 passed, 0 failed, 0 skipped: unit 163, functional 17, specification smoke/logging/DI 9. Log: `artifacts/evidence/offline-solution-test.log` |
| Pack | `dotnet pack src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release -o artifacts/release --nologo -v:minimal` | `Sharp.OpenGauss.EntityFrameworkCore.10.0.0.nupkg` 54971 bytes and `.snupkg` 24291 bytes (symbols); log `artifacts/evidence/pack.log` |
| Package-shape verification and isolated consumer | `./tests/OpenGauss.EntityFrameworkCore.PackageConsumer/Verify-Package.ps1 -PackagePath artifacts/release/Sharp.OpenGauss.EntityFrameworkCore.10.0.0.nupkg -RunConsumer` | `PACKAGE_SHAPE_OK id=Sharp.OpenGauss.EntityFrameworkCore version=10.0.0 assets=lib/net10.0`; isolated feed restore; script runs the consumer for PG/A/B/C/D and each prints `PACKAGE_CONSUMER_OK mode=<mode> provider=OpenGauss.EntityFrameworkCore tables=1 sqlLength=132 live=offline`. Logs: `artifacts/evidence/package-verify.log`, `artifacts/evidence/package-consumer-modes.log` |
| Live opt-in guard | `dotnet run --project tests/OpenGauss.EntityFrameworkCore.LiveTests/OpenGauss.EntityFrameworkCore.LiveTests.csproj -c Release` | `LIVE_TESTS_SKIPPED` because `OPENGAUSS_RUN_LIVE_TESTS` is unset; no live database was contacted. Log: `artifacts/evidence/live-skipped.log` |

The specification project verifies the EF Core 10.0.0 specification package asset, provider model smoke, the official `LoggingTestBase` scenarios (default options, no-tracking, sensitive data logging, and invalid include path errors), and the official `EntityFrameworkServiceCollectionExtensionsTestBase` service registration/idempotence/lifetime checks; additional official specification families and store-backed families remain pending. `dotnet test` was not run on Linux; the workflow is committed but unexecuted. Package consumer live SQL/CRUD mode remains untested without an authorized database.

Normal and idempotent SQL script generation paths are covered offline through `IMigrator.GenerateScript` against an in-assembly test migration; CLI/bundle tooling and live application remain pending.

Compiled-model generation is covered offline through the design-time compiled-model generator: generated source is compiled with Roslyn, loaded, and queried through the provider runtime model, including provider annotations and serial value-generation metadata.

Offline model/DDL/query coverage was also added for TPT/TPC inheritance hierarchies, table splitting, and complex properties across all five modes; CRUD/live coverage remains pending for the P1 advanced-mapping feature.

Reverse-engineering catalog parsing is covered offline with a fake catalog connection: tables/views, schema and table filters, serial/identity/default metadata, supported arrays, primary/unique/foreign keys, filtered unique descending indexes, sequences, and reporter warnings for unsupported columns, constraints, and expression indexes. Live scaffold/compile round-trips remain pending for DES-02.

| Purpose | Target command/entry point | Evidence required |
| --- | --- | --- |
| Default offline validation | `dotnet test OpenGauss.EntityFrameworkCore.slnx -c Release -m:1 -nr:false` | Pass/fail/skip summary; no live dependency; logs contain no credentials |
| Pack | `dotnet pack src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release -o artifacts/release ...` | Package ID, version, TFM asset, dependency ranges, README/symbol checks |
| Package-shape validation | Branch `tests/OpenGauss.EntityFrameworkCore.PackageConsumer/Verify-Package.ps1` (exact parameters when the script exists) | Exit code and package manifest; negative probes can fail as expected |
| Isolated consumer run | With a clean `.nuget` cache and local feed: `dotnet run --project tests/OpenGauss.EntityFrameworkCore.PackageConsumer -c Release` | Runtime output, dependency graph without project references, result summary |
| Live validation | External `OPENGAUSS_RUN_LIVE_TESTS=1` and mode-specific database variables, then filtered `LiveTests` execution per PG/A/B/C/D | Environment fingerprint (OS/runtime/EF/provider/connector/openGauss/mode/TLS) per mode, authorized cleanup result, pass/fail/skip counts, redacted log artifact path |
| Tooling validation (P1) | In an isolated directory run `dotnet ef migrations add/script/database update` and `dotnet ef dbcontext scaffold`, then compile/run generated code | CLI/package versions, generated files, success/failure output, cleanup record |

**Live acceptance record template** (one row per real execution; leave blank rather than filling `Passed` without evidence):

| Date | Branch/commit | Provider/connector/EF | Runtime/TFM/OS | openGauss version/mode/deployment | Scope (query/write/migration/etc.) | Result (pass/fail/skip) | Artifact path | Notes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| — | — | — | — | — | — | — | — | No provider live execution yet |

## 4. Blockers, Risks and Open Questions

| ID | Item | State | Impact | Next step / owner |
| --- | --- | --- | --- | --- |
| Q1 | Confirm package ID `Sharp.OpenGauss.EntityFrameworkCore`, assembly/provider name `OpenGauss.EntityFrameworkCore`, `UseOpenGauss` in `Microsoft.EntityFrameworkCore`, `OpenGaussDbContextOptionsBuilder` in `OpenGauss.EntityFrameworkCore.Infrastructure`, and design-time namespace `OpenGauss.EntityFrameworkCore.Design` | Open | Affects public API and first publish; renaming later is costly | Review design §3.1/D4; repository maintainer confirms; re-check NuGet ID before publishing |
| Q2 | Confirm whether a non-public internal `cocosip/efcore.opengauss` baseline with established names/namespaces exists | Open | An existing baseline may dictate naming/modules/compatibility conventions | User provides repository/specification or confirms this design is authoritative |
| Q3 | Compatibility mode scope | Closed (2026-12-21): user confirmed all openGauss compatibility modes must be adapted together in one provider, not developed separately per mode | D3 updated; mode-aware SQL/type/DDL and tests are P0 across PG/A/B/C/D | No separate mode branch/project; live environments for every mode still tracked in Q4 |
| Q4 | Provide authorized openGauss 7.0.0 LTS test databases for PG, A, B, C and D, cleanup scope and secret injection | Open (blocks M4; M1 can proceed offline) | Without it, DDL transactions, savepoints, migration locks, identity/catalog and mode-specific behavior cannot be closed | User/operations provides environments and cleanup authorization per mode; start with read-only connection probes; never print secrets |
| Q5 | Connector NuGet baseline: public feed has `0.1.0` and `0.2.0`; local docs/reference repo still mention `0.5.0` | `0.2.0` adopted on `efcore/10.0` as the exact pin `[0.2.0]`; later connector versions remain a separate upgrade | Restore/API availability and upgrade path | Keep exact `[0.2.0]` on this branch; adopt any newer connector only through an explicit branch upgrade and retest |
| Q6 | Migration lock, transactional DDL rollback, isolation levels, `RETURNING` and batch semantics on openGauss are not yet verified in provider scenarios | To verify (R6) | Cannot claim support before evidence; may need alternative SQL | DEF-02/TXN-01/UPD-01/02 add failing tests and live evidence; update design/inventory with results |
| Q7 | EF8/EF9 upstream support ended 2026-11-10 and older test/tooling packages remain in maintenance | Known constraint (R9) | Security patches and tooling availability | Each branch pins verified patch versions and records them; rerun its gate on upgrades |
| Q8 | Dual-OS CI, NuGet Trusted Publishing, repository and package ID configuration are not established | Not started (BASE/CI/REL tasks) | Affects M5 release but not offline development | CI-01/CI-02; maintainer configures OIDC before release; explicit authorization is required before any push, tag or publish |
| Q9 | Connector ADO.NET findings from the initial review, corrected by the connector session's source/live review | Corrected: CONN-ISSUE-01..04/06/07 were real defects/gaps and are fixed in published `OpenGaussConnector` 0.2.0; CONN-ISSUE-05/08 were inaccurate as connector blockers (public resolver-factory API exists; arrays were already supported) | `OpenGaussConnector` 0.2.0 is published and adopted by this branch; offline tests/pack/consumer pass against 0.2.0. Provider-side simple primitive array columns and `EF.Parameter(array)` now map/generate DDL and translate through `unnest(...)` with explicit `T[]` `DataTypeName` metadata across all five modes, including store-type-only mapping lookup used by reverse engineering; live array semantics, nested arrays and remaining P0 acceptance are still pending | See [opengauss-connector-issues.md](opengauss-connector-issues.md); continue provider implementation and run live matrix when authorized environments are available |

P2/deferred capabilities (openGauss 6.0.6, modes outside Connector's `PG/A/B/C/D` enum, native arrays/JSON/object types/spatial types, `COPY`, `DbDataSource` overloads, multi-row SQL batching, stored-procedure mapping, precompiled queries/AOT, distributed transactions, catalog/reflection bypasses) are not active tasks. Compatibility modes PG/A/B/C/D are active P0 scope and must be adapted together in the same provider. If requirements change, modify design §1.3 and the inventory deferred table first, then add new task and feature IDs.

## 5. Change Log

| Date | Change | Impact |
| --- | --- | --- |
| 2026-12-21 | Initial design baseline; established three-branch work breakdown, milestones, evidence template, risk tracking and feature ID traceability | No provider code; every implementation, test, live and release checkbox remains unchecked |
| 2026-12-21 | v1.1 walkthrough: fixed public namespace/identity table; defined EF10-first-per-increment 10 -> 9 -> 8 order and branch bootstrap; added MOD-01/02, SCH-02, MIG-06/07, QRY-11, TXN-03; corrected feature totals to 54 (47 P0, 7 P1) | Pending implementation; M0 documentation baseline complete, M1–M5 not started |
| 2026-12-21 | v1.2 progress tracking: added explicit milestone checkboxes and DOC-01–03, all checked; made in-place checkbox/evidence update the only way to mark work complete and restricted the Change Log to baseline/scope revisions | M0 `[x]`; M1–M5 and every implementation/test/release task remain `[ ]` |
| 2026-12-21 | v1.3 scope revision from user: all openGauss compatibility modes PG/A/B/C/D are in scope together in one provider per EF branch; mode is a first-class provider option/validation and SQL generation (including B backtick quoting) is mode-aware. MIG-03 lock semantics corrected to EF's transaction-scoped connection lifecycle | Design/inventory/progress updated; no task checkbox marked complete until code/tests/evidence exist |
