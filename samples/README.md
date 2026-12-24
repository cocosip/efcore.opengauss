# openGauss EF Core samples

Run these console projects manually from the repository root with the .NET 10 SDK. Both projects
live outside the default CI solution and report individual passes and failures in the terminal.
They use unique `EFG_` tables in the selected database or schema and clean them up with
`DROP TABLE ... CASCADE`; use an authorized test database only.

**Release-verified at `10.0.0` (`net10.0`) on 2026-12-24.** In a clean-clone release
walkthrough on fresh openGauss 7.0.0 LTS PG/A/B/C/D databases, the feature probe passed
**60/60 dry-run and live** (12 scenarios × 5 modes), and the migration validation sample
passed **generate-only and live** (apply, insert, upgrade, rollback preserve/reapply
twice, rollback to zero and cleanup) in all five modes. Evidence is recorded in the
[development progress](../docs/efcore-opengauss-development-progress.md).

Both projects read the live connection string from environment variables; connection strings
stay local and are never committed:

- `OPENGAUSS_TEST_CONNECTION_STRING_<MODE>` (for example `OPENGAUSS_TEST_CONNECTION_STRING_PG`)
- or `OPENGAUSS_TEST_CONNECTION_STRING` when running a single mode.
- `OPENGAUSS_TEST_COMPAT_MODE` optionally selects the default mode (`PG`, `A`, `B`, `C`, `D` or
  `all`). Pass `--mode` to override it.

## Feature probe

`OpenGaussProviderFeatureProbe` runs each scenario independently per mode. It covers generated
and composite keys, relationships with explicit and implicit join tables, owned and split
entities, TPH/TPT/TPC inheritance, a scalar-type matrix with defaults, LINQ grouping and
pagination, named query filters and tracking, parameterized raw SQL, bulk DML, optimistic
concurrency and savepoints.

```powershell
dotnet run --project samples/OpenGaussProviderFeatureProbe -- --list
dotnet run --project samples/OpenGaussProviderFeatureProbe -- --dry-run --mode all
dotnet run --project samples/OpenGaussProviderFeatureProbe -- --mode PG --only scalar
```

`--dry-run` builds the models and renders DDL without connecting. `--sync` uses synchronous EF
operations in the selected scenarios; the default live run uses asynchronous EF operations.
`--mode all` with a live run requires a connection string per mode; when only
`OPENGAUSS_TEST_CONNECTION_STRING` is set, run one mode at a time.

## Migration validation

`OpenGaussProviderValidation` uses PowerShell 7 and an EF Core 10 `dotnet-ef` tool. Its runner
scaffolds `InitialJournal` and `AddJournalNotes` with `dotnet ef migrations add` for each selected
mode. Each run leaves the generated C# files, snapshot, and forward, idempotent and rollback SQL
under its own `artifacts/sample-migrations-*/` directory, printed in the terminal.

```powershell
./samples/OpenGaussProviderValidation/Run-Migrations.ps1 -Mode PG -GenerateOnly
./samples/OpenGaussProviderValidation/Run-Migrations.ps1 -Mode All
```

The initial migration creates a journal and a detail table with a composite primary key, a
foreign key and a unique index. The live console applies the compiled migrations through EF,
inserts a journal and its detail row, then reads and updates the journal after the upgrade. It
verifies that the relationship survives the upgrade and rollback, reapplies the upgrade twice,
and rolls back to zero. It checks migration history and verifies cleanup of all sample tables.
The exported SQL files are available for inspection or use with the respective database
clients. `-GenerateOnly` performs the scaffolding and SQL generation offline.
