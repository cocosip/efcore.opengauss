# efcore.opengauss Feature Inventory

| Item | Value |
| --- | --- |
| Status | Release version `8.0.0`: EF Core 8 vertical slice implemented and live-verified on `efcore/8.0`/`net8.0` against openGauss 7.0.0 LTS and published `OpenGaussConnector` 0.2.2 in PG/A/B/C/D; offline, live provider/query-spec, packed consumer, CLI/scaffold, samples, release walkthrough and Windows/Linux CI run `51505859355` pass; release-ready, tag consumer/publication pending; EF9/10 have separate branch evidence |
| Date | 2026-12-24 |
| Design | [efcore.opengauss Design Document](efcore-opengauss-design.md) |
| Progress | [efcore.opengauss Development Progress](efcore-opengauss-development-progress.md) |

> **How to read the states:** `Verified` means implementation plus applicable offline/live
> evidence is recorded. `Implemented` means code and local tests exist but a required
> release/CI gate is still missing. `Not started` is an explicit remaining task. `Deferred`
> capabilities are not counted as features and are not support claims. Skipped tests never
> count as passes.

## 1. Status Summary

| State | Count | Meaning |
| --- | --- | --- |
| Total features | 69 (48 P0, 21 P1) | CFG 4, CON 3, MOD 2, MAP 12, SQL 2, QRY 13, UPD 6, TXN 3, SCH 3, MIG 7, DES 4, DIAG 1, PKG 9 |
| Verified | 66 of 69 | All features except PKG-04, PKG-09 and MIG-07 |
| Implemented (awaiting tag-run consumer) | 1 of 69 | PKG-04 |
| Not applicable on EF8 | 1 of 69 | MIG-07 (`UseSeeding`/`UseAsyncSeeding` are EF9+ APIs) |
| Not started | 1 of 69 | PKG-09 release execution (tag/publish authorization) |
| Deferred (not counted above) | 6 capability groups | Explicitly out of the current scope; see section 4 |

### Evidence profiles (EF8, 2026-12-24 final run)

| Code | Evidence |
| --- | --- |
| OFFLINE | Default solution on Windows/.NET SDK 10.0.403, `net8.0`, EF Core 8.0.0: 245 passed / 0 failed / 0 skipped (unit 219, functional 17, specification 9); `artifacts/evidence/ef8-offline-solution-final.log` |
| LIVE | Provider live matrix on openGauss 7.0.0 build 2397a86f, Connector 0.2.2, EF 8.0.0.0, runtime 8.0.33, server 9.2.4: PG 199 passed / 0 failed / 1 skipped (create+delete fixtures pass; restricted-permission fixture skipped); A/B/C/D each 192 / 0 / 2; `artifacts/evidence/ef8-live-{pg,a,b,c,d}.log` |
| QUERY | Official EF8 query/store-backed suite on EF Core 8.0.0 packages: 179 passed / 10 skipped / 0 failed per mode on final code (189 total; EF8 NuGet omits EF9 AdHoc bases); skips are five upstream/package ConditionalFact skips and five documented provider-boundary overrides (`artifacts/evidence/ef8-queryspec-{pg,a,b,c,d}.log`) |
| PACKAGE | Release version `8.0.0`; walkthrough build `Sharp.OpenGauss.EntityFrameworkCore.8.0.0.nupkg` 91456 bytes (snupkg 32594), `lib/net8.0`, EF Core `[8.0.0,9.0.0)`, Connector `[0.2.2]`; shape + isolated offline consumer 5/5 modes; earlier live isolated consumer `PACKAGE_CONSUMER_OK ... live=live-crud-transaction-migration-ok` in PG/A/B/C/D; `walkthrough-ef8-pack.log`, `walkthrough-ef8-package-verify.log`, `ef8-package-consumer-live-{pg,a,b,c,d}.log` |
| CLI | Isolated `dotnet-ef` 8.0.34 with packed `Sharp.OpenGauss.EntityFrameworkCore 8.0.0`: `migrations add`, `database update`, `dbcontext scaffold` (schema `gaussdb`) then build 0 errors, and rollback to 0 in PG/A/B/C/D; offline generate-only also passes; `artifacts/evidence/ef8-cli-*.log`, `artifacts/tooling-consumer-ef8/Scaffold*` |
| LIVE(SAMPLES) | Migration validation sample live PASS all modes (apply, insert, upgrade, rollback, reapply, rollback to zero, cleanup); feature probe live 60 passed / 0 failed (12 scenarios × 5 modes); `ef8-sample-migrations-live.log`, `ef8-sample-probe-live.log` |
| OFFLINE(CLI/SAMPLES) | `dotnet-ef` 8.0.34 generate-only PASS PG/A/B/C/D; probe dry-run 60 passed / 0 failed; `ef8-sample-migrations-generate-only.log`, `ef8-sample-probe-dryrun.log` |
| CI | Remote GitHub Actions run `51505859355` on push `efcore/8.0` @ `e0febfc` with the `efcore.oceanbase`-aligned workflow: `verify` on `windows-latest` and `ubuntu-latest` both success (.NET 10/9/8 SDKs, Release default solution, pack and package-shape validation); tag-only consumer and `publish` skipped because the run is not a tag; `artifacts/evidence/ci-github-run-51505859355.log` |
| RELEASE WALKTHROUGH | Clean clone at `7aade57` with `NuGetAuditMode=all`, 2026-12-24: offline **245 passed / 0 failed / 0 skipped**; pack/isolated offline consumer 5/5 modes; base live provider matrix **192 passed / 0 failed / 2 skipped per mode**; QuerySpec **179 / 10 / 0 per mode**; samples dry-run and live **60 / 0**; migration sample PASS generate-only and live all modes; temp `efwalk_ef8_*` databases dropped; `artifacts/evidence/walkthrough-ef8-*.log` |

