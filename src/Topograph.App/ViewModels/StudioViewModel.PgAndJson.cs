using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using Microsoft.Win32;
using Topograph.App.Controls;
using Topograph.Core;

namespace Topograph.App.ViewModels;

public sealed partial class StudioViewModel
{
    private IJsonDataCanvasBridge? _jsonDataBridge;
    private StructuredDataFlavor _jsonDataFlavor = StructuredDataFlavor.Json;
    private int _jsonDataNodeCount;
    private bool _jsonDataSessionTextVisible = true;
    private bool _jsonDataSessionInspectorVisible;

    private SqlWorkbenchViewMode _sqlWorkbenchMode = SqlWorkbenchViewMode.ErDiagram;
    private double _sqlConsoleSplitRatio = 0.52;

    private PgDockerConfig _pgDockerConfig = new();
    private PgDockerStatus _pgDockerStatus = PgDockerStatus.Unknown;
    private string _pgSelectedDatabase = "sandbox";
    private PgDatabaseCatalog? _pgActiveCatalog;
    private PgQueryResult? _pgQueryResult;
    private List<PgQueryHistoryItem> _pgQueryHistory = [];
    private bool _isPgRunningQuery;
    private bool _isPgResultsDrawerVisible;
    private List<PgLocalMigrationProfile> _pgMigrationProfiles = [];

    private int _editorSelectedStart;
    private int _editorSelectedLength;

    private string _insertTextPayload = string.Empty;
    private Guid _insertTextNonce;

    public StructuredDataFlavor JsonDataFlavor
    {
        get => _jsonDataFlavor;
        set
        {
            if (_jsonDataFlavor == value) return;
            _jsonDataFlavor = value;
            OnPropertyChanged();
        }
    }

    public int JsonDataNodeCount => _jsonDataNodeCount;

    public SqlWorkbenchViewMode SqlWorkbenchMode
    {
        get => _sqlWorkbenchMode;
        set
        {
            if (_sqlWorkbenchMode == value) return;
            _sqlWorkbenchMode = value;
            OnPropertyChanged();
        }
    }

    public double SqlConsoleSplitRatio
    {
        get => _sqlConsoleSplitRatio;
        set
        {
            var clamped = Math.Clamp(double.IsFinite(value) ? value : 0.52, 0.2, 0.8);
            if (Math.Abs(_sqlConsoleSplitRatio - clamped) < 0.0001) return;
            _sqlConsoleSplitRatio = clamped;
            OnPropertyChanged();
            SaveSettings();
        }
    }

    public PgDockerConfig PgDockerConfig
    {
        get => _pgDockerConfig;
        set
        {
            _pgDockerConfig = value ?? new PgDockerConfig();
            OnPropertyChanged();
            SaveSettings();
        }
    }

    public PgDockerStatus PgDockerStatus
    {
        get => _pgDockerStatus;
        private set
        {
            _pgDockerStatus = value;
            OnPropertyChanged();
        }
    }

    public string PgSelectedDatabase
    {
        get => _pgSelectedDatabase;
        set
        {
            var clean = (value ?? string.Empty).Trim();
            if (string.Equals(_pgSelectedDatabase, clean, StringComparison.Ordinal)) return;
            _pgSelectedDatabase = clean;
            OnPropertyChanged();
        }
    }

    public PgDatabaseCatalog? PgActiveCatalog
    {
        get => _pgActiveCatalog;
        private set
        {
            _pgActiveCatalog = value;
            OnPropertyChanged();
        }
    }

