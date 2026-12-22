# Topograph for Windows

Native **Windows** systems & process drafting studio for **PlantUML**, **BPMN 2.0**, **draw.io Whiteboard**, **Markdown**, and **Swagger / OpenAPI**, featuring real-time vector preview, interactive BPMN token simulation, offline WebView2 viewers, Light / Dark / System & Blueprint CAD themes, bidirectional visual parameter editing, an IDE workspace explorer with Quick Open, built-in Git integration, high-resolution JPEG/PNG/SVG export, and a headless CLI (`topograph.exe`).

> Looking for macOS? See [Topograph for macOS](https://github.com/maddal17/topograph).

## Features

- **PlantUML** (`.puml`, `.plantuml`, `.iuml`, `.wsd`, `.pu`): Real-time local PicoWeb SVG rendering, local `!include` resolution, syntax highlighting, context-aware autocomplete (`Ctrl+Space`), right-click **Go to Code**, external SVG link handling, and bidirectional Visual Parameters Inspector.
- **BPMN 2.0** (`.bpmn`, `.bpmn2`): Two-way XML & visual canvas modeling, XML validation with line numbers, cross-file **CallActivity drill-down** navigation, and interactive **Token Simulation** ("run marbles").
- **draw.io Whiteboard**: Embedded offline draw.io-compatible whiteboard canvas with snap-to-grid, Light / Grid / Dark backdrops, and zoom controls.
- **Markdown** (`.md`, `.markdown`, `.mdown`, `.mkd`): Live GitHub-Flavored Markdown WebView2 preview with local image and relative file link support, Light / Grid / Dark backdrops, and native zoom.
- **Swagger / OpenAPI** (`*swagger*.json`, `*openapi*.json`, and OpenAPI JSON/YAML specs): Offline Swagger UI WebView2 viewer supporting OpenAPI 3.1, 3.0, and Swagger 2.0, fast native JSON parsing for multi-MB specs, operation filtering, endpoint telemetry, and native zoom.
- **Diagram Overlay Compare Mode**: Visual diff overlay viewer supporting diff, swipe, and split lenses across diagram versions.
- **Built-in Git Source Control**: Status tracking, diff/compare workflows, and in-app Git write commands inside the IDE sidebar.
- **Themes & Settings**: Light, Dark, and System editor themes alongside the dark engineering **Blueprint CAD** theme (`Ctrl+Alt+T`), plus a dedicated Settings window and persisted window layout preferences.
- **IDE Workspace Explorer & Quick Open**: Left Activity Bar (Files / Quick Open / Source Control), Explorer filters & extended view, Open Editors & editor tab bar with VS Code-style **Preview vs. Pinned tabs** (`Close`, `Close All to the Right`, `Close All`), breadcrumbs, multi-file unsaved buffers, filesystem watcher, **Beside / Below** viewer placement, **Whole Screen** preview mode (`Esc`), and fuzzy **Quick Open** (`Ctrl+P`).
- **High-DPI Export**: Opaque RGB JPEG (`1×`–`4×` or custom pixel width with embedded DPI metadata), `2×` PNG, vector SVG, and clipboard JPEG copy.
- **Headless CLI (`topograph.exe`)**: Render PNG/JPEG/SVG, validate PlantUML, BPMN 2.0 XML, Swagger/OpenAPI, and Markdown files, encode payloads, and list templates with optional `--json` output.

## Repository Layout

- `src/Topograph.App/` — Native Windows WPF app (`.NET 10 WPF` + `WebView2` + `AvalonEdit`).
- `src/Topograph.Core/` — Portable core engine (`Topograph.Core`, `SixLabors.ImageSharp`).
- `src/Topograph.Cli/` — Headless `topograph.exe` CLI.
- `tests/Topograph.Core.Tests/` — Core & CLI xUnit test suite.
- `resources/` — Bundled offline WebView2 assets (`bpmn/`, `compare/`, `drawio/`, `markdown/`, `plantuml/`, `swagger/`).
- `scripts/` — Packaging script (`build.ps1`), Inno Setup 6 installer (`installer.iss`), and ICO packer (`generate_icon.py`).
- `.github/workflows/build-windows.yml` — GitHub Actions CI workflow that tests, publishes, and uploads `Topograph-win-x64.zip`.

## Requirements

- Windows 10/11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/) (for building from source)
- Java 17+ (`Temurin` / `OpenJDK`)
- [Graphviz](https://graphviz.org/download/)
- [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/) (preinstalled on Windows 11)

## Build, Test & Package

```powershell
# Run core & CLI xUnit tests
dotnet test Topograph.sln

# Build Release solution
dotnet build Topograph.sln -c Release

# Test, publish self-contained win-x64 bundle, download plantuml.jar, and zip to dist/Topograph-win-x64.zip
./scripts/build.ps1
```

To build the Windows installer (`dist/TopographSetup-2.0.0-win-x64.exe`), compile `scripts/installer.iss` with Inno Setup 6 after running `./scripts/build.ps1`.

To regenerate `src/Topograph.App/Assets/Topograph.ico` from an iconset directory:

```powershell
python scripts/generate_icon.py <iconset_dir> [output_ico_path]
```

## Headless CLI (`topograph`)

```powershell
topograph render diagram.puml -o diagram.png --scale 2 --json
topograph render diagram.puml -o diagram.jpg --width 1600 --json
topograph render diagram.puml -o diagram.svg
topograph validate diagram.puml --json
topograph validate process.bpmn --json
topograph validate swagger.json --json
topograph validate README.md --json
topograph encode diagram.puml
topograph templates --json
```