## 2. First-Release and Post-Release Features

| ID | Feature and contract | Priority | Applies to | Acceptance criteria | Status / evidence |
| --- | --- | --- | --- | --- | --- |
| CFG-01 | `UseOpenGauss` configuration: string, `DbConnection`, generic/non-generic builder overloads and optional `OpenGaussDbContextOptionsBuilder` callback; preserves unrelated EF extensions | P0 | 8, 9, 10 | Tests cover every overload, repeated configuration, preserved unrelated extension and null/whitespace/invalid-connection rejection | Verified — OFFLINE, LIVE |
| CFG-02 | Provider options: `CompatibilityMode`, `CommandTimeout`, retry, migrations assembly/history table, query splitting and relational nulls; never rewrites Connector settings | P0 | 8, 9, 10 | Option copy/hash/timeout/retry/migrations/splitting tests; no caller connection-string/Connector option mutation | Verified — OFFLINE, LIVE |
| CFG-03 | Provider identity and service graph: `OpenGauss.EntityFrameworkCore`, `Database.IsOpenGauss()`, EF relational service registration | P0 | 8, 9, 10 | Service-graph resolution, provider identity and logging metadata assertions | Verified — OFFLINE, LIVE |
| CFG-04 | `UseOpenGauss(OpenGaussDataSource, ...)` overloads: mode derivation, caller-owned data source lifetime, provider uses its connection pool | P1 | 8, 9, 10 | Generic/non-generic overloads, null rejection, mode derivation, connection creation from data source, data source remains usable after context disposal | Verified — OFFLINE, LIVE |
| CON-01 | Connection creation and ownership: provider-created connections disposed; caller-supplied `OpenGaussConnection` remains caller-owned; no connection-string rewrite | P0 | 8, 9, 10 | Both ownership paths, open/close/reopen, failed open, supplied settings preserved, non-openGauss connection rejected | Verified — OFFLINE, LIVE |
| CON-02 | Compatibility-mode validation: PG/A/B/C/D in one provider; resolved mode must equal configured mode; unknown/conflicting `Auto` rejected; `Multiplexing=true` rejected; failure cleanup | P0 | 8, 9, 10 | Unit validation/mismatch/cleanup tests; live mode matrix connects and rejects mismatches without open resources | Verified — OFFLINE, LIVE |
| CON-03 | Async/sync open, cancellation propagation and resource recovery across connection/reader/transaction lifetimes | P0 | 8, 9, 10 | Pre-canceled and in-flight cancellation tests; cancellation preserves `OperationCanceledException` and reusable connections where promised | Verified — OFFLINE, LIVE |
| MOD-01 | Relational model building: tables/columns, keys, foreign keys/delete behaviors, indexes, one-to-many/many-to-one/one-to-one/many-to-many, TPH and owned types | P0 | 8, 9, 10 | Per-branch applicable official model-builder families where shipped; EF8 NuGet omits source-only ModelBuilder bases, so provider model/DDL tests plus representative CRUD/query cover each family; standard EF validation errors | Verified — OFFLINE (EF8 provider model tests), LIVE |
| MOD-02 | Advanced mapping: TPT/TPC inheritance, table splitting, complex types and non-default mapping shapes | P1 | 8, 9, 10 | Each shape has model/DDL/query/CRUD tests; unsupported shapes fail clearly | Verified — OFFLINE, LIVE |
| MAP-01 | Boolean, signed/unsigned integer, decimal and floating-point mappings; `ulong` as `numeric(20,0)`; same CLR contract across modes | P0 | 8, 9, 10 | Per-type/per-mode parameter, DDL, read and round-trip tests; unsigned/range/precision boundaries | Verified — OFFLINE, LIVE |
| MAP-02 | Text, binary and Guid mappings (`text`, `character varying(n)`, `character(n)`, `bytea`, `uuid`); UTF-8 profile; A-mode empty-string behavior | P0 | 8, 9, 10 | Per-type/per-mode DDL/parameter/read tests; length/binary/Guid round trips; A-mode boundary | Verified — OFFLINE, LIVE |
| MAP-03 | Temporal mappings: `DateTime` timestamp, `DateTimeOffset` timestamptz, `DateOnly`/`TimeOnly` and `TimeSpan` interval | P0 | 8, 9, 10 | Per-mode valid/null/kind/precision/round-trip tests; nonzero DateTimeOffset normalized to UTC for scalar/literal/array paths; precision 0..6 | Verified — OFFLINE, LIVE |
| MAP-04 | Parameter, literal and materialization contract: explicit `DbType`/`DataTypeName`, typed `DBNull`, nullable values, defaults and literal escaping | P0 | 8, 9, 10 | Per-mode SQL assertions plus reader/NULL/default/literal tests; no untyped NULL reliance | Verified — OFFLINE, LIVE |
| MAP-05 | Value converters and explicit store types: `HasConversion`, supported `HasColumnType`, unknown/extension type rejection | P0 | 8, 9, 10 | Converter round-trips for P0 types; store-type override tests; unsupported type fails clearly | Verified — OFFLINE, LIVE |
| MAP-06 | Built-in PostgreSQL/openGauss range types: `OpenGaussRange<T>` for `int4range`, `int8range`, `numrange`, `daterange`, `tsrange`, `tstzrange`; null, literal and equality | P1 | 8, 9, 10 | Mapping/parameter/literal tests; live save/read/equality round-trip in all modes; unsupported subtypes/store combinations fail clearly | Verified — OFFLINE, LIVE |
| MAP-07 | Rectangular multidimensional CLR arrays (`T[,]`, rank 2) as one PostgreSQL/openGauss array value, including null elements and DDL/parameter/literal mapping | P1 | 8, 9, 10 | Mapping/literal/DDL tests; live rank-2 `int[,]` and `string?[,]` round-trip in all modes; jagged arrays use MAP-11 and rectangular rank-3+ arrays remain unsupported | Verified — OFFLINE, LIVE |
| MAP-08 | Opt-in NodaTime scalar mappings through the public `OpenGaussConnector.NodaTime` plugin: `Instant`, `LocalDate`, `LocalTime`, `LocalDateTime`, `OffsetTime`, `OffsetDateTime`, `ZonedDateTime`, `Duration`, `Period` | P1 | 8, 9, 10 | Unit mapping/option/A-mode conversion tests; live round-trip, null and equality predicate in PG/A/B/C/D; non-UTC `OffsetDateTime`/`ZonedDateTime` normalized to UTC before the Connector boundary; A-mode `LocalDate` uses timestamp conversion | Verified — OFFLINE, LIVE |
| MAP-09 | JSON/JSONB scalar string mapping and EF `OwnsOne(...).ToJson()` single owned object mapping/save/path predicates/partial update/delete; openGauss `jsonb_set` with `to_json` scalar conversion and `json` cast support | P1 | 8, 9, 10 | Unit mapping/model/ToQueryString tests; live owned object round-trip, path predicate, update and delete in PG/A/B/C/D | Verified — OFFLINE, LIVE |
| MAP-10 | JSON `OwnsMany(...).ToJson()` owned collections and primitive `List<T>` properties inside owned JSON; save/update, round-trip and `Any`/`Contains` path predicates | P1 | 8, 9, 10 | JSON collection reader/writer, `jsonb_array_elements` lateral table translation, `jsonb_array_elements_text` array extraction; live round-trip/Any/update in PG/A/B/C/D; B-mode identifier quoting verified | Verified — OFFLINE, LIVE |
| MAP-11 | Jagged CLR arrays (`T[][]` and nested jagged shapes) mapped to a JSON/JSONB payload with lossless flatten/unflatten of inner lengths, including empty and differently sized inner arrays | P1 | 8, 9, 10 | JSON serializer converter and store-type mapping; live save/read/update of `[[1,2],[3],[]]` in PG/A/B/C/D; `byte[][]` remains native; SQL element translation is explicitly outside this JSON-backed extension | Verified — OFFLINE, LIVE |
| MAP-12 | Native openGauss enum, composite and domain mappings via `MapEnum<TEnum>`, `MapComposite<T>` and `MapDomain<TUnderlying>` provider options plus `HasColumnType`; Connector public `TypeMapper.MapEnum`/`MapComposite` and `ReloadTypes()` | P1 | 8, 9, 10 | Live native enum/composite/domain DDL, parameter write and materialized round-trip in PG/A/B/C/D; types must exist before a mapped context opens; whole composite values are mapped, not decomposed into SQL fields | Verified — OFFLINE, LIVE |
| SQL-01 | Mode-aware identifier/schema SQL: B backticks, PG/A/C/D double quotes; escaping, qualification when configured, `search_path` and reserved words | P0 | 8, 9, 10 | Per-mode identifier/schema/reserved-word SQL assertions and live identifier/search_path checks | Verified — OFFLINE, LIVE |
| SQL-02 | Parameter/literal SQL: generated `@pN` names, Connector placeholder compatibility, string/`LIKE` escaping and cast syntax | P0 | 8, 9, 10 | Per-mode SQL assertions and Connector parser compatibility tests; `@`/`:`/`?` literals/comments/casts | Verified — OFFLINE, LIVE |
| QRY-01 | Basic query shapes: projection, filtering, ordering, `Distinct`, `Skip`/`Take`, offset-only/empty pages, `Find` and query tags | P0 | 8, 9, 10 | SQL/result tests for each shape and boundaries; live feature-probe query checks | Verified — OFFLINE, LIVE |
| QRY-02 | Query composition: inner/left/cross joins, correlated subqueries, `Any`/`All`, Include/ThenInclude, tracking/identity resolution and split queries | P0 | 8, 9, 10 | Official query/store-backed families plus live split/join/graph checks; unverified shapes stay outside claim | Verified — OFFLINE, LIVE |
| QRY-03 | Aggregates and set operations: Count/LongCount, Sum/Average/Min/Max, GroupBy aggregates, Union/Concat/Except/Intersect | P0 | 8, 9, 10 | SQL/result tests including empty groups, nulls, decimal/date aggregates and duplicates/order | Verified — OFFLINE, LIVE |
| QRY-04 | Scalar and nullable expressions: arithmetic, comparisons, boolean/three-valued null logic, CASE, COALESCE, casts and rounding; EF8 relational SQL tree does not represent integer bitwise XOR (`^` client-evaluated in projections, predicates fail translation) | P0 | 8, 9, 10 | Null truth-table, nullable arithmetic and conversion/rounding tests; applicable non-JSON Operators cases pass; EF8 excludes SQL XOR from acceptance | Verified — OFFLINE, LIVE (EF8 operator boundary documented) |
| QRY-05 | String translations: Length, case, trim family, Contains/StartsWith/EndsWith, Substring, Replace, Concat and ordinal IndexOf | P0 | 8, 9, 10 | SQL/result tests for constants/parameters/null propagation/escapes; unsupported culture/comparison overloads fail translation | Verified — OFFLINE, LIVE |
| QRY-06 | Temporal translations: date/time members and basic add/subtract for years, months, days, hours, minutes and seconds | P0 | 8, 9, 10 | SQL/result tests for nulls, month-end/leap-year/negative offsets; unsupported forms fail translation | Verified — OFFLINE, LIVE |
| QRY-07 | Primitive collection `Contains`: branch-specific translation; EF8 defaults to one array parameter with `unnest(...) WITH ORDINALITY`, has no `EF.Constant`, and rejects empty inline collection roots with EF's standard error (EF9 adds `EF.Constant` and empty/constant collection behavior) | P0 | 8, 9, 10 | Per-branch mode SQL/result tests; EF8 non-empty/ null-element/captured collections plus explicit standard-error assertion for empty inline roots; one-dimensional arrays | Verified — OFFLINE, LIVE (EF8) |
| QRY-08 | Raw SQL: FromSqlRaw/FromSqlInterpolated, SqlQueryRaw/SqlQuery, ExecuteSqlRaw/ExecuteSqlInterpolated | P0 | 8, 9, 10 | Parameterized materialization/execution, composability where EF supports it; interpolation parameters | Verified — OFFLINE, LIVE |
| QRY-09 | Set-based DML via ExecuteUpdate/ExecuteDelete with branch-specific setter API | P0 | 8, 9, 10 | SQL/result tests for filters/null/concurrency predicates/counts; unsupported shapes fail clearly | Verified — OFFLINE, LIVE |
| QRY-10 | Translation failure contract: unsupported expressions preserve EF translation errors; no silent client predicate evaluation | P0 | 8, 9, 10 | Negative translation tests for unsupported string/collection/function/grouping shapes | Verified — OFFLINE, QUERY, LIVE |
| QRY-11 | `EF.Functions.Like` and SQL `LIKE ... ESCAPE` pattern translation | P0 | 8, 9, 10 | SQL/result tests for `%`/`_`/escape/null/case behavior; A uses inert `chr(1)` escape | Verified — OFFLINE, LIVE |
| QRY-12 | `EF.Functions.Collate` translation with mode-quoted collation identifiers (for server-supported collations such as `C`) | P1 | 8, 9, 10 | Mode-specific SQL assertions; live predicate and `ExecuteUpdate` with `COLLATE "C"`; unknown server collations surface server errors | Verified — OFFLINE, LIVE |
| QRY-13 | `HasDbFunction` scalar/schema-qualified database function mapping in projections and predicates | P1 | 8, 9, 10 | Unit SQL assertion; live SQL function creation, schema-qualified projection and predicate in PG/A/B/C/D; stored-procedure mapping is UPD-05 and routine scaffolding is DES-04 | Verified — OFFLINE, LIVE |
| UPD-01 | INSERT and generated values: defaults, serial/bigserial keys, client generators, explicit generators for non-integer keys, `RETURNING`, multi-entity saves | P0 | 8, 9, 10 | Per-mode insert/returning/key SQL and live CRUD/defaults/generated-key readback | Verified — OFFLINE, LIVE |
| UPD-02 | UPDATE/DELETE and concurrency: original values in WHERE, optimistic tokens, affected-row/`RETURNING`, `DbUpdateConcurrencyException` | P0 | 8, 9, 10 | SQL/functional tests for hit/miss/null tokens/generated-value refresh and exception entries | Verified — OFFLINE, LIVE |
| UPD-03 | SaveChanges orchestration: dependency ordering, relationship fixup, graph inserts/updates/deletes, failure rollback and inner-exception preservation | P0 | 8, 9, 10 | Parent/child/many-to-many/orphan/mixed graph tests; unique/check failure wraps connector exception and rolls back | Verified — OFFLINE, LIVE |
| UPD-04 | Opt-in modification batching (`MaxBatchSize`) and Connector `ReWriteBatchedInserts` compatibility | P1 | 8, 9, 10 | Option validation; batched multi-command SaveChanges reads back all generated keys and persists rows with rewrite off/on across all modes; default remains one command | Verified — OFFLINE, LIVE |
| UPD-05 | EF stored-procedure `InsertUsingStoredProcedure`/`UpdateUsingStoredProcedure`/`DeleteUsingStoredProcedure` mapping and mode-aware `CALL` SQL generation, including output key/rows-affected parameters | P1 | 8, 9, 10 | Unit model metadata assertions for input/output/original/rows-affected parameters; live PG/A/B/C/D insert (generated key), update, delete and rows-affected output plus table scaffolding beside procedures; B single-query wrapper output strings normalized in the modification batch | Verified — OFFLINE, LIVE |
| UPD-06 | EF bulk-copy extension API `DbContext.BulkCopy`/`BulkCopyAsync<TEntity>` over Connector's public binary COPY | P1 | 8, 9, 10 | Mapped entity table/column identifiers, nulls and type-mapped values; live 3-row copy, readback and transaction rollback in PG/A/B/C/D; generated `OnAdd`/`OnAddOrUpdate` keys and shadow/owned/graph shapes are outside this direct scalar-table API | Verified — OFFLINE, LIVE |
| TXN-01 | Transactions/savepoints: explicit/implicit transactions, UseTransaction, savepoint create/rollback/release, isolation pass-through, cancellation and reuse | P0 | 8, 9, 10 | Commit/rollback/savepoint/ownership/cancellation cleanup tests; only proven isolation levels claimed | Verified — OFFLINE, LIVE |
| TXN-02 | Retry execution strategy: EnableRetryOnFailure, transient SQLSTATE/connection classification, additional-code validation, no retries for cancellation/unknown commit/migration/schema operations | P0 | 8, 9, 10 | Injected and real server failures; 40001/57P01 retry, non-retryable/cancellation boundaries and option validation | Verified — OFFLINE, LIVE |
| TXN-03 | Local ambient transaction enlistment (`TransactionScope`) through Connector; distributed promotion unsupported | P1 | 8, 9, 10 | Live local TransactionScope commit/rollback and EF save/query; distributed promotion documented unsupported | Verified — OFFLINE, LIVE |
| SCH-01 | Database creator/existence checks: CanConnect, database/object existence, documented destructive EnsureDeleted | P0 | 8, 9, 10 | Offline creator SQL/flow; live missing/auth/permission/network distinction; dedicated EnsureDeleted drop/idempotency | Verified — OFFLINE, LIVE |
| SCH-02 | EnsureCreated/table creation script: tables, columns, primary/foreign/unique constraints, indexes and supported sequences | P0 | 8, 9, 10 | Script object-family assertions and live create/idempotent/drop checks; model schema provisioning is owned by SCH-03 | Verified — OFFLINE, LIVE |
| SCH-03 | Automatic database and model-schema creation through `EnsureCreated`/`CreateTables`: `CREATE DATABASE ... OWNER <connection user> DBCOMPATIBILITY '<provider mode>'` plus missing model schemas | P0 | 8, 9, 10 | Live PG DBA fixture creates and drops a missing database with a missing schema and tables (`LIVE_AUTO_PROVISION_OK`); non-privileged users fail with server SQLSTATE 42501 rather than a silent fallback; active connections still require normal destructive-drop handling | Verified — OFFLINE, LIVE |
| MIG-01 | Migrations SQL generator: create/drop/rename tables, columns, constraints, indexes, sequences, comments, raw SQL and authorized schema drop | P0 | 8, 9, 10 | Per-operation/per-mode SQL assertions and live apply/rollback cycle | Verified — OFFLINE, LIVE |
| MIG-02 | Migrations history/application: history table SQL/scripts, applied queries/inserts, migrator apply/rollback and pending-model behavior | P0 | 8, 9, 10 | Per-mode history SQL, live apply/list/rollback; EF8 verifies `HasPendingModelChanges()` detection (no `PendingModelChangesWarning` automatic rejection on EF8) | Verified — OFFLINE, LIVE (EF8 detection) |
| MIG-03 | Migration concurrency: EF9/10 transaction-scoped exclusive history-table lock; EF8 external serialization contract | P0 | 8, 9, 10 | EF9/10 live concurrent lock waits/fails and releases on commit/rollback/error; EF8 has no `IMigrationsDatabaseLock` or lock SQL, migration apply/rollback works without DB locks, and concurrent calls are documented as externally serialized | Verified — OFFLINE, LIVE (EF8 external-serialization contract) |
| MIG-04 | Idempotent migration scripts and CLI script/bundle generation | P1 | 8, 9, 10 | `dotnet ef migrations script --idempotent` SQL assertions and live apply/double-apply | Verified — OFFLINE, LIVE, CLI |
| MIG-05 | Sequences/value generation: sequence DDL baseline, explicit sequence-backed values, optional HiLo (`UseHiLo`, default block 10) | P1 | 8, 9, 10 | Create/alter/drop and sequence-backed key rollback tests; HiLo contiguous block, rollback gap preservation, cross-context and concurrent allocation | Verified — OFFLINE, LIVE |
| MIG-06 | `HasData` migration operations: InsertData, UpdateData, DeleteData and seed row differences | P0 | 8, 9, 10 | SQL and live initial seed/update/delete/idempotent repeat/rollback | Verified — OFFLINE, LIVE |
| MIG-07 | Runtime seeding hooks `UseSeeding`/`UseAsyncSeeding` and EF9+ initialization behavior | P1 | 9, 10 | Async/sync EnsureCreated live; cancellation/error rollback; EF8 not applicable | Not applicable on EF8 — EF9+ API, verified on EF9/EF10 branches |
| DES-01 | Design-time services/provider configuration generation across modes; no internal type leakage | P0 | 8, 9, 10 | Design-time resolution/configuration compile tests; per-mode CLI migration sample and live apply | Verified — OFFLINE, LIVE, CLI |
| DES-02 | Reverse engineering/scaffolding across modes: tables/views/scalars/keys/indexes/defaults/sequences; serial/nextval round trip; unsupported type reporting | P0 | 8, 9, 10 | Live `dotnet ef dbcontext scaffold` produces compilable models in PG/A/B/C/D; filtering/warnings tested | Verified — OFFLINE, LIVE, CLI |
| DES-03 | Compiled models: design-time `dbcontext optimize` generation, compile, runtime load and query; EF8 requires public mapping types with public static `Default` (`OpenGaussIntTypeMapping`/`OpenGaussScalarTypeMapping`) | P1 | 8, 9, 10 | EF8 generated model compiles/loads/queries with provider annotations/value generation/type mappings; public mapping Default contract exercised | Verified — OFFLINE (EF8) |
| DES-04 | Stored-procedure/function scaffolder extension reading `pg_proc` via public Connector APIs and emitting C# routine signatures: compilable scalar `HasDbFunction` mappings for input-only functions and entity-mapping templates/comments for procedures and OUT parameters | P1 | 8, 9, 10 | Live PG/A/B/C/D catalog reads procedure names/kinds/parameter directions and types and emits expected model code; EF entity INSERT/UPDATE/DELETE mappings remain explicit because the relational scaffolding model has no routine/entity association | Verified — OFFLINE, LIVE |
| DIAG-01 | Diagnostics/safety: EF logging with sensitive data off by default, error chain preservation, DbUpdateException entries, concurrency events, interceptors and cancellation | P0 | 8, 9, 10 | Default/sensitive log checks, sync/async interceptor and SQLSTATE chain tests; no credential leakage | Verified — OFFLINE, LIVE |
| PKG-01 | Package contract: Sharp.OpenGauss.EntityFrameworkCore, net8.0 asset, bounded EF dependency and exact Connector pin, README/symbols | P0 | 8, 9, 10 | `.nupkg` shape/TFM/EF range/Connector version/README/symbols; no extra assets/project references | Verified — PACKAGE (EF8, `lib/net8.0`) |
| PKG-02 | Offline unit/functional suite covering options, SQL, mappings, query/write orchestration and error paths | P0 | 8, 9, 10 | Default solution Release tests pass on Windows and Linux; tests never access a real database | Verified — OFFLINE, CI (Windows/Linux GitHub Actions run 51505859355) |
| PKG-03 | Official Relational specification tests matching the branch EF major, selected families and documented skips | P0 | 8, 9, 10 | Selected offline families pass in default CI; query-spec families count under live acceptance; EF8 NuGet omits source-only ModelBuilder bases; skips recorded | Verified — OFFLINE, QUERY, CI (Windows/Linux GitHub Actions run 51505859355) |
| PKG-04 | Isolated PackageConsumer: restore from local feed plus public NuGet and run minimal CRUD/transaction/migration | P0 | 8, 9, 10 | On tag workflow, isolated consumer restores packed provider and executes; no project-reference leak | Implemented — PACKAGE (local offline/live consumer 5/5 modes passed); tag-run consumer pending PKG-09 |
| PKG-05 | CI/CD workflow: Windows/Linux matrix, SDKs, Release build/test, pack, package-shape, version/tag/branch checks, protected publish job | P0 | 8, 9, 10 | Branch PR/push CI passes; invalid tags fail; publish wiring verified without unauthorized publish | Verified — CI (Windows/Linux branch run 51505859355 passed), local workflow validation; tag-run publish wiring remains under PKG-09 |
| PKG-06 | Live acceptance suite/environment record: openGauss 7.0.0 LTS PG/A/B/C/D profiles for types, queries, concurrency, transactions, migrations, reverse engineering and retry | P0 | 8, 9, 10 | Opt-in live matrix records environment/counts per mode, cleans authorized objects, and supplies all required live evidence | Verified — LIVE (PG 199/0/1; A/B/C/D 192/0/2; EF 8.0.0.0; Connector 0.2.2) |
| PKG-07 | ToolingConsumer: isolated `dotnet ef migrations add/script/database update` and `dbcontext scaffold` using packed provider | P1 | 8, 9, 10 | Per-branch isolated CLI produces/applies/rolls back/scaffolds compilable context; versions recorded | Verified — CLI (dotnet-ef 8.0.34 generate/update/rollback/scaffold compile in PG/A/B/C/D) |
| PKG-08 | Documentation set: root/package README, architecture, feature/gap inventory, progress, repository rules, install/version/mode guidance and limitations | P0 | 8, 9, 10 | Docs list install, versions/TFMs, supported modes, unsupported/gaps, examples and current verification; links/secrets verified | Verified — DOCS |
| PKG-09 | Release execution: branch gate checklist, tag creation and NuGet publish only after explicit authorization | P0 | 8, 9, 10 | Release checklist complete; stable tag passes CI; published package matches verified artifact; no unauthorized publish | Not started |

