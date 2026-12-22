# Mac Upstream Sync Tracker

- **Read-only upstream reference:** https://github.com/maddal17/topograph
  - Never modify, commit, or push to `maddal17/topograph` from Windows.
  - All Windows work lives exclusively in `maddal17/topograph-win`.
- **Current synced Windows baseline:** `45676bc` (full feature parity with macOS `main`).
- **Last upstream check:** 2026-12-23 (`HEAD` at `45676bc`).

## Phase 0 — Hardening & Rigorous Testing Harness (DONE)

- [x] Fix first-call nonce race (`_hasInitializedNonces`) in all 6 WebView2 controls
- [x] Harden cross-thread `Dispatcher` marshaling & shutdown safety (`RunOnUi`, deferred `Close()`)
- [x] Add live WPF + WebView2 `--self-test-ui` harness (12 functional areas, live log, isolated temp workspace)
- [x] Expand `Topograph.Core.Tests` with `TopographCliAndEdgeCaseTests.cs` (**19/19 passed**)
- [x] Real bugs caught & fixed:
  - `CompareSnapshotWindow.xaml.cs`: guard `Clipboard.ContainsText()`/`GetText()` against `COMException` (`CLIPBRD_E_CANT_OPEN`)
  - `MainWindow.xaml.cs`: defer follow-up `Close()` via `Dispatcher.BeginInvoke` inside `OnClosing`
  - `PlantUmlRenderService.cs`: make `DisposeAsync()`/`ShutdownAsync()` idempotent (`Interlocked`)
  - `resources/swagger/swagger.html`: strip version/OAS badges from YAML title & read `activeUI.specSelectors.specJson().toJS()` for YAML endpoint count
- [x] Verified: **19/19 xUnit**, Release build **0 errors**, CLI smoke checks **exit 0**, `--self-test-ui` **13/13 passed** in 27.4s (0 unhandled exceptions, 0 leftover `java.exe`)

## Pending Mac Commits (`035b639..45676bc`)

- [x] `1486a49` (2026-12-20) — Add SQL DDL / DBML Visual Schema Designer and Whiteboard Format Inspector updates *(Iteration 1: 20/20 xUnit, 14/14 `--self-test-ui`, CLI validated)*
- [x] `d775b45` (2026-12-23) — Add PG Docker Workbench, EF Core migrations extractor, JSON/HTTP viewer, and streamlined Start screen *(Iteration 2: 22/22 xUnit, 15/15 `--self-test-ui`, CLI `validate` JSON/HTTP & `extract-ddl` validated, graceful Docker-absent handling)*
- [x] `0c99006` (2026-12-23) — Phase 1: Editor find/replace, workspace search, embedded PlantUML in Markdown, unified menus, and PicoWeb lifecycle *(Iteration 3: 25/25 xUnit, 16/16 `--self-test-ui`, CLI `validate` embed.md, live PicoWeb sync shutdown verified)*
- [x] `fc66587` (2026-12-23) — Phase 2: Multi-window sessions, recent workspaces, in-app Manual, and keyboard shortcuts cheat sheet *(Iteration 4: 27/27 xUnit, 17/17 `--self-test-ui`, CLI `validate 02-plantuml.md`, 10 manual files bundled)*
- [x] `75188a5` (2026-12-23) — Phase 3: Extended structured compare (SQL/DBML, OpenAPI, JSON/YAML) and live PG schema diff *(Iteration 5: 29/29 xUnit, 18/18 `--self-test-ui`, CLI `validate` SQL/JSON)*
- [x] `8ab7a13` (2026-12-23) — Add Markdown editor formatting toolbar, Edit submenu, and formatter engine *(Iteration 6: 31/31 xUnit, 19/19 `--self-test-ui`)*
- [x] `c4307e0` (2026-12-23) — Phase 4: Command Palette, Workspace Design-Code Linting, CLI directory validation, and Manual sync *(Iteration 6: 31/31 xUnit, 19/19 `--self-test-ui`, CLI `validate <dir>` exit 0/2)*
- [x] `954420a` (2026-12-23) — Iteration 1: Fix Compare Snapshot sheet, shortcut conflicts, native Cmd+W tab close, CRLF formatter bug, and edge cases *(Iteration 7: format-aware `CompareSnapshotWindow`, `Ctrl+W`/`Ctrl+Shift+W`, `Ctrl+Alt+Shift+D`, CRLF fix)*
- [x] `41c65da` (2026-12-23) — Iteration 2: Smart editor ergonomics, Markdown Outline inspector, and Markdown PDF/HTML export *(Iteration 7: `EditorTextUtilities`, `MarkdownOutlineInspectorControl`, WebView2 PDF/HTML export)*
- [x] `4a69ed7` (2026-12-23) — Iteration 3: Code hygiene — zero warnings, static regex hoisting, dead code removal, modularization *(Iteration 7: 0 C# compiler warnings, `[GeneratedRegex]`)*
- [x] `1f86783` (2026-12-23) — Iteration 4: Defer editor triggers cleanly, expand GUI self-test, final manual and shortcuts sync *(Iteration 7: deferred trigger dispatch, final manual sync, 20/20 `--self-test-ui`)*
- [x] `45676bc` (2026-12-23) — Remove Windows codebase (moved to topograph-win) and update repo for macOS-exclusive Topograph *(informational — Windows already standalone at `topograph-win`)*
