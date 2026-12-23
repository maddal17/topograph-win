using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Topograph.App.Controls;
using Topograph.App.Theme;
using Topograph.App.ViewModels;

namespace Topograph.App.Windows;

public partial class WorkspaceImpactMapWindow : Window
{
    private const string VirtualHost = "impact.topograph.local";
    private readonly StudioViewModel _vm;
    private bool _isLoaded;

    public WorkspaceImpactMapWindow(StudioViewModel viewModel)
    {
        InitializeComponent();
        _vm = viewModel;
        _vm.PropertyChanged += OnVmPropertyChanged;
        Loaded += OnLoaded;
        Closed += (_, _) =>
        {
            _vm.PropertyChanged -= OnVmPropertyChanged;
            _isLoaded = false;
            try { WebView.Dispose(); } catch { }
        };
    }

    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StudioViewModel.ImpactGraphJson) && _isLoaded)
        {
            Dispatcher.BeginInvoke(PushGraph);
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var env = await WebView2Host.GetEnvironmentAsync();
            await WebView.EnsureCoreWebView2Async(env);
            WebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            WebView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;
            WebView.NavigationCompleted += (_, _) =>
            {
                _isLoaded = true;
                PushGraph();
            };

            var resDir = Path.Combine(AppContext.BaseDirectory, "Resources", "impact");
            if (Directory.Exists(resDir))
            {
                WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    VirtualHost,
                    resDir,
                    CoreWebView2HostResourceAccessKind.Allow);
            }
            WebView.Source = new Uri($"https://{VirtualHost}/impact.html");
            await _vm.RefreshImpactMapAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to open Impact Map: {ex.Message}", "Impact Map Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void PushGraph()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        bool isDark = _vm.AppearanceTheme.IsEffectivelyDark();
        var encoded = JsonSerializer.Serialize(_vm.ImpactGraphJson);
        _ = WebView.ExecuteScriptAsync($"window.setImpactGraph && window.setImpactGraph({encoded}, {(isDark ? "true" : "false")});");
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("type", out var tEl) && tEl.GetString() == "openNode"
                && root.TryGetProperty("payload", out var pEl)
                && pEl.TryGetProperty("relativePath", out var relEl)
                && relEl.GetString() is { Length: > 0 } rel
                && _vm.WorkspaceFolderPath is { } wsPath)
            {
                var full = Path.GetFullPath(Path.Combine(wsPath, rel.Replace('/', Path.DirectorySeparatorChar)));
                if (File.Exists(full))
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        _vm.OpenFile(full, asPreview: false);
                        Close();
                    });
                }
            }
        }
        catch { }
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e) => await _vm.RefreshImpactMapAsync();
    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
