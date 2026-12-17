# ADR-0002: SQLite WAL Mode, UTC ISO-8601 Sorting & Optimistic Concurrency

- **Status:** `Accepted`
- **Date:** `2026-12-16`
- **Deciders:** `architect`, `backend-engineer`, `code-reviewer`, `qa-validator`
- **Rigor Tier:** `architectural`
- **Supersedes / Superseded by:** None

## Context

ScratchBoard `v1-idesign` uses file-backed SQLite via EF Core (`net9.0`) inside a Dockerized web API (`S1-01` spec, `S1-03` implementation). Default SQLite settings and naive EF Core mappings fail under real web workloads in four predictable ways:
1. Default `DELETE` journal mode and `busy_timeout = 0` throw `SQLITE_BUSY` under concurrent read/write HTTP requests.
2. EF Core SQLite cannot translate `DateTimeOffset` `ORDER BY` expressions natively without conversion.
3. EF Core 9 treats CLR `0` enum values (`ItemPriority.Low = 0`, `ItemStatus.Open = 0`) as unset sentinels when `.HasDefaultValue(...)` is configured, silently substituting defaults on `INSERT`.
4. Disconnected SPA updates across browser tabs or quick actions risk silent last-writer-wins overwrites without explicit version conflict detection (`409 Conflict`).

## Decision

1. **Scoped `DbContext` + Connection-Open WAL Pragmas:**
   - Register `ScratchBoardDbContext` (`internal`) with `ServiceLifetime.Scoped`.
   - Attach stateless `SqlitePragmaInterceptor` (`DbConnectionInterceptor`) to execute on every opened connection:
     - `PRAGMA journal_mode = WAL;`
     - `PRAGMA busy_timeout = 5000;`
     - `PRAGMA synchronous = NORMAL;`
     - `PRAGMA foreign_keys = ON;`
   - Run migrations and pragma verification explicitly once at startup via `IDatabaseBootstrap.InitializeAsync()` (`MigrateAsync()` + directory creation for file-backed DBs), never inside `DbContext` constructors or HTTP request paths.
2. **Fixed-Width UTC ISO-8601 Timestamp Converter:**
   - Store `created_at`, `updated_at`, and `completed_at` as UTC strings formatted `yyyy-MM-ddTHH:mm:ss.fffffffZ` via `UtcIso8601DateTimeOffsetConverter` and `NullableUtcIso8601DateTimeOffsetConverter`, enabling index-backed SQL `ORDER BY updated_at DESC` (`IX_scratch_items_updated_at`).
3. **EF Core 9 Enum Sentinel Guard + Derived `IsCompleted`:**
   - Persist `status` (`open|in_progress|done`) and `priority` (`low|medium|high`) as constrained `TEXT` columns (`CK_scratch_items_status`, `CK_scratch_items_priority`) with `.HasSentinel((ItemStatus)(-1))` and `.HasSentinel((ItemPriority)(-1))` so `Open = 0` and `Low = 0` persist faithfully.
   - Derive `isCompleted` solely in `ScratchItemDto` (`Status == ItemStatus.Done`) rather than storing a duplicate boolean column, eliminating status/completion drift.
4. **Two-Layer Optimistic Concurrency (`version`):**
   - `version` (`INTEGER >= 1`) starts at `1`, increments by `+1` on every mutation, and carries `.IsConcurrencyToken()`.
   - When a client supplies `version` (`PUT`, `PATCH /status`, `PATCH /toggle`), `ScratchItemRulesEngine` validates `request.Version == existing.Version` early; `ScratchItemAccess.UpdateAsync` also binds `OriginalValue = expectedVersion` on the `UPDATE ... WHERE id = @id AND version = @expectedVersion` statement and maps `DbUpdateConcurrencyException` to `AppError.Conflict()` (`409 Conflict` RFC 7807 `ProblemDetails`) when the row still exists (or `AppError.NotFound` if concurrently deleted).

## Layer & Volatility Impact

