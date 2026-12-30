# efcore.opengauss documentation

Start with the [root README](../README.md) for installation, quick start, supported scope
and the explicit "not implemented yet" list.

| Topic | Document |
| --- | --- |
| Package usage, options, examples and mode differences | [Package guide](../src/OpenGauss.EntityFrameworkCore/README.md) |
| Architecture, contracts, type mappings, testing and branch policy | [Design baseline](efcore-opengauss-design.md) |
| Feature IDs, priorities, statuses and deferred capability decisions | [Feature inventory](efcore-opengauss-feature-inventory.md) |
| Current verification, release gates and remaining work | [Development progress](efcore-opengauss-development-progress.md) |
| Source layout, provider/Connector boundary, testing and documentation rules | [Repository guidelines](repository-guidelines.md) |
| Runnable feature and migration consoles | [Samples](../samples/README.md) |

## Current status

- **Branch/package:** EF Core 10 on `efcore/10.0`, targeting `net10.0`, package
  `Sharp.OpenGauss.EntityFrameworkCore` `10.0.1`, prepared for release (`10.0.0` is
  published on NuGet). EF Core 8 (`8.0.1`) and 9 (`9.0.1`) are prepared independently on
  `efcore/8.0` and `efcore/9.0` (`8.0.0`/`9.0.0` published).
- **Scope:** openGauss 7.0.0 LTS single-node, compatibility modes PG/A/B/C/D in one
  provider package per EF Core major. `OpenGaussConnector` package versions are managed
  centrally in [Directory.Packages.props](../Directory.Packages.props).
- **Verification:** the default solution is offline; live provider, query specification,
  package consumer and sample acceptance is opt-in and recorded in the
  [development progress](efcore-opengauss-development-progress.md). The
  [feature inventory](efcore-opengauss-feature-inventory.md) is the per-feature source of
  truth.
- **Not a full-parity claim:** rectangular rank-3+ arrays, multiranges, PostGIS,
  precompiled queries/AOT/trimming, EF multiplexing and deployments outside the fixed
  scope remain deferred. See the
  [inventory decisions](efcore-opengauss-feature-inventory.md#4-explicitly-deferred-capabilities-not-counted-as-features).

## Document ownership

- **Design** owns lasting architecture, contracts, type mappings and branch policy. It
  does not repeat per-run test results.
- **Feature inventory** is the single source of truth for each feature's state and for the
  explicit deferred/gap decisions.
- **Development progress** owns current verification summary, release gates and remaining
  work. Raw logs stay under ignored `artifacts/`, never in a new status document.
- **Repository guidelines** owns collaboration, coding and verification rules.

All documents are in English, use repository-relative links and must not contain
credentials or machine-specific paths. Update the owning document in place.
