using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public sealed class WhiteboardInspectorState
{
    public sealed class CanvasOptions
    {
        public bool GridEnabled { get; set; } = true;
        public double GridSize { get; set; } = 20;
        public bool SnapToGrid { get; set; } = true;
        public bool GuidesEnabled { get; set; } = true;
        public bool PageView { get; set; }
    }

    public int SelectionCount { get; set; }
    public string SelectedId { get; set; } = string.Empty;
    public bool HasVertex { get; set; }
    public bool HasEdge { get; set; }
    public string Label { get; set; } = string.Empty;
    public string FillColor { get; set; } = "#ffffff";
    public bool HasFill { get; set; } = true;
    public string GradientColor { get; set; } = string.Empty;
    public bool HasGradient { get; set; }
    public string StrokeColor { get; set; } = "#475569";
    public bool HasStroke { get; set; } = true;
    public double StrokeWidth { get; set; } = 1.5;
    public string DashStyle { get; set; } = "solid";
    public double Opacity { get; set; } = 100;
    public bool Rounded { get; set; } = true;
    public double ArcSize { get; set; } = 14;
    public bool Shadow { get; set; }
    public string FontFamily { get; set; } = "System";
    public double FontSize { get; set; } = 13;
    public string FontColor { get; set; } = "#0f172a";
    public bool Bold { get; set; }
    public bool Italic { get; set; }
    public bool Underline { get; set; }
    public string Align { get; set; } = "center";
    public string VerticalAlign { get; set; } = "middle";
    public string VerticalLabelPosition { get; set; } = "middle";
    public string EdgeRoute { get; set; } = "orthogonal";
    public bool EdgeRounded { get; set; } = true;
    public string StartArrow { get; set; } = "none";
    public string EndArrow { get; set; } = "classic";
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; } = 140;
    public int Height { get; set; } = 64;
    public int Rotation { get; set; }
    public CanvasOptions Canvas { get; set; } = new();

    public static WhiteboardInspectorState Parse(JsonElement el)
    {
        var s = new WhiteboardInspectorState();
        if (el.ValueKind != JsonValueKind.Object) return s;

        s.SelectionCount = GetInt(el, "selectionCount", 0);
        s.SelectedId = GetStr(el, "selectedId", "");
        s.HasVertex = GetBool(el, "hasVertex", false);
        s.HasEdge = GetBool(el, "hasEdge", false);
        s.Label = GetStr(el, "label", "");
        s.FillColor = GetStr(el, "fillColor", "#ffffff");
        s.HasFill = GetBool(el, "hasFill", true);
        s.GradientColor = GetStr(el, "gradientColor", "");
        s.HasGradient = GetBool(el, "hasGradient", false);
        s.StrokeColor = GetStr(el, "strokeColor", "#475569");
        s.HasStroke = GetBool(el, "hasStroke", true);
        s.StrokeWidth = GetDouble(el, "strokeWidth", 1.5);
        s.DashStyle = GetStr(el, "dashStyle", "solid");
        s.Opacity = GetDouble(el, "opacity", 100);
        s.Rounded = GetBool(el, "rounded", true);
        s.ArcSize = GetDouble(el, "arcSize", 14);
        s.Shadow = GetBool(el, "shadow", false);
        s.FontFamily = GetStr(el, "fontFamily", "System");
        s.FontSize = GetDouble(el, "fontSize", 13);
        s.FontColor = GetStr(el, "fontColor", "#0f172a");
        s.Bold = GetBool(el, "bold", false);
        s.Italic = GetBool(el, "italic", false);
        s.Underline = GetBool(el, "underline", false);
        s.Align = GetStr(el, "align", "center");
        s.VerticalAlign = GetStr(el, "verticalAlign", "middle");
        s.VerticalLabelPosition = GetStr(el, "verticalLabelPosition", "middle");
        s.EdgeRoute = GetStr(el, "edgeRoute", "orthogonal");
        s.EdgeRounded = GetBool(el, "edgeRounded", true);
        s.StartArrow = GetStr(el, "startArrow", "none");
        s.EndArrow = GetStr(el, "endArrow", "classic");
        s.X = GetInt(el, "x", 0);
        s.Y = GetInt(el, "y", 0);
        s.Width = GetInt(el, "width", 140);
        s.Height = GetInt(el, "height", 64);
        s.Rotation = GetInt(el, "rotation", 0);

        if (el.TryGetProperty("canvas", out var c) && c.ValueKind == JsonValueKind.Object)
        {
            s.Canvas = new CanvasOptions
            {
                GridEnabled = GetBool(c, "gridEnabled", true),
                GridSize = GetDouble(c, "gridSize", 20),
                SnapToGrid = GetBool(c, "snapToGrid", true),
                GuidesEnabled = GetBool(c, "guidesEnabled", true),
                PageView = GetBool(c, "pageView", false)
            };
        }
        return s;
    }

    private static string GetStr(JsonElement el, string name, string fallback) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? (p.GetString() ?? fallback) : fallback;

    private static int GetInt(JsonElement el, string name, int fallback) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number ? (int)Math.Round(p.GetDouble()) : fallback;

    private static double GetDouble(JsonElement el, string name, double fallback) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number ? p.GetDouble() : fallback;

    private static bool GetBool(JsonElement el, string name, bool fallback) =>
        el.TryGetProperty(name, out var p) && (p.ValueKind is JsonValueKind.True or JsonValueKind.False) ? p.GetBoolean() : fallback;
}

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
    public event Action<WhiteboardInspectorState>? SelectionChanged;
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

    public void ApplyStylePatch(Dictionary<string, object?> patch)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        _ = WebView.ExecuteScriptAsync($"window.applyWhiteboardStylePatch({JsonSerializer.Serialize(patch)});");
    }

    public void ApplyGeometryPatch(Dictionary<string, object?> patch)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        _ = WebView.ExecuteScriptAsync($"window.applyWhiteboardGeometryPatch({JsonSerializer.Serialize(patch)});");
    }

    public void RunAction(string action, object? value = null)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        var actLit = JsonSerializer.Serialize(action);
        var script = value is not null
            ? $"window.runWhiteboardAction({actLit}, {JsonSerializer.Serialize(value)});"
            : $"window.runWhiteboardAction({actLit});";
        _ = WebView.ExecuteScriptAsync(script);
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

                case "whiteboardSelectionChanged":
                    SelectionChanged?.Invoke(WhiteboardInspectorState.Parse(payload));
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
