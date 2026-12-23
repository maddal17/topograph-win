using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class MarkdownPreviewControl : UserControl
{
    private const string VirtualHost = "topograph-markdown.local";
    private bool _isInitialized;
    private bool _isLoaded;
    private ulong _lastRevision = ulong.MaxValue;
    private ulong _lastEmbedRevision = ulong.MaxValue;
    private string _lastDocIdentity = string.Empty;
    private int _lastZoom = 100;
    private CanvasBackdrop _lastBackdrop = CanvasBackdrop.Grid;
    private bool _hasInitializedNonces;
    private Guid _lastReloadNonce;

    private string _pendingMarkdown = string.Empty;
    private string _pendingEmbeddedJson = "[]";
    private ulong _pendingEmbedRevision;
    private string? _pendingDocumentPath;
    private string _pendingDocIdentity = string.Empty;
    private ulong _pendingRevision;
    private int _pendingZoom = 100;
    private CanvasBackdrop _pendingBackdrop = CanvasBackdrop.Grid;
    private string? _markdownResourceDir;

    public event Action<int, int>? Rendered;
    public event Action<int>? ZoomChangedFromViewport;
    public event Action<string, string>? CopyTextRequested;

    public MarkdownPreviewControl()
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

            var mdDir = ResolveMarkdownResourceDir();
            if (mdDir is not null)
            {
                _markdownResourceDir = mdDir;
                WebView.CoreWebView2.AddWebResourceRequestedFilter($"https://{VirtualHost}/*", CoreWebView2WebResourceContext.All);
                WebView.CoreWebView2.WebResourceRequested += OnWebResourceRequested;
                WebView.Source = new Uri($"https://{VirtualHost}/markdown.html");
            }
            else
            {
                FallbackBanner.Visibility = Visibility.Visible;
                FallbackMessage.Text = "Bundled Markdown preview resources were not found.";
            }
        }
        catch (Exception ex)
        {
            FallbackBanner.Visibility = Visibility.Visible;
            FallbackMessage.Text = $"WebView2 initialization failed: {ex.Message}";
        }
    }

    public void UpdateState(
        string markdown,
        string? documentPath,
        string docIdentity,
        ulong revision,
        int zoomPercent,
        CanvasBackdrop backdrop,
        Guid reloadNonce,
        string embeddedPlantUmlJson = "[]",
        ulong embeddedRevision = 0)
    {
        bool switchedDoc = _lastDocIdentity != docIdentity;
        bool revChanged = _lastRevision != revision;
        bool embedChanged = _lastEmbedRevision != embeddedRevision;

        _pendingMarkdown = markdown ?? string.Empty;
        Interlocked.Exchange(ref _pendingEmbeddedJson, string.IsNullOrEmpty(embeddedPlantUmlJson) ? "[]" : embeddedPlantUmlJson);
        _pendingEmbedRevision = embeddedRevision;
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
            _lastEmbedRevision = embeddedRevision;
            LoadDocument(preserveScroll: !switchedDoc);
        }
        else if (embedChanged)
        {
            _lastEmbedRevision = embeddedRevision;
            RefreshEmbeddedPlantUml();
        }
    }

    public async Task<int> InspectEmbeddedPlantUmlCountAsync()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return 0;
        var res = await WebView.ExecuteScriptAsync("document.querySelectorAll('.puml-embed:not(.mmd-embed) .puml-embed-canvas svg').length");
        return int.TryParse(res?.Trim(), out int count) ? count : 0;
    }

    public async Task<int> InspectEmbeddedMermaidCountAsync()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return 0;
        var res = await WebView.ExecuteScriptAsync("document.querySelectorAll('.mmd-embed .puml-embed-canvas svg').length");
        return int.TryParse(res?.Trim(), out int count) ? count : 0;
    }

    public async Task<bool> HasFrontmatterBarAsync()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return false;
        var res = await WebView.ExecuteScriptAsync("document.querySelector('.md-frontmatter-bar') !== null");
        return string.Equals(res?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
    }

    public void DisposeWebView()
    {
        _isLoaded = false;
        try { WebView.Dispose(); } catch { }
    }

    public async Task<bool> ExportPdfAsync(string outputPath)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null)
            throw new InvalidOperationException("Markdown preview is not currently loaded.");
        var settings = WebView.CoreWebView2.Environment.CreatePrintSettings();
        settings.ShouldPrintBackgrounds = true;
        return await WebView.CoreWebView2.PrintToPdfAsync(outputPath, settings);
    }

    public async Task<string> BuildStandaloneHtmlAsync(string title)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null)
            throw new InvalidOperationException("Markdown preview is not currently loaded.");
        const string js = """
            (function() {
                var styles = Array.from(document.querySelectorAll('style')).map(function(s) { return s.outerHTML; }).join('\n');
                var bodyNode = document.querySelector('#content, .markdown-body, main, body');
                var bodyHTML = bodyNode ? bodyNode.innerHTML : document.body.innerHTML;
                return styles + '<!--TOPOGRAPH_SPLIT-->' + bodyHTML;
            })();
            """;
        var jsonRes = await WebView.ExecuteScriptAsync(js);
        var raw = JsonSerializer.Deserialize<string>(jsonRes) ?? string.Empty;
        var parts = raw.Split("<!--TOPOGRAPH_SPLIT-->", 2, StringSplitOptions.None);
        var styles = parts.Length > 0 ? parts[0] : string.Empty;
        var body = parts.Length > 1 ? parts[1] : raw;
        var safeTitle = System.Net.WebUtility.HtmlEncode(title ?? "Document");
        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="UTF-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1.0" />
              <title>{{safeTitle}}</title>
              {{styles}}
              <style>
                body { max-width: 920px; margin: 32px auto; padding: 0 24px; background: #ffffff; color: #1f2328; font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Helvetica, Arial, sans-serif; line-height: 1.6; }
                .puml-block-toolbar { display: none !important; }
              </style>
            </head>
            <body>
              <article class="markdown-body">
                {{body}}
              </article>
            </body>
            </html>
            """;
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        _isLoaded = true;
        ApplyBackdrop(_pendingBackdrop);
        ApplyZoom(_pendingZoom);
        if (!string.IsNullOrEmpty(_pendingDocIdentity))
        {
            LoadDocument(preserveScroll: false);
        }
    }

    private void LoadDocument(bool preserveScroll)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        var url = $"https://{VirtualHost}/doc.md?rev={_pendingRevision}";
        var embedUrl = $"https://{VirtualHost}/doc-embeds.json?rev={_pendingEmbedRevision}";
        var preserve = preserveScroll ? "true" : "false";
        _ = WebView.ExecuteScriptAsync($"window.loadMarkdownFromURL('{url}', {preserve}, '{embedUrl}');");
    }

    private void RefreshEmbeddedPlantUml()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        var embedUrl = $"https://{VirtualHost}/doc-embeds.json?rev={_pendingEmbedRevision}";
        _ = WebView.ExecuteScriptAsync($"window.loadEmbeddedPlantUMLFromURL('{embedUrl}');");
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

        var path = uri.AbsolutePath;
        if (path.StartsWith("/doc.md", StringComparison.OrdinalIgnoreCase))
        {
            var ms = new MemoryStream(Encoding.UTF8.GetBytes(_pendingMarkdown ?? string.Empty));
            e.Response = WebView.CoreWebView2.Environment.CreateWebResourceResponse(
                ms,
                200,
                "OK",
                "Content-Type: text/markdown; charset=utf-8\r\nCache-Control: no-store");
            return;
        }

        if (path.StartsWith("/doc-embeds.json", StringComparison.OrdinalIgnoreCase))
        {
            var json = Volatile.Read(ref _pendingEmbeddedJson) ?? "[]";
            var ms = new MemoryStream(Encoding.UTF8.GetBytes(json));
            e.Response = WebView.CoreWebView2.Environment.CreateWebResourceResponse(
                ms,
                200,
                "OK",
                "Content-Type: application/json; charset=utf-8\r\nCache-Control: no-store");
            return;
        }

        if (path.StartsWith("/doc-asset/", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(_pendingDocumentPath))
        {
            var rel = Uri.UnescapeDataString(path["/doc-asset/".Length..]).TrimStart('/');
            if (rel.Length == 0) return;

            var baseDir = Path.GetDirectoryName(Path.GetFullPath(_pendingDocumentPath));
            if (string.IsNullOrEmpty(baseDir)) return;

            var resolved = Path.GetFullPath(Path.Combine(baseDir, rel.Replace('/', Path.DirectorySeparatorChar)));
            var canonBase = WorkspaceScanner.CanonicalPath(baseDir);
            var canonTarget = WorkspaceScanner.CanonicalPath(resolved);
            var sep = canonBase.EndsWith(Path.DirectorySeparatorChar) ? string.Empty : Path.DirectorySeparatorChar.ToString();
            if (!canonTarget.StartsWith(canonBase + sep, StringComparison.OrdinalIgnoreCase) || !File.Exists(resolved))
            {
                return;
            }

            try
            {
                var bytes = File.ReadAllBytes(resolved);
                var mime = MimeTypeForExtension(Path.GetExtension(resolved));
                e.Response = WebView.CoreWebView2.Environment.CreateWebResourceResponse(
                    new MemoryStream(bytes),
                    200,
                    "OK",
                    $"Content-Type: {mime}\r\nCache-Control: no-store");
            }
            catch { }
            return;
        }

        if (uri.Host.Equals(VirtualHost, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(_markdownResourceDir))
        {
            var relRes = Uri.UnescapeDataString(path).TrimStart('/');
            if (string.IsNullOrEmpty(relRes)) relRes = "markdown.html";

            var fullRoot = Path.GetFullPath(_markdownResourceDir);
            var fullFile = Path.GetFullPath(Path.Combine(fullRoot, relRes.Replace('/', Path.DirectorySeparatorChar)));
            var sepRes = fullRoot.EndsWith(Path.DirectorySeparatorChar) ? string.Empty : Path.DirectorySeparatorChar.ToString();
            if (!fullFile.StartsWith(fullRoot + sepRes, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullFile))
            {
                return;
            }

            try
            {
                var mime = MimeTypeForExtension(Path.GetExtension(fullFile));
                e.Response = WebView.CoreWebView2.Environment.CreateWebResourceResponse(
                    new MemoryStream(File.ReadAllBytes(fullFile)),
                    200,
                    "OK",
                    $"Content-Type: {mime}");
            }
            catch { }
        }
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!WebView2Host.TryParseMessage(e.WebMessageAsJson, out var type, out var payload, out var doc)) return;
        using (doc)
        {
            if (type == "markdownRendered" && payload.ValueKind == JsonValueKind.Object)
            {
                int ms = payload.TryGetProperty("durationMs", out var msEl) ? msEl.GetInt32() : 1;
                int words = payload.TryGetProperty("wordCount", out var wEl) ? wEl.GetInt32() : 0;
                Rendered?.Invoke(ms, words);
            }
            else if (type == "copyText" && payload.ValueKind == JsonValueKind.Object)
            {
                var text = payload.TryGetProperty("text", out var tEl) ? (tEl.GetString() ?? string.Empty) : string.Empty;
                var label = payload.TryGetProperty("label", out var lEl) ? (lEl.GetString() ?? "text") : "text";
                if (text.Length > 0) CopyTextRequested?.Invoke(text, label);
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

    private static string MimeTypeForExtension(string ext) => ext.TrimStart('.').ToLowerInvariant() switch
    {
        "html" or "htm" => "text/html; charset=utf-8",
        "js" or "mjs" => "application/javascript; charset=utf-8",
        "css" => "text/css; charset=utf-8",
        "json" => "application/json; charset=utf-8",
        "png" => "image/png",
        "jpg" or "jpeg" => "image/jpeg",
        "gif" => "image/gif",
        "webp" => "image/webp",
        "svg" => "image/svg+xml",
        "bmp" => "image/bmp",
        _ => "application/octet-stream"
    };

    private static string? ResolveMarkdownResourceDir()
    {
        var baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "Resources", "markdown"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "resources", "markdown"))
        ];
        return candidates.FirstOrDefault(d => File.Exists(Path.Combine(d, "markdown.html")));
    }
}
