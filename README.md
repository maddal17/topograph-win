# Topograph for Windows

Native **Windows** systems & process drafting studio for **PlantUML**, **BPMN 2.0**, **draw.io Whiteboard**, **SQL DDL / DBML**, **Markdown** (with embedded live PlantUML & PDF/HTML export), **Swagger / OpenAPI**, and **JSON / YAML / HTTP** — featuring real-time vector preview, local PostgreSQL Docker workbench, EF Core migration extraction, interactive BPMN token simulation, extended structured compare, workspace search & design-code linting, Command Palette, multi-window sessions, built-in Git integration, in-app Manual, and a headless CLI (`topograph.exe`).

> Looking for macOS? See [Topograph for macOS](https://github.com/maddal17/topograph).

## Features

- **PlantUML** (`.puml`, `.plantuml`, `.iuml`, `.wsd`, `.pu`): Real-time local PicoWeb SVG rendering with safe orphaned-JVM cleanup, local `!include` resolution, syntax highlighting, context-aware autocomplete (`Ctrl+Space`), right-click **Go to Code**, external SVG link handling, and bidirectional Visual Parameters Inspector.
- **BPMN 2.0** (`.bpmn`, `.bpmn2`): Two-way XML & visual canvas modeling, XML validation with line numbers, cross-file **CallActivity drill-down** navigation, and interactive **Token Simulation**.
- **draw.io Whiteboard** (`.drawio`): Embedded offline draw.io-compatible whiteboard canvas with snap-to-grid, Light / Grid / Dark backdrops, zoom controls, and Whiteboard v2.0 Format Inspector.
- **SQL DDL / DBML & PostgreSQL Docker Workbench** (`.sql`, `.dbml`, `.ddl`, `.psql`): Visual ER schema designer, offline **EF Core Migrations Extractor** (`*ModelSnapshot.cs` / `.sql` folders), local PostgreSQL Docker query console with CSV/JSON/Markdown export, live catalog autocomplete, reverse-engineered ER diagrams, and schema diffing.
- **Markdown** (`.md`, `.markdown`, `.mdown`, `.mkd`): Live GitHub-Flavored Markdown WebView2 preview with **embedded live PlantUML SVG blocks**, formatting toolbar & Edit submenu (`Ctrl+Shift+B`, `Ctrl+I`, `Ctrl+Shift+K`, `Ctrl+K`), smart list continuation, **Outline Inspector** (H1–H4 headings, word count, reading time, embedded diagram jump list), and **PDF & standalone HTML export**.
- **Swagger / OpenAPI** (JSON & YAML): Offline Swagger UI WebView2 viewer supporting OpenAPI 3.1, 3.0, and Swagger 2.0 with operation filtering and endpoint telemetry.
- **JSON / YAML / TOML / INI / HTTP Viewer**: Syntax-highlighted editor, format/minify/JSON↔YAML transforms, and offline WebView2 viewer.
- **Extended Structured Compare Mode**: Visual diff overlay (Diff, Onion, Swipe, Split lenses) for PlantUML & BPMN **plus** structured diff engines for **SQL/DBML** (with generated `ALTER TABLE` / `CREATE TABLE` migration SQL), **OpenAPI** (BREAKING vs. NON-BREAKING sorting & filter), and **JSON/YAML** (JSONPath diff + search).
- **Editor Ergonomics & Search**: Collapsible Find/Replace bar (`Ctrl+F`, `Ctrl+H`, `F3`/`Shift+F3`), Workspace Search (`Ctrl+Shift+F`), mode-aware line commenting (`Ctrl+Alt+/`), duplicate line/selection (`Ctrl+D`), move line up/down (`Alt+Up`/`Alt+Down`), and multi-line indent/dedent (`Tab`/`Shift+Tab`).
- **Command Palette, Linting & Manual**: Fuzzy Command Palette (`Ctrl+Shift+P`), Workspace Design-Code Linting with `.topograph.json` rules (`Ctrl+Shift+I`), multi-window sessions with shared PicoWeb JVM, recent workspaces, in-app **Topograph Manual** (`F1`), and searchable **Keyboard Shortcuts** cheat sheet (`Ctrl+/`).
- **Built-in Git Source Control**: Status tracking, staging/unstaging/discarding, commit/push/pull/fetch, branch switching, and Git HEAD compare.
- **Themes & Layout**: Light, Dark, System, and **Blueprint CAD** themes (`Ctrl+Alt+T`), Explorer filters & Extended view, Preview vs. Pinned tabs (`Ctrl+W` / `Ctrl+Shift+W`), **Beside / Below** placement, and **Whole Screen** preview (`F11`).
- **Headless CLI (`topograph.exe`)**: Render PNG/JPEG/SVG, validate single files or entire directories with lint rules (`--lint`, `--strict`, `--json`), extract EF Core DDL (`extract-ddl`), encode payloads, and list templates.

## Repository Layout

- `src/Topograph.App/` — Native Windows WPF app (`.NET 10 WPF` + `WebView2` + `AvalonEdit`).
- `src/Topograph.Core/` — Portable core engine (`Topograph.Core`, `SixLabors.ImageSharp`).
- `src/Topograph.Cli/` — Headless `topograph.exe` CLI.
- `tests/Topograph.Core.Tests/` — Core & CLI xUnit test suite.
- `resources/` — Bundled offline WebView2 assets (`bpmn/`, `compare/`, `drawio/`, `json/`, `manual/`, `markdown/`, `plantuml/`, `sqlddl/`, `swagger/`).
- `scripts/` — Packaging script (`build.ps1`), Inno Setup 6 installer (`installer.iss`), and ICO packer (`generate_icon.py`).
- `.github/workflows/build-windows.yml` — GitHub Actions CI workflow that tests, publishes, and uploads `Topograph-win-x64.zip`.

## Requirements

- Windows 10/11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/) (for building from source)
- Java 17+ (`Temurin` / `OpenJDK`)
- [Graphviz](https://graphviz.org/download/)
- [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/) (preinstalled on Windows 11)
- Optional: Docker Desktop (for live local PostgreSQL workbench queries and schema diffs)

## Build, Test & Package

```powershell
# Run core & CLI xUnit tests
dotnet test Topograph.sln -c Release

# Build Release solution
dotnet build Topograph.sln -c Release

# Run live WPF + WebView2 UI self-test suite
./src/Topograph.App/bin/Release/net10.0-windows/Topograph.exe --self-test-ui --report ui-report.txt

# Publish self-contained win-x64 bundle and zip to dist/Topograph-win-x64.zip
./scripts/build.ps1
```

## Headless CLI (`topograph`)

```powershell
topograph render diagram.puml -o diagram.png --scale 2 --json
topograph render diagram.puml -o diagram.jpg --width 1600 --json
topograph render diagram.puml -o diagram.svg
topograph validate diagram.puml --lint --strict --json
topograph validate ./workspace-dir --strict --json
topograph extract-ddl ./Migrations/AppDbContextModelSnapshot.cs -o schema.sql --json
topograph validate process.bpmn --json
topograph validate openapi.yaml --json
topograph validate config.json --json
topograph validate README.md --json
topograph encode diagram.puml
topograph templates --json
```
