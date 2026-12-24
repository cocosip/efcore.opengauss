# efcore.opengauss Design Document

| Item | Value |
| --- | --- |
| Status | Design baseline v1.6 (EF Core 8 ported and live-verified in PG/A/B/C/D; EF8 remote CI/release pending; EF9 implemented and live-verified with remote CI/release pending; EF10 passed remote CI with release pending) |
| Date | 2026-12-24 |
| Goal | EF Core providers for openGauss 7.0.0 LTS across PG/A/B/C/D compatibility modes in one provider per EF major, built on public `OpenGaussConnector` APIs |
| Scope/status | [Feature inventory](efcore-opengauss-feature-inventory.md) owns features, evidence and deferred capabilities |
| Current evidence | [Development progress](efcore-opengauss-development-progress.md) owns results and release gates |

## 1. Goals and Scope

### 1.1 Goals

- Ship `Sharp.OpenGauss.EntityFrameworkCore` with `UseOpenGauss(...)` as the public entry
  point, targeting `net8.0` on `efcore/8.0` and independent `net9.0`/`net10.0` branches
  (EF Core 9 implemented and live-verified on `efcore/9.0`; EF Core 10 implemented and
  remote-CI verified on `efcore/10.0`).
- Use the standard EF Core relational pipeline for modeling, common LINQ queries, writes,
  transactions/savepoints, schema creation, migrations and reverse engineering.
- Support the Connector-exposed openGauss compatibility modes **PG, A, B, C and D** in one
  provider package and version branch. Mode is a configuration value, never a separate
  project/branch/package.
- Depend on `OpenGaussConnector` through its public API only. Do not depend on or wrap the
  Npgsql EF provider and do not implement protocol, authentication/TLS, pooling or wire
  codecs in this repository.
- Follow the `efcore.oceanbase` conventions for repository layout, central package
  management, ignored outputs, test layers, documentation ownership and CI.

### 1.2 First-Release Acceptance Criteria

- The default solution builds and tests in Release **offline**; live tests are explicit
  opt-in and require externally supplied connection strings.
- For each implemented branch, every compatibility mode has provider, SQL/type, query,
  write, transaction, migration and reverse-engineering evidence on openGauss 7.0.0 LTS.
- The package contains only the branch TFM asset, an EF Core dependency bounded to the
  matching major and the exact pinned `OpenGaussConnector [0.2.2]`. An isolated consumer
  restores only the packed artifact plus public NuGet and passes.
- Known unsupported features and unverified environments are documented in the
  [feature inventory](efcore-opengauss-feature-inventory.md). Skipped or unexecuted tests
  are never reported as passes.
- Push/tag/publish requires explicit user authorization and passing branch/tag CI.

### 1.3 Non-Goals and Confirmed Boundaries

The [inventory deferred table](efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features)
is the single complete list of missing capabilities, their cause and reopening conditions.
It includes multiranges, PostGIS, precompiled/AOT/trimming, multiplexing and deployments
outside the fixed scope. Built-in ranges, `Collate`, HiLo, `OpenGaussDataSource`, opt-in
NodaTime, opt-in batching, JSON-backed jagged arrays, native enum/composite/domain
mappings, the stored-procedure/function scaffolder extension, EF bulk copy over Connector
COPY and automatic database/schema creation in `EnsureCreated` are implemented and
tracked in the inventory.

Confirmed limitations of the fixed openGauss 7.0.0 target:

- `rowversion` has no openGauss column type.
- Temporal precision is limited to `0..6`; precision 7/12 tests are not supported.
- In B mode, savepoint names containing a backtick are rejected by the server because
  doubled-backtick identifiers are not accepted; the Connector surfaces a clear
  `NotSupportedException`.
- Only single-node openGauss 7.0.0 in PG/A/B/C/D is in acceptance scope. openGauss 6.0.6,
  HA/primary-standby, distributed transactions, other modes and cross-branch binaries are
  unverified/not claimed.

## 2. Constraints and Verified Facts

- The provider references only public `OpenGaussConnector` APIs. It must not use
  `OpenGaussConnector.Internal.*`, reflection over connector internals or
  `InternalsVisibleTo`.
- `OpenGaussConnector` owns connections, commands, parameters, readers, transactions,
  pooling, TLS and low-level codecs. The provider owns EF options/services, models, type
  mappings, SQL generation, translation, update orchestration, migrations, reverse
  engineering and object ownership.
- Npgsql/`Npgsql.EntityFrameworkCore.PostgreSQL` are reference material only and are not
  runtime dependencies.
- EF major branches do not share compiled artifacts or use multi-targeting/`#if` to fake
  support. Each branch owns its project tree, dependencies and evidence.
- openGauss reports `server_version` 9.2.4, which hides PostgreSQL feature gates. Use the
  Connector's public version/mode properties, never that number, to choose behavior.
