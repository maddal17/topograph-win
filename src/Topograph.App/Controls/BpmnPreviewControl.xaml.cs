using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class BpmnPreviewControl : UserControl, IBpmnCanvasBridge
{
    private const string VirtualHost = "topograph-bpmn.local";
    private bool _isInitialized;
    private bool _isLoaded;

    private ulong _lastImportRevision;
    private string _lastDocIdentity = string.Empty;
    private int _lastZoom = 100;
    private CanvasBackdrop _lastBackdrop = CanvasBackdrop.Grid;
    private bool _hasInitializedNonces;
    private Guid _lastZoomFitNonce;
    private Guid _lastReloadNonce;
    private Guid _lastSimToggleNonce;
    private Guid _lastSimResetNonce;

    private string _pendingXml = string.Empty;
    private string _pendingDocIdentity = string.Empty;
    private ulong _pendingRevision;
    private int _pendingZoom = 100;
    private CanvasBackdrop _pendingBackdrop = CanvasBackdrop.Grid;

    public event Action<string, int, int, int>? XmlChangedFromCanvas;
    public event Action<int, int, int, int, int>? Rendered;
    public event Action<DiagramSyntaxError>? ImportError;
    public event Action<int>? ZoomChangedFromViewport;
    public event Action<bool>? SimulationChanged;
    public Func<string, int?>? ResolveElementLine { get; set; }
    public Func<string, string?>? ResolveCalledProcessLabel { get; set; }
    public event Action<string, string?, string?>? OpenCalledProcessRequested;
    public event Action<int, string>? NavigateToLineRequested;
    public event Action? ReloadRequested;
    public event Action? ZoomToFitRequested;
    public event Action? ResetZoomRequested;
    public event Action? CopyJpegRequested;
    public event Action? ExportJpegRequested;

    public BpmnPreviewControl()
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

            var bpmnDir = ResolveBpmnResourceDir();
            if (bpmnDir is not null)
            {
                WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    VirtualHost,
                    bpmnDir,
                    CoreWebView2HostResourceAccessKind.Allow);
                WebView.Source = new Uri($"https://{VirtualHost}/modeler.html");
            }
            else
            {
                FallbackBanner.Visibility = Visibility.Visible;
                FallbackMessage.Text = "Bundled BPMN 2.0 modeler resources were not found.";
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
        Guid zoomFitNonce,
        Guid reloadNonce,
        bool isSimulationActive,
        Guid simToggleNonce,
        Guid simResetNonce)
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
            _lastZoomFitNonce = zoomFitNonce;
            _lastReloadNonce = reloadNonce;
            _lastSimToggleNonce = simToggleNonce;
            _lastSimResetNonce = simResetNonce;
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
            ImportXml(xmlSource, documentIdentity, importRevision, preserveView: !docChanged);
        }

        if (_lastZoom != zoomPercent)
        {
            _lastZoom = zoomPercent;
            _pendingZoom = zoomPercent;
            if (_isLoaded && WebView.CoreWebView2 is not null) _ = WebView.ExecuteScriptAsync($"window.setZoom({zoomPercent});");
        }

        if (_lastZoomFitNonce != zoomFitNonce)
        {
            _lastZoomFitNonce = zoomFitNonce;
            if (_isLoaded && WebView.CoreWebView2 is not null) _ = WebView.ExecuteScriptAsync("window.zoomToFit();");
        }

        if (_lastSimToggleNonce != simToggleNonce)
        {
            _lastSimToggleNonce = simToggleNonce;
            if (_isLoaded && WebView.CoreWebView2 is not null) _ = WebView.ExecuteScriptAsync($"window.setSimulationMode({(isSimulationActive ? "true" : "false")});");
        }

        if (_lastSimResetNonce != simResetNonce)
        {
            _lastSimResetNonce = simResetNonce;
            if (_isLoaded && WebView.CoreWebView2 is not null) _ = WebView.ExecuteScriptAsync("window.resetSimulation();");
        }
    }

    public async Task<(string Svg, int Width, int Height)> ExportSvgAsync()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) throw PlantUmlServiceException.ExportError("BPMN canvas is not mounted.");
        var jsonStr = await WebView2Host.EvaluateAsyncStringAsync(WebView.CoreWebView2, "window.exportBPMNSVG()")
            ?? throw PlantUmlServiceException.ExportError("Failed to extract SVG from BPMN modeler.");
        using var doc = JsonDocument.Parse(jsonStr);
        var root = doc.RootElement;
        var svg = root.GetProperty("svg").GetString() ?? string.Empty;
        int w = root.TryGetProperty("width", out var wp) ? Math.Max(1, wp.GetInt32()) : 800;
        int h = root.TryGetProperty("height", out var hp) ? Math.Max(1, hp.GetInt32()) : 600;
        return (svg, w, h);
    }

    public async Task<byte[]> RasterizePngAsync(int targetWidth, int targetHeight, string? backgroundHex)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) throw PlantUmlServiceException.ExportError("BPMN canvas is not mounted.");
        var bgLit = JsonSerializer.Serialize(backgroundHex ?? string.Empty);
        var b64 = await WebView2Host.EvaluateAsyncStringAsync(
            WebView.CoreWebView2,
            $"window.rasterizeBPMNPNG({Math.Max(1, targetWidth)}, {Math.Max(1, targetHeight)}, {bgLit})");
        if (string.IsNullOrEmpty(b64))
            throw PlantUmlServiceException.ExportError("Failed to rasterize BPMN diagram to PNG.");
        return Convert.FromBase64String(b64);
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        _isLoaded = true;
        ApplyBackdrop(_pendingBackdrop);
        if (!string.IsNullOrEmpty(_pendingXml))
        {
            ImportXml(_pendingXml, _pendingDocIdentity, _pendingRevision, preserveView: false);
        }
    }

    private void ImportXml(string xml, string docIdentity, ulong revision, bool preserveView)
    {
        _lastDocIdentity = docIdentity;
        _lastImportRevision = revision;
        _pendingXml = xml;
        _pendingDocIdentity = docIdentity;
        _pendingRevision = revision;

        if (!_isLoaded || WebView.CoreWebView2 is null || string.IsNullOrEmpty(xml)) return;
        var b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(xml));
        var escapedKey = JsonSerializer.Serialize(docIdentity);
        var preserveFlag = preserveView ? "true" : "false";
        _ = WebView.ExecuteScriptAsync($"window.importBPMNXML('{b64}', {escapedKey}, {preserveFlag});");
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
                case "bpmnXMLChanged":
                    var xml = payload.GetProperty("xml").GetString() ?? string.Empty;
                    int cw = payload.TryGetProperty("width", out var wp) ? wp.GetInt32() : 0;
                    int ch = payload.TryGetProperty("height", out var hp) ? hp.GetInt32() : 0;
                    int count = payload.TryGetProperty("elementCount", out var ep) ? ep.GetInt32() : 0;
                    XmlChangedFromCanvas?.Invoke(xml, cw, ch, count);
                    break;

                case "bpmnRendered":
                    int rw = payload.TryGetProperty("width", out var rwp) ? rwp.GetInt32() : 0;
                    int rh = payload.TryGetProperty("height", out var rhp) ? rhp.GetInt32() : 0;
                    int ms = payload.TryGetProperty("durationMs", out var mp) ? mp.GetInt32() : 1;
                    int zp = payload.TryGetProperty("zoomPercent", out var zpp) ? zpp.GetInt32() : 100;
                    int ec = payload.TryGetProperty("elementCount", out var ecp) ? ecp.GetInt32() : 0;
                    _lastZoom = zp;
                    Rendered?.Invoke(rw, rh, ms, zp, ec);
                    break;

                case "bpmnImportError":
                    int line = payload.TryGetProperty("line", out var lp) ? lp.GetInt32() : 1;
                    var msg = payload.TryGetProperty("message", out var msgP) ? (msgP.GetString() ?? "BPMN XML import error.") : "BPMN XML import error.";
                    ImportError?.Invoke(new DiagramSyntaxError(line, msg));
                    break;

                case "zoomChanged":
                    int zoom = payload.GetInt32();
                    _lastZoom = zoom;
                    ZoomChangedFromViewport?.Invoke(zoom);
                    break;

                case "bpmnSimulationChanged":
                    SimulationChanged?.Invoke(payload.GetBoolean());
                    break;

                case "bpmnContextMenuRequested":
                    var elementId = payload.TryGetProperty("elementId", out var eid) ? (eid.GetString() ?? string.Empty) : string.Empty;
                    var calledEl = payload.TryGetProperty("calledElement", out var cep) ? (cep.GetString() ?? string.Empty) : string.Empty;
                    var elName = payload.TryGetProperty("elementName", out var enp) ? (enp.GetString() ?? string.Empty) : string.Empty;
                    bool simActive = payload.TryGetProperty("isSimulationActive", out var sap) && sap.ValueKind == JsonValueKind.True;
                    ShowNativeContextMenu(elementId, calledEl, elName, simActive);
                    break;

                case "bpmnOpenCalledProcess":
                    var targetProcess = payload.TryGetProperty("calledElement", out var tpp) ? (tpp.GetString() ?? string.Empty).Trim() : string.Empty;
                    if (!string.IsNullOrEmpty(targetProcess))
                    {
                        var srcId = payload.TryGetProperty("elementId", out var sep) ? (sep.GetString() ?? string.Empty).Trim() : null;
                        var srcName = payload.TryGetProperty("elementName", out var snp) ? (snp.GetString() ?? string.Empty).Trim() : null;
                        OpenCalledProcessRequested?.Invoke(
                            targetProcess,
                            string.IsNullOrEmpty(srcId) ? null : srcId,
                            string.IsNullOrEmpty(srcName) ? null : srcName);
                    }
                    break;
            }
        }
    }

    private void ShowNativeContextMenu(string elementId, string calledElement, string elementName, bool isSimulationActive)
    {
        var menu = new ContextMenu();
        var trimmedCalled = (calledElement ?? string.Empty).Trim();
        if (!string.IsNullOrEmpty(trimmedCalled))
        {
            var targetFile = ResolveCalledProcessLabel?.Invoke(trimmedCalled);
            string header = isSimulationActive
                ? $"Open Called Process \u201C{trimmedCalled}\u201D (Stop Simulation First)"
                : (targetFile is not null
                    ? $"Open Called Process \u201C{trimmedCalled}\u201D \u2192 {targetFile}"
                    : $"Open Called Process \u201C{trimmedCalled}\u201D");
            var openCalled = new MenuItem
            {
                Header = header,
                IsEnabled = !isSimulationActive
            };
            if (!isSimulationActive)
            {
                openCalled.Click += (_, _) => OpenCalledProcessRequested?.Invoke(
                    trimmedCalled,
                    string.IsNullOrEmpty(elementId) ? null : elementId,
                    string.IsNullOrEmpty(elementName) ? null : elementName);
            }
            menu.Items.Add(openCalled);
            menu.Items.Add(new Separator());
        }

        if (!string.IsNullOrEmpty(elementId) && ResolveElementLine?.Invoke(elementId) is int line)
        {
            var go = new MenuItem { Header = $"Go to \u201C{elementId}\u201D (Line {line})" };
            go.Click += (_, _) => NavigateToLineRequested?.Invoke(line, elementId);
            menu.Items.Add(go);
        }
        else
        {
            menu.Items.Add(new MenuItem { Header = "Go to XML (Right-click an element)", IsEnabled = false });
        }

        menu.Items.Add(new Separator());
        var reload = new MenuItem { Header = "Reload BPMN Canvas" };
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

    private static string? ResolveBpmnResourceDir()
    {
        var baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "Resources", "bpmn"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "resources", "bpmn"))
        ];
        return candidates.FirstOrDefault(d => File.Exists(Path.Combine(d, "modeler.html")));
    }
}
