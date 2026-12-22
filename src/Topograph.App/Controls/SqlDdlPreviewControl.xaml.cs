using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Topograph.App.ViewModels;
using Topograph.Core;

namespace Topograph.App.Controls;

public sealed class SqlDdlInspectorState
{
    public sealed class ViewOptions
    {
        public bool ShowTypes { get; set; } = true;
        public bool ShowConstraints { get; set; } = true;
        public bool ShowIndexes { get; set; } = true;
        public bool ShowEnums { get; set; } = true;
        public string Routing { get; set; } = "orthogonal";
    }

    public sealed record TableSummary(string Key, string Name, IReadOnlyList<string> Columns);

    public sealed record ColumnInfo(
        string Id,
        int Index,
        string Name,
        string Type,
        bool Pk,
        bool NotNull,
        bool Unique,
        bool Increment,
        string DefaultValue,
        string Note);

    public sealed record IndexInfo(
        string Id,
        int Index,
        string Name,
        IReadOnlyList<string> Columns,
        bool Unique,
        string Type);

    public sealed record RelationSummary(
        string Id,
        string Name,
        string OtherTable,
        IReadOnlyList<string> FromColumns,
        IReadOnlyList<string> ToColumns,
        string Cardinality,
        string OnDelete);

    public sealed record TableDetail(
        string Key,
        string Schema,
        string Name,
        string Color,
        string Note,
        string Group,
        bool Collapsed,
        int Line,
        IReadOnlyList<ColumnInfo> Columns,
        IReadOnlyList<IndexInfo> Indexes,
        IReadOnlyList<RelationSummary> OutgoingRelations,
        IReadOnlyList<RelationSummary> IncomingRelations);

    public sealed record RelationDetail(
        string Id,
        string Name,
        string FromTable,
        IReadOnlyList<string> FromColumns,
        string ToTable,
        IReadOnlyList<string> ToColumns,
        string Cardinality,
        string OnDelete,
        string OnUpdate);

    public sealed record EnumDetail(
        string Key,
        string Schema,
        string Name,
        IReadOnlyList<string> Values);

    public string SelectedType { get; set; } = "none";
    public string SelectedId { get; set; } = string.Empty;
    public SqlSchemaSyntax Syntax { get; set; } = SqlSchemaSyntax.Sql;
    public SqlDialect Dialect { get; set; } = SqlDialect.PostgreSql;
    public int TableCount { get; set; }
    public int RelationCount { get; set; }
    public int EnumCount { get; set; }
    public IReadOnlyList<TableSummary> AllTables { get; set; } = [];
    public IReadOnlyList<string> AllEnums { get; set; } = [];
    public ViewOptions Options { get; set; } = new();
    public TableDetail? SelectedTable { get; set; }
    public RelationDetail? SelectedRelation { get; set; }
    public EnumDetail? SelectedEnum { get; set; }

