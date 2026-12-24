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

## Current EF9 status

- **Scope:** `efcore/9.0`, `net9.0` (`LangVersion` 13.0), openGauss 7.0.0 LTS single-node,
  compatibility modes PG/A/B/C/D in one provider, `OpenGaussConnector` exact `[0.2.2]`.
- **Local verification (offline only so far):** 849 offline tests passed (2 skips: unit
  219, functional 17, specification 613/2); packed `Sharp.OpenGauss.EntityFrameworkCore.9.0.0`
  with a `lib/net9.0` asset and EF Core `[9.0.0, 10.0.0)` passed package shape and isolated
  offline consumer in PG/A/B/C/D; `dotnet-ef` 9.0.0 generated migrations/SQL offline in all
  five modes; feature-probe dry run passed 60/60 scenarios. **EF9 live provider, query-spec,
  live package/CLI and sample runs have not been executed yet.**
- **Feature state:** 3 Verified (DES-03, PKG-01, PKG-08), 65 Implemented awaiting EF9
  live/query/CLI/CI evidence, 1 Not started (PKG-09 release execution).
- **Not a full-parity claim:** the supported feature list and explicit missing-capability
  decisions are in the [feature inventory](efcore-opengauss-feature-inventory.md). In
  particular, rectangular rank-3+ arrays, multiranges, PostGIS, precompiled/AOT/trimming
  (deferred while official tooling remains unstable), EF multiplexing and deployments or
  compatibility modes outside the fixed scope remain deferred. EF9 includes JSON-backed
  jagged arrays, native enum/composite/domain mappings, a stored-procedure/function
  scaffolder extension, EF bulk copy and automatic database/schema creation.
- **What is left before release:** run EF9 live/query/CLI/sample acceptance in an
  authorized environment, fix any EF9-specific issues, push the branch and confirm the
  Windows/Linux remote CI, then confirm version/Trusted Publishing and run the authorized
  tag/publish workflow. EF Core 10 on `efcore/10.0` is complete with local and remote CI
  passed on `774771c`; its separate tag/publish execution remains pending. EF Core 8 is not
  started. See [development progress](efcore-opengauss-development-progress.md).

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
