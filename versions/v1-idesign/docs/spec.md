# ScratchBoard (`v1-idesign`) — Architecture & Technical Specification

- **Project:** ScratchBoard (`scratchboard`) — Experiment Variant `v1-idesign`
- **Board Item:** `S1-01`
- **Rigor Tier:** `standard`
- **Architecture Profile:** Pruned IDesign Method (`volatility-based`, `closedLayers=true`, `callChainValidation=true`)
- **Target Stack:** ASP.NET Core Web API (`.NET 9`), EF Core + SQLite (WAL mode), Angular 19 SPA (standalone components), Nginx reverse proxy, Docker Compose

---

## 1. Goal, Non-Goals & Self-Containment

### 1.1 Goal
Deliver an implementation-ready, strictly self-contained ScratchBoard vertical application under `versions/v1-idesign/` enabling users to capture, organize, prioritize, filter, search, toggle, and delete scratchpad notes/tasks backed by durable SQLite storage behind a Pruned IDesign .NET Web API and a three-tier responsive Angular SPA.

### 1.2 Non-Goals
- Multi-user authentication, RBAC, or multi-tenant workspace isolation.
- Real-time push transport (WebSockets/SignalR).
- External databases or cloud dependencies outside the local Docker Compose stack.
- Sharing source, dependencies, configs, or build artifacts outside `versions/v1-idesign/` (except Agent Studio metadata in `.agent-team/`, `pipeline/`, and `docs/mockups/v1-idesign/`).

### 1.3 Strict Self-Containment Layout (`versions/v1-idesign/`)

All application code, specs, tests, Dockerfiles, Nginx config, and `docker-compose.yml` reside exclusively under `versions/v1-idesign/`:

```text
versions/v1-idesign/
├── README.md
├── docker-compose.yml
├── docs/
│   └── spec.md
├── backend/
│   ├── global.json
│   ├── ScratchBoard.sln
│   ├── Dockerfile
│   ├── .dockerignore
│   ├── src/
│   │   ├── ScratchBoard.Utilities/
│   │   │   └── ScratchBoard.Utilities.csproj
│   │   ├── ScratchBoard.Resources/
│   │   │   └── ScratchBoard.Resources.csproj
│   │   ├── ScratchBoard.ResourceAccess/
│   │   │   └── ScratchBoard.ResourceAccess.csproj
│   │   ├── ScratchBoard.Engines/
│   │   │   └── ScratchBoard.Engines.csproj
│   │   ├── ScratchBoard.Managers/
│   │   │   └── ScratchBoard.Managers.csproj
│   │   └── ScratchBoard.Api/
│   │       └── ScratchBoard.Api.csproj
│   └── tests/
│       ├── ScratchBoard.UnitTests/
│       │   └── ScratchBoard.UnitTests.csproj
│       └── ScratchBoard.IntegrationTests/
│           └── ScratchBoard.IntegrationTests.csproj
└── frontend/
    ├── Dockerfile
    ├── .dockerignore
    ├── nginx.conf
    ├── proxy.conf.json
    ├── package.json
    ├── angular.json
    ├── tsconfig.json
    ├── tsconfig.app.json
    ├── tsconfig.spec.json
    └── src/
        ├── index.html
        ├── main.ts
        ├── styles.scss
        └── app/
            ├── app.component.ts
            ├── app.config.ts
            ├── app.routes.ts
            ├── core/
            │   ├── api/
            │   │   ├── scratch-items-api.service.ts
            │   │   └── health-api.service.ts
            │   └── models/
            │       └── scratch-item.models.ts
            ├── features/
            │   └── board/
            └── shared/
```

### 1.4 SDK & Compiler-Enforced Layer Assemblies
- **TFM Alignment:** Pin `backend/global.json` to SDK `9.0.304` (`"rollForward": "latestFeature"`) matching the local `.NET 9.0.304` SDK and Docker `mcr.microsoft.com/dotnet/sdk:9.0` / `mcr.microsoft.com/dotnet/aspnet:9.0` images. All `.csproj` projects target `net9.0` with `<Nullable>enable</Nullable>` and `<ImplicitUsings>enable</ImplicitUsings>`.
- **Node & Angular Alignment:** Host Node is `v22.12.0`; Docker build stage uses `node:22-alpine` with Angular 19 (`@angular/core@^19`).
- **Compiler-Enforced `<ProjectReference>` Graph:**

