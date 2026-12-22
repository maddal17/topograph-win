using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Topograph.App.ViewModels;

namespace Topograph.App.Controls;

internal static class WebView2Host
{
    private static readonly object EnvLock = new();
    private static Task<CoreWebView2Environment>? _envTask;

    public static Task<CoreWebView2Environment> GetEnvironmentAsync()
    {
        lock (EnvLock)
        {
            if (_envTask is null || _envTask.IsFaulted || _envTask.IsCanceled)
            {
                _envTask = CreateEnvironmentCoreAsync();
            }
            return _envTask;
        }
    }

    private static async Task<CoreWebView2Environment> CreateEnvironmentCoreAsync()
    {
        var userData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Topograph",
            "WebView2");
        Directory.CreateDirectory(userData);
        return await CoreWebView2Environment.CreateAsync(null, userData);
    }

    /// <summary>
    /// Evaluates a JavaScript expression (including async / Promise-returning calls) via CDP Runtime.evaluate
    /// because WebView2.ExecuteScriptAsync does not await Promises.
    /// </summary>
    public static async Task<string?> EvaluateAsyncStringAsync(CoreWebView2 core, string expression)
    {
        var argsJson = JsonSerializer.Serialize(new
        {
            expression,
            awaitPromise = true,
            returnByValue = true
        });

        var cdpResultJson = await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate", argsJson);
        using var doc = JsonDocument.Parse(cdpResultJson);
        var root = doc.RootElement;

        if (root.TryGetProperty("exceptionDetails", out var exc))
        {
            var detail = exc.TryGetProperty("exception", out var inner) && inner.TryGetProperty("description", out var desc)
                ? desc.GetString()
                : exc.TryGetProperty("text", out var txt)
                    ? txt.GetString()
                    : "JavaScript evaluation failed.";
            throw new InvalidOperationException(detail ?? "JavaScript evaluation failed.");
        }

        if (!root.TryGetProperty("result", out var result))
            return null;

        if (!result.TryGetProperty("value", out var val))
            return null;

        return val.ValueKind switch
        {
            JsonValueKind.String => val.GetString(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => val.GetRawText()
        };
    }

    /// <summary>
    /// Parses a WebView2 WebMessageAsJson payload whether JS sent an object or a JSON-stringified object.
    /// </summary>
    public static bool TryParseMessage(string webMessageAsJson, out string? type, out JsonElement payload, out JsonDocument? ownedDoc)
    {
        type = null;
        payload = default;
        ownedDoc = null;
        if (string.IsNullOrWhiteSpace(webMessageAsJson)) return false;

        try
        {
            var doc = JsonDocument.Parse(webMessageAsJson);
            if (doc.RootElement.ValueKind == JsonValueKind.String)
            {
                var innerJson = doc.RootElement.GetString();
                doc.Dispose();
                if (string.IsNullOrWhiteSpace(innerJson)) return false;
                doc = JsonDocument.Parse(innerJson);
            }

            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                doc.Dispose();
                return false;
            }

            ownedDoc = doc;
            if (doc.RootElement.TryGetProperty("type", out var typeProp) && typeProp.ValueKind == JsonValueKind.String)
            {
                type = typeProp.GetString();
            }
            doc.RootElement.TryGetProperty("payload", out payload);
            return !string.IsNullOrEmpty(type);
        }
        catch
        {
            ownedDoc?.Dispose();
            ownedDoc = null;
            return false;
        }
    }

    public static void AttachExternalLinkHandlers(CoreWebView2 core, string virtualHost)
    {
        core.NavigationStarting += (_, e) =>
        {
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri)
                && !string.Equals(uri.Host, virtualHost, StringComparison.OrdinalIgnoreCase)
                && OpenExternalUrlIfSafe(e.Uri))
            {
                e.Cancel = true;
            }
        };

        core.NewWindowRequested += (_, e) =>
        {
            if (OpenExternalUrlIfSafe(e.Uri))
            {
                e.Handled = true;
            }
        };
    }

    public static bool OpenExternalUrlIfSafe(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return false;
        if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme is not ("http" or "https" or "mailto")) return false;
        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void ApplyDefaultBackground(WebView2 webView, CanvasBackdrop backdrop)
    {
        webView.DefaultBackgroundColor = backdrop switch
        {
            CanvasBackdrop.Dark => System.Drawing.Color.FromArgb(255, 22, 25, 34),
            CanvasBackdrop.Grid => System.Drawing.Color.FromArgb(255, 247, 250, 252),
            _ => System.Drawing.Color.FromArgb(255, 245, 247, 250)
        };
    }

    public static void NotifyVisibleResize(WebView2 webView, bool isLoaded)
    {
        if (isLoaded && webView.CoreWebView2 is not null)
        {
            _ = webView.ExecuteScriptAsync("window.dispatchEvent(new Event('resize'));");
        }
    }
}