- Passwords, connection strings and User Secrets never appear in tracked files or logs.
  Real-database tests are opt-in and use only authorized, cleanable objects.

## 3. Key Decisions

| ID | Decision | Choice and rationale |
| --- | --- | --- |
| D1 | Provider construction | Build an EF relational provider directly over public `OpenGaussConnector` APIs. Wrapping the Npgsql provider would add incompatible types and hide openGauss behavior. |
| D2 | Version isolation | Use long-lived `efcore/10.0`, `efcore/9.0` and `efcore/8.0` branches, each targeting its matching TFM/EF major. Port feature groups deliberately; never merge one version's source into another. |
| D3 | Compatibility mode | Support PG/A/B/C/D together. Derive an explicit mode from configured settings or `CompatibilityMode(mode)`, default to PG, and after open require the Connector-resolved mode to match; reject mismatches/unknown modes and close provider-created connections. Mode is part of service-provider hashing. |
| D4 | Package and names | Default package `Sharp.OpenGauss.EntityFrameworkCore` (prefix property `OpenGaussPackagePrefix`), assembly/root namespace `OpenGauss.EntityFrameworkCore`, public `UseOpenGauss`/`IsOpenGauss` extensions in `Microsoft.EntityFrameworkCore`. Confirm the NuGet ID before publishing. |
| D5 | Identity keys | Use `serial`/`bigserial`/`smallserial` and `RETURNING` readback for supported generated integer keys. Identity syntax is not required for the first release. |
| D6 | Write batching | Default to one command per modification batch (`MaxBatchSize=1`) for deterministic key readback, row counts and error attribution. `MaxBatchSize(n)` is opt-in; the batch consumes multiple result sets and is compatible with Connector `ReWriteBatchedInserts=true`. |
| D7 | Default schema | Never hardcode `public`; emit unqualified objects for configured `search_path`, use the mode's quote style for explicit schemas and migration history, and include mode in caching where it affects annotations. |
| D8 | Temporal values | `timestamp without time zone` values are `Unspecified`; timestamptz accepts UTC `DateTime` and `DateTimeOffset`. Nonzero DateTimeOffset offsets are normalized to the same UTC instant for scalar, literal and one-dimensional array paths. Never change session timezone implicitly. |

### 3.1 Public Identity and Namespaces

| Surface | Contract |
| --- | --- |
| NuGet package ID | `Sharp.OpenGauss.EntityFrameworkCore` by default (`$(OpenGaussPackagePrefix).OpenGauss.EntityFrameworkCore`) |
| Assembly / root namespace | `OpenGauss.EntityFrameworkCore` |
| Provider name / invariant | `OpenGauss.EntityFrameworkCore`; used by `Database.IsOpenGauss()` |
| Entry-point namespace | `Microsoft.EntityFrameworkCore` for `UseOpenGauss(...)` and `IsOpenGauss()` |
| Options builder namespace | `OpenGauss.EntityFrameworkCore.Infrastructure` for `OpenGaussDbContextOptionsBuilder` |
| Design-time namespace | `OpenGauss.EntityFrameworkCore.Design` |
| Implementation namespaces | `Internal`, `Storage`, `Query`, `Update`, `Migrations`, `Metadata`; internal unless an EF extension point requires public visibility |

Public entry points accept a non-empty connection string or a caller-supplied
`OpenGaussConnection`, with an optional options callback:

```csharp
public static DbContextOptionsBuilder UseOpenGauss(
    this DbContextOptionsBuilder optionsBuilder,
    string connectionString,
    Action<OpenGaussDbContextOptionsBuilder>? openGaussOptionsAction = null);

public static DbContextOptionsBuilder UseOpenGauss(
    this DbContextOptionsBuilder optionsBuilder,
    DbConnection connection,
    Action<OpenGaussDbContextOptionsBuilder>? openGaussOptionsAction = null);

public static bool IsOpenGauss(this DatabaseFacade databaseFacade);
```

Generic `DbContextOptionsBuilder<TContext>` overloads mirror the builder shapes. The
`DbConnection` overload rejects anything that is not an `OpenGaussConnection`.

## 4. Repository Layout, Branches and Engineering Conventions

### 4.1 Layout

```text
.github/workflows/ci-cd.yml
Directory.Build.props
Directory.Packages.props
OpenGauss.EntityFrameworkCore.slnx
README.md
docs/
  README.md
  efcore-opengauss-design.md
  efcore-opengauss-development-progress.md
  efcore-opengauss-feature-inventory.md
  repository-guidelines.md
src/OpenGauss.EntityFrameworkCore/
tests/
  OpenGauss.EntityFrameworkCore.UnitTests/
  OpenGauss.EntityFrameworkCore.FunctionalTests/
  OpenGauss.EntityFrameworkCore.SpecificationTests/
  OpenGauss.EntityFrameworkCore.QuerySpecificationTests/   # opt-in live, outside default solution
  OpenGauss.EntityFrameworkCore.LiveTests/                # opt-in live
  OpenGauss.EntityFrameworkCore.PackageConsumer/          # isolated packed consumer
samples/
  OpenGaussProviderFeatureProbe/
  OpenGaussProviderValidation/
```

