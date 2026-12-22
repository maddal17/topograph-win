# PlantUML Diagrams

Supported extensions: `.puml`, `.plantuml`, `.iuml`, `.wsd`, `.pu`.

## Live Vector Preview & Local Engine

Topograph bundles `plantuml.jar` and runs a local loopback PicoWeb daemon for instant vector SVG rendering (~40–80 ms warm). The daemon is tracked per parent process, terminates cleanly on quit, and orphaned instances are reaped automatically on launch.

When a file uses local `!include` directives relative to your workspace, Topograph transparently switches to file-based rendering so shared styles and libraries resolve correctly.

## Example Diagram

```plantuml
@startuml
actor "Designer" as User
participant "Topograph Editor" as Editor
participant "Local PicoWeb" as Engine

User -> Editor : Edit .puml source
Editor -> Engine : Request SVG render
Engine --> Editor : Vector SVG + diagnostics
Editor --> User : Pan/Zoom preview & Go to Code
@enduml
```

## Editor Features

- **Syntax Highlighting**: Theme-aware highlighting for directives, keywords, arrows, strings, colors, and comments.
- **Context-Aware Autocomplete**: Press `⌃Space` to trigger completion for diagram blocks, participants, skinparams, and declared aliases.
- **Error Diagnostics**: Syntax errors highlight the exact line in red and show a clickable `SYNTAX_ERR L#` status bar badge.
- **Find & Replace**: `⌘F` (Find), `⌥⌘F` (Find & Replace), `⌘G` / `⌥⌘G` (Next / Previous).

## Visual Parameters Inspector (`⌘3`)

Edit layout direction, line routing (Curved / Orthogonal / Polyline), spacing, theme, colors, fonts, and diagram-specific flags (`autonumber`, `hide footbox`, `hide circle`, etc.) visually. Changes sync bidirectionally with the source code.

## Navigation & Export

- **Right-click → Go to Code**: Jump straight from any element in the SVG viewport to its source line.
- **External Links**: Clicking URL links embedded in PlantUML SVGs opens them in your default browser.
- **Export**: Copy JPEG (`⇧⌘C`), Export High-Res JPEG with custom scale/pixel width & DPI metadata (`⇧⌘E`), PNG (2×), or vector SVG.
