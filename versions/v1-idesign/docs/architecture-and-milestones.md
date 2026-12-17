# ScratchBoard (`v1-idesign`) — Architecture, Engineering Guide & Milestones

> **Baseline Experiment Variant:** `versions/v1-idesign/` (Self-Contained Vertical Application)
> **Live Compose Endpoint:** `http://localhost:8081` (`name: scratchboard-v1-idesign`)
> **Technology Stack:** `.NET 9.0.304` ASP.NET Core Web API · EF Core + SQLite (`WAL` mode) · Angular 19 SPA (`OnPush` + Signals) · Nginx `1.27-alpine` · Docker Compose
> **Canonical Contracts:** [Technical Specification](spec.md) · [Architecture Decision Records](adr/README.md) · [UX Mockup](../../../docs/mockups/v1-idesign/mockup.html)

---

## Executive Summary & Multi-Audience Reader Guide

**ScratchBoard (`v1-idesign`)** is a full-stack scratchpad and task-triage application built as the **first reference baseline** in a multi-version architecture comparison monorepo. Everything required to build, test, containerize, and run `v1-idesign` lives strictly inside `versions/v1-idesign/` so future variants (such as Clean/Hexagonal `v2-*` or Vertical Slice `v3-*`) can be evaluated side by side without shared code or dependency bleed.

Use the navigation table below to jump straight to the sections written for your role:

