# efcore.opengauss Documentation

Start with the [root README](../README.md) for installation, quick start, the supported
scope and the explicit "not implemented yet" list.

| Topic | Document |
| --- | --- |
| Package usage, options, provider behavior and mode differences | [Package guide](../src/OpenGauss.EntityFrameworkCore/README.md) |
| Architecture, contracts, type mappings, testing and branch policy | [Design baseline](efcore-opengauss-design.md) |
| Feature IDs, priorities, statuses, evidence profiles and deferred capability decisions | [Feature inventory](efcore-opengauss-feature-inventory.md) |
| Current local results, release gates and remaining work | [Development progress](efcore-opengauss-development-progress.md) |
| Source layout, provider/Connector boundary, testing and documentation rules | [Repository guidelines](repository-guidelines.md) |
| Runnable feature and migration consoles | [Samples](../samples/README.md) |

## Current EF10 status

- **Release version:** **`10.0.0`** (`net10.0`). **Scope:** `efcore/10.0`, `net10.0`,
  openGauss 7.0.0 LTS single-node, compatibility modes PG/A/B/C/D in one provider,
  `OpenGaussConnector` exact `[0.2.2]`.
- **Local and live verification (2026-12-24, openGauss 7.0.0 LTS):** 849 offline tests
  passed (2 skips: unit 219, functional 17, specification 613/2); packed
  `Sharp.OpenGauss.EntityFrameworkCore.10.0.0` (`lib/net10.0`, EF Core
  `[10.0.0, 11.0.0)`) passed package shape/isolated consumer offline and live; full-fixture
  live provider matrix PG 224 passed / 0 skipped and A/B/C/D 210 passed / 2 skipped;
  official query-spec 398 passed / 9 skipped / 0 failed per mode; isolated `dotnet-ef`
  10.0.15 live update/rollback/scaffold-compile in all modes; live migration sample PASS
  and feature probe 60/60. A clean-clone walkthrough on 2026-12-24 re-verified
  **849/0/2** offline, pack/isolated offline consumer 5/5 modes, query-spec **398/9/0 per
  mode**, base live provider matrix **210/0/2 per mode**, sample probe 60/0 and migration
  sample PASS in dry-run and live modes. Remote GitHub Actions run `51506001764` on
  commit `bcd091d` passed on `windows-latest` and `ubuntu-latest` with the
  `efcore.oceanbase`-aligned workflow (.NET 10/9/8 SDKs, Release tests, pack and
  package-shape validation).
- **Feature state:** **67 Verified, 1 Implemented, 1 Not started** — PKG-04 awaits the
  tag-run consumer and PKG-09 is release execution.
- **Not a full-parity claim:** the supported feature list and explicit missing-capability
  decisions are in the [feature inventory](efcore-opengauss-feature-inventory.md). In
  particular, rectangular rank-3+ arrays, multiranges, PostGIS, precompiled/AOT (deferred at user
  request while official tooling remains unstable), EF multiplexing and deployments or
  compatibility modes outside the fixed scope remain deferred. EF10 includes JSON-backed
  jagged arrays, native enum/composite/domain mappings, a stored-procedure/function
  scaffolder extension, EF bulk copy and automatic database/schema creation.
- **Release readiness:** the branch is release-ready at version **`10.0.0`**. What remains
  is authorization for tag `v10.0.0`/NuGet publication and NuGet Trusted Publishing/OIDC
  configuration; the tag workflow will run the isolated consumer against the tagged
  artifact. EF Core 9 (`9.0.0`) on `efcore/9.0` and EF Core 8 (`8.0.0`) on `efcore/8.0`
  are independently verified with their own branch-local walkthrough evidence and CI;
  their tag/publish execution also remains pending. See the
  [release gates](efcore-opengauss-development-progress.md).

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