    public static SqlDdlInspectorState Parse(JsonElement el)
    {
        var s = new SqlDdlInspectorState();
        if (el.ValueKind != JsonValueKind.Object) return s;

        s.SelectedType = GetStr(el, "selectedType", "none");
        s.SelectedId = GetStr(el, "selectedId", string.Empty);
        if (SqlSchemaSyntaxExtensions.TryParseRaw(GetStr(el, "syntax", "")) is { } syn) s.Syntax = syn;
        if (SqlDialectExtensions.TryParseRaw(GetStr(el, "dialect", "")) is { } dia) s.Dialect = dia;
        s.TableCount = GetInt(el, "tableCount", 0);
        s.RelationCount = GetInt(el, "relationCount", 0);
        s.EnumCount = GetInt(el, "enumCount", 0);
        s.AllEnums = GetStrList(el, "allEnums");

        if (el.TryGetProperty("allTables", out var tablesEl) && tablesEl.ValueKind == JsonValueKind.Array)
        {
            var list = new List<TableSummary>();
            foreach (var item in tablesEl.EnumerateArray())
            {
                var key = GetStr(item, "key", "");
                var name = GetStr(item, "name", "");
                if (key.Length > 0 && name.Length > 0)
                    list.Add(new TableSummary(key, name, GetStrList(item, "columns")));
            }
            s.AllTables = list;
        }

        if (el.TryGetProperty("viewOptions", out var vo) && vo.ValueKind == JsonValueKind.Object)
        {
            s.Options = new ViewOptions
            {
                ShowTypes = GetBool(vo, "showTypes", true),
                ShowConstraints = GetBool(vo, "showConstraints", true),
                ShowIndexes = GetBool(vo, "showIndexes", true),
                ShowEnums = GetBool(vo, "showEnums", true),
                Routing = GetStr(vo, "routing", "orthogonal")
            };
        }

        if (el.TryGetProperty("selectedTable", out var td) && td.ValueKind == JsonValueKind.Object)
        {
            var key = GetStr(td, "key", "");
            if (key.Length > 0)
            {
                var cols = new List<ColumnInfo>();
                if (td.TryGetProperty("columns", out var colsEl) && colsEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var c in colsEl.EnumerateArray())
                    {
                        cols.Add(new ColumnInfo(
                            GetStr(c, "id", Guid.NewGuid().ToString("N")),
                            GetInt(c, "index", cols.Count),
                            GetStr(c, "name", ""),
                            GetStr(c, "type", ""),
                            GetBool(c, "pk", false),
                            GetBool(c, "notNull", false),
                            GetBool(c, "unique", false),
                            GetBool(c, "increment", false),
                            GetStr(c, "defaultValue", ""),
                            GetStr(c, "note", "")));
                    }
                }
                var idxs = new List<IndexInfo>();
                if (td.TryGetProperty("indexes", out var idxEl) && idxEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var ix in idxEl.EnumerateArray())
                    {
                        idxs.Add(new IndexInfo(
                            GetStr(ix, "id", Guid.NewGuid().ToString("N")),
                            GetInt(ix, "index", idxs.Count),
                            GetStr(ix, "name", ""),
                            GetStrList(ix, "columns"),
                            GetBool(ix, "unique", false),
                            GetStr(ix, "type", "")));
                    }
                }
                s.SelectedTable = new TableDetail(
                    key,
                    GetStr(td, "schema", ""),
                    GetStr(td, "name", ""),
                    GetStr(td, "color", "#2563EB"),
                    GetStr(td, "note", ""),
                    GetStr(td, "group", ""),
                    GetBool(td, "collapsed", false),
                    GetInt(td, "line", 1),
                    cols,
                    idxs,
                    ParseRelSummaries(td, "outgoingRelations"),
                    ParseRelSummaries(td, "incomingRelations"));
            }
        }

        if (el.TryGetProperty("selectedRelation", out var rd) && rd.ValueKind == JsonValueKind.Object)
        {
            var id = GetStr(rd, "id", "");
            if (id.Length > 0)
            {
                s.SelectedRelation = new RelationDetail(
                    id,
                    GetStr(rd, "name", ""),
                    GetStr(rd, "fromTable", ""),
                    GetStrList(rd, "fromColumns"),
                    GetStr(rd, "toTable", ""),
                    GetStrList(rd, "toColumns"),
                    GetStr(rd, "cardinality", "n:1"),
                    GetStr(rd, "onDelete", "NO ACTION"),
                    GetStr(rd, "onUpdate", "NO ACTION"));
            }
        }

        if (el.TryGetProperty("selectedEnum", out var ed) && ed.ValueKind == JsonValueKind.Object)
        {
            var key = GetStr(ed, "key", "");
            if (key.Length > 0)
            {
                s.SelectedEnum = new EnumDetail(
                    key,
                    GetStr(ed, "schema", ""),
                    GetStr(ed, "name", ""),
                    GetStrList(ed, "values"));
            }
        }

        return s;
    }

    private static List<RelationSummary> ParseRelSummaries(JsonElement obj, string propName)
    {
        var list = new List<RelationSummary>();
        if (!obj.TryGetProperty(propName, out var arr) || arr.ValueKind != JsonValueKind.Array) return list;
        foreach (var r in arr.EnumerateArray())
        {
            list.Add(new RelationSummary(
                GetStr(r, "id", Guid.NewGuid().ToString("N")),
                GetStr(r, "name", ""),
                GetStr(r, "otherTable", ""),
                GetStrList(r, "fromColumns"),
                GetStrList(r, "toColumns"),
                GetStr(r, "cardinality", "n:1"),
                GetStr(r, "onDelete", "")));
        }
        return list;
    }

    private static string GetStr(JsonElement el, string name, string fallback) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? (p.GetString() ?? fallback) : fallback;

    private static int GetInt(JsonElement el, string name, int fallback) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number ? (int)Math.Round(p.GetDouble()) : fallback;

    private static bool GetBool(JsonElement el, string name, bool fallback) =>
        el.TryGetProperty(name, out var p) && (p.ValueKind is JsonValueKind.True or JsonValueKind.False) ? p.GetBoolean() : fallback;

    private static IReadOnlyList<string> GetStrList(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array) return [];
        var res = new List<string>();
        foreach (var item in arr.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { } str)
                res.Add(str);
        }
        return res;
    }
}