`OpenGauss.EntityFrameworkCore.slnx` includes only the provider plus unit, functional and
offline specification projects. Live tests, query specs and package consumers are outside
the default solution so default CI needs no database or newly packed package.

### 4.2 Conventions

- Line endings are LF (`.gitattributes`), with CRLF only for `*.bat`/`*.cmd`; build outputs,
  packages, `artifacts/`, `bin/`, `obj/`, `TestResults/`, local secrets and IDE state stay
  ignored.
- `Directory.Build.props` defines nullable enabled, implicit usings disabled, warnings as
  errors, deterministic builds and the branch `TargetFramework`/`LangVersion`.
- `Directory.Packages.props` uses central package management. EF Core dependencies are
  bounded to the matching major; `OpenGaussConnector` is exact-pinned to `[0.2.2]`.
- Test projects are non-packable and reference the provider by `ProjectReference` in the
  default solution. `PackageConsumer` and CLI tooling consumers restore only the packed
  package plus public NuGet, never the provider or Connector project.

### 4.3 Branch and Version Matrix

| EF Core | Branch | Package line | TFM / C# | EF dependency | Connector | State |
| --- | --- | --- | --- | --- | --- | --- |
| 10 | `efcore/10.0` | `10.y.z` (current `10.0.0`) | `net10.0` / latest | `[10.0.0, 11.0.0)` | `[0.2.2]` | Implemented; local and Windows/Linux CI verified; tag/publish pending |
| 9 | `efcore/9.0` | `9.y.z` (current `9.0.0`) | `net9.0` / 13.0 | `[9.0.0, 10.0.0)` | `[0.2.2]` | Implemented; offline + live PG/A/B/C/D provider/query-spec/package/CLI/samples verified; remote CI and release pending |
| 8 | `efcore/8.0` | `8.y.z` (current `8.0.0`) | `net8.0` / 12.0 | `[8.0.0, 9.0.0)` | `[0.2.2]` | Implemented; offline + live PG/A/B/C/D provider/query-spec/package/CLI/samples verified; remote CI and release pending |

`master` is the documentation/shared-policy baseline; `dev` is reserved for the next EF
major (11). A release tag `vX.Y.Z` must equal `v<Version>` on the matching branch and pass
tag CI. No tag/push/publish occurs without explicit authorization.

### 4.4 CI Gates

- Push/PR to `master` or `efcore/**`: Windows and Linux, Release build/test of the default
  solution, pack and package-shape verification; non-tag versions are prerelease and never
  published.
- Packed consumers use a local feed containing only the newly packed provider plus public
  NuGet and prove no project-reference leak. `ToolingConsumer` separately exercises
  `dotnet ef` migration/scaffold flows.
- Live tests never run in default CI; they are explicit commands with external secrets and
  authorized cleanup.
- Tag verification runs on Windows, packs, runs the isolated consumer and a separate
  protected publish job publishes via NuGet Trusted Publishing/OIDC after repository
  configuration and explicit authorization.

## 5. Provider Architecture

### 5.1 Responsibilities

| Layer | Owns | Does not own |
| --- | --- | --- |
| Provider (this repository) | EF options/services, connection ownership/validation, type mappings, SQL/identifiers, query translation, writes/concurrency, transactions, DDL/migrations, reverse engineering, diagnostics | Wire protocol, auth/TLS, pooling, low-level codecs, native transactions |
| OpenGaussConnector | `DbConnection`/`DbCommand`/`DbDataReader`/`DbTransaction`, connection strings, parameter rewriting, type handlers, catalog/read primitives | EF models, LINQ translation, migration DDL, EF caching/services |
| openGauss server | SQL/type system, constraints, indexes, DDL, transactions, permissions, `search_path` | Client-side change tracking and EF metadata |

### 5.2 Source Map

