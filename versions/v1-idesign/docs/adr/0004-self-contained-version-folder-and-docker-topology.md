# ADR-0004: Self-Contained Version Folder, Nginx Proxy & Docker Topology

- **Status:** `Accepted`
- **Date:** `2026-12-16`
- **Deciders:** `architect`, `backend-engineer`, `frontend-engineer`, `team-setup`
- **Rigor Tier:** `architectural`
- **Supersedes / Superseded by:** None

## Context

ScratchBoard is a multi-architecture comparison workspace where `versions/v1-idesign/` must coexist cleanly alongside future architectural variants (`versions/v2-*`, `versions/v3-*`) on the same developer workstation. Key operational constraints:
1. **Strict self-containment:** Every application source file, SDK pin, NuGet/npm config, Dockerfile, Nginx configuration, and Compose stack for `v1-idesign` must live inside `versions/v1-idesign/`, with zero cross-version shared configs or corporate feed pollution.
2. **Same-origin browser routing without hardcoded container URLs:** The Angular SPA must call relative `/api/...` and `/health` both during local `ng serve` and inside Docker Compose on host port `8081`.
3. **Non-root container security & SQLite durability:** Containerized `.NET 9` API processes run as non-root `$APP_UID` (`1654`) yet must create and maintain `scratchboard.db`, `-wal`, and `-shm` files on a named Docker volume.

## Decision

1. **Self-Contained Tooling & Isolation (`versions/v1-idesign/`):**
   - Pin `.NET 9.0.304` in `versions/v1-idesign/backend/global.json` and isolate package restore in `versions/v1-idesign/backend/NuGet.Config` (`<clear />` + `https://api.nuget.org/v3/index.json`) so ambient corporate NuGet sources cannot break Docker or standalone builds with `401` errors.
   - Keep `frontend/package.json`, `package-lock.json`, `angular.json`, `proxy.conf.json`, `nginx.conf`, and `docker-compose.yml` (`name: scratchboard-v1-idesign`) strictly inside `versions/v1-idesign/`.
2. **Two-Service Docker Compose Topology (`8081:80`):**
   - **`api` (`backend/Dockerfile`):** Multi-stage build (`dotnet/sdk:9.0` → `dotnet/aspnet:9.0`). Runtime stage installs `curl`, creates `/app/data`, assigns ownership to `$APP_UID`, switches to `USER $APP_UID`, exposes `8080` internally (`expose: ["8080"]`, never published directly on host), mounts named volume `scratchboard_v1_idesign_data:/app/data`, and configures `curl -fsS http://127.0.0.1:8080/health` healthcheck (`start_period: 15s`).
   - **`frontend` (`frontend/Dockerfile`):** Multi-stage build (`node:22-alpine` → `nginx:1.27-alpine`). Publishes `"8081:80"`, waits on `api: condition: service_healthy`, and runs `wget -qO- http://127.0.0.1/health` healthcheck.
3. **Same-Origin Reverse Proxy (`frontend/nginx.conf` & `proxy.conf.json`):**
   - Nginx serves `/usr/share/nginx/html`, proxies `location ^~ /api/` to `http://api:8080` **without a trailing slash** on `proxy_pass` (preserving `/api/...`), proxies `= /health` to `http://api:8080/health`, applies `no-store` to `/index.html`, caches hashed `.js`/`.css` assets immutably for 1 year, and falls back to `/index.html` (`location / { try_files $uri $uri/ /index.html; }`) for SPA routes.
   - Local development outside Docker uses `proxy.conf.json` (`/api` and `/health` → `http://localhost:5080`) paired with `IsDevelopment()`-only CORS (`http://localhost:4200`) in `ScratchBoard.Api/Program.cs`.

## Layer & Volatility Impact

- **Layers:** Infrastructure & `Clients` transport edge (`backend/Dockerfile`, `frontend/Dockerfile`, `frontend/nginx.conf`, `frontend/proxy.conf.json`, `docker-compose.yml`, `ScratchBoard.Api/Program.cs`).
- **Call-Rule Impact:** Preserves identical client-to-API REST boundary across local dev and Docker while preventing direct host exposure of Kestrel or container-hostname leaks in frontend code.

## Consequences

### Positive
- **Zero-conflict parallel version evaluation:** `v1-idesign` builds, restores, and runs cleanly on port `8081` with isolated Compose project name (`scratchboard-v1-idesign`) and named volume (`scratchboard_v1_idesign_data`).
- **Zero CORS in production:** Nginx terminates HTTP on `:8081` and proxies `/api/` and `/health` internally to `api:8080`.
- **Resilient container startup & security:** Non-root `$APP_UID` safely owns `/app/data` for SQLite WAL files, and `frontend` stays unhealthy/blocked until `api` passes SQLite `SELECT 1;` via `/health`.

### Negative & Trade-Offs
- **Version-local duplication:** Future `v2-*` / `v3-*` versions repeat boilerplate (`NuGet.Config`, Dockerfiles, `nginx.conf`) by design in exchange for complete decoupling.
- **Nginx location precedence caveat (resolved in Sprint S2 `S2-04`):** Using prefix `location /api/` instead of `location ^~ /api/` allows regex static rules (`location ~* \.(?:js|css|...)$`) to preempt `/api/` if a request URL ever ends in a matching extension; `S2-04` updated `nginx.conf` to `location ^~ /api/`.

## Alternatives Considered

- **Shared Root `Directory.Build.props` / Root Compose File:** Rejected because coupling versions at the root makes side-by-side experimentation and independent deletion/archival brittle.
- **Exposing `.NET` API Directly on Host Port + Browser CORS:** Rejected because CORS configuration diverges between environments and exposes the API surface directly.
- **Running `api` Container as `root`:** Rejected on security grounds; explicitly provisioning `/app/data` ownership for `$APP_UID` avoids volume permission errors cleanly.

## Verification Evidence

- `S1-05` Code Review: Verified self-containment (zero root or cross-version edits), `NuGet.Config` `<clear />`, `$APP_UID` ownership, Angular output path (`/app/dist/scratchboard-frontend/browser`), and Nginx path preservation.
- `TR-002` (`CP2`): `docker compose -f versions/v1-idesign/docker-compose.yml config --quiet && docker compose -f versions/v1-idesign/docker-compose.yml build` succeeded (`0` errors); `up -d` reached `healthy` on both containers; verified `GET http://localhost:8081/`, `GET /health` (`200`), `POST` → `PATCH /toggle` → `docker compose restart api` → `GET` retention (`version=2, status=done`).
