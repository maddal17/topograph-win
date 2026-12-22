using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class DiagramPreviewControl : UserControl
{
    private const string VirtualHost = "topograph-plantuml.local";
    private bool _isInitialized;
    private bool _isLoaded;
    private string _lastSvg = string.Empty;
    private int _lastZoom = 100;
    private CanvasBackdrop _lastBackdrop = CanvasBackdrop.Grid;
    private bool _hasInitializedNonces;
    private Guid _lastZoomFitNonce;
    private Guid _lastReloadNonce;

    private string _pendingSvg = string.Empty;
    private int _pendingZoom = 100;
    private CanvasBackdrop _pendingBackdrop = CanvasBackdrop.Grid;

    public Func<DiagramHitContext, DiagramSourceLocation?>? ResolveHit { get; set; }
    public event Action<DiagramSourceLocation>? NavigateToLocationRequested;
    public event Action? ReloadRequested;
    public event Action? ZoomToFitRequested;
    public event Action? ResetZoomRequested;
    public event Action? CopyJpegRequested;
    public event Action? ExportJpegRequested;
    public event Action<int>? ZoomChangedFromViewport;

    public DiagramPreviewControl()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true)
            {
                WebView2Host.NotifyVisibleResize(WebView, _isLoaded);
            }
        };
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_isInitialized) return;
        _isInitialized = true;

        try
        {
            var env = await WebView2Host.GetEnvironmentAsync();
            await WebView.EnsureCoreWebView2Async(env);
            WebView2Host.ApplyDefaultBackground(WebView, _pendingBackdrop);

            WebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            WebView.CoreWebView2.Settings.AreDevToolsEnabled = true;
            WebView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;
            WebView2Host.AttachExternalLinkHandlers(WebView.CoreWebView2, VirtualHost);
            WebView.NavigationCompleted += OnNavigationCompleted;

            var plantUmlDir = ResolvePlantUmlResourceDir();
            if (plantUmlDir is not null)
            {
                WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    VirtualHost,
                    plantUmlDir,
                    CoreWebView2HostResourceAccessKind.Allow);
                WebView.Source = new Uri($"https://{VirtualHost}/viewport.html");
            }
            else
            {
                FallbackBanner.Visibility = Visibility.Visible;
                FallbackMessage.Text = "Bundled PlantUML viewport.html resource was not found.";
            }
        }
        catch (Exception ex)
        {
            FallbackBanner.Visibility = Visibility.Visible;
            FallbackMessage.Text = $"WebView2 initialization failed: {ex.Message}";
        }
    }

    public void UpdateState(string svg, int zoomPercent, CanvasBackdrop backdrop, Guid zoomFitNonce, Guid reloadNonce)
    {
        if (_lastSvg != svg)
        {
            _lastSvg = svg;
            _pendingSvg = svg;
            ApplySvg(svg);
        }
        if (_lastZoom != zoomPercent)
        {
            _lastZoom = zoomPercent;
            _pendingZoom = zoomPercent;
            ApplyZoom(zoomPercent);
        }
        if (_lastBackdrop != backdrop)
        {
            _lastBackdrop = backdrop;
            _pendingBackdrop = backdrop;
            ApplyBackdrop(backdrop);
        }
        if (!_hasInitializedNonces)
        {
            _hasInitializedNonces = true;
            _lastZoomFitNonce = zoomFitNonce;
            _lastReloadNonce = reloadNonce;
        }
        if (_lastZoomFitNonce != zoomFitNonce)
        {
            _lastZoomFitNonce = zoomFitNonce;
            if (_isLoaded && WebView.CoreWebView2 is not null) _ = WebView.ExecuteScriptAsync("window.zoomToFit();");
        }
        if (_lastReloadNonce != reloadNonce)
        {
            _lastReloadNonce = reloadNonce;
            if (_isInitialized && WebView.CoreWebView2 is not null)
            {
                _isLoaded = false;
                WebView.CoreWebView2.Reload();
            }
        }
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        _isLoaded = true;
        ApplyBackdrop(_pendingBackdrop);
        if (!string.IsNullOrEmpty(_pendingSvg)) ApplySvg(_pendingSvg);
        if (_pendingZoom != 100) ApplyZoom(_pendingZoom);
    }

    private void ApplySvg(string svg)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        var b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(svg ?? string.Empty));
        _ = WebView.ExecuteScriptAsync($"window.setSVG('{b64}');");
    }

    private void ApplyZoom(int zoom)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        _ = WebView.ExecuteScriptAsync($"window.setZoom({zoom});");
    }

    private void ApplyBackdrop(CanvasBackdrop backdrop)
    {
        WebView2Host.ApplyDefaultBackground(WebView, backdrop);
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        _ = WebView.ExecuteScriptAsync($"window.setBackdrop('{backdrop.ToString().ToLowerInvariant()}');");
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!WebView2Host.TryParseMessage(e.WebMessageAsJson, out var type, out var payload, out var doc)) return;
        using (doc)
        {
            if (type == "zoomChanged" && payload.ValueKind == JsonValueKind.Number)
            {
                int val = payload.GetInt32();
                _lastZoom = val;
                ZoomChangedFromViewport?.Invoke(val);
            }
            else if (type == "contextMenuRequested" && payload.ValueKind == JsonValueKind.Object)
            {
                ShowNativeContextMenu(payload);
            }
            else if (type == "openExternalURL" && payload.ValueKind == JsonValueKind.String)
            {
                WebView2Host.OpenExternalUrlIfSafe(payload.GetString());
            }
        }
    }

    private void ShowNativeContextMenu(JsonElement payload)
    {
        var hit = new DiagramHitContext();
        if (payload.TryGetProperty("hit", out var hitEl) && hitEl.ValueKind == JsonValueKind.Object)
        {
            if (hitEl.TryGetProperty("rawSourceLine", out var rl) && rl.ValueKind == JsonValueKind.Number)
                hit.RawSourceLine = rl.GetInt32();
            if (hitEl.TryGetProperty("qualifiedName", out var qn) && qn.ValueKind == JsonValueKind.String)
                hit.QualifiedName = qn.GetString();
            if (hitEl.TryGetProperty("clickedText", out var ct) && ct.ValueKind == JsonValueKind.String)
                hit.ClickedText = ct.GetString();
            if (hitEl.TryGetProperty("elementClass", out var ec) && ec.ValueKind == JsonValueKind.String)
                hit.ElementClass = ec.GetString();
            if (hitEl.TryGetProperty("groupTexts", out var gt) && gt.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in gt.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String && item.GetString() is { } s)
                        hit.GroupTexts.Add(s);
                }
            }
        }

        var location = ResolveHit?.Invoke(hit);
        var menu = new ContextMenu();
        if (location is not null)
        {
            var goItem = new MenuItem { Header = $"Go to \u201C{location.DisplayLabel}\u201D (Line {location.Line})" };
            goItem.Click += (_, _) => NavigateToLocationRequested?.Invoke(location);
            menu.Items.Add(goItem);
        }
        else
        {
            menu.Items.Add(new MenuItem { Header = "Go to Code (Right-click an item)", IsEnabled = false });
        }

        menu.Items.Add(new Separator());
        var reload = new MenuItem { Header = "Reload Diagram" };
        reload.Click += (_, _) => ReloadRequested?.Invoke();
        menu.Items.Add(reload);

        var fit = new MenuItem { Header = "Zoom to Fit" };
        fit.Click += (_, _) => ZoomToFitRequested?.Invoke();
        menu.Items.Add(fit);

        var actual = new MenuItem { Header = "Actual Size (100%)" };
        actual.Click += (_, _) => ResetZoomRequested?.Invoke();
        menu.Items.Add(actual);

        menu.Items.Add(new Separator());
        var copy = new MenuItem { Header = "Copy JPEG to Clipboard" };
        copy.Click += (_, _) => CopyJpegRequested?.Invoke();
        menu.Items.Add(copy);

        var export = new MenuItem { Header = "Export High-Res JPEG\u2026" };
        export.Click += (_, _) => ExportJpegRequested?.Invoke();
        menu.Items.Add(export);

        menu.PlacementTarget = WebView;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    private static string? ResolvePlantUmlResourceDir()
    {
        var baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "Resources", "plantuml"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "resources", "plantuml"))
        ];
        return candidates.FirstOrDefault(d => File.Exists(Path.Combine(d, "viewport.html")));
    }
}
