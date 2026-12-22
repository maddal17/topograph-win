using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Topograph.App.ViewModels;

namespace Topograph.App.Controls;

public partial class SwaggerPreviewControl : UserControl
{
    private const string VirtualHost = "topograph-swagger.local";
    private bool _isInitialized;
    private bool _isLoaded;
    private ulong _lastRevision = ulong.MaxValue;
    private string _lastDocIdentity = string.Empty;
    private int _lastZoom = 100;
    private CanvasBackdrop _lastBackdrop = CanvasBackdrop.Grid;
    private bool _hasInitializedNonces;
    private Guid _lastReloadNonce;

    private string _pendingSpecText = string.Empty;
    private string? _pendingDocumentPath;
    private string _pendingDocIdentity = string.Empty;
    private ulong _pendingRevision;
    private int _pendingZoom = 100;
    private CanvasBackdrop _pendingBackdrop = CanvasBackdrop.Grid;
    private string? _swaggerResourceDir;

    public event Action<int, int, string?>? Rendered;
    public event Action<int, string>? ErrorOccurred;
    public event Action<int>? ZoomChangedFromViewport;

    public SwaggerPreviewControl()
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

            WebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            WebView.CoreWebView2.Settings.AreDevToolsEnabled = true;
            WebView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;
            WebView2Host.AttachExternalLinkHandlers(WebView.CoreWebView2, VirtualHost);
            WebView.NavigationCompleted += OnNavigationCompleted;