| Path | Responsibility |
| --- | --- |
| `MicrosoftEntityFrameworkCoreExtensions.cs`, `OpenGaussDatabaseFacadeExtensions.cs` | Public `UseOpenGauss` overloads and `Database.IsOpenGauss()` |
| `Infrastructure/OpenGaussDbContextOptionsBuilder.cs`, `Internal/OpenGaussOptionsExtension.cs` | Immutable provider options, mode propagation, service registration and cache hashing |
| `Storage/OpenGaussRelationalConnection.cs` | Connection creation/ownership, open/close, mode/multiplexing validation and failure cleanup |
| `Storage/OpenGaussTypeMappingSource.cs`, `OpenGaussScalarTypeMapping.cs`, `OpenGaussRangeTypeMapping.cs`, `OpenGaussMultidimensionalArrayTypeMapping.cs`, `OpenGaussNodaTimeTypeMapping.cs`, `OpenGaussJsonTypeMapping.cs`, `OpenGaussPrimitiveCollectionTypeMapping.cs`, `OpenGaussIntTypeMapping.cs` | CLR/store mappings, parameter configuration, literal generation, built-in ranges, rectangular multidimensional arrays, NodaTime scalars, JSON structural/scalar mappings, primitive arrays and integer mapping; EF8 compiled models require the public `OpenGaussIntTypeMapping`/`OpenGaussScalarTypeMapping` mappings to expose public static `Default` |
| `Storage/OpenGaussSqlGenerationHelper.cs` | Mode-aware identifier quoting, schema qualification and `@pN` parameter placeholders |
| `Query/OpenGaussQuerySqlGenerator.cs`, translators and visitors | Query SQL, mode-specific arithmetic/bitwise/parentheses, LIKE/string/math/temporal translations, raw SQL/materialization |
| `Update/OpenGaussUpdateSqlGenerator.cs`, `OpenGaussModificationCommandBatchFactory.cs` | INSERT/UPDATE/DELETE, `RETURNING`, concurrency predicates, single-command batches, stored-procedure `CALL` generation |
| `Storage/OpenGaussDatabaseCreator.cs` | Existence/`CanConnect`, `EnsureCreated`/`EnsureDeleted` (maintenance connection resolved in `Auto` mode) |
| `Migrations/OpenGaussHistoryRepository.cs`, `OpenGaussMigrationsSqlGenerator.cs` | History table, transaction-scoped migration lock, migration DDL, idempotent scripts |
| `Metadata/` | Conventions, annotations, provider validators and value-generation conventions |
| `Design/OpenGaussDesignTimeServices.cs`, model factory and code generator | Design-time services, reverse engineering and scaffolding through public catalog APIs |
| `Storage/OpenGaussRetryingExecutionStrategy.cs` | Transient detection (including `57P01`), SQLSTATE validation and retry behavior |
| `ValueGeneration/` | HiLo sequence generator/selector and shared block state |

Keep private helpers instead of single-implementation interfaces. Add provider classes only
where SQL, type mapping, conventions, DDL or catalog behavior actually differs.

### 5.3 Options and Connection Lifecycle

- Null/empty/whitespace connection strings and non-`OpenGaussConnection` `DbConnection`
  values fail immediately. String overloads create provider-owned connections; caller
  connections remain caller-owned and are opened/closed as EF requires, never rewritten or
  disposed by the provider.
- Modes are `PG`, `A`, `B`, `C` and `D`; `Auto` is never accepted as the provider SQL mode.
  After open, the Connector-resolved mode must match the configured mode or the provider
  throws and closes any connection it created. `Multiplexing=true` is rejected in every
  mode without rewriting caller settings.
- `CommandTimeout`, `EnableRetryOnFailure`, migrations assembly/history table,
  `UseQuerySplittingBehavior` and `UseRelationalNulls` flow through EF options. Repeated
  `UseOpenGauss` calls replace provider options while preserving unrelated EF extensions.
- `UseNodaTime(bool)` is opt-in and included in the service-provider key. When enabled,
  every physical connection open applies the public `OpenGaussConnector.NodaTime`
  resolver (Connector connection-specific mappings reset on close).
- `UseOpenGauss(OpenGaussDataSource, ...)` accepts a caller-owned Connector data source.
  Connections come from that data source's pool; the provider disposes connections but
  never disposes the data source. Mode is derived from `dataSource.ConnectionString`.
- Failure cleanup releases provider-created connections/readers/transactions; caller-owned
  objects remain usable. Singleton services hold configuration only.

### 5.4 Default Type Mappings