## 3. Release Gate Mapping

| Gate | Required features | EF8 state |
| --- | --- | --- |
| M1 EF8 vertical slice | CFG, CON, MOD-01 minimum, SQL, MAP, QRY-01 minimum, UPD-01, PKG-01/02/04 | Offline tests/package/CLI generate-only/sample dry-run, live provider/query/consumer/CLI/samples and Windows/Linux CI run 51505859355 passed; tag consumer pending |
| M2 EF9 vertical slice | Same minimum slice on the other branch | Implemented and independently verified on `efcore/9.0`; passed Windows/Linux CI run 51505749565 |
| M3 All-branch core complete | All P0 features on all three branches | EF10/EF9/EF8 implemented and independently verified; tag consumer/publish remain |
| M4 Real-database acceptance | CON-02, MOD-01, MAP-01..05, QRY-01..11, UPD-01..03, TXN-01/02, SCH-01/02, MIG-01..03, MIG-06, DES-01/02, DIAG-01, PKG-06 | EF8 passed on PG/A/B/C/D on 2026-12-24 |
| M5 Release readiness | All P0 verified on branch, P1 features verified or explicitly deferred, PKG-08/09 satisfied | Release-ready at `8.0.0`; pending authorized tag-run consumer, publish and explicit authorization |

## 4. Explicitly Deferred Capabilities (Not Counted as Features)

