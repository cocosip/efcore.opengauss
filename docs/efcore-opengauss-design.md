# efcore.opengauss Design Document

| Item | Value |
| --- | --- |
| Status | Design baseline v1.3 (all compatibility modes in scope; offline EF Core 10 vertical slice verified on `efcore/10.0`; live acceptance pending) |
| Date | 2026-12-21 |
| Goal | Deliver Entity Framework Core providers for EF Core 8, 9 and 10 on openGauss, covering PG/A/B/C/D compatibility modes together in one provider per EF major, built on `OpenGaussConnector` and maintained on independent version branches |
| Companion plan | [Development Progress](efcore-opengauss-development-progress.md) |
| Feature baseline | [Feature Inventory](efcore-opengauss-feature-inventory.md) (stable feature IDs, priorities and acceptance criteria) |

> Label convention: **Verified** means the fact was checked in the repositories, packages or public documentation during this review. **Decision** means a choice made by this design and still awaiting review. **To verify** means the item must be proven against a real environment before it becomes a support claim.

## 1. Goals and Scope

### 1.1 Goals

- Ship `Sharp.OpenGauss.EntityFrameworkCore` (a **Decision**; the prefix is configurable) with `UseOpenGauss(...)` as the public entry point. The ADO.NET dependency is `OpenGaussConnector` from [`cocosip/opengauss-connector-dotnet`](https://github.com/cocosip/opengauss-connector-dotnet); neither `Npgsql` nor `Npgsql.EntityFrameworkCore.PostgreSQL` is a runtime dependency.
- Use the standard EF Core relational pipeline for modeling, common LINQ queries, updates/deletes, transactions, savepoints, schema creation, migrations and reverse engineering.
- Deliver EF Core 8, 9 and 10 on `efcore/8.0`, `efcore/9.0` and `efcore/10.0` respectively. Each branch targets its matching TFM and EF major, builds independently, runs its own tests and packs its own package.
- Follow the proven `cocosip/efcore.oceanbase` conventions for repository layout, ignored files, line endings, central package management, test layers and CI, replacing every OceanBase-specific value.

### 1.2 First-Release Acceptance Criteria (P0)

- On openGauss 7.0.0 LTS, each branch runs all compatibility modes PG, A, B, C and D through the same provider, package and offline Release build/unit/functional/SQL-assertion/specification/package-consumer tests; live acceptance uses an authorized database in each mode on an ordinary direct single-node connection.
- For each branch and for every compatibility mode, at least one real-database cycle covers: create schema/tables, create/read/update/delete, commit/rollback and savepoint rollback, migration upgrade/rollback, and reverse engineering into a compilable model. The record includes client TFM, provider version, connector version, openGauss version and resolved compatibility mode. Missing mode environments are recorded as unverified, never as passes.
- Each package contains only the provider asset for its target framework. Its dependencies are EF Core `[X.0.0, next-major.0.0)` and the exact pinned `OpenGaussConnector [0.2.0]`. An isolated consumer restores and runs using only the packed artifact and public NuGet packages.
- Known unsupported features, connector dependencies and unverified environments are listed in the version support table or package guide. Skipped tests are never reported as passes.

### 1.3 Non-Goals and Deferred Scope

| Item | Decision |
| --- | --- |
| Per-mode assemblies, branches or packages | All modes are adapted together in the same provider per EF major. Mode is a configuration value resolved per connection; there is no separate mode-specific project, package or branch. A single context/query targets one resolved mode at a time. |
| openGauss 6.0.6, oGRAC, primary/standby or HA, distributed transactions | Not claimed in the first release; each requires its own environment and acceptance matrix. |
| Simple primitive arrays, ranges/multiranges, enum/composite/domain types, JSON/JSONB object and path mapping, PostGIS, NodaTime | Simple one-dimensional primitive array columns/parameters are mapped offline and await live acceptance; ranges/multiranges, nested/multi-dimensional arrays, PostgreSQL enum/composite/domain types, JSON/JSONB, PostGIS and NodaTime remain deferred. |
| `COPY`/binary import-export, `DbDataSource` overloads, connection multiplexing | Outside the EF provider. Connection-level behavior belongs to the connector; the EF entry point does not wrap it. |
| Precompiled queries, Native AOT, trimming claims | Deferred. Compiled models are P1 and require separate verification on each branch. |
| Multi-row batched INSERT rewrites, stored-procedure mapping, custom `DbFunctions`, `EF.Functions.Collate` and non-default database collations | Deferred. Correctness and error localization come before batch optimizations, and the provider does not depend on the connector's `ReWriteBatchedInserts`. A non-default collation profile requires its own SQL and acceptance matrix. |
| Automatic database/schema creation, bypassing the connector for connections/types/protocol | Prohibited. Object management stays within the scope authorized by the caller. |

## 2. Research Baseline and Constraints

### 2.1 Verified Facts

| Topic | Finding |
| --- | --- |
| Current repository | Since the 2026-12-21 baseline, contains the EF Core 10 offline vertical slice on `efcore/10.0`; `master`/`dev` remain at the documentation baseline. No remote push, tag or package publish has been performed. |
| Public `efcore.opengauss` reference | No public `cocosip/efcore.opengauss` repository was found. The public peers are `efcore.oceanbase`, `efcore.dm` and the Npgsql EF provider. The naming and module layout below are decisions for this repository. |
| `efcore.oceanbase` branches | `efcore/8.0`, `efcore/9.0` and `efcore/10.0` are maintained separately, targeting `net8.0`, `net9.0` and `net10.0` with C# 12, 13 and latest respectively. Each bounds EF dependencies to its own major. Adjacent branches differ by roughly 90 to 158 files, so compiled artifacts cannot be shared across majors. |
| `efcore.oceanbase` engineering conventions | `Directory.Build.props` plus `Directory.Packages.props` provide central management. Nullable is enabled, implicit usings are disabled, warnings are errors, builds are deterministic. The `.slnx` includes only the provider and offline test projects; opt-in consumers sit outside the default solution. |
| `efcore.oceanbase` documentation and CI | Documents are organized by lasting topic. Feature, gap and acceptance inventories are owned by the version branch they describe. CI runs on `master` and `efcore/**` across Windows and Linux, excludes `dev` from push runs, validates stable tags against the matching `origin/efcore/<major>.0` ancestor, and publishes with NuGet Trusted Publishing. |
| `OpenGaussConnector` availability | On 2026-12-22 the provider upgraded to the published `OpenGaussConnector` `0.2.0`, which includes the reviewed parameter/type/metadata/savepoint fixes. The earlier `0.1.0` baseline did not contain those fixes. |
| `OpenGaussConnector` public surface | Public `OpenGaussConnection`, `OpenGaussCommand`, `OpenGaussParameter`, `OpenGaussDataReader`, `OpenGaussTransaction`, `OpenGaussConnectionStringBuilder`, `OpenGaussFactory`, `OpenGaussException`/`PostgresException` and `OpenGaussDbType` are available. The connector supports named parameter rewriting for `@name`/`:name`, `RETURNING`, savepoints, `GetSchema` collections and read-only catalog queries. |
| Connector verification boundary | The connector passes its own full core suite on openGauss 7.0.0 LTS in PG mode, a subset in A mode on `net10.0`, and focused cases in B mode. openGauss 6.0.6, C/D modes, PostGIS, distributed transactions and several other capabilities remain unverified. |
| Connector catalog limitations | openGauss reports `server_version` 9.2.4, which hides some PostgreSQL feature gates; use the connector's public `OpenGaussVersion`, `LongServerVersion` and `CompatibilityMode` instead of branching on that number. Connector working-tree fixes report openGauss identity columns through column schema metadata; `serial`/`nextval` remains the migration baseline. Named function arguments are unsupported. |
| Connector extensibility boundary | Custom handler registration (`IOpenGaussTypeMapper.AddTypeResolverFactory` and the public resolver/handler base types) exists but its types live under `Internal` namespaces with no stability promise. The provider must not reference connector internals by reflection or `InternalsVisibleTo`; first-release extension types remain deferred. |

### 2.2 Hard Constraints

- The provider calls only public `OpenGaussConnector` APIs. It does not reference `OpenGaussConnector.Internal.*`, reflect over connector internals, or carry its own protocol, pool, TLS or type-handler implementation.
- The Npgsql EF provider is not wrapped into an openGauss provider and is not a runtime dependency. It is only a reference for relational-provider structure and specification tests. Npgsql and `OpenGaussConnector` differ in type names, package versions and capabilities, so renaming namespaces is not a porting strategy.
- The three version branches do not share compiled artifacts or reference each other through `ProjectReference`; `#if` blocks are not a substitute for separate provider branches.
- The connector owns protocol, authentication/TLS, pooling, parameter transport, native transactions and low-level type conversion. The provider owns EF models/services, SQL generation, LINQ translation, update orchestration, migration DDL, reverse engineering and object ownership.
- Passwords, connection strings and User Secret values never appear in the repository, logs or committed configuration. Real-database tests are disabled by default and require an explicit opt-in.

## 3. Key Decisions

| ID | Decision | Choice and Rationale |
| --- | --- | --- |
| D1 | How the provider is built | **Build an EF relational provider directly over public `OpenGaussConnector` APIs.** Wrapping the Npgsql EF provider would add `Npgsql` and incompatible types; changing the connector would mix concerns. A direct provider can be split by EF major and implement only openGauss behavior backed by evidence. |
| D2 | Version isolation | **Three long-lived branches, each owning its full source, dependencies and acceptance records.** This absorbs the EF 8 to 9 to 10 internal API changes and lets each line release on its own schedule. The cost is an explicit porting and test checklist per branch. |
| D3 | Compatibility mode | **Support PG, A, B, C and D together in the single provider per EF major.** The provider's SQL mode is explicit: derive a non-`Auto` mode from the connection string or supplied connection settings, allow `OpenGaussDbContextOptionsBuilder.CompatibilityMode(mode)`, and otherwise default to PG. `Auto` remains valid in the connection string; after open, the provider requires the Connector-resolved `OpenGaussConnection.CompatibilityMode` to equal the configured SQL mode, closes any connection it opened on mismatch/unknown, and asks the caller to configure the concrete mode when needed. Mode affects SQL generation and is part of options/service-provider caching; B uses backtick identifiers, PG/A/C/D use double quotes. The baseline PG syntax is used where a mode explicitly accepts it, with mode-specific adaptations verified per mode. |
| D4 | Package and namespace naming | **Default package ID `Sharp.OpenGauss.EntityFrameworkCore`, assembly/root namespace `OpenGauss.EntityFrameworkCore`, and prefix property `OpenGaussPackagePrefix` defaulting to `Sharp`.** This matches the `Sharp.*` family used by OceanBase and DM. Confirm the ID is still available before publishing. |
| D5 | Identity columns | **First release generates `serial`/`bigserial` for auto-increment integer keys and reads values back with `RETURNING`.** The connector has evidence for recognizing serial defaults, whereas identity has a metadata blind spot on openGauss. Identity syntax is a to-verify enhancement, not required for the first release. |
| D6 | Write batching | **Each modification command produces one SQL command in the first release (batch size 1); EF orchestration wraps `SaveChanges` in a transaction.** This prioritizes correct `RETURNING`, row counts, concurrency tokens and failure localization. Multi-row SQL and `ReWriteBatchedInserts` are performance optimizations only after dedicated correctness tests. |
| D7 | Default schema | **Do not hardcode `public`.** Objects without an explicit schema are emitted unqualified and resolved by the server's `search_path`; explicit schemas and migration history names use the mode's identifier quote. The mode is part of the options extension's service-provider hash; if mode changes model annotations or conventions, the provider model cache key also includes the mode. |

### 3.1 Public Identity and Namespaces

| Surface | Contract |
| --- | --- |
| NuGet package ID | `Sharp.OpenGauss.EntityFrameworkCore` by default. `OpenGaussPackagePrefix` defaults to `Sharp` and produces `$(OpenGaussPackagePrefix).OpenGauss.EntityFrameworkCore`; confirm the ID is free again before publishing. |
| Assembly name | `OpenGauss.EntityFrameworkCore` |
| Root namespace | `OpenGauss.EntityFrameworkCore` |
| Provider name / invariant | `OpenGauss.EntityFrameworkCore`; used by `Database.IsOpenGauss()` and provider identification |
| Main configuration extension namespace | `Microsoft.EntityFrameworkCore` — `UseOpenGauss(...)` and `Database.IsOpenGauss()` are declared here so ordinary EF code needs no extra provider `using`, matching `efcore.oceanbase` and EF provider conventions |
| Options builder namespace | `OpenGauss.EntityFrameworkCore.Infrastructure` — `OpenGaussDbContextOptionsBuilder` |
| Design-time namespace | `OpenGauss.EntityFrameworkCore.Design` — design-time services and code-generation adapters referenced by the design-time provider attribute |
| Implementation namespaces | `OpenGauss.EntityFrameworkCore.Internal`, `.Storage`, `.Query`, `.Update`, `.Migrations`, `.Metadata`, `.ValueGeneration`; implementation types stay internal unless a documented EF extension point requires public visibility |

Public method shapes in the `Microsoft.EntityFrameworkCore` namespace:

```csharp
public static DbContextOptionsBuilder UseOpenGauss(
    this DbContextOptionsBuilder optionsBuilder,
    string connectionString,
    Action<OpenGaussDbContextOptionsBuilder>? openGaussOptionsAction = null);

public static DbContextOptionsBuilder UseOpenGauss(
    this DbContextOptionsBuilder optionsBuilder,
    DbConnection connection,
    Action<OpenGaussDbContextOptionsBuilder>? openGaussOptionsAction = null);

// Generic<TContext> overloads mirror both shapes.
public static bool IsOpenGauss(this DatabaseFacade databaseFacade);
```

The `DbConnection` overload validates at runtime that the instance is an `OpenGaussConnection`. XML documentation and the package README must show `using Microsoft.EntityFrameworkCore;` plus the package reference, not a provider-specific `using` for `UseOpenGauss`.

## 4. Repository Layout, Branches and Engineering Conventions

### 4.1 Target Layout

```text
.
├─ .github/workflows/ci-cd.yml
├─ .gitattributes
├─ .gitignore
├─ Directory.Build.props
├─ Directory.Packages.props
├─ OpenGauss.EntityFrameworkCore.slnx
├─ README.md
├─ docs/
│  ├─ README.md
│  ├─ efcore-opengauss-design.md
│  ├─ efcore-opengauss-development-progress.md
│  ├─ provider-behavior.md                  # added later by topic
│  ├─ provider-architecture.md              # may be extracted from this document later
│  ├─ repository-guidelines.md
│  └─ efcore/version-support-matrix.md      # added per branch later
├─ src/OpenGauss.EntityFrameworkCore/
├─ tests/
│  ├─ OpenGauss.EntityFrameworkCore.UnitTests/
│  ├─ OpenGauss.EntityFrameworkCore.FunctionalTests/
│  ├─ OpenGauss.EntityFrameworkCore.SpecificationTests/
│  ├─ OpenGauss.EntityFrameworkCore.LiveTests/          # outside solution; explicit opt-in
│  ├─ OpenGauss.EntityFrameworkCore.PackageConsumer/    # outside solution; isolated NuGet consumer
│  ├─ OpenGauss.EntityFrameworkCore.ToolingConsumer/    # outside solution; CLI consumer
│  └─ TestUtilities/
└─ samples/                                            # optional manual and migration probes
```

`OpenGauss.EntityFrameworkCore.slnx` includes only the provider, `UnitTests`, `FunctionalTests` and `SpecificationTests`. `LiveTests`, `PackageConsumer` and `ToolingConsumer` are intentionally opt-in so default CI neither connects to a real database nor consumes packages it has just produced. Before adding a new document, check whether an existing topic can own the content; do not create a document for every feature, test run or commit.

### 4.2 Root File Conventions

- `.gitattributes`: `* text=auto eol=lf`, with CRLF for `*.bat`/`*.cmd`.
- `.gitignore`: start from the Visual Studio/.NET template and keep rules for `[Bb]in/`, `[Oo]bj/`, `.vs/`, `*.user`, `*.nupkg`, `*.snupkg`, `coverage/`, `TestResults/` and `artifacts/`. The custom section includes `.claude/`, `.dsh/`, `.superpowers/`, `docs/superpowers/`, `*.csproj.lscache`, plus local secret files such as `.env`, `*.local.json` and `secrets.json`. Test output, packages and raw acceptance evidence stay in ignored directories.
- `Directory.Build.props`: each branch defines `OpenGaussPackagePrefix` (default `Sharp`), `OpenGaussProviderPackageId`, `TargetFramework`, `LangVersion` and `Version`. Shared settings are `Nullable=enable`, `ImplicitUsings=disable`, `TreatWarningsAsErrors=true` and `Deterministic=true`.
- `Directory.Packages.props`: enable `ManagePackageVersionsCentrally` and `CentralPackageTransitivePinningEnabled`. Provider references to EF Core, Relational and Design are bounded to the branch's EF major. Each branch pins a matching EF major range for `Microsoft.EntityFrameworkCore.Relational.Specification.Tests`; test projects are not shared across branches.
- Test projects use `IsPackable=false` and `IsTestProject=true`; in-solution projects reference the provider via `ProjectReference`. `PackageConsumer` and `ToolingConsumer` are standalone executables that restore the packed `.nupkg` and public NuGet packages only, never the provider or connector project.

### 4.3 Branch and Version Matrix

| EF Core | Branch | Provider line | TFM | LangVersion | EF dependency range | Connector dependency (exact) |
| --- | --- | --- | --- | --- | --- | --- |
| 8 | `efcore/8.0` | `8.y.z` (first `8.0.0`) | `net8.0` | 12.0 | `[8.0.0, 9.0.0)` | `[0.2.0]` |
| 9 | `efcore/9.0` | `9.y.z` (first `9.0.0`) | `net9.0` | 13.0 | `[9.0.0, 10.0.0)` | `[0.2.0]` |
| 10 | `efcore/10.0` | `10.y.z` (first `10.0.0`) | `net10.0` | latest | `[10.0.0, 11.0.0)` | `[0.2.0]` |

Notes: upstream support for EF Core 8/9 and .NET 8/9 ended on 2026-11-10, but this repository still maintains all three lines as required. `OpenGaussConnector` is a `0.x` preview line; the provider pins exact version `0.2.0`. Adopting another connector release is an explicit upgrade that must rerun the applicable branch gates; the pin is never silently replaced by a floating range.

### 4.4 Branch Lifecycle

- `master` is the documentation and shared-policy baseline. It hosts this design and the shared baseline; it does not accumulate feature work for only one EF major.
- `dev` is reserved for the newest EF major (currently EF Core 11 when development begins), matching `efcore.oceanbase`; it is excluded from ordinary push CI/CD. EF Core 10 increments are not merged into `dev` or `master`. When EF Core 11 work starts, create its design and line there rather than overwriting EF Core 10.
- `efcore/10.0` is the long-lived EF Core 10 development, release and stabilization line. EF Core 10 work is developed, validated and committed directly on this branch; a release tag must point at an `efcore/10.0` commit that contains the exact verified EF Core 10 code. No EF Core 9/8 source is ever merged into it.
- `efcore/9.0` and `efcore/8.0` start from the shared documentation/metadata baseline on `master`, then carry their own project trees ported item by item. Never merge the whole `efcore/10.0` tree into another version as an upstream, and never reverse-merge 8/9 source into 10.
- Shared material is limited to documentation rules, root configuration templates and repeatable CI patterns. Version-specific `src`, `tests`, package versions and acceptance records belong to their branch. Shared defects are fixed at the root cause, then ported deliberately to each affected branch with that branch's tests.
- A release tag `vX.Y.Z` must be a stable three-part version equal to `v<Version>` from the branch project, and its commit must belong to the matching `efcore/X.0`. Tag verification runs on `windows-latest`, packs and runs the isolated `PackageConsumer`, then a separate publish job publishes. No tag, push or publish occurs without explicit user authorization.

#### 4.4.1 Bootstrap Sequence

1. Keep `master` at the documentation-only baseline (the initial commit containing this design, the inventory and the progress plan). Treat that commit as the shared base for the version branches.
2. Create `efcore/10.0` from that baseline. Build the EF Core 10 minimum vertical slice directly on `efcore/10.0` (engineering metadata, CI/pack skeleton, options/connection, minimal types/SQL, minimal CRUD, unit tests and isolated package consumer). Keep `dev` and `master` untouched for EF Core 10 provider work.
3. Run the branch CI/Release gate on `efcore/10.0`; fix failures there without bypassing gates. `efcore/10.0` is the EF Core 10 development line from the start; do not merge EF Core 10 increments into `dev` or `master`.
4. Create `efcore/9.0` from the documentation-only base commit, **not** from a commit containing EF Core 10 source. If the platform requires branching from the current tip, replace the EF-specific provider tree in one deliberate baseline commit and record that the histories are independent. Bootstrap the same minimum vertical slice for EF Core 9, then repeat for `efcore/8.0`.
5. For each later feature group, complete the EF Core 10 implementation on `efcore/10.0` and validate it there. Then port the same group to `efcore/9.0` and finally `efcore/8.0`, each with its own tests and feature checkboxes. Never merge one version branch into another; shared fixes and documents are cherry-picked or manually ported with both sides tested.

#### 4.4.2 Recommended Development Order

The order is **EF Core 10 first within each increment, then EF Core 9, then EF Core 8** — not “finish every EF Core 10 feature and then port everything at once.” The initial vertical slice goes through the full 10 -> 9 -> 8 sequence immediately; afterwards each feature group is closed on all three branches before the next group starts, unless a documented risk decision allows overlap.

| Stage | Scope | Why this order |
| --- | --- | --- |
| 1. EF Core 10 foundation | Engineering/pack/CI, options and connections, minimal model/type/SQL, minimal CRUD/query, tests and isolated package consumer directly on `efcore/10.0` | EF Core 10 is the current line and has the newest API shape; proving the pipeline once gives a concrete reference |
| 2. EF Core 9 and 8 vertical slices | Repeat the same minimum slice on `efcore/9.0`, then `efcore/8.0` | Exposes EF 8/9 API differences before large query/migrations code accumulates; prevents a big-bang port trap |
| 3. Core feature groups, each 10 -> 9 -> 8 | G1 model/types/SQL; G2 query pipeline and raw SQL; G3 writes, concurrency, transactions and retries; G4 schema creation, migrations and seed data; G5 design-time/reverse engineering and diagnostics | Each group is implemented and tested on EF Core 10, then ported to 9 and 8 in the same increment; version-local APIs are adapted rather than shared |
| 4. P1 features | Compiled models, idempotent scripts, sequences/HiLo, runtime seeding hooks (EF9/10), local `TransactionScope`, advanced mapping and tooling consumer | Only after the P0 release baseline is stable across all three branches; each P1 feature is independently enabled and verified |
| 5. Live acceptance and release | Run the live matrix per branch, close release checklists and publish only when authorized | Live evidence is per branch/runtime/environment and never copied across branches |

EF Core 8/9 work is not blocked on finishing all EF Core 10 P1 items. If delivery priority requires EF Core 10 alone first, it is acceptable to stop after the EF Core 10 column passes its gates and return to 9/8 later, but that is a scope decision, not the default three-branch plan.

### 4.5 CI Gates

1. Push or pull request to `master` or `efcore/**`: run `ubuntu-latest` and `windows-latest`, install .NET SDKs 8, 9 and 10, build and test the default solution in Release, pack into `artifacts/release`, and run the package-shape verification script.
2. Non-tag package versions use `<Version>-ci.<run_number>.<run_attempt>` and are never published.
3. `PackageConsumer` restores from a local feed containing only the newly packed provider plus public NuGet, runs a minimum CRUD/transaction/migration scenario, and proves no project-reference leak. `ToolingConsumer` separately runs `dotnet ef` migration and reverse-engineering flows.
4. `LiveTests` never run in default CI. They execute only through an explicit command against an authorized, cleanable openGauss test database, and their environment and results are recorded in the acceptance inventory.
5. NuGet publishing uses Trusted Publishing (OIDC). The repository, workflow, owner and package ID must be configured before the first publish, and the package ID, license, README and symbols must be confirmed.
6. Push CI excludes `dev` (reserved for EF Core 11, matching the reference repository). `efcore/10.0`, `efcore/9.0` and `efcore/8.0` run their own branch CI; `master` hosts shared documentation/policy checks.

## 5. Provider Architecture

### 5.1 Layer Responsibilities

| Layer | Owns | Does not own |
| --- | --- | --- |
| EF Core provider (this repository) | Options and service registration, connection creation and ownership, type mapping, SQL/identifier generation, query translation, updates and concurrency, transaction orchestration, DDL/migrations, reverse engineering, diagnostics | Wire protocol, authentication/TLS, pooling, low-level parameter codecs, native transactions |
| OpenGaussConnector (external dependency) | `DbConnection`/`DbCommand`/`DbDataReader`/`DbTransaction`, connection strings, parameter rewriting, type handlers, `GetSchema` and catalog-query primitives, COPY/notifications | EF models, LINQ translation, migration DDL, EF caching/services |
| openGauss server | SQL syntax and execution, type system, constraints, indexes, DDL and transaction semantics, permissions, `search_path` | Client-side change tracking and EF metadata |

### 5.2 Source Map (maintained independently on each version branch)

| Path under `src/OpenGauss.EntityFrameworkCore/` | Responsibility | Key entry points / notes |
| --- | --- | --- |
| `OpenGaussDbContextOptionsBuilderExtensions.cs` | Public `UseOpenGauss` overloads and input validation | String, `DbConnection`, optional callback; generic and non-generic; repeated calls replace options |
| `OpenGaussDatabaseFacadeExtensions.cs` | `Database.IsOpenGauss()` convenience check | Uses the provider name `OpenGauss.EntityFrameworkCore`; returns true only for this provider |
| `Infrastructure/OpenGaussDbContextOptionsBuilder.cs` | Provider-specific options (`CommandTimeout`, retries, history table, migrations assembly, query splitting behavior) | Does not rewrite connector settings or enable unverified batch rewrites |
| `Internal/OpenGaussOptionsExtension.cs` | Derives from `RelationalOptionsExtension`; compatibility mode, `LogFragment`, extension copy, `ApplyServices`; mode participates in options hash and model cache key | Mode-aware SQL/type/DDL services in one provider |
| `OpenGaussDbFunctionsExtensions.cs` / `OpenGaussPropertyBuilderExtensions.cs` | Optional public extension APIs | No unverified `DbFunctions` in the first release; add only with stable semantics |
| `Storage/OpenGaussRelationalConnection.cs` | Create/open/close connections, caller ownership, PG mode and unsupported-option checks | Operates only on public `OpenGaussConnection`; closes connections on failed open/validation and preserves the original exception |
| `Storage/OpenGaussRelationalTransactionFactory.cs` | Wraps EF transactions | Delegates savepoint/release/rollback to public connector transaction APIs |
| `Storage/OpenGaussTypeMappingSource.cs` | CLR-to-openGauss store types, parameter configuration, literal generation | Supports connector-mapped standard scalars; does not reference connector Internal namespaces or custom handler registration |
| `Storage/OpenGaussSqlGenerationHelper.cs` | Double-quote escaping, schema qualification, parameter placeholders | Generated SQL uses named `@pN` parameters rewritten by the connector; never hardcodes connector-internal syntax |
| `Storage/OpenGaussDatabaseCreator.cs` | Existence checks, `CanConnect`, `EnsureCreated`/`EnsureDeleted`, create scripts | Reuses standard EF relational semantics; destructive operations are limited to dedicated/authorized test databases |
| `Metadata/` | Convention set, annotation provider and required validators | Reuse relational base conventions; add provider logic only for openGauss types, identifiers and restrictions |
| `Query/` | Query SQL generator, expression/member/aggregate translators, bulk DML | Built on the EF base pipeline; add only dialect-specific translations, with nullable/NULL semantics tested |
| `Update/OpenGaussUpdateSqlGenerator.cs` | INSERT/UPDATE/DELETE, `RETURNING`, concurrency predicates, default readback | One SQL command per modification in the first release |
| `Update/OpenGaussModificationCommandBatch*.cs` | Modification command batch construction/execution | Reuse relational base classes; optimizations require separate correctness proof for key readback and error localization |
| `ValueGeneration/` | Value-generator selection and sequence strategies | First release covers auto-increment keys and explicit sequences; HiLo is P1 |
| `Migrations/OpenGaussHistoryRepository.cs` | History table existence/create, applied-migration queries, migration lock | EF8 has no database-lock API; EF9/10 use a transaction-scoped exclusive history-table lock, verified against openGauss |
| `Migrations/OpenGaussMigrationsSqlGenerator.cs` | Migration operations to openGauss DDL | Version-local signatures; covers tables/alterations/indexes/foreign keys/comments/sequences/rename/drop and later idempotent scripts |
| `Design/OpenGaussDesignTimeServices.cs` and peers | Design-time services, provider code generator, database model factory, C# scaffolding | Reads catalogs only through public ADO APIs; independent of the runtime DI container and connector internals |

Split files within this skeleton by responsibility. Do not introduce interfaces for a single implementation or mechanically mirror every file in the reference repository when a smaller cohesive file is clearer.

Namespaces follow the folder map and §3.1: the public `UseOpenGauss` and `IsOpenGauss` extension classes are declared in `Microsoft.EntityFrameworkCore`; `OpenGaussDbContextOptionsBuilder` lives in `OpenGauss.EntityFrameworkCore.Infrastructure`; design-time services live in `OpenGauss.EntityFrameworkCore.Design`; implementation folders map to `OpenGauss.EntityFrameworkCore.<Folder>` and remain internal unless an EF extension point requires visibility.

### 5.3 Options and Connection Lifecycle

The designed public entry points are:

```csharp
optionsBuilder.UseOpenGauss(connectionString, options => { /* optional configuration */ });
optionsBuilder.UseOpenGauss(existingOpenGaussConnection, options => { /* optional configuration */ });
```

- A null, empty or whitespace connection string fails immediately with `ArgumentException`. A supplied `DbConnection` that is not an `OpenGaussConnection` fails immediately with `ArgumentException`; unknown ADO.NET implementations are not silently accepted.
- The string overload creates and owns an `OpenGaussConnection`. A caller-supplied connection remains caller-owned: the provider opens and closes it as EF requires, never disposes the caller's object, and never rewrites its connection string. Pooling, TLS, timeouts and other connection behavior stay connector settings and are neither translated nor overridden.
- V1 has no `OpenGaussDataSource` overload. EF needs explicit open/close and transaction boundaries; wrapping data-source-owned commands introduces connection lease ambiguity. Add it only through a separate design and tests.
- The provider supports `OpenGaussCompatibilityMode` values `PG`, `A`, `B`, `C` and `D` in the same assembly. It derives the concrete SQL mode from an explicit connection-string/connection setting, accepts an explicit builder override, and defaults to PG. After opening, the Connector-resolved `OpenGaussConnection.CompatibilityMode` must match the provider's SQL mode; an `Auto` connection resolving to a different mode, or an unknown mode, fails with a configuration message and the provider closes any connection it opened. B-mode SQL uses backtick identifier quoting; PG/A/C/D use double quotes. Mode-specific literals, casts and DDL are adjusted or recorded as verified boundaries per mode rather than hidden in catch-all conversion.
- The connection string or supplied connection must have `Multiplexing=false` (the default). `Multiplexing=true` is rejected without rewriting caller settings, because EF's transactions, savepoints and `RETURNING` readback depend on an exclusive connection.
- The provider does not infer capabilities from `server_version`; openGauss reports 9.2.4, so PostgreSQL version gates do not apply. openGauss 7.0.0 LTS in PG mode is the tested baseline; other versions remain unverified until tested.
- Failure cleanup: validation failures after open, cancellation, `SaveChanges` exceptions or migration failures release provider-created connections, readers and transactions while leaving caller-owned objects usable.

### 5.4 Service Registration and Caching

- `OpenGaussOptionsExtension.ApplyServices` registers required relational services through `EntityFrameworkRelationalServicesBuilder`: `IDatabaseProvider`, `IRelationalConnection`, `ISqlGenerationHelper` and required factories/translators for type mapping, query SQL generation, update SQL generation, modification batches, migrations, history, database creation, transactions, value generation and design-time services. Register only services needed by the compiled target branch; reuse EF base implementations otherwise.
- The provider invariant/name is `OpenGauss.EntityFrameworkCore`; `OpenGaussDbContextOptionsBuilderExtensions` identifies this provider through the registered `IDatabaseProvider`, and `Database.IsOpenGauss()` checks that identity instead of inspecting connection types. `OpenGaussOptionsExtension` carries the compatibility mode and includes it in `GetServiceProviderHashCode`, `ShouldUseSameServiceProvider` and debug info so SQL-generation singletons are not shared across modes. Include mode in any provider model cache key when mode changes model annotations (for example value-generation conventions).
- Options use immutable `With*` copies attached to `DbContextOptions`, preserving unrelated EF extensions. `CommandTimeout` flows to created commands; migrations assembly/history table, query-splitting behavior and retry settings are covered by option-copy tests. Repeated `UseOpenGauss` calls follow EF's replacement semantics.
- Singletons hold configuration only; connections, commands, readers and transactions are created and disposed per operation/scope.

### 5.5 Default Type Mappings (P0)

| CLR type | Default openGauss type | Rules and boundaries |
| --- | --- | --- |
| `bool` | `boolean` | Parameter binding always specifies the boolean type; null parameters remain typed |
| `byte`, `sbyte`, `short` | `smallint` | Range validation follows EF/connector limits and is tested |
| `ushort`, `int` | `integer` | Provider validates unsigned-to-signed ranges |
| `uint`, `long` | `bigint` | — |
| `ulong` | `numeric(20,0)` | Never map to signed `bigint` |
| `float`, `double` | `real`, `double precision` | Non-finite values follow tested connector behavior |
| `decimal` | `numeric` | Unconstrained by default; `HasPrecision(p,s)` emits `numeric(p,s)`; precision and scale read/write are tested |
| `string` | `text` | `HasMaxLength(n)` maps to `character varying(n)`; `IsFixedLength()` maps to `character(n)`; UTF-8 database encoding is part of the tested profile |
| `byte[]` | `bytea` | `HasMaxLength` does not produce a fake binary length constraint |
| `Guid` | `uuid` | Connector handles textual/binary parameter conversion |
| `DateTime` | `timestamp without time zone` | Default requires `Kind=Unspecified`; explicit `HasColumnType("timestamp with time zone")` uses connector rules for UTC/local and is tested, including errors for mismatched kinds |
| `DateTimeOffset` | `timestamp with time zone` | Session timezone is never changed implicitly; comparisons and ordering are verified with explicit UTC values |
| `DateOnly`, `TimeOnly` | `date`, `time without time zone` | Supported on .NET 8 and later |
| `TimeSpan` | `interval` | Range and negative values follow verified connector behavior |
| `enum` | Integer mapping by default | EF value conversions use the underlying integer mapping; native enum types are deferred |
| `char`, unsupported array element types, nested/multi-dimensional arrays, ranges, JSON objects, spatial and custom types | Not claimed | Mapping/translation must fail clearly or remain explicitly unsupported; textual coercion is not used to fake support. Simple one-dimensional primitive arrays are covered by provider mapping/DDL/UNNEST tests and remain pending live evidence |

Additional rules:

- Every parameter carries an explicit `DbType`/`DataTypeName` through public ADO properties and `DBNull.Value` when null. The provider never relies on the server inferring untyped NULL. Tests cover `WHERE`, function arguments, `LIMIT`/`OFFSET` and `INSERT` defaults separately.
- `HasConversion` composes with underlying type mappings. A converter whose provider type has no mapping must fail during model validation. Converters guarantee EF round-trip semantics, not database ordering/comparison equivalence.
- Explicit store types are parsed only for the supported scalar type table. Unknown or extension-dependent types fail clearly and point to the deferred scope. Floating-point NaN/Infinity, extreme decimal precision and similar edges remain to-verify until the connector behavior is confirmed.

#### 5.5.1 Model Building and Conventions (P0)

- Reuse EF's relational conventions and provider-agnostic metadata. The provider supplies only what differs for openGauss: default type mappings, value-generation selection for integer keys, store object naming/quoting and any required validations.
- P0 model-building coverage is the six relational families used by the specification suites: one-to-many, many-to-one, one-to-one, many-to-many (including skip navigations), table-per-hierarchy inheritance and owned types. It includes primary/alternate keys, foreign keys with delete behaviors, unique constraints, indexes, shadow properties and schema/table/column mappings.
- P1 adds TPT/TPC inheritance, table splitting, complex types and other non-default mapping shapes only with their own tests. The provider does not introduce a naming-convention package; external plugins may compose with EF's conventions, but they are outside this repository's acceptance unless tested with this provider.
- Model validation must reject impossible mappings, unsupported store types and unsupported delete-behavior combinations with standard EF model-validation exceptions. Generated DDL for each supported family is covered by `MIG-01`/`SCH-02` tests; representative CRUD and query tests prove the model actually executes.

### 5.6 SQL Generation, Queries and Writes

**SQL and identifiers**

- Every generated identifier is double-quoted with embedded `"` escaped. With no configured schema, names are emitted without a `public.` prefix so openGauss `search_path` decides the target. Explicit schemas produce qualified names. Reverse engineering filters by `current_schema()` or authorized schemas; it never assumes an unqualified object landed in `public`.
- Generated SQL uses named parameters such as `@p0`; `OpenGaussConnector` performs placeholder rewriting for the resolved mode, including B-mode `?` routing when a user's raw SQL contains positional markers. The provider does not hand-generate `$n`. Parameter names and literal `@`/`:`/`?` characters, comments and casts are covered by connector-parser compatibility tests. Identifier quoting is mode-aware: PG/A/C/D use double quotes and B uses backticks.
- String literals and defaults follow standard SQL escaping. `LIKE` patterns escape `%`, `_` and the escape character, using `ESCAPE` so `Contains`/`StartsWith`/`EndsWith` user input is not treated as a wildcard.

**Queries (P0)**

- Use EF's relational query pipeline and implement the query SQL generator plus required translators for projections, predicates, ordering, `Distinct`, `Skip`/`Take` (including offset-only and empty pages), inner/left/cross joins, correlated subqueries, `Any`/`All`, `Count`/`LongCount`/`Sum`/`Average`/`Min`/`Max`, `GroupBy` aggregates, `Union`/`Concat`/`Except`/`Intersect`, and `Include`/`ThenInclude` (including filtered includes). Tracking modes cover `AsNoTracking`, `AsNoTrackingWithIdentityResolution` and query-splitting behavior.
- Base expressions include arithmetic, comparisons, boolean logic, nullable three-valued logic, `CASE`, `COALESCE`, casts and basic numeric rounding. String translations: `Length`, `ToLower`/`ToUpper`, `Trim`/`TrimStart`/`TrimEnd`, `Contains`/`StartsWith`/`EndsWith`, `Substring`, `Replace`, `Concat`, index-based `IndexOf` and `EF.Functions.Like` with SQL `ESCAPE`. Date/time members and basic add/subtract for years, months, days, hours, minutes and seconds are version-tested. Unsupported `StringComparison`, culture-dependent overloads or `EF.Functions.Collate` throw a standard translation exception and never fall back to client evaluation.
- Primitive collection `Contains` follows each EF version: EF8/9 must not assume EF10's multiple-scalar parameter mode. EF10 must honor `ParameterTranslationMode`, `EF.Constant`, `EF.Parameter` and `EF.MultipleParameters`. Only scalar types and collection shapes covered by tests are claimed; empty collections, nulls and duplicates have SQL assertions.
- Raw SQL covers `FromSqlRaw`/`FromSqlInterpolated`, `SqlQueryRaw`/`SqlQuery` and `ExecuteSqlRaw`/`ExecuteSqlInterpolated` as P0 for parameterization, composability where EF supports it, and materialization. Parameter naming and `RETURNING` interactions are tested, with branch-specific EF limits recorded.
- `ExecuteUpdate`/`ExecuteDelete`: single-table set-based update/delete is P0, following EF8/9 expression-tree setters and EF10's ordinary lambda setter API. Joined updates or unverified complex bulk shapes are not promised until tested.
- Unsupported expressions throw standard EF translation errors; predicates are never silently evaluated on the client. Complex `GroupBy`, custom comparers, JSON paths and collection projections stay P1/deferred until tests promote them.

**Writes, concurrency and transactions**

- INSERT supports database defaults, default/computed readback and database-generated keys. Generated values are read within the same command/connection using `RETURNING` or EF's relational readback commands. Integer auto-increment keys follow D5 (`serial`/`bigserial`); non-integer keys are never pretended to be auto-generated without an explicit value generator.
- UPDATE/DELETE includes original values in `WHERE`, uses optimistic concurrency tokens, and derives concurrency results from `RETURNING`/affected counts and read values. Zero affected rows raise EF's `DbUpdateConcurrencyException`. Failed `SaveChanges` raises `DbUpdateException` with the connector exception preserved as an inner exception; SQLSTATE and cancellation causes are not swallowed.
- Explicit `BeginTransaction`/`Commit`/`Rollback`, `UseTransaction` and implicit `SaveChanges` transactions are orchestrated by EF; the provider only creates and validates the underlying transaction. Savepoints map to connector `Save`/`Rollback(name)`/`Release(name)`. Tests cover save changes inside a transaction, rollback to a savepoint after failure, connection reuse and cancellation. Only tested isolation levels are claimed: ReadCommitted is the baseline, RepeatableRead is tested with the connector baseline, and Serializable/ReadUncommitted become promises only after live proof.
- Local ambient enlistment (`TransactionScope`) is a P1 feature (`TXN-03`) tested only after the connector's local enlistment path is verified through the provider. Distributed transaction promotion is not supported.
- `EnableRetryOnFailure` retries only confirmed transient SQLSTATEs/connection failures and respects EF `ExecutionStrategy` transaction rules. It never retries unknown commit outcomes, cancellation, syntax/constraint errors, migrations, `EnsureCreated` or `EnsureDeleted`. Additional SQLSTATEs are format-validated. The default transient list is fixed in the behavior document only after being reproduced against openGauss, not copied blindly from PostgreSQL.
- Batching follows D6: batch size 1 first. `SaveChanges` still follows EF dependency ordering and generated-value propagation. Multi-row SQL is enabled only after tests cover generated keys, row counts, failure position, rollback and concurrency, and must not require `ReWriteBatchedInserts`.

### 5.7 Schema and Migrations

- `CanConnect` and existence checks use public connection/command APIs. Distinguish a missing object from authentication/permission failure and network failure; do not treat every exception as “not exists”. `EnsureCreated` creates tables, keys, indexes and sequences for the current model; it does not implicitly create databases/schemas or change `search_path`.
- `EnsureDeleted` follows EF's standard relational semantics, which may drop the database. Documentation must warn prominently; the default test suite never calls it, and live tests invoke it only against a dedicated test database with authorized cleanup.
- The migrations history table is unqualified by default and follows `search_path`; `MigrationsHistoryTable(name, schema)` overrides it. The table uses a `varchar(150)` migration ID primary key and a `varchar(32)` product version. Applied-migration queries, inserts and existence checks use ordinary parameterized SQL and never connector internals.
- Migration concurrency: EF9/10 implement `IHistoryRepository.AcquireDatabaseLock` using a transaction-scoped `LOCK TABLE <history> IN EXCLUSIVE MODE` on the migration connection's active transaction, matching EF's `LockReleaseBehavior.Transaction` lifecycle. The lock is released by commit/rollback; no separate idle connection holds it. EF8 has no database-lock API, so concurrent migrations require external serialization and are documented as such. If table locking conflicts with openGauss transaction/DDL behavior in any mode, live tests must justify any replacement (for example a named lock) before the contract changes; PostgreSQL advisory locks are not assumed.
- The migrations SQL generator covers, per branch: `CreateTable`/`DropTable`/`RenameTable`, `AddColumn`/`DropColumn`/`AlterColumn`/`RenameColumn`, primary/foreign/unique constraints, regular and unique indexes with renames where EF emits them, create/drop/alter sequences, comments, raw `Sql` operations and `DropSchema` only when explicitly authorized. Migration data operations produced by `HasData` (`InsertData`, `UpdateData`, `DeleteData`) are P0 and must round-trip seed rows. Generated columns, triggers, complex column-type changes and concurrent indexes remain P1/unsupported and fail clearly or are recorded as boundaries.
- Each migration runs in EF's relational transaction strategy by default, and live tests verify that DDL rollback works on failure. If a specific openGauss DDL cannot be transactional, record the exact operation and define a safe explicit sequence or restriction; do not assume full PostgreSQL parity.
- Idempotent scripts and CLI bundle/`--no-build` flows are P1. They become commitments only after version-specific migrations-generator signature changes are handled and at least one live upgrade/rollback script cycle passes.
- Runtime seeding hooks (`UseSeeding`/`UseAsyncSeeding`) are P1 and exist only on EF Core 9/10; EF Core 8 has no such API. `HasData` model seeding and its migration operations remain the P0 path on all branches.

### 5.8 Reverse Engineering and Design Time

- Provide the design-time assembly entry point (`DesignTimeProviderServices`) and register the provider code generator, database model factory, C# runtime annotation/code-generation adapters and `IProviderConfigurationCodeGenerator`. Generated code must configure `UseOpenGauss(...)` and must not leak internal types.
- Reverse engineering first uses public `OpenGaussConnection.GetSchema` collections: Tables, Columns, Views, Indexes, IndexColumns, Constraints, ForeignKeys, Sequences and related collections. Metadata missing or unreliable there (for example identity auto-increment, detailed defaults/generation expressions or constraint details) may be read through read-only `pg_catalog`/`information_schema` queries executed through public commands. Every query is bound to openGauss 7.0.0; never use Npgsql internal classes or PostgreSQL-only catalog columns that were not verified.
- Initial scaffolding covers tables, views, ordinary columns and base types, primary keys, foreign keys, unique constraints, regular/unique indexes and recognized defaults/sequences. `serial`/`nextval` must round-trip as auto-increment. Unrecognized or unsupported types use `IOperationReporter` warnings and are skipped/degraded explicitly rather than generating incorrect CLR types. Table/column/schema filtering and name preservation are tested.
- Compiled models are P1. If implemented, each branch must prove a `dotnet ef dbcontext optimize` → compile → runtime load and query loop, with provider annotations, value generation and type mappings self-contained. Precompiled queries and Native AOT are not in the first release.

### 5.9 Diagnostics, Logging and Security

- Reuse EF's relational log events and sensitive-data-logging switch. Parameters are not logged by default; when sensitive-data logging is enabled, EF controls the output, and the provider never separately logs connection strings or passwords.
- Preserve connector `PostgresException` SQLSTATE/details as inner exceptions. Wrap only when the provider adds context. Cancellation preserves `OperationCanceledException` and releases resources. `DbUpdateException.Entries`, concurrency exceptions and interceptor ordering follow the standard EF pipeline; the provider does not replace save orchestration.
- Do not bridge connector process-wide log providers or mutate `OpenGaussLogManager`, TLS, authentication or pooling defaults. EF and the connector keep their own diagnostics. No provider-specific `ActivitySource` is added in the first release.

### 5.10 Feature Scope and Priorities

The [Feature Inventory](efcore-opengauss-feature-inventory.md) is the single enumerated list of capabilities, stable IDs, priorities and acceptance criteria. `P0` features are required for the first stable release on each branch; `P1` features become commitments only after their tests and documentation are merged. Explicitly deferred capabilities are listed in the design non-goals (§1.3) and the inventory's deferred table; they are not counted as planned features. This document describes architecture and contracts, while the inventory and development progress own feature status and acceptance tracking.

## 6. EF Core 8/9/10 Differences and Branch Rules

| Difference | EF Core 8 | EF Core 9 | EF Core 10 | Affected modules and handling |
| --- | --- | --- | --- | --- |
| TFM / C# | `net8.0` / C# 12 | `net9.0` / C# 13 | `net10.0` / latest | Branch-local `Directory.Build.props`; no shared binaries |
| Parameterized collections / query parameters | `EF.Parameter` exists; `EF.Constant` availability depends on the 8.x patch; default collection parameter shape differs from 9/10 | Supports collection translation options, but not EF10's multiple-scalar mode | `ParameterTranslationMode` (default: multiple scalar parameters), `EF.MultipleParameters`, simplified parameter names | Query translation and `OpenGaussDbContextOptionsBuilder` are branch-local. EF10 honors all three modes; EF8/9 do not expose EF10-only APIs; tests use only APIs available on that version |
| `ExecuteUpdate`/`ExecuteDelete` | Expression-tree setters | Same as EF8 | Ordinary lambda setters, expanded bulk shapes | Bulk DML visitors are implemented independently per branch; no shared source |
| Migration lock / history | No `IMigrationsDatabaseLock` or `AcquireDatabaseLock` | Adds `IHistoryRepository.AcquireDatabaseLock` and `IMigrationsDatabaseLock` | Same as EF9 | EF8 documents external serialization; EF9/10 implement an explicit lock with concurrency tests |
| Migrations generator signatures | Older signatures | Parameter-type changes such as `IndexOptions` | Idempotent-script and generated-column nullability changes | Each branch overrides only its version's `MigrationsSqlGenerator` methods and reruns SQL assertions |
| Query filters | Unnamed filters only; `IgnoreQueryFilters()` disables all | Same as EF8 | Named filters with selective disabling | EF owns filter composition; each branch adds named/combined-filter query regressions to confirm caching and SQL generation |
| Design-time / model features | Baseline design-time and compiled models | Single-transaction migrations, pending-model checks, seeders and other base features | Complex types, JSON and expanded bulk APIs | Claim only provider features with tests; EF base functionality does not automatically imply openGauss support |
| Specification test package | Pinned 8.0.x matching version | Pinned 9.0.x matching version | Pinned 10.0.x matching version | Each branch pins and tests its own package and does not share test code across majors without adaptation |

Branch implementation rules:

1. A branch's provider code compiles only against its EF major and references only that major's EF packages. Do not target multiple EF majors in one project or imitate multi-version support with `#if NET10_0_OR_GREATER`.
2. Treat EF internal and semi-public APIs as version-local. Verify signatures and behavior of `IQuerySqlGeneratorFactory`, `QuerySqlGenerator`, `IUpdateSqlGenerator`, `ModificationCommandBatch`, `MigrationsSqlGenerator`, `IHistoryRepository` and design-time interfaces on the target branch. Never hide an API change behind reflection or broad catch blocks.
3. Shared algorithms exist in this design or in reviewed porting notes. Synchronization means deliberate item-by-item porting with independent tests, not merging another version branch.
4. EF patch updates on 8.x/9.x/10.x rerun that branch's tests and package checks. Connector version changes are treated as interface changes and rerun all three branch package-consumer tests.
5. Compatibility modes are not separate branches. Every EF major branch carries one provider that handles PG, A, B, C and D; mode-specific SQL/type/DDL behavior is selected from the options/connection mode and tested in the matrix for that branch. A mode-specific fix must not fork the provider or be merged between EF majors.

## 7. Testing and Acceptance Strategy

| Layer | Purpose | Default CI | Pass condition |
| --- | --- | --- | --- |
| Unit tests | Options/validation, SQL and identifier assertions, type mappings, parameters, `RETURNING`, cache/service registration | Yes | No database; minimal assertions for every SQL and error path |
| Functional tests | Real EF model/query pipeline execution for translation, tracking and change orchestration; offline SQL checks may use intercepting/stub connections | Yes | No real database; complements unit tests rather than duplicating them |
| Specification tests | Reference the `Microsoft.EntityFrameworkCore.Relational.Specification.Tests` matching the EF major and extend provider fixtures; selected model-building/relational families | Yes for offline portions | Selected and skipped classes are recorded with reasons; skips never count as passes |
| Package-consumer test | Consume only the packed provider and public `OpenGaussConnector`; verify EF dependency ranges, the exact connector pin, asset paths and basic CRUD/transactions | After packing | Isolated restore and execution pass; no leaked project references |
| Tooling consumer | `dotnet ef migrations add/script/database update`, `dbcontext scaffold` and related CLI flows | After packing or manually | Generated code configures `UseOpenGauss` and compiles/runs |
| Live tests | Real openGauss 7.0.0 LTS databases in PG, A, B, C and D modes: types, queries, concurrency, transactions, savepoints, migrations, reverse engineering and retry cases | No (explicit opt-in) | Record version/mode/runtime/TLS/provider/connector plus commands; only authorized objects are touched and cleaned up; mode environments without evidence are listed as unverified |

- Live configuration comes only from externally injected environment variables or protected inputs, for example `OPENGAUSS_RUN_LIVE_TESTS=1` and `OPENGAUSS_TEST_DB`; no default password is committed. Test output records only redacted stage, SQLSTATE, type and row-count information.
- Concurrency, cancellation and failure paths must cover at least: concurrency-token conflict, unique-constraint violation, invalid SQL, connection-open failure, transaction rollback, savepoint rollback, migration failure, pre-canceled and in-flight cancellation, and non-retryable errors.
- Every known limitation needs a negative or boundary test (unknown/mismatching compatibility mode rejected, mode-incompatible identifier quote rejected, unknown type/unsupported expression rejected, EF8 migration-lock absence documented and tested), so an unimplemented feature is never mistaken for support.
- Package checks confirm only the target `lib/netX.0` asset exists, with README/symbol files as configured, no other-version assemblies, and the expected dependency groups and ranges. Run `dotnet nuget verify` if signing is enabled and keep NuGet audit enabled per CI configuration.

## 8. Risks, Dependencies and Open Questions

| ID | Risk or open question | Impact | Closure path | Status |
| --- | --- | --- | --- | --- |
| R1 | Connector `0.2.0` is published with the reviewed fixes; the connector repo still contains later `0.5.0` references | Restore failure or reliance on missing APIs | Treat public NuGet versions as authoritative; the provider pins exact `[0.2.0]`; adopting any later connector release is an explicit upgrade task | Closed for `0.2.0` |
| R2 | Package name/prefix `Sharp.OpenGauss.EntityFrameworkCore` and `UseOpenGauss` are not yet confirmed by the user | Renaming after first publish is costly | Review and confirm D4; verify the NuGet ID again before publishing | Open |
| R3 | No public `cocosip/efcore.opengauss` exists; a private baseline may have different naming or APIs | Naming/API mismatch | User provides the internal baseline or confirms this design's naming | Open |
| R4 | No openGauss 7.0.0 LTS database and credentials are assigned for provider live tests; connector live results are not provider acceptance | Acceptance blocked or falsely reported complete | User/operations provides an authorized test database, cleanup scope and secret injection; start with a read-only/connection probe | Open |
| R5 | All-mode scope and per-mode SQL/type/DDL differences (A/B/C/D) | Unified mode support required; connector live evidence for C/D is limited | Mode-aware SQL/type/DDL contracts and live matrix per mode; defer a specific mode capability only with explicit boundary evidence | In progress |
| R6 | Savepoints, isolation levels, `RETURNING`, transactional DDL and migration locks are not yet verified in provider scenarios on openGauss | Rework or alternative SQL may be required | Each owning task writes failing tests and collects live evidence; unsupported cases never enter the support claim | To verify |
| R7 | openGauss reports `server_version` 9.2.4 and lacks named function arguments; connector working-tree fixes now expose identity columns through `GetColumnSchema`/`GetSchemaTable` and `GetSchema("Columns")` | Wrong reverse engineering or false version gates | Use connector public version/mode properties, keep `serial`/`nextval` migration baseline, never branch on PostgreSQL version numbers; verify reverse engineering against the fixed connector | Known limitation; live verification pending for provider |
| R8 | Custom-handler registration is public (`AddTypeResolverFactory`) but its base types live under `Internal` namespaces | Extension types cannot depend on a stable public API yet | First release maps connector-supported standard scalars only; do not bypass by referencing Internal namespaces, reflection or `InternalsVisibleTo` | Known boundary |
| R9 | EF Core 8/9 are past upstream support (2026-11-10), but the repository still maintains the lines | Security and tooling upkeep | Each branch pins verified patch versions and records dependency versions; never extrapolate EF10 results to 8/9 | Known constraint |
| R10 | Default CI has no database, so live conclusions depend on the environment | Local passes can drift from current results | Rerun the live matrix on each release/dependency update and record the environment fingerprint; default CI stays offline | Process constraint |

## 9. References

- [cocosip/efcore.oceanbase](https://github.com/cocosip/efcore.oceanbase): repository layout, `.gitignore`/`.gitattributes`, central package management, branch and CI templates, documentation ownership patterns.
- [cocosip/opengauss-connector-dotnet](https://github.com/cocosip/opengauss-connector-dotnet): `OpenGaussConnector` public API, verified compatibility-mode scope and catalog limitations (`docs/`, `src/OpenGaussConnector/`).
- [NuGet: OpenGaussConnector](https://www.nuget.org/packages/OpenGaussConnector): available versions `0.1.0` and `0.2.0`; `0.2.0` adopted on 2026-12-22.
- [npgsql/efcore.pg](https://github.com/npgsql/efcore.pg): reference only for EF relational-provider structure and version differences; not a runtime dependency.
- [EF Core 9 What's New](https://learn.microsoft.com/ef/core/what-is-new/ef-core-9.0/whatsnew), [EF Core 9 Breaking Changes](https://learn.microsoft.com/ef/core/what-is-new/ef-core-9.0/breaking-changes), [EF Core 10 What's New](https://learn.microsoft.com/ef/core/what-is-new/ef-core-10.0/whatsnew), [EF Core 10 Breaking Changes](https://learn.microsoft.com/ef/core/what-is-new/ef-core-10.0/breaking-changes), and [Writing a Database Provider](https://learn.microsoft.com/ef/core/providers/writing-a-provider).