    public PgQueryResult? PgQueryResult
    {
        get => _pgQueryResult;
        private set
        {
            _pgQueryResult = value;
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<PgQueryHistoryItem> PgQueryHistory => _pgQueryHistory;

    public bool IsPgRunningQuery
    {
        get => _isPgRunningQuery;
        private set
        {
            if (_isPgRunningQuery == value) return;
            _isPgRunningQuery = value;
            OnPropertyChanged();
        }
    }

    public bool IsPgResultsDrawerVisible
    {
        get => _isPgResultsDrawerVisible;
        set
        {
            if (_isPgResultsDrawerVisible == value) return;
            _isPgResultsDrawerVisible = value;
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<PgLocalMigrationProfile> PgMigrationProfiles => _pgMigrationProfiles;

    public int EditorSelectedStart
    {
        get => _editorSelectedStart;
        set => _editorSelectedStart = Math.Max(0, value);
    }

    public int EditorSelectedLength
    {
        get => _editorSelectedLength;
        set => _editorSelectedLength = Math.Max(0, value);
    }

    public string InsertTextPayload => _insertTextPayload;
    public Guid InsertTextNonce => _insertTextNonce;

    // MARK: - JSON / Adjacent Data Helpers

    public void AttachJsonDataBridge(IJsonDataCanvasBridge? bridge) => _jsonDataBridge = bridge;

    public void CreateBlankJsonDocument()
    {
        if (!ConfirmDiscardIfDirty()) return;
        ClearNavigationHistory();
        _suggestedUntitledStem = "data";
        _jsonDataFlavor = StructuredDataFlavor.Json;
        LoadFreshContent(JsonDataSupport.BlankJson, null, JsonDataSupport.BlankJson, dirty: false, preferredMode: DiagramDocumentMode.JsonData);
        ShowTransientStatus("New JSON document (.json)");
    }

    public void CreateBlankHttpDocument()
    {
        if (!ConfirmDiscardIfDirty()) return;
        ClearNavigationHistory();
        _suggestedUntitledStem = "requests";
        _jsonDataFlavor = StructuredDataFlavor.Http;
        LoadFreshContent(JsonDataSupport.StarterHttpRequests, null, JsonDataSupport.StarterHttpRequests, dirty: false, preferredMode: DiagramDocumentMode.JsonData);
        ShowTransientStatus("New HTTP Requests (.http)");
    }

    public void CreateBlankSqlConsole()
    {
        if (!ConfirmDiscardIfDirty()) return;
        ClearNavigationHistory();
        _suggestedUntitledStem = "query";
        _sqlDdlSyntax = SqlSchemaSyntax.Sql;
        _sqlDdlDialect = SqlDialect.PostgreSql;
        _sqlWorkbenchMode = SqlWorkbenchViewMode.Console;
        LoadFreshContent(SqlDdlSupport.BlankSqlConsole, null, SqlDdlSupport.BlankSqlConsole, dirty: false, preferredMode: DiagramDocumentMode.SqlDdl);
        OnPropertyChanged(nameof(SqlWorkbenchMode));
        ShowTransientStatus("New SQL Query Console (.sql)");
    }

    public void HandleJsonDataRendered(StructuredDataFlavor flavor, int nodeCount, int durationMs)
    {
        if (_documentMode != DiagramDocumentMode.JsonData) return;
        _jsonDataFlavor = flavor;
        _jsonDataNodeCount = Math.Max(0, nodeCount);
        _renderDurationMs = Math.Max(1, durationMs);
        _syntaxError = null;
        _engineErrorMessage = null;
        _isRendering = false;
        OnPropertyChanged(nameof(JsonDataFlavor));
        OnPropertyChanged(nameof(JsonDataNodeCount));
        OnPropertyChanged(nameof(RenderDurationMs));
        OnPropertyChanged(nameof(SyntaxError));
        OnPropertyChanged(nameof(EngineErrorMessage));
        OnPropertyChanged(nameof(IsRendering));
    }

    public void HandleJsonDataError(DiagramSyntaxError err)
    {
        if (_documentMode != DiagramDocumentMode.JsonData) return;
        _syntaxError = err;
        _isRendering = false;
        OnPropertyChanged(nameof(SyntaxError));
        OnPropertyChanged(nameof(IsRendering));
    }

    public void HandleJsonDataCodeChanged(string newCode, string action)
    {
        if (_documentMode != DiagramDocumentMode.JsonData) return;
        if (string.Equals(action, "convertToYAML", StringComparison.Ordinal))
            _jsonDataFlavor = StructuredDataFlavor.Yaml;
        else if (string.Equals(action, "convertToJSON", StringComparison.Ordinal))
            _jsonDataFlavor = StructuredDataFlavor.Json;
        OnPropertyChanged(nameof(JsonDataFlavor));
        UpdateCodeFromEditor(newCode);
        ShowTransientStatus($"Applied {action}");
    }

    public void RunJsonDataAction(string action, string? argument = null)
    {
        if (_documentMode != DiagramDocumentMode.JsonData) return;
        _jsonDataBridge?.RunAction(action, argument);
    }

    public void CopyTextWithStatus(string text, string label)
    {
        try
        {
            Clipboard.SetText(text);
            ShowTransientStatus($"Copied {label}");
        }
        catch (COMException)
        {
            ShowTransientStatus($"Clipboard busy — could not copy {label}");
        }
    }

    public void InsertTextInEditor(string text)
    {
        if (!_hasActiveDocument) return;
        _insertTextPayload = text;
        _insertTextNonce = Guid.NewGuid();
        OnPropertyChanged(nameof(InsertTextPayload));
        OnPropertyChanged(nameof(InsertTextNonce));
    }

    private void ScheduleJsonDataPreviewRefresh(int debounceMs = 180)
    {
        _webPreviewCts?.Cancel();
        _webPreviewCts = new CancellationTokenSource();
        var token = _webPreviewCts.Token;
        var snapshot = _sourceCode;
        var pathSnapshot = _currentFilePath;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(debounceMs, token).ConfigureAwait(false);
                if (token.IsCancellationRequested) return;
                var flavor = JsonDataSupport.DetectFlavor(pathSnapshot, snapshot);
                var err = JsonDataValidator.Validate(snapshot, pathSnapshot, flavor);
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (token.IsCancellationRequested || _documentMode != DiagramDocumentMode.JsonData || _sourceCode != snapshot) return;
                    _jsonDataFlavor = flavor;
                    _syntaxError = err;
                    _webPreviewRevision++;
                    OnPropertyChanged(nameof(JsonDataFlavor));
                    OnPropertyChanged(nameof(SyntaxError));
                    OnPropertyChanged(nameof(WebPreviewRevision));
                });
            }
            catch (OperationCanceledException) { }
        }, token);
    }

    // MARK: - EF Core Migrations Extractor

    public void ReloadLocalPgProfiles()
    {
        _pgMigrationProfiles = PgDockerRunner.DiscoverLocalMigrationProfiles(_workspaceFolderPath, _pgDockerConfig);
        OnPropertyChanged(nameof(PgMigrationProfiles));
    }

    public void ImportEfMigrationsDialog()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Import EF Core *ModelSnapshot.cs or .sql Migration",
            Filter = "EF Core Snapshots & SQL|*.cs;*.sql|C# Model Snapshot (*ModelSnapshot.cs)|*ModelSnapshot.cs|SQL Files (*.sql)|*.sql|All Files|*.*",
            InitialDirectory = _workspaceFolderPath ?? _pgDockerConfig.ExpandedSandboxPath
        };
        if (dlg.ShowDialog() == true)
        {
            ImportEfMigrationsFromPath(dlg.FileName);
        }
    }

    public void ImportEfMigrationProfile(PgLocalMigrationProfile profile)
    {
        if (!string.IsNullOrWhiteSpace(profile.Database))
            PgSelectedDatabase = profile.Database;
        ImportEfMigrationsFromPath(profile.ExpandedSourcePath, profile.Database);
    }

    public void ImportEfMigrationsFromPath(string path, string? suggestedStem = null)
    {
        if (!ConfirmDiscardIfDirty()) return;
        try
        {
            var result = EfMigrationExtractor.Extract(path, idempotent: true);
            var stem = string.IsNullOrWhiteSpace(suggestedStem)
                ? Path.GetFileNameWithoutExtension(path)
                : suggestedStem;
            if (string.IsNullOrWhiteSpace(stem)) stem = "schema-copy";

            _sqlDdlSyntax = SqlSchemaSyntax.Sql;
            _sqlDdlDialect = SqlDialect.PostgreSql;
            _sqlWorkbenchMode = SqlWorkbenchViewMode.ErDiagram;
            _suggestedUntitledStem = stem;
            LoadFreshContent(result.Sql, null, result.Sql, dirty: true, preferredMode: DiagramDocumentMode.SqlDdl);
            OnPropertyChanged(nameof(SqlWorkbenchMode));
            if (!_isDiagramVisible)
            {
                _isDiagramVisible = true;
                OnPropertyChanged(nameof(IsDiagramVisible));
            }
            if (!_isTextVisible)
            {
                _isTextVisible = true;
                OnPropertyChanged(nameof(IsTextVisible));
            }
            ShowTransientStatus($"Extracted {result.TableCount} tables, {result.RelationCount} FKs, {result.EnumCount} enums from {Math.Max(1, result.SnapshotCount)} source(s)");
        }
        catch (Exception ex)
        {
            ErrorAlertRequested?.Invoke("Migration Extraction Failed", ex.Message);
        }
    }

    // MARK: - PG Docker Workbench Actions

    public void SavePgDockerSettings(PgDockerConfig config)
    {
        _pgDockerConfig = config.Clone();
        _pgSelectedDatabase = _pgDockerConfig.Database;
        OnPropertyChanged(nameof(PgDockerConfig));
        OnPropertyChanged(nameof(PgSelectedDatabase));
        SaveSettings();
    }

    public async Task RefreshPgDockerStatusAsync()
    {
        var status = await PgDockerRunner.CheckStatusAsync(_pgDockerConfig).ConfigureAwait(false);
        PgDockerStatus = status;
        if (status.ContainerRunning && status.Databases.Count > 0 && !status.Databases.Contains(_pgSelectedDatabase, StringComparer.OrdinalIgnoreCase))
        {
            PgSelectedDatabase = status.Databases[0];
        }
    }

    public async Task StartPgDockerAsync()
    {
        IsPgRunningQuery = true;
        try
        {
            var (ok, msg) = await PgDockerRunner.StartContainerAsync(_pgDockerConfig).ConfigureAwait(false);
            ShowTransientStatus(msg);
            if (!ok) ErrorAlertRequested?.Invoke("PostgreSQL Docker", msg);
            await RefreshPgDockerStatusAsync().ConfigureAwait(false);
        }
        finally
        {
            IsPgRunningQuery = false;
        }
    }

    public async Task StopPgDockerAsync()
    {
        IsPgRunningQuery = true;
        try
        {
            var (_, msg) = await PgDockerRunner.StopContainerAsync(_pgDockerConfig).ConfigureAwait(false);
            ShowTransientStatus(msg);
            PgActiveCatalog = null;
            await RefreshPgDockerStatusAsync().ConfigureAwait(false);
        }
        finally
        {
            IsPgRunningQuery = false;
        }
    }

    public async Task RefreshPgCatalogAsync()
    {
        var targetDb = string.IsNullOrWhiteSpace(_pgSelectedDatabase) ? _pgDockerConfig.Database : _pgSelectedDatabase;
        var (ok, catalog, err) = await PgDockerRunner.IntrospectDatabaseAsync(targetDb, _pgDockerConfig).ConfigureAwait(false);
        if (ok && catalog is not null)
        {
            PgActiveCatalog = catalog;
            ShowTransientStatus($"Loaded schema for '{targetDb}' ({catalog.TableCount} tables)");
        }
        else if (!string.IsNullOrEmpty(err))
        {
            ShowTransientStatus(err);
        }
    }

    public async Task RunCurrentStatementInPgDockerAsync(bool explain = false)
    {
        if (_documentMode != DiagramDocumentMode.SqlDdl || _isPgRunningQuery) return;
        var extracted = PgSqlStatementHelper.ExtractStatement(_sourceCode, _editorSelectedStart, _editorSelectedLength);
        if (string.IsNullOrWhiteSpace(extracted.Sql))
        {
            ShowTransientStatus("No SQL statement at cursor.");
            return;
        }
        var sqlToRun = explain ? $"EXPLAIN ANALYZE {extracted.Sql}" : extracted.Sql;
        await ExecutePgSqlInternalAsync(sqlToRun, lineOffset: Math.Max(0, extracted.StartLine - 1), freshDatabase: false).ConfigureAwait(false);
    }

    public async Task RunActiveSqlInPgDockerAsync(bool freshDatabase = false)
    {
        if (_documentMode != DiagramDocumentMode.SqlDdl || _isPgRunningQuery) return;
        if (string.IsNullOrWhiteSpace(_sourceCode))
        {
            ShowTransientStatus("SQL editor is empty.");
            return;
        }
        await ExecutePgSqlInternalAsync(_sourceCode, lineOffset: 0, freshDatabase: freshDatabase).ConfigureAwait(false);
    }

    private async Task ExecutePgSqlInternalAsync(string sql, int lineOffset, bool freshDatabase)
    {
        var targetDb = string.IsNullOrWhiteSpace(_pgSelectedDatabase) ? _pgDockerConfig.Database : _pgSelectedDatabase;
        IsPgRunningQuery = true;
        if (_sqlWorkbenchMode != SqlWorkbenchViewMode.Console)
            IsPgResultsDrawerVisible = true;
        try
        {
            if (freshDatabase)
            {
                var (ok, msg) = await PgDockerRunner.EnsureDatabaseAsync(targetDb, _pgDockerConfig, fresh: true).ConfigureAwait(false);
                if (!ok)
                {
                    PgQueryResult = new PgQueryResult(false, [], [], [], ErrorMessage: msg, Database: targetDb);
                    return;
                }
            }

            var rawResult = await PgDockerRunner.ExecuteSqlAsync(sql, targetDb, _pgDockerConfig).ConfigureAwait(false);
            var adjusted = rawResult.ErrorLine.HasValue && lineOffset > 0
                ? rawResult with { ErrorLine = rawResult.ErrorLine.Value + lineOffset }
                : rawResult;

            PgQueryResult = adjusted;
            _pgQueryHistory.Insert(0, new PgQueryHistoryItem(
                Guid.NewGuid(),
                DateTimeOffset.Now,
                targetDb,
                sql,
                adjusted.Succeeded,
                adjusted.DurationMs,
                adjusted.RowCount,
                adjusted.ErrorMessage));
            if (_pgQueryHistory.Count > 50) _pgQueryHistory.RemoveAt(_pgQueryHistory.Count - 1);
            OnPropertyChanged(nameof(PgQueryHistory));

            ShowTransientStatus(adjusted.Succeeded
                ? $"SQL OK ({adjusted.RowCount} rows, {adjusted.DurationMs} ms)"
                : $"SQL Error ({adjusted.DurationMs} ms)");
        }
        finally
        {
            IsPgRunningQuery = false;
        }
    }

    public string FormatPgResultAsCsv(PgQueryResult result)
    {
        static string Esc(string raw)
        {
            var clean = raw == PgDockerRunner.NullSentinel ? string.Empty : raw;
            if (clean.Contains(',') || clean.Contains('"') || clean.Contains('\n') || clean.Contains('\r'))
                return $"\"{clean.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
            return clean;
        }
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(',', result.Columns.Select(Esc)));
        foreach (var row in result.Rows)
        {
            sb.AppendLine(string.Join(',', result.Columns.Select((_, i) => Esc(i < row.Count ? row[i] : string.Empty))));
        }
        return sb.ToString().Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    public string FormatPgResultAsJson(PgQueryResult result)
    {
        var arr = new JsonArray();
        foreach (var row in result.Rows)
        {
            var obj = new JsonObject();
            for (int i = 0; i < result.Columns.Count; i++)
            {
                var col = result.Columns[i];
                var raw = i < row.Count ? row[i] : PgDockerRunner.NullSentinel;
                if (raw == PgDockerRunner.NullSentinel)
                {
                    obj[col] = null;
                }
                else if (raw.StartsWith('{') || raw.StartsWith('['))
                {
                    try { obj[col] = JsonNode.Parse(raw); }
                    catch { obj[col] = raw; }
                }
                else
                {
                    obj[col] = raw;
                }
            }
            arr.Add(obj);
        }
        var opts = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        return arr.ToJsonString(opts).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
    }

    public string FormatPgResultAsMarkdown(PgQueryResult result)
    {
        static string Cell(string v)
        {
            if (v == PgDockerRunner.NullSentinel) return "NULL";
            return v.Replace("|", "\\|", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
        }
        var sb = new StringBuilder();
        sb.Append("| ").Append(string.Join(" | ", result.Columns.Select(Cell))).Append(" |\n");
        sb.Append("| ").Append(string.Join(" | ", result.Columns.Select(_ => "---"))).Append(" |\n");
        foreach (var row in result.Rows)
        {
            sb.Append("| ").Append(string.Join(" | ", result.Columns.Select((_, i) => Cell(i < row.Count ? row[i] : PgDockerRunner.NullSentinel)))).Append(" |\n");
        }
        return sb.ToString();
    }

    public void CopyPgResultAsCsv()
    {
        if (_pgQueryResult is { Columns.Count: > 0 } res)
            CopyTextWithStatus(FormatPgResultAsCsv(res), $"CSV ({res.RowCount} rows)");
    }

    public void CopyPgResultAsJSON()
    {
        if (_pgQueryResult is { Columns.Count: > 0 } res)
            CopyTextWithStatus(FormatPgResultAsJson(res), $"JSON ({res.RowCount} rows)");
    }

    public void CopyPgResultAsMarkdown()
    {
        if (_pgQueryResult is { Columns.Count: > 0 } res)
            CopyTextWithStatus(FormatPgResultAsMarkdown(res), "Markdown table");
    }

    public void ExportPgResultToFile(bool asJson)
    {
        if (_pgQueryResult is not { Columns.Count: > 0 } res) return;
        var dlg = new SaveFileDialog
        {
            Title = asJson ? "Export Query Results as JSON" : "Export Query Results as CSV",
            FileName = asJson ? "query-results.json" : "query-results.csv",
            Filter = asJson ? "JSON Files (*.json)|*.json" : "CSV Files (*.csv)|*.csv"
        };
        if (dlg.ShowDialog() == true)
        {
            var text = asJson ? FormatPgResultAsJson(res) : FormatPgResultAsCsv(res);
            try
            {
                File.WriteAllText(dlg.FileName, text, new UTF8Encoding(false));
                ShowTransientStatus($"Saved {Path.GetFileName(dlg.FileName)}");
            }
            catch (Exception ex)
            {
                ErrorAlertRequested?.Invoke("Export Failed", ex.Message);
            }
        }
    }

    public void DismissPgResultsDrawer() => IsPgResultsDrawerVisible = false;

    public async Task VisualizePgSchemaAsErAsync(string database, string? schema = null)
    {
        var db = (database ?? string.Empty).Trim();
        if (db.Length == 0) return;
        PgSelectedDatabase = db;

        var (ok, catalog, err) = await PgDockerRunner.IntrospectDatabaseAsync(db, _pgDockerConfig).ConfigureAwait(false);
        Application.Current?.Dispatcher.Invoke(() =>
        {
            if (!ok || catalog is null)
            {
                ShowTransientStatus($"ER reverse-engineer failed ({db}): {err}", isWarning: true);
                return;
            }
            PgActiveCatalog = catalog;
            var ddl = SqlSchemaDiffEngine.GenerateDdl(catalog, schema);
            var stem = !string.IsNullOrEmpty(schema) ? $"{db}-{schema}-er" : $"{db}-er";
            _sqlDdlSyntax = SqlSchemaSyntax.Sql;
            _sqlDdlDialect = SqlDialect.PostgreSql;
            _sqlWorkbenchMode = SqlWorkbenchViewMode.ErDiagram;
            _suggestedUntitledStem = stem;
            LoadFreshContent(ddl, null, ddl, dirty: true, preferredMode: DiagramDocumentMode.SqlDdl);
            OnPropertyChanged(nameof(SqlWorkbenchMode));
            _isDiagramVisible = true;
            _isTextVisible = true;
            OnPropertyChanged(nameof(IsDiagramVisible));
            OnPropertyChanged(nameof(IsTextVisible));
            ShowTransientStatus(!string.IsNullOrEmpty(schema)
                ? $"Reverse-engineered {db}.{schema} into ER Diagram"
                : $"Reverse-engineered {db} ({catalog.TableCount} tables) into ER Diagram");
        });
    }

    public async Task DiffActiveSqlAgainstPgDatabaseAsync(string? database = null, string? schema = null)
    {
        if (_documentMode != DiagramDocumentMode.SqlDdl)
        {
            ShowTransientStatus("Open a SQL or DBML file to diff against a live PostgreSQL database", isWarning: true);
            return;
        }
        var db = string.IsNullOrWhiteSpace(database) ? _pgSelectedDatabase : database.Trim();
        if (string.IsNullOrWhiteSpace(db))
        {
            ShowTransientStatus("Select a PostgreSQL database first", isWarning: true);
            return;
        }
        PgSelectedDatabase = db;
        var targetSrc = _sourceCode;
        var targetPath = _currentFilePath;
        var targetDesc = ActiveSideDescriptor();
        var baseLabel = !string.IsNullOrEmpty(schema) ? $"PG: {db}.{schema}" : $"PG: {db}";

        ShowTransientStatus($"Introspecting live {baseLabel} for schema diff\u2026");
        var (ok, catalog, err) = await PgDockerRunner.IntrospectDatabaseAsync(db, _pgDockerConfig).ConfigureAwait(false);
        Application.Current?.Dispatcher.Invoke(() =>
        {
            if (!ok || catalog is null)
            {
                ShowTransientStatus($"Schema diff failed ({db}): {err}", isWarning: true);
                return;
            }
            PgActiveCatalog = catalog;
            var baseDdl = SqlSchemaDiffEngine.GenerateDdl(catalog, schema);
            EnterCompareMode(
                new CompareSideDescriptor(CompareSourceKind.CapturedSnapshot, baseLabel),
                targetDesc,
                baseDdl,
                targetSrc,
                null,
                targetPath,
                DiagramDocumentMode.SqlDdl);
        });
    }

    public async Task DiffEfProfileAgainstPgDatabaseAsync(PgLocalMigrationProfile profile)
    {
        PgSelectedDatabase = profile.Database;
        string targetDdl;
        try
        {
            targetDdl = EfMigrationExtractor.Extract(profile.ExpandedSourcePath, idempotent: true).Sql;
        }
        catch (Exception ex)
        {
            ErrorAlertRequested?.Invoke("Migration Extraction Failed", ex.Message);
            return;
        }

        ShowTransientStatus($"Diffing {profile.Name} vs. live PG '{profile.Database}'\u2026");
        var (ok, catalog, err) = await PgDockerRunner.IntrospectDatabaseAsync(profile.Database, _pgDockerConfig).ConfigureAwait(false);
        Application.Current?.Dispatcher.Invoke(() =>
        {
            if (!ok || catalog is null)
            {
                ShowTransientStatus($"Live PG diff failed ({profile.Database}): {err}", isWarning: true);
                return;
            }
            PgActiveCatalog = catalog;
            var baseDdl = SqlSchemaDiffEngine.GenerateDdl(catalog);
            EnterCompareMode(
                new CompareSideDescriptor(CompareSourceKind.CapturedSnapshot, $"PG: {profile.Database}"),
                new CompareSideDescriptor(CompareSourceKind.CapturedSnapshot, $"EF: {profile.Name}"),
                baseDdl,
                targetDdl,
                null,
                profile.ExpandedSourcePath,
                DiagramDocumentMode.SqlDdl);
        });
    }

    public void JumpToLine(int line)
    {
        JumpToLineRequested?.Invoke(Math.Max(1, line));
    }

    internal void SetMockPgQueryResultForTest(PgQueryResult result)
    {
        PgQueryResult = result;
    }
}
