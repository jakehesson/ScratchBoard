# ScratchBoard (`v1-idesign`)

Self-contained ScratchBoard vertical slice implemented using a compiler-enforced **Pruned IDesign** layered backend (`.NET 9` + EF Core SQLite in WAL mode) and an Angular 19 three-tier responsive SPA served behind Nginx.

## Quick Start (Docker Compose)

Run from `versions/v1-idesign`:

```bash
cd versions/v1-idesign
docker compose up --build
```

- **App URL:** `http://localhost:8081`
- **Health Endpoint:** `http://localhost:8081/health`
- **SQLite Volume:** `scratchboard_v1_idesign_data` mounted at `/app/data` inside `api` (non-root `$APP_UID`, WAL mode + `busy_timeout = 5000`).

Stop without losing persisted items:

```bash
docker compose down
```

Reset persisted SQLite volume:

```bash
docker compose down -v
```

## Architecture Overview (Pruned IDesign Closed Layers)

All code lives inside `versions/v1-idesign/`:

```text
Clients / Api (ScratchBoard.Api)
   └──> Managers (ScratchBoard.Managers)
           ├──> Engines (ScratchBoard.Engines)
           └──> ResourceAccess (ScratchBoard.ResourceAccess)
                   └──> Resources (ScratchBoard.Resources)
All layers ──> Utilities (ScratchBoard.Utilities)
```

- `ScratchBoard.Utilities`: DTOs, enums + strict snake-case JSON converters, `IClock`, `Result<T>`, `AppError`, validation constraints (zero project/framework dependencies).
- `ScratchBoard.Resources`: `ScratchItemEntity` and `DatabaseOptions` / SQLite PRAGMA helpers.
- `ScratchBoard.ResourceAccess`: `internal` `ScratchBoardDbContext`, `SqlitePragmaInterceptor` (`WAL`, `busy_timeout = 5000`, `synchronous = NORMAL`, `foreign_keys = ON`), ISO-8601 UTC `ValueConverter`, EF Core migrations, `IScratchItemAccess`, and `IDatabaseBootstrap`.
- `ScratchBoard.Engines`: `IScratchItemRulesEngine` (validation, tag normalization/dedup, status & `completedAt` invariants, optimistic `version` concurrency checks, query normalization).
- `ScratchBoard.Managers`: `IScratchItemManager`, `IHealthManager`, `IDatabaseInitializer`, and `AddScratchBoardManagers(...)` DI composition root.
- `ScratchBoard.Api`: `ItemsController` (`/api/items`), `HealthController` (`/health`), RFC 7807 `ProblemDetails` mapping (`400`, `404`, `409`, `500`, `503`). Only references `Managers` and `Utilities`.

## Architecture & Documentation

- [Technical Specification & API Contract](docs/spec.md)
- [Architecture & Milestones](docs/architecture-and-milestones.md)
- [Architecture Decision Records (ADRs)](docs/adr/README.md)

## Local Development & Verification

### Backend (`.NET 9.0.304`)

```bash
# Run unit, architecture-conformance, and integration tests (CP0)
dotnet test versions/v1-idesign/backend/ScratchBoard.sln --verbosity quiet

# Run the API locally on http://localhost:5080 (Development CORS for http://localhost:4200)
dotnet run --project versions/v1-idesign/backend/src/ScratchBoard.Api
```

### Frontend (Angular 19 / Node 22)

```bash
# Build Angular SPA (CP1)
npm --prefix versions/v1-idesign/frontend run build

# Run Angular dev server proxying /api and /health to http://localhost:5080
npm --prefix versions/v1-idesign/frontend start
```

### Compose Validation (`CP2`)

```bash
docker compose -f versions/v1-idesign/docker-compose.yml config --quiet
docker compose -f versions/v1-idesign/docker-compose.yml build
```
