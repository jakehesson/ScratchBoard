# ScratchBoard (`v1-idesign`) — Architecture Decision Records

This directory contains MADR-inspired Architecture Decision Records (ADRs) for the self-contained **`versions/v1-idesign/`** reference implementation.

## ADR Index

| ID | Title | Status | Date | Rigor Tier | Scope |
| :--- | :--- | :--- | :--- | :--- | :--- |
| [ADR-0001](0001-pruned-idesign-closed-layers.md) | Pruned IDesign Volatility-Based Closed Layers | `Accepted` | 2026-12-16 | `architectural` | Backend assembly boundaries, DI composition & test mandate |
| [ADR-0002](0002-sqlite-wal-and-optimistic-concurrency.md) | SQLite WAL Mode, UTC ISO-8601 Sorting & Optimistic Concurrency | `Accepted` | 2026-12-16 | `architectural` | Persistence schema, pragmas, enum sentinels & `409 Conflict` |
| [ADR-0003](0003-angular-19-signals-and-three-tier-foldable-ux.md) | Angular 19 Standalone Signals & Three-Tier Foldable UX | `Accepted` | 2026-12-16 | `architectural` | Frontend state, relative API client, Z Fold 7 & WCAG AA |
| [ADR-0004](0004-self-contained-version-folder-and-docker-topology.md) | Self-Contained Version Folder, Nginx Proxy & Docker Topology | `Accepted` | 2026-12-16 | `architectural` | Isolation boundaries, port `8081`, Nginx & non-root containers |

## Governance & Lifecycle

- **Status Lifecycle:** `Proposed` → `Accepted` → `Deprecated` | `Superseded` (see [skills/adr](../../../../.agents/plugins/scratchboard-team/skills/adr/SKILL.md)).
- **Immutability Rule:** `Accepted` ADRs are never deleted or silently rewritten; behavioral evolution adds a superseding ADR linked via `Supersedes` / `Superseded by`.
- **Reverse Consistency Check:** Code reviews (`S1-05`, `S2-05`) verify that source code, tests, Dockerfiles, and Nginx configuration honor every `Accepted` ADR.
- **Related Documentation:**
  - [Multi-Audience Architecture & Milestones Writeup](../architecture-and-milestones.md)
  - [Technical Specification & REST Contract](../spec.md)