| Project | IDesign Layer | Allowed `<ProjectReference>` Targets | Encapsulation Rule |
| :--- | :--- | :--- | :--- |
| `ScratchBoard.Utilities` | `Utilities` | *(none)* | Pure C# contracts, DTOs, enums, `IClock`, `Result<T>`, `AppError`, validation constants. Zero EF Core or ASP.NET Core deps. |
| `ScratchBoard.Resources` | `Resources` | `ScratchBoard.Utilities` | Physical persistence entity (`ScratchItemEntity`) and `DatabaseOptions`. |
| `ScratchBoard.ResourceAccess` | `ResourceAccess` | `ScratchBoard.Resources`, `ScratchBoard.Utilities` | Exposes `public` `IScratchItemAccess` & `IDatabaseBootstrap` + `AddScratchBoardResourceAccess()`; `ScratchBoardDbContext` and repository classes are `internal`. |
| `ScratchBoard.Engines` | `Engines` | `ScratchBoard.ResourceAccess`, `ScratchBoard.Utilities` | Exposes `public` `IScratchItemRulesEngine` + `AddScratchBoardEngines()`; concrete engines are `internal`. |
| `ScratchBoard.Managers` | `Managers` | `ScratchBoard.Engines`, `ScratchBoard.ResourceAccess`, `ScratchBoard.Utilities` | Exposes `public` `IScratchItemManager`, `IHealthManager`, and `AddScratchBoardManagers()`; calls `AddScratchBoardEngines()` and `AddScratchBoardResourceAccess()`. Concrete managers are `internal`. |
| `ScratchBoard.Api` | `Clients` / `Api` | `ScratchBoard.Managers`, `ScratchBoard.Utilities` | **ONLY** references `Managers` and `Utilities`. Has **zero** compile-time or runtime injection of `DbContext`, `ResourceAccess`, `Resources`, or `Engines`. |

> **Design Note on DI Composition:** Because `ScratchBoard.Api` invokes `builder.Services.AddScratchBoardManagers(builder.Configuration)` and `Managers` wires `AddScratchBoardEngines()` and `AddScratchBoardResourceAccess(configuration)`, `Api` never references `Microsoft.EntityFrameworkCore` or `ResourceAccess` types. An automated reflection architecture test in `ScratchBoard.UnitTests` enforces these boundaries continuously.

---

## 2. Volatility Analysis & Closed-Layer Call-Chain Validation

### 2.1 Axes of Volatility

| Volatility Axis | Nature of Likely Change | Owning Layer / Project | Encapsulated Artifact(s) |
| :--- | :--- | :--- | :--- |
| **Client UI & HTTP Transport** | Angular layout, responsive breakpoints, HTTP verbs, JSON serialization, `ProblemDetails` mapping, CORS, OpenAPI | `Clients` (`frontend/` + `ScratchBoard.Api`) | Angular SPA, `ItemsController`, `HealthController`, `ApiProblemDetailsMapper` |
| **Use-Case Orchestration** | Workflow sequencing across reads/rules/writes, error-to-result translation, health aggregation, future async notifications | `Managers` (`ScratchBoard.Managers`) | `IScratchItemManager`, `IHealthManager` |
| **Domain Rules & Invariants** | Field validation lengths, tag normalization/dedup, status transition rules, `completedAt` invariant, concurrency token check, sort/filter specification | `Engines` (`ScratchBoard.Engines`) | `IScratchItemRulesEngine` |
| **Persistence Dialect & Mapping** | EF Core query translation, SQLite WAL/busy-timeout pragmas, ISO-8601 UTC string converter, JSON tag column serialization | `ResourceAccess` (`ScratchBoard.ResourceAccess`) | `IScratchItemAccess`, `IDatabaseBootstrap`, `ScratchBoardDbContext` (`internal`), `SqlitePragmaInterceptor` (`internal`) |
| **Physical Storage & Schema** | SQLite file path (`/app/data/scratchboard.db`), table DDL, indexes, Docker volume location | `Resources` (`ScratchBoard.Resources` + SQLite file) | `ScratchItemEntity`, `DatabaseOptions`, EF migrations |
| **Cross-Cutting Primitives** | Shared DTOs, enums, `IClock` abstraction for deterministic testing, typed errors | `Utilities` (`ScratchBoard.Utilities`) | `ScratchItemDto`, `ItemStatus`, `ItemPriority`, `Result<T>`, `IClock` |

### 2.2 Closed-Layer Call Matrix

| Caller \ Callee | `Clients/Api` | `Managers` | `Engines` | `ResourceAccess` | `Resources` | `Utilities` |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| **`Clients/Api`** | — | **Allowed** | Forbidden | Forbidden | Forbidden | **Allowed** |
| **`Managers`** | Events only | Async only | **Allowed** | **Allowed** | Forbidden | **Allowed** |
| **`Engines`** | Forbidden | Events only | Forbidden | **Allowed** | Forbidden | **Allowed** |
| **`ResourceAccess`** | Forbidden | Forbidden | Forbidden | — | **Allowed** | **Allowed** |
| **`Utilities`** | Forbidden | Forbidden | Forbidden | Forbidden | Forbidden | — |

### 2.3 Acyclic Use-Case Call Chains

Every backend use case follows a strictly downward, acyclic path:

1. **List / Filter / Search (`GET /api/items`):**
   `ItemsController.List` (`Api`) $\rightarrow$ `IScratchItemManager.ListAsync` (`Managers`) $\rightarrow$ `IScratchItemRulesEngine.NormalizeQuery` (`Engines`) $\rightarrow$ `IScratchItemAccess.QueryAsync` (`ResourceAccess`, executes filtered list + global summary counts + distinct categories) $\rightarrow$ SQLite (`Resources`).
