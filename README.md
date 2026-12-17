# ScratchBoard — Architecture Comparison Monorepo

ScratchBoard is a multi-version full-stack architecture comparison experiment. Each version implements the same core ScratchBoard application (Angular SPA + .NET Web API + SQLite + Nginx/Docker Compose) inside a strictly self-contained directory so different architectural styles can be built, tested, audited, and run side-by-side on independent host ports.

## Version Matrix

| Version | Architectural Style | Host Port | Status | Key Docs & Artifacts |
| :--- | :--- | :--- | :--- | :--- |
| `v1-idesign` | Pruned IDesign Closed-Layer (`Api -> Managers -> Engines -> ResourceAccess -> Resources` + `Utilities`) | `8081` | Delivered & QA-Verified | [README](versions/v1-idesign/README.md) · [Spec](versions/v1-idesign/docs/spec.md) · [Architecture & Milestones](versions/v1-idesign/docs/architecture-and-milestones.md) · [ADRs](versions/v1-idesign/docs/adr/) · [UX Mockup](docs/mockups/v1-idesign/mockup.html) |
| `v2-clean-hexagonal` | Clean / Hexagonal Architecture (Ports & Adapters) | `8082` | Planned | `versions/v2-clean-hexagonal/` *(future slot)* |
| `v3-vertical-slice` | Vertical Slice Architecture (Feature-Oriented Slices) | `8083` | Planned | `versions/v3-vertical-slice/` *(future slot)* |

## Quick Start (`v1-idesign`)

Run the containerized full stack (`Nginx` + `Angular 19` + `.NET 9` + `SQLite` in WAL mode):

```bash
cd versions/v1-idesign
docker compose up --build
```

- **App URL:** `http://localhost:8081`
- **Health Endpoint:** `http://localhost:8081/health`
- **Stop Stack (keep SQLite data):** `docker compose down`
- **Reset SQLite Volume:** `docker compose down -v`

For local backend/frontend dev workflows without Docker, see [versions/v1-idesign/README.md](versions/v1-idesign/README.md).

## Verification Checkpoints (`v1-idesign`)

Run each verification checkpoint independently from the repository root:

- **CP0 — Backend Build & Test (.NET + SQLite):**
  ```bash
  dotnet test versions/v1-idesign/backend/ScratchBoard.sln --verbosity quiet
  ```
- **CP1 — Frontend Build & Unit Tests (Angular):**
  ```bash
  npm --prefix versions/v1-idesign/frontend run build
  npm --prefix versions/v1-idesign/frontend test
  ```
- **CP2 — Docker Compose Stack Verification:**
  ```bash
  docker compose -f versions/v1-idesign/docker-compose.yml config --quiet && docker compose -f versions/v1-idesign/docker-compose.yml build
  ```

## Self-Containment Rules for New Versions

To keep architecture comparisons fair, reproducible, and non-interfering:

1. **Isolated Root per Version:** Every version MUST live completely inside `versions/<version-slug>/` with its own backend solution, frontend `package.json`, tests, `Dockerfile`s, `docker-compose.yml`, docs, and `README.md`.
2. **Zero Shared App Tooling:** Never share root `package.json`, `.sln`, `global.json`, `NuGet.Config`, or cross-version code/dependencies across `versions/*`.
3. **Independent Runtime Topology:** Each version MUST use a distinct Compose `name` (e.g., `scratchboard-v1-idesign`), a dedicated named Docker volume for SQLite, and a unique host port (`8081`, `8082`, `8083`, ...).
4. **Repository Root Scope:** Only root `.gitignore`, root `README.md`, and Agent Studio orchestration & sync-generated IDE adapter files (`.agent-team/`, `pipeline/`, `docs/mockups/<version-slug>/`, `.claude/`, `.github/`, `CLAUDE.md`, `.mcp.json`) belong at the repository root.
