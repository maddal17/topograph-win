using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class DatabaseNavigatorSidebarControl : UserControl
{
    private StudioViewModel? _vm;
    private bool _suppressDbCombo;

    public event Action? OpenSettingsRequested;

    public DatabaseNavigatorSidebarControl()
    {
        InitializeComponent();
    }

    public void Bind(StudioViewModel viewModel)
    {
        _vm = viewModel;
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(StudioViewModel.PgDockerStatus)
                or nameof(StudioViewModel.PgSelectedDatabase)
                or nameof(StudioViewModel.PgActiveCatalog)
                or nameof(StudioViewModel.PgDockerConfig)
                or nameof(StudioViewModel.PgMigrationProfiles)
                or nameof(StudioViewModel.IsPgRunningQuery))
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
        var st = _vm.PgDockerStatus;

        if (st.ContainerRunning)
        {
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentNominalBrush");
            StatusTitleText.Text = $"Running (:{_vm.PgDockerConfig.Port})";
            StartStopBtn.Content = "Stop PG";
            StartStopBtn.IsEnabled = true;
        }
        else if (st.DaemonRunning)
        {
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentAmberBrush");
            StatusTitleText.Text = "Container Stopped";
            StartStopBtn.Content = "Start PG";
            StartStopBtn.IsEnabled = true;
        }
        else if (st.DockerInstalled)
        {
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentDangerBrush");
            StatusTitleText.Text = "Daemon Offline";
            StartStopBtn.Content = "Retry";
            StartStopBtn.IsEnabled = true;
        }
        else
        {
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "TertiaryTextBrush");
            StatusTitleText.Text = "Docker Not Installed";
            StartStopBtn.Content = "Check";
            StartStopBtn.IsEnabled = true;
        }
        StatusDetailText.Text = st.Message;

        _suppressDbCombo = true;
        DatabaseCombo.Items.Clear();
        foreach (var db in st.Databases)
            DatabaseCombo.Items.Add(db);
        DatabaseCombo.Text = _vm.PgSelectedDatabase;
        _suppressDbCombo = false;

        var cat = _vm.PgActiveCatalog;
        if (cat is not null && cat.Schemas.Count > 0)
        {
            CatalogEmptyText.Visibility = Visibility.Collapsed;
            SchemaTree.Visibility = Visibility.Visible;
            CatalogSummaryText.Text = $"{cat.TableCount} tables";
            BuildSchemaTree(cat);
        }
        else
        {
            CatalogEmptyText.Visibility = Visibility.Visible;
            SchemaTree.Visibility = Visibility.Collapsed;
            CatalogSummaryText.Text = string.Empty;
        }

        ProfilesHost.Children.Clear();
        if (_vm.PgMigrationProfiles.Count > 0)
        {
            var heading = new TextBlock
            {
                Text = "DISCOVERED SNAPSHOTS",
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontWeight = FontWeights.Bold,
                FontSize = 9.5,
                Margin = new Thickness(0, 6, 0, 4)
            };
            heading.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
            ProfilesHost.Children.Add(heading);

            foreach (var p in _vm.PgMigrationProfiles.Take(8))
            {
                var btn = new Button
                {
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(7, 4, 7, 4),
                    Margin = new Thickness(0, 0, 0, 4),
                    ToolTip = p.SourcePath
                };
                btn.SetResourceReference(StyleProperty, "BlueprintButtonStyle");
                var sp = new StackPanel();
                var nameTb = new TextBlock { Text = p.Name, FontSize = 11, FontWeight = FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis };
                nameTb.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
                var subTb = new TextBlock { Text = $"→ DB: {p.Database}", FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 9.5 };
                subTb.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
                sp.Children.Add(nameTb);
                sp.Children.Add(subTb);
                btn.Content = sp;
                var captured = p;
                btn.Click += (_, _) => _vm.ImportEfMigrationProfile(captured);
                var ctx = new ContextMenu();
                var openEr = new MenuItem { Header = "Open DDL in ER Diagram" };
                openEr.Click += (_, _) => _vm.ImportEfMigrationProfile(captured);
                var diffLive = new MenuItem { Header = $"Diff vs. Live PG DB ({captured.Database})" };
                diffLive.Click += async (_, _) => await _vm.DiffEfProfileAgainstPgDatabaseAsync(captured);
                ctx.Items.Add(openEr);
                ctx.Items.Add(diffLive);
                btn.ContextMenu = ctx;
                ProfilesHost.Children.Add(btn);
            }
        }
    }

    private void BuildSchemaTree(PgDatabaseCatalog catalog)
    {
        SchemaTree.Items.Clear();
        foreach (var schema in catalog.Schemas)
        {
            var schemaItem = new TreeViewItem
            {
                Header = $"{schema.Name} ({schema.Tables.Count})",
                IsExpanded = true,
                Tag = schema
            };
            var schemaMenu = new ContextMenu();
            var capturedDb = catalog.Database;
            var capturedSchema = schema.Name;
            var visSchema = new MenuItem { Header = "Visualize Schema as ER Diagram" };
            visSchema.Click += async (_, _) => await _vm!.VisualizePgSchemaAsErAsync(capturedDb, capturedSchema);
            var diffSchema = new MenuItem { Header = "Diff Active SQL vs. Schema" };
            diffSchema.Click += async (_, _) => await _vm!.DiffActiveSqlAgainstPgDatabaseAsync(capturedDb, capturedSchema);
            schemaMenu.Items.Add(visSchema);
            schemaMenu.Items.Add(diffSchema);
            schemaItem.ContextMenu = schemaMenu;
            schemaItem.SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
            foreach (var tbl in schema.Tables)
            {
                var tblItem = new TreeViewItem
                {
                    Header = $"{tbl.Name} [{tbl.TableType}]",
                    Tag = tbl
                };
                tblItem.SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
                foreach (var col in tbl.Columns)
                {
                    var pkBadge = col.IsPrimaryKey ? " PK" : string.Empty;
                    var fkBadge = col.ForeignKeyTarget is not null ? $" FK→{col.ForeignKeyTarget}" : string.Empty;
                    var colItem = new TreeViewItem
                    {
                        Header = $"{col.Name} : {col.DataType}{pkBadge}{fkBadge}",
                        Tag = col
                    };
                    colItem.SetResourceReference(ForegroundProperty, "SecondaryTextBrush");
                    tblItem.Items.Add(colItem);
                }
                schemaItem.Items.Add(tblItem);
            }
            SchemaTree.Items.Add(schemaItem);
        }
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        try
        {
            _vm.ReloadLocalPgProfiles();
            await _vm.RefreshPgDockerStatusAsync();
        }
        catch (Exception ex)
        {
            _vm.ShowTransientStatus($"PG refresh failed: {ex.Message}", isWarning: true);
        }
    }

    private async void OnStartStopClick(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        try
        {
            if (_vm.PgDockerStatus.ContainerRunning)
                await _vm.StopPgDockerAsync();
            else if (_vm.PgDockerStatus.DaemonRunning)
                await _vm.StartPgDockerAsync();
            else
                await _vm.RefreshPgDockerStatusAsync();
        }
        catch (Exception ex)
        {
            _vm.ShowTransientStatus($"PG action failed: {ex.Message}", isWarning: true);
        }
    }

    private void OnNewSqlConsoleClick(object sender, RoutedEventArgs e) => _vm?.CreateBlankSqlConsole();
    private async void OnLoadSchemaClick(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        try
        {
            if (!string.IsNullOrWhiteSpace(DatabaseCombo.Text))
                _vm.PgSelectedDatabase = DatabaseCombo.Text.Trim();
            await _vm.RefreshPgCatalogAsync();
        }
        catch (Exception ex)
        {
            _vm.ShowTransientStatus($"Schema load failed: {ex.Message}", isWarning: true);
        }
    }

    private void OnDatabaseSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressDbCombo || _vm is null) return;
        if (DatabaseCombo.SelectedItem is string db && !string.IsNullOrWhiteSpace(db))
            _vm.PgSelectedDatabase = db;
    }

    private void OnSchemaTreeDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm is null) return;
        if (SchemaTree.SelectedItem is TreeViewItem { Tag: PgTableNode tbl })
            _vm.InsertTextInEditor(tbl.QualifiedName);
        else if (SchemaTree.SelectedItem is TreeViewItem { Tag: PgColumnNode col })
            _vm.InsertTextInEditor(PgSqlStatementHelper.QuoteIdent(col.Name));
    }

    private void OnImportEfClick(object sender, RoutedEventArgs e) => _vm?.ImportEfMigrationsDialog();
    private void OnOpenSettingsClick(object sender, RoutedEventArgs e) => OpenSettingsRequested?.Invoke();

    private async void OnVisualizeDbAsErClick(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        try
        {
            var db = !string.IsNullOrWhiteSpace(DatabaseCombo.Text) ? DatabaseCombo.Text.Trim() : _vm.PgSelectedDatabase;
            await _vm.VisualizePgSchemaAsErAsync(db);
        }
        catch (Exception ex)
        {
            _vm.ShowTransientStatus($"ER visualization failed: {ex.Message}", isWarning: true);
        }
    }

    private async void OnDiffDbVsActiveSqlClick(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        try
        {
            var db = !string.IsNullOrWhiteSpace(DatabaseCombo.Text) ? DatabaseCombo.Text.Trim() : _vm.PgSelectedDatabase;
            await _vm.DiffActiveSqlAgainstPgDatabaseAsync(db);
        }
        catch (Exception ex)
        {
            _vm.ShowTransientStatus($"PG schema diff failed: {ex.Message}", isWarning: true);
        }
    }
}