2. **Get Item (`GET /api/items/{id}`):**
   `ItemsController.GetById` (`Api`) $\rightarrow$ `IScratchItemManager.GetByIdAsync` (`Managers`) $\rightarrow$ `IScratchItemAccess.GetByIdAsync` (`ResourceAccess`) $\rightarrow$ SQLite (`Resources`).
3. **Create Item (`POST /api/items`):**
   `ItemsController.Create` (`Api`) $\rightarrow$ `IScratchItemManager.CreateAsync` (`Managers`) $\rightarrow$ `IScratchItemRulesEngine.ValidateAndBuildNew` (`Engines`, uses `IClock`) $\rightarrow$ `IScratchItemAccess.CreateAsync` (`ResourceAccess`) $\rightarrow$ SQLite (`Resources`).
4. **Full Update (`PUT /api/items/{id}`):**
   `ItemsController.Update` (`Api`) $\rightarrow$ `IScratchItemManager.UpdateAsync` (`Managers`) $\rightarrow$ `IScratchItemAccess.GetByIdAsync` (`ResourceAccess`) $\rightarrow$ `IScratchItemRulesEngine.ValidateAndApplyUpdate` (`Engines`, verifies optional `version`, enforces `completedAt`) $\rightarrow$ `IScratchItemAccess.UpdateAsync` (`ResourceAccess`) $\rightarrow$ SQLite (`Resources`).
5. **Toggle Completion (`PATCH /api/items/{id}/toggle`):**
   `ItemsController.Toggle` (`Api`) $\rightarrow$ `IScratchItemManager.ToggleCompleteAsync` (`Managers`) $\rightarrow$ `IScratchItemAccess.GetByIdAsync` (`ResourceAccess`) $\rightarrow$ `IScratchItemRulesEngine.ToggleCompletion` (`Engines`) $\rightarrow$ `IScratchItemAccess.UpdateAsync` (`ResourceAccess`) $\rightarrow$ SQLite (`Resources`).
6. **Set Status (`PATCH /api/items/{id}/status`):**
   `ItemsController.SetStatus` (`Api`) $\rightarrow$ `IScratchItemManager.UpdateStatusAsync` (`Managers`) $\rightarrow$ `IScratchItemAccess.GetByIdAsync` (`ResourceAccess`) $\rightarrow$ `IScratchItemRulesEngine.TransitionStatus` (`Engines`) $\rightarrow$ `IScratchItemAccess.UpdateAsync` (`ResourceAccess`) $\rightarrow$ SQLite (`Resources`).
7. **Delete Item (`DELETE /api/items/{id}`):**
   `ItemsController.Delete` (`Api`) $\rightarrow$ `IScratchItemManager.DeleteAsync` (`Managers`) $\rightarrow$ `IScratchItemAccess.DeleteAsync` (`ResourceAccess`) $\rightarrow$ SQLite (`Resources`).
8. **Health Check (`GET /health`):**
   `HealthController.Get` / ASP.NET `IHealthCheck` (`Api`) $\rightarrow$ `IHealthManager.CheckHealthAsync` (`Managers`) $\rightarrow$ `IScratchItemAccess.CheckHealthAsync` (`ResourceAccess`, runs `SELECT 1;`) $\rightarrow$ SQLite (`Resources`).

---

## 3. Domain Model & SQLite Persistence Schema

### 3.1 Canonical Domain Entity (`ScratchItem`)

| Field | CLR Type | SQLite Column | Rules & Invariants |
| :--- | :--- | :--- | :--- |
| `id` | `Guid` | `id TEXT PRIMARY KEY` | UUID v4 string (lowercase hyphenated 36-char format). Generated on create. |
| `title` | `string` | `title TEXT NOT NULL` | Required, trimmed, `1..120` chars. |
| `description` | `string?` | `description TEXT NULL` | Optional, trimmed; whitespace-only normalizes to `null`; max `2000` chars. |
| `status` | `ItemStatus` | `status TEXT NOT NULL` | Canonical enum: `open` \| `in_progress` \| `done` (default `open`). |
| `isCompleted` | `bool` *(DTO only)* | *(derived, not stored)* | Strictly derived as `status == ItemStatus.Done`. Eliminates DB drift. |
| `priority` | `ItemPriority` | `priority TEXT NOT NULL` | Enum: `low` \| `medium` \| `high` (default `medium`). |
| `category` | `string?` | `category TEXT NULL` | Optional short group label, trimmed, max `32` chars; whitespace-only normalizes to `null`. |
| `tags` | `IReadOnlyList<string>` | `tags_json TEXT NOT NULL` | Optional list, max `10` tags; each tag trimmed, `1..24` chars, case-insensitive deduplicated (preserving first seen casing), empty entries stripped. Stored as JSON array `'[]'`. |
| `version` | `int` | `version INTEGER NOT NULL` | Starts at `1`; incremented by `+1` on every mutation. EF Core `[ConcurrencyCheck]` / `IsConcurrencyToken()`. |
| `createdAt` | `DateTimeOffset` | `created_at TEXT NOT NULL` | UTC ISO-8601 (`O` / `yyyy-MM-ddTHH:mm:ss.fffffffZ`) set once on create via `IClock.UtcNow`. |
| `updatedAt` | `DateTimeOffset` | `updated_at TEXT NOT NULL` | UTC ISO-8601 set on create and updated on every mutation. |
| `completedAt` | `DateTimeOffset?` | `completed_at TEXT NULL` | UTC ISO-8601 set when `status` enters `done`; cleared to `null` when transitioning from `done` to `open` or `in_progress`. |