| CLR type | Default store type | Rules and boundaries |
| --- | --- | --- |
| `bool` | `boolean` | Explicit parameter type; typed null |
| `byte`, `sbyte`, `short` | `smallint` | Range validation |
| `ushort`, `int` | `integer` | Unsigned range validation |
| `uint`, `long` | `bigint` | — |
| `ulong` | `numeric(20,0)` | Never silently map to signed bigint |
| `float`, `double` | `real`, `double precision` | Non-finite behavior follows tested Connector behavior |
| `decimal` | `numeric` | `HasPrecision(p,s)` emits `numeric(p,s)`; precision/scale tested |
| `string` | `text` | Max length → `character varying(n)`, fixed length → `character(n)`; UTF-8 profile |
| `byte[]` | `bytea` | No fake binary length constraint |
| `Guid` | `uuid` | Connector parameter conversion |
| `DateTime` | `timestamp without time zone` | Default requires `Unspecified`; explicit timestamptz uses UTC/validated Kinds |
| `DateTimeOffset` | `timestamp with time zone` | Nonzero offset normalized to UTC; materialized values are UTC |
| `DateOnly`, `TimeOnly` | `date`, `time without time zone` | .NET 8+ types; A-mode DateOnly uses timestamp mapping |
| `TimeSpan` | `interval` | Range/negative values follow tested Connector behavior |
| `OpenGaussRange<int/long/decimal/DateTime>` | `int4range`, `int8range`, `numrange`, `tsrange`; explicit `daterange`/`tstzrange` via `HasColumnType` | Bounds/infinity/empty/null/equality; parameters/literals live-tested; multiranges absent on openGauss 7.0.0 |
| `enum` | Underlying integer mapping by default; explicit native enum via `MapEnum<TEnum>` + `HasColumnType` | Native labels follow Connector's public type mapper/name translator; types must exist before a mapped context opens |
| `T[,]` rectangular CLR arrays | Element store type + `[]` | Rank-2 arrays stored as one openGauss array; parameter/literal/null elements and DDL live-tested; jagged arrays use the JSON-backed mapping and rectangular rank-3+ arrays are not claimed |
| `T[][]` and nested jagged arrays (except `byte[][]`) | `jsonb` by default, or explicit `json`/`jsonb` | Provider JSON serializer preserves inner lengths including empty arrays; whole-value CRUD/update live-tested; SQL element translation is not claimed. `byte[][]` stays native `bytea[]` |
| Native enum, composite and domain values | `gaussdb.type_name` via `HasColumnType` | Provider options `MapEnum`, `MapComposite`, `MapDomain`; Connector public `TypeMapper` is configured after `ReloadTypes()` on each open; whole composite round-trips, fields are not decomposed into SQL |
| NodaTime `Instant`, `LocalDate`, `LocalTime`, `LocalDateTime`, `OffsetTime`, `OffsetDateTime`, `ZonedDateTime`, `Duration`, `Period` | `timestamptz`/`timestamp`/`date`/`time`/`timetz`/`interval` per plugin | Opt-in `UseNodaTime`; public plugin resolver applied on each open; UTC normalization for timestamp values; A-mode `LocalDate` uses timestamp conversion |
| JSON/JSONB scalar string, `JsonElement` structural JSON, `OwnsOne(...).ToJson()` and `OwnsMany(...).ToJson()`/primitive collections | `json`/`jsonb` (collections extracted as `jsonb_array_elements`) | `OpenGaussJsonStringTypeMapping`/`OpenGaussStructuralJsonTypeMapping`, collection JSON reader/writers (`JsonCollectionReaderWriter<,,>`/`JsonNullableStructCollectionReaderWriter<,,>` on EF8), `jsonb_array_elements` lateral translation and `jsonb_set` partial updates live-tested in PG/A/B/C/D |
| `char`, rectangular rank-3+ arrays, multiranges, spatial/custom types | Not claimed | Must fail clearly or remain explicitly unsupported; no textual coercion |

Simple one-dimensional primitive arrays (including enum arrays and `DateTimeOffset[]`) and
rectangular rank-2 multidimensional arrays (`T[,]`) are mapped and live-tested. Jagged
`T[][]` arrays other than `byte[][]` use a provider JSON payload with lossless
flatten/unflatten of inner lengths; `byte[][]` remains a native `bytea[]`. Rank-3+ arrays
remain unsupported. Every parameter carries an explicit `DbType`/`DataTypeName` and
`DBNull.Value` when null; `HasConversion` composes with underlying mappings; unknown/
extension store types fail during model validation or mapping. Complex model mapping shapes
(TPT/TPC, table splitting, complex types, TPH, relationships, owned types) are supported
with their own model/DDL/query/CRUD tests as recorded in the inventory.
JSON owned objects and collections use the structural JSON mapping, collection JSON
reader/writers, lateral `jsonb_array_elements` table translation and `jsonb_set` partial
updates; scalar/schema-qualified `HasDbFunction` mapping is handled by EF relational
function translation, and stored-procedure CALL mapping is covered below; the
`OpenGaussStoredProcedureScaffolder` design-time extension reads `pg_proc` metadata and
emits routine signatures/templates.
EF stored-procedure mappings (`InsertUsingStoredProcedure`,
`UpdateUsingStoredProcedure`, `DeleteUsingStoredProcedure`) generate mode-aware `CALL`
statements; output-only parameters are emitted as `NULL` in PG/A/C/D so Connector does not
reject out-only bound parameters, and generated-key/rows-affected outputs propagate through
EF's normal modification pipeline. B mode uses uservar output syntax and the modification
batch normalizes Connector's string OUT uservar values to the `DbType` expected by EF before
rows-affected and generated-key propagation.
Reverse engineering uses EF's relational `DatabaseModel`, which has no routine shape.
`OpenGaussStoredProcedureScaffolder` provides a separate catalog/code-generation extension:
input-only functions emit compilable `HasDbFunction` mappings, while procedures and OUT
parameter routines emit entity-mapping templates/comments because EF has no automatic
procedure-to-entity association. Entity INSERT/UPDATE/DELETE stored-procedure mappings
remain explicitly configured.
JSON-backed jagged arrays preserve arbitrary inner lengths; native enum/composite/domain
mappings round-trip through Connector's public `TypeMapper`;
`DbContext.BulkCopy`/`BulkCopyAsync<TEntity>` inserts mapped scalar table rows using
Connector's public binary COPY API with normal transaction participation. `EnsureCreated`
automatically creates a missing target database (`OWNER` = connection username,
`DBCOMPATIBILITY` = provider mode) and missing model schemas when the connection user has
`CREATEDB`/`CREATE` privileges; permission failures are surfaced as server errors.