These are the complete missing-capability backlog. Each row states whether it is a server
limitation, a Connector surface issue or a provider/architecture choice. A deferred item is
not verified and must not be advertised as supported.

| Capability | Classification and current decision | Reopen only when |
| --- | --- | --- |
| Compatibility modes outside Connector `PG/A/B/C/D` (for example M-Compatibility) | Connector public-surface limitation: the pinned enum exposes only PG/A/B/C/D. This is not proof the server lacks other modes. | Connector exposes a public mode and per-mode SQL/type/DDL tests exist. |
| openGauss 6.0.6, oGRAC, primary/standby/HA, distributed transactions | Fixed deployment scope: acceptance is single-node openGauss 7.0.0 only. No version/HA/distributed claim. | A separate environment, design and acceptance matrix exist. |
| Multiranges (`int4multirange`, etc.) | **Server boundary:** openGauss 7.0.0 rejected `int4multirange` (`42704`); no live server type exists. Enum/composite/domain are implemented separately under MAP-12. | A server version/type extension exposes multirange capabilities and public Connector mapping plus live tests exist. |
| PostGIS | Fixed server image does not have PostGIS installed (`postgis_full_version()` returns `42883`); provider integration and NetTopologySuite dependency policy are not claimed. | A server with PostGIS extension available plus package/extension policy and per-mode tests agreed. |
| Precompiled queries, Native AOT, trimming | **Explicitly deferred at user request:** official EF Core precompiled/AOT tooling and Connector trim metadata are still unstable/incomplete (Connector docs mark Native AOT/trimming temporarily not done and composite mapping not trimming-safe); compiled models are supported. | EF stable APIs and Connector AOT/trim metadata plus publish/trim runtime tests in every mode. |
| Multiplexing with EF | Connector/EF transaction contract conflict; provider rejects `Multiplexing=true` in every mode. | EF exposes a supported multiplexing contract and Connector proves transaction/state isolation. |

