# Getting Started & Workspaces

Topograph is a native systems and process drafting studio supporting **PlantUML**, **BPMN 2.0**, **Whiteboard (draw.io)**, **SQL DDL / DBML**, **Markdown**, **Swagger / OpenAPI**, and **JSON / YAML / HTTP / TOML** documents—all offline inside one IDE-style workbench.

## Start Screen & Creating Files

When no document is open, the Start screen shows workspace actions (**Open Folder…**, **Open File…**, **Quick Open**) alongside **8 file-type cards**.

- Click a card's main area to create a **blank file** of that format.
- Click **`▾`** or **right-click** a card to choose a built-in or custom template (and under **SQL**, launch the **SQL Query Console** or **Import EF Core Migrations…**).
- Use the **`Templates`** dropdown in the header to browse every template grouped by file type or open **Manage Templates…**.

## Multi-Window & Recent Workspaces

Topograph supports multiple independent windows sharing a single background PlantUML rendering engine:

- **New Window**: `⇧⌘N` (`File → New Window`)
- **Open Folder in New Window…**: `⌥⇧⌘O`
- **Recent Workspaces**: Available under `File → Open Recent Workspace` and in the **RECENT** section on the Start screen (with a quick icon to open any recent folder in a new window).

Unsaved-changes prompts are checked across all open windows when quitting (`⌘Q`). Closing a single window keeps the shared rendering engine alive for remaining windows.

## Workspace Explorer & Tabs

- **Activity Bar** (far left): Toggle **Files** (`⌘B`), **Search** (`⇧⌘F`), **Quick Open** (`⌘P`), **Source Control** (`⇧⌘G`), **Database Navigator** (`⇧⌘D`), and **Settings** (`⌘,`).
- **Open Editors & Preview Tabs**: Single-clicking a file opens it as an italicized *preview tab*; double-clicking or editing pins it open. Right-click any tab for **Keep Open**, **Save**, **Close**, **Close All to the Right**, or **Close All**.
- **Explorer Filtering**: Filter by name or file type (`All`, `Diagrams`, `PUML`, `BPMN`, `Draw`, `SQL`, `MD`, `API`, `JSON`), and switch between **Compact** and **Extended** (showing last commit date and subject).
- **Unsaved Buffers**: You can freely switch files without losing unsaved edits. Orange dots mark dirty files and collapsed parent folders.

## Layout, Themes & Backdrops

- **Code Editor** (`⌘1`), **Diagram / Preview** (`⌘2`), **Inspector** (`⌘3`)
- **Placement**: Switch between **Beside** and **Below** viewer placement from the toolbar or `View` menu.
- **Whole Screen Diagram**: `⇧⌘M` (press `Esc` to exit).
- **Appearance Theme**: System, Light, or Dark (`⌥⌘T` to cycle).
- **Canvas Backdrop**: Light, Grid (default), or Dark inside Settings (`⌘,`) or the viewer toolbar.
