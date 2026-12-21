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

Baseline status (2026-12-21, v1.3): unified openGauss compatibility-mode scope (PG, A, B, C and D in one provider per EF Core branch). The EF Core 10 offline vertical slice on `efcore/10.0` builds, passes 111 offline tests, packs `Sharp.OpenGauss.EntityFrameworkCore` 10.0.0 and runs the isolated package consumer; live database, Linux CI, remaining P0 features and release gates are pending (`dev` is reserved for EF Core 11). Development is paused until the fixed `OpenGaussConnector` 0.2.0 is published and the provider dependency can be upgraded; the provider currently resolves published 0.1.0. Feature state and task checkboxes are updated in place and only with recorded evidence; see the maintenance rules and evidence in the progress document. Corrected Connector findings and release status are recorded in [opengauss-connector-issues.md](opengauss-connector-issues.md).