### 3.2 SQLite DDL & Indexes

```sql
CREATE TABLE IF NOT EXISTS scratch_items (
    id           TEXT    NOT NULL CONSTRAINT PK_scratch_items PRIMARY KEY,
    title        TEXT    NOT NULL,
    description  TEXT    NULL,
    status       TEXT    NOT NULL DEFAULT 'open'
                         CONSTRAINT CK_scratch_items_status CHECK (status IN ('open', 'in_progress', 'done')),
    priority     TEXT    NOT NULL DEFAULT 'medium'
                         CONSTRAINT CK_scratch_items_priority CHECK (priority IN ('low', 'medium', 'high')),
    category     TEXT    NULL,
    tags_json    TEXT    NOT NULL DEFAULT '[]',
    version      INTEGER NOT NULL DEFAULT 1
                         CONSTRAINT CK_scratch_items_version CHECK (version >= 1),
    created_at   TEXT    NOT NULL,
    updated_at   TEXT    NOT NULL,
    completed_at TEXT    NULL
);

CREATE INDEX IF NOT EXISTS IX_scratch_items_status     ON scratch_items (status);
CREATE INDEX IF NOT EXISTS IX_scratch_items_priority   ON scratch_items (priority);
CREATE INDEX IF NOT EXISTS IX_scratch_items_category   ON scratch_items (category);
CREATE INDEX IF NOT EXISTS IX_scratch_items_updated_at ON scratch_items (updated_at DESC);
```

### 3.3 EF Core, SQLite Concurrency & Lifecycle Contracts

- **Scoped `DbContext` Lifetime:** Register `ScratchBoardDbContext` as `ServiceLifetime.Scoped` (default `AddDbContext`). Never capture `DbContext` in singletons or share instances across concurrent tasks.
- **ISO-8601 UTC Converter:** EF Core SQLite cannot translate `DateTimeOffset` `ORDER BY` natively. Configure a `ValueConverter<DateTimeOffset, string>` (and nullable counterpart) formatting strictly in UTC fixed-width ISO-8601 (`yyyy-MM-ddTHH:mm:ss.fffffffZ`) so SQL `ORDER BY updated_at DESC` and `created_at DESC` sort chronologically and deterministically.
- **SQLite WAL Mode & Busy Timeout:**
  - Default connection string in Docker: `Data Source=/app/data/scratchboard.db;Cache=Shared;Default Timeout=5;Pooling=True`.
  - Register an EF Core `DbConnectionInterceptor` (scoped/stateless) executing on connection open:
    ```sql
    PRAGMA journal_mode = WAL;
    PRAGMA busy_timeout = 5000;
    PRAGMA synchronous = NORMAL;
    PRAGMA foreign_keys = ON;
    ```
  - This guarantees concurrent HTTP reads/writes avoid `SQLITE_BUSY` failures.
- **Startup Initialization (`IDatabaseBootstrap`):**
  - Invoked explicitly once during `Program.cs` startup via a temporary DI scope (`await scope.ServiceProvider.GetRequiredService<IDatabaseBootstrap>().InitializeAsync()`), **never** inside a `DbContext` constructor or HTTP request path.
  - Ensures the parent directory of file-backed SQLite paths exists (`Directory.CreateDirectory`, skipped for `:memory:`).
  - Applies pending EF Core migrations (`await dbContext.Database.MigrateAsync()`), with an initial migration checked into `ScratchBoard.ResourceAccess/Migrations/`.
  - Verifies WAL + busy timeout pragmas.
- **Container Non-Root Volume Permissions:** `.NET 9` ASP.NET images support running as non-root `app` (`$APP_UID = 1654`). `backend/Dockerfile` must create `/app/data` and `chown` it to `$APP_UID` before dropping privileges (`USER $APP_UID`), ensuring SQLite can create `scratchboard.db`, `scratchboard.db-wal`, and `scratchboard.db-shm` inside the mounted volume `/app/data`.

---

## 4. REST API Contract (`/api/items` and `/health`)

### 4.1 Serialization & Conventions
- **Media Types:** `application/json; charset=utf-8` for success payloads; `application/problem+json` (RFC 7807 / RFC 9110) for errors.
- **JSON Casing:** `camelCase` property names; enum values serialized/deserialized as exact lowercase snake-case strings (`open`, `in_progress`, `done`, `low`, `medium`, `high`). Reject unknown/malformed enum strings with `400 Bad Request`.
- **Timestamps:** UTC ISO-8601 strings ending in `Z`.

