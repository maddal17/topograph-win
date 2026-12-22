# Markdown, Swagger & Structured Data

## Markdown (`.md`, `.markdown`, `.mdown`, `.mkd`)

Topograph renders GitHub-Flavored Markdown offline with local image resolution, relative file links, in-document `#anchor` navigation, Light/Grid/Dark backdrops, and zoom.

### Formatting Toolbar

When editing a Markdown file, a compact **formatting bar** appears directly above the code editor (and under **Edit → Markdown Format**):

- **Headings**: Toggle `H1`, `H2`, or `H3` (replaces existing heading levels instead of stacking prefixes).
- **Inline Styles**: **Bold** (`⇧⌘B`), *Italic* (`⌘I`), ~~Strikethrough~~, and `Inline Code` (`⇧⌘K`) — toggles cleanly on/off and selects placeholders automatically when nothing is selected.
- **Lists & Quotes**: Bullet list, numbered list (auto-incrementing), task checklist (`- [ ]`), and blockquote.
- **Insert Blocks**: Link (`⌘K`, URL-aware), Image, 3-column Table, Horizontal Rule, fenced Code Block, and one-click **Insert PlantUML Block** with live SVG preview.

All formatting actions preserve native **Undo (`⌘Z`)**.

### Outline Inspector, Smart Lists & Export

- **Markdown Outline & Diagrams (`⌘3`)**: View live word count, estimated reading time, a clickable **H1–H4 Table of Contents** (ignoring `#` comments inside code fences), and a quick jump list for every embedded PlantUML diagram.
- **Smart List Continuation**: Pressing `Return` inside a bullet list, numbered list, task checklist (`- [ ]`), or blockquote automatically continues the marker (and increments numbers); pressing `Return` on an empty marker exits the list cleanly.
- **PDF & HTML Export**: Use **Export → Export PDF…** or **Export Standalone HTML…** in the preview toolbar (or **File** menu / Command Palette) to export the rendered document with embedded PlantUML diagrams intact.

### Live Embedded PlantUML Blocks

Any fenced code block tagged `plantuml` or `puml` renders **inline as a vector SVG diagram** using the local PlantUML engine:

- Blocks omitting `@startuml` / `@enduml` are auto-wrapped automatically.
- Rendered SVGs are **cached by SHA-256 content hash** so typing prose never triggers redundant re-renders.
- Use the **Code / Diagram** button above each diagram to inspect or toggle its source, or **Copy SVG** to copy the vector markup.
- If a block has a syntax error, an inline warning banner appears above the raw source without breaking the rest of the document.
- Press **Reload** to clear the diagram cache and force fresh rendering.

## Swagger / OpenAPI (`*swagger*.json`, `*openapi*.json`, YAML specs)

Offline Swagger UI viewer supporting **OpenAPI 3.1**, **OpenAPI 3.0**, and **Swagger 2.0**:

- Fast native JSON validation and line-numbered syntax errors.
- Operation filtering, endpoint count telemetry, and native zoom.
- **Compare Mode**: Compare two OpenAPI specs (or against Git `HEAD`) to detect **BREAKING** vs. **NON-BREAKING** API contract changes.

## JSON, YAML, HTTP & TOML / INI

Supported extensions include `.json`, `.jsonc`, `.json5`, `.jsonl`, `.ndjson`, `.yaml`, `.yml`, `.http`, `.rest`, `.toml`, `.ini`, `.env`, `.conf`, `.cfg`, `.properties`.

- Inspect deeply nested payloads in **Tree** or **Table** views with search and match counts.
- **Quick Actions** (Inspector `⌘3` or preview toolbar): Pretty-format JSON, minify, sort keys, and convert JSON ↔ YAML.
- **HTTP Files**: Parse requests, headers, variables, and JSON bodies into clean preview cards for documentation and review.
