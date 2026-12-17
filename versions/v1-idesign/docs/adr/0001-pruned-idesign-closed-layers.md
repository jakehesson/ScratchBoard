# ADR-0001: Pruned IDesign Volatility-Based Closed Layers

- **Status:** `Accepted`
- **Date:** `2026-12-16`
- **Deciders:** `architect`, `backend-engineer`, `code-reviewer`
- **Rigor Tier:** `architectural`
- **Supersedes / Superseded by:** None

## Context

ScratchBoard `v1-idesign` serves as the baseline architectural variant in a multi-version architecture comparison experiment (`versions/v1-idesign/` vs. future `v2-*` / `v3-*` variants). Even for a compact note/task tracker, coupling HTTP controllers directly to `DbContext` or blending validation rules into data-access code obscures where business invariants live and makes architectural drift difficult to prevent.

Key forces and constraints:
1. Enforce the repository's `idesign` profile (`volatility-based`, `closedLayers=true`, `callChainValidation=true`) from `S1-01` (`versions/v1-idesign/docs/spec.md`) and `.agents/plugins/scratchboard-team/skills/architecture-review/SKILL.md`.
2. Prevent `ScratchBoard.Api` controllers from directly importing or injecting EF Core or `ResourceAccess` types.
3. Explicitly enforce `idesign-tests-mandatory` (`P0`): all layers require automated unit/integration tests, rejecting Juval Löwy's guidance against unit testing.
4. Avoid over-engineering or "analysis paralysis" on a single-entity vertical slice (`idesign-volatility-no-paralysis`).

## Decision

Structure `versions/v1-idesign/backend/ScratchBoard.sln` around six compiler-enforced .NET 9 class-library/API assemblies following the **Pruned IDesign** closed-layer hierarchy:

1. **`ScratchBoard.Utilities`** (`Utilities`) — zero internal or framework dependencies; holds DTOs (`ScratchItemDto`, `ScratchItemListResponse`, `HealthStatusDto`), enums + strict snake-case JSON converters (`ItemStatus`, `ItemPriority`, `ItemSort`, `ScratchItemEnumCodec`), `IClock` / `SystemClock`, `Result<T>`, `AppError`, and validation constants (`ScratchItemConstraints`).
2. **`ScratchBoard.Resources`** (`Resources`) — references only `Utilities`; holds `ScratchItemEntity`, `DatabaseOptions`, and `SqlitePragmaSettings`.
3. **`ScratchBoard.ResourceAccess`** (`ResourceAccess`) — references `Resources` and `Utilities`; hides `ScratchBoardDbContext` (`internal`), `ScratchItemEntityConfiguration`, `SqlitePragmaInterceptor`, and `UtcIso8601DateTimeOffsetConverter`, exposing only `IScratchItemAccess`, `IDatabaseBootstrap`, and `AddScratchBoardResourceAccess(IConfiguration)`.
4. **`ScratchBoard.Engines`** (`Engines`) — references `ResourceAccess` and `Utilities` (actually consumes only `Utilities` abstractions today while keeping the closed-layer edge available); encapsulates volatile domain rules inside `internal ScratchItemRulesEngine` behind `IScratchItemRulesEngine` and `AddScratchBoardEngines()`.
5. **`ScratchBoard.Managers`** (`Managers`) — references `Engines`, `ResourceAccess`, and `Utilities`; orchestrates use cases via `IScratchItemManager`, `IHealthManager`, and `IDatabaseInitializer`, and exposes the single composition root `AddScratchBoardManagers(IConfiguration)` + `InitializeScratchBoardDatabaseAsync()`.
6. **`ScratchBoard.Api`** (`Clients / Api`) — references **only** `Managers` and `Utilities`; hosts `ItemsController`, `HealthController`, `ApiProblemDetailsMapper`, and `GlobalExceptionHandler`.

To back up project references at runtime, `ScratchBoard.UnitTests/ArchitectureTests.cs` runs automated reflection assertions verifying assembly reference boundaries, controller constructor parameters, and `internal` visibility of `ScratchBoardDbContext`.

## Layer & Volatility Impact

