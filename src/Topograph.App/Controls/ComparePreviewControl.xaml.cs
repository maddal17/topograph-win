using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public partial class ComparePreviewControl : UserControl
{
    private const string VirtualHost = "topograph-shared.local";
    private bool _isInitialized;
    private bool _isLoaded;

    private ulong _lastPayloadRevision;
    private Guid _lastSessionNonce;
    private string _lastOptionsSig = string.Empty;
    private bool _lastBlinkBase;
    private int _lastZoom = 100;
    private CanvasBackdrop _lastBackdrop = CanvasBackdrop.Grid;
    private bool _hasInitializedNonces;
    private Guid _lastZoomFitNonce;
    private Guid _lastFocusNonce;

    private string _pendingPayloadJson = string.Empty;
    private ulong _pendingPayloadRevision;
    private CanvasBackdrop _pendingBackdrop = CanvasBackdrop.Grid;
    private CompareLens _pendingLens = CompareLens.Diff;
    private double _pendingOnionOpacity = 0.5;
    private double _pendingContextOpacity = 0.36;
    private bool _pendingAutoAlign = true;
    private bool _pendingShowAdded = true;
    private bool _pendingShowRemoved = true;
    private bool _pendingShowModified = true;
    private bool _pendingShowMoved = true;
    private string? _pendingSelectedItemId;

    public event Action<string?, double>? CompareReady;
    public event Action<string>? CompareError;
    public event Action<string>? CompareItemSelected;
    public event Action<CompareLens>? CompareLensRequested;
    public event Action<int>? ZoomChangedFromViewport;

    public ComparePreviewControl()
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

            var sharedRoot = ResolveSharedResourceRootDir();
            if (sharedRoot is not null)
            {
                WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    VirtualHost,
                    sharedRoot,
                    CoreWebView2HostResourceAccessKind.Allow);
                WebView.Source = new Uri($"https://{VirtualHost}/compare/compare.html");
            }
            else
            {
                FallbackBanner.Visibility = Visibility.Visible;
                FallbackMessage.Text = "Bundled Compare overlay resources were not found.";
            }
        }
        catch (Exception ex)
        {
            FallbackBanner.Visibility = Visibility.Visible;
            FallbackMessage.Text = $"WebView2 initialization failed: {ex.Message}";
        }
    }

    public void UpdateState(
        string payloadJson,
        ulong payloadRevision,
        Guid sessionNonce,
        CompareLens lens,
        double onionOpacity,
        double contextOpacity,
        bool autoAlign,
        bool showAdded,
        bool showRemoved,
        bool showModified,
        bool showMoved,
        string? selectedItemId,
        string? focusItemId,
        Guid focusNonce,
        bool isBlinkingBase,
        CanvasBackdrop backdrop,
        int zoomPercent,
        Guid zoomFitNonce)
    {
        _pendingLens = lens;
        _pendingOnionOpacity = onionOpacity;
        _pendingContextOpacity = contextOpacity;
        _pendingAutoAlign = autoAlign;
        _pendingShowAdded = showAdded;
        _pendingShowRemoved = showRemoved;
        _pendingShowModified = showModified;
        _pendingShowMoved = showMoved;
        _pendingSelectedItemId = selectedItemId;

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
            _lastFocusNonce = focusNonce;
        }

        bool sessionChanged = _lastSessionNonce != sessionNonce;
        if (sessionChanged)
        {
            _lastSessionNonce = sessionNonce;
        }

        if (_lastPayloadRevision != payloadRevision && !string.IsNullOrEmpty(payloadJson))
        {
            _lastPayloadRevision = payloadRevision;
            _pendingPayloadJson = payloadJson;
            _pendingPayloadRevision = payloadRevision;
            ApplyPayload(payloadJson, preserveView: !sessionChanged);
        }

        var optionsSig = $"{lens}|{onionOpacity:F2}|{contextOpacity:F2}|{autoAlign}|{showAdded}|{showRemoved}|{showModified}|{showMoved}|{selectedItemId ?? ""}";
        if (_lastOptionsSig != optionsSig)
        {
            _lastOptionsSig = optionsSig;
            ApplyOptions();
        }

        if (_lastBlinkBase != isBlinkingBase)
        {
            _lastBlinkBase = isBlinkingBase;
            if (_isLoaded && WebView.CoreWebView2 is not null) _ = WebView.ExecuteScriptAsync($"window.setBlinkBase({(isBlinkingBase ? "true" : "false")});");
        }

        if (_lastZoom != zoomPercent)
        {
            _lastZoom = zoomPercent;
            if (_isLoaded && WebView.CoreWebView2 is not null) _ = WebView.ExecuteScriptAsync($"window.setZoom({zoomPercent});");
        }

        if (_lastZoomFitNonce != zoomFitNonce)
        {
            _lastZoomFitNonce = zoomFitNonce;
            if (_isLoaded && WebView.CoreWebView2 is not null) _ = WebView.ExecuteScriptAsync("window.zoomToFit();");
        }

        if (_lastFocusNonce != focusNonce && !string.IsNullOrEmpty(focusItemId))
        {
            _lastFocusNonce = focusNonce;
            if (_isLoaded && WebView.CoreWebView2 is not null)
            {
                var lit = JsonSerializer.Serialize(focusItemId);
                _ = WebView.ExecuteScriptAsync($"window.focusDiffItem({lit});");
            }
        }
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        _isLoaded = true;
        ApplyBackdrop(_pendingBackdrop);
        ApplyOptions();
        if (_lastBlinkBase && WebView.CoreWebView2 is not null)
        {
            _ = WebView.ExecuteScriptAsync("window.setBlinkBase(true);");
        }
        if (!string.IsNullOrEmpty(_pendingPayloadJson))
        {
            ApplyPayload(_pendingPayloadJson, preserveView: false);
        }
        if (_lastZoom != 100 && WebView.CoreWebView2 is not null)
        {
            _ = WebView.ExecuteScriptAsync($"window.setZoom({_lastZoom});");
        }
    }

    private void ApplyPayload(string json, bool preserveView)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null || string.IsNullOrEmpty(json)) return;
        var b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        _ = WebView.ExecuteScriptAsync($"window.setComparePayload('{b64}', {(preserveView ? "true" : "false")});");
    }

    private void ApplyOptions()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        var json = JsonSerializer.Serialize(new
        {
            lens = _pendingLens.WireValue(),
            onionOpacity = _pendingOnionOpacity,
            contextOpacity = _pendingContextOpacity,
            autoAlign = _pendingAutoAlign,
            showAdded = _pendingShowAdded,
            showRemoved = _pendingShowRemoved,
            showModified = _pendingShowModified,
            showMoved = _pendingShowMoved,
            selectedItemId = _pendingSelectedItemId
        });
        _ = WebView.ExecuteScriptAsync($"window.setCompareOptions({json});");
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
                case "compareReady":
                    string? strategy = payload.TryGetProperty("strategy", out var sp) ? sp.GetString() : null;
                    double drift = payload.TryGetProperty("layoutDriftPx", out var dp) ? dp.GetDouble() : 0;
                    CompareReady?.Invoke(strategy, drift);
                    break;
                case "compareError":
                    CompareError?.Invoke(payload.GetString() ?? "Compare render failed.");
                    break;
                case "compareItemSelected":
                    if (payload.TryGetProperty("itemId", out var idp) && idp.GetString() is { } id)
                        CompareItemSelected?.Invoke(id);
                    break;
                case "compareLensRequested":
                    var rawLens = payload.GetString();
                    var lens = rawLens switch
                    {
                        "onion" => CompareLens.Onion,
                        "swipe" => CompareLens.Swipe,
                        "split" => CompareLens.Split,
                        _ => CompareLens.Diff
                    };
                    CompareLensRequested?.Invoke(lens);
                    break;
                case "zoomChanged":
                    int val = payload.GetInt32();
                    _lastZoom = val;
                    ZoomChangedFromViewport?.Invoke(val);
                    break;
            }
        }
    }

    private static string? ResolveSharedResourceRootDir()
    {
        var baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "Resources"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "resources"))
        ];
        return candidates.FirstOrDefault(d => File.Exists(Path.Combine(d, "compare", "compare.html")));
    }
}
