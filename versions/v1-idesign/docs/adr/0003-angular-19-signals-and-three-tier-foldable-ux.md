# ADR-0003: Angular 19 Standalone Signals & Three-Tier Foldable UX

- **Status:** `Accepted`
- **Date:** `2026-12-16`
- **Deciders:** `architect`, `ux-designer`, `frontend-engineer`, `human-user`
- **Rigor Tier:** `architectural`
- **Supersedes / Superseded by:** None

## Context

ScratchBoard `v1-idesign` requires a single-page application that works cleanly across desktop studios, compact phones, and foldable devices—specifically **Galaxy Z Fold 7** closed (`< 640px`) and unfolded (`640px–1020px`, dual-segment hardware crease)—while meeting WCAG AA contrast, `@media (forced-colors: active)`, coarse touch ergonomics (`44px`), and strict CSP/network isolation (no external font CDNs or hardcoded backend URLs). The visual design and interaction contract (`docs/mockups/v1-idesign/mockup.html`) received explicit human approval in `S1-02`.

## Decision

1. **Angular 19 Standalone + Signal Store (`OnPush`):**
   - Use standalone Angular 19 components with `ChangeDetectionStrategy.OnPush` across `BoardPageComponent`, `BoardHeaderComponent`, `FilterSidebarComponent`, `KpiStripComponent`, `ItemFeedComponent`, `ItemEditorComponent`, `DeleteDialogComponent`, and `FilterSheetComponent`.
   - Centralize board state, derived selectors (`computed`), and async API orchestration in feature-scoped `BoardStateService` (`providers: [BoardStateService]` on `BoardPageComponent`), paired with root-scoped `AnnouncerService` (loading `role="status"`, `aria-live="polite"`, `aria-live="assertive"`, and toast queue).
2. **Relative-Only Typed HTTP Clients & RFC 7807 Mapping:**
   - `ScratchItemsApiService` (`/api/items`) and `HealthApiService` (`/health`) strictly use relative URLs—never hardcoding `localhost:5080` or `api:8080`.
   - `parseApiError()` in `scratch-item.models.ts` translates `400 ValidationProblemDetails` (`fieldErrors`), `404`, `409 Conflict`, and `503`/network errors into typed `ApiError` flags for actionable recovery banners (`Reload Latest` / `Retry Sync`).
3. **Three-Tier Responsive Architecture + Foldable Hinge Support:**
   - **Viewport & Safe Areas:** `<meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">`, `100dvh` app shell, `env(safe-area-inset-*)` padding, and `scroll-padding-bottom`.
   - **Tier 1 — Closed / Compact (`< 640px`):** Single-screen shell with bottom view switcher (`Board` / `Editor` using `aria-current="page"`, avoiding `role="tabpanel"` so hidden-panel ARIA expectations are not violated), horizontal chip strip, and native `<dialog class="bottom-sheet">` `FilterSheetComponent`.
   - **Tier 2 — Unfolded / Z Fold 7 Open (`640px–1020px`):** Simultaneous 2-column `1fr | hinge | 1fr` layout plus `@media (horizontal-viewport-segments: 2)` using `env(viewport-segment-width 0 0 / 1 0)` and `calc(env(viewport-segment-left 1 0) - env(viewport-segment-right 0 0))` to align the center divider with the physical hinge.
   - **Tier 3 — Desktop (`>= 1021px`):** 3-column studio (`248px` sidebar + feed + pointer/keyboard `role="separator"` resizer + `320px..580px` editor) plus keyboard shortcuts (`N`, `/`, `ArrowUp`, `ArrowDown`) suppressed on `<= 1020px` and when inputs/dialogs are active.
4. **Container Queries, Accessible Semantics & Self-Contained Styling:**
   - `@container kpi-strip (inline-size < 460px)` collapses the 4-card KPI strip to `2x2`; `@container editor (inline-size < 340px)` stacks Priority/Category vertically.
   - `@media (pointer: coarse)` elevates `--target-size` to `44px` and expands `.toggle-check` hit target via `::after { inset: -8px }` without overlapping `.item-select-btn`.
   - Native `<dialog>` (`showModal()`) for `DeleteDialogComponent` (`autofocus` on safe `Cancel`) and `FilterSheetComponent`; post-interaction field validation (`:user-invalid`, `aria-invalid`, `aria-describedby`); progressive disclosure (`Guide Notes` + `?` toggletips); Studio Paper Light, Deep Slate Dark, `@media (prefers-reduced-motion)`, and `@media (forced-colors: active)` tokens; pure system font stack + inline SVGs.

