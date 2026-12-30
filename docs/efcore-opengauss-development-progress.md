# efcore.opengauss Development Progress

Current EF Core 8 verification summary, release gates and remaining work. Feature
definitions, stable IDs, states and the complete deferred-capability backlog are owned by
the [feature inventory](efcore-opengauss-feature-inventory.md). Architecture contracts are
in the [design baseline](efcore-opengauss-design.md).

| Item | Value |
| --- | --- |
| Branch / target / release version | `efcore/8.0` / `net8.0`, release `8.0.1` |
| Acceptance environment | openGauss 7.0.0 LTS single-node, PG/A/B/C/D |
| Package dependencies | Managed in [Directory.Build.props](../Directory.Build.props) and [Directory.Packages.props](../Directory.Packages.props) |
| Last updated | 2026-12-30 |

## 1. Current Status

- **Previous release:** `Sharp.OpenGauss.EntityFrameworkCore` `8.0.0` is published on NuGet from
  tag `v8.0.0`. Branch and tag CI passed on Windows, including Release tests, pack and
  package-shape validation, the isolated package consumer in PG/A/B/C/D and Trusted
  Publishing.
- **Release preparation:** version `8.0.1` is prepared in
  [Directory.Build.props](../Directory.Build.props), package-consumer defaults,
  `Verify-Package.ps1` and the release documentation. Public provider APIs and the EF Core
  dependency range are unchanged. Tag `v8.0.1` and NuGet publication are pending the
  authorized tag push.
- **Offline verification:** default solution **245 passed / 0 failed / 0 skipped** (unit
  219, functional 17, specification 9).
- **Test infrastructure:** `global.json` selects Microsoft.Testing.Platform. All test
  projects use `xunit.v3`; official EF relational specification bases remain compiled
  against xUnit 2 and are adapted through generated xUnit v3 partial test adapters with a
  legacy extern alias. The Release build and `dotnet test OpenGauss.EntityFrameworkCore.slnx -c Release`
  were re-run with the same counts; query-spec discovery lists 189 tests.
- **Dependency refresh:** after upgrading the Connector package pins in
  [Directory.Packages.props](../Directory.Packages.props), the Release build, default
  solution tests, pack/package-shape with isolated offline consumer (5/5 modes), live
  provider suite (PG full-fixture 206/0/0; A/B/C/D base 192/0/2) and per-mode query
  specification suite (179/10/0) were re-run and passed on openGauss 7.0.0 LTS. No
  provider source change was required.
- **Live verification (openGauss 7.0.0 LTS, PG/A/B/C/D):**
  - Provider suite: full-fixture PG **206 passed / 0 failed / 0 skipped** (restricted
    permission and delete fixtures); A/B/C/D **192 passed / 0 failed / 2 skipped**. Base-fixture
    walkthrough: **192 passed / 0 failed / 2 skipped per mode**.
  - Official query specification suite: **179 passed / 10 skipped / 0 failed per mode**.
  - Isolated packed consumer: **5/5 modes** offline and live; `dotnet ef` migration
    add/script/update/rollback and scaffold compile passed in all modes.
  - Samples: feature probe **60/60** dry-run and live; migration validation sample PASS in
    all five modes (apply, insert, upgrade, rollback, reapply and cleanup).
- **Feature state:** **68 of 69 features are `Verified`**; MIG-07 (`UseSeeding`/
  `UseAsyncSeeding`) is **not applicable on EF8** because it is an EF9+ API. The
  [inventory](efcore-opengauss-feature-inventory.md) is the single source of truth;
  skipped or unexecuted tests are not counted as passes.
- **Scope:** this is a first-release scope claim, not full EF Core/openGauss parity.
  Multiranges, PostGIS, precompiled/AOT, EF multiplexing, distributed transaction promotion
  and environments outside the fixed scope remain deferred (see section 4).
- **Other branches:** EF Core 10 (`10.0.1`) and EF Core 9 (`9.0.1`) are prepared
  independently on `efcore/10.0` and `efcore/9.0` (`10.0.0`/`9.0.0` published) with
  branch-local source, tests and acceptance evidence. EF8 evidence does not replace their
  acceptance.
- **EF8 API boundaries:** parameterized collections default to one array parameter with
  no `EF.Constant` and empty inline collection roots fail; integer XOR is not SQL
  translated; migrations have no database lock and require external serialization;
  `PendingModelChangesWarning` and `UseSeeding`/`UseAsyncSeeding` are EF9+ APIs.

## 2. Release Gates and Remaining Work

