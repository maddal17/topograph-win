using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public interface IJsonDataCanvasBridge
{
    void RunAction(string action, string? argument = null);
}

public partial class JsonDataPreviewControl : UserControl, IJsonDataCanvasBridge
{
    private const string VirtualHost = "topograph-json.local";
    private bool _isInitialized;
    private bool _isLoaded;
    private bool _hasInitializedNonces;

    private ulong _lastRevision;
    private string _lastDocIdentity = string.Empty;
    private int _lastZoom = 100;
    private CanvasBackdrop _lastBackdrop = CanvasBackdrop.Grid;
    private Guid _lastReloadNonce;

    private string _pendingSource = string.Empty;
    private string _pendingDocIdentity = string.Empty;
    private StructuredDataFlavor _pendingFlavor = StructuredDataFlavor.Json;
    private ulong _pendingRevision;
    private int _pendingZoom = 100;
    private CanvasBackdrop _pendingBackdrop = CanvasBackdrop.Grid;

    public event Action<StructuredDataFlavor, int, int>? Rendered;
    public event Action<DiagramSyntaxError>? ErrorOccurred;
    public event Action<string, string>? CodeChanged;
    public event Action<string, string>? CopyTextRequested;

    public JsonDataPreviewControl()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true)
                WebView2Host.NotifyVisibleResize(WebView, _isLoaded);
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

            WebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            WebView.CoreWebView2.Settings.AreDevToolsEnabled = true;
            WebView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;
            WebView2Host.AttachExternalLinkHandlers(WebView.CoreWebView2, VirtualHost);
            WebView.NavigationCompleted += OnNavigationCompleted;

            var dir = ResolveJsonResourceDir();
            if (dir is not null)
            {
                WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    VirtualHost,
                    dir,
                    CoreWebView2HostResourceAccessKind.Allow);
                WebView.Source = new Uri($"https://{VirtualHost}/json-viewer.html");
            }
            else
            {
                FallbackBanner.Visibility = Visibility.Visible;
                FallbackMessage.Text = "Bundled JSON / data viewer resources were not found.";
            }
        }
        catch (Exception ex)
        {
            FallbackBanner.Visibility = Visibility.Visible;
            FallbackMessage.Text = $"WebView2 initialization failed: {ex.Message}";
        }
    }

    public void UpdateState(
        string source,
        ulong revision,
        string documentIdentity,
        StructuredDataFlavor flavor,
        int zoomPercent,
        CanvasBackdrop backdrop,
        Guid reloadNonce)
    {
        if (_lastBackdrop != backdrop)
        {
            _lastBackdrop = backdrop;
            _pendingBackdrop = backdrop;
            ApplyBackdrop(backdrop);
        }

        if (!_hasInitializedNonces)
        {
            _hasInitializedNonces = true;
            _lastReloadNonce = reloadNonce;
        }

        if (_lastReloadNonce != reloadNonce)
        {
            _lastReloadNonce = reloadNonce;
            _pendingSource = source;
            _pendingDocIdentity = documentIdentity;
            _pendingFlavor = flavor;
            _pendingRevision = revision;
            if (_isInitialized && WebView.CoreWebView2 is not null)
            {
                _isLoaded = false;
                WebView.CoreWebView2.Reload();
            }
            return;
        }

        if (_lastDocIdentity != documentIdentity || _lastRevision != revision)
        {
            ImportData(source, flavor, documentIdentity, revision);
        }

        if (_lastZoom != zoomPercent)
        {
            _lastZoom = zoomPercent;
            _pendingZoom = zoomPercent;
            if (_isLoaded && WebView.CoreWebView2 is not null)
                _ = WebView.ExecuteScriptAsync($"window.setZoomPercent({zoomPercent});");
        }
    }

    public void RunAction(string action, string? argument = null)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        var actLit = JsonSerializer.Serialize(action);
        var script = argument is not null
            ? $"window.runJSONDataAction({actLit}, {JsonSerializer.Serialize(argument)});"
            : $"window.runJSONDataAction({actLit});";
        _ = WebView.ExecuteScriptAsync(script);
    }

    public async Task<string> InspectStateAsync()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return "{}";
        return await WebView2Host.EvaluateAsyncStringAsync(WebView.CoreWebView2, "window.jsonViewerInspectState()") ?? "{}";
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        _isLoaded = true;
        ApplyBackdrop(_pendingBackdrop);
        if (_pendingZoom != 100 && WebView.CoreWebView2 is not null)
            _ = WebView.ExecuteScriptAsync($"window.setZoomPercent({_pendingZoom});");
        if (!string.IsNullOrEmpty(_pendingSource))
            ImportData(_pendingSource, _pendingFlavor, _pendingDocIdentity, _pendingRevision);
    }

    private void ImportData(string source, StructuredDataFlavor flavor, string docIdentity, ulong revision)
    {
        _lastDocIdentity = docIdentity;
        _lastRevision = revision;
        _pendingSource = source;
        _pendingFlavor = flavor;
        _pendingDocIdentity = docIdentity;
        _pendingRevision = revision;

        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        var srcLit = JsonSerializer.Serialize(source);
        var flvLit = JsonSerializer.Serialize(flavor.WireValue());
        var docLit = JsonSerializer.Serialize(docIdentity);
        _ = WebView.ExecuteScriptAsync($"window.importJSONData({srcLit}, {flvLit}, {docLit});");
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
            switch (type)
            {
                case "jsonDataRendered":
                {
                    var flvRaw = payload.TryGetProperty("flavor", out var fp) ? fp.GetString() : "json";
                    var flavor = StructuredDataFlavorExtensions.ParseWireValue(flvRaw);
                    int nodeCount = payload.TryGetProperty("nodeCount", out var np) ? np.GetInt32() : 0;
                    int ms = payload.TryGetProperty("durationMs", out var mp) ? mp.GetInt32() : 1;
                    Rendered?.Invoke(flavor, nodeCount, ms);
                    break;
                }
                case "jsonDataError":
                {
                    int line = payload.TryGetProperty("line", out var lp) ? Math.Max(1, lp.GetInt32()) : 1;
                    var msg = payload.TryGetProperty("message", out var msgP) ? (msgP.GetString() ?? "Failed parsing document.") : "Failed parsing document.";
                    ErrorOccurred?.Invoke(new DiagramSyntaxError(line, msg));
                    break;
                }
                case "jsonDataCodeChanged":
                {
                    if (!payload.TryGetProperty("code", out var cp) || cp.ValueKind != JsonValueKind.String) break;
                    var code = cp.GetString() ?? string.Empty;
                    var action = payload.TryGetProperty("action", out var ap) ? (ap.GetString() ?? "transform") : "transform";
                    CodeChanged?.Invoke(code, action);
                    break;
                }
                case "jsonDataCopyText":
                {
                    if (!payload.TryGetProperty("text", out var tp) || tp.ValueKind != JsonValueKind.String) break;
                    var text = tp.GetString() ?? string.Empty;
                    var label = payload.TryGetProperty("label", out var lp) ? (lp.GetString() ?? "value") : "value";
                    CopyTextRequested?.Invoke(text, label);
                    break;
                }
            }
        }
    }

    private static string? ResolveJsonResourceDir()
    {
        var baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "Resources", "json"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "resources", "json"))
        ];
        return candidates.FirstOrDefault(d => File.Exists(Path.Combine(d, "json-viewer.html")));
    }
}
