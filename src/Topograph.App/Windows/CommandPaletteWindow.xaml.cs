using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Topograph.App.Theme;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Windows;

public sealed record PaletteCommandItem(
    string Id,
    string Title,
    string Category,
    string? Subtitle,
    string? Shortcut,
    bool IsEnabled,
    Action Perform)
{
    public string CategoryUpper => Category.ToUpperInvariant();
    public Visibility ShortcutVisibility => string.IsNullOrEmpty(Shortcut) ? Visibility.Collapsed : Visibility.Visible;
    public Visibility SubtitleVisibility => string.IsNullOrEmpty(Subtitle) ? Visibility.Collapsed : Visibility.Visible;
}

public partial class CommandPaletteWindow : Window
{
    private readonly StudioViewModel _vm;
    private readonly List<PaletteCommandItem> _allCommands;
    private List<PaletteCommandItem> _filtered = [];

    public int DisplayedCommandCount => _filtered.Count;

    public CommandPaletteWindow(StudioViewModel viewModel)
    {
        InitializeComponent();
        _vm = viewModel;
        _allCommands = BuildCommands(viewModel);
        Loaded += (_, _) =>
        {
            WindowsChromeHelper.ApplyTitleBarTheme(this, _vm.AppearanceTheme);
            ApplyFilter(string.Empty);
            QueryBox.Focus();
        };
    }

    public void SetQuery(string query)
    {
        QueryBox.Text = query ?? string.Empty;
        ApplyFilter(QueryBox.Text);
    }

    public bool ExecuteFirstMatch()
    {
        if (_filtered.Count == 0) return false;
        ExecuteCommand(_filtered[0]);
        return true;
    }