| Gate / task | State | Done condition / status |
| --- | --- | --- |
| Branch CI on Windows and Linux | Passed | Release build/test of the default solution, pack and package-shape verification |
| Tag package consumer | Pending for `v8.0.1` | Previous `v8.0.0` tag run verified; `v8.0.1` tag CI will run the isolated package consumer in PG/A/B/C/D |
| Release execution | Prepared; tag/publish pending | `8.0.1` version and docs are prepared; tag `v8.0.1` and NuGet publication are pending the authorized tag push, while `8.0.0` is published |
| Sibling branches | Prepared | `efcore/10.0` (`10.0.1`) and `efcore/9.0` (`9.0.1`) are prepared with branch-local evidence; their tag/publish executions are pending |

Release gates for `8.0.1` close when tag verification, the isolated package consumer and
NuGet publication pass. Remaining work is limited to the deferred capabilities in section 4
and the known limits below.

## 3. Verification Summary

| Scope | Command / trigger | Result |
| --- | --- | --- |
| Offline gate | `dotnet test OpenGauss.EntityFrameworkCore.slnx -c Release` | 245 passed / 0 failed / 0 skipped |
| Pack and package shape | `dotnet pack src/OpenGauss.EntityFrameworkCore/OpenGauss.EntityFrameworkCore.csproj -c Release -o artifacts/release` and `Verify-Package.ps1` | `lib/net8.0`; shape and isolated offline consumer pass in 5/5 modes |
| Release preparation (`8.0.1`) | Version bump in `Directory.Build.props`, consumer defaults and `Verify-Package.ps1`; Release build, offline gate, pack and isolated offline consumer | Build 0/0; offline 245/0/0; package `8.0.1` shape and isolated offline consumer 5/5 modes |
| Dependency refresh | Release build, offline gate, pack + isolated consumer, live provider PG/A/B/C/D and query specification per mode | Build 0/0; offline 245/0/0; package 5/5; live PG 206/0/0, A/B/C/D 192/0/2; query spec 179/10/0 per mode |
| Live provider matrix | `OPENGAUSS_RUN_LIVE_TESTS=1` with mode-specific connection variables | PG 206/0/0 full-fixture; A/B/C/D 192/0/2; base fixture 192/0/2 per mode |
| Official query specification | `OPENGAUSS_QUERY_SPEC_CONNECTION_STRING_<MODE>` and `dotnet test` of `QuerySpecificationTests` | 179 passed / 10 skipped / 0 failed per mode (last live run; 189 tests discovered after the xUnit v3 adapter migration) |
| CLI tooling | Isolated packed feed plus `dotnet ef` migrations add/script/update/rollback and scaffold | Pass in PG/A/B/C/D; generated models compile |
| Samples | `OpenGaussProviderFeatureProbe` and `samples/OpenGaussProviderValidation/Run-Migrations.ps1` | Probe 60/0 dry-run and live; migration sample PASS in all modes |

Raw logs belong under ignored `artifacts/`; credentials and connection strings are never
stored in tracked files. Recorded query-spec skips are five upstream/package
`ConditionalFact` skips and five documented provider-boundary overrides; they are not
passes.

## 4. Known Boundaries and Deferred Work

The complete missing-feature list with cause and reopen condition is the
[inventory deferred table](efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features).

Known limits of the fixed openGauss 7.0.0 target:

- `rowversion` is not available as an openGauss column type.
- Temporal precision is limited to `0..6`; precision 7/12 tests are not supported.
- B-mode savepoint names containing a backtick are rejected by openGauss 7.0.0; the
  Connector surfaces a clear `NotSupportedException`.
- Only single-node openGauss 7.0.0 in PG/A/B/C/D is in acceptance scope. openGauss 6.0.6,
  HA/primary-standby, distributed transactions, other modes and cross-branch binaries are
  not claimed.
- The server reports `server_version` 9.2.4; the provider uses Connector version/mode
  properties and never infers PostgreSQL parity from that number.

Deferred capabilities are modes outside PG/A/B/C/D, versions/HA/distributed transactions,
multiranges, PostGIS, precompiled/AOT/trimming and EF multiplexing. Deferred means "not
implemented or verified here", not "server unsupported".

## 5. Evidence and Maintenance Rules

- Default tests and the default solution stay offline. Live tests require external opt-in
  environment variables and authorized, cleanable objects; never commit credentials.
- A test result records the provider/EF/Connector/runtime/server environment and
  pass/fail/skip counts. Skipped or unexecuted checks are never reported as passes.
- Update feature state in the inventory only with corresponding code and evidence. Update
  the current verification summary here and keep raw logs under ignored `artifacts/`.
- Do not push, create tags or publish packages without explicit user authorization.