### 4.2 JSON DTO Schemas

#### `ScratchItemDto`
```json
{
  "id": "5b7d2b4e-8f4d-4d4a-9b81-1e2f90e9b71c",
  "title": "Configure SQLite WAL pragmas",
  "description": "Ensure busy_timeout=5000 and WAL mode on connection open.",
  "status": "in_progress",
  "isCompleted": false,
  "priority": "high",
  "category": "Backend",
  "tags": ["sqlite", "efcore"],
  "version": 2,
  "createdAt": "2026-12-16T06:00:00.0000000Z",
  "updatedAt": "2026-12-16T06:10:00.0000000Z",
  "completedAt": null
}
```

#### `ScratchItemListResponse` (`GET /api/items`)
```json
{
  "items": [ /* ScratchItemDto[] */ ],
  "totalCount": 1,
  "counts": {
    "total": 12,
    "open": 5,
    "inProgress": 3,
    "done": 4,
    "highPriorityOpen": 2
  },
  "categories": ["Backend", "Frontend", "Ops"]
}
```
- `items`: Items matching the active `status`, `priority`, `category`, and `q` filters, sorted by `sort`.
- `totalCount`: `items.length` (count of items matching current query filters).
- `counts`: Global unfiltered counts across all persisted items (`highPriorityOpen` counts items with `priority == 'high'` AND `status != 'done'`), keeping UI KPI cards and status tab badges accurate even when a filter is active.
- `categories`: Distinct non-null `category` values across all persisted items sorted alphabetically (case-insensitive), keeping category filter options stable while filtering.

#### Mutation Request Payloads
- **`CreateScratchItemRequest` (`POST /api/items`):**
  ```json
  {
    "title": "string (required, 1..120 chars after trim)",
    "description": "string | null (optional, <= 2000 chars)",
    "status": "'open' | 'in_progress' | 'done' (optional, default 'open')",
    "priority": "'low' | 'medium' | 'high' (optional, default 'medium')",
    "category": "string | null (optional, <= 32 chars)",
    "tags": ["string (optional, <= 10 items, each 1..24 chars)"]
  }
  ```
- **`UpdateScratchItemRequest` (`PUT /api/items/{id}`):**
  Same fields as `CreateScratchItemRequest`, except `status` and `priority` are required (or explicit replacement semantics per HTTP `PUT`), plus optional optimistic concurrency field:
  ```json
  {
    "title": "string (required, 1..120 chars)",
    "description": "string | null (optional, <= 2000 chars)",
    "status": "'open' | 'in_progress' | 'done' (required)",
    "priority": "'low' | 'medium' | 'high' (required)",
    "category": "string | null (optional, <= 32 chars)",
    "tags": ["string (optional, <= 10 items, each 1..24 chars)"],
    "version": 2
  }
  ```
  - `version` (`int?`): Optional optimistic concurrency token. If provided and `version != stored.version`, API returns `409 Conflict`. If omitted, updates against the latest stored row (still surfacing `409` on concurrent DB write race).
- **`UpdateScratchItemStatusRequest` (`PATCH /api/items/{id}/status`):**
  ```json
  {
    "status": "'open' | 'in_progress' | 'done' (required)",
    "version": 2
  }
  ```
  - `version` is optional (`int?`) with the same `409 Conflict` semantics.
- **`ToggleScratchItemRequest` (`PATCH /api/items/{id}/toggle`):**
  - Body is optional (supports empty body `{}` or no body with `Content-Length: 0`, or `{ "version": 2 }`).
  - Transition rule:
    - If `status == 'done'` $\rightarrow$ transitions to `'open'`, `completedAt = null`.
    - If `status == 'open' || status == 'in_progress'` $\rightarrow$ transitions to `'done'`, `completedAt = utcNow`.
    - Increments `version` and updates `updatedAt`.

#### `HealthStatusDto` (`GET /health`)
```json
{
  "status": "Healthy",
  "checks": {
    "database": "Healthy"
  },
  "timestampUtc": "2026-12-16T06:15:00.0000000Z"
}
```
Returns `200 OK` when `database == "Healthy"`, or `503 Service Unavailable` (`status: "Unhealthy"`, `database: "Unhealthy"`) if SQLite connectivity/query fails.

### 4.3 Endpoint Specifications