## Layer & Volatility Impact

- **Layer:** `Clients` (`versions/v1-idesign/frontend/src/app/**`, `styles.scss`, `index.html`).
- **Call-Rule Impact:** Components and `BoardStateService` communicate exclusively with `ScratchBoard.Api` via `/api/items` and `/health` JSON contracts defined in `ScratchBoard.Utilities`. Zero client awareness of SQLite, EF Core, or backend layers.

## Consequences

### Positive
- **Zero layout collapse across form factors:** Simultaneous feed + editor on unfolded foldables, zero horizontal page overflow on `360px–412px` cover screens, and resizable studio ergonomics on desktop.
- **High accessibility & zero external asset runtime risk:** WCAG AA contrast, screen-reader live announcements, keyboard/pointer resizer parity, forced-colors support, and zero Google Fonts/CDN network dependencies.
- **Lean production bundle:** Verified `357.55 kB` initial bundle in `TR-002` (`359.60 kB` / `94.24 kB` transfer after Sprint S2 `S2-04` updates).

### Negative & Trade-Offs
- **Custom CSS complexity (`styles.scss`):** Hand-crafted CSS tokens, `@container` rules, and forced-colors overrides (`1,856` lines) require disciplined maintenance compared to an off-the-shelf component framework.
- **Signal synchronization edge cases (resolved in Sprint S2 `S2-04`):** `S1-05` code review identified P2 refinements resolved in `S2-04`: `BoardStateService` (`loadSeq` out-of-order guard, `ngOnDestroy` `searchDebounce` cleanup, guarded reload toast, `editorSyncRevision`), `ItemEditorComponent` (`syncRevision`, `pendingStatusTarget`, and `lastServerStatus` rolling back `draftStatus` on failed `PATCH /status` while preserving unsaved non-status draft edits), `styles.scss` (`44px` coarse tap targets on `.btn-compact`/`.search-clear`/`.tag-remove-btn`/`.toast-close` and `320px` desktop inspector min-width), and `BoardPageComponent` (`isDesktopTier` excluding `.pane-resizer` from tab order and the a11y tree in Tier 1/2).

## Alternatives Considered

- **NgRx Global Store:** Rejected as disproportionate ceremony for a single-workspace board where Angular Signals + `computed` provide fine-grained reactivity natively.
- **Angular Material / PrimeNG + Web Fonts:** Rejected to preserve full control over `@media (horizontal-viewport-segments: 2)`, forced-colors rules, `44px` coarse targets, and zero external requests.
- **`role="tablist"` / `role="tabpanel"` for Mobile Switcher:** Rejected because `Board` and `Editor` act as single-screen views (`aria-current="page"` avoids ARIA tabpanel state mismatches across media queries).

## Verification Evidence

- `S1-02`: Approved interactive mockup at `docs/mockups/v1-idesign/mockup.html` via `ask_human`.
- `TR-002` (`CP1`): `npm --prefix versions/v1-idesign/frontend run build` (`357.55 kB`, 0 errors) + `npm test` (`16/16` Karma `ChromeHeadlessCI` specs passed).
- `S2-04` (`CP1` Update) & `TR-003` (`S2-06`): `npm --prefix versions/v1-idesign/frontend run build` (`359.60 kB` / `94.24 kB` transfer, `0` errors) + `npm test` (**22/22** Karma `ChromeHeadlessCI` specs passed, adding 6 tests for starter seeding, `FilterSheetComponent`, `503` recovery/toast suppression, `PATCH /status` rollback & `syncRevision` dirty-draft preservation, stale `loadSeq` guard, and Tier 2/desktop `.pane-resizer` `tabindex`/`aria-hidden`).
- `S1-05` Code Review: Verified full-stack DTO alignment, `forced-colors` rules, and identified the Sprint S2 `S2-04` P2 polish items.
