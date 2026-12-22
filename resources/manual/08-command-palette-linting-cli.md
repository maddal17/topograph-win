# Command Palette, Linting & CLI

## Command Palette (`⇧⌘P`)

Press **`⇧⌘P`** anywhere to launch a fuzzy command search across all Topograph actions—file creation, templates, multi-window actions, view layout toggles, appearance themes, Compare Mode, SQL Workbench, Git commands, exports, linting, and Help—complete with inline shortcut badges.

## Workspace Design-Code Linting (`⇧⌘I`)

Topograph validates cross-file integrity and optional repository standards live in the app and in CI via the CLI. Click the **Lint status pill** in the bottom status bar (or press `⇧⌘I`) to inspect diagnostics grouped by file and jump directly to any issue.

### Built-In Rules

- **`puml-broken-include`** *(error)*: Flags local `!include`, `!include_once`, and `!include_many` paths that cannot be resolved (ignores `<stdlib>` and HTTP URLs).
- **`puml-design-code`** *(warning, opt-in)*: Checks required font, title presence, and disallow-handwritten rules when configured.
- **`bpmn-unresolved-call-activity`** *(warning)*: Checks `<callActivity calledElement="...">` targets against indexed BPMN processes in the workspace (ignores `${...}` expressions).
- **`sql-missing-pk`** *(warning)*: Flags SQL/DBML tables without a primary key.
- **`sql-unindexed-fk`** *(warning)*: Flags foreign key columns not covered by a primary key or leading index.
- **`openapi-broken-ref`** *(error)*: Checks JSON OpenAPI/Swagger local `"$ref": "#/..."` pointers against the document.

### Optional `.topograph.json` Configuration

Click **Create `.topograph.json`** inside **Workspace Lint Diagnostics** to generate a repo-level config:

```json
{
  "enabled": true,
  "checkPlantUMLIncludes": true,
  "checkBPMNCallActivities": true,
  "checkSQLPrimaryKeys": true,
  "checkSQLForeignKeyIndexes": true,
  "checkOpenAPIRefs": true,
  "plantUMLRequiredFont": null,
  "plantUMLRequireTitle": false,
  "plantUMLDisallowHandwritten": false
}
```

## Headless CLI (`topograph`)

Installed automatically to `/opt/homebrew/bin/topograph` during `make macos-install`:

```bash
# Render PNG, High-DPI JPEG, or SVG
topograph render diagram.puml -o diagram.png --scale 2 --json
topograph render diagram.puml -o diagram.jpg --width 1600 --json
topograph render diagram.puml -o diagram.svg

# Validate a single file (with optional lint rules)
topograph validate diagram.puml --lint --json
topograph validate process.bpmn --json
topograph validate schema.sql --lint --json

# Lint an entire workspace directory in CI
topograph validate ./my-diagrams --json
topograph validate ./my-diagrams --strict

# Extract PostgreSQL DDL from EF Core migrations
topograph extract-ddl ./Migrations -o schema.sql --json

# Other utilities
topograph encode diagram.puml
topograph templates --json
```

Exit code is `0` when valid, `2` when validation or lint errors are found (or warnings under `--strict`).
