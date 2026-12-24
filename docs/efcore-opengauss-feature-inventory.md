# efcore.opengauss Feature Inventory

| Item | Value |
| --- | --- |
| Status | Released `10.0.0` (EF10), `9.0.0` (EF9) and `8.0.0` (EF8) on their own branches against openGauss 7.0.0 LTS and `OpenGaussConnector` 0.2.2 in PG/A/B/C/D. EF10 tag `v10.0.0` at `78b7ce3`: branch Windows/Linux CI run `51527514881` and tag run `51532005014` (verify, isolated consumer 5/5, publish) passed; `Sharp.OpenGauss.EntityFrameworkCore` `10.0.0` is published on NuGet and matches the tag artifact entry-for-entry (only `.signature.p7s` added). EF10: 69 Verified. EF9: 69 Verified, tag `v9.0.0`, run `51532005359`. EF8: 68 Verified + MIG-07 not applicable, tag `v8.0.0`, run `51532004258`. |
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
| Verified | 69 of 69 | All features, including PKG-04 tag-run consumer and PKG-09 release execution |
| Deferred (not counted above) | 6 capability groups | Explicitly out of the current scope; see section 4 |

### Evidence profiles (EF10, 2026-12-24)

| Code | Evidence |
| --- | --- |
| OFFLINE | Default solution: 849 passed / 0 failed / 2 skipped (unit 219, functional 17, specification 613 passed / 2 skipped); clean-clone release walkthrough with `NuGetAuditMode=all` re-verified 849/0/2; `artifacts/evidence/walkthrough-ef10-offline.log`, `offline-solution-test-newfeatures.log`, `offline-solution-test-verify.log` |
| LIVE | LiveTests on openGauss 7.0.0 LTS: full-fixture earlier run reached PG 224/0/0 with optional permission/delete/create fixtures and A/B/C/D 210/0/2; clean-clone walkthrough base-fixture run reached 210 passed / 0 failed / 2 skipped per mode (optional permission/delete fixtures not supplied); runtime 10.0.14, server 9.2.4; includes stored-procedure mapping and routine scaffolder, binary bulk copy with transaction rollback, JSON-backed jagged arrays, native enum/composite/domain round-trip and automatic DB/schema creation; `artifacts/evidence/walkthrough-ef10-live-{pg,a,b,c,d}.log`, `live-{pg,a,b,c,d}-newfeatures.log` |
| QUERY | Official query/store-backed specification families: 398 passed / 9 skipped / 0 failed per mode on final code and clean-clone walkthrough; JSON scalar and JSON-owned collection tests enabled and passing; `artifacts/evidence/walkthrough-ef10-queryspec-{pg,a,b,c,d}.log`, `queryspec-{pg,a,b,c,d}-newfeatures.log` |
| PACKAGE | Release version `10.0.0`; tag CI artifact `Sharp.OpenGauss.EntityFrameworkCore.10.0.0.nupkg` 91092 bytes (`sha256 7C9E01A4569BE1BF76E30C077848CE9F92891A89B33E5EE5667BF9C1A53C327C`, `.signature.p7s` added by NuGet on publish), `lib/net10.0`, EF Core `[10.0.0,11.0.0)`, Connector `[0.2.2]`, `OpenGaussConnector.NodaTime [0.2.2]`; shape + isolated offline consumer 5/5 modes; published on NuGet with tag-artifact entries/hashes matching; earlier live packed consumer 5/5 modes; `artifacts/evidence/walkthrough-ef10-pack.log`, `walkthrough-ef10-package-verify.log`, `package-consumer-live-{pg,a,b,c,d}-023.log` |
| CLI | Isolated packed `dotnet ef` 10.0.15: migrations add/script/update/rollback/scaffold and compile 5/5 modes; `artifacts/evidence/ef022-*.log` |
| LIVE(SAMPLES) | Feature probe 12 scenarios × 5 modes (60 passed / 0 failed) in dry-run and live walkthrough, and migration validation sample PASS in generate-only and live modes for all five modes; `artifacts/evidence/walkthrough-ef10-sample-probe-dryrun.log`, `walkthrough-ef10-sample-probe-live.log`, `walkthrough-ef10-sample-migrations-{generateonly,live}.log` |
| CI | Remote GitHub Actions branch run `51527514881` on `efcore/10.0` @ `78b7ce3`: `verify` on `windows-latest` and `ubuntu-latest` both success (.NET 10/9/8 SDKs, Release default solution, pack and `Verify-Package.ps1` shape validation). Tag run `51532005014` @ `v10.0.0` (attempt 3): verify on `windows-latest` (Release tests, pack/shape, isolated PackageConsumer PG/A/B/C/D, upload artifact) and `publish` (Trusted Publishing OIDC + NuGet push) both success; `artifacts/tmp/tag-ef10-publish-attempt3.log` |
| RELEASE WALKTHROUGH | Clean clone at `eb80ccc` with `NuGetAuditMode=all`, 2026-12-24: offline **849 passed / 0 failed / 2 skipped**; pack/isolated offline consumer 5/5 modes; base live provider matrix **210 passed / 0 failed / 2 skipped per mode**; QuerySpec **398 / 9 / 0 per mode**; samples dry-run and live **60 / 0**; migration sample PASS generate-only and live all modes; temp `efwalk_ef10_*` databases dropped; `artifacts/evidence/walkthrough-ef10-*.log` |
| LOCAL CI | CI workflow YAML parsed and prerelease pack/verify validated locally before push; superseded by the remote CI row; `artifacts/evidence/ci-pack-prerelease-022.log`, `ci-verify-prerelease-022.log` |