public partial class SqlDdlPreviewControl : UserControl, ISqlDdlCanvasBridge
{
    private const string VirtualHost = "topograph-sqlddl.local";
    private bool _isInitialized;
    private bool _isLoaded;
    private bool _hasInitializedNonces;

    private ulong _lastImportRevision;
    private string _lastDocIdentity = string.Empty;
    private int _lastZoom = 100;
    private CanvasBackdrop _lastBackdrop = CanvasBackdrop.Grid;
    private Guid _lastZoomFitNonce;
    private Guid _lastReloadNonce;

    private string _pendingSource = string.Empty;
    private string _pendingDocIdentity = string.Empty;
    private ulong _pendingRevision;
    private SqlSchemaSyntax _pendingSyntax = SqlSchemaSyntax.Sql;
    private int _pendingZoom = 100;
    private CanvasBackdrop _pendingBackdrop = CanvasBackdrop.Grid;

    public event Action<string, int, int, int, int, SqlSchemaSyntax, SqlDialect>? CodeChangedFromCanvas;
    public event Action<int, int, int, int, int, int, SqlSchemaSyntax, SqlDialect>? Rendered;
    public event Action<DiagramSyntaxError>? ImportError;
    public event Action<SqlDdlInspectorState>? SelectionChanged;
    public event Action<int, string>? NavigateToLineRequested;
    public event Action<string>? OpenPlantUmlErRequested;
    public event Action<int>? ZoomChangedFromViewport;

    public SqlDdlPreviewControl()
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

            WebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            WebView.CoreWebView2.Settings.AreDevToolsEnabled = true;
            WebView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;
            WebView2Host.AttachExternalLinkHandlers(WebView.CoreWebView2, VirtualHost);
            WebView.NavigationCompleted += OnNavigationCompleted;