- **`Resources`:** `ScratchItemEntity`, `DatabaseOptions`, `SqlitePragmaSettings`.
- **`ResourceAccess`:** `ScratchBoardDbContext`, `ScratchItemEntityConfiguration`, `SqlitePragmaInterceptor`, `UtcIso8601DateTimeOffsetConverter`, `ScratchItemAccess`, `DatabaseBootstrap`, `20261216000000_InitialCreate`.
- **`Engines`:** `ScratchItemRulesEngine` (`ValidateAndApplyUpdate`, `TransitionStatus`, `ToggleCompletion`, `ResolveCompletedAt`).
- **`Api`:** `ApiProblemDetailsMapper` (`ErrorKind.Conflict` → `409 application/problem+json`).
- **Call-Rule Impact:** All persistence volatility remains strictly inside `ResourceAccess` and `Resources`; `Api` and `Managers` remain completely unaware of EF Core concurrency exceptions or SQLite pragmas.

## Consequences

### Positive
- **Zero `SQLITE_BUSY` on concurrent reads/writes:** Readers do not block writers under WAL mode, and concurrent writers wait up to 5 seconds cleanly.
- **Chronological SQL sorting & index use:** Fixed-width UTC ISO-8601 text guarantees lexicographical order matches chronological order across timezones.
- **Safe concurrent edits:** Racing updates never silently overwrite newer changes; clients receive deterministic `409 Conflict` payloads with `traceId`.

### Negative & Trade-Offs
- **Single-writer ceiling:** SQLite WAL still serializes concurrent write transactions inside one container; multi-replica horizontal scaling of `api` cannot share a single SQLite volume safely.
- **In-memory search & tag filtering (`QueryAsync`):** Category exact case-insensitive filtering and substring search across `title`/`description`/`category`/`tags` run after SQL status/priority filtering (`candidates` ordered by `updated_at DESC`), which trades pure SQL pushdown for exact tag-array matching without false matches on JSON brackets (`q=[` returns `0` items).
- **Migration trigger:** Exceeding single-node write throughput or needing multi-replica `api` pods requires swapping `ResourceAccess` to PostgreSQL behind `IScratchItemAccess`.

## Alternatives Considered

- **SQLite Default `DELETE` Journal Mode:** Rejected due to reader/writer lock contention and `SQLITE_BUSY` errors under parallel browser/test requests.
- **EF Core Default `DateTimeOffset` / `long` Ticks Storage:** Rejected because SQLite `DateTimeOffset` `ORDER BY` throws translation errors, while raw integer ticks degrade human inspectability in SQLite CLI/tooling.
- **Last-Writer-Wins (No `version` Column):** Rejected because concurrent UI quick-toggles and editor saves would silently clobber state.
- **Dedicated PostgreSQL Container:** Rejected for `v1-idesign` to keep the baseline zero-config, single-volume, and resource-light; easily swapped later behind `IScratchItemAccess`.

## Verification Evidence

- `ResourceAccessSqliteTests.cs`: Verified `PRAGMA journal_mode == wal`, `PRAGMA busy_timeout == 5000`, `PRAGMA foreign_keys == 1`, zero pending model changes, UTC ISO-8601 `updated_at DESC` sorting, `tags_json` round-trip, and stale-version `ErrorKind.Conflict`.
- `ItemsApiIntegrationTests.cs`: Verified HTTP `PUT`/`PATCH` `409 Conflict` RFC 7807 payloads, tag-only search without `[` false positives, and persistence across `WebApplicationFactory` host restarts; Sprint S2 (`S2-03`) added `ConcurrentHttpRequests_HandleParallelWritesAndDeterministicVersionRaces` (`10x POST` + `8x PUT` version-1 race yielding `1x 200 OK` + `7x 409 Conflict`), `ToggleEndpoint_UsesMvcJsonOptions_RejectsStringVersionWith400_AndAllowsEmptyOrNumericBody`, and `ProductionUnhandledException_ReturnsSanitized500ProblemDetails_WithTraceId`.
- `TR-002` (`CP2`): Verified persistence across `docker compose restart api` on named volume `scratchboard_v1_idesign_data`.