## 2. First-Release and Post-Release Features

| ID | Feature and contract | Priority | Applies to | Acceptance criteria | Status / evidence |
| --- | --- | --- | --- | --- | --- |
| CFG-01 | `UseOpenGauss` configuration: string, `DbConnection`, generic/non-generic builder overloads and optional `OpenGaussDbContextOptionsBuilder` callback; preserves unrelated EF extensions | P0 | 8, 9, 10 | Tests cover every overload, repeated configuration, preserved unrelated extension and null/whitespace/invalid-connection rejection | Verified — OFFLINE, LIVE |
| CFG-02 | Provider options: `CompatibilityMode`, `CommandTimeout`, retry, migrations assembly/history table, query splitting and relational nulls; never rewrites Connector settings | P0 | 8, 9, 10 | Option copy/hash/timeout/retry/migrations/splitting tests; no caller connection-string/Connector option mutation | Verified — OFFLINE, LIVE |
| CFG-03 | Provider identity and service graph: `OpenGauss.EntityFrameworkCore`, `Database.IsOpenGauss()`, EF relational service registration | P0 | 8, 9, 10 | Service-graph resolution, provider identity and logging metadata assertions | Verified — OFFLINE, LIVE |
| CFG-04 | `UseOpenGauss(OpenGaussDataSource, ...)` overloads: mode derivation, caller-owned data source lifetime, provider uses its connection pool | P1 | 8, 9, 10 | Generic/non-generic overloads, null rejection, mode derivation, connection creation from data source, data source remains usable after context disposal | Verified — OFFLINE, LIVE |
| CON-01 | Connection creation and ownership: provider-created connections disposed; caller-supplied `OpenGaussConnection` remains caller-owned; no connection-string rewrite | P0 | 8, 9, 10 | Both ownership paths, open/close/reopen, failed open, supplied settings preserved, non-openGauss connection rejected | Verified — OFFLINE, LIVE |
| CON-02 | Compatibility-mode validation: PG/A/B/C/D in one provider; resolved mode must equal configured mode; unknown/conflicting `Auto` rejected; `Multiplexing=true` rejected; failure cleanup | P0 | 8, 9, 10 | Unit validation/mismatch/cleanup tests; live mode matrix connects and rejects mismatches without open resources | Verified — OFFLINE, LIVE |
| CON-03 | Async/sync open, cancellation propagation and resource recovery across connection/reader/transaction lifetimes | P0 | 8, 9, 10 | Pre-canceled and in-flight cancellation tests; cancellation preserves `OperationCanceledException` and reusable connections where promised | Verified — LIVE |
| MOD-01 | Relational model building: tables/columns, keys, foreign keys/delete behaviors, indexes, one-to-many/many-to-one/one-to-one/many-to-many, TPH and owned types | P0 | 8, 9, 10 | Official model-builder families; generated DDL plus representative CRUD/query for each family; standard EF validation errors | Verified — OFFLINE, LIVE(SAMPLES) |
| MOD-02 | Advanced mapping: TPT/TPC inheritance, table splitting, complex types and non-default mapping shapes | P1 | 8, 9, 10 | Each shape has model/DDL/query/CRUD tests; unsupported shapes fail clearly | Verified — OFFLINE, LIVE(SAMPLES), QUERY |
| MAP-01 | Boolean, signed/unsigned integer, decimal and floating-point mappings; `ulong` as `numeric(20,0)`; same CLR contract across modes | P0 | 8, 9, 10 | Per-type/per-mode parameter, DDL, read and round-trip tests; unsigned/range/precision boundaries | Verified — OFFLINE, LIVE(SAMPLES) |
| MAP-02 | Text, binary and Guid mappings (`text`, `character varying(n)`, `character(n)`, `bytea`, `uuid`); UTF-8 profile; A-mode empty-string behavior | P0 | 8, 9, 10 | Per-type/per-mode DDL/parameter/read tests; length/binary/Guid round trips; A-mode boundary | Verified — OFFLINE, LIVE |
| MAP-03 | Temporal mappings: `DateTime` timestamp, `DateTimeOffset` timestamptz, `DateOnly`/`TimeOnly` and `TimeSpan` interval | P0 | 8, 9, 10 | Per-mode valid/null/kind/precision/round-trip tests; nonzero DateTimeOffset normalized to UTC for scalar/literal/array paths; precision 0..6 | Verified — OFFLINE, LIVE, QUERY |
| MAP-04 | Parameter, literal and materialization contract: explicit `DbType`/`DataTypeName`, typed `DBNull`, nullable values, defaults and literal escaping | P0 | 8, 9, 10 | Per-mode SQL assertions plus reader/NULL/default/literal tests; no untyped NULL reliance | Verified — OFFLINE, LIVE |
| MAP-05 | Value converters and explicit store types: `HasConversion`, supported `HasColumnType`, unknown/extension type rejection | P0 | 8, 9, 10 | Converter round-trips for P0 types; store-type override tests; unsupported type fails clearly | Verified — OFFLINE, LIVE(SAMPLES), QUERY |
| MAP-06 | Built-in PostgreSQL/openGauss range types: `OpenGaussRange<T>` for `int4range`, `int8range`, `numrange`, `daterange`, `tsrange`, `tstzrange`; null, literal and equality | P1 | 8, 9, 10 | Mapping/parameter/literal tests; live save/read/equality round-trip in all modes; unsupported subtypes/store combinations fail clearly | Verified — OFFLINE, LIVE |
| MAP-07 | Rectangular multidimensional CLR arrays (`T[,]`, rank 2) as one PostgreSQL/openGauss array value, including null elements and DDL/parameter/literal mapping | P1 | 8, 9, 10 | Mapping/literal/DDL tests; live rank-2 `int[,]` and `string?[,]` round-trip in all modes; jagged arrays use MAP-11 and rectangular rank-3+ arrays remain unsupported | Verified — OFFLINE, LIVE |
| MAP-08 | Opt-in NodaTime scalar mappings through the public `OpenGaussConnector.NodaTime` plugin: `Instant`, `LocalDate`, `LocalTime`, `LocalDateTime`, `OffsetTime`, `OffsetDateTime`, `ZonedDateTime`, `Duration`, `Period` | P1 | 8, 9, 10 | Unit mapping/option/A-mode conversion tests; live round-trip, null and equality predicate in PG/A/B/C/D; non-UTC `OffsetDateTime`/`ZonedDateTime` normalized to UTC before the Connector boundary; A-mode `LocalDate` uses timestamp conversion | Verified — OFFLINE, LIVE |
| MAP-09 | JSON/JSONB scalar string mapping and EF `OwnsOne(...).ToJson()` single owned object mapping/save/path predicates/partial update/delete; openGauss `jsonb_set` with `to_json` scalar conversion and `json` cast support | P1 | 8, 9, 10 | Unit mapping/model/ToQueryString tests; live owned object round-trip, path predicate, update and delete in PG/A/B/C/D | Verified — OFFLINE, LIVE |
| MAP-10 | JSON `OwnsMany(...).ToJson()` owned collections and primitive `List<T>` properties inside owned JSON; save/update, round-trip and `Any`/`Contains` path predicates | P1 | 8, 9, 10 | JSON collection reader/writer, `jsonb_array_elements` lateral table translation, `jsonb_array_elements_text` array extraction; live round-trip/Any/update in PG/A/B/C/D; B-mode identifier quoting verified | Verified — OFFLINE, LIVE |
| MAP-11 | Jagged CLR arrays (`T[][]` and nested jagged shapes) mapped to a JSON/JSONB payload with lossless flatten/unflatten of inner lengths, including empty and differently sized inner arrays | P1 | 8, 9, 10 | JSON serializer converter and store-type mapping; live save/read/update of `[[1,2],[3],[]]` in PG/A/B/C/D; `byte[][]` remains native; SQL element translation is explicitly outside this JSON-backed extension | Verified — LIVE |
| MAP-12 | Native openGauss enum, composite and domain mappings via `MapEnum<TEnum>`, `MapComposite<T>` and `MapDomain<TUnderlying>` provider options plus `HasColumnType`; Connector public `TypeMapper.MapEnum`/`MapComposite` and `ReloadTypes()` | P1 | 8, 9, 10 | Live native enum/composite/domain DDL, parameter write and materialized round-trip in PG/A/B/C/D; types must exist before a mapped context opens; whole composite values are mapped, not decomposed into SQL fields | Verified — LIVE |
| SQL-01 | Mode-aware identifier/schema SQL: B backticks, PG/A/C/D double quotes; escaping, qualification when configured, `search_path` and reserved words | P0 | 8, 9, 10 | Per-mode identifier/schema/reserved-word SQL assertions and live identifier/search_path checks | Verified — OFFLINE, LIVE |
| SQL-02 | Parameter/literal SQL: generated `@pN` names, Connector placeholder compatibility, string/`LIKE` escaping and cast syntax | P0 | 8, 9, 10 | Per-mode SQL assertions and Connector parser compatibility tests; `@`/`:`/`?` literals/comments/casts | Verified — OFFLINE, LIVE |
| QRY-01 | Basic query shapes: projection, filtering, ordering, `Distinct`, `Skip`/`Take`, offset-only/empty pages, `Find` and query tags | P0 | 8, 9, 10 | SQL/result tests for each shape and boundaries; live feature-probe query checks | Verified — OFFLINE, QUERY, LIVE(SAMPLES) |
| QRY-02 | Query composition: inner/left/cross joins, correlated subqueries, `Any`/`All`, Include/ThenInclude, tracking/identity resolution and split queries | P0 | 8, 9, 10 | Official query/store-backed families plus live split/join/graph checks; unverified shapes stay outside claim | Verified — OFFLINE, QUERY, LIVE(SAMPLES) |
| QRY-03 | Aggregates and set operations: Count/LongCount, Sum/Average/Min/Max, GroupBy aggregates, Union/Concat/Except/Intersect | P0 | 8, 9, 10 | SQL/result tests including empty groups, nulls, decimal/date aggregates and duplicates/order | Verified — OFFLINE, QUERY, LIVE(SAMPLES) |
| QRY-04 | Scalar and nullable expressions: arithmetic, comparisons, boolean/three-valued null logic, CASE, COALESCE, casts and rounding | P0 | 8, 9, 10 | Null truth-table, nullable arithmetic and conversion/rounding tests; all non-JSON Operators cases pass | Verified — OFFLINE, QUERY, LIVE |
| QRY-05 | String translations: Length, case, trim family, Contains/StartsWith/EndsWith, Substring, Replace, Concat and ordinal IndexOf | P0 | 8, 9, 10 | SQL/result tests for constants/parameters/null propagation/escapes; unsupported culture/comparison overloads fail translation | Verified — OFFLINE, QUERY, LIVE(SAMPLES) |
| QRY-06 | Temporal translations: date/time members and basic add/subtract for years, months, days, hours, minutes and seconds | P0 | 8, 9, 10 | SQL/result tests for nulls, month-end/leap-year/negative offsets; unsupported forms fail translation | Verified — OFFLINE, QUERY, LIVE |
| QRY-07 | Primitive collection `Contains`: translation modes, EF.Constant, EF.Parameter, EF.MultipleParameters | P0 | 8, 9, 10 | Per-branch mode SQL/result tests; empty/null/duplicate/captured collections; one-dimensional arrays | Verified — OFFLINE, QUERY, LIVE(SAMPLES) |
| QRY-08 | Raw SQL: FromSqlRaw/FromSqlInterpolated, SqlQueryRaw/SqlQuery, ExecuteSqlRaw/ExecuteSqlInterpolated | P0 | 8, 9, 10 | Parameterized materialization/execution, composability where EF supports it; interpolation parameters | Verified — OFFLINE, LIVE |
| QRY-09 | Set-based DML via ExecuteUpdate/ExecuteDelete with branch-specific setter API | P0 | 8, 9, 10 | SQL/result tests for filters/null/concurrency predicates/counts; unsupported shapes fail clearly | Verified — OFFLINE, LIVE |
| QRY-10 | Translation failure contract: unsupported expressions preserve EF translation errors; no silent client predicate evaluation | P0 | 8, 9, 10 | Negative translation tests for unsupported string/collection/function/grouping shapes | Verified — OFFLINE, QUERY |
| QRY-11 | `EF.Functions.Like` and SQL `LIKE ... ESCAPE` pattern translation | P0 | 8, 9, 10 | SQL/result tests for `%`/`_`/escape/null/case behavior; A uses inert `chr(1)` escape | Verified — OFFLINE, LIVE |
| QRY-12 | `EF.Functions.Collate` translation with mode-quoted collation identifiers (for server-supported collations such as `C`) | P1 | 8, 9, 10 | Mode-specific SQL assertions; live predicate and `ExecuteUpdate` with `COLLATE "C"`; unknown server collations surface server errors | Verified — OFFLINE, LIVE |
| QRY-13 | `HasDbFunction` scalar/schema-qualified database function mapping in projections and predicates | P1 | 8, 9, 10 | Unit SQL assertion; live SQL function creation, schema-qualified projection and predicate in PG/A/B/C/D; stored-procedure mapping is UPD-05 and routine scaffolding is DES-04 | Verified — OFFLINE, LIVE |
| UPD-01 | INSERT and generated values: defaults, serial/bigserial keys, client generators, explicit generators for non-integer keys, `RETURNING`, multi-entity saves | P0 | 8, 9, 10 | Per-mode insert/returning/key SQL and live CRUD/defaults/generated-key readback | Verified — OFFLINE, LIVE |
| UPD-02 | UPDATE/DELETE and concurrency: original values in WHERE, optimistic tokens, affected-row/`RETURNING`, `DbUpdateConcurrencyException` | P0 | 8, 9, 10 | SQL/functional tests for hit/miss/null tokens/generated-value refresh and exception entries | Verified — OFFLINE, LIVE |
| UPD-03 | SaveChanges orchestration: dependency ordering, relationship fixup, graph inserts/updates/deletes, failure rollback and inner-exception preservation | P0 | 8, 9, 10 | Parent/child/many-to-many/orphan/mixed graph tests; unique/check failure wraps connector exception and rolls back | Verified — OFFLINE, LIVE |
| UPD-04 | Opt-in modification batching (`MaxBatchSize`) and Connector `ReWriteBatchedInserts` compatibility | P1 | 8, 9, 10 | Option validation; batched multi-command SaveChanges reads back all generated keys and persists rows with rewrite off/on across all modes; default remains one command | Verified — OFFLINE, LIVE |
| UPD-05 | EF stored-procedure `InsertUsingStoredProcedure`/`UpdateUsingStoredProcedure`/`DeleteUsingStoredProcedure` mapping and mode-aware `CALL` SQL generation, including output key/rows-affected parameters | P1 | 8, 9, 10 | Unit model metadata assertions for input/output/original/rows-affected parameters; live PG/A/B/C/D insert (generated key), update, delete and rows-affected output plus table scaffolding beside procedures; B single-query wrapper output strings normalized in the modification batch | Verified — OFFLINE, LIVE |
| UPD-06 | EF bulk-copy extension API `DbContext.BulkCopy`/`BulkCopyAsync<TEntity>` over Connector's public binary COPY | P1 | 8, 9, 10 | Mapped entity table/column identifiers, nulls and type-mapped values; live 3-row copy, readback and transaction rollback in PG/A/B/C/D; generated `OnAdd`/`OnAddOrUpdate` keys and shadow/owned/graph shapes are outside this direct scalar-table API | Verified — LIVE |
| TXN-01 | Transactions/savepoints: explicit/implicit transactions, UseTransaction, savepoint create/rollback/release, isolation pass-through, cancellation and reuse | P0 | 8, 9, 10 | Commit/rollback/savepoint/ownership/cancellation cleanup tests; only proven isolation levels claimed | Verified — LIVE |
| TXN-02 | Retry execution strategy: EnableRetryOnFailure, transient SQLSTATE/connection classification, additional-code validation, no retries for cancellation/unknown commit/migration/schema operations | P0 | 8, 9, 10 | Injected and real server failures; 40001/57P01 retry, non-retryable/cancellation boundaries and option validation | Verified — OFFLINE, LIVE |
| TXN-03 | Local ambient transaction enlistment (`TransactionScope`) through Connector; distributed promotion unsupported | P1 | 8, 9, 10 | Live local TransactionScope commit/rollback and EF save/query; distributed promotion documented unsupported | Verified — LIVE |
| SCH-01 | Database creator/existence checks: CanConnect, database/object existence, documented destructive EnsureDeleted | P0 | 8, 9, 10 | Offline creator SQL/flow; live missing/auth/permission/network distinction; dedicated EnsureDeleted drop/idempotency | Verified — OFFLINE, LIVE |
| SCH-02 | EnsureCreated/table creation script: tables, columns, primary/foreign/unique constraints, indexes and supported sequences | P0 | 8, 9, 10 | Script object-family assertions and live create/idempotent/drop checks; model schema provisioning is owned by SCH-03 | Verified — OFFLINE, LIVE |
| SCH-03 | Automatic database and model-schema creation through `EnsureCreated`/`CreateTables`: `CREATE DATABASE ... OWNER <connection user> DBCOMPATIBILITY '<provider mode>'` plus missing model schemas | P0 | 8, 9, 10 | Live PG DBA fixture creates and drops a missing database with a missing schema and tables (`LIVE_AUTO_PROVISION_OK`); non-privileged users fail with server SQLSTATE 42501 rather than a silent fallback; active connections still require normal destructive-drop handling | Verified — LIVE |
| MIG-01 | Migrations SQL generator: create/drop/rename tables, columns, constraints, indexes, sequences, comments, raw SQL and authorized schema drop | P0 | 8, 9, 10 | Per-operation/per-mode SQL assertions and live apply/rollback cycle | Verified — OFFLINE, LIVE |
| MIG-02 | Migrations history/application: history table SQL/scripts, applied queries/inserts, migrator apply/rollback and pending-model behavior | P0 | 8, 9, 10 | Per-mode history SQL, live apply/list/rollback and pending-model rejection | Verified — OFFLINE, LIVE |
| MIG-03 | Migration concurrency: EF9/10 transaction-scoped exclusive history-table lock; EF8 external serialization contract | P0 | 8, 9, 10 | Live concurrent lock waits/fails cleanly and releases on commit/rollback/error | Verified — OFFLINE, LIVE |
| MIG-04 | Idempotent migration scripts and CLI script/bundle generation | P1 | 8, 9, 10 | `dotnet ef migrations script --idempotent` SQL assertions and live apply/double-apply | Verified — LIVE, CLI |
| MIG-05 | Sequences/value generation: sequence DDL baseline, explicit sequence-backed values, optional HiLo (`UseHiLo`, default block 10) | P1 | 8, 9, 10 | Create/alter/drop and sequence-backed key rollback tests; HiLo contiguous block, rollback gap preservation, cross-context and concurrent allocation | Verified — OFFLINE, LIVE |
| MIG-06 | `HasData` migration operations: InsertData, UpdateData, DeleteData and seed row differences | P0 | 8, 9, 10 | SQL and live initial seed/update/delete/idempotent repeat/rollback | Verified — OFFLINE, LIVE |
| MIG-07 | Runtime seeding hooks `UseSeeding`/`UseAsyncSeeding` and EF9+ initialization behavior | P1 | 9, 10 | Async/sync EnsureCreated live; cancellation/error rollback; EF8 not applicable | Verified — LIVE |
| DES-01 | Design-time services/provider configuration generation across modes; no internal type leakage | P0 | 8, 9, 10 | Design-time resolution/configuration compile tests; per-mode CLI migration sample and live apply | Verified — OFFLINE, LIVE, CLI |
| DES-02 | Reverse engineering/scaffolding across modes: tables/views/scalars/keys/indexes/defaults/sequences; serial/nextval round trip; unsupported type reporting | P0 | 8, 9, 10 | Live `dotnet ef dbcontext scaffold` produces compilable models in PG/A/B/C/D; filtering/warnings tested | Verified — OFFLINE, CLI |
| DES-03 | Compiled models: design-time `dbcontext optimize` generation, compile, runtime load and query | P1 | 8, 9, 10 | Generated model compiles/loads/queries with provider annotations/value generation/type mappings | Verified — OFFLINE |
| DES-04 | Stored-procedure/function scaffolder extension reading `pg_proc` via public Connector APIs and emitting C# routine signatures: compilable scalar `HasDbFunction` mappings for input-only functions and entity-mapping templates/comments for procedures and OUT parameters | P1 | 8, 9, 10 | Live PG/A/B/C/D catalog reads procedure names/kinds/parameter directions and types and emits expected model code; EF entity INSERT/UPDATE/DELETE mappings remain explicit because the relational scaffolding model has no routine/entity association | Verified — LIVE |
| DIAG-01 | Diagnostics/safety: EF logging with sensitive data off by default, error chain preservation, DbUpdateException entries, concurrency events, interceptors and cancellation | P0 | 8, 9, 10 | Default/sensitive log checks, sync/async interceptor and SQLSTATE chain tests; no credential leakage | Verified — LIVE |
| PKG-01 | Package contract: Sharp.OpenGauss.EntityFrameworkCore, net10.0 asset, bounded EF dependency and exact Connector pin, README/symbols | P0 | 8, 9, 10 | `.nupkg` shape/TFM/EF range/Connector version/README/symbols; no extra assets/project references | Verified — PACKAGE |
| PKG-02 | Offline unit/functional suite covering options, SQL, mappings, query/write orchestration and error paths | P0 | 8, 9, 10 | Default solution Release tests pass on Windows and Linux; tests never access a real database | Verified — OFFLINE, CI (Windows/Linux GitHub Actions branch run 51527514881 and tag run 51532005014) |
| PKG-03 | Official Relational specification tests matching the branch EF major, selected families and documented skips | P0 | 8, 9, 10 | Selected offline families pass in default CI; query-spec families count under live acceptance; skips recorded | Verified — OFFLINE, QUERY, CI (Windows/Linux GitHub Actions branch run 51527514881 and tag run 51532005014) |
| PKG-04 | Isolated PackageConsumer: restore from local feed plus public NuGet and run minimal CRUD/transaction/migration | P0 | 8, 9, 10 | On tag workflow, isolated consumer restores packed provider and executes; no project-reference leak | Verified — PACKAGE (tag run `51532005014` isolated consumer passed PG/A/B/C/D against the tagged artifact; local offline/live consumer 5/5 modes) |
| PKG-05 | CI/CD workflow: Windows/Linux matrix, SDKs, Release build/test, pack, package-shape, version/tag/branch checks, protected publish job | P0 | 8, 9, 10 | Branch PR/push CI passes; invalid tags fail; publish wiring verified without unauthorized publish | Verified — CI (Windows/Linux branch run `51527514881` and tag run `51532005014` verify+publish passed), LOCAL CI (YAML/version/tag rules validated) |
| PKG-06 | Live acceptance suite/environment record: openGauss 7.0.0 LTS PG/A/B/C/D profiles for types, queries, concurrency, transactions, migrations, reverse engineering and retry | P0 | 8, 9, 10 | Opt-in live matrix records environment/counts per mode, cleans authorized objects, and supplies all required live evidence | Verified — LIVE |
| PKG-07 | ToolingConsumer: isolated `dotnet ef migrations add/script/database update` and `dbcontext scaffold` using packed provider | P1 | 8, 9, 10 | Per-branch isolated CLI produces/applies/rolls back/scaffolds compilable context; versions recorded | Verified — CLI |
| PKG-08 | Documentation set: root/package README, architecture, feature/gap inventory, progress, repository rules, install/version/mode guidance and limitations | P0 | 8, 9, 10 | Docs list install, versions/TFMs, supported modes, unsupported/gaps, examples and current verification; links/secrets verified | Verified — DOCS |
| PKG-09 | Release execution: branch gate checklist, tag creation and NuGet publish only after explicit authorization | P0 | 8, 9, 10 | Release checklist complete; stable tag passes CI; published package matches verified artifact; no unauthorized publish | Verified — RELEASE (tag `v10.0.0` at `78b7ce3`; run `51532005014` attempt 3 verify+publish passed; `10.0.0` published on NuGet; published entries/hashes match tag artifact plus NuGet `.signature.p7s`) |