    private static List<PaletteCommandItem> BuildCommands(StudioViewModel vm)
    {
        var cmds = new List<PaletteCommandItem>();

        if (vm.HasActiveDocument && vm.DocumentMode == DiagramDocumentMode.Markdown)
        {
            foreach (var action in Enum.GetValues<MarkdownFormatAction>())
            {
                var captured = action;
                cmds.Add(new PaletteCommandItem(
                    $"md.{captured}",
                    $"Markdown: {captured.Title()}",
                    "Markdown",
                    "Format selection or insert at cursor",
                    captured.ShortcutHint(),
                    true,
                    () => vm.ApplyMarkdownFormat(captured)));
            }
        }

        cmds.AddRange([
            new("file.new.puml", "New Blank PlantUML Diagram", "File", null, "Ctrl+N", true, vm.CreateBlankDiagram),
            new("file.new.bpmn", "New Blank BPMN 2.0 Process", "File", null, null, true, vm.CreateBlankBpmnDiagram),
            new("file.new.mermaid", "New Blank Mermaid Diagram (.mmd)", "File", null, null, true, vm.CreateBlankMermaidDiagram),
            new("file.new.whiteboard", "New Blank Whiteboard (.drawio)", "File", null, null, true, vm.CreateBlankWhiteboardDiagram),
            new("file.new.sqlconsole", "New SQL Query Console", "File", null, null, true, vm.CreateBlankSqlConsole),
            new("file.new.md", "New Blank Markdown Document (.md)", "File", null, null, true, vm.CreateBlankMarkdownDocument),
            new("file.new.json", "New Blank JSON Document (.json)", "File", null, null, true, vm.CreateBlankJsonDocument),
            new("file.new.http", "New HTTP Requests File (.http)", "File", null, null, true, vm.CreateBlankHttpDocument),
            new("file.new.window", "New Window", "File", null, "Ctrl+Shift+N", true, () => vm.RequestNewWindow()),
            new("file.open", "Open File\u2026", "File", null, "Ctrl+O", true, vm.OpenDocumentPanel),
            new("file.openFolder", "Open Folder\u2026", "File", null, "Ctrl+Shift+O", true, vm.OpenFolderPanel),
            new("file.quickOpen", "Quick Open File\u2026", "File", null, "Ctrl+P", vm.WorkspaceFolderPath is not null, vm.OpenQuickOpen),
            new("file.save", "Save Active File", "File", null, "Ctrl+S", vm.HasActiveDocument, () => vm.SaveDocument()),
            new("file.saveAs", "Save As\u2026", "File", null, "Ctrl+Shift+S", vm.HasActiveDocument, () => vm.SaveDocumentAs()),
            new("file.saveAll", "Save All Open Files", "File", null, "Ctrl+Alt+S", vm.HasAnyUnsavedChanges, () => vm.SaveAllDocuments()),
            new("file.closeTab", "Close Active Tab", "File", null, "Ctrl+W", vm.HasActiveDocument, vm.CloseActiveTab),
            new("file.templates", "Manage Templates\u2026", "File", null, null, true, () => vm.OpenTemplateManager()),
            new("edit.comment", "Toggle Line Comment", "Edit", null, "Ctrl+Alt+/", vm.HasActiveDocument, () => vm.ApplyEditorUtility(EditorTextUtilityAction.ToggleComment)),
            new("edit.duplicate", "Duplicate Line / Selection", "Edit", null, "Ctrl+D", vm.HasActiveDocument, () => vm.ApplyEditorUtility(EditorTextUtilityAction.DuplicateLine)),
            new("edit.moveUp", "Move Line Up", "Edit", null, "Alt+Up", vm.HasActiveDocument, () => vm.ApplyEditorUtility(EditorTextUtilityAction.MoveLineUp)),
            new("edit.moveDown", "Move Line Down", "Edit", null, "Alt+Down", vm.HasActiveDocument, () => vm.ApplyEditorUtility(EditorTextUtilityAction.MoveLineDown)),
            new("search.workspace", "Search in Workspace", "Search", null, "Ctrl+Shift+F", vm.WorkspaceFolderPath is not null, () => vm.ShowWorkspaceSearchSidebar()),
            new("search.locate", "Locate Active File in Sidebar", "Search", null, "Ctrl+Shift+L", vm.WorkspaceFolderPath is not null && vm.CurrentFilePath is not null, vm.LocateActiveFileInSidebar),
            new("view.sidebar.files", "Toggle Files Sidebar", "View", null, "Ctrl+B", true, () => vm.ToggleActivityTab(SidebarTab.Files)),
            new("view.sidebar.search", "Toggle Search Sidebar", "View", null, "Ctrl+Shift+F", true, () => vm.ToggleActivityTab(SidebarTab.Search)),
            new("view.sidebar.git", "Toggle Source Control Sidebar", "View", null, "Ctrl+Shift+G", true, () => vm.ToggleActivityTab(SidebarTab.Git)),
            new("view.sidebar.db", "Toggle Database Navigator", "View", null, "Ctrl+Shift+D", true, () => vm.ToggleActivityTab(SidebarTab.Database)),
            new("view.pane.text", "Toggle Code Editor Pane", "View", null, "Ctrl+1", true, vm.ToggleTextPane),
            new("view.pane.preview", "Toggle Preview Pane", "View", null, "Ctrl+2", true, vm.ToggleDiagramPane),
            new("view.pane.inspector", "Toggle Inspector Pane", "View", null, "Ctrl+3", true, vm.ToggleParamsPane),
            new("view.fullscreen", "Toggle Whole Screen Diagram", "View", null, "F11", vm.HasActiveDocument, vm.ToggleDiagramFullScreen),
            new("view.placement", "Toggle Preview Beside / Below", "View", null, null, true, vm.ToggleDiagramPlacement),
            new("view.theme.cycle", "Cycle Appearance Theme", "View", null, "Ctrl+Alt+T", true, vm.ToggleAppearanceTheme),
            new("view.theme.light", "Set Theme: Light", "View", null, null, true, () => vm.SetAppearanceTheme(StudioAppearanceTheme.Light)),
            new("view.theme.dark", "Set Theme: Dark", "View", null, null, true, () => vm.SetAppearanceTheme(StudioAppearanceTheme.Dark)),
            new("view.theme.system", "Set Theme: System", "View", null, null, true, () => vm.SetAppearanceTheme(StudioAppearanceTheme.System)),
            new("compare.file", "Compare with File\u2026", "Compare", null, "Ctrl+Alt+Shift+D", vm.HasActiveDocument && vm.DocumentMode.SupportsCompareMode(), vm.OpenCompareFilePanel),
            new("compare.gitHead", "Compare with Git HEAD", "Compare", null, "Ctrl+Alt+D", vm.CanCompareActiveWithGitHead, vm.CompareActiveWithGitHead),
            new("compare.saved", "Compare Unsaved vs. Saved on Disk", "Compare", null, null, vm.CanCompareSavedOnDisk, vm.StartCompareWithSavedOnDisk),
            new("compare.paste", "Compare with Pasted Code\u2026", "Compare", null, null, vm.HasActiveDocument && vm.DocumentMode.SupportsCompareMode(), vm.OpenCompareSnapshotDialog),
            new("compare.snapshot", "Capture Snapshot as Base", "Compare", null, null, vm.HasActiveDocument && vm.DocumentMode.SupportsCompareMode(), vm.CaptureSnapshotAndCompare),
            new("git.refresh", "Git: Refresh Status", "Git", null, null, vm.IsGitRepository, () => vm.RefreshGitStatus()),
            new("git.stageAll", "Git: Stage All Changes", "Git", null, null, vm.IsGitRepository, vm.GitStageAll),
            new("git.push", "Git: Push to Remote", "Git", null, null, vm.CanGitPush, vm.GitPush),
            new("git.pull", "Git: Pull from Remote", "Git", null, null, vm.IsGitRepository && vm.GitSnapshot.HasRemote, vm.GitPull),
            new("db.importEF", "Import EF Core Migrations to SQL\u2026", "Database", null, null, true, vm.ImportEfMigrationsDialog),
            new("db.diffPG", "Diff Active SQL vs. Live PostgreSQL DB", "Database", null, null, vm.DocumentMode == DiagramDocumentMode.SqlDdl, () => _ = vm.DiffActiveSqlAgainstPgDatabaseAsync()),
            new("db.erPG", "Visualize Active PostgreSQL DB as ER Diagram", "Database", null, null, vm.PgDockerStatus.ContainerRunning, () => _ = vm.VisualizePgSchemaAsErAsync(vm.PgSelectedDatabase)),
            new("lint.open", "Open Workspace Lint Diagnostics\u2026", "Diagnostics", null, "Ctrl+Shift+I", vm.WorkspaceFolderPath is not null, vm.RequestLintDiagnostics),
            new("lint.run", "Run Workspace Lint Now", "Diagnostics", null, null, vm.WorkspaceFolderPath is not null, () => vm.RunWorkspaceLint(silent: false)),
            new("lint.config", "Create / Open .topograph.json Config", "Diagnostics", null, null, vm.WorkspaceFolderPath is not null, vm.CreateOrOpenTopographConfig),
            new("export.copyJPEG", "Copy Diagram as High-Res JPEG", "Export", null, "Ctrl+Shift+C", vm.HasActiveDocument && vm.DocumentMode.IsDiagramFormat(), () => _ = vm.CopyJpegToClipboardAsync()),
            new("export.jpeg", "Export High-Res JPEG\u2026", "Export", null, "Ctrl+Shift+E", vm.HasActiveDocument && vm.DocumentMode.IsDiagramFormat(), vm.OpenExportJpegSheet),
            new("export.png", "Export PNG (2x)\u2026", "Export", null, null, vm.HasActiveDocument && vm.DocumentMode.IsDiagramFormat(), () => _ = vm.ExportPngWithDialogAsync()),
            new("export.svg", "Export Vector SVG\u2026", "Export", null, null, vm.HasActiveDocument && vm.DocumentMode.IsDiagramFormat(), () => _ = vm.ExportSvgWithDialogAsync()),
            new("export.mdPdf", "Export Markdown as PDF\u2026", "Export", null, null, vm.HasActiveDocument && vm.DocumentMode == DiagramDocumentMode.Markdown, vm.RequestExportMarkdownPdf),
            new("export.mdHtml", "Export Markdown as Standalone HTML\u2026", "Export", null, null, vm.HasActiveDocument && vm.DocumentMode == DiagramDocumentMode.Markdown, vm.RequestExportMarkdownHtml),
            new("help.manual", "Open Topograph Manual", "Help", null, "F1", true, () => vm.RequestOpenManual(null)),
            new("help.shortcuts", "Show Keyboard Shortcuts", "Help", null, "Ctrl+/", true, vm.RequestOpenShortcuts),
            new("help.settings", "Open Settings\u2026", "Help", null, "Ctrl+,", true, vm.OpenSettings)
        ]);

        if (vm.HasActiveDocument && vm.DocumentMode == DiagramDocumentMode.PlantUML)
        {
            cmds.Add(new("puml.applyDesignCode", "PlantUML: Apply Workspace Design Code", "PlantUML", null, null, true, vm.ApplyWorkspaceDesignCodeToActive));
            cmds.Add(new("puml.copyStandalone", "PlantUML: Copy Standalone Source", "PlantUML", null, null, true, vm.CopyStandalonePlantUml));
        }
        if (vm.CurrentFilePath is { } activePath && vm.CanPromoteToModule(activePath))
        {
            cmds.Add(new("workbench.promote", "Workbench: Promote Sandbox File to Module\u2026", "Workbench", null, null, true, () => vm.RequestOpenPromoteSandbox(activePath)));
            if (vm.CanCompareActiveWithModuleBaseline)
                cmds.Add(new("workbench.compareBaseline", "Workbench: Compare Sandbox vs. Module Baseline", "Workbench", null, null, true, () => vm.CompareWithModuleBaseline(activePath)));
        }
        if (vm.WorkspaceFolderPath is not null && vm.CurrentFilePath is { } pinPath)
        {
            bool isPinned = vm.IsPinned(pinPath);
            cmds.Add(new("workbench.pin", isPinned ? "Workbench: Unpin Active File" : "Workbench: Pin Active File", "Workbench", null, null, true, () => vm.TogglePinned(pinPath)));
        }
        if (vm.WorkspaceFolderPath is not null)
            cmds.Add(new("workbench.impactMap", "Workspace: Open Impact Map\u2026", "Workbench", null, null, true, vm.RequestOpenImpactMap));
        if (vm.IsGitRepository && vm.CurrentFilePath is not null)
            cmds.Add(new("git.provenance", "Git: Inspect Exact File Provenance", "Git", null, null, true, vm.RequestOpenGitProvenance));
        if (vm.HasActiveDocument && vm.DocumentMode == DiagramDocumentMode.Swagger)
            cmds.Add(new("bridge.openapiToPuml", "OpenAPI: Generate PlantUML Overview", "Bridge", null, null, true, vm.ConvertActiveOpenApiToPlantUml));

        if (vm.IsCompareModeActive)
        {
            cmds.Add(new("compare.exportMD", "Compare: Export Report as Markdown\u2026", "Compare", null, null, true, () =>
            {
                var dlg = new Microsoft.Win32.SaveFileDialog { Title = "Export Compare Report (Markdown)", Filter = "Markdown (*.md)|*.md", DefaultExt = ".md", FileName = "compare-report.md" };
                if (dlg.ShowDialog() == true) vm.ExportCompareReport(dlg.FileName, asHtml: false);
            }));
            cmds.Add(new("compare.exportHTML", "Compare: Export Report as HTML\u2026", "Compare", null, null, true, () =>
            {
                var dlg = new Microsoft.Win32.SaveFileDialog { Title = "Export Compare Report (HTML)", Filter = "HTML (*.html)|*.html", DefaultExt = ".html", FileName = "compare-report.html" };
                if (dlg.ShowDialog() == true) vm.ExportCompareReport(dlg.FileName, asHtml: true);
            }));
            cmds.Add(new("compare.swap", "Swap Compare Base \u2194 Target", "Compare", null, null, true, vm.SwapCompareSides));
            cmds.Add(new("compare.exit", "Exit Compare Mode", "Compare", null, null, true, vm.ExitCompareMode));
            if (vm.CompareDocumentMode == DiagramDocumentMode.SqlDdl && !string.IsNullOrWhiteSpace(vm.CompareGeneratedMigrationSql))
                cmds.Add(new("compare.migrationSQL", "Open Generated ALTER Migration SQL", "Compare", null, null, true, vm.OpenCompareMigrationSql));
        }

        return cmds;
    }