### 5.5 SQL Generation, Queries, Writes and Transactions

- **SQL/identifiers:** PG/A/C/D double quotes, B backticks; embedded quotes are escaped. `EF.Functions.Collate` is translated with a mode-quoted collation identifier.
  Unqualified names follow `search_path`; explicit schemas qualify. Parameters are named
  `@pN` and rewritten by the Connector for the mode; literals escape single quotes and
  reject NUL. LIKE handles `%`, `_` and escape characters; A mode uses `ESCAPE chr(1)` for
  two-argument LIKE because A treats `''` as NULL. B mode uses `CONCAT`, `DIV`, signed casts
  for integer `~`/`/`, and explicit parentheses around unary bitwise operands. EF8's
  `SqlBinaryExpression` does not admit `ExpressionType.ExclusiveOr`, so integer `^` is not
  translated to SQL on this branch; EF9/10 handle their own XOR translation.
- **Queries:** Use the EF relational pipeline and provider SQL/translators for projections,
  predicates, ordering, `Distinct`, paging, joins, correlated subqueries, `Any`/`All`,
  aggregates/grouping, set operations, Include/ThenInclude, tracking/identity resolution and
  split queries. Translators cover arithmetic/null logic/CASE/COALESCE/casts, string,
  math, temporal and `EF.Functions.Like`; unsupported expressions throw standard EF
  translation errors and never silently evaluate predicates on the client.
- **Primitive collections/raw SQL:** On EF Core 8, one-dimensional parameterized collections
  use one array parameter; the translation uses `unnest(...) WITH ORDINALITY` with
  ordinality ordering so
  index/`ElementAt` operations are deterministic and do not trigger EF row-limiting
  warnings. EF8 has no `EF.Constant` API and rejects empty inline collection roots with
  EF's standard error; EF9/10 branch notes own their constant/empty-collection behavior.
  Raw `FromSql*`, `SqlQuery*` and `ExecuteSql*` are supported, including Connector
  placeholder parsing and materialization. Set-based single-table `ExecuteUpdate`/
  `ExecuteDelete` use branch-appropriate setter APIs. `EF.Functions.Collate` uses the
  database's available collation names (for example `C`), which were live-tested.
- **Writes/concurrency:** INSERT supports defaults, explicit/client-generated keys and
  `RETURNING` readback. UPDATE/DELETE includes original values and optimistic predicates;
  zero rows raise `DbUpdateConcurrencyException`; failed saves wrap the connector exception
  in `DbUpdateException` and roll back. Change-tracking dependency order and relationship
  fixup follow EF. Batch size defaults to one; `MaxBatchSize(n)` is opt-in (D6).
- **Transactions/retry:** Explicit/implicit transactions, `UseTransaction`, savepoint
  create/rollback/release, READ COMMITTED (only proven isolation levels claimed) and local
  `TransactionScope` are supported; distributed promotion is unsupported. Opt-in retry
  validates additional five-character uppercase SQLSTATEs, retries transient failures
  including `57P01`, and never retries cancellation, syntax/constraint errors, unknown
  commit outcomes, migrations or destructive schema operations.

### 5.6 Schema, Migrations and Design Time

- `CanConnect`/existence checks distinguish missing objects from auth/permission/network
  failures. `EnsureCreated` creates a missing target database and missing model schemas
  (when the connection user has `CREATEDB`/`CREATE` privileges), then creates the current
  model's tables, keys, indexes and sequences; it does not change `search_path`.
  `EnsureDeleted` follows
  EF's destructive semantics (may drop the database); its maintenance connection uses
  Connector-resolved `Auto` mode and quotes the target name for that session so a target
  mode may differ from the maintenance database. Live tests use only dedicated authorized
  databases.