### Reference check and driver boundary (EF8 branch, 2026-12-24)

- **No maintained official openGauss EF provider exists to mirror.**
  `OpenGauss.EntityFrameworkCore.*` and `github.com/opengauss/efcore.pg` return 404; the
  only openGauss EF package on NuGet is third-party `Ericc.EntityFrameworkCore.OpenGauss`
  2.0.0, targeting `net6.0`/EF Core 6.0.22. EF8 references are PostgreSQL-only
  `Npgsql.EntityFrameworkCore.PostgreSQL` 8.0.x (multiranges, NetTopologySuite plugin and
  NodaTime plugin and `xmin` concurrency tokens; its v8.0.0 sources were consulted for
  mapping/query API shape) and `HuaweiCloud.EntityFrameworkCore.GaussDB` 0.0.1 for
  `net10.0`/EF Core 10.0.0, whose
  source contains GaussDB multirange/NetTopologySuite/NodaTime mappings but targets
  GaussDB and its own driver; no matching EF10 plugin packages are published on NuGet.
- **Fixed-server facts keep the deferred decisions unchanged.** openGauss 7.0.0 has no
  multirange types (`42704`) and no PostGIS extension (`42883`); EF Core
  NativeAOT/precompiled queries remain experimental and provider-dependent, and
  Connector 0.2.2 marks Native AOT/trimming as not a target. A PostgreSQL/GaussDB
  feature is not an openGauss provider requirement until the fixed server and Connector
  expose it and live acceptance is possible.
- **NodaTime non-UTC offsets are a provider-normalized boundary, not a Connector gap.**
  `timestamptz` stores a UTC instant; the provider converts non-UTC
  `DateTimeOffset`/`OffsetDateTime`/`ZonedDateTime` values to UTC before calling
  Connector for scalar parameters, literals and supported arrays. Connector's NodaTime
  plugin accepts only UTC offsets for `timestamptz`, matching Npgsql 9/10's NodaTime
  converters, which reject non-zero offsets. No Connector change is requested; direct
  ADO.NET callers normalize to UTC as documented.

## 5. Maintenance Rules

- Feature IDs are stable and never reused for different behavior; split or broaden a
  feature only with a design update.
- Each EF branch evaluates features independently. EF8 results cannot be copied from EF9 or
  EF10.
- A feature with no live dependency may be `Verified` from offline evidence; features whose
  acceptance requires live evidence need recorded live runs.
- Deferred capabilities are not counted in feature totals or milestone percentages.
  Reopening one requires the reopen condition above and a design update.
- Update only the owning document; raw logs stay under ignored `artifacts/`. Never report
  a skipped or unexecuted check as a pass.
