using System.Windows;
using System.Windows.Controls;
using Topograph.App.Theme;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Windows;

public partial class SettingsWindow : Window
{
    private readonly StudioViewModel _vm;
    private readonly WorkspaceFileTypeFilter[] _filters = Enum.GetValues<WorkspaceFileTypeFilter>();
    private bool _isRefreshing;

    public SettingsWindow(StudioViewModel vm)
    {
        _vm = vm;
        InitializeComponent();

        foreach (var filter in _filters)
        {
            ExplorerFilterCombo.Items.Add(filter.DisplayName());
        }

        _vm.PropertyChanged += OnViewModelPropertyChanged;
        Closed += (_, _) => _vm.PropertyChanged -= OnViewModelPropertyChanged;

        Loaded += (_, _) =>
        {
            WindowsChromeHelper.ApplyTitleBarTheme(this, _vm.AppearanceTheme);
            RefreshControls();
        };
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(StudioViewModel.AppearanceTheme)
            or nameof(StudioViewModel.CanvasBackdrop)
            or nameof(StudioViewModel.ExplorerViewMode)
            or nameof(StudioViewModel.ExplorerFileTypeFilter)
            or nameof(StudioViewModel.WhiteboardSnapToGrid))
        {
            Dispatcher.Invoke(() =>
            {
                WindowsChromeHelper.ApplyTitleBarTheme(this, _vm.AppearanceTheme);
                RefreshControls();
            });
        }
    }

    private void RefreshControls()
    {
        _isRefreshing = true;

        ThemeSystemBtn.SetResourceReference(StyleProperty, _vm.AppearanceTheme == StudioAppearanceTheme.System ? "AccentButtonStyle" : "BlueprintButtonStyle");
        ThemeLightBtn.SetResourceReference(StyleProperty, _vm.AppearanceTheme == StudioAppearanceTheme.Light ? "AccentButtonStyle" : "BlueprintButtonStyle");
        ThemeDarkBtn.SetResourceReference(StyleProperty, _vm.AppearanceTheme == StudioAppearanceTheme.Dark ? "AccentButtonStyle" : "BlueprintButtonStyle");

        BackdropLightBtn.SetResourceReference(StyleProperty, _vm.CanvasBackdrop == CanvasBackdrop.Light ? "AccentButtonStyle" : "BlueprintButtonStyle");
        BackdropGridBtn.SetResourceReference(StyleProperty, _vm.CanvasBackdrop == CanvasBackdrop.Grid ? "AccentButtonStyle" : "BlueprintButtonStyle");
        BackdropDarkBtn.SetResourceReference(StyleProperty, _vm.CanvasBackdrop == CanvasBackdrop.Dark ? "AccentButtonStyle" : "BlueprintButtonStyle");

        ExplorerViewCombo.SelectedIndex = _vm.ExplorerViewMode == ExplorerViewMode.Extended ? 1 : 0;
        int filterIdx = Array.IndexOf(_filters, _vm.ExplorerFileTypeFilter);
        ExplorerFilterCombo.SelectedIndex = filterIdx >= 0 ? filterIdx : 0;

        WhiteboardSnapCheck.IsChecked = _vm.WhiteboardSnapToGrid;

        var pg = _vm.PgDockerConfig;
        PgContainerBox.Text = pg.ContainerName;
        PgPortBox.Text = pg.Port.ToString();
        PgUserBox.Text = pg.User;
        PgDatabaseBox.Text = pg.Database;
        PgSandboxBox.Text = pg.SandboxDirectory;
        PgStatusText.Text = _vm.PgDockerStatus.Message;

        var diag = PlantUmlRenderService.GetRuntimeDiagnostics();
        SetDiagRow(JavaStatusBadge, JavaResolvedText, diag.JavaPath, required: true);
        SetDiagRow(JarStatusBadge, JarResolvedText, diag.PlantUmlJarPath, required: true);
        SetDiagRow(DotStatusBadge, DotResolvedText, diag.GraphvizDotPath, required: false);

        _isRefreshing = false;
    }

    private static void SetDiagRow(TextBlock badge, TextBlock pathText, string? resolved, bool required)
    {
        if (!string.IsNullOrWhiteSpace(resolved))
        {
            badge.Text = "OK";
            badge.SetResourceReference(TextBlock.ForegroundProperty, "AccentNominalBrush");
            pathText.Text = resolved;
            pathText.ToolTip = resolved;
        }
        else
        {
            badge.Text = required ? "MISSING" : "OPTIONAL";
            badge.SetResourceReference(TextBlock.ForegroundProperty, required ? "AccentDangerBrush" : "AccentAmberBrush");
            pathText.Text = required ? "Not found" : "Not found (some layouts use Graphviz dot)";
            pathText.ToolTip = null;
        }
    }

    private void OnDoneClick(object sender, RoutedEventArgs e) => Close();
    private void OnThemeSystemClick(object sender, RoutedEventArgs e) => _vm.SetAppearanceTheme(StudioAppearanceTheme.System);
    private void OnThemeLightClick(object sender, RoutedEventArgs e) => _vm.SetAppearanceTheme(StudioAppearanceTheme.Light);
    private void OnThemeDarkClick(object sender, RoutedEventArgs e) => _vm.SetAppearanceTheme(StudioAppearanceTheme.Dark);
    private void OnBackdropLightClick(object sender, RoutedEventArgs e) => _vm.CanvasBackdrop = CanvasBackdrop.Light;
    private void OnBackdropGridClick(object sender, RoutedEventArgs e) => _vm.CanvasBackdrop = CanvasBackdrop.Grid;
    private void OnBackdropDarkClick(object sender, RoutedEventArgs e) => _vm.CanvasBackdrop = CanvasBackdrop.Dark;

    private void OnExplorerViewChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isRefreshing) return;
        _vm.ExplorerViewMode = ExplorerViewCombo.SelectedIndex == 1 ? ExplorerViewMode.Extended : ExplorerViewMode.Compact;
    }

    private void OnExplorerFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isRefreshing) return;
        int idx = ExplorerFilterCombo.SelectedIndex;
        if (idx >= 0 && idx < _filters.Length)
        {
            _vm.ExplorerFileTypeFilter = _filters[idx];
        }
    }

    private void OnSnapChanged(object sender, RoutedEventArgs e)
    {
        if (_isRefreshing) return;
        _vm.WhiteboardSnapToGrid = WhiteboardSnapCheck.IsChecked == true;
    }

    private async void OnSavePgSettingsClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var cfg = _vm.PgDockerConfig.Clone();
            if (!string.IsNullOrWhiteSpace(PgContainerBox.Text)) cfg.ContainerName = PgContainerBox.Text.Trim();
            if (int.TryParse(PgPortBox.Text.Trim(), out int port) && port is >= 1 and <= 65535) cfg.Port = port;
            if (!string.IsNullOrWhiteSpace(PgUserBox.Text)) cfg.User = PgUserBox.Text.Trim();
            if (!string.IsNullOrWhiteSpace(PgDatabaseBox.Text)) cfg.Database = PgDatabaseBox.Text.Trim();
            if (!string.IsNullOrWhiteSpace(PgSandboxBox.Text)) cfg.SandboxDirectory = PgSandboxBox.Text.Trim();
            _vm.SavePgDockerSettings(cfg);
            PgStatusText.Text = "Checking Docker…";
            await _vm.RefreshPgDockerStatusAsync();
            _ = Dispatcher.BeginInvoke(() =>
            {
                if (IsLoaded)
                    PgStatusText.Text = _vm.PgDockerStatus.Message;
            });
        }
        catch (Exception ex)
        {
            _ = Dispatcher.BeginInvoke(() =>
            {
                if (IsLoaded)
                    PgStatusText.Text = $"Docker check failed: {ex.Message}";
            });
        }
    }
}