| Volatility Axis | Owning Layer | Encapsulated Artifacts |
| :--- | :--- | :--- |
| HTTP transport, routing, JSON & ProblemDetails | `Clients / Api` | `ItemsController`, `HealthController`, `ApiProblemDetailsMapper`, `GlobalExceptionHandler` |
| Use-case orchestration & startup sequencing | `Managers` | `ScratchItemManager`, `HealthManager`, `DatabaseInitializer` |
| Validation, tag normalization, status & version rules | `Engines` | `ScratchItemRulesEngine` |
| EF Core mapping, SQLite pragmas & queries | `ResourceAccess` | `ScratchItemAccess`, `DatabaseBootstrap`, `ScratchBoardDbContext` (`internal`) |
| Physical table entity & DB options | `Resources` | `ScratchItemEntity`, `DatabaseOptions`, `SqlitePragmaSettings` |
| Shared contracts, clock, typed errors & constraints | `Utilities` | `ScratchItemDto`, `Result<T>`, `AppError`, `IClock`, `ScratchItemConstraints` |

**Call-Rule Edges:**
- **Allowed:** `Clients/Api -> Managers`, `Managers -> Engines`, `Managers -> ResourceAccess`, `Engines -> ResourceAccess`, `ResourceAccess -> Resources`, `* -> Utilities`.
- **Events / Async Only:** `Managers -> Clients/Api` (events only), `Engines -> Managers` (events only), `Managers -> Managers` (async only).
- **Forbidden:** `Clients/Api -> Engines | ResourceAccess | Resources | DbContext`, `Engines -> Managers | Clients/Api | Engines | Resources`, `ResourceAccess -> Engines | Managers | Clients/Api`, `Utilities -> *`.

## Consequences

### Positive
- **Compiler-enforced boundaries:** Attempting to inject `ScratchBoardDbContext` or `IScratchItemAccess` in `ItemsController` fails compilation immediately, not merely in code review.
- **Deterministic domain testing:** `ScratchItemRulesEngine` depends solely on `IClock` (stubbed in unit tests), isolating validation, tag deduplication, and `completedAt` rules from HTTP and SQLite.
- **Clean benchmark baseline:** Establishes an unambiguous closed-layer reference for comparing future `v2-*` (Clean/Hexagonal) and `v3-*` (Vertical Slice) implementations.

### Negative & Trade-Offs
- **Assembly & mapping overhead:** Maintaining 6 `.csproj` files plus `ScratchItemEntity` ↔ `ScratchItemDto` translation adds boilerplate compared to a single-project Minimal API for a one-entity domain.
- **Read/write round-trip indirection:** Managers fetch the item via `IScratchItemAccess.GetByIdAsync`, apply rules in `IScratchItemRulesEngine`, and persist via `IScratchItemAccess.UpdateAsync`, relying on optimistic `version` checks rather than holding a single tracked EF entity across layers.

### Enforcement & Rollback
- Enforced continuously in CI/QA via `ArchitectureTests.cs` (`6` reflection facts in `ScratchBoard.UnitTests`).
- Reversing or merging layers later is straightforward because public interfaces (`IScratchItemManager`, `IScratchItemAccess`, `IScratchItemRulesEngine`) already separate caller contracts from implementations.

## Alternatives Considered

- **Single-Assembly Vertical Slices / Minimal API:** Rejected for `v1-idesign` because this variant specifically evaluates IDesign closed-layer volatility decomposition (reserved for future `v3-*`).
- **Clean / Hexagonal Architecture (Entities at Center, Port/Adapter Interfaces):** Deferred to future `v2-*` comparison variant; IDesign isolates volatility horizontally into `Managers`/`Engines`/`ResourceAccess` rather than inward-pointing domain entities.
- **Loose Single-Project Folder Convention:** Rejected because namespaces alone do not prevent controllers from referencing `DbContext`.

## Verification Evidence

- `S1-05` Code Review (`v1-idesign-code-review`): Verified `.csproj` graph, `internal` encapsulation, and zero EF Core references in `ScratchBoard.Api`.
- `TR-002` (`CP0`): `dotnet test versions/v1-idesign/backend/ScratchBoard.sln --verbosity quiet` passed `32/32` (`25` unit tests including all `6` `ArchitectureTests` + `7` integration tests).
- `S2-03` (`CP0` Update): Backend P2 suite reached `35/35` passing tests (`25` unit tests + `10` integration tests, `0` warnings) while maintaining all `6` `ArchitectureTests` boundaries.
