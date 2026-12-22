# efcore.opengauss Documentation

Start with the [design document](efcore-opengauss-design.md) for architecture, version-branch policy, scope and engineering conventions.

| Document | Responsibility |
| --- | --- |
| [Repository Guidelines](repository-guidelines.md) | Source layout, provider/Connector boundary, SQL/type rules, testing and documentation conventions |
| [Design Document](efcore-opengauss-design.md) | Architecture, branch/version rules, contracts, testing and release strategy |
| [Feature Inventory](efcore-opengauss-feature-inventory.md) | Stable feature IDs, priorities, acceptance criteria and feature state |
| [Development Progress](efcore-opengauss-development-progress.md) | Milestones, work breakdown, per-branch checklists, evidence and blockers |
| [OpenGaussConnector ADO.NET Issues](opengauss-connector-issues.md) | Corrected connector findings, live conclusions and working-tree fixes from the connector review |

Repository collaboration rules for agents and contributors are in [AGENTS.md](../AGENTS.md).

Baseline status (2026-12-22, v1.3): unified openGauss compatibility-mode scope (PG, A, B, C and D in one provider per EF Core branch). The EF Core 10 vertical slice on `efcore/10.0` builds against exact-pinned `OpenGaussConnector` 0.2.0, passes 816 offline tests with 2 documented skips (including selected official Relational model-builder families) and an expanded live provider/catalog/migration/transaction scenario (including database creator existing/missing/auth/network/permission/EnsureDeleted checks, Auto mode resolution/mismatch cleanup, pre-open/query/transaction and in-flight read/write cancellation, set-based DML predicates/rejection, graph many-to-many/orphan/mixed saves, check constraints, seeding hooks, diagnostics/interceptors, READ COMMITTED isolation, local `TransactionScope`, explicit sequence-backed keys and live retry) in PG/A/B/C/D on openGauss 7.0.0; the opt-in official query/store-backed specification families report 383 passed / 16 skipped / 0 failed per mode. It packs `Sharp.OpenGauss.EntityFrameworkCore` 10.0.0, runs the isolated package consumer offline and live (CRUD/transaction/migration) and isolated `dotnet ef` CLI (migrations/script/update/rollback/scaffold) in all five modes; the CI/CD workflow is written and locally syntax/pack validated, but Linux CI, remote GitHub Actions, full live acceptance, remaining P0 features and release gates are pending (`dev` is reserved for EF Core 11). Feature state and task checkboxes are updated in place and only with recorded evidence; see the maintenance rules and evidence in the progress document. Corrected Connector findings and CONN-ISSUE-09 are recorded in [opengauss-connector-issues.md](opengauss-connector-issues.md).
