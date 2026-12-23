using System.Collections.Concurrent;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class MermaidPreviewControl : UserControl, IMermaidCanvasBridge
{
    private const string VirtualHost = "mermaid.topograph.local";
    private bool _isInitialized;
    private bool _isLoaded;
    private string _pendingSource = string.Empty;
    private string _lastPushedSource = string.Empty;
    private ulong _lastRevision;
    private string _lastDocIdentity = string.Empty;
    private CanvasBackdrop _pendingBackdrop = CanvasBackdrop.Grid;
    private int _pendingZoom = 100;
    private Guid _lastFitNonce;
    private Guid _lastReloadNonce;
    private readonly ConcurrentDictionary<string, TaskCompletionSource<byte[]>> _pendingPngExports = new();

    public event Action<bool, int, int, int, string?>? Rendered;
    public event Action<int>? ZoomChangedFromViewport;

    public MermaidPreviewControl()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) WebView2Host.NotifyVisibleResize(WebView, _isLoaded);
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

            var resDir = Path.Combine(AppContext.BaseDirectory, "Resources", "mermaid");
            if (Directory.Exists(resDir))
            {
                WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    VirtualHost,
                    resDir,
                    CoreWebView2HostResourceAccessKind.Allow);
            }

            WebView.Source = new Uri($"https://{VirtualHost}/mermaid.html");
        }
        catch (Exception ex)
        {
            FallbackMessage.Text = $"WebView2 initialization failed: {ex.Message}";
            FallbackMessage.Visibility = Visibility.Visible;
            WebView.Visibility = Visibility.Collapsed;
        }
    }

    public void UpdateState(
        string source,
        string docIdentity,
        ulong revision,
        CanvasBackdrop backdrop,
        int zoomPercent,
        Guid fitNonce,
        Guid reloadNonce)
    {
        bool backdropChanged = _pendingBackdrop != backdrop;
        bool zoomChanged = _pendingZoom != zoomPercent;
        bool docChanged = !string.Equals(_lastDocIdentity, docIdentity, StringComparison.Ordinal);
        bool revChanged = _lastRevision != revision;
        bool fitChanged = _lastFitNonce != fitNonce;
        bool reloadChanged = _lastReloadNonce != reloadNonce;

        _pendingSource = source ?? string.Empty;
        _pendingBackdrop = backdrop;
        _pendingZoom = zoomPercent;
        _lastDocIdentity = docIdentity;
        _lastRevision = revision;
        _lastFitNonce = fitNonce;
        _lastReloadNonce = reloadNonce;

        if (!_isLoaded || WebView.CoreWebView2 is null) return;

        if (backdropChanged)
        {
            WebView2Host.ApplyDefaultBackground(WebView, backdrop);
            _ = WebView.ExecuteScriptAsync($"window.setBackdrop && window.setBackdrop({JsonSerializer.Serialize(backdrop.ToString().ToLowerInvariant())});");
        }
        if (zoomChanged)
        {
            _ = WebView.ExecuteScriptAsync($"window.setZoom && window.setZoom({zoomPercent});");
        }
        if (reloadChanged)
        {
            _ = WebView.ExecuteScriptAsync("window.resetViewport && window.resetViewport();");
            PushSource();
        }
        else if (docChanged || revChanged || !string.Equals(_lastPushedSource, _pendingSource, StringComparison.Ordinal))
        {
            PushSource();
        }
        if (fitChanged)
        {
            _ = WebView.ExecuteScriptAsync("window.fitToViewport && window.fitToViewport();");
        }
    }

    private void PushSource()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        _lastPushedSource = _pendingSource;
        var encoded = JsonSerializer.Serialize(_pendingSource);
        _ = WebView.ExecuteScriptAsync($"window.renderMermaidSource && window.renderMermaidSource({encoded}, false);");
    }

    public async Task<string> ExportSvgAsync()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null)
            throw PlantUmlServiceException.ExportError("Mermaid preview is not loaded yet.");
        var raw = await WebView.ExecuteScriptAsync("window.exportMermaidSVG ? window.exportMermaidSVG() : ''");
        var svg = JsonSerializer.Deserialize<string>(raw) ?? string.Empty;
        if (string.IsNullOrWhiteSpace(svg))
            throw PlantUmlServiceException.ExportError("No rendered Mermaid SVG is available.");
        return svg;
    }

    public async Task<byte[]> ExportPngBytesAsync(double scale)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null)
            throw PlantUmlServiceException.ExportError("Mermaid preview is not loaded yet.");
        var reqId = Guid.NewGuid().ToString("N");
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingPngExports[reqId] = tcs;
        try
        {
            var js = $"window.requestMermaidPngExport && window.requestMermaidPngExport({JsonSerializer.Serialize(reqId)}, {scale.ToString(System.Globalization.CultureInfo.InvariantCulture)});";
            await WebView.ExecuteScriptAsync(js);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            using var reg = cts.Token.Register(() => tcs.TrySetException(new TimeoutException("Mermaid PNG export timed out.")));
            return await tcs.Task;
        }
        finally
        {
            _pendingPngExports.TryRemove(reqId, out _);
        }
    }

    public void DisposeWebView()
    {
        _isLoaded = false;
        try { WebView.Dispose(); } catch { }
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var typeEl)) return;
            var type = typeEl.GetString();
            var payload = root.TryGetProperty("payload", out var pEl) ? pEl : default;

            switch (type)
            {
                case "mermaidReady":
                    _isLoaded = true;
                    WebView2Host.ApplyDefaultBackground(WebView, _pendingBackdrop);
                    _ = WebView.ExecuteScriptAsync($"window.setBackdrop && window.setBackdrop({JsonSerializer.Serialize(_pendingBackdrop.ToString().ToLowerInvariant())});");
                    _ = WebView.ExecuteScriptAsync($"window.setZoom && window.setZoom({_pendingZoom});");
                    PushSource();
                    break;

                case "mermaidRendered":
                {
                    bool ok = payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("ok", out var okEl) && okEl.GetBoolean();
                    int w = payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("width", out var wEl) && wEl.ValueKind == JsonValueKind.Number ? wEl.GetInt32() : 0;
                    int h = payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("height", out var hEl) && hEl.ValueKind == JsonValueKind.Number ? hEl.GetInt32() : 0;
                    int ms = payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("durationMs", out var msEl) && msEl.ValueKind == JsonValueKind.Number ? msEl.GetInt32() : 0;
                    string? err = payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("error", out var errEl) && errEl.ValueKind == JsonValueKind.String ? errEl.GetString() : null;
                    Rendered?.Invoke(ok, w, h, ms, err);
                    break;
                }

                case "zoomChanged":
                {
                    if (payload.ValueKind == JsonValueKind.Number)
                        ZoomChangedFromViewport?.Invoke(payload.GetInt32());
                    break;
                }

                case "mermaidPngExported":
                {
                    if (payload.ValueKind != JsonValueKind.Object) return;
                    var reqId = payload.TryGetProperty("requestId", out var idEl) ? idEl.GetString() : null;
                    if (string.IsNullOrEmpty(reqId) || !_pendingPngExports.TryRemove(reqId, out var tcs)) return;
                    bool ok = payload.TryGetProperty("ok", out var okEl) && okEl.GetBoolean();
                    if (ok && payload.TryGetProperty("base64", out var b64El) && b64El.GetString() is { Length: > 0 } b64)
                    {
                        tcs.TrySetResult(Convert.FromBase64String(b64));
                    }
                    else
                    {
                        var errMsg = payload.TryGetProperty("error", out var errEl) ? errEl.GetString() : "Mermaid PNG export failed.";
                        tcs.TrySetException(PlantUmlServiceException.ExportError(errMsg ?? "Mermaid PNG export failed."));
                    }
                    break;
                }
            }
        }
        catch { }
    }
}