    private void ApplyFilter(string query)
    {
        var needle = (query ?? string.Empty).Trim().ToLowerInvariant();
        var enabled = _allCommands.Where(c => c.IsEnabled);
        if (needle.Length == 0)
        {
            _filtered = enabled.ToList();
        }
        else
        {
            _filtered = enabled
                .Select(cmd => (Cmd: cmd, Score: Score(cmd, needle)))
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .ThenBy(x => x.Cmd.Title, StringComparer.OrdinalIgnoreCase)
                .Select(x => x.Cmd)
                .ToList();
        }

        CommandsList.ItemsSource = _filtered;
        if (_filtered.Count > 0) CommandsList.SelectedIndex = 0;
    }

    private static int Score(PaletteCommandItem cmd, string needle)
    {
        var title = cmd.Title.ToLowerInvariant();
        if (title == needle) return 1000;
        if (title.StartsWith(needle, StringComparison.Ordinal)) return 600;
        if (title.Contains(needle, StringComparison.Ordinal)) return 350;
        if (cmd.Category.Contains(needle, StringComparison.OrdinalIgnoreCase)) return 180;
        if (cmd.Subtitle is not null && cmd.Subtitle.Contains(needle, StringComparison.OrdinalIgnoreCase)) return 180;
        return FuzzyScore(needle, title);
    }