## 3. Release Gate Mapping

| Gate | Required features | EF10 state |
| --- | --- | --- |
| M1 EF10 vertical slice | CFG, CON, MOD-01 minimum, SQL, MAP, QRY-01 minimum, UPD-01, PKG-01/02/04 | Offline tests/package/CLI generate-only/sample dry-run, live provider/query/consumer/CLI/samples, clean-clone release walkthrough, Windows/Linux CI run `51527514881` and tag run `51532005014` verify+consumer+publish passed |
| M2 EF9/EF8 vertical slices | Same minimum slice on the other branches | Released at `9.0.0`/`8.0.0` from tags `v9.0.0`/`v8.0.0`; independently verified on `efcore/9.0` and `efcore/8.0` with branch-local walkthrough, Windows/Linux CI and tag runs `51532005359`/`51532004258` |
| M3 All-branch core complete | All P0 features on all three branches | EF10, EF9 and EF8 core implemented, independently verified and published; all three tag workflows passed verify+consumer+publish |
| M4 Real-database acceptance | CON-02, MOD-01, MAP-01..05, QRY-01..11, UPD-01..03, TXN-01/02, SCH-01/02, MIG-01..03, MIG-06, DES-01/02, DIAG-01, PKG-06 | EF10 passed on PG/A/B/C/D, including clean-clone base-fixture walkthrough on 2026-12-24 |
| M5 Release readiness | All P0 verified on branch, P1 features verified or explicitly deferred, PKG-08/09 satisfied | Complete for `10.0.0`: all P0 verified on branch, P1 verified or explicitly deferred, PKG-04/PKG-08/PKG-09 verified; package published on NuGet and content-matched to the tag artifact |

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
| Precompiled queries, Native AOT, trimming | **Explicitly deferred at user request:** official EF Core 10 precompiled/AOT tooling and Connector trim metadata are still unstable/incomplete (Connector docs mark Native AOT/trimming temporarily not done and composite mapping not trimming-safe); compiled models are supported. | EF stable APIs and Connector AOT/trim metadata plus publish/trim runtime tests in every mode. |
| Multiplexing with EF | Connector/EF transaction contract conflict; provider rejects `Multiplexing=true` in every mode. | EF exposes a supported multiplexing contract and Connector proves transaction/state isolation. |