| Method & Route | Query / Body | Success Response | Error Responses |
| :--- | :--- | :--- | :--- |
| `GET /api/items` | Query: `status?`, `priority?`, `category?`, `q?`, `sort?` | `200 OK` (`ScratchItemListResponse`) | `400` (invalid filter/sort/`q` > 100), `500` |
| `GET /api/items/{id:guid}` | Route `id` (UUID) | `200 OK` (`ScratchItemDto`) | `400` (invalid UUID), `404`, `500` |
| `POST /api/items` | `CreateScratchItemRequest` | `201 Created` (`ScratchItemDto`, `Location: /api/items/{id}`) | `400`, `500` |
| `PUT /api/items/{id:guid}` | `UpdateScratchItemRequest` | `200 OK` (`ScratchItemDto`) | `400`, `404`, `409`, `500` |
| `PATCH /api/items/{id:guid}/toggle` | Optional `ToggleScratchItemRequest` | `200 OK` (`ScratchItemDto`) | `400`, `404`, `409`, `500` |
| `PATCH /api/items/{id:guid}/status` | `UpdateScratchItemStatusRequest` | `200 OK` (`ScratchItemDto`) | `400`, `404`, `409`, `500` |
| `DELETE /api/items/{id:guid}` | Route `id` (UUID) | `204 No Content` | `400`, `404`, `500` |
| `GET /health` | None | `200 OK` (`HealthStatusDto`) | `503` (`HealthStatusDto` Unhealthy) |

#### Query Parameter Semantics (`GET /api/items`)
- `status`: Optional (`open` \| `in_progress` \| `done` \| `all`; omitted or `all` returns all statuses). Invalid values return `400`.
- `priority`: Optional (`low` \| `medium` \| `high` \| `all`; omitted or `all` returns all priorities). Invalid values return `400`.
- `category`: Optional string (`<= 32` chars after trim); case-insensitive exact match against `category`.
- `q`: Optional search string (`<= 100` chars after trim); case-insensitive substring match across `title`, `description`, `category`, and any entry in `tags`.
- `sort`: Optional enum:
  - `updated_desc` *(default)*: `updatedAt DESC`, `createdAt DESC`
  - `created_desc`: `createdAt DESC`
  - `priority_desc`: `high` (3) > `medium` (2) > `low` (1), tie-break `updatedAt DESC`
  - `status_asc`: `open` (1) < `in_progress` (2) < `done` (3), tie-break `priority` DESC, `updatedAt DESC`
  - `title_asc`: `title` case-insensitive ascending, tie-break `updatedAt DESC`

### 4.4 Validation Rules & RFC 7807 `ProblemDetails` Contract

#### Validation Limits
- `title`: Required; trimmed; `1 <= length <= 120`.
- `description`: Optional; trimmed (whitespace-only $\rightarrow$ `null`); `length <= 2000`.
- `category`: Optional; trimmed (whitespace-only $\rightarrow$ `null`); `length <= 32`.
- `tags`: Optional; `count <= 10`; empty/whitespace tags dropped; each retained tag trimmed `1 <= length <= 24`; case-insensitive duplicates collapsed keeping first occurrence. Reject with `400` if > 10 unique tags or any non-empty tag > 24 chars.
- `q`: Optional; trimmed; `length <= 100`.
- `version`: Optional when provided; must be `>= 1`.

#### Error Status Codes & Payloads
- **`400 Bad Request` (`ValidationProblemDetails`):**
  ```json
  {
    "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
    "title": "One or more validation errors occurred.",
    "status": 400,
    "instance": "/api/items",
    "errors": {
      "title": ["Title must be between 1 and 120 characters."]
    },
    "traceId": "00-..."
  }
  ```
- **`404 Not Found` (`ProblemDetails`):** Item `id` does not exist (`status: 404`, `title: "Item not found"`).
- **`409 Conflict` (`ProblemDetails`):** Provided `version` does not match current item version, or concurrent DB update (`DbUpdateConcurrencyException`) occurred (`status: 409`, `title: "Concurrency conflict"`, `detail: "The item was modified by another request. Reload the latest version and try again."`).
- **`500 Internal Server Error` (`ProblemDetails`):** Unhandled exceptions caught by global `IExceptionHandler` (`status: 500`, `title: "An unexpected error occurred."`, generic `detail` with `traceId`; never expose stack traces or connection strings in `Production`).

---

## 5. Docker Compose, Reverse Proxy & Local Dev Topology

### 5.1 Docker Compose (`versions/v1-idesign/docker-compose.yml`)
- **Project Name:** `name: scratchboard-v1-idesign`
- **Services:**
  1. **`api`:**
     - Build context: `./backend` (`Dockerfile`).
     - Internal port: `8080` (`expose: ["8080"]`, `ASPNETCORE_URLS=http://+:8080`). Not bound directly to host ports to avoid port collisions.
     - Environment:
       - `ASPNETCORE_ENVIRONMENT=Production`
       - `ConnectionStrings__DefaultConnection=Data Source=/app/data/scratchboard.db;Cache=Shared;Default Timeout=5;Pooling=True`
     - Persistent Volume: `scratchboard_v1_idesign_data:/app/data`.
     - Healthcheck: Install `curl` in `backend/Dockerfile` runtime stage (minimal `--no-install-recommends`) or provide a built-in `--healthcheck` probe; `test: ["CMD-SHELL", "curl -fsS http://127.0.0.1:8080/health || exit 1"]`, `interval: 10s`, `timeout: 5s`, `retries: 5`, `start_period: 15s`.
  2. **`frontend`:**
     - Build context: `./frontend` (`Dockerfile` — `node:22-alpine` build $\rightarrow$ `nginx:1.27-alpine`).
     - Host port mapping: `"8081:80"`.
     - Dependency: `depends_on: api: condition: service_healthy`.
     - Healthcheck: `test: ["CMD-SHELL", "wget -qO- http://127.0.0.1/health >/dev/null || exit 1"]`, `interval: 15s`, `timeout: 5s`, `retries: 3`, `start_period: 10s`.