            var sqlDir = ResolveSqlDdlResourceDir();
            if (sqlDir is not null)
            {
                WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    VirtualHost,
                    sqlDir,
                    CoreWebView2HostResourceAccessKind.Allow);
                WebView.Source = new Uri($"https://{VirtualHost}/sqlddl.html");
            }
            else
            {
                FallbackBanner.Visibility = Visibility.Visible;
                FallbackMessage.Text = "Bundled SQL DDL / DBML designer resources were not found.";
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
        ulong importRevision,
        string documentIdentity,
        SqlSchemaSyntax syntaxHint,
        int zoomPercent,
        CanvasBackdrop backdrop,
        Guid zoomFitNonce,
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
            _lastZoomFitNonce = zoomFitNonce;
            _lastReloadNonce = reloadNonce;
        }

        if (_lastReloadNonce != reloadNonce)
        {
            _lastReloadNonce = reloadNonce;
            _pendingSource = source;
            _pendingDocIdentity = documentIdentity;
            _pendingRevision = importRevision;
            _pendingSyntax = syntaxHint;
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
            ImportSource(source, documentIdentity, importRevision, syntaxHint);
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

    public void RunAction(string action, object? payload = null)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        var actLit = JsonSerializer.Serialize(action);
        var script = payload is not null
            ? $"window.runSQLDDLAction({actLit}, {JsonSerializer.Serialize(payload)});"
            : $"window.runSQLDDLAction({actLit});";
        _ = WebView.ExecuteScriptAsync(script);
    }

    public async Task<string> ExportPlantUmlErAsync()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null)
            throw PlantUmlServiceException.ExportError("SQL DDL canvas is not mounted.");
        return await WebView2Host.EvaluateAsyncStringAsync(WebView.CoreWebView2, "window.exportPlantUMLER()") ?? string.Empty;
    }

    public async Task<string> ExportFormattedSqlAsync(string? dialect = null)
    {
        if (!_isLoaded || WebView.CoreWebView2 is null)
            throw PlantUmlServiceException.ExportError("SQL DDL canvas is not mounted.");
        var arg = dialect is null ? "undefined" : JsonSerializer.Serialize(dialect);
        return await WebView2Host.EvaluateAsyncStringAsync(WebView.CoreWebView2, $"window.exportFormattedSQL({arg})") ?? string.Empty;
    }

    public async Task<string> ExportFormattedDbmlAsync()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null)
            throw PlantUmlServiceException.ExportError("SQL DDL canvas is not mounted.");
        return await WebView2Host.EvaluateAsyncStringAsync(WebView.CoreWebView2, "window.exportFormattedDBML()") ?? string.Empty;
    }

    public async Task<(string Svg, int Width, int Height)> ExportSvgAsync()
    {
        if (!_isLoaded || WebView.CoreWebView2 is null)
            throw PlantUmlServiceException.ExportError("SQL DDL canvas is not mounted.");

        var jsonStr = await WebView2Host.EvaluateAsyncStringAsync(WebView.CoreWebView2, "window.exportSQLDDLSVG()")
            ?? throw PlantUmlServiceException.ExportError("Failed to extract SVG from SQL DDL canvas.");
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
            throw PlantUmlServiceException.ExportError("SQL DDL canvas is not mounted.");

        var bgLit = JsonSerializer.Serialize(backgroundHex ?? string.Empty);
        var b64 = await WebView2Host.EvaluateAsyncStringAsync(
            WebView.CoreWebView2,
            $"window.rasterizeSQLDDLPNG({Math.Max(1, targetWidth)}, {Math.Max(1, targetHeight)}, {bgLit})");
        if (string.IsNullOrEmpty(b64))
            throw PlantUmlServiceException.ExportError("Failed to rasterize SQL DDL diagram to PNG.");
        return Convert.FromBase64String(b64);
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        _isLoaded = true;
        ApplyBackdrop(_pendingBackdrop);
        if (!string.IsNullOrEmpty(_pendingSource))
        {
            ImportSource(_pendingSource, _pendingDocIdentity, _pendingRevision, _pendingSyntax);
        }
        if (_pendingZoom != 100 && WebView.CoreWebView2 is not null)
        {
            _ = WebView.ExecuteScriptAsync($"window.setZoomPercent({_pendingZoom});");
        }
    }

    private void ImportSource(string source, string docIdentity, ulong revision, SqlSchemaSyntax syntaxHint)
    {
        _lastDocIdentity = docIdentity;
        _lastImportRevision = revision;
        _pendingSource = source;
        _pendingDocIdentity = docIdentity;
        _pendingRevision = revision;
        _pendingSyntax = syntaxHint;

        if (!_isLoaded || WebView.CoreWebView2 is null) return;
        var srcLit = JsonSerializer.Serialize(source);
        var docLit = JsonSerializer.Serialize(docIdentity);
        var synLit = JsonSerializer.Serialize(syntaxHint.RawValue());
        _ = WebView.ExecuteScriptAsync($"window.importSQLDDL({srcLit}, {docLit}, {revision}, {synLit});");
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
                case "sqlDDLCodeChanged":
                {
                    var code = payload.TryGetProperty("code", out var cp) ? (cp.GetString() ?? string.Empty) : string.Empty;
                    int cw = payload.TryGetProperty("width", out var wp) ? (int)Math.Round(wp.GetDouble()) : 0;
                    int ch = payload.TryGetProperty("height", out var hp) ? (int)Math.Round(hp.GetDouble()) : 0;
                    int tables = payload.TryGetProperty("tableCount", out var tp) ? tp.GetInt32() : 0;
                    int rels = payload.TryGetProperty("relationCount", out var rp) ? rp.GetInt32() : 0;
                    var syn = SqlSchemaSyntaxExtensions.TryParseRaw(payload.TryGetProperty("syntax", out var sp) ? sp.GetString() : null) ?? SqlSchemaSyntax.Sql;
                    var dia = SqlDialectExtensions.TryParseRaw(payload.TryGetProperty("dialect", out var dp) ? dp.GetString() : null) ?? SqlDialect.PostgreSql;
                    CodeChangedFromCanvas?.Invoke(code, cw, ch, tables, rels, syn, dia);
                    break;
                }
                case "sqlDDLRendered":
                {
                    int rw = payload.TryGetProperty("width", out var wp) ? (int)Math.Round(wp.GetDouble()) : 0;
                    int rh = payload.TryGetProperty("height", out var hp) ? (int)Math.Round(hp.GetDouble()) : 0;
                    int ms = payload.TryGetProperty("durationMs", out var mp) ? mp.GetInt32() : 1;
                    int zp = payload.TryGetProperty("zoomPercent", out var zpp) ? zpp.GetInt32() : 100;
                    int tables = payload.TryGetProperty("tableCount", out var tp) ? tp.GetInt32() : 0;
                    int rels = payload.TryGetProperty("relationCount", out var rp) ? rp.GetInt32() : 0;
                    var syn = SqlSchemaSyntaxExtensions.TryParseRaw(payload.TryGetProperty("syntax", out var sp) ? sp.GetString() : null) ?? SqlSchemaSyntax.Sql;
                    var dia = SqlDialectExtensions.TryParseRaw(payload.TryGetProperty("dialect", out var dp) ? dp.GetString() : null) ?? SqlDialect.PostgreSql;
                    _lastZoom = zp;
                    Rendered?.Invoke(rw, rh, ms, zp, tables, rels, syn, dia);
                    break;
                }
                case "sqlDDLImportError":
                {
                    int line = payload.TryGetProperty("line", out var lp) ? Math.Max(1, lp.GetInt32()) : 1;
                    var msg = payload.TryGetProperty("message", out var msgP) ? (msgP.GetString() ?? "SQL DDL / DBML import error.") : "SQL DDL / DBML import error.";
                    ImportError?.Invoke(new DiagramSyntaxError(line, msg));
                    break;
                }
                case "sqlDDLSelectionChanged":
                    SelectionChanged?.Invoke(SqlDdlInspectorState.Parse(payload));
                    break;
                case "sqlDDLNavigateToLine":
                {
                    int line = payload.TryGetProperty("line", out var lp) ? Math.Max(1, lp.GetInt32()) : 1;
                    var label = payload.TryGetProperty("label", out var lbp) ? (lbp.GetString() ?? $"Line {line}") : $"Line {line}";
                    NavigateToLineRequested?.Invoke(line, label);
                    break;
                }
                case "sqlDDLOpenPlantUMLER":
                {
                    var code = payload.TryGetProperty("code", out var cp) ? (cp.GetString() ?? string.Empty) : string.Empty;
                    if (code.Length > 0) OpenPlantUmlErRequested?.Invoke(code);
                    break;
                }
                case "zoomChanged":
                {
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
    }

    private static string? ResolveSqlDdlResourceDir()
    {
        var baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "Resources", "sqlddl"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "resources", "sqlddl"))
        ];
        return candidates.FirstOrDefault(d => File.Exists(Path.Combine(d, "sqlddl.html")));
    }
}