### EF Core 10 reference check and driver boundary (2026-12-24)

- **No maintained official openGauss EF Core 10 provider exists to mirror.**
  `OpenGauss.EntityFrameworkCore.*` and `github.com/opengauss/efcore.pg` return 404; the
  only openGauss EF package on NuGet is third-party `Ericc.EntityFrameworkCore.OpenGauss`
  2.0.0, targeting `net6.0`/EF Core 6.0.22. EF Core 10 references are PostgreSQL-only
  `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4 (multiranges, NetTopologySuite plugin
  10.0.4, NodaTime plugin 10.0.4 and `xmin` concurrency tokens) and
  `HuaweiCloud.EntityFrameworkCore.GaussDB` 0.0.1 for `net10.0`/EF Core 10.0.0, whose
  source contains GaussDB multirange/NetTopologySuite/NodaTime mappings but targets
  GaussDB and its own driver; no matching EF10 plugin packages are published on NuGet.
- **Fixed-server facts keep the deferred decisions unchanged.** openGauss 7.0.0 has no
  multirange types (`42704`) and no PostGIS extension (`42883`); EF Core 10
  NativeAOT/precompiled queries remain experimental and provider-dependent, and
  Connector 0.2.2 marks Native AOT/trimming as not a target. A PostgreSQL/GaussDB
  feature is not an openGauss provider requirement until the fixed server and Connector
  expose it and live acceptance is possible.
- **NodaTime non-UTC offsets are a provider-normalized boundary, not a Connector gap.**
  `timestamptz` stores a UTC instant; the provider converts non-UTC
  `DateTimeOffset`/`OffsetDateTime`/`ZonedDateTime` values to UTC before calling
  Connector for scalar parameters, literals and supported arrays. Connector's NodaTime
  plugin accepts only UTC offsets for `timestamptz`, matching Npgsql 10.0.4's NodaTime
  converters, which reject non-zero offsets. No Connector change is requested; direct
  ADO.NET callers normalize to UTC as documented.

## 5. Maintenance Rules

- Feature IDs are stable and never reused for different behavior; split or broaden a
  feature only with a design update.
- Each EF branch evaluates features independently. EF8/EF9 results cannot be inferred from
  EF10.
- A feature with no live dependency may be `Verified` from offline evidence; features whose
  acceptance requires live evidence need recorded live runs.
- Deferred capabilities are not counted in feature totals or milestone percentages.
  Reopening one requires the reopen condition above and a design update.
- Update only the owning document; raw logs stay under ignored `artifacts/`. Never report
  a skipped or unexecuted check as a pass.
