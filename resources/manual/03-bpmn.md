# BPMN 2.0 Processes

Supported extensions: `.bpmn`, `.bpmn2`.

## Two-Way Modeling

Topograph embeds an offline **bpmn-js** modeler alongside the XML source editor:

- Edit directly on the visual canvas (drag tasks, gateways, events, pools/lanes, sequence & message flows) to update the XML automatically.
- Edit XML directly (with line-numbered validation) to re-import into the canvas.
- Toggle panes (`⌘1` XML editor, `⌘2` visual canvas, `⌘3` inspector) to focus on visual modeling or raw XML inspection.

## Cross-File `CallActivity` Drill-Down

When a workspace folder is open, Topograph indexes all BPMN process definitions (`<bpmn:process id="...">`) across the repository.

- Right-click or double-click a **Call Activity** referencing another process to drill straight into the target `.bpmn` file.
- Use the breadcrumb **Back** (`⌘[`) and **Forward** (`⌘]`) buttons to jump between caller and callee processes.
- Unresolved `CallActivity` references are flagged inline and also checked by **Workspace Lint Diagnostics** (`⇧⌘I`).

## Interactive Token Simulation

Click **Simulate** in the diagram toolbar to run live **token simulation** ("run marbles") directly on your process diagram:

- Trigger start events and watch tokens flow through gateways and parallel forks.
- Click exclusive/inclusive gateways to choose branch paths interactively.
- Click **Reset** to clear active tokens or **Stop** to return to modeling mode.
