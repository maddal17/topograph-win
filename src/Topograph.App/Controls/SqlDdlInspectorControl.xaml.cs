using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class SqlDdlInspectorControl : UserControl
{
    private StudioViewModel? _vm;
    private bool _isRefreshing;

    public SqlDdlInspectorControl()
    {
        InitializeComponent();
    }

    public void Bind(StudioViewModel viewModel)
    {
        _vm = viewModel;
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(StudioViewModel.SqlDdlInspectorState)
                or nameof(StudioViewModel.SqlDdlSyntax)
                or nameof(StudioViewModel.SqlDdlDialect)
                or nameof(StudioViewModel.SqlDdlTableCount)
                or nameof(StudioViewModel.SqlDdlRelationCount)
                or nameof(StudioViewModel.DiagramPixelWidth)
                or nameof(StudioViewModel.DiagramPixelHeight)
                or nameof(StudioViewModel.ZoomPercent)
                or nameof(StudioViewModel.DocumentMode))
            {
                RunOnUi(RefreshUI);
            }
        };
        RefreshUI();
    }

    private void RunOnUi(Action action)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
        if (Dispatcher.CheckAccess()) action();
        else Dispatcher.BeginInvoke(action);
    }

    public void RefreshUI()
    {
        if (_vm is null) return;
        _isRefreshing = true;
        try
        {
            var s = _vm.SqlDdlInspectorState;
            SyntaxBadgeText.Text = _vm.SqlDdlSyntax == SqlSchemaSyntax.Dbml ? "DBML" : _vm.SqlDdlDialect.ShortLabel();
            InspectorHost.Children.Clear();

            // 1. Schema Summary & Syntax / Dialect
            var summary = new StackPanel();
            summary.Children.Add(MakeStatRow("Tables", _vm.SqlDdlTableCount.ToString(CultureInfo.InvariantCulture)));
            summary.Children.Add(MakeStatRow("Relations", _vm.SqlDdlRelationCount.ToString(CultureInfo.InvariantCulture)));
            summary.Children.Add(MakeStatRow("Enums", s.EnumCount.ToString(CultureInfo.InvariantCulture)));
            summary.Children.Add(MakeStatRow("Zoom", $"{_vm.ZoomPercent}%"));

            var syntaxCombo = new ComboBox { Margin = new Thickness(0, 4, 0, 4), FontSize = 11.5 };
            foreach (var syn in Enum.GetValues<SqlSchemaSyntax>()) syntaxCombo.Items.Add(syn.DisplayName());
            syntaxCombo.SelectedIndex = (int)_vm.SqlDdlSyntax;
            syntaxCombo.SelectionChanged += (_, _) =>
            {
                if (_isRefreshing || syntaxCombo.SelectedIndex < 0) return;
                var next = (SqlSchemaSyntax)syntaxCombo.SelectedIndex;
                _vm.RunSqlDdlAction("setSyntax", new Dictionary<string, object?> { ["syntax"] = next.RawValue() });
            };
            summary.Children.Add(MakeLabeled("Syntax", syntaxCombo));

            var dialectCombo = new ComboBox { Margin = new Thickness(0, 2, 0, 2), FontSize = 11.5 };
            var dialects = Enum.GetValues<SqlDialect>();
            foreach (var d in dialects) dialectCombo.Items.Add(d.DisplayName());
            dialectCombo.SelectedIndex = Math.Max(0, Array.IndexOf(dialects, _vm.SqlDdlDialect));
            dialectCombo.SelectionChanged += (_, _) =>
            {
                if (_isRefreshing || dialectCombo.SelectedIndex < 0) return;
                var next = dialects[dialectCombo.SelectedIndex];
                _vm.RunSqlDdlAction("setDialect", new Dictionary<string, object?> { ["dialect"] = next.RawValue() });
            };
            summary.Children.Add(MakeLabeled("Dialect", dialectCombo));
            InspectorHost.Children.Add(MakeCard("SCHEMA OVERVIEW", summary));

            // 2. Canvas Actions
            var actions = new StackPanel();
            actions.Children.Add(MakeButtonRow(
                MakeBtn("+ Table", "AccentButtonStyle", () => _vm.RunSqlDdlAction("addTable")),
                MakeBtn("+ Enum", "BlueprintButtonStyle", () => _vm.RunSqlDdlAction("addEnum"))));
            actions.Children.Add(MakeButtonRow(
                MakeBtn("Auto Layout", "BlueprintButtonStyle", () => _vm.RunSqlDdlAction("autoLayout")),
                MakeBtn("Format", "BlueprintButtonStyle", () => _vm.RunSqlDdlAction("formatAndAutoName"))));
            actions.Children.Add(MakeButtonRow(
                MakeBtn("Composer…", "BlueprintButtonStyle", () => _vm.RunSqlDdlAction("openComposer")),
                MakeBtn("FK Wizard…", "BlueprintButtonStyle", () => _vm.RunSqlDdlAction("openFKWizard"))));
            actions.Children.Add(MakeButtonRow(
                MakeBtn("Copy SQL", "BlueprintButtonStyle", () => _ = _vm.CopyFormattedSqlToClipboardAsync()),
                MakeBtn("Copy DBML", "BlueprintButtonStyle", () => _ = _vm.CopyFormattedDbmlToClipboardAsync())));
            actions.Children.Add(MakeBtn("Open as PlantUML ER", "BlueprintButtonStyle", () => _vm.RunSqlDdlAction("openPlantUMLER"), marginBottom: 0));
            InspectorHost.Children.Add(MakeCard("DESIGNER ACTIONS", actions));

            // 2b. Local PG Docker Workbench & EF Core Extractor
            var pg = new StackPanel();
            var pgStatus = _vm.PgDockerStatus;
            var statusLbl = new TextBlock
            {
                Text = pgStatus.ContainerRunning
                    ? $"● Running (:{_vm.PgDockerConfig.Port}) — DB: {_vm.PgSelectedDatabase}"
                    : (pgStatus.DaemonRunning ? "● Container Stopped" : (pgStatus.DockerInstalled ? "● Docker Offline" : "● Docker Not Installed")),
                FontSize = 11,
                Margin = new Thickness(0, 0, 0, 6)
            };
            statusLbl.SetResourceReference(TextBlock.ForegroundProperty, pgStatus.ContainerRunning ? "AccentNominalBrush" : "SecondaryTextBrush");
            pg.Children.Add(statusLbl);
            pg.Children.Add(MakeButtonRow(
                MakeBtn(_vm.SqlWorkbenchMode == SqlWorkbenchViewMode.Console ? "ER Mode" : "SQL Console", "BlueprintButtonStyle", () =>
                {
                    _vm.SqlWorkbenchMode = _vm.SqlWorkbenchMode == SqlWorkbenchViewMode.Console
                        ? SqlWorkbenchViewMode.ErDiagram
                        : SqlWorkbenchViewMode.Console;
                    RefreshUI();
                }),
                MakeBtn("Run SQL", "AccentButtonStyle", () => _ = _vm.RunActiveSqlInPgDockerAsync(freshDatabase: false))));
            pg.Children.Add(MakeButtonRow(
                MakeBtn("Load Fresh DB", "BlueprintButtonStyle", () => _ = _vm.RunActiveSqlInPgDockerAsync(freshDatabase: true)),
                MakeBtn("Import EF…", "BlueprintButtonStyle", () => _vm.ImportEfMigrationsDialog())));
            InspectorHost.Children.Add(MakeCard("LOCAL PG DOCKER SANDBOX", pg));

            // 3. View Options
            var view = new StackPanel();
            view.Children.Add(MakeCheck("Show Column Types", s.Options.ShowTypes, v => _vm.RunSqlDdlAction("setViewOption", new Dictionary<string, object?> { ["showTypes"] = v })));
            view.Children.Add(MakeCheck("Show Constraints (PK/FK/NN)", s.Options.ShowConstraints, v => _vm.RunSqlDdlAction("setViewOption", new Dictionary<string, object?> { ["showConstraints"] = v })));
            view.Children.Add(MakeCheck("Show Indexes", s.Options.ShowIndexes, v => _vm.RunSqlDdlAction("setViewOption", new Dictionary<string, object?> { ["showIndexes"] = v })));
            view.Children.Add(MakeCheck("Show Enums", s.Options.ShowEnums, v => _vm.RunSqlDdlAction("setViewOption", new Dictionary<string, object?> { ["showEnums"] = v })));

            var routeCombo = new ComboBox { FontSize = 11.5, Margin = new Thickness(0, 4, 0, 0) };
            string[] routes = ["orthogonal", "curved", "straight"];
            foreach (var r in routes) routeCombo.Items.Add(char.ToUpper(r[0]) + r[1..]);
            routeCombo.SelectedIndex = Math.Max(0, Array.IndexOf(routes, s.Options.Routing.ToLowerInvariant()));
            routeCombo.SelectionChanged += (_, _) =>
            {
                if (_isRefreshing || routeCombo.SelectedIndex < 0) return;
                _vm.RunSqlDdlAction("setViewOption", new Dictionary<string, object?> { ["routing"] = routes[routeCombo.SelectedIndex] });
            };
            view.Children.Add(MakeLabeled("Routing", routeCombo));
            InspectorHost.Children.Add(MakeCard("DISPLAY OPTIONS", view));

            // 4. Contextual Selection Editor
            if (s.SelectedTable is { } tbl)
            {
                var tp = new StackPanel();
                tp.Children.Add(MakeEditableRow("Name", tbl.Name, val => _vm.RunSqlDdlAction("updateTable", new Dictionary<string, object?> { ["key"] = tbl.Key, ["name"] = val })));
                tp.Children.Add(MakeEditableRow("Schema", tbl.Schema, val => _vm.RunSqlDdlAction("updateTable", new Dictionary<string, object?> { ["key"] = tbl.Key, ["schema"] = val })));
                tp.Children.Add(MakeEditableRow("Group", tbl.Group, val => _vm.RunSqlDdlAction("updateTable", new Dictionary<string, object?> { ["key"] = tbl.Key, ["group"] = val })));
                tp.Children.Add(MakeEditableRow("Note", tbl.Note, val => _vm.RunSqlDdlAction("updateTable", new Dictionary<string, object?> { ["key"] = tbl.Key, ["note"] = val })));
                tp.Children.Add(MakeCheck("Collapsed", tbl.Collapsed, v => _vm.RunSqlDdlAction("updateTable", new Dictionary<string, object?> { ["key"] = tbl.Key, ["collapsed"] = v })));

                var colHeader = new TextBlock
                {
                    Text = $"Columns ({tbl.Columns.Count})",
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 11,
                    Margin = new Thickness(0, 6, 0, 4)
                };
                colHeader.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
                tp.Children.Add(colHeader);
                foreach (var c in tbl.Columns)
                {
                    var flags = (c.Pk ? "PK " : "") + (c.NotNull ? "NN " : "") + (c.Unique ? "UQ" : "");
                    var line = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                    var right = new TextBlock { Text = $"{c.Type} {flags}".Trim(), FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"), FontSize = 10 };
                    right.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
                    DockPanel.SetDock(right, Dock.Right);
                    line.Children.Add(right);
                    var left = new TextBlock { Text = c.Name, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
                    left.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
                    line.Children.Add(left);
                    tp.Children.Add(line);
                }

                tp.Children.Add(MakeButtonRow(
                    MakeBtn("+ Column", "AccentButtonStyle", () => _vm.RunSqlDdlAction("addColumn", new Dictionary<string, object?> { ["tableKey"] = tbl.Key, ["name"] = "new_column", ["type"] = "varchar(120)" })),
                    MakeBtn("Delete", "BlueprintButtonStyle", () => _vm.RunSqlDdlAction("deleteSelected"))));
                InspectorHost.Children.Add(MakeCard($"TABLE: {tbl.Name}", tp));
            }
            else if (s.SelectedRelation is { } rel)
            {
                var rp = new StackPanel();
                rp.Children.Add(MakeStatRow("From", $"{rel.FromTable} ({string.Join(", ", rel.FromColumns)})"));
                rp.Children.Add(MakeStatRow("To", $"{rel.ToTable} ({string.Join(", ", rel.ToColumns)})"));
                rp.Children.Add(MakeEditableRow("Name", rel.Name, val => _vm.RunSqlDdlAction("updateRelation", new Dictionary<string, object?> { ["id"] = rel.Id, ["name"] = val })));

                var cardCombo = new ComboBox { FontSize = 11.5 };
                string[] cards = ["n:1", "1:1", "1:n", "n:m"];
                foreach (var c in cards) cardCombo.Items.Add(c);
                cardCombo.SelectedIndex = Math.Max(0, Array.IndexOf(cards, rel.Cardinality));
                cardCombo.SelectionChanged += (_, _) =>
                {
                    if (_isRefreshing || cardCombo.SelectedIndex < 0) return;
                    _vm.RunSqlDdlAction("updateRelation", new Dictionary<string, object?> { ["id"] = rel.Id, ["cardinality"] = cards[cardCombo.SelectedIndex] });
                };
                rp.Children.Add(MakeLabeled("Cardinality", cardCombo));

                var onDelCombo = new ComboBox { FontSize = 11.5 };
                string[] actionsArr = ["NO ACTION", "CASCADE", "RESTRICT", "SET NULL", "SET DEFAULT"];
                foreach (var a in actionsArr) onDelCombo.Items.Add(a);
                onDelCombo.SelectedIndex = Math.Max(0, Array.IndexOf(actionsArr, rel.OnDelete.ToUpperInvariant()));
                onDelCombo.SelectionChanged += (_, _) =>
                {
                    if (_isRefreshing || onDelCombo.SelectedIndex < 0) return;
                    _vm.RunSqlDdlAction("updateRelation", new Dictionary<string, object?> { ["id"] = rel.Id, ["onDelete"] = actionsArr[onDelCombo.SelectedIndex] });
                };
                rp.Children.Add(MakeLabeled("ON DELETE", onDelCombo));
                rp.Children.Add(MakeBtn("Delete Relation", "BlueprintButtonStyle", () => _vm.RunSqlDdlAction("deleteRelation", new Dictionary<string, object?> { ["id"] = rel.Id }), marginBottom: 0));
                InspectorHost.Children.Add(MakeCard("SELECTED RELATION", rp));
            }
            else if (s.SelectedEnum is { } en)
            {
                var ep = new StackPanel();
                ep.Children.Add(MakeEditableRow("Name", en.Name, val => _vm.RunSqlDdlAction("updateEnum", new Dictionary<string, object?> { ["key"] = en.Key, ["name"] = val })));
                ep.Children.Add(MakeEditableRow("Values (csv)", string.Join(", ", en.Values), val =>
                {
                    var parsed = val.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    _vm.RunSqlDdlAction("updateEnum", new Dictionary<string, object?> { ["key"] = en.Key, ["values"] = parsed });
                }));
                ep.Children.Add(MakeBtn("Delete Enum", "BlueprintButtonStyle", () => _vm.RunSqlDdlAction("deleteSelected"), marginBottom: 0));
                InspectorHost.Children.Add(MakeCard($"ENUM: {en.Name}", ep));
            }

            // 5. Export Actions
            var exp = new StackPanel();
            exp.Children.Add(MakeButtonRow(
                MakeBtn("Fit to View", "BlueprintButtonStyle", () => _vm.ZoomToFit()),
                MakeBtn("Reset 100%", "BlueprintButtonStyle", () => _vm.ResetZoom())));
            exp.Children.Add(MakeButtonRow(
                MakeBtn("Export SVG…", "BlueprintButtonStyle", () => _ = _vm.ExportSvgWithDialogAsync()),
                MakeBtn("Export JPEG…", "AccentButtonStyle", () => _vm.OpenExportJpegSheet())));
            InspectorHost.Children.Add(MakeCard("VIEW & EXPORT", exp));
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private Border MakeCard(string title, UIElement content)
    {
        var stack = new StackPanel();
        var header = new TextBlock
        {
            Text = title,
            FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
            FontWeight = FontWeights.Bold,
            FontSize = 10.5,
            Margin = new Thickness(0, 0, 0, 8)
        };
        header.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        stack.Children.Add(header);
        stack.Children.Add(content);

        var border = new Border
        {
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 0, 0, 10),
            Child = stack
        };
        border.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        border.SetResourceReference(Border.BorderBrushProperty, "HairlineBrush");
        return border;
    }

    private static UIElement MakeStatRow(string label, string value)
    {
        var dock = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
        var valText = new TextBlock
        {
            Text = value,
            FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 11,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        valText.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
        DockPanel.SetDock(valText, Dock.Right);
        dock.Children.Add(valText);

        var lbl = new TextBlock { Text = label, FontSize = 11.5 };
        lbl.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        dock.Children.Add(lbl);
        return dock;
    }

    private static UIElement MakeLabeled(string label, FrameworkElement control)
    {
        var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var lbl = new TextBlock { Text = label, FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
        lbl.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        Grid.SetColumn(lbl, 0);
        Grid.SetColumn(control, 1);
        grid.Children.Add(lbl);
        grid.Children.Add(control);
        return grid;
    }

    private UIElement MakeEditableRow(string label, string initialValue, Action<string> onCommit)
    {
        var tb = new TextBox { Text = initialValue, FontSize = 11.5, Padding = new Thickness(5, 2, 5, 2) };
        tb.SetResourceReference(TextBox.BackgroundProperty, "ControlBgBrush");
        tb.SetResourceReference(TextBox.ForegroundProperty, "PrimaryTextBrush");
        tb.SetResourceReference(TextBox.BorderBrushProperty, "HairlineBrush");
        void Commit()
        {
            if (_isRefreshing) return;
            if (tb.Text != initialValue) onCommit(tb.Text);
        }
        tb.LostFocus += (_, _) => Commit();
        tb.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Commit(); };
        return MakeLabeled(label, tb);
    }

    private CheckBox MakeCheck(string label, bool isChecked, Action<bool> onToggle)
    {
        var cb = new CheckBox { Content = label, IsChecked = isChecked, FontSize = 11.5, Margin = new Thickness(0, 2, 0, 2) };
        cb.SetResourceReference(CheckBox.ForegroundProperty, "PrimaryTextBrush");
        cb.Checked += (_, _) => { if (!_isRefreshing) onToggle(true); };
        cb.Unchecked += (_, _) => { if (!_isRefreshing) onToggle(false); };
        return cb;
    }

    private static Button MakeBtn(string text, string styleKey, Action onClick, double marginBottom = 6)
    {
        var btn = new Button { Content = text, FontSize = 11, Margin = new Thickness(0, 0, 0, marginBottom), Padding = new Thickness(8, 4, 8, 4) };
        btn.SetResourceReference(StyleProperty, styleKey);
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static Grid MakeButtonRow(Button left, Button right)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 2);
        g.Children.Add(left);
        g.Children.Add(right);
        return g;
    }
}