| Audience | Primary Focus | Recommended Sections |
| :--- | :--- | :--- |
| **Business Analyst / Product Owner** | Capabilities, user journeys, accessibility & foldable UX guarantees, delivery milestones, QA verification evidence, and business impact of technical choices | [Part 1 — Business Analyst View](#part-1--business-analyst-view) |
| **Developer / Full-Stack Engineer** | Self-contained directory map, local & Docker quick-start, runtime topology, SQLite schema, REST + RFC 7807 contracts, Angular Signal state, concrete gotchas, and test commands | [Part 2 — Developer View](#part-2--developer-view) |
| **Senior Architect / Technical Lead** | Volatility-based decomposition, compiler-enforced closed layers, optimistic concurrency call chains, ADR trade-offs, security/scaling posture, and cross-version comparison baseline | [Part 3 — Senior Architect View](#part-3--senior-architect-view) & [ADRs](adr/README.md) |
| **Delivery Manager / Engineering Lead** | Full chat session telemetry, token & cache efficiency, compute credit spend, 8-role team utilization, tool breakdown, and retrospective optimizations for `v2-*` | [Part 4 — Chat Session Summary, Usage & Team Utilization](#part-4--chat-session-summary-usage--team-utilization) |

---

## Part 1 — Business Analyst View

### 1.1 Business Value & Functional Capabilities

ScratchBoard solves lightweight personal and team scratch-item capture—turning unstructured notes into prioritized, filterable, auditable work items without cloud dependencies or login friction.

| Capability | User Outcome | Business Rules & Guarantees |
| :--- | :--- | :--- |
| **Full Item Lifecycle (`CRUD`)** | Capture, inspect, edit, and permanently remove items in one workspace | Required trimmed title (`1..120` chars), optional description (`<= 2000` chars), optional category (`<= 32` chars), up to `10` deduplicated tags (`1..24` chars each). |
| **Three-State Status Workflow** | Track work across **Open** (`open`), **In Progress** (`in_progress`), and **Completed** (`done`) | Entering `done` stamps UTC `completedAt`; reopening to `open` or `in_progress` clears `completedAt`. `isCompleted` is derived from `status`, preventing mismatched state. |
| **One-Click Quick Toggle** | Check off items directly from the feed list | Single tap toggles `open`/`in_progress` $\rightarrow$ `done` (or `done` $\rightarrow$ `open`) while checking optimistic version safety. |
| **Triage, Filtering & Search** | Slice large lists instantly without losing big-picture counts | Filter by status, priority (`low`, `medium`, `high`), category, and case-insensitive search across title, description, category, and tags (`<= 100` chars); sort by 5 orders (`updated_desc`, `created_desc`, `priority_desc`, `status_asc`, `title_asc`). |
| **Live Global KPI Strip** | Keep total workload visible even while viewing a filtered subset | Header KPI cards always display unfiltered totals (**Total**, **Open** + **High-Priority Open** alert count, **In Progress**, **Completed**) plus distinct categories. |
| **Safe Concurrent Editing** | Prevent silent overwrites if two tabs or users edit the same item | Every mutation carries a `version` token (`1, 2, 3...`). Stale saves return `409 Conflict` with a one-click **Reload Latest** recovery banner. |
| **Zero-Friction Onboarding** | Avoid blank-screen paralysis on first launch | Empty database state offers both **Create First Item** and **Seed 3 Starter Items** actions; filtered-empty state offers **Clear All Filters**. |
| **Restart-Safe Persistence** | Data survives container restarts and recreations | SQLite database lives on a dedicated Docker named volume (`scratchboard_v1_idesign_data`), retaining all items across `docker compose restart` and `down`/`up`. |

### 1.2 User Experience, Foldable & Accessibility Guarantees

The frontend implements the human-approved design locked in `S1-02` ([mockup.html](../../../docs/mockups/v1-idesign/mockup.html)):

1. **Three-Tier Responsive Architecture (`100dvh` Shell + Safe-Area Insets):**
   - **Closed / Compact Cover Screen (`< 640px`, e.g., Galaxy Z Fold 7 cover display):** Single-screen shell with bottom segmented view switcher (**Board** / **Editor** via `aria-current="page"`), horizontally scrollable status chip bar, and native modal bottom sheet (`<dialog>`) for priority/category/sort filters.
   - **Open / Unfolded Foldable (`640px–1020px`, e.g., Galaxy Z Fold 7 unfolded):** Simultaneous 2-column split (`Feed | Hinge | Editor`) preserving side-by-side workflow, plus `@media (horizontal-viewport-segments: 2)` using `env(viewport-segment-width/left/right)` so the center gutter aligns cleanly with hardware creases.
   - **Desktop Workspace (`>= 1021px`):** 3-column studio (`248px` filter sidebar + center feed + pointer/keyboard `role="separator"` split resizer + `320px–580px` inspector/editor) with keyboard shortcuts (`N` new item, `/` search focus, `ArrowUp`/`ArrowDown` selection) automatically hidden on touch and compact screens.
2. **WCAG AA Accessibility & Ergonomics:**
   - **Themes & Contrast:** Studio Paper Light and Deep Slate Dark themes meeting $\ge 4.5:1$ text contrast and $\ge 3:1$ UI boundary contrast, plus explicit `@media (forced-colors: active)` support for Windows High Contrast mode.
   - **Never Color Alone:** Status and priority chips always pair distinct glyphs (`○` Open, `◐` In Progress, `✓` Done; `▲▲` High, `●` Medium, `▼` Low) with text labels.
   - **Touch & Motion Safety:** `@media (pointer: coarse)` enlarges tap targets to `44px`; `@media (prefers-reduced-motion: reduce)` suppresses skeleton shimmer and transitions; destructive deletion opens a native `<dialog>` with `autofocus` on **Cancel**; screen-reader announcements use dedicated `role="status"`, `aria-live="polite"`, and `aria-live="assertive"` regions.

### 1.3 User Journey & UI State Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Loading : Initialize or reload board
    Loading --> EmptyDatabase : Total count is 0
    Loading --> FilteredEmpty : Total count gt 0 and filtered list empty
    Loading --> Populated : Filtered items returned
    Loading --> ErrorRecovery : Network failure or 503 Unavailable

    EmptyDatabase --> Populated : Create first item or seed starter items
    FilteredEmpty --> Populated : Clear active filters

    Populated --> Saving : Create, update, toggle, status change, or delete
    Saving --> Populated : Mutation succeeds and list refreshes
    Saving --> ErrorRecovery : 400 validation, 409 version conflict, or 503 error

    ErrorRecovery --> Loading : Retry Sync or Reload Latest
```

### 1.4 Milestones & Delivery Evidence (Sprint S1 + Sprint S2)

```mermaid
flowchart LR
    S1D["M1 Sprint S1 Design - S1-01 Spec and S1-02 UX Mockup Approved"]
    S1B["S1 Parallel Build - S1-03 .NET Backend and S1-04 Angular SPA"]
    S1R["S1-05 Code Review - 0 P0 / 0 P1 / 5 P2 Advisories"]
    S1Q["S1-06 QA Gate TR-002 - CP0 32/32, CP1 16/16, CP2 Restart Proof"]
    S2W["Sprint S2 Hardening - S2-01 Ops, S2-02 Docs/ADRs, S2-03/04 P2 Fixes"]
    S2G["S2 Gates - S2-05 Review, S2-06 TR-003, S2-07 Clean Git Commit"]

    S1D --> S1B --> S1R --> S1Q --> S2W --> S2G
```

#### Sprint S1 — Delivered & QA-Verified Baseline (`M1`)

| Item | Owner | Scope & Outcome | Verification Evidence |
| :--- | :--- | :--- | :--- |
| **`S1-01`** | `architect` | Authored `versions/v1-idesign/docs/spec.md` (IDesign boundaries, SQLite schema, REST + RFC 7807 contract, Docker topology) | Approved baseline contract (`Done`) |
| **`S1-02`** | `ux-designer` | Built interactive 3-tier responsive prototype `docs/mockups/v1-idesign/mockup.html` | Approved as-is by human reviewer via `ask_human` (`Done`) |
| **`S1-03`** | `backend-engineer` | Built 6-project `.NET 9` IDesign backend, SQLite WAL + `InitialCreate` migration, `/api/items` & `/health`, `backend/Dockerfile`, `docker-compose.yml` | `CP0`: `32/32` xUnit tests passed (`0` warnings/errors); `docker compose config --quiet` exit `0` (`Done`) |
| **`S1-04`** | `frontend-engineer` | Built Angular 19 Signal/OnPush SPA, typed relative `/api` clients, Light/Dark/Forced-Colors & Z Fold 7 styles, `frontend/Dockerfile` + `nginx.conf` | `CP1`: Angular production build (`357.55 kB`) + `16/16` Karma `ChromeHeadlessCI` specs passed (`Done`) |
| **`S1-05`** | `code-reviewer` | Audited IDesign closed layers, self-containment, security, concurrency, and full-stack contract parity | **APPROVE** (`0` P0, `0` P1, `5` P2 advisories); empirical probe `10/10` parallel creates + `8/8` version-1 race -> `1` win + `7` conflicts (`Done`) |
| **`S1-06`** | `qa-validator` | Full-stack QA verification and formal testrun closure (`TR-001`, `TR-002`) | **`TR-002` PASS:** `CP0` `32/32`, `CP1` build + `16/16`, `CP2` Docker build + live `http://localhost:8081` CRUD/toggle + `docker compose restart api` persistence (`Done`) |

#### Sprint S2 — Follow-Up P2 Polish, Documentation & Monorepo Readiness

| Item | Owner | Scope & Outcome | Current Status |
| :--- | :--- | :--- | :--- |
| **`S2-01`** | `team-setup` | Audited `agent-studio` CLI v0.33.0 (`suites.full` in `team.yaml` vs existing `board.json` left unedited per guardrails), hardened root `.gitignore` preserving Agent Studio managed blocks, created root `README.md` indexing `v1-idesign` and future `v2-*`/`v3-*`, initialized `git init -b main` (`0` warnings in `doctor --json`) | Verified in `TR-003` (`test`, queued for `S2-07` commit) |
| **`S2-02`** | `architect` | Authored this multi-audience architecture & milestones guide (incl. Part 4 session telemetry) + MADR ADRs (`0001`–`0004`) grounded in implemented code & QA evidence | **Delivered** (this document + `docs/adr/`) |
| **`S2-03`** | `backend-engineer` | Shared `IOptions<JsonOptions>` (`JsonNumberHandling.Strict`) across MVC actions and `PATCH /toggle` (`ItemsController.cs` + `Program.cs`), added 3 integration tests (strict toggle JSON, Production `500` `traceId` sanitization, `Task.WhenAll` `10x POST` + `8x PUT` version race), linked docs in `versions/v1-idesign/README.md`; verified `CP0` `35/35` passed (`0` warnings) | Verified in `S2-05` & `TR-003` (`test`) |
| **`S2-04`** | `frontend-engineer` | Fixed `ItemEditorComponent` status rollback (`pendingStatusTarget`, `lastServerStatus`) & dirty-draft preservation (`syncRevision` / `editorSyncRevision`), added `BoardStateService` monotonic `loadSeq` guard, `ngOnDestroy` `searchDebounce` cleanup & guarded reload toast, scaled `.btn-compact`/`.search-clear`/`.tag-remove-btn`/`.toast-close` to `44px` under `pointer: coarse`, aligned `320px` desktop inspector min-width & `isDesktopTier` `.pane-resizer` exclusion in Tier 1/2, updated `nginx.conf` to `location ^~ /api/`, and added 6 Karma specs; verified `CP1` build (`359.60 kB`) & **22/22** Karma specs | Verified in `S2-05` & `TR-003` (`test`) |
| **`S2-05`** | `code-reviewer` | Audited Sprint S2 backend/frontend/Nginx P2 diffs, ran reverse consistency check across docs/Mermaid/ADRs, and audited root `.gitignore` / `README.md` hygiene | **APPROVE** (`0` P0, `0` P1, `4` minor P2 advisories) |
| **`S2-06`** | `qa-validator` | Re-ran full-stack `CP0` (`35/35`), `CP1` (`359.60 kB` / `94.24 kB` transfer + `22/22` Karma specs), and `CP2` Docker Compose build + live `http://localhost:8081` smoke test (strict `PATCH /toggle` `{"version":"1"}` -> `400` `ProblemDetails` through `location ^~ /api/`, empty toggle -> `200 done v2`, `docker compose restart api` -> `GET` `200 done v2` SQLite volume persistence, `DELETE` `204`, clean `down -v`) | **`TR-003` PASS** (`build: v1-idesign-s2-final`) |
| **`S2-07`** | `team-setup` | Final local monorepo Git commit(s) and clean `git status` verification (no remote push) | `ready` (final gate after doc stamp) |

### 1.5 Key Decisions Impact Summary (Business View)

| Decision | Business Impact on Cost, Risk & UX | Reference |
| :--- | :--- | :--- |
| **Pruned IDesign Closed Layers** | Slightly more upfront backend project structure, but business rules can be tested and changed without risking database corruption or UI breakage; establishes a clear benchmark against future architectures. | [ADR-0001](adr/0001-pruned-idesign-closed-layers.md) |
| **SQLite WAL + Version Concurrency** | Zero external DB infrastructure cost, reliable local persistence across restarts, and safe conflict warnings instead of silent data loss when two tabs edit the same item. | [ADR-0002](adr/0002-sqlite-wal-and-optimistic-concurrency.md) |
| **Angular 19 Signals + 3-Tier Foldable UX** | Works smoothly on Galaxy Z Fold 7 closed/open screens and desktop with WCAG AA accessibility and zero external font/CDN runtime dependencies. | [ADR-0003](adr/0003-angular-19-signals-and-three-tier-foldable-ux.md) |
| **Self-Contained Folder + Nginx Proxy (`8081`)** | Guarantees `v1-idesign` runs cleanly with one `docker compose up --build` command and never collides with future `v2-*` or `v3-*` experiments. | [ADR-0004](adr/0004-self-contained-version-folder-and-docker-topology.md) |

---

## Part 2 — Developer View

### 2.1 Self-Contained Codebase Map (`versions/v1-idesign/`)

```text
versions/v1-idesign/
├── README.md                              # Quick start & command reference
├── docker-compose.yml                     # Project: scratchboard-v1-idesign (host 8081:80)
├── docs/
│   ├── spec.md                            # Original S1-01 technical spec & API contract
│   ├── architecture-and-milestones.md     # This multi-audience guide
│   └── adr/                               # MADR ADRs (0001..0004 + README.md)
├── backend/
│   ├── global.json                        # Pins .NET SDK 9.0.304 (latestFeature)
│   ├── NuGet.Config                       # <clear /> + nuget.org only (avoids corporate feed 401s)
│   ├── ScratchBoard.sln
│   ├── Dockerfile                         # Multi-stage net9.0 -> non-root $APP_UID + curl + /app/data
│   ├── src/
│   │   ├── ScratchBoard.Utilities/        # DTOs, enums + JSON converters, IClock, Result<T>, AppError, limits
│   │   ├── ScratchBoard.Resources/        # ScratchItemEntity, DatabaseOptions, SqlitePragmaSettings
│   │   ├── ScratchBoard.ResourceAccess/   # internal DbContext, SqlitePragmaInterceptor, UTC converter, migrations, IScratchItemAccess, IDatabaseBootstrap
│   │   ├── ScratchBoard.Engines/          # internal ScratchItemRulesEngine (validation, tags, status/completedAt, query normalization)
│   │   ├── ScratchBoard.Managers/         # internal ScratchItemManager, HealthManager, DatabaseInitializer, AddScratchBoardManagers()
│   │   └── ScratchBoard.Api/              # ItemsController, HealthController, ApiProblemDetailsMapper, GlobalExceptionHandler, Program.cs
│   └── tests/
│       ├── ScratchBoard.UnitTests/        # ArchitectureTests (reflection), UtilitiesTests, ScratchItemRulesEngineTests, ScratchItemManagerTests
│       └── ScratchBoard.IntegrationTests/ # ResourceAccessSqliteTests, ItemsApiIntegrationTests (WebApplicationFactory + temp SQLite)
└── frontend/
    ├── Dockerfile                         # node:22-alpine build -> nginx:1.27-alpine runtime
    ├── nginx.conf                         # Serves /usr/share/nginx/html; proxies /api/ and = /health -> http://api:8080
    ├── proxy.conf.json                    # Local ng serve proxy (/api, /health -> http://localhost:5080)
    ├── package.json / angular.json / karma.conf.js
    └── src/
        ├── index.html                     # viewport-fit=cover
        ├── styles.scss                    # Design tokens (light/dark/forced-colors), 3-tier responsive + @container rules
        └── app/
            ├── core/
            │   ├── api/                   # ScratchItemsApiService, HealthApiService (+ .spec.ts)
            │   ├── models/                # scratch-item.models.ts (DTOs + parseApiError RFC 7807 parser)
            │   └── services/              # AnnouncerService (status, polite/assertive live regions, toasts)
            ├── features/board/
            │   ├── board-page.component.ts (+ .spec.ts)
            │   ├── board-state.service.ts # Signal store + computed selectors + API orchestration
            │   └── components/            # board-header, filter-sidebar, kpi-strip, item-feed, item-editor, filter-sheet, delete-dialog
            └── shared/utils/time-format.ts
```

### 2.2 Local vs. Docker Quick-Start

| Mode | Commands | Endpoints |
| :--- | :--- | :--- |
| **Docker Compose (Full Stack)** | `docker compose -f versions/v1-idesign/docker-compose.yml up --build` (`down` preserves volume; `down -v` resets SQLite) | App & Proxy: `http://localhost:8081` · Health: `http://localhost:8081/health` |
| **Local Backend + Angular Dev** | Terminal 1: `dotnet run --project versions/v1-idesign/backend/src/ScratchBoard.Api` (`http://localhost:5080`)<br>Terminal 2: `npm --prefix versions/v1-idesign/frontend start` (`http://localhost:4200`) | Angular proxies `/api` and `/health` via `proxy.conf.json` to `:5080` (`LocalDev` CORS enabled only when `IsDevelopment()`) |

### 2.3 Container & Request Runtime Topology

```mermaid
flowchart TD
    Browser["Browser Client (Desktop, Z Fold 7 Open or Cover)"]

    subgraph Compose["Docker Compose Stack (scratchboard-v1-idesign)"]
        Nginx["frontend Container - Nginx 1.27 Alpine (Host 8081 to 80)"]
        SpaFiles["Static Angular 19 Bundle (/usr/share/nginx/html)"]
        Api["api Container - .NET 9 ASP.NET Core (Internal 8080, non-root APP_UID)"]
        SqliteVol[("Named Volume scratchboard_v1_idesign_data (/app/data/scratchboard.db + WAL)")]
    end

    Browser -->|"HTTP :8081 (SPA, /api/*, /health)"| Nginx
    Nginx -->|"Static assets and SPA fallback (no-store index.html, immutable hashed assets)"| SpaFiles
    Nginx -->|"location ^~ /api/ proxy_pass to http://api:8080 (preserving /api/ prefix)"| Api
    Nginx -->|"proxy_pass = /health to http://api:8080/health"| Api
    Api -->|"Scoped DbContext + SqlitePragmaInterceptor (WAL, busy_timeout=5000)"| SqliteVol
```

### 2.4 SQLite Schema (`scratch_items`)

```mermaid
erDiagram
    scratch_items {
        TEXT id PK "UUID v4 lowercase hyphenated"
        TEXT title "NOT NULL trimmed 1..120 chars"
        TEXT description "NULLABLE trimmed up to 2000 chars"
        TEXT status "NOT NULL open, in_progress, done (IX_scratch_items_status)"
        TEXT priority "NOT NULL low, medium, high (IX_scratch_items_priority)"
        TEXT category "NULLABLE trimmed up to 32 chars (IX_scratch_items_category)"
        TEXT tags_json "NOT NULL JSON array max 10 x 24 chars"
        INTEGER version "NOT NULL concurrency token >= 1"
        TEXT created_at "NOT NULL UTC ISO-8601 string"
        TEXT updated_at "NOT NULL UTC ISO-8601 string (IX_scratch_items_updated_at DESC)"
        TEXT completed_at "NULLABLE UTC ISO-8601 string"
    }
```

### 2.5 REST API & RFC 7807 `ProblemDetails` Summary

All JSON payloads use `camelCase` properties, exact lowercase snake-case enum strings (`open`, `in_progress`, `done`; `low`, `medium`, `high`), and UTC ISO-8601 timestamps ending in `Z`. Invalid enum values or malformed UUIDs return `400 application/problem+json`—never `500`.

| Method & Route | Purpose | Success | Error Codes (`application/problem+json`) |
| :--- | :--- | :--- | :--- |
| `GET /api/items` | Filter (`status`, `priority`, `category`, `q`), `sort`, plus global `counts` & `categories` | `200 OK` (`ScratchItemListResponse`) | `400` (bad filter/sort/`q` > 100), `500` |
| `GET /api/items/{id}` | Fetch single item by UUID | `200 OK` (`ScratchItemDto`) | `400` (invalid UUID), `404`, `500` |
| `POST /api/items` | Create item (`version = 1`) | `201 Created` (`Location: /api/items/{id}`) | `400` (`ValidationProblemDetails`), `500` |
| `PUT /api/items/{id}` | Full item update (optional `version` concurrency check) | `200 OK` (`ScratchItemDto`) | `400`, `404`, `409 Conflict`, `500` |
| `PATCH /api/items/{id}/toggle` | Toggle `done` $\leftrightarrow$ `open` (optional body `{ version? }`) | `200 OK` (`ScratchItemDto`) | `400`, `404`, `409 Conflict`, `500` |
| `PATCH /api/items/{id}/status` | Transition status (`open` \| `in_progress` \| `done`, optional `version`) | `200 OK` (`ScratchItemDto`) | `400`, `404`, `409 Conflict`, `500` |
| `DELETE /api/items/{id}` | Delete item (`ExecuteDeleteAsync`) | `204 No Content` | `400`, `404`, `500` |
| `GET /health` | Database connectivity probe (`SELECT 1;`) | `200 OK` (`Healthy`) | `503 Service Unavailable` (`Unhealthy`) |

### 2.6 Frontend State & Signal Architecture

- **`BoardStateService` (`providedIn` `BoardPageComponent`):** Holds all reactive signals (`items`, `totalCount`, `counts`, `categories`, `health`, `healthError`, `loading`, `saving`, `seeding`, `error`, `selectedId`, `mode`, `mobileView`, `theme`, `guideOpen`, `inspectorWidth`, `deleteTarget`, and filter/sort signals) plus `computed` selectors (`selectedItem`, `hasActiveFilters`, `extraFilterCount`, `isDatabaseEmpty`, `isFilteredEmpty`).
- **`ScratchItemsApiService` & `HealthApiService`:** Issue relative-only `/api/items` and `/health` HTTP requests and pipe errors through `parseApiError()` so `400` validation errors map directly to field messages in `ItemEditorComponent`, `409 Conflict` surfaces **Reload Latest**, and `503`/network failures surface **Retry Sync**.
- **`AnnouncerService`:** Decouples screen-reader announcements (`loadingStatus`, `politeMessage`, `assertiveMessage`) and auto-expiring UI toasts from individual components.
- **Sprint S2 `S2-04` Refinements (`test`):** Added a monotonically increasing `loadSeq` guard in `BoardStateService.loadItems()` (ignoring stale responses from superseded filter/search requests), `ngOnDestroy()` cleanup for `searchDebounce`, error-guarded reload toast, `isDesktopTier` signal in `BoardPageComponent` keeping `.pane-resizer` out of tab order and the accessibility tree in Tier 1/2, and `editorSyncRevision` / `syncRevision` + `pendingStatusTarget` / `lastServerStatus` in `ItemEditorComponent` so failed `PATCH /status` calls roll back `draftStatus` cleanly while status-only updates preserve unsaved title/description/priority/category/tag edits.

### 2.7 Concrete Engineering Gotchas & Lessons Learned

| Area | Gotcha Found During Build / Review | Implemented Solution |
| :--- | :--- | :--- |
| **Standalone NuGet Restore** | Ambient corporate NuGet feeds on developer/CI machines can fail `dotnet restore` inside Docker or clean shells with `401 Unauthorized`. | `versions/v1-idesign/backend/NuGet.Config` runs `<clear />` and pins only `https://api.nuget.org/v3/index.json` (copied into `backend/Dockerfile`). |
| **EF Core 9 Enum Sentinel Trap** | `ItemPriority.Low` (`0`) and `ItemStatus.Open` (`0`) equal CLR `default(T)`. When `.HasDefaultValue(...)` is configured without a custom sentinel, EF Core omits `0` on `INSERT`, silently writing `'medium'` instead of `'low'`. | `ScratchItemEntityConfiguration.cs` explicitly configures `.HasSentinel((ItemStatus)(-1))` and `.HasSentinel((ItemPriority)(-1))`. |
| **SQLite `DateTimeOffset` Sorting** | EF Core SQLite cannot translate `DateTimeOffset` `ORDER BY` natively. | `UtcIso8601DateTimeOffsetConverter` normalizes timestamps to fixed-width `yyyy-MM-ddTHH:mm:ss.fffffffZ` `TEXT` strings so `IX_scratch_items_updated_at` (`ORDER BY updated_at DESC`) sorts chronologically in SQL. |
| **Non-Root Docker SQLite Writes** | `.NET 9` runtime images drop privileges to `$APP_UID` (`1654`); SQLite WAL creation fails if `/app/data` is owned by `root`. Also `aspnet:9.0` omits `curl`. | `backend/Dockerfile` installs `curl` (`--no-install-recommends`), creates `/app/data`, runs `chown -R "$APP_UID":"$APP_UID" /app /app/data`, and switches to `USER $APP_UID`. |
| **Nginx Proxy Path & Precedence** | Adding a trailing slash to `proxy_pass http://api:8080/;` strips `/api/`; also prefix `location /api/` can lose to regex static-extension rules (`location ~* \.(?:js\|css\|...)$`) if a query/path matches an extension. | `nginx.conf` omits the trailing slash on `proxy_pass http://api:8080;` (preserving `/api/...`), uses `location = /health` exact match, and uses `location ^~ /api/` (`S2-04`) to prevent static regex overrides. |
| **`PATCH /toggle` Deserialization** | `ItemsController.Toggle` initially used `new JsonSerializerOptions(JsonSerializerDefaults.Web)` instead of MVC `JsonOptions` (`Program.cs` sets `JsonNumberHandling.Strict` so string `"1"` for integer `version` fails with `400`). | `S2-03` injects `IOptions<JsonOptions>` into `ItemsController` so `PATCH /toggle` shares the exact `JsonSerializerOptions` (and `JsonNumberHandling.Strict`) with `[FromBody]` endpoints, verified by `ToggleEndpoint_UsesMvcJsonOptions_RejectsStringVersionWith400_AndAllowsEmptyOrNumericBody`. |

### 2.8 Verification Commands & Test Matrix

| Checkpoint / Suite | Command | What It Verifies |
| :--- | :--- | :--- |
| **`CP0` (Backend)** | `dotnet test versions/v1-idesign/backend/ScratchBoard.sln --verbosity quiet` | `ScratchBoard.UnitTests` (25 tests: reflection `ArchitectureTests`, `UtilitiesTests`, `ScratchItemRulesEngineTests`, `ScratchItemManagerTests`) + `ScratchBoard.IntegrationTests` (10 tests: `ResourceAccessSqliteTests`, `ItemsApiIntegrationTests` incl. `S2-03` strict toggle JSON, Production 500 sanitization & `Task.WhenAll` concurrency tests; **35/35 passed** in `S2-03`) |
| **`CP1` (Frontend Build)** | `npm --prefix versions/v1-idesign/frontend run build` | Angular 19 production bundle compilation & bundle budget check (`357.55 kB` in `TR-002`; `359.60 kB` / `94.24 kB` transfer in `S2-04`) |
| **`CP1` (Frontend Tests)** | `npm --prefix versions/v1-idesign/frontend test` | Karma + `ChromeHeadlessCI` Jasmine specs (**22/22 passed** in `S2-04`, up from `16/16` in `TR-002`: `HealthApiService`, `ScratchItemsApiService`, `BoardPageComponent`, `createStarterItems()`, `FilterSheetComponent`, `503` recovery/toast suppression, `PATCH /status` rollback & `syncRevision` draft preservation, stale `loadSeq` guard, and Tier 2/desktop `.pane-resizer` `tabindex`/`aria-hidden`) |
| **`CP2` (Docker Stack)** | `docker compose -f versions/v1-idesign/docker-compose.yml config --quiet && docker compose -f versions/v1-idesign/docker-compose.yml build` | Compose schema validation + multi-stage `api` & `frontend` image builds |

---

## Part 3 — Senior Architect View

### 3.1 Pruned IDesign Volatility Decomposition

Rather than decomposing by entity nouns (`ItemService`, `CategoryService`, `TagService`), `v1-idesign` isolates **axes of likely change** into closed horizontal layers while explicitly rejecting Juval Löwy's anti-unit-test stance (`idesign-tests-mandatory` P0 requires automated unit and integration tests across every layer):

| Volatility Axis | Nature of Change | Owning Layer | Encapsulated Implementation (`internal`) | Public Contract |
| :--- | :--- | :--- | :--- | :--- |
| **Client UI & HTTP Edge** | Angular UX, breakpoints, REST verbs, `ProblemDetails`, CORS | `Clients / Api` | Angular components, `ApiProblemDetailsMapper`, `GlobalExceptionHandler` | HTTP `/api/items`, `/health` |
| **Use-Case Orchestration** | Read-validate-write flow, health aggregation, startup init | `Managers` | `ScratchItemManager`, `HealthManager`, `DatabaseInitializer` | `IScratchItemManager`, `IHealthManager`, `IDatabaseInitializer` |
| **Business Rules & Invariants** | Validation limits, tag normalization/dedup, status/`completedAt`, version checks, query normalization | `Engines` | `ScratchItemRulesEngine` | `IScratchItemRulesEngine` |
| **Persistence Dialect & Mapping** | EF Core queries, SQLite WAL/busy-timeout pragmas, UTC ISO-8601 converter, JSON tag mapping | `ResourceAccess` | `ScratchBoardDbContext`, `ScratchItemAccess`, `DatabaseBootstrap`, `SqlitePragmaInterceptor` | `IScratchItemAccess`, `IDatabaseBootstrap` |
| **Physical Storage & Schema** | Table entity structure, SQLite file path, connection/pragma settings | `Resources` | `ScratchItemEntity`, `DatabaseOptions`, `SqlitePragmaSettings` | `ScratchItemEntity`, `DatabaseOptions` |
| **Cross-Cutting Primitives** | Shared DTOs, snake-case enum codecs, deterministic clock, `Result<T>` | `Utilities` | `SystemClock` | `ScratchItemDto`, `Result<T>`, `AppError`, `IClock`, `ScratchItemConstraints` |

### 3.2 Compiler-Enforced Closed-Layer Dependency Graph

```mermaid
flowchart TD
    SPA["Clients: Angular 19 SPA (frontend/)"]
    API["Clients / Api: ScratchBoard.Api (Controllers, ProblemDetails, GlobalExceptionHandler)"]
    MGR["Managers: ScratchBoard.Managers (ScratchItemManager, HealthManager, DatabaseInitializer)"]
    ENG["Engines: ScratchBoard.Engines (ScratchItemRulesEngine)"]
    RA["ResourceAccess: ScratchBoard.ResourceAccess (ScratchItemAccess, internal ScratchBoardDbContext)"]
    RES["Resources: ScratchBoard.Resources (ScratchItemEntity, DatabaseOptions)"]
    UTIL["Utilities: ScratchBoard.Utilities (DTOs, Enums, Result, AppError, IClock)"]
    DB[("SQLite WAL Database")]

    SPA -->|"HTTP JSON /api/* and /health"| API
    API -->|"Allowed: Manager Interfaces"| MGR
    MGR -->|"Allowed"| ENG
    MGR -->|"Allowed"| RA
    ENG -.->|"Allowed Edge (currently pure rules + IClock)"| RA
    RA -->|"Allowed"| RES
    RES -->|"Physical Store"| DB

    API -->|"Allowed"| UTIL
    MGR -->|"Allowed"| UTIL
    ENG -->|"Allowed"| UTIL
    RA -->|"Allowed"| UTIL
    RES -->|"Allowed"| UTIL
```

**Enforcement Mechanisms:**
1. **Compile-Time `.csproj` Graph:** `ScratchBoard.Api` references **only** `ScratchBoard.Managers` and `ScratchBoard.Utilities`. It cannot reference `Microsoft.EntityFrameworkCore`, `ScratchBoard.ResourceAccess`, `ScratchBoard.Resources`, or `ScratchBoard.Engines`.
2. **`internal` Visibility + Composition Root:** `ScratchBoardDbContext`, `ScratchItemAccess`, `ScratchItemRulesEngine`, `ScratchItemManager`, `HealthManager`, and `DatabaseInitializer` are all `internal sealed`. `Program.cs` calls only `builder.Services.AddScratchBoardManagers(builder.Configuration)` and `await app.Services.InitializeScratchBoardDatabaseAsync()`.
3. **Runtime Reflection Guard (`ArchitectureTests.cs`):** Six automated xUnit facts continuously assert assembly reference graphs, controller constructor parameters, `ScratchBoardDbContext` non-public visibility, and zero domain/EF/ASP.NET dependencies in `ScratchBoard.Utilities`.

### 3.3 Optimistic Concurrency & Closed-Layer Call Chain

Every write mutation enforces concurrency at **two layers**: early DTO comparison inside `ScratchItemRulesEngine` (when `version` is provided) and atomic SQL row-version checking inside `ScratchItemAccess.UpdateAsync` (`OriginalValue = expectedVersion` $\rightarrow$ `DbUpdateConcurrencyException` $\rightarrow$ `AppError.Conflict()`):

```mermaid
sequenceDiagram
    autonumber
    participant CA as Client A
    participant CB as Client B
    participant API as ItemsController
    participant MGR as ScratchItemManager
    participant ENG as ScratchItemRulesEngine
    participant RA as ScratchItemAccess
    participant DB as SQLite WAL

    CA->>API: PUT /api/items/id (version=1, title=Edit A)
    API->>MGR: UpdateAsync(id, request)
    MGR->>RA: GetByIdAsync(id)
    RA->>DB: SELECT * FROM scratch_items WHERE id = @id
    DB-->>RA: Row (version=1)
    RA-->>MGR: ScratchItemDto (version=1)
    MGR->>ENG: ValidateAndApplyUpdate(existing, request)
    ENG-->>MGR: ScratchItemDto (version=2)
    MGR->>RA: UpdateAsync(item v2, expectedVersion=1)
    RA->>DB: UPDATE scratch_items SET ..., version=2 WHERE id=@id AND version=1
    DB-->>RA: 1 row updated
    RA-->>MGR: Result.Success(v2)
    MGR-->>API: Result.Success(v2)
    API-->>CA: 200 OK (version=2)

    CB->>API: PUT /api/items/id (stale version=1, title=Edit B)
    API->>MGR: UpdateAsync(id, request)
    MGR->>RA: GetByIdAsync(id)
    RA->>DB: SELECT * FROM scratch_items WHERE id = @id
    DB-->>RA: Row (version=2)
    RA-->>MGR: ScratchItemDto (version=2)
    MGR->>ENG: ValidateAndApplyUpdate(existing, request)
    ENG-->>MGR: Result.Failure(AppError.Conflict)
    MGR-->>API: Result.Failure(Conflict)
    API-->>CB: 409 Conflict (application/problem+json + traceId)
    Note over CB,API: Even if A and B overlap between GetByIdAsync and UpdateAsync, SQLite WHERE version=1 rejects the second write with DbUpdateConcurrencyException
```

### 3.4 Architecture Decisions Matrix & Multi-Version Comparison Baseline

This matrix summarizes the locked decisions in [docs/adr/](adr/README.md) and defines the **benchmark axes** that future `v2-*` (Clean/Hexagonal) and `v3-*` (Vertical Slice) implementations should compare against `v1-idesign`:

| ADR | Decision | Trade-Offs Accepted | Automated Verification | Comparison Metric for `v2-*` / `v3-*` |
| :--- | :--- | :--- | :--- | :--- |
| **[ADR-0001](adr/0001-pruned-idesign-closed-layers.md)** | 6-assembly Pruned IDesign closed layers + `internal` DI wiring | Higher project/DTO-mapping ceremony for 1 entity in exchange for compiler-enforced boundary safety | `ArchitectureTests.cs` (`6` reflection checks) | Project count, boilerplate LOC, ease of swapping persistence or adding a 2nd entity/use case |
| **[ADR-0002](adr/0002-sqlite-wal-and-optimistic-concurrency.md)** | SQLite WAL + `busy_timeout=5000` + UTC ISO-8601 + enum sentinels + `version` token | Single-node writer ceiling & post-SQL tag/search filtering in exchange for zero-ops durability & `409` race safety | `ResourceAccessSqliteTests`, `ItemsApiIntegrationTests`, `S2-03` `Task.WhenAll` race test | Concurrency behavior under load, query pushdown flexibility, schema migration ergonomics |
| **[ADR-0003](adr/0003-angular-19-signals-and-three-tier-foldable-ux.md)** | Angular 19 `OnPush` + Signals + 3-tier Z Fold 7 CSS + `@container` + native `<dialog>` | Custom `1,856`-line `styles.scss` instead of UI kit in exchange for foldable hinge control, WCAG AA, & zero external deps | `CP1` build (`359.60 kB`), `22/22` Karma specs, `S1-02` mockup parity | Bundle size, state-sync simplicity (`BoardStateService`), responsive/a11y parity |
| **[ADR-0004](adr/0004-self-contained-version-folder-and-docker-topology.md)** | Self-contained version root + Nginx `/api/` proxy (`8081:80`) + non-root `$APP_UID` | Version-local config duplication (`NuGet.Config`, Dockerfiles) in exchange for zero cross-version coupling | `CP2` Docker build + live `:8081` smoke + restart retention (`TR-002`, `TR-003`) | Time-to-boot, image footprint, multi-version side-by-side isolation |

### 3.5 Non-Functional Posture & Known Scaling Limits

- **Security Posture:**
  - Parameterized EF Core LINQ queries across all reads/writes (only static pragma SQL from `SqlitePragmaSettings` executes via `DbCommand`, using validated integer/enum options).
  - `GlobalExceptionHandler` logs full exceptions server-side and returns sanitized `500 ProblemDetails` with `traceId` in `Production` (tested in `S2-03`).
  - Non-root `$APP_UID` (`1654`) execution in `backend/Dockerfile`, `IsDevelopment()`-only CORS (`http://localhost:4200`), relative-only SPA URLs, and pure system fonts + inline SVGs (zero third-party CDN/font network calls).
- **Concurrency & Durability Proof:**
  - Scoped `ScratchBoardDbContext` per HTTP request + SQLite `WAL` + `busy_timeout = 5000`.
  - Empirical concurrency verification during `S1-05` (`10/10` parallel creates + `8/8` version-1 races) is now codified as `ConcurrentHttpRequests_HandleParallelWritesAndDeterministicVersionRaces` in `ItemsApiIntegrationTests.cs` (`S2-03`), proving `10/10` parallel `POST /api/items` requests return `201 Created` and `8/8` parallel version-1 `PUT` requests resolve deterministically to `1` `200 OK` (`version = 2`) + `7` `409 Conflict` `ProblemDetails`.
  - `TR-002` and `TR-003` confirmed data survival across `docker compose restart api` on volume `scratchboard_v1_idesign_data` (including strict `PATCH /toggle` `{"version":"1"}` -> `400` via `location ^~ /api/` in `TR-003`).
- **Observability:**
  - `GET /health` executes `SELECT 1;` against SQLite and gates both Compose `depends_on: service_healthy` and Nginx healthchecks; every RFC 7807 error response carries `traceId` (`Activity.Current?.Id ?? httpContext.TraceIdentifier`), surfaced in the UI error banner for diagnostics.
- **Known Scaling Limits & Evolution Path:**
  - **Single-Writer Ceiling:** SQLite WAL supports high concurrent reads and moderate single-process writes, but cannot safely span multiple horizontal `api` replicas on a shared network volume.
  - **In-Memory Search/Tag Filtering (`ScratchItemAccess.QueryAsync`):** Filtering by `category` and `q` after SQL `status`/`priority` projection keeps tag-array search exact (`q=[` returns 0 false matches) for hundreds/thousands of items, but does not paginate at SQL level.
  - **Clean Upgrade Path:** Because `ScratchBoardDbContext` and `ScratchItemEntityConfiguration` are `internal` to `ScratchBoard.ResourceAccess`, migrating to PostgreSQL + FTS + keyset pagination requires replacing only `ResourceAccess` behind `IScratchItemAccess` and `IDatabaseBootstrap`—with zero changes to `Api`, `Managers`, `Engines`, or the Angular SPA.

---

## Part 4 — Chat Session Summary, Usage & Team Utilization

> **Telemetry Snapshot Boundary:** Recorded via Agent Studio MCP telemetry (`Session 604fdee9-b082-417e-9d0c-2d8c1cdf294a`) immediately following Sprint S2 QA gate closure (`S2-06` / `TR-003` PASS), prior to appending this Part 4 section and executing the final `S2-07` local Git commit. All role models are reported using portable capability tiers (**Reasoning tier** / **Balanced tier**).

### 4.1 Session Headline Metrics

| Metric | Observed Value | Baseline / Benchmark Context |
| :--- | :--- | :--- |
| **Total Session Tokens** | **34,280,227** (`3,401,590` fresh) | `10.08x` context reuse multiplier across Sprint S1 + S2 |
| **Token Composition** | `2,812,754` uncached input · `30,878,637` cache read · `0` cache write · `514,685` output · `74,151` reasoning | **91.7% cache hit rate** (`+21.8 pts` vs. `69.9%` 7-day workspace baseline) |
| **Estimated Spend & Credits** | **$9.31 USD** / **931.1 compute credits** across **27** coordinator turns | Prompt caching saved **~2,473.2 credits** in 24h workspace telemetry |
| **Cache Savings (USD)** | **~$24.73 USD** saved via prompt caching | High prefix stability from `context_pool` and scoped agent briefs |
| **Peak Context Utilization** | **22.5%** | **100% Smart Zone** (`<= 40%`), **0** context handoffs needed, **0** unhandled drift events |
| **Tool Reliability** | **733** total calls · **18** errors (**2.46%** error rate) | **7.0 pts better** than `9.5%` 7-day workspace baseline |
| **Shared Context Pool** | **13** entries (`11` fresh, `2` stale, `0` expired) · **31 hits**, **0 misses** | **277,768 tokens saved** avoiding redundant scans & rebuilds |
| **Delegation Health** | **0/12** trivial spawns · **~20%** orchestrator share · **80%** specialist execution | **4** structured `ask_human` checkpoints (mockup approval, design-only unlock, Docker `CP2` retry, S2 scope/repo prep) |

### 4.2 Execution Waves & Human-in-the-Loop Checkpoints

```mermaid
flowchart LR
    W1["Wave 1: S1-01 Spec + S1-02 Mockup"]
    H1["HITL 1-2: Mockup Approval + Design Lock"]
    W2["Wave 2: S1-03 Backend + S1-04 Frontend (Parallel)"]
    W3["Wave 3: S1-05 Review + S1-06 QA TR-002 (HITL 3: Docker CP2 Retry)"]
    H4["HITL 4: S2 Scope and Monorepo Prep"]
    W4["Wave 4: S2-01..S2-04 Parallel Delivery"]
    W5["Wave 5: S2-05 Review + S2-06 QA TR-003 + S2-07 Git Commit"]

    W1 --> H1 --> W2 --> W3 --> H4 --> W4 --> W5
```

### 4.3 Team Roster & Utilization Across Sprint S1 + S2 (8 Active Roles)

| Role | Portable Tier | Dispatches & Scope | Telemetry & Efficiency Highlights |
| :--- | :--- | :--- | :--- |
| **`orchestrator`** | **Reasoning tier** *(Coordinator)* | `S1` & `S2` board lifecycle, specialist dispatch & QA gate enforcement (strictly read-only) | `7,566,333` tok · `284.9` cr · `19.9%` peak ctx · `112` calls (`5` errs) |
| **`frontend-engineer`** | **Balanced tier** | 2 dispatches (`S1-04` Angular 19 SPA/Nginx; `S2-04` P2 polish, `^~ /api/`, `22/22` Karma specs) | `8,100,932` tok (`5.49M` + `2.61M`) · `65.8` cr (`45.7` + `20.1`) · `22.0%` peak (`16.8%` avg) · `0.8%` err (`~8.1 cr / 1M tok`, highest credit efficiency) |
| **`code-reviewer`** | **Reasoning tier** | 2 dispatches (`S1-05` full 5-pillar audit; `S2-05` delta review & ADR/doc consistency) | `5,675,222` tok (`3.87M` in S1 to `~1.80M` in S2, `>50%` drop via delta scoping) · `193.1` cr (`119.9` + `~73.2`) · `22.5%` peak (`19.1%` avg) · `0%` err in S1 |
| **`architect`** | **Reasoning tier** | 2 dispatches (`S1-01` `spec.md`; `S2-02` multi-audience writeup + 4 MADR ADRs) | `3,859,198` tok (`S2-02`: `3.30M`) · `162.2` cr (`S2-02`: `114.5`) · `17.0%` peak ctx · `0%` err |
| **`ux-designer`** | **Reasoning tier** | 1 dispatch (`S1-02` 3-tier mockup + `ask_human` human sign-off) | `3,639,286` tok · `163.0` cr · `18.5%` peak ctx · `48` calls (`4` errs) |
| **`backend-engineer`** | **Balanced tier** | 2 dispatches (`S1-03` 6-assembly `.NET 9` IDesign + SQLite WAL + Compose; `S2-03` strict JSON + `35/35` xUnit tests) | Combined with `qa-validator` & `team-setup` on Balanced tier for the remaining `~5.44M` session tokens / `~62` credits |
| **`qa-validator`** | **Balanced tier** | 2 dispatches / 3 formal runs (`TR-001`, `TR-002`, `TR-003` across `CP0`, `CP1`, `CP2` + live `:8081` smoke tests) | Executed full regression & live container SQLite restart persistence verification on Balanced tier |
| **`team-setup`** | **Balanced tier** | 2 dispatches (`S2-01` `.gitignore`, root `README.md`, `git init -b main`, `doctor` 0 drift; `S2-07` final local commit) | Enforced root monorepo hygiene and clean Git tree verification on Balanced tier |

### 4.4 Work Category Spend & Token Distribution

```mermaid
xychart-beta
    title "Session Token Share by Work Category (M Tokens)"
    x-axis ["Reasoning-Plan", "Explore-Read", "Code-Edit", "Conversation", "Board-MCP", "Other-Shell"]
    y-axis "Tokens (M)" 0 --> 16
    bar [15.01, 4.16, 4.14, 3.67, 2.87, 4.43]
```

| Work Category | Tokens | Share | Compute Credits | Estimated Cost (USD) |
| :--- | :---: | :---: | :---: | :---: |
| **Reasoning & Planning** | `15.01M` | `43.8%` | `434.8 cr` | `$4.35` |
| **Exploration & Reads** | `4.16M` | `12.1%` | `120.7 cr` | `$1.21` |
| **Code Editing** | `4.14M` | `12.1%` | `55.4 cr` | `$0.55` |
| **Conversation Overhead** | `3.67M` | `10.7%` | `112.4 cr` | `$1.12` |
| **Board & MCP Workflow** | `2.87M` | `8.4%` | `92.3 cr` | `$0.92` |
| **Other / Shell & Test Execution** | `~4.43M` *(incl. `2.24M` across `100` shell/build/test calls)* | `12.9%` (`6.5%` shell) | `~115.5 cr` | `~$1.16` |

### 4.5 Top Tool Activity & Retrospective Learnings for `v2-*`

- **Top Tool Activity (`733` calls, `18` errors / `2.46%`):**
  - `read_file`: `316` calls (`9` errors)
  - `call_mcp_tool`: `158` calls (`7` errors)
  - `write_file`: `105` calls (`0` errors)
  - `run_command`: `96` calls (`2` errors)
  - `edit_file`: `42` calls (`0` errors)
- **Actionable Retrospective Optimizations for Next Architecture Variant (`v2-*`):**
  1. **Keep implementation & QA on Balanced tier:** `frontend-engineer`, `backend-engineer`, `qa-validator`, and `team-setup` achieved `~4–5x` better credit efficiency (`~8.1 cr / 1M tok` on `frontend-engineer` vs. `31–45 cr / 1M tok` on Reasoning-tier specialists), reserving Reasoning tier for architecture, UX, code review, and coordinator synthesis.
  2. **Scope follow-up reviews strictly to deltas:** Scoping `S2-05` specifically to Sprint S2 diffs and doc/ADR consistency reduced `code-reviewer` token consumption by `>50%` (`3.87M` in `S1-05` down to `~1.80M` in `S2-05`) while still catching 4 actionable P2 notes.
  3. **Pre-index diffs on Fast/Balanced tier before Reasoning review:** Capturing compact `git diff --stat` and symbol maps before dispatching `code-reviewer` trims Reasoning-tier exploration overhead (`12.1%` of tokens).
  4. **Enforce quiet/tailed shell discipline:** Piping `dotnet test --verbosity quiet`, Angular builds, and Docker Compose checks kept shell/test execution to `6.5%` of total session tokens (`2.24M` across `100` calls).
  5. **Seed custom checkpoints in `board.json` at project init:** Aligning `suites.full` (`[CP0, CP1, CP2]`) during initial board setup avoids mid-sprint checkpoint suite mismatches across `team.yaml` and `board.json`.
