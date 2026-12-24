# Repository collaboration rules

Read the [documentation index](docs/README.md), [design baseline](docs/efcore-opengauss-design.md),
[feature inventory](docs/efcore-opengauss-feature-inventory.md) and
[development progress](docs/efcore-opengauss-development-progress.md) before changing code.
Follow the [repository guidelines](docs/repository-guidelines.md).

## Current scope and branch policy

- The current implementation increment is EF Core 10 on `net10.0` (`LangVersion` latest).
  EF Core 8 and 9 are separate long-lived branches (`efcore/8.0`, `efcore/9.0`); do not add
  multi-targeting or `#if` compatibility shims for them in this branch.
- EF Core 10 develops and stabilizes directly on the long-lived `efcore/10.0` branch.
  EF Core 8 and 9 use their own `efcore/8.0` and `efcore/9.0` branches. `master` stays the
  documentation/shared-policy baseline and `dev` is reserved for the next EF major
  (EF Core 11), matching the reference repository layout in `efcore.oceanbase`. Do not
  merge EF Core 10 provider work into `dev` or `master`, and never merge another
  version's provider source into this branch.
- Do not push, create tags or publish packages without explicit user authorization.

## Provider and Connector boundary

- The provider calls only public `OpenGaussConnector` APIs (and public EF Core APIs).
  Do not reference `OpenGaussConnector.Internal.*`, use reflection over Connector
  internals, add `InternalsVisibleTo` for Connector internals, or reimplement protocol,
  authentication/TLS, pooling, parameter rewriting or wire codecs.
- If an EF requirement needs a Connector change, document the exact gap and required
  public API in the progress/inventory documents and report it to the user for a separate
  Connector fix. Do not bypass the boundary as a workaround.
- `Npgsql` and `Npgsql.EntityFrameworkCore.PostgreSQL` are reference material only and
  must not become runtime dependencies. Likewise, never wrap the OceanBase provider.
- All openGauss compatibility modes exposed by the Connector — PG, A, B, C and D — are
  supported together in this single provider per EF Core branch. Do not create
  per-mode branches, projects or packages. Mode is a first-class provider option/SQL
  dimension: B uses backtick identifiers, PG/A/C/D use double quotes. Derive an explicit
  mode from connection settings or `CompatibilityMode(...)`, default to PG when
  unspecified, validate the Connector-resolved mode after opening, reject mismatches and
  unknown modes, and never infer capabilities from the reported `server_version`.
  Reject `Multiplexing=true` in every mode.
- The provider owns EF options/services, model conventions, SQL generation, update
  orchestration, migrations, schema creation and reverse engineering. The Connector owns
  connections, commands, parameters, readers, transactions and low-level type codecs.

## Implementation conventions

- Use central package management (`Directory.Packages.props`) and the settings in
  `Directory.Build.props`: nullable enabled, implicit usings disabled, warnings as errors,
  deterministic builds, the matching EF Core dependency range and the Connector
  versions declared in `Directory.Packages.props`.
- Keep implementation namespaces under `OpenGauss.EntityFrameworkCore.*`; public entry
  points follow design §3.1 (`UseOpenGauss` and `IsOpenGauss` in
  `Microsoft.EntityFrameworkCore`).
- Prefer EF Core relational base services. Add a provider class only where SQL, type
  mapping, conventions, DDL or catalog behavior actually differs. No speculative
  interfaces or single-implementation factories.
- Generated SQL is mode-aware: quoted identifiers use the resolved mode (backticks in B,
  double quotes in PG/A/C/D), `@pN` parameters are used without hand-generating `$n`,
  and `RETURNING` clauses are named. Do not hardcode `public`; unqualified objects
  follow the server `search_path`. Mode must participate in the options/service-provider
  cache key (and model cache key when it affects model annotations).
- Map only the scalar types claimed in design §5.4. Every bound parameter must carry an
  explicit public ADO type (`DbType` and/or `DataTypeName`, with `DBNull.Value` for null).
  Unknown store types and unsupported expressions fail with standard EF errors or a
  clear provider exception; they never silently fall back to client evaluation.
- First-release keys use `serial`/`bigserial`/`smallserial` through provider conventions
  and migrations (D5). Modification commands default to one SQL command per batch;
  `MaxBatchSize(n)` is explicit opt-in (D6).
- Provider options are immutable `With*` copies; singletons hold configuration only.
  Never mutate caller connection strings, Connector logging, TLS, authentication or pool
  settings.

## Tests and evidence

- Default CI and the default solution must stay offline: unit tests, SQL/flow assertions,
  and selected official relational specification tests. Real-database tests belong to
  `LiveTests`, are opt-in through environment variables, and are never reported as run
  when skipped.
- Non-trivial logic needs one minimal runnable check that fails if the behavior breaks.
  Cover positive paths and negative/boundary paths (invalid modes, unknown types,
  nulls, concurrency, cancellation, rollback, unsupported shapes).
- Package verification must inspect the packed artifact and run an isolated consumer
  that uses only the packed provider and public NuGet packages. Do not leak
  `ProjectReference`s or Connector source into that consumer.
- Never commit passwords, connection strings, User Secrets or machine-specific absolute
  paths. Live configuration comes from externally injected environment variables.
- Record completed work in the existing feature/progress rows with the exact command,
  environment profile and artifact path under ignored `artifacts/`. A skipped or
  unexecuted check is never evidence of a pass.

## Documentation and maintenance

- Keep repository documentation in English and use repository-relative links.
- Keep docs free of fixed Connector versions, ephemeral commit hashes, CI run IDs and
  duplicated verification logs; reference the owning configuration or evidence document.
- Update the owning document in place; do not create a new status/progress document for
  each feature or test run. Preserve stable feature/task IDs and do not renumber them.
- Before claiming a feature is implemented or verified, update its inventory state only
  with corresponding code and evidence. Separate implementation from live acceptance.
- Build/package/test outputs stay under ignored directories (`artifacts/`, `bin/`, `obj/`,
  `TestResults/`). Preserve the user's uncommitted changes.
