using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class WhiteboardPreviewControl : UserControl, IWhiteboardCanvasBridge
{
    private const string VirtualHost = "topograph-whiteboard.local";
    private bool _isInitialized;
    private bool _isLoaded;

    private ulong _lastImportRevision;
    private string _lastDocIdentity = string.Empty;
    private int _lastZoom = 100;
    private CanvasBackdrop _lastBackdrop = CanvasBackdrop.Grid;
    private bool _lastSnapToGrid = true;
    private bool _hasInitializedNonces;
    private Guid _lastZoomFitNonce;
    private Guid _lastReloadNonce;

    private string _pendingXml = string.Empty;
    private string _pendingDocIdentity = string.Empty;
    private ulong _pendingRevision;
    private int _pendingZoom = 100;
    private CanvasBackdrop _pendingBackdrop = CanvasBackdrop.Grid;
    private bool _pendingSnapToGrid = true;

    public event Action<string, int, int, int>? XmlChangedFromCanvas;
    public event Action<int, int, int, int, int>? Rendered;
    public event Action<DiagramSyntaxError>? ImportError;
    public event Action<int>? ZoomChangedFromViewport;

    public WhiteboardPreviewControl()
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

            var drawioDir = ResolveDrawioResourceDir();
            if (drawioDir is not null)
            {
                WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    VirtualHost,
                    drawioDir,
                    CoreWebView2HostResourceAccessKind.Allow);
                WebView.Source = new Uri($"https://{VirtualHost}/whiteboard.html");
            }
            else
            {
                FallbackBanner.Visibility = Visibility.Visible;
                FallbackMessage.Text = "Bundled draw.io Whiteboard resources were not found.";
            }
        }
        catch (Exception ex)
        {
            FallbackBanner.Visibility = Visibility.Visible;
            FallbackMessage.Text = $"WebView2 initialization failed: {ex.Message}";
        }
    }

    public void UpdateState(
        string xmlSource,
        ulong importRevision,
        string documentIdentity,
        int zoomPercent,
        CanvasBackdrop backdrop,
        bool snapToGrid,
        Guid zoomFitNonce,
        Guid reloadNonce)
    {
        if (_lastBackdrop != backdrop)
        {
            _lastBackdrop = backdrop;
            _pendingBackdrop = backdrop;
            ApplyBackdrop(backdrop);
        }

        if (_lastSnapToGrid != snapToGrid)
        {
            _lastSnapToGrid = snapToGrid;
            _pendingSnapToGrid = snapToGrid;
            ApplySnapToGrid(snapToGrid);
        }

        if (!_hasInitializedNonces)
        {
            _hasInitializedNonces = true;
            _lastZoomFitNonce = zoomFitNonce;
            _lastReloadNonce = reloadNonce;
        }

        if (_lastReloadNonce != reloadNonce)
        {
            _lastReloadNonce = reloadNonce;
            _pendingXml = xmlSource;
            _pendingDocIdentity = documentIdentity;
            _pendingRevision = importRevision;
            if (_isInitialized && WebView.CoreWebView2 is not null)
            {
                _isLoaded = false;
                WebView.CoreWebView2.Reload();
            }
            return;
        }

        bool docChanged = _lastDocIdentity != documentIdentity;
        bool revChanged = _lastImportRevision != importRevision;
        if (docChanged || revChanged)
        {
            ImportXml(xmlSource, documentIdentity, importRevision);
        }

        if (_lastZoom != zoomPercent)
        {
            _lastZoom = zoomPercent;
            _pendingZoom = zoomPercent;
            if (_isLoaded && WebView.CoreWebView2 is not null)
                _ = WebView.ExecuteScriptAsync($"window.setZoomPercent({zoomPercent});");
        }

        if (_lastZoomFitNonce != zoomFitNonce)
        {
            _lastZoomFitNonce = zoomFitNonce;
            if (_isLoaded && WebView.CoreWebView2 is not null)
                _ = WebView.ExecuteScriptAsync("window.zoomToFit();");
        }
    }

    public async Task<(string Svg, int Width, int Height)> ExportSvgAsync()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null)
            throw PlantUmlServiceException.ExportError("Whiteboard canvas is not mounted.");

        var jsonStr = await WebView2Host.EvaluateAsyncStringAsync(WebView.CoreWebView2, "window.exportWhiteboardSVG()")
            ?? throw PlantUmlServiceException.ExportError("Failed to extract SVG from whiteboard.");
        using var doc = JsonDocument.Parse(jsonStr);
        var root = doc.RootElement;
        var svg = root.GetProperty("svg").GetString() ?? string.Empty;
        int w = root.TryGetProperty("width", out var wp) ? Math.Max(1, wp.GetInt32()) : 800;
        int h = root.TryGetProperty("height", out var hp) ? Math.Max(1, hp.GetInt32()) : 600;
        return (svg, w, h);
    }

    public async Task<byte[]> RasterizePngAsync(int targetWidth, int targetHeight, string? backgroundHex)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null)
            throw PlantUmlServiceException.ExportError("Whiteboard canvas is not mounted.");

        var bgLit = JsonSerializer.Serialize(backgroundHex ?? string.Empty);
        var b64 = await WebView2Host.EvaluateAsyncStringAsync(
            WebView.CoreWebView2,
            $"window.rasterizeWhiteboardPNG({Math.Max(1, targetWidth)}, {Math.Max(1, targetHeight)}, {bgLit})");
        if (string.IsNullOrEmpty(b64))
            throw PlantUmlServiceException.ExportError("Failed to rasterize whiteboard diagram to PNG.");
        return Convert.FromBase64String(b64);
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        _isLoaded = true;
        ApplyBackdrop(_pendingBackdrop);
        ApplySnapToGrid(_pendingSnapToGrid);
        if (!string.IsNullOrEmpty(_pendingXml))
        {
            ImportXml(_pendingXml, _pendingDocIdentity, _pendingRevision);
        }
        if (_pendingZoom != 100 && WebView.CoreWebView2 is not null)
        {
            _ = WebView.ExecuteScriptAsync($"window.setZoomPercent({_pendingZoom});");
        }
    }

    private void ImportXml(string xml, string docIdentity, ulong revision)
    {
        _lastDocIdentity = docIdentity;
        _lastImportRevision = revision;
        _pendingXml = xml;
        _pendingDocIdentity = docIdentity;
        _pendingRevision = revision;

        if (!_isLoaded || WebView.CoreWebView2 is null || string.IsNullOrEmpty(xml)) return;
        var xmlLit = JsonSerializer.Serialize(xml);
        var docLit = JsonSerializer.Serialize(docIdentity);
        _ = WebView.ExecuteScriptAsync($"window.importWhiteboardXML({xmlLit}, {docLit}, {revision});");
    }

    private void ApplyBackdrop(CanvasBackdrop backdrop)
    {
        WebView2Host.ApplyDefaultBackground(WebView, backdrop);
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        _ = WebView.ExecuteScriptAsync($"window.setBackdrop('{backdrop.ToString().ToLowerInvariant()}');");
    }

    private void ApplySnapToGrid(bool enabled)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        _ = WebView.ExecuteScriptAsync($"window.setSnapToGrid({(enabled ? "true" : "false")});");
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!WebView2Host.TryParseMessage(e.WebMessageAsJson, out var type, out var payload, out var doc)) return;
        using (doc)
        {
            switch (type)
            {
                case "whiteboardXMLChanged":
                    var xml = payload.TryGetProperty("xml", out var xp) ? (xp.GetString() ?? string.Empty) : string.Empty;
                    int cw = payload.TryGetProperty("width", out var wp) ? (int)Math.Round(wp.GetDouble()) : 0;
                    int ch = payload.TryGetProperty("height", out var hp) ? (int)Math.Round(hp.GetDouble()) : 0;
                    int count = payload.TryGetProperty("elementCount", out var ep) ? ep.GetInt32() : 0;
                    XmlChangedFromCanvas?.Invoke(xml, cw, ch, count);
                    break;

                case "whiteboardRendered":
                    int rw = payload.TryGetProperty("width", out var rwp) ? (int)Math.Round(rwp.GetDouble()) : 0;
                    int rh = payload.TryGetProperty("height", out var rhp) ? (int)Math.Round(rhp.GetDouble()) : 0;
                    int ms = payload.TryGetProperty("durationMs", out var mp) ? mp.GetInt32() : 1;
                    int zp = payload.TryGetProperty("zoomPercent", out var zpp) ? zpp.GetInt32() : 100;
                    int ec = payload.TryGetProperty("elementCount", out var ecp) ? ecp.GetInt32() : 0;
                    _lastZoom = zp;
                    Rendered?.Invoke(rw, rh, ms, zp, ec);
                    break;

                case "whiteboardImportError":
                    int line = payload.TryGetProperty("line", out var lp) ? Math.Max(1, lp.GetInt32()) : 1;
                    var msg = payload.TryGetProperty("message", out var msgP) ? (msgP.GetString() ?? "Whiteboard XML import error.") : "Whiteboard XML import error.";
                    ImportError?.Invoke(new DiagramSyntaxError(line, msg));
                    break;

                case "zoomChanged":
                    int zoom = 100;
                    if (payload.ValueKind == JsonValueKind.Number)
                        zoom = payload.GetInt32();
                    else if (payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("zoomPercent", out var zVal))
                        zoom = zVal.GetInt32();
                    else
                        break;
                    _lastZoom = zoom;
                    ZoomChangedFromViewport?.Invoke(zoom);
                    break;
            }
        }
    }

    private static string? ResolveDrawioResourceDir()
    {
        var baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "Resources", "drawio"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "resources", "drawio"))
        ];
        return candidates.FirstOrDefault(d => File.Exists(Path.Combine(d, "whiteboard.html")));
    }
}