- Migrations history is unqualified unless configured; history table schema/name follow
  options. EF9/10 implement `IHistoryRepository.AcquireDatabaseLock` with a transaction-
  scoped `LOCK TABLE <history> IN EXCLUSIVE MODE`, released by commit/rollback/error. EF8
  has no database-lock API and requires external serialization; its `Database.MigrateAsync`
  facade has no target overload, so targeted rollback uses `IMigrator.MigrateAsync(target)`.
- The migrations generator covers tables, columns, constraints, indexes, sequences,
  comments, raw SQL, authorized schema drop and `HasData` InsertData/UpdateData/DeleteData.
  EF8 supports `HasPendingModelChanges()` detection but has no
  `PendingModelChangesWarning` automatic rejection or `UseSeeding`/`UseAsyncSeeding` hooks
  (EF9+ APIs); idempotent scripts and compiled models are supported as recorded in the
  inventory. `UseHiLo` configures a sequence-backed generator with block 10; skipped keys
  are intentionally not reused (gap semantics).
- Design-time services use `DesignTimeProviderServices`, provider code generation, a
  database model factory and scaffolding through public `GetSchema`/read-only catalog
  queries where needed. Generated code configures `UseOpenGauss` with the resolved mode,
  does not leak internals, round-trips `serial`/`nextval`, and reports unsupported types
  explicitly. EF8 compiled models are verified and require public mapping types with public
  static `Default`; precompiled queries/AOT/trimming are deferred.

### 5.7 Diagnostics and Security

- Use EF logging/sensitive-data switches; parameters/connection strings are not logged by
  default. Preserve Connector `PostgresException`/`OpenGaussException` inner exceptions and
  cancellation (`OperationCanceledException`). Do not mutate Connector logging, TLS,
  authentication or pooling defaults or add a separate provider ActivitySource.

### 5.8 Feature Scope

The [feature inventory](efcore-opengauss-feature-inventory.md) is the single source of
truth for stable IDs, priorities, acceptance criteria, feature state, evidence and deferred
capability decisions. This design does not duplicate that status.

## 6. EF Core 8/9/10 Branch Rules

