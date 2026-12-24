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

- **Scope:** `efcore/10.0`, `net10.0`, openGauss 7.0.0 LTS single-node, compatibility
  modes PG/A/B/C/D in one provider, `OpenGaussConnector` exact `[0.2.2]`.
- **Local verification:** 849 offline tests passed (2 skips), official query specs
  398 passed / 9 skipped / 0 failed per mode, live provider suite PG 224 passed,
  A/B/C/D 210 passed / 2 skipped, plus package, CLI and sample checks. Remote GitHub
  Actions run `51506001764` passed on `windows-latest` and `ubuntu-latest` for commit
  `bcd091d` with the `efcore.oceanbase`-aligned workflow (.NET 10/9/8 SDKs, Release
  tests, pack and package-shape validation; tag-only consumer skipped on push).
- **Feature state:** 67 Verified, 1 Implemented awaiting the tag-run consumer (PKG-04),
  1 Not started (PKG-09 release execution). EF Core 9 and 8 are implemented on their own
  branches with branch-local offline/live evidence and Windows/Linux CI runs
  `51505749565` and `51505859355`.
- **Not a full-parity claim:** the supported feature list and explicit missing-capability
  decisions are in the [feature inventory](efcore-opengauss-feature-inventory.md). In
  particular, rectangular rank-3+ arrays, multiranges, PostGIS, precompiled/AOT (deferred at user
  request while official tooling remains unstable), EF multiplexing and deployments or
  compatibility modes outside the fixed scope remain deferred. EF10 includes JSON-backed
  jagged arrays, native enum/composite/domain mappings, a stored-procedure/function
  scaffolder extension, EF bulk copy and automatic database/schema creation.
- **What is left before release:** confirm the package version (`10.0.0` is not yet on
  NuGet) and NuGet Trusted Publishing/OIDC, then run the tag consumer and publish only
  with explicit authorization. See the [release gates](efcore-opengauss-development-progress.md).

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