    private static int FuzzyScore(string needle, string haystack)
    {
        int idx = 0, score = 0;
        foreach (char ch in needle)
        {
            int found = haystack.IndexOf(ch, idx);
            if (found < 0) return 0;
            score += found == idx ? 6 : 2;
            idx = found + 1;
        }
        return score;
    }

    private void ExecuteCommand(PaletteCommandItem cmd)
    {
        Close();
        Application.Current?.Dispatcher.BeginInvoke(cmd.Perform);
    }

    private void OnQueryTextChanged(object sender, TextChangedEventArgs e) => ApplyFilter(QueryBox.Text);

    private void OnQueryPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        else if (e.Key == Key.Down && _filtered.Count > 0)
        {
            CommandsList.SelectedIndex = Math.Min(CommandsList.SelectedIndex + 1, _filtered.Count - 1);
            CommandsList.ScrollIntoView(CommandsList.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == Key.Up && _filtered.Count > 0)
        {
            CommandsList.SelectedIndex = Math.Max(CommandsList.SelectedIndex - 1, 0);
            CommandsList.ScrollIntoView(CommandsList.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && CommandsList.SelectedItem is PaletteCommandItem item)
        {
            ExecuteCommand(item);
            e.Handled = true;
        }
    }

    private void OnListPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        else if (e.Key == Key.Enter && CommandsList.SelectedItem is PaletteCommandItem item)
        {
            ExecuteCommand(item);
            e.Handled = true;
        }
    }

    private void OnCommandDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (CommandsList.SelectedItem is PaletteCommandItem item)
            ExecuteCommand(item);
    }
}
