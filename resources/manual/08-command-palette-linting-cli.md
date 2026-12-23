# Command Palette, Linting, MCP & CLI

## Command Palette (`Ctrl+Shift+P`)

Press **`Ctrl+Shift+P`** anywhere to launch a fuzzy command search across all Topograph actions—file creation (including Mermaid `.mmd`), templates, multi-window actions, view layout toggles, appearance themes, Compare Mode & report export, PlantUML design code & standalone copy, workbench pinning/promotion/impact map, Git provenance, SQL Workbench, exports, linting, and Help.

## Workspace Design-Code Linting (`Ctrl+Shift+I`)

Topograph validates cross-file integrity and optional repository standards live in the app and in CI via the CLI. Click the **Lint status pill** in the bottom status bar (or press `Ctrl+Shift+I`) to inspect diagnostics grouped by file and jump directly to any issue.

### Built-In Rules

- **`puml-broken-include`** *(error)*: Flags local `!include`, `!include_once`, and `!include_many` paths that cannot be resolved (ignores `<stdlib>` and HTTP URLs).
- **`puml-design-code`** *(warning, opt-in)*: Checks required font, title presence, and disallow-handwritten rules when configured.
- **`bpmn-unresolved-call-activity`** *(warning)*: Checks `<callActivity calledElement="...">` targets against indexed BPMN processes in the workspace (ignores `${...}` expressions).
- **`sql-missing-pk`** *(warning)*: Flags SQL/DBML tables without a primary key.
- **`sql-unindexed-fk`** *(warning)*: Flags foreign key columns not covered by a primary key or leading index.
- **`openapi-broken-ref`** *(error)*: Checks OpenAPI/Swagger local `"$ref": "#/..."` pointers against the document.
- **`puml-standalone`** *(warning, opt-in)*: Flags external `!include` directives when standalone diagram portability is enabled.
- **`puml-smetana-required`** *(warning, opt-in)*: Flags non-sequence/non-activity PlantUML diagrams missing `!pragma layout smetana`.
- **`md-broken-link`** *(warning)*: Validates relative local file links inside Markdown documents.

### Optional `.topograph.json` Configuration

Click **Create `.topograph.json`** inside **Workspace Lint Diagnostics** to generate a repo-level config:

```json
{
  "enabled": true,
  "sandboxFolderName": "sandbox",
  "commonFolderName": "common",
  "designCodePath": "common/design-code",
  "checkPlantUMLIncludes": true,
  "checkBPMNCallActivities": true,
  "checkSQLPrimaryKeys": true,
  "checkSQLForeignKeyIndexes": true,
  "checkOpenAPIRefs": true,
  "checkMarkdownLinks": true,
  "plantUMLRequiredFont": null,
  "plantUMLRequireTitle": false,
  "plantUMLDisallowHandwritten": false,
  "plantUMLRequireStandalone": false,
  "plantUMLRequireSmetanaForGraphvizDiagrams": false,
  "ignoredPaths": [".git", "node_modules", ".build", "dist", "bin", "obj"]
}
```

## Headless CLI (`topograph.exe`) & Local MCP Server

```powershell
# Render PNG, High-DPI JPEG, or SVG
topograph render diagram.puml -o diagram.png --scale 2 --json
topograph render diagram.puml -o diagram.jpg --width 1600 --json
topograph render diagram.puml -o diagram.svg

# Validate a single file (PlantUML, BPMN, Mermaid, Whiteboard, SQL/DBML, OpenAPI, JSON/YAML/HTTP, Markdown)
topograph validate diagram.puml --lint --json
topograph validate flow.mmd --json
topograph validate process.bpmn --json
topograph validate schema.sql --lint --json

# Lint an entire workspace directory in CI
topograph validate .\my-diagrams --json
topograph validate .\my-diagrams --strict

# Extract PostgreSQL DDL from EF Core migrations
topograph extract-ddl .\Migrations -o schema.sql --json

# Structured diff, sandbox promotion, exact commit provenance & impact map
topograph diff base.puml draft.puml --format markdown
topograph promote .\module\sandbox\flow.puml --workspace . --message "update flow" --json
topograph provenance .\module\flow.puml --workspace . --json
topograph impact . --json

# Local stdio MCP server for AI agents
topograph mcp

# Other utilities
topograph encode diagram.puml
topograph templates --json
```

Exit code is `0` when valid, `2` when validation or lint errors are found (or warnings under `--strict`).
