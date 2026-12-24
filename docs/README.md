# efcore.opengauss Documentation

Start with the [root README](../README.md) for installation, quick start, the supported
scope and the explicit "not implemented yet" list.

| Topic | Document |
| --- | --- |
| Package usage, options, provider behavior and mode differences | [Package guide](../src/OpenGauss.EntityFrameworkCore/README.md) |
| Architecture, contracts, type mappings, testing and branch policy | [Design baseline](efcore-opengauss-design.md) |
| Feature IDs, priorities, statuses, evidence profiles and deferred capability decisions | [Feature inventory](efcore-opengauss-feature-inventory.md) |
| Current local results, remaining work and release gates | [Development progress](efcore-opengauss-development-progress.md) |
| Source layout, provider/Connector boundary, testing and documentation rules | [Repository guidelines](repository-guidelines.md) |
| Runnable feature and migration consoles | [Samples](../samples/README.md) |

## Current EF8 status

- **Release version:** **`8.0.0`** (`net8.0`). **Scope:** `efcore/8.0`, `net8.0`
  (`LangVersion` 12.0), openGauss 7.0.0 LTS single-node, compatibility modes PG/A/B/C/D in
  one provider, `OpenGaussConnector` exact `[0.2.2]`.
- **Local and live verification (2026-12-24, openGauss 7.0.0 LTS):** 245 offline tests
  passed / 0 failed / 0 skipped (unit 219, functional 17, specification 9); packed
  `Sharp.OpenGauss.EntityFrameworkCore.8.0.0` (`lib/net8.0`, EF Core `[8.0.0, 9.0.0)`)
  passed package shape/isolated consumer offline and live (PG/A/B/C/D); live provider
  matrix PG 199 passed/1 skipped and A/B/C/D 192 passed/2 skipped; official query-spec
  179 passed/10 skipped/0 failed per mode; `dotnet-ef` 8.0.34 live update/rollback/scaffold
  compile passed in all modes; live migration sample PASS and feature probe 60/60.
  A clean-clone walkthrough on 2026-12-24 re-verified **245/0/0** offline, pack/isolated
  consumer 5/5 modes, query-spec **179/10/0 per mode**, base live provider matrix
  **192/0/2 per mode**, sample probe 60/0 and migration sample PASS in dry-run and live
  modes. Remote GitHub Actions run `51521677999` on commit `5cc2ae1` passed on
  `windows-latest` and `ubuntu-latest` with the `efcore.oceanbase`-aligned workflow. Tag
  run `51532004258` (attempt 2) passed Release tests, pack/shape validation, the isolated
  package consumer in PG/A/B/C/D and the NuGet Trusted Publishing publish job.
- **Feature state:** **68 Verified, 1 Not applicable on EF8 (MIG-07)** — PKG-04 tag-run
  consumer and PKG-09 release execution are closed.
- **Not a full-parity claim:** the supported feature list and explicit missing-capability
  decisions are in the [feature inventory](efcore-opengauss-feature-inventory.md). In
  particular, rectangular rank-3+ arrays, multiranges, PostGIS, precompiled/AOT/trimming
  (deferred while official tooling remains unstable), EF multiplexing and deployments or
  compatibility modes outside the fixed scope remain deferred. EF8 includes JSON-backed
  jagged arrays, native enum/composite/domain mappings, a stored-procedure/function
  scaffolder extension, EF bulk copy and automatic database/schema creation. EF8-specific
  boundaries: no `EF.Constant`, no SQL translation of integer XOR in the EF8 relational
  tree, no migration database-lock API (external serialization), no `UseSeeding`/
  `UseAsyncSeeding` hooks, and no `PendingModelChangesWarning` rejection (`HasPendingModelChanges`
  detection remains available). EF8's NuGet specification package omits the source-only
  ModelBuilder test bases, so provider model/DDL/CRUD tests cover that family.
- **Release:** version **`8.0.0`** is published on NuGet
  (`Sharp.OpenGauss.EntityFrameworkCore`) from tag `v8.0.0` at commit `5cc2ae1`. Tag run
  `51532004258` passed Release tests, pack, package-shape validation, the isolated
  package consumer in PG/A/B/C/D and the Trusted Publishing publish job; the published
  package matches the tagged CI artifact entry-for-entry, with only NuGet's added
  `.signature.p7s` differing. EF Core 9 (`9.0.0`, tag `v9.0.0`, run `51532005359`) and EF
  Core 10 (`10.0.0`, tag `v10.0.0`, run `51532005014`) are independently published from
  their own branches and evidence. See
  [development progress](efcore-opengauss-development-progress.md#3-release-gates-and-remaining-work-ef8).

## Document ownership

- **Design** owns lasting architecture, contracts, type mappings and branch policy. It does
  not repeat per-run test results.
- **Feature inventory** is the single source of truth for each feature's state and for the
  explicit deferred/gap decisions.
- **Development progress** owns current evidence, release gates and remaining work. Raw
  logs stay under ignored `artifacts/`, never in a new status document.
- **Repository guidelines** owns collaboration, coding and verification rules.

All documents are in English, use repository-relative links and must not contain
credentials or machine-specific paths. Update the owning document in place.
