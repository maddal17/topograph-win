# Topograph for Windows

Native **Windows** systems & process drafting studio for **PlantUML**, **BPMN 2.0**, **Mermaid 11**, **draw.io Whiteboard**, **SQL DDL / DBML**, **Markdown** (with embedded live PlantUML & Mermaid + YAML frontmatter bar + PDF/HTML export), **Swagger / OpenAPI**, and **JSON / YAML / HTTP** — featuring real-time vector preview, local PostgreSQL Docker workbench, EF Core migration extraction, interactive BPMN token simulation, extended structured compare + report export, Workspace Impact Map, OpenAPI→PlantUML generator, Pinned files & sandbox promotion, exact Git provenance, Command Palette, local stdio **MCP server**, and a headless CLI (`topograph.exe`).

> Looking for macOS? See [Topograph for macOS](https://github.com/maddal17/topograph).

## Features

- **PlantUML** (`.puml`, `.plantuml`, `.iuml`, `.wsd`, `.pu`): Real-time local PicoWeb SVG rendering with safe orphaned-JVM cleanup, **PlantUML quick-insert toolbar** (Actor, Flow, Note, C4, Smetana, **Apply Design Code**, **Copy Standalone**), syntax highlighting, autocomplete (`Ctrl+Space`), right-click **Go to Code**, external SVG link handling, and bidirectional Visual Parameters Inspector.
- **Mermaid 11 (Offline)** (`.mmd`, `.mermaid`): Fully offline bundled Mermaid 11 WebView2 renderer with Light / Grid / Dark backdrops, zoom/fit, SVG/PNG/JPEG export, syntax validation, highlighting, and structural diffing.
- **BPMN 2.0** (`.bpmn`, `.bpmn2`): Two-way XML & visual canvas modeling, XML validation with line numbers, cross-file **CallActivity drill-down** navigation, and interactive **Token Simulation**.
- **draw.io Whiteboard** (`.drawio`): Embedded offline draw.io-compatible whiteboard canvas with snap-to-grid, Light / Grid / Dark backdrops, zoom controls, and Whiteboard v2.0 Format Inspector.
- **SQL DDL / DBML & PostgreSQL Docker Workbench** (`.sql`, `.dbml`, `.ddl`, `.psql`): Visual ER schema designer, offline **EF Core Migrations Extractor** (`*ModelSnapshot.cs` / `.sql` folders), local PostgreSQL Docker query console with CSV/JSON/Markdown export, live catalog autocomplete, reverse-engineered ER diagrams, and schema diffing.
- **Markdown** (`.md`, `.markdown`): Live GitHub-Flavored Markdown WebView2 preview with **YAML frontmatter pill bar**, **embedded live PlantUML & Mermaid SVG blocks**, formatting toolbar (`Ctrl+Shift+B`, `Ctrl+I`, `Ctrl+Shift+K`, `Ctrl+K`), smart list continuation, **Outline Inspector**, and **PDF & standalone HTML export**.
- **Swagger / OpenAPI** (JSON & YAML): Offline Swagger UI WebView2 viewer supporting OpenAPI 3.1, 3.0, and Swagger 2.0, plus one-click **OpenAPI → PlantUML overview** generation.
- **JSON / YAML / TOML / INI / HTTP Viewer**: Syntax-highlighted editor, format/minify/JSON↔YAML transforms, and offline WebView2 viewer.
- **Workspace Topology, Pinned Files & Sandbox Promotion**: Explorer **PINNED** section, **All / Main / Sandbox** scope filters, `SANDBOX` badges, one-click **Diff Baseline**, and **Promote to Module…** with atomic `promote(<module>): ...` Git commits and `Promoted-From:` trailers.
- **Workspace Impact Map**: Interactive SVG dependency graph connecting Markdown links, PlantUML `!include`, BPMN CallActivities, cross-file SQL FKs, and sandbox overrides.
- **Extended Structured Compare Mode & Report Export**: Visual diff overlay for PlantUML & BPMN plus structured diff engines for **Mermaid**, **SQL/DBML** (with generated `ALTER TABLE` / `CREATE TABLE` migration SQL), **OpenAPI** (BREAKING vs. NON-BREAKING), and **JSON/YAML**, with **Export Report as Markdown / HTML**.
- **Built-in Git Source Control & Exact Provenance**: Status tracking, staging/unstaging/discarding, commit/push/pull/fetch, branch switching, Git HEAD compare, and **File Git Provenance** popover showing exact commit SHA, author, ISO date, and `PROMOTED AHEAD` badge.
- **Command Palette, Extended Linting & Local MCP Server**: Fuzzy Command Palette (`Ctrl+Shift+P`), `.topograph.json` lint rules (`puml-standalone`, `puml-smetana-required`, `md-broken-link`, multi-segment `ignoredPaths`, `Ctrl+Shift+I`), multi-window sessions, in-app Manual (`F1`), and **stdio MCP server (`topograph mcp`)** exposing 10 tools for AI agents.

## Repository Layout

- `src/Topograph.App/` — Native Windows WPF app (`.NET 10 WPF` + `WebView2` + `AvalonEdit`).
- `src/Topograph.Core/` — Portable core engine (`Topograph.Core`, `SkiaSharp`).
- `src/Topograph.Cli/` — Headless `topograph.exe` CLI & MCP server.
- `tests/Topograph.Core.Tests/` — Core, CLI & MCP xUnit test suite.
- `resources/` — Bundled offline WebView2 assets (`bpmn/`, `compare/`, `drawio/`, `impact/`, `json/`, `manual/`, `markdown/`, `mermaid/`, `plantuml/`, `sqlddl/`, `swagger/`).
- `scripts/` — Packaging script (`build.ps1`), local updater (`install-local.ps1`), Inno Setup 6 installer (`installer.iss`), and ICO packer (`generate_icon.py`).
- `.github/workflows/` — `build-windows.yml` (CI) and `release-windows.yml` (tag releases with SHA-256 checksums).

## Build, Test & Package

```powershell
# Run core, CLI & MCP xUnit tests
dotnet test Topograph.sln -c Release

# Build Release solution
dotnet build Topograph.sln -c Release

# Run live WPF + WebView2 UI self-test suite
./src/Topograph.App/bin/Release/net10.0-windows/Topograph.exe --self-test-ui --report ui-report.txt

# Publish self-contained win-x64 bundle and zip to dist/Topograph-win-x64.zip
./scripts/build.ps1
```

## Headless CLI (`topograph`) & MCP Server

```powershell
topograph render diagram.puml -o diagram.png --scale 2 --json
topograph render diagram.puml -o diagram.jpg --width 1600 --json
topograph render diagram.puml -o diagram.svg
topograph validate flow.mmd --json
topograph validate diagram.puml --lint --strict --json
topograph validate ./workspace-dir --strict --json
topograph extract-ddl ./Migrations/AppDbContextModelSnapshot.cs -o schema.sql --json
topograph diff base.puml draft.puml --format markdown
topograph promote ./module/sandbox/flow.puml --workspace . --message "update flow" --json
topograph provenance ./module/flow.puml --workspace . --json
topograph impact . --json
topograph mcp
topograph encode diagram.puml
topograph templates --json
```