| Difference | EF Core 8/9/10 handling |
| --- | --- |
| TFM/C# | `net8.0`/C# 12, `net9.0`/C# 13, `net10.0`/latest; branch-local properties, no shared binaries |
| Collection parameter modes | EF10 has `ParameterTranslationMode`, `EF.Parameter` and `EF.MultipleParameters`; EF8/9 support their own APIs only |
| Primitive/constant/empty collections | EF8: default one array parameter + `unnest`/`WITH ORDINALITY`; no `EF.Constant`; empty inline roots throw EF error. EF9 adds `EF.Constant` and empty/constant collection behavior |
| Operators | EF8 `SqlBinaryExpression` has no `ExclusiveOr`; integer XOR is not SQL-translated. EF9/10 branch translators own their supported operator sets |
| Runtime seeding and pending model changes | EF8 has `HasPendingModelChanges()` but no `UseSeeding`/`UseAsyncSeeding` or `PendingModelChangesWarning`; EF9+ APIs are not emulated |
| `ExecuteUpdate`/`ExecuteDelete` | EF8/9 expression-tree setters; EF10 lambda setters; independent branch visitors |
| Migration lock/history | EF8 has no `IMigrationsDatabaseLock` (external serialization); EF9/10 implement transaction-scoped lock |
| Migrations generator signatures | Override only the target branch's method signatures; rerun SQL tests per branch |
| Query filters | EF8 unnamed filters; EF10 named filters with selective disabling |
| Design-time/model features | EF8 compiled models require public mapping classes with public static `Default` (`OpenGaussIntTypeMapping`/`OpenGaussScalarTypeMapping`); EF9/10 mapping code generation differs; claim only tested branch capabilities |
| Specification packages | Pin the matching EF major package; EF8's NuGet package omits source-only ModelBuilder bases and EF9 AdHoc query bases; never share test code across majors without adaptation |
| Query visitor/type APIs | EF8 has no `SqlAliasManager` (JSON alias derived from the property's first character), no `TrySelect` on value generator selector (`Create`/`Select`), no `Clone(alias, visitor)`/`WithAlias`/`Quote` on `TableValuedFunctionExpression`, and uses table/JSON `SelectExpression` constructors plus `HistoryRepository` without lock members |

Branch rules: compile only against the branch EF major; treat internal/semi-public APIs as
version-local and verify signatures on that branch; never hide API changes with reflection or
broad catch blocks; port shared fixes deliberately with independent tests; patch/Connector
updates rerun branch tests and package checks.

## 7. Testing and Acceptance Strategy

| Layer | Purpose | Default CI | Pass condition |
| --- | --- | --- | --- |
| Unit tests | Options/validation, SQL/identifiers, mappings, parameters, `RETURNING`, service graph | Yes | Offline; minimal assertions for SQL and error paths |
| Functional tests | EF model/query/write pipeline orchestration without a real database | Yes | Offline, complements unit tests |
| Specification tests | Selected official Relational model-builder families where shipped; skipped cases documented | Yes | Recorded passes/skips; skips never pass. EF8 NuGet omits source-only ModelBuilder bases, covered by provider model tests |
| Query specification tests | Official store-backed query families across PG/A/B/C/D | No, opt-in live | Recorded per-mode counts and cleanup; skips are documented boundaries |
| Package-consumer test | Isolated packed provider plus public Connector; dependency/asset shape and CRUD/migration | After pack | Restores/is runs only from packed feed + public NuGet; no project-reference leak |
| CLI tooling consumer | Isolated `dotnet ef migrations`/`script`/`update`/`rollback`/`scaffold` | After pack or manually | Generated model compiles and uses `UseOpenGauss` |
| Live tests | Real openGauss 7.0.0 LTS in PG/A/B/C/D: types, queries, concurrency, transactions, migrations, reverse engineering, retry | No, explicit opt-in | Environment fingerprint + per-mode counts; authorized objects cleaned up |

Live configuration comes only from external environment variables. Record provider/EF/
Connector/runtime/server versions, mode and pass/fail/skip counts; never commit credentials.
Boundary/negative tests are required for unsupported modes, unknown types, unsupported
expressions, cancellation and failed writes. Package checks verify only the target
`lib/netX.0` asset, README/symbols, dependency ranges and no leaked references. Current
results are in the [progress document](efcore-opengauss-development-progress.md).

## 8. Risks and Open Items

| Risk / open item | Impact | Closure |
| --- | --- | --- |
| Connector is a `0.x` preview line and may change public APIs | Restore/behavior drift | Exact pin `[0.2.2]`; any upgrade is explicit, reruns all gates and updates the pin everywhere |
| EF Core 8 live/query/CLI/sample acceptance passed on Windows; EF8 remote CI and Linux proof are pending (EF9 likewise pending remote CI, EF10 passed remote CI) | Repository-wide three-branch goal incomplete; EF8 cannot claim release readiness | Push `efcore/8.0` with explicit authorization, confirm Windows/Linux CI and Linux live evidence; keep each branch's evidence separate |
| EF Core 8/9/10 tag workflows and package publication are pending; NuGet Trusted Publishing (OIDC) not verified | Cannot claim release readiness | Confirm Trusted Publishing for `cocosip/efcore.opengauss` (`NuGet/login@v1`, user `virtual`), push `v8.0.0`, `v9.0.0` or `v10.0.0` only with explicit authorization on the matching branch, verify tag-run consumer and published artifact |
| Fixed single-node acceptance environment; HA/distributed/other versions untested | Support claims must stay bounded | Keep environment/mode matrix in inventory; require separate design/evidence before broadening |
| Provider/public Connector type surface lacks some PostgreSQL types (rectangular rank-3+ arrays, multiranges, PostGIS, etc.) | Advertised parity would be false | Keep the deferred backlog explicit; implement as separate increments with acceptance criteria |
| Server reports `server_version` 9.2.4 and lacks rowversion/backtick savepoint/wide temporal precision | Wrong version gates or unrealistic compatibility claims | Use Connector version/mode properties; document confirmed limits; never extrapolate PostgreSQL parity |
| Default CI has no database; live results can drift with environment/Connector | False pass from stale evidence | Keep live tests opt-in, record fingerprints/cleanup, rerun on release or dependency changes |

## 9. References

- [cocosip/efcore.oceanbase](https://github.com/cocosip/efcore.oceanbase): repository layout,
  branch policy, CI and documentation ownership patterns.
- [cocosip/opengauss-connector-dotnet](https://github.com/cocosip/opengauss-connector-dotnet):
  public Connector API, compatibility-mode surface and catalog behavior.
- [NuGet: OpenGaussConnector](https://www.nuget.org/packages/OpenGaussConnector): public
  package versions including the adopted exact `0.2.2`.
- [npgsql/efcore.pg](https://github.com/npgsql/efcore.pg): reference only for EF relational
  provider structure; not a runtime dependency.
- [EF Core 8 What's New](https://learn.microsoft.com/ef/core/what-is-new/ef-core-8.0/whatsnew),
- [EF Core 9 What's New](https://learn.microsoft.com/ef/core/what-is-new/ef-core-9.0/whatsnew),
  [EF Core 10 What's New](https://learn.microsoft.com/ef/core/what-is-new/ef-core-10.0/whatsnew),
  [Writing a Database Provider](https://learn.microsoft.com/ef/core/providers/writing-a-provider).
