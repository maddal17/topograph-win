# Keyboard Shortcuts & Troubleshooting

## Keyboard Shortcuts

### Files & Windows
| Shortcut | Action |
| --- | --- |
| `⌘N` | New Diagram |
| `⇧⌘N` | New Window |
| `⌥⌘N` | New File in Folder… |
| `⌘O` | Open File… |
| `⇧⌘O` | Open Folder… |
| `⌥⇧⌘O` | Open Folder in New Window… |
| `⌘P` | Quick Open File… |
| `⌘S` / `⇧⌘S` / `⌥⌘S` | Save / Save As / Save All |
| `⌘W` / `⇧⌘W` | Close Active Tab / Close Window |
| `⇧⌘T` | Manage Templates… |
| `⇧⌘C` | Copy Diagram as JPEG |
| `⇧⌘E` | Export High-Res JPEG… |

### Editing & Search
| Shortcut | Action |
| --- | --- |
| `⌘F` | Find in Editor |
| `⌥⌘F` | Find & Replace in Editor |
| `⌘G` / `⌥⌘G` | Find Next / Previous |
| `⌘E` | Use Selection for Find |
| `⌘J` | Jump to Selection |
| `⇧⌘F` | Search in Workspace |
| `⌃Space` | Trigger Autocomplete |
| `⌥⌘/` | Toggle Line Comment (format-aware) |
| `⌘D` | Duplicate Line / Selection |
| `⌥↑` / `⌥↓` | Move Line(s) Up / Down |
| `Tab` / `⇧Tab` | Indent / Dedent Selection |
| `⇧⌘B` / `⌘I` | Markdown Bold / Italic |
| `⇧⌘K` / `⌘K` | Markdown Inline Code / Link |

### View, Navigation & Commands
| Shortcut | Action |
| --- | --- |
| `⇧⌘P` | Command Palette… |
| `⇧⌘I` | Workspace Lint Diagnostics… |
| `⌘B` | Toggle Files Sidebar |
| `⇧⌘D` | Toggle Database Navigator |
| `⇧⌘G` | Toggle Source Control Sidebar |
| `⌘1` / `⌘2` / `⌘3` | Toggle Editor / Preview / Inspector |
| `⇧⌘M` | Whole Screen Diagram (`Esc` to exit) |
| `⌥⌘T` | Cycle Theme (System / Light / Dark) |
| `⌘[` / `⌘]` | Navigate Back / Forward |
| `⇧⌘L` | Locate Active File in Sidebar |
| `⌘+` / `⌘-` / `⌘0` / `⌘9` | Zoom In / Out / 100% / Fit |

### Compare, SQL, Git & Help
| Shortcut | Action |
| --- | --- |
| `⌥⇧⌘D` | Compare with File… |
| `⌥⌘D` | Compare with Git HEAD |
| `⌘↩` | Run SQL Statement at Cursor |
| `⇧⌘↩` | Run Full SQL Script |
| `⇧⌘U` | Git Push to Remote |
| `⌘/` | Keyboard Shortcuts Cheat Sheet |
| `⇧⌘/` | Open Topograph Manual |
| `⌘,` | Settings |

## Requirements & Troubleshooting

- **PlantUML Engine**: Requires Java (`brew install openjdk`) and Graphviz (`brew install graphviz`). `plantuml.jar` is bundled inside `Topograph.app`.
- **Orphaned Java Processes**: Topograph tracks spawned PicoWeb PIDs and cleans up orphans automatically on launch and exit.
- **Docker PostgreSQL Sandbox**: Ensure Docker Desktop is running before clicking **Start** in the Database Navigator. Configure container name, port, user, and sandbox folder in **Settings (`⌘,`)**.
- **Embedded Diagrams in Markdown**: If a diagram appears stale or after fixing a Java installation, press **Reload** in the preview toolbar to clear the SVG cache and re-render.