- **Named Volume:** `volumes: scratchboard_v1_idesign_data:` (survives `docker compose down` and container rebuilds; wiped only on `down -v`).

### 5.2 Nginx Reverse Proxy (`versions/v1-idesign/frontend/nginx.conf`)
- Serves Angular static bundle from `/usr/share/nginx/html`.
- Proxies `/api/` (preserving `/api/` prefix) and `= /health` to `http://api:8080` with `proxy_http_version 1.1`, `Host`, `X-Real-IP`, `X-Forwarded-For`, and `X-Forwarded-Proto`.
- SPA history fallback: `location / { try_files $uri $uri/ /index.html; }`.
- Cache policy: `no-store` on `/index.html`, immutable long-cache on hashed `.js`/`.css` assets.

### 5.3 Local Development Ergonomics (Outside Docker)
- Angular dev server (`ng serve --proxy-config proxy.conf.json`) proxies `/api` and `/health` to local `ScratchBoard.Api` (`http://localhost:5080`) so frontend code exclusively calls relative `/api/...` routes (`ScratchItemsApiService` never hardcodes `localhost` or `api:8080`).
- `ScratchBoard.Api` configures CORS allowing `http://localhost:4200` **only** when `app.Environment.IsDevelopment()`.

---

## 6. Frontend Contract & Three-Tier Responsive Standards

Aligned directly with `S1-02` (`docs/mockups/v1-idesign/mockup.html`):
- **Typed Models (`core/models/scratch-item.models.ts`):** Mirrors `ScratchItemDto`, `ScratchItemListResponse`, `ScratchItemCountsDto`, `CreateScratchItemRequest`, `UpdateScratchItemRequest`, `UpdateScratchItemStatusRequest`, `ProblemDetails`, and enums 1:1.
- **API Client Services (`core/api/`):** Injectable Angular services using `HttpClient` calling relative `/api/items` and `/health`, passing `version` on edit/status/toggle updates, and mapping `400`/`404`/`409`/`500` `ProblemDetails` into user-recoverable UI states (including stale-version reload banner on `409`).
- **Three-Tier Responsive Architecture:**
  - **Closed / Cover Screen (`< 640px`):** Single-screen `100dvh` shell with segmented view switcher (`Board` \| `New / Filters`), bottom-sheet forms/editors, horizontally scrollable filter/category strips (`role="region" tabindex="0"`), zero horizontal page overflow.
  - **Unfolded Foldable (`640px - 1020px`):** `100dvh` 2-column side-by-side split (`1fr 1fr`) with `@media (horizontal-viewport-segments: 2)` hinge/crease spacing using `env(viewport-segment-width ...)` / `env(viewport-segment-left/right ...)`.
  - **Desktop (`>= 1021px`):** Multi-column workspace with persistent sidebar/composer + item list/detail inspector.
- **Component & Accessibility Standards:** `@container` queries on the 4-card KPI strip (`total`, `open`, `inProgress`, `done` + `highPriorityOpen` indicator), `viewport-fit=cover`, `env(safe-area-inset-*)`, `scroll-padding-bottom`, `@media (pointer: coarse)` 44px touch targets, WCAG AA contrast, and `@media (forced-colors: active)` support.

---

## 7. Edge Cases & Failure Modes

| Scenario | Handling |
| :--- | :--- |
| Concurrent `PUT`/`PATCH` with stale `version` | `Engines` / EF Core concurrency token rejects with `AppError.Conflict` $\rightarrow$ `409 Conflict` (`ProblemDetails`). Frontend offers "Reload latest" recovery. |
| Concurrent SQLite writes across HTTP requests | WAL mode + `busy_timeout = 5000` + scoped `DbContext` per request prevents `SQLITE_BUSY` errors. |
| Missing `/app/data` directory or non-root write failure | `IDatabaseBootstrap` creates parent folder; `Dockerfile` grants `$APP_UID` ownership of `/app/data`. |
| Whitespace-only `title` or > 10 tags | Rejected in `IScratchItemRulesEngine` (and ModelState/Fluent or explicit validation) with `400 ValidationProblemDetails`. |
| Duplicate tags differing only by case (`"API"`, `"api"`) | Normalized deterministically in `IScratchItemRulesEngine` keeping first casing (`["API"]`). |
| Invalid UUID in `/api/items/{id}` | ASP.NET route constraint `:guid` or explicit parse rejects cleanly (`404` or `400`, never `500`). |
| `DELETE` or `PATCH` on nonexistent item | Returns `404 Not Found` (`ProblemDetails`). |
| SQLite file unreachable/corrupt during `/health` | `GET /health` catches failure inside `ResourceAccess.CheckHealthAsync` and returns `503 Service Unavailable` with `database: "Unhealthy"`. |
| Docker Desktop daemon stopped during `CP2` | Prerequisite check documented under Verification Checkpoints; `CP0`/`CP1` run independently of Docker daemon. |

