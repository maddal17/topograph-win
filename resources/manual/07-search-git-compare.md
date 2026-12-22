# Search, Git & Compare Mode

## In-Editor Find & Replace

Works inside every text/code editor and inside the Template Manager:

- **Find…**: `⌘F`
- **Find & Replace…**: `⌥⌘F`
- **Find Next**: `⌘G`
- **Find Previous**: `⌥⌘G`
- **Use Selection for Find**: `⌘E`
- **Jump to Selection**: `⌘J`

The line-number gutter automatically shifts and clips relative to the viewport when the find bar opens.

## Workspace Full-Text Search (`⇧⌘F`)

Click the **Search** icon in the Activity Bar (or press `⇧⌘F`) to search across every editable file in the open folder:

- Toggle **Case Sensitive (`Aa`)**, **Whole Word (`W`)**, and **Regular Expression (`.*`)**.
- Filter by file type (`All`, `Diagrams`, `PUML`, `BPMN`, `Draw`, `SQL`, `MD`, `API`, `JSON`).
- Searches **unsaved editor buffers** in real time alongside files on disk, skipping binaries and oversized files.
- Single-click a match to preview it and jump to its line; double-click to pin the tab open.

## Git Source Control (`⇧⌘G`)

- View staged, unstaged, and untracked changes (including unsaved edits on tracked files) and toggle **Diagrams Only**.
- Stage/unstage files, write commit messages, **Commit & Push**, **Push** (`⇧⌘U`), **Pull**, **Fetch**, and create branches.
- Inspect per-file and repository commit history, and compare any change directly against `HEAD` or a previous commit.

## Visual & Structural Compare Mode

Topograph supports **5 formats** in Compare Mode:

| Format | Strategy | Key Features |
| --- | --- | --- |
| **PlantUML** | Unified Diff Graph or Aligned SVG Overlay | Diff / Onion / Swipe / Split lenses, Blink Base, Auto-Align, jump to line |
| **BPMN 2.0** | Semantic Coordinate Overlay | Added/Removed/Modified/Moved elements, visual overlay & property diffs |
| **SQL / DBML** | Structural Schema Diff | Table/column/FK/index diffs + generated PostgreSQL **`ALTER TABLE` migration SQL** |
| **OpenAPI / Swagger** | API Contract Diff | Flags **BREAKING** vs. **NON-BREAKING** endpoints, params, responses, and schemas |
| **JSON / YAML / TOML** | Structural Data Diff | JSONPath diff entries with formatted before → after values |

Compare sources: **Another File** (`⌥⇧⌘D`), **Git HEAD** (`⌥⌘D`), **Saved Version on Disk**, **Pasted Code**, **Live Snapshot**, or **Live PostgreSQL Database** (for SQL/DBML).