            var swaggerDir = ResolveSwaggerResourceDir();
            if (swaggerDir is not null)
            {
                _swaggerResourceDir = swaggerDir;
                WebView.CoreWebView2.AddWebResourceRequestedFilter($"https://{VirtualHost}/*", CoreWebView2WebResourceContext.All);
                WebView.CoreWebView2.WebResourceRequested += OnWebResourceRequested;
                WebView.Source = new Uri($"https://{VirtualHost}/swagger.html");
            }
            else
            {
                FallbackBanner.Visibility = Visibility.Visible;
                FallbackMessage.Text = "Bundled Swagger / OpenAPI preview resources were not found.";
            }
        }
        catch (Exception ex)
        {
            FallbackBanner.Visibility = Visibility.Visible;
            FallbackMessage.Text = $"WebView2 initialization failed: {ex.Message}";
        }
    }

    public void UpdateState(
        string specText,
        string? documentPath,
        string docIdentity,
        ulong revision,
        int zoomPercent,
        CanvasBackdrop backdrop,
        Guid reloadNonce)
    {
        bool switchedDoc = _lastDocIdentity != docIdentity;
        bool revChanged = _lastRevision != revision;

        _pendingSpecText = specText ?? string.Empty;
        _pendingDocumentPath = documentPath;
        _pendingDocIdentity = docIdentity;
        _pendingRevision = revision;

        if (_lastBackdrop != backdrop)
        {
            _lastBackdrop = backdrop;
            _pendingBackdrop = backdrop;
            ApplyBackdrop(backdrop);
        }

        if (_lastZoom != zoomPercent)
        {
            _lastZoom = zoomPercent;
            _pendingZoom = zoomPercent;
            ApplyZoom(zoomPercent);
        }

        if (!_hasInitializedNonces)
        {
            _hasInitializedNonces = true;
            _lastReloadNonce = reloadNonce;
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

        if (switchedDoc || revChanged)
        {
            _lastDocIdentity = docIdentity;
            _lastRevision = revision;
            LoadSpec();
        }
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        _isLoaded = true;
        ApplyBackdrop(_pendingBackdrop);
        ApplyZoom(_pendingZoom);
        if (!string.IsNullOrEmpty(_pendingDocIdentity))
        {
            LoadSpec();
        }
    }

    private void LoadSpec()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        var isYaml = IsYamlSpec(_pendingDocumentPath, _pendingSpecText);
        var url = isYaml
            ? $"https://{VirtualHost}/spec.yaml?rev={_pendingRevision}"
            : $"https://{VirtualHost}/spec.json?rev={_pendingRevision}";
        _ = WebView.ExecuteScriptAsync($"window.loadSpecFromURL('{url}');");
    }

    private void ApplyBackdrop(CanvasBackdrop backdrop)
    {
        WebView2Host.ApplyDefaultBackground(WebView, backdrop);
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        _ = WebView.ExecuteScriptAsync($"window.setBackdrop('{backdrop.ToString().ToLowerInvariant()}');");
    }

    private void ApplyZoom(int zoom)
    {
        int clamped = Math.Clamp(zoom, 25, 250);
        if (_isLoaded && WebView.CoreWebView2 is not null)
        {
            WebView.ZoomFactor = clamped / 100.0;
            _ = WebView.ExecuteScriptAsync($"window.syncZoomState({clamped});");
        }
    }

    private void OnWebResourceRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        if (WebView.CoreWebView2 is null) return;
        if (!Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri)) return;
        if (!uri.Host.Equals(VirtualHost, StringComparison.OrdinalIgnoreCase)) return;

        var path = uri.AbsolutePath;
        if (path.StartsWith("/spec", StringComparison.OrdinalIgnoreCase))
        {
            var mime = path.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase)
                ? "text/yaml; charset=utf-8"
                : "application/json; charset=utf-8";
            var ms = new MemoryStream(Encoding.UTF8.GetBytes(_pendingSpecText ?? string.Empty));
            e.Response = WebView.CoreWebView2.Environment.CreateWebResourceResponse(
                ms,
                200,
                "OK",
                $"Content-Type: {mime}\r\nCache-Control: no-store");
            return;
        }

        if (!string.IsNullOrEmpty(_swaggerResourceDir))
        {
            TryServeStaticResource(e, _swaggerResourceDir, path);
        }
    }

    private void TryServeStaticResource(CoreWebView2WebResourceRequestedEventArgs e, string rootDir, string requestPath)
    {
        var rel = Uri.UnescapeDataString(requestPath).TrimStart('/');
        if (string.IsNullOrEmpty(rel)) rel = "swagger.html";

        var fullRoot = Path.GetFullPath(rootDir);
        var fullFile = Path.GetFullPath(Path.Combine(fullRoot, rel.Replace('/', Path.DirectorySeparatorChar)));
        var sep = fullRoot.EndsWith(Path.DirectorySeparatorChar) ? string.Empty : Path.DirectorySeparatorChar.ToString();
        if (!fullFile.StartsWith(fullRoot + sep, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullFile))
        {
            return;
        }

        var mime = Path.GetExtension(fullFile).ToLowerInvariant() switch
        {
            ".html" or ".htm" => "text/html; charset=utf-8",
            ".js" or ".mjs" => "application/javascript; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".json" => "application/json; charset=utf-8",
            ".svg" => "image/svg+xml",
            ".png" => "image/png",
            ".woff2" => "font/woff2",
            _ => "application/octet-stream"
        };
        var ms = new MemoryStream(File.ReadAllBytes(fullFile));
        e.Response = WebView.CoreWebView2!.Environment.CreateWebResourceResponse(
            ms,
            200,
            "OK",
            $"Content-Type: {mime}");
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!WebView2Host.TryParseMessage(e.WebMessageAsJson, out var type, out var payload, out var doc)) return;
        using (doc)
        {
            if (type == "swaggerRendered" && payload.ValueKind == JsonValueKind.Object)
            {
                int ms = payload.TryGetProperty("durationMs", out var msEl) ? msEl.GetInt32() : 1;
                int endpoints = payload.TryGetProperty("endpointCount", out var epEl) ? epEl.GetInt32() : 0;
                string? title = payload.TryGetProperty("title", out var tEl) && tEl.ValueKind == JsonValueKind.String
                    ? tEl.GetString()
                    : null;
                Rendered?.Invoke(ms, endpoints, title);
            }
            else if (type == "swaggerError" && payload.ValueKind == JsonValueKind.Object)
            {
                int line = payload.TryGetProperty("line", out var lineEl) ? lineEl.GetInt32() : 1;
                string msg = payload.TryGetProperty("message", out var msgEl) ? (msgEl.GetString() ?? "Parse error") : "Parse error";
                ErrorOccurred?.Invoke(line, msg);
            }
            else if (type == "zoomChanged" && payload.ValueKind == JsonValueKind.Number)
            {
                int val = payload.GetInt32();
                _lastZoom = val;
                ApplyZoom(val);
                ZoomChangedFromViewport?.Invoke(val);
            }
        }
    }

    private static bool IsYamlSpec(string? path, string content)
    {
        var ext = Path.GetExtension(path ?? string.Empty).TrimStart('.').ToLowerInvariant();
        if (ext is "yaml" or "yml") return true;
        var trimmed = (content ?? string.Empty).TrimStart();
        return !trimmed.StartsWith('{') && !trimmed.StartsWith('[');
    }

    private static string? ResolveSwaggerResourceDir()
    {
        var baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "Resources", "swagger"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "resources", "swagger"))
        ];
        return candidates.FirstOrDefault(d => File.Exists(Path.Combine(d, "swagger.html")));
    }
}