---

## 8. Exclusive File Ownership (`dev` Stage)

To allow `S1-03` (`backend-engineer`) and `S1-04` (`frontend-engineer`) to execute concurrently without merge conflicts:

- **`S1-03` (`backend-engineer`) Exclusive Scope:**
  - `versions/v1-idesign/backend/**`
  - `versions/v1-idesign/docker-compose.yml`
  - `versions/v1-idesign/README.md` (backend & Docker run instructions; coordinate or append frontend notes cleanly)
- **`S1-04` (`frontend-engineer`) Exclusive Scope:**
  - `versions/v1-idesign/frontend/**`
- **Read-Only Reference for Both:** `versions/v1-idesign/docs/spec.md` and `docs/mockups/v1-idesign/mockup.html`.

---

## 9. Verification & Test Matrix

### 9.1 Required Verification Checkpoints (Version-Scoped)
- **`CP0` (Backend Build & Test):**
  `dotnet test versions/v1-idesign/backend/ScratchBoard.sln --verbosity quiet`
- **`CP1` (Frontend Build & Test):**
  `npm --prefix versions/v1-idesign/frontend run build` *(plus `npm --prefix versions/v1-idesign/frontend test -- --watch=false --browsers=ChromeHeadless` or configured unit test runner)*
- **`CP2` (Docker Compose Stack Verification — requires running Docker daemon):**
  `docker compose -f versions/v1-idesign/docker-compose.yml config --quiet && docker compose -f versions/v1-idesign/docker-compose.yml build`

### 9.2 Automated Test Matrix

| Layer / Scope | Test Project / Suite | Required Assertions |
| :--- | :--- | :--- |
| **Architecture Conformance** | `ScratchBoard.UnitTests` | Reflection test verifies `ScratchBoard.Api` has **zero** references to `Engines`, `ResourceAccess`, `Resources`, or `Microsoft.EntityFrameworkCore`; `Engines` never references `Managers`/`Api`; `Utilities` references no domain/EF/ASP.NET assemblies. |
| **Utilities** | `ScratchBoard.UnitTests` | `Result<T>` success/error invariants, validation constants, `SystemClock` UTC behavior. |
| **Engines** | `ScratchBoard.UnitTests` | Title/description/category/tag limits (`1..120`, `2000`, `32`, `10 x 24`), tag trimming & case-insensitive dedup, `status` transition matrix (`open` $\leftrightarrow$ `in_progress` $\leftrightarrow$ `done`), `completedAt` set/cleared invariant, `toggle` logic, stale `version` conflict error, query normalization. |
| **Managers** | `ScratchBoard.UnitTests` | Orchestration unit tests with mocked `IScratchItemAccess` & `IScratchItemRulesEngine` verifying `NotFound`, `Validation`, `Conflict`, and `Health` delegation. |
| **ResourceAccess (SQLite)** | `ScratchBoard.IntegrationTests` | Real temp SQLite file tests verifying `PRAGMA journal_mode` == `wal`, `PRAGMA busy_timeout` == `5000`, EF migrations apply cleanly, ISO-8601 UTC chronological sorting, JSON `tags` round-trip, `counts` & `categories` aggregation, and `DbUpdateConcurrencyException` / version increment under concurrent updates. |
| **API End-to-End** | `ScratchBoard.IntegrationTests` | `WebApplicationFactory<Program>` with isolated temp SQLite file verifying full HTTP round-trips: `POST` (`201` + `Location`), `GET /api/items` (filters `status`, `priority`, `category`, `q`, `sort`, `counts`, `categories`), `GET /{id}` (`200`/`404`), `PUT` (`200`/`400`/`404`/`409`), `PATCH /toggle` (`200`/`404`/`409`), `PATCH /status` (`200`/`400`/`404`/`409`), `DELETE` (`204`/`404`), `ProblemDetails` RFC 7807 structure, and `GET /health` (`200`). |
| **Frontend (Angular)** | `frontend/src/**/*.spec.ts` | `ScratchItemsApiService` (`HttpTestingController`) tests for all endpoints & error shapes; component tests covering create/edit/toggle/status/delete flows, filter/search query updates, `409` conflict banner recovery, and empty/error states. |
| **Compose & Persistence Smoke** | QA / `CP2` Runtime Check | `docker compose -f versions/v1-idesign/docker-compose.yml up -d`, verify `api` & `frontend` become `healthy`, `GET http://localhost:8081/health` returns `200`, `POST http://localhost:8081/api/items` persists item, `docker compose restart api` retains item in `GET http://localhost:8081/api/items`, responsive layout verified across `<640px`, `640-1020px`, and `>=1021px`. |
