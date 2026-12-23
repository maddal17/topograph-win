using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using Topograph.App.Theme;
using Topograph.Core;

namespace Topograph.App.ViewModels;

public enum CanvasBackdrop
{
    Light,
    Grid,
    Dark
}

public enum DiagramPlacement
{
    Beside,
    Below
}

public sealed record PathBreadcrumbSegment(
    string Id,
    string Name,
    string FullPath,
    bool IsDirectory,
    bool IsActiveFile);

public sealed record NavigationHistoryEntry(
    string FilePath,
    string CanonicalPath,
    string DisplayName,
    string FileName,
    string? SourceElementId = null,
    string? CalledElement = null);

public sealed record OpenEditorItem(
    string Id,
    string? FilePath,
    string Title,
    string? SubtitlePath,
    DiagramDocumentMode DocumentMode,
    bool IsDirty,
    bool IsActive,
    bool IsPreview);

public sealed record CallActivityNavigationError(
    string CalledElement,
    string? SourceElementId,
    string Message,
    bool NeedsWorkspaceFolder);

public interface IBpmnCanvasBridge
{
    Task<(string Svg, int Width, int Height)> ExportSvgAsync();
    Task<byte[]> RasterizePngAsync(int targetWidth, int targetHeight, string? backgroundHex);
}

public interface IWhiteboardCanvasBridge
{
    void ApplyStylePatch(Dictionary<string, object?> patch);
    void ApplyGeometryPatch(Dictionary<string, object?> patch);
    void RunAction(string action, object? value = null);
    Task<(string Svg, int Width, int Height)> ExportSvgAsync();
    Task<byte[]> RasterizePngAsync(int targetWidth, int targetHeight, string? backgroundHex);
}

public interface ISqlDdlCanvasBridge
{
    void RunAction(string action, object? payload = null);
    Task<string> ExportPlantUmlErAsync();
    Task<string> ExportFormattedSqlAsync(string? dialect = null);
    Task<string> ExportFormattedDbmlAsync();
    Task<(string Svg, int Width, int Height)> ExportSvgAsync();
    Task<byte[]> RasterizePngAsync(int targetWidth, int targetHeight, string? backgroundHex);
}

public sealed partial class StudioViewModel : ObservableObject, IAsyncDisposable
{
    private sealed class PersistedSettings
    {
        public string? LastWorkspaceFolderPath { get; set; }
        public List<string> LastExpandedFolderPaths { get; set; } = [];
        public string? AppearanceTheme { get; set; }
        public double? WindowLeft { get; set; }
        public double? WindowTop { get; set; }
        public double? WindowWidth { get; set; }
        public double? WindowHeight { get; set; }
        public bool? IsWindowMaximized { get; set; }
        public string? DiagramPlacement { get; set; }
        public bool? IsSidebarVisible { get; set; }
        public string? SidebarTab { get; set; }
        public bool? IsDiagramVisible { get; set; }
        public bool? PlantUmlTextVisible { get; set; }
        public bool? PlantUmlInspectorVisible { get; set; }
        public bool? BpmnTextVisible { get; set; }
        public bool? BpmnInspectorVisible { get; set; }
        public bool? WhiteboardTextVisible { get; set; }
        public bool? WhiteboardInspectorVisible { get; set; }
        public bool? SqlDdlTextVisible { get; set; }
        public bool? SqlDdlInspectorVisible { get; set; }
        public bool? JsonDataTextVisible { get; set; }
        public bool? JsonDataInspectorVisible { get; set; }
        public bool? MarkdownTextVisible { get; set; }
        public bool? MarkdownInspectorVisible { get; set; }
        public bool? SwaggerTextVisible { get; set; }
        public bool? SwaggerInspectorVisible { get; set; }
        public double? SqlConsoleSplitRatio { get; set; }
        public PgDockerConfig? PgDockerConfig { get; set; }
        public List<RecentWorkspaceEntry> RecentWorkspaces { get; set; } = [];
        public double? SidebarWidth { get; set; }
        public double? InspectorWidth { get; set; }
        public double? TextSplitRatio { get; set; }
        public double? VerticalSplitRatio { get; set; }
        public string? CanvasBackdrop { get; set; }
        public string? ExplorerViewMode { get; set; }
        public string? ExplorerFileTypeFilter { get; set; }
        public bool? WhiteboardSnapToGrid { get; set; }
        public string? CustomJavaPath { get; set; }
        public string? CustomGraphvizDotPath { get; set; }
        public string? CustomPlantUmlJarPath { get; set; }
    }

    private static readonly JsonSerializerOptions SettingsJsonOptions = new() { WriteIndented = true };

    private readonly string _settingsPath;
    private readonly PlantUmlRenderService _renderService;
    private readonly bool _ownsRenderService;
    private readonly TemplateStore _templateStore;
    private readonly Dictionary<string, UnsavedFileBuffer> _unsavedBuffers = new(StringComparer.OrdinalIgnoreCase);
    private List<RecentWorkspaceEntry> _recentWorkspaces = [];

    public static event Action<string, IReadOnlyList<RecentWorkspaceEntry>>? RecentWorkspacesUpdated;
    public PlantUmlRenderService SharedRenderService => _renderService;
    public IReadOnlyList<RecentWorkspaceEntry> RecentWorkspaces => _recentWorkspaces;

    private bool _isSyncingFromEditor;
    private bool _isSyncingFromInspector;
    private bool _isSyncingFromBpmnCanvas;
    private bool _isSyncingFromWhiteboardCanvas;
    private bool _isSyncingFromSqlDdlCanvas;
    private bool _bpmnSessionTextVisible;
    private bool _bpmnSessionInspectorVisible;
    private bool _whiteboardSessionTextVisible;
    private bool _whiteboardSessionInspectorVisible = true;
    private bool _sqlDdlSessionTextVisible = true;
    private bool _sqlDdlSessionInspectorVisible = true;
    private bool _markdownSessionTextVisible;
    private bool _markdownSessionInspectorVisible;
    private bool _swaggerSessionTextVisible;
    private bool _swaggerSessionInspectorVisible;
    private bool _plantUmlSessionTextVisible = true;
    private bool _plantUmlSessionInspectorVisible;
    private int _diagramZoomPercent = 100;
    private int _webDocZoomPercent = 100;
    private string? _currentSavedBaseline;
    private Guid _untitledSessionId = Guid.NewGuid();
    private CancellationTokenSource? _renderCts;
    private CancellationTokenSource? _bpmnImportCts;
    private CancellationTokenSource? _whiteboardImportCts;
    private CancellationTokenSource? _sqlDdlImportCts;
    private CancellationTokenSource? _webPreviewCts;
    private CancellationTokenSource? _statusClearCts;
    private CancellationTokenSource? _watchRefreshCts;
    private FileSystemWatcher? _folderWatcher;
    private IBpmnCanvasBridge? _bpmnBridge;
    private IWhiteboardCanvasBridge? _whiteboardBridge;
    private ISqlDdlCanvasBridge? _sqlDdlBridge;

    private bool _hasActiveDocument;
    private bool _isDiagramFullScreen;
    private DiagramPlacement _diagramPlacement = DiagramPlacement.Beside;
    private double _sidebarWidth = 272;
    private double _inspectorWidth = 290;
    private double _textSplitRatio = 0.44;
    private double _verticalSplitRatio = 0.50;
    private double? _windowLeft;
    private double? _windowTop;
    private double _windowWidth = 1440;
    private double _windowHeight = 880;
    private bool _isWindowMaximized;
    private bool _hasFinishedInit;
    private readonly List<string> _openEditorPaths = [];
    private string? _previewEditorCanonicalPath;

    private string _sourceCode = string.Empty;
    private DiagramParameters _params = new();
    private string? _currentFilePath;
    private bool _isDirty;
    private DiagramDocumentMode _documentMode = DiagramDocumentMode.PlantUML;
    private string _bpmnCanvasXml = string.Empty;
    private ulong _bpmnImportRevision;
    private string _whiteboardCanvasXml = string.Empty;
    private ulong _whiteboardImportRevision;
    private int _whiteboardElementCount;
    private bool _whiteboardSnapToGrid = true;
    private Controls.WhiteboardInspectorState _whiteboardInspectorState = new();
    private string _sqlDdlCanvasSource = string.Empty;
    private ulong _sqlDdlImportRevision;
    private SqlSchemaSyntax _sqlDdlSyntax = SqlSchemaSyntax.Sql;
    private SqlDialect _sqlDdlDialect = SqlDialect.PostgreSql;
    private int _sqlDdlTableCount;
    private int _sqlDdlRelationCount;
    private Controls.SqlDdlInspectorState _sqlDdlInspectorState = new();
    private ulong _webPreviewRevision;
    private int _swaggerEndpointCount;
    private string? _swaggerSpecTitle;
    private int _markdownWordCount;
    private bool _isBpmnSimulationActive;
    private Guid _bpmnSimulationToggleNonce = Guid.NewGuid();
    private Guid _bpmnSimulationResetNonce = Guid.NewGuid();

    private string _lastValidSvg = string.Empty;
    private int _lastValidSourceLineOffset;
    private string? _rawErrorSvg;
    private bool _showRawErrorDiagram;
    private DiagramSyntaxError? _syntaxError;
    private int _diagramPixelWidth;
    private int _diagramPixelHeight;
    private int _renderDurationMs;
    private bool _isRendering;
    private string? _engineErrorMessage;

    private int _zoomPercent = 100;
    private CanvasBackdrop _canvasBackdrop = CanvasBackdrop.Grid;
    private StudioAppearanceTheme _appearanceTheme = StudioAppearanceTheme.System;
    private int _cursorLine = 1;
    private int _cursorColumn = 1;
    private int _bpmnElementCount;
    private bool _isSidebarVisible = true;
    private bool _isTextVisible = true;
    private bool _isDiagramVisible = true;
    private bool _isInspectorVisible;

    private string? _workspaceFolderPath;
    private WorkspaceScanResult? _workspaceScanResult;
    private readonly HashSet<string> _expandedFolderPaths = new(StringComparer.OrdinalIgnoreCase);
    private string _sidebarSearchQuery = string.Empty;
    private WorkspaceFileTypeFilter _explorerFileTypeFilter = WorkspaceFileTypeFilter.All;
    private ExplorerViewMode _explorerViewMode = ExplorerViewMode.Compact;
    private string? _customJavaPath;
    private string? _customGraphvizDotPath;
    private string? _customPlantUmlJarPath;
    private bool _isExporting;
    private string? _statusMessage;
    private bool _statusIsWarning;
    private readonly List<NavigationHistoryEntry> _navigationBackStack = [];
    private readonly List<NavigationHistoryEntry> _navigationForwardStack = [];
    private CallActivityNavigationError? _callActivityNavigationError;
    private Guid _zoomFitNonce = Guid.NewGuid();
    private Guid _previewReloadNonce = Guid.NewGuid();
    private string? _focusedTreeEntryId;
    private string _suggestedUntitledStem = "sequence";

    public ObservableCollection<FlatTreeEntry> VisibleWorkspaceEntries { get; } = [];
    public ObservableCollection<PathBreadcrumbSegment> ActiveFileBreadcrumbs { get; } = [];
    public ObservableCollection<DiagramTemplate> Templates { get; } = [];
    public JpegExportOptions ExportOptions { get; } = new();

    public event Action<int>? JumpToLineRequested;
    public event Action? OpenExportSheetRequested;
    public event Action<string?>? OpenTemplateManagerRequested;
    public event Action? OpenQuickOpenRequested;
    public event Action? OpenSettingsRequested;
    public event Action? OpenNewWindowRequested;
    public event Action<string?>? OpenFolderInNewWindowRequested;
    public event Action<string?>? OpenManualRequested;
    public event Action? OpenShortcutsRequested;
    public event Action<byte[]>? CopyImageToClipboardRequested;
    public event Action<StudioAppearanceTheme>? ThemeChanged;
    public event Action<string, string>? ErrorAlertRequested;
    public event Func<string, string, bool?>? SaveBeforeDiscardRequested;
    public event Func<string, string, bool>? ConfirmActionRequested;
    public event Func<string, string, string?>? PromptTextRequested;
    public event Action? OpenEditorsChanged;

    public StudioViewModel(
        string? settingsPathOverride = null,
        string? templatesPathOverride = null,
        PlantUmlRenderService? sharedRenderService = null,
        bool ownsRenderService = true,
        bool restoreLastWorkspace = true)
    {
        _renderService = sharedRenderService ?? new PlantUmlRenderService();
        _ownsRenderService = sharedRenderService is null || ownsRenderService;
        if (!string.IsNullOrWhiteSpace(settingsPathOverride))
        {
            _settingsPath = settingsPathOverride;
        }
        else
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrEmpty(appData))
                appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
            _settingsPath = Path.Combine(appData, "Topograph", "settings.json");
        }
        _templateStore = !string.IsNullOrWhiteSpace(templatesPathOverride)
            ? new TemplateStore(templatesPathOverride)
            : new TemplateStore();

        var settings = LoadSettings();
        if (StudioAppearanceThemeExtensions.FromPersistedRawValue(settings.AppearanceTheme) is { } savedTheme)
        {
            _appearanceTheme = savedTheme;
        }
        ApplyRuntimeOverrides(settings.CustomJavaPath, settings.CustomGraphvizDotPath, settings.CustomPlantUmlJarPath, save: false);

        ReloadTemplates();
        var first = Templates.FirstOrDefault() ?? TemplateStore.FactoryBuiltIns[0];
        _suggestedUntitledStem = first.Kind.SuggestedFileStem();
        _hasActiveDocument = false;
        _sourceCode = string.Empty;
        _currentSavedBaseline = null;
        _params = new DiagramParameters();

        _recentWorkspaces = RecentWorkspacesHelper.Normalize(settings.RecentWorkspaces, pruneMissing: true);
        RecentWorkspacesUpdated += OnExternalRecentWorkspacesUpdated;

        RebuildBreadcrumbs();

        if (restoreLastWorkspace && !string.IsNullOrEmpty(settings.LastWorkspaceFolderPath) && Directory.Exists(settings.LastWorkspaceFolderPath))
        {
            foreach (var p in settings.LastExpandedFolderPaths)
            {
                _expandedFolderPaths.Add(p);
            }
            OpenFolder(settings.LastWorkspaceFolderPath, autoSelectFirstDiagramIfCleanUntitled: false, preserveExpanded: true);
        }

        RestoreLayoutSettings(settings);
        _hasFinishedInit = true;
    }

    public bool HasActiveDocument => _hasActiveDocument;
    public bool IsDiagramFullScreen => _isDiagramFullScreen;
    public DiagramPlacement DiagramPlacement => _diagramPlacement;
    public double SidebarWidth => _sidebarWidth;
    public double InspectorWidth => _inspectorWidth;
    public double TextSplitRatio => _textSplitRatio;
    public double VerticalSplitRatio => _verticalSplitRatio;
    public double? WindowLeft => _windowLeft;
    public double? WindowTop => _windowTop;
    public double WindowWidth => _windowWidth;
    public double WindowHeight => _windowHeight;
    public bool IsWindowMaximized => _isWindowMaximized;
    public string SourceCode => _sourceCode;
    public DiagramParameters Params => _params;
    public string? CurrentFilePath => _currentFilePath;
    public bool IsDirty => _isDirty;
    public DiagramDocumentMode DocumentMode => _documentMode;
    public string BpmnCanvasXml => _bpmnCanvasXml;
    public ulong BpmnImportRevision => _bpmnImportRevision;
    public string WhiteboardCanvasXml => _whiteboardCanvasXml;
    public ulong WhiteboardImportRevision => _whiteboardImportRevision;
    public int WhiteboardElementCount => _whiteboardElementCount;
    public Controls.WhiteboardInspectorState WhiteboardInspectorState => _whiteboardInspectorState;
    public string SqlDdlCanvasSource => _sqlDdlCanvasSource;
    public ulong SqlDdlImportRevision => _sqlDdlImportRevision;
    public SqlSchemaSyntax SqlDdlSyntax => _sqlDdlSyntax;
    public SqlDialect SqlDdlDialect => _sqlDdlDialect;
    public int SqlDdlTableCount => _sqlDdlTableCount;
    public int SqlDdlRelationCount => _sqlDdlRelationCount;
    public Controls.SqlDdlInspectorState SqlDdlInspectorState => _sqlDdlInspectorState;
    public bool WhiteboardSnapToGrid
    {
        get => _whiteboardSnapToGrid;
        set
        {
            if (SetProperty(ref _whiteboardSnapToGrid, value) && _hasFinishedInit)
            {
                SaveSettings();
            }
        }
    }
    public ulong WebPreviewRevision => _webPreviewRevision;
    public int SwaggerEndpointCount => _swaggerEndpointCount;
    public string? SwaggerSpecTitle => _swaggerSpecTitle;
    public int MarkdownWordCount => _markdownWordCount;
    public bool IsBpmnSimulationActive => _isBpmnSimulationActive;
    public Guid BpmnSimulationToggleNonce => _bpmnSimulationToggleNonce;
    public Guid BpmnSimulationResetNonce => _bpmnSimulationResetNonce;
    public string DisplayedSvg => (_syntaxError is not null && _showRawErrorDiagram && !string.IsNullOrEmpty(_rawErrorSvg))
        ? _rawErrorSvg
        : _lastValidSvg;
    public string? RawErrorSvg => _rawErrorSvg;
    public bool ShowRawErrorDiagram
    {
        get => _showRawErrorDiagram;
        set
        {
            if (SetProperty(ref _showRawErrorDiagram, value))
                OnPropertyChanged(nameof(DisplayedSvg));
        }
    }
    public DiagramSyntaxError? SyntaxError => _syntaxError;
    public int DiagramPixelWidth => _diagramPixelWidth;
    public int DiagramPixelHeight => _diagramPixelHeight;
    public int RenderDurationMs => _renderDurationMs;
    public bool IsRendering => _isRendering;
    public string? EngineErrorMessage => _engineErrorMessage;
    public int ZoomPercent
    {
        get => _zoomPercent;
        set => SetProperty(ref _zoomPercent, Math.Clamp(value, 15, 500));
    }
    public CanvasBackdrop CanvasBackdrop
    {
        get => _canvasBackdrop;
        set
        {
            if (SetProperty(ref _canvasBackdrop, value) && _hasFinishedInit)
            {
                SaveSettings();
            }
        }
    }
    public StudioAppearanceTheme AppearanceTheme => _appearanceTheme;
    public int CursorLine => _cursorLine;
    public int CursorColumn => _cursorColumn;
    public int BpmnElementCount => _bpmnElementCount;
    public bool IsSidebarVisible => _isSidebarVisible;
    public bool IsTextVisible => _isTextVisible;
    public bool IsDiagramVisible => _isDiagramVisible;
    public bool IsInspectorVisible => _isInspectorVisible;
    public string? WorkspaceFolderPath => _workspaceFolderPath;
    public WorkspaceScanResult? WorkspaceScanResult => _workspaceScanResult;
    public string SidebarSearchQuery
    {
        get => _sidebarSearchQuery;
        set
        {
            if (SetProperty(ref _sidebarSearchQuery, value))
                RebuildVisibleTree();
        }
    }
    public WorkspaceFileTypeFilter ExplorerFileTypeFilter
    {
        get => _explorerFileTypeFilter;
        set
        {
            if (SetProperty(ref _explorerFileTypeFilter, value))
            {
                OnPropertyChanged(nameof(FilterPlantUmlOnly));
                RebuildVisibleTree();
                if (_hasFinishedInit) SaveSettings();
            }
        }
    }
    public ExplorerViewMode ExplorerViewMode
    {
        get => _explorerViewMode;
        set
        {
            if (SetProperty(ref _explorerViewMode, value))
            {
                RebuildVisibleTree();
                if (_hasFinishedInit) SaveSettings();
            }
        }
    }
    public bool FilterPlantUmlOnly
    {
        get => _explorerFileTypeFilter != WorkspaceFileTypeFilter.All;
        set => ExplorerFileTypeFilter = value ? WorkspaceFileTypeFilter.Diagrams : WorkspaceFileTypeFilter.All;
    }
    public string? CustomJavaPath => _customJavaPath;
    public string? CustomGraphvizDotPath => _customGraphvizDotPath;
    public string? CustomPlantUmlJarPath => _customPlantUmlJarPath;
    public bool IsExporting => _isExporting;
    public string? StatusMessage => _statusMessage;
    public bool StatusIsWarning => _statusIsWarning;
    public bool CanNavigateBack => _navigationBackStack.Count > 0;
    public bool CanNavigateForward => _navigationForwardStack.Count > 0;
    public NavigationHistoryEntry? NavigationBackEntry => _navigationBackStack.Count > 0 ? _navigationBackStack[^1] : null;
    public NavigationHistoryEntry? NavigationForwardEntry => _navigationForwardStack.Count > 0 ? _navigationForwardStack[^1] : null;
    public CallActivityNavigationError? CallActivityNavigationError => _callActivityNavigationError;
    public string NavigationBackTooltip
    {
        get
        {
            if (NavigationBackEntry is not { } back) return "Navigate Back";
            var chain = string.Join(" \u2192 ", _navigationBackStack.Select(e => e.DisplayName).Append(DocumentBaseName));
            return $"Back to {back.FileName} (Alt+Left)\nHistory: {chain}";
        }
    }
    public Guid ZoomFitNonce => _zoomFitNonce;
    public Guid PreviewReloadNonce => _previewReloadNonce;
    public string? FocusedTreeEntryId
    {
        get => _focusedTreeEntryId;
        set => SetProperty(ref _focusedTreeEntryId, value);
    }
    public bool HasAnyUnsavedChanges => _isDirty || _unsavedBuffers.Count > 0;
    public int UnsavedBufferCount => _unsavedBuffers.Count;
    public string DefaultUntitledFilename => _documentMode switch
    {
        DiagramDocumentMode.Bpmn => "Untitled.bpmn",
        DiagramDocumentMode.Mermaid => "Untitled.mmd",
        DiagramDocumentMode.Whiteboard => "Untitled.drawio",
        DiagramDocumentMode.SqlDdl => _sqlDdlSyntax == SqlSchemaSyntax.Dbml ? "Untitled.dbml" : "Untitled.sql",
        DiagramDocumentMode.Markdown => "Untitled.md",
        DiagramDocumentMode.Swagger => "Untitled.swagger.json",
        DiagramDocumentMode.JsonData => $"Untitled.{_jsonDataFlavor.DefaultExtension()}",
        _ => "Untitled.puml"
    };
    public string WindowTitle
    {
        get
        {
            if (!_hasActiveDocument)
            {
                var folder = _workspaceFolderPath is not null ? $" \u2014 {Path.GetFileName(_workspaceFolderPath)}" : string.Empty;
                return $"Topograph{folder}";
            }
            var filename = _currentFilePath is not null ? Path.GetFileName(_currentFilePath) : DefaultUntitledFilename;
            var dirtyMarker = _isDirty ? " \u2014 Edited" : string.Empty;
            var ws = _workspaceFolderPath is not null ? $" \u2022 {Path.GetFileName(_workspaceFolderPath)}" : string.Empty;
            return $"{filename}{dirtyMarker}{ws} \u2014 Topograph";
        }
    }
    public string DocumentBaseName => _currentFilePath is not null
        ? Path.GetFileNameWithoutExtension(_currentFilePath)
        : _suggestedUntitledStem;
    public string ActiveDocumentIdentity => !_hasActiveDocument
        ? "welcome-start"
        : (_currentFilePath is not null ? WorkspaceScanner.CanonicalPath(_currentFilePath) : $"untitled-{_untitledSessionId}");
    public int LineCount => Math.Max(1, _sourceCode.Split('\n').Length);
    public string TelemetryBufferPath
    {
        get
        {
            if (!_hasActiveDocument)
            {
                return _workspaceFolderPath is not null ? Path.GetFileName(_workspaceFolderPath) : "NO FOLDER OPEN";
            }
            return _currentFilePath is not null
                ? RelativeWorkspacePath(_currentFilePath)
                : $"BUFFER:{DefaultUntitledFilename.ToUpperInvariant()}";
        }
    }

    public IEnumerable<DiagramTemplate> BuiltInTemplates => Templates.Where(t => t.IsBuiltIn);
    public IEnumerable<DiagramTemplate> CustomTemplates => Templates.Where(t => !t.IsBuiltIn);
    public TemplateStore TemplateStore => _templateStore;

    public bool HasUnsavedChanges(string canonicalPath) => _unsavedBuffers.ContainsKey(canonicalPath);

    public bool DirectoryHasUnsavedChanges(FileTreeNode node) =>
        WorkspaceScanner.ContainsDescendant(node, _unsavedBuffers.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase));

    public bool IsTemplateCustomized(DiagramTemplate template) =>
        template.IsBuiltIn && _templateStore.IsBuiltInCustomized(template.Id);

    public void AttachBpmnBridge(IBpmnCanvasBridge? bridge) => _bpmnBridge = bridge;
    public void AttachWhiteboardBridge(IWhiteboardCanvasBridge? bridge) => _whiteboardBridge = bridge;
    public void AttachSqlDdlBridge(ISqlDdlCanvasBridge? bridge) => _sqlDdlBridge = bridge;

    public void ReloadTemplates()
    {
        Templates.Clear();
        foreach (var t in _templateStore.LoadTemplates())
            Templates.Add(t);
    }

    public void UpdateCodeFromEditor(string newCode)
    {
        if (_isSyncingFromInspector || _isSyncingFromBpmnCanvas || _isSyncingFromWhiteboardCanvas || _isSyncingFromSqlDdlCanvas) return;
        if (string.Equals(newCode, _sourceCode, StringComparison.Ordinal)) return;

        _isSyncingFromEditor = true;
        _sourceCode = newCode;
        OnPropertyChanged(nameof(SourceCode));
        OnPropertyChanged(nameof(LineCount));

        if (_documentMode == DiagramDocumentMode.PlantUML)
        {
            _params = DiagramParamsSyncEngine.Parse(newCode);
            OnPropertyChanged(nameof(Params));
        }

        SyncActiveBufferDirtyState();
        _isSyncingFromEditor = false;

        if (_documentMode == DiagramDocumentMode.Bpmn)
        {
            ScheduleBpmnImportFromEditor(220);
        }
        else if (_documentMode == DiagramDocumentMode.Mermaid)
        {
            ScheduleMermaidPreviewRefresh(160);
        }
        else if (_documentMode == DiagramDocumentMode.Whiteboard)
        {
            ScheduleWhiteboardImportFromEditor(220);
        }
        else if (_documentMode == DiagramDocumentMode.SqlDdl)
        {
            ScheduleSqlDdlImportFromEditor(220);
        }
        else if (_documentMode is DiagramDocumentMode.Markdown or DiagramDocumentMode.Swagger)
        {
            ScheduleWebPreviewRefresh(220);
        }
        else if (_documentMode == DiagramDocumentMode.JsonData)
        {
            ScheduleJsonDataPreviewRefresh(180);
        }
        else
        {
            ScheduleRender(120);
        }
        SyncActiveDocumentIntoCompareIfNeeded();
    }

    public void HandleMarkdownRendered(int durationMs, int wordCount)
    {
        if (_documentMode != DiagramDocumentMode.Markdown) return;
        _isRendering = false;
        _syntaxError = null;
        _engineErrorMessage = null;
        _renderDurationMs = Math.Max(1, durationMs);
        _markdownWordCount = Math.Max(0, wordCount);
        OnPropertyChanged(nameof(IsRendering));
        OnPropertyChanged(nameof(SyntaxError));
        OnPropertyChanged(nameof(EngineErrorMessage));
        OnPropertyChanged(nameof(RenderDurationMs));
        OnPropertyChanged(nameof(MarkdownWordCount));
    }

    public void HandleSwaggerRendered(int durationMs, int endpointCount, string? title)
    {
        if (_documentMode != DiagramDocumentMode.Swagger) return;
        _isRendering = false;
        _syntaxError = null;
        _engineErrorMessage = null;
        _renderDurationMs = Math.Max(1, durationMs);
        _swaggerEndpointCount = Math.Max(0, endpointCount);
        _swaggerSpecTitle = string.IsNullOrWhiteSpace(title) ? null : title.Trim();
        OnPropertyChanged(nameof(IsRendering));
        OnPropertyChanged(nameof(SyntaxError));
        OnPropertyChanged(nameof(EngineErrorMessage));
        OnPropertyChanged(nameof(RenderDurationMs));
        OnPropertyChanged(nameof(SwaggerEndpointCount));
        OnPropertyChanged(nameof(SwaggerSpecTitle));
    }

    public void HandleSwaggerError(int line, string message)
    {
        if (_documentMode != DiagramDocumentMode.Swagger) return;
        _isRendering = false;
        _syntaxError = new DiagramSyntaxError(Math.Max(1, line), message);
        OnPropertyChanged(nameof(IsRendering));
        OnPropertyChanged(nameof(SyntaxError));
    }

    private void ScheduleWebPreviewRefresh(int debounceMs)
    {
        if (_documentMode is not (DiagramDocumentMode.Markdown or DiagramDocumentMode.Swagger)) return;
        _webPreviewCts?.Cancel();
        _webPreviewCts = new CancellationTokenSource();
        var token = _webPreviewCts.Token;
        var mode = _documentMode;
        var sourceSnapshot = _sourceCode;

        _ = Task.Run(async () =>
        {
            try
            {
                if (debounceMs > 0) await Task.Delay(debounceMs, token);
                DiagramSyntaxError? swaggerErr = mode == DiagramDocumentMode.Swagger
                    ? SwaggerValidator.Validate(sourceSnapshot)
                    : null;
                if (token.IsCancellationRequested) return;

                Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (token.IsCancellationRequested) return;
                    if (swaggerErr is not null)
                    {
                        _isRendering = false;
                        _syntaxError = swaggerErr;
                        OnPropertyChanged(nameof(IsRendering));
                        OnPropertyChanged(nameof(SyntaxError));
                    }
                    else
                    {
                        _syntaxError = null;
                        _webPreviewRevision++;
                        OnPropertyChanged(nameof(SyntaxError));
                        OnPropertyChanged(nameof(WebPreviewRevision));
                        if (mode == DiagramDocumentMode.Markdown)
                        {
                            ScheduleMarkdownEmbeddedPlantUmlRender(sourceSnapshot, _currentFilePath);
                        }
                    }
                });
            }
            catch (OperationCanceledException) { }
        }, token);
    }

    public void UpdateParamsFromInspector(DiagramParameters newParams)
    {
        if (_documentMode != DiagramDocumentMode.PlantUML || _isSyncingFromEditor) return;

        _isSyncingFromInspector = true;
        _params = newParams;
        OnPropertyChanged(nameof(Params));

        var updatedSource = DiagramParamsSyncEngine.Apply(newParams, _sourceCode);
        if (!string.Equals(updatedSource, _sourceCode, StringComparison.Ordinal))
        {
            _sourceCode = updatedSource;
            OnPropertyChanged(nameof(SourceCode));
            OnPropertyChanged(nameof(LineCount));
            SyncActiveBufferDirtyState();
        }
        _isSyncingFromInspector = false;

        ScheduleRender(70);
        SyncActiveDocumentIntoCompareIfNeeded();
    }

    public void ResetAllParameters() => UpdateParamsFromInspector(new DiagramParameters());

    public void UpdateCodeFromBpmnCanvas(string xml, int width, int height, int elementCount)
    {
        if (_documentMode != DiagramDocumentMode.Bpmn) return;
        if (_isBpmnSimulationActive) return;

        _bpmnCanvasXml = xml;
        if (width > 0 && height > 0)
        {
            _diagramPixelWidth = width;
            _diagramPixelHeight = height;
            OnPropertyChanged(nameof(DiagramPixelWidth));
            OnPropertyChanged(nameof(DiagramPixelHeight));
        }
        if (elementCount > 0)
        {
            _bpmnElementCount = elementCount;
            OnPropertyChanged(nameof(BpmnElementCount));
        }

        if (string.Equals(xml, _sourceCode, StringComparison.Ordinal)) return;

        _isSyncingFromBpmnCanvas = true;
        _sourceCode = xml;
        OnPropertyChanged(nameof(SourceCode));
        OnPropertyChanged(nameof(LineCount));
        _syntaxError = null;
        OnPropertyChanged(nameof(SyntaxError));
        _isRendering = false;
        OnPropertyChanged(nameof(IsRendering));
        SyncActiveBufferDirtyState();
        _isSyncingFromBpmnCanvas = false;
    }

    public void HandleBpmnRendered(int width, int height, int durationMs, int zoomPct, int elementCount)
    {
        if (_documentMode != DiagramDocumentMode.Bpmn) return;
        _isRendering = false;
        _syntaxError = null;
        _engineErrorMessage = null;
        _renderDurationMs = Math.Max(1, durationMs);
        if (width > 0 && height > 0)
        {
            _diagramPixelWidth = width;
            _diagramPixelHeight = height;
        }
        _bpmnElementCount = Math.Max(0, elementCount);
        if (zoomPct >= 15 && zoomPct <= 500) ZoomPercent = zoomPct;

        OnPropertyChanged(nameof(IsRendering));
        OnPropertyChanged(nameof(SyntaxError));
        OnPropertyChanged(nameof(EngineErrorMessage));
        OnPropertyChanged(nameof(RenderDurationMs));
        OnPropertyChanged(nameof(DiagramPixelWidth));
        OnPropertyChanged(nameof(DiagramPixelHeight));
        OnPropertyChanged(nameof(BpmnElementCount));
    }

    public void HandleBpmnImportError(DiagramSyntaxError err)
    {
        if (_documentMode != DiagramDocumentMode.Bpmn) return;
        _isRendering = false;
        _syntaxError = err;
        OnPropertyChanged(nameof(IsRendering));
        OnPropertyChanged(nameof(SyntaxError));
    }

    public void HandleBpmnSimulationStateChanged(bool active)
    {
        if (_documentMode != DiagramDocumentMode.Bpmn) return;
        _isBpmnSimulationActive = active;
        OnPropertyChanged(nameof(IsBpmnSimulationActive));
    }

    public void UpdateCodeFromWhiteboardCanvas(string xml, int width, int height, int elementCount)
    {
        if (_documentMode != DiagramDocumentMode.Whiteboard) return;
        _whiteboardCanvasXml = xml;
        if (width > 0 && height > 0)
        {
            _diagramPixelWidth = width;
            _diagramPixelHeight = height;
            OnPropertyChanged(nameof(DiagramPixelWidth));
            OnPropertyChanged(nameof(DiagramPixelHeight));
        }
        _whiteboardElementCount = Math.Max(0, elementCount);
        OnPropertyChanged(nameof(WhiteboardElementCount));

        if (string.Equals(xml, _sourceCode, StringComparison.Ordinal)) return;

        _isSyncingFromWhiteboardCanvas = true;
        _sourceCode = xml;
        OnPropertyChanged(nameof(SourceCode));
        OnPropertyChanged(nameof(LineCount));
        _syntaxError = null;
        OnPropertyChanged(nameof(SyntaxError));
        _isRendering = false;
        OnPropertyChanged(nameof(IsRendering));
        SyncActiveBufferDirtyState();
        _isSyncingFromWhiteboardCanvas = false;
    }

    public void HandleWhiteboardRendered(int width, int height, int durationMs, int zoomPct, int elementCount)
    {
        if (_documentMode != DiagramDocumentMode.Whiteboard) return;
        _isRendering = false;
        _syntaxError = null;
        _engineErrorMessage = null;
        _renderDurationMs = Math.Max(1, durationMs);
        if (width > 0 && height > 0)
        {
            _diagramPixelWidth = width;
            _diagramPixelHeight = height;
        }
        _whiteboardElementCount = Math.Max(0, elementCount);
        if (zoomPct >= 15 && zoomPct <= 500) ZoomPercent = zoomPct;

        OnPropertyChanged(nameof(IsRendering));
        OnPropertyChanged(nameof(SyntaxError));
        OnPropertyChanged(nameof(EngineErrorMessage));
        OnPropertyChanged(nameof(RenderDurationMs));
        OnPropertyChanged(nameof(DiagramPixelWidth));
        OnPropertyChanged(nameof(DiagramPixelHeight));
        OnPropertyChanged(nameof(WhiteboardElementCount));
    }

    public void HandleWhiteboardImportError(DiagramSyntaxError err)
    {
        if (_documentMode != DiagramDocumentMode.Whiteboard) return;
        _isRendering = false;
        _syntaxError = err;
        OnPropertyChanged(nameof(IsRendering));
        OnPropertyChanged(nameof(SyntaxError));
    }

    public void HandleWhiteboardSelectionChanged(Controls.WhiteboardInspectorState state)
    {
        if (_documentMode != DiagramDocumentMode.Whiteboard) return;
        _whiteboardInspectorState = state;
        _whiteboardSnapToGrid = state.Canvas.SnapToGrid;
        OnPropertyChanged(nameof(WhiteboardInspectorState));
        OnPropertyChanged(nameof(WhiteboardSnapToGrid));
    }

    public void ApplyWhiteboardStyle(Dictionary<string, object?> patch) => _whiteboardBridge?.ApplyStylePatch(patch);
    public void ApplyWhiteboardGeometry(Dictionary<string, object?> patch) => _whiteboardBridge?.ApplyGeometryPatch(patch);
    public void RunWhiteboardAction(string action, object? value = null) => _whiteboardBridge?.RunAction(action, value);

    public void UpdateCodeFromSqlDdlCanvas(string code, int width, int height, int tableCount, int relationCount, SqlSchemaSyntax syntax, SqlDialect dialect)
    {
        if (_documentMode != DiagramDocumentMode.SqlDdl) return;
        _sqlDdlCanvasSource = code;
        _sqlDdlTableCount = Math.Max(0, tableCount);
        _sqlDdlRelationCount = Math.Max(0, relationCount);
        _sqlDdlSyntax = syntax;
        _sqlDdlDialect = dialect;
        if (width > 0 && height > 0)
        {
            _diagramPixelWidth = width;
            _diagramPixelHeight = height;
            OnPropertyChanged(nameof(DiagramPixelWidth));
            OnPropertyChanged(nameof(DiagramPixelHeight));
        }
        OnPropertyChanged(nameof(SqlDdlTableCount));
        OnPropertyChanged(nameof(SqlDdlRelationCount));
        OnPropertyChanged(nameof(SqlDdlSyntax));
        OnPropertyChanged(nameof(SqlDdlDialect));

        if (string.Equals(code, _sourceCode, StringComparison.Ordinal)) return;

        _isSyncingFromSqlDdlCanvas = true;
        _sourceCode = code;
        OnPropertyChanged(nameof(SourceCode));
        OnPropertyChanged(nameof(LineCount));
        _syntaxError = null;
        OnPropertyChanged(nameof(SyntaxError));
        _isRendering = false;
        OnPropertyChanged(nameof(IsRendering));
        SyncActiveBufferDirtyState();
        _isSyncingFromSqlDdlCanvas = false;
    }

    public void HandleSqlDdlRendered(int width, int height, int durationMs, int zoomPct, int tableCount, int relationCount, SqlSchemaSyntax syntax, SqlDialect dialect)
    {
        if (_documentMode != DiagramDocumentMode.SqlDdl) return;
        _isRendering = false;
        _syntaxError = null;
        _engineErrorMessage = null;
        _renderDurationMs = Math.Max(1, durationMs);
        if (width > 0 && height > 0)
        {
            _diagramPixelWidth = width;
            _diagramPixelHeight = height;
        }
        _sqlDdlTableCount = Math.Max(0, tableCount);
        _sqlDdlRelationCount = Math.Max(0, relationCount);
        _sqlDdlSyntax = syntax;
        _sqlDdlDialect = dialect;
        if (zoomPct >= 15 && zoomPct <= 500) ZoomPercent = zoomPct;

        OnPropertyChanged(nameof(IsRendering));
        OnPropertyChanged(nameof(SyntaxError));
        OnPropertyChanged(nameof(EngineErrorMessage));
        OnPropertyChanged(nameof(RenderDurationMs));
        OnPropertyChanged(nameof(DiagramPixelWidth));
        OnPropertyChanged(nameof(DiagramPixelHeight));
        OnPropertyChanged(nameof(SqlDdlTableCount));
        OnPropertyChanged(nameof(SqlDdlRelationCount));
        OnPropertyChanged(nameof(SqlDdlSyntax));
        OnPropertyChanged(nameof(SqlDdlDialect));
    }

    public void HandleSqlDdlImportError(DiagramSyntaxError err)
    {
        if (_documentMode != DiagramDocumentMode.SqlDdl) return;
        _isRendering = false;
        _syntaxError = err;
        OnPropertyChanged(nameof(IsRendering));
        OnPropertyChanged(nameof(SyntaxError));
    }

    public void HandleSqlDdlSelectionChanged(Controls.SqlDdlInspectorState state)
    {
        if (_documentMode != DiagramDocumentMode.SqlDdl) return;
        _sqlDdlInspectorState = state;
        _sqlDdlSyntax = state.Syntax;
        _sqlDdlDialect = state.Dialect;
        _sqlDdlTableCount = state.TableCount;
        _sqlDdlRelationCount = state.RelationCount;
        OnPropertyChanged(nameof(SqlDdlInspectorState));
        OnPropertyChanged(nameof(SqlDdlSyntax));
        OnPropertyChanged(nameof(SqlDdlDialect));
        OnPropertyChanged(nameof(SqlDdlTableCount));
        OnPropertyChanged(nameof(SqlDdlRelationCount));
    }

    public void RunSqlDdlAction(string action, object? payload = null) => _sqlDdlBridge?.RunAction(action, payload);

    public void OpenGeneratedPlantUmlEr(string pumlCode)
    {
        if (string.IsNullOrWhiteSpace(pumlCode)) return;
        if (!ConfirmDiscardIfDirty()) return;
        ClearNavigationHistory();
        _suggestedUntitledStem = "er-diagram";
        LoadFreshContent(pumlCode, null, pumlCode, dirty: true, preferredMode: DiagramDocumentMode.PlantUML);
        ShowTransientStatus("Opened generated PlantUML ER diagram");
    }

    public async Task CopyFormattedSqlToClipboardAsync(SqlDialect? dialect = null)
    {
        if (_sqlDdlBridge is null) return;
        try
        {
            var sql = await _sqlDdlBridge.ExportFormattedSqlAsync(dialect?.RawValue());
            if (!string.IsNullOrEmpty(sql))
            {
                Clipboard.SetText(sql);
                ShowTransientStatus("Copied formatted SQL to clipboard");
            }
        }
        catch (Exception ex)
        {
            ShowTransientStatus($"SQL export failed: {ex.Message}", isWarning: true);
        }
    }

    public async Task CopyFormattedDbmlToClipboardAsync()
    {
        if (_sqlDdlBridge is null) return;
        try
        {
            var dbml = await _sqlDdlBridge.ExportFormattedDbmlAsync();
            if (!string.IsNullOrEmpty(dbml))
            {
                Clipboard.SetText(dbml);
                ShowTransientStatus("Copied DBML to clipboard");
            }
        }
        catch (Exception ex)
        {
            ShowTransientStatus($"DBML export failed: {ex.Message}", isWarning: true);
        }
    }

    public void UpdateCursorPosition(int line, int column)
    {
        if (_cursorLine != line)
        {
            _cursorLine = Math.Max(1, line);
            OnPropertyChanged(nameof(CursorLine));
        }
        if (_cursorColumn != column)
        {
            _cursorColumn = Math.Max(1, column);
            OnPropertyChanged(nameof(CursorColumn));
        }
    }

    public void NewDocument()
    {
        if (!ConfirmDiscardIfDirty()) return;
        ClearNavigationHistory();
        var tpl = Templates.FirstOrDefault() ?? TemplateStore.FactoryBuiltIns[0];
        _suggestedUntitledStem = tpl.Kind.SuggestedFileStem();
        LoadFreshContent(tpl.Code, null, tpl.Code, dirty: false);
        ShowTransientStatus($"New {tpl.Name} diagram");
    }

    public void CreateFromTemplate(DiagramTemplate template)
    {
        if (!ConfirmDiscardIfDirty()) return;
        ClearNavigationHistory();
        _suggestedUntitledStem = template.Kind.SuggestedFileStem();
        LoadFreshContent(
            template.Code,
            null,
            template.Code,
            dirty: false,
            preferredMode: template.Kind.DocumentMode());
        if (_documentMode == DiagramDocumentMode.Markdown && !_isTextVisible)
        {
            _isTextVisible = true;
            _markdownSessionTextVisible = true;
            OnPropertyChanged(nameof(IsTextVisible));
        }
        var statusNoun = _documentMode == DiagramDocumentMode.Markdown ? "" : " diagram";
        ShowTransientStatus($"New {template.Name}{statusNoun}");
    }

    public void CreateBlankDiagram()
    {
        if (!ConfirmDiscardIfDirty()) return;
        ClearNavigationHistory();
        _suggestedUntitledStem = "diagram";
        LoadFreshContent(TemplateStore.BlankTemplateCode, null, TemplateStore.BlankTemplateCode, dirty: false);
        ShowTransientStatus("New blank PlantUML diagram");
    }

    public void CreateBlankBpmnDiagram()
    {
        if (!ConfirmDiscardIfDirty()) return;
        ClearNavigationHistory();
        _suggestedUntitledStem = "bpmn-process";
        LoadFreshContent(TemplateStore.BlankBpmnTemplateCode, null, TemplateStore.BlankBpmnTemplateCode, dirty: false);
        ShowTransientStatus("New blank BPMN 2.0 diagram");
    }

    public void CreateBlankWhiteboardDiagram()
    {
        if (!ConfirmDiscardIfDirty()) return;
        ClearNavigationHistory();
        _suggestedUntitledStem = "whiteboard";
        LoadFreshContent(WhiteboardSupport.BlankWhiteboardXml, null, WhiteboardSupport.BlankWhiteboardXml, dirty: false, preferredMode: DiagramDocumentMode.Whiteboard);
        ShowTransientStatus("New blank whiteboard (.drawio)");
    }

    public void CreateBlankSqlDdlDiagram()
    {
        if (!ConfirmDiscardIfDirty()) return;
        ClearNavigationHistory();
        _suggestedUntitledStem = "schema";
        LoadFreshContent(SqlDdlSupport.BlankSqlDdl, null, SqlDdlSupport.BlankSqlDdl, dirty: false, preferredMode: DiagramDocumentMode.SqlDdl);
        ShowTransientStatus("New blank SQL DDL schema (.sql)");
    }

    public void CreateBlankDbmlDiagram()
    {
        if (!ConfirmDiscardIfDirty()) return;
        ClearNavigationHistory();
        _suggestedUntitledStem = "schema";
        LoadFreshContent(SqlDdlSupport.BlankDbml, null, SqlDdlSupport.BlankDbml, dirty: false, preferredMode: DiagramDocumentMode.SqlDdl);
        ShowTransientStatus("New blank DBML schema (.dbml)");
    }

    public void CreateBlankMarkdownDocument()
    {
        if (!ConfirmDiscardIfDirty()) return;
        ClearNavigationHistory();
        _suggestedUntitledStem = "document";
        LoadFreshContent(
            TemplateStore.BlankMarkdownTemplateCode,
            null,
            TemplateStore.BlankMarkdownTemplateCode,
            dirty: false,
            preferredMode: DiagramDocumentMode.Markdown);
        if (!_isTextVisible)
        {
            _isTextVisible = true;
            _markdownSessionTextVisible = true;
            OnPropertyChanged(nameof(IsTextVisible));
        }
        ShowTransientStatus("New blank Markdown document");
    }

    public void CreateNewDiagramInFolder(DiagramTemplate? template = null, string? targetDirectory = null)
    {
        var dir = targetDirectory ?? _workspaceFolderPath;
        if (string.IsNullOrEmpty(dir))
        {
            OpenFolderPanel();
            return;
        }

        var chosen = template ?? Templates.FirstOrDefault() ?? TemplateStore.FactoryBuiltIns[0];
        var ext = chosen.Kind.FileExtension();
        var defaultName = SuggestAvailableFilename(dir, chosen.Kind.SuggestedFileStem(), ext);
        var title = template is null ? "New File in Folder" : $"New {chosen.Name} File";
        var prompt = template is null
            ? $"Enter filename inside \"{Path.GetFileName(dir)}\" (e.g. flow.puml or notes.md):"
            : $"Enter filename inside \"{Path.GetFileName(dir)}\" (e.g. {defaultName}):";
        var entered = PromptTextRequested?.Invoke(title, prompt);
        // If UI provides prefill or returns entered name
        if (entered is null) return;
        var clean = entered.Trim();
        if (clean.Length == 0) clean = defaultName;
        if (Path.GetExtension(clean).Length == 0) clean += $".{ext}";

        var destPath = Path.Combine(dir, clean);
        if (File.Exists(destPath))
        {
            ErrorAlertRequested?.Invoke("File Already Exists", $"A file named \"{clean}\" already exists in this folder.");
            return;
        }

        var initialCode = chosen.Code;
        if (template is null)
        {
            var chosenExt = Path.GetExtension(clean).TrimStart('.').ToLowerInvariant();
            if (chosenExt is "md" or "markdown")
            {
                initialCode = TemplateStore.BlankMarkdownTemplateCode;
            }
            else if (chosenExt is "bpmn" or "bpmn2")
            {
                initialCode = TemplateStore.BlankBpmnTemplateCode;
            }
            else if (chosenExt is "drawio" or "topograph")
            {
                initialCode = WhiteboardSupport.BlankWhiteboardXml;
            }
        }

        try
        {
            File.WriteAllText(destPath, initialCode, Encoding.UTF8);
            RefreshWorkspaceTree(silent: true);
            EnsureParentsExpanded(destPath);
            OpenFile(destPath);
            ShowTransientStatus($"Created {clean}");
        }
        catch (Exception ex)
        {
            ErrorAlertRequested?.Invoke("Failed to Create File", ex.Message);
        }
    }

    public void OpenDocumentPanel()
    {
        if (!ConfirmDiscardIfDirty()) return;
        var dlg = new OpenFileDialog
        {
            Title = "Open File",
            Filter = "All Supported Files|*.puml;*.plantuml;*.iuml;*.wsd;*.pu;*.bpmn;*.bpmn2;*.mmd;*.mermaid;*.drawio;*.topograph;*.xml;*.sql;*.ddl;*.dbml;*.md;*.markdown;*.json;*.jsonc;*.json5;*.jsonl;*.ndjson;*.yaml;*.yml;*.http;*.rest;*.toml;*.ini;*.env;*.log|PlantUML Diagrams|*.puml;*.plantuml;*.iuml;*.wsd;*.pu|BPMN 2.0 Diagrams|*.bpmn;*.bpmn2;*.xml|Mermaid Diagrams|*.mmd;*.mermaid|Whiteboard (.drawio)|*.drawio;*.topograph|SQL DDL & DBML|*.sql;*.ddl;*.dbml|JSON / YAML / HTTP / Config|*.json;*.jsonc;*.json5;*.jsonl;*.ndjson;*.yaml;*.yml;*.http;*.rest;*.toml;*.ini;*.env;*.log|Markdown Documents|*.md;*.markdown|All Files|*.*",
            InitialDirectory = _workspaceFolderPath ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (dlg.ShowDialog() == true)
        {
            OpenFile(dlg.FileName);
        }
    }

    public void OpenFolderPanel()
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Open Diagram Workspace Folder",
            InitialDirectory = _workspaceFolderPath ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (dlg.ShowDialog() == true && !string.IsNullOrEmpty(dlg.FolderName))
        {
            OpenFolder(dlg.FolderName, autoSelectFirstDiagramIfCleanUntitled: false);
        }
    }

    public void OpenFolder(string folderPath, bool autoSelectFirstDiagramIfCleanUntitled = true, bool preserveExpanded = false)
    {
        if (!Directory.Exists(folderPath)) return;
        var fullPath = Path.GetFullPath(folderPath);
        if (_workspaceFolderPath is null || !string.Equals(WorkspaceScanner.CanonicalPath(_workspaceFolderPath), WorkspaceScanner.CanonicalPath(fullPath), StringComparison.Ordinal))
        {
            ClearNavigationHistory();
        }
        _workspaceFolderPath = fullPath;
        if (!preserveExpanded) _expandedFolderPaths.Clear();

        var scan = WorkspaceScanner.Scan(fullPath);
        _workspaceScanResult = scan;
        _isSidebarVisible = true;
        OnPropertyChanged(nameof(WorkspaceFolderPath));
        OnPropertyChanged(nameof(WorkspaceScanResult));
        OnPropertyChanged(nameof(IsSidebarVisible));
        OnPropertyChanged(nameof(WindowTitle));

        StartWatchingFolder(fullPath);
        ReloadWorkbenchMetadata();
        _recentWorkspaces = RecentWorkspacesHelper.Record(_recentWorkspaces, fullPath);
        OnPropertyChanged(nameof(RecentWorkspaces));
        RebuildVisibleTree();
        RebuildBreadcrumbs();
        RefreshGitStatus();
        SaveSettings();
        RecentWorkspacesUpdated?.Invoke(_settingsPath, _recentWorkspaces);

        if (autoSelectFirstDiagramIfCleanUntitled && _currentFilePath is null && !_isDirty)
        {
            if (WorkspaceScanner.FirstDiagramFile(scan.RootNode) is { } firstDiagram)
            {
                OpenFile(firstDiagram.FullPath);
            }
        }

        ShowTransientStatus($"Opened folder {Path.GetFileName(fullPath)} ({scan.PlantUmlFiles} diagram files)");
    }

    public void CloseWorkspaceFolder()
    {
        if (!ConfirmDiscardIfDirty()) return;
        StopWatchingFolder();
        ClearNavigationHistory();
        ClearGitState();
        _previewEditorCanonicalPath = null;
        _openEditorPaths.Clear();
        ClearToWelcomePage();
        _workspaceFolderPath = null;
        _workspaceScanResult = null;
        _workspaceLintReport = null;
        _isLintingWorkspace = false;
        OnPropertyChanged(nameof(WorkspaceLintReport));
        OnPropertyChanged(nameof(IsLintingWorkspace));
        _expandedFolderPaths.Clear();
        VisibleWorkspaceEntries.Clear();
        OnPropertyChanged(nameof(WorkspaceFolderPath));
        OnPropertyChanged(nameof(WorkspaceScanResult));
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(TelemetryBufferPath));
        OpenEditorsChanged?.Invoke();
        RebuildBreadcrumbs();
        SaveSettings();
        ShowTransientStatus("Closed workspace folder");
    }

    public void OpenFile(string filePath, bool preserveNavigationHistory = false, bool asPreview = false)
    {
        if (!File.Exists(filePath)) return;
        if (!preserveNavigationHistory)
        {
            ClearNavigationHistory();
        }
        else if (_callActivityNavigationError is not null)
        {
            _callActivityNavigationError = null;
            OnPropertyChanged(nameof(CallActivityNavigationError));
        }

        var fullPath = Path.GetFullPath(filePath);
        var canonical = WorkspaceScanner.CanonicalPath(fullPath);

        if (_hasActiveDocument && _currentFilePath is not null && WorkspaceScanner.CanonicalPath(_currentFilePath) == canonical)
        {
            if (!asPreview && _previewEditorCanonicalPath == canonical)
            {
                _previewEditorCanonicalPath = null;
                OpenEditorsChanged?.Invoke();
            }
            return;
        }

        if (_hasActiveDocument && _currentFilePath is not null)
        {
            SyncActiveBufferDirtyState();
        }

        if (_unsavedBuffers.TryGetValue(canonical, out var buffered))
        {
            LoadFreshContent(buffered.Content, buffered.FilePath, buffered.SavedBaseline, dirty: true, asPreview: false);
            EnsureParentsExpanded(fullPath);
            _focusedTreeEntryId = canonical;
            OnPropertyChanged(nameof(FocusedTreeEntryId));
            RebuildBreadcrumbs();
            return;
        }

        try
        {
            var text = File.ReadAllText(fullPath, Encoding.UTF8);
            LoadFreshContent(text, fullPath, text, dirty: false, asPreview: asPreview);
            EnsureParentsExpanded(fullPath);
            _focusedTreeEntryId = canonical;
            OnPropertyChanged(nameof(FocusedTreeEntryId));
            RebuildBreadcrumbs();
            ShowTransientStatus($"Opened {Path.GetFileName(fullPath)}");
        }
        catch (Exception ex)
        {
            ErrorAlertRequested?.Invoke("Failed to Open File", ex.Message);
        }
    }

    public void SelectTreeNode(FileTreeNode node, bool asPreview = false)
    {
        _focusedTreeEntryId = node.Id;
        OnPropertyChanged(nameof(FocusedTreeEntryId));
        if (node.IsDirectory)
        {
            ToggleFolderExpansion(node);
            return;
        }
        if (node.IsEditableText)
        {
            OpenFile(node.FullPath, asPreview: asPreview);
        }
    }

    public void ToggleFolderExpansion(FileTreeNode node)
    {
        if (!node.IsDirectory) return;
        if (!_expandedFolderPaths.Add(node.Id))
        {
            _expandedFolderPaths.Remove(node.Id);
        }
        RebuildVisibleTree();
        SaveSettings();
    }

    public void ExpandAllFolders()
    {
        if (_workspaceScanResult is null) return;
        _expandedFolderPaths.UnionWith(WorkspaceScanner.AllDirectoryPaths(_workspaceScanResult.RootNode));
        RebuildVisibleTree();
        SaveSettings();
    }

    public void CollapseAllFolders()
    {
        _expandedFolderPaths.Clear();
        RebuildVisibleTree();
        SaveSettings();
    }

    public void LocateActiveFileInSidebar()
    {
        if (_workspaceFolderPath is null || _currentFilePath is null) return;
        if (!_isSidebarVisible)
        {
            _isSidebarVisible = true;
            OnPropertyChanged(nameof(IsSidebarVisible));
        }
        if (_explorerFileTypeFilter != WorkspaceFileTypeFilter.All
            && _workspaceScanResult is { } scan
            && FindNodeByCanonical(WorkspaceScanner.CanonicalPath(_currentFilePath), scan.RootNode) is { } activeNode
            && !_explorerFileTypeFilter.Matches(activeNode))
        {
            ExplorerFileTypeFilter = WorkspaceFileTypeFilter.All;
        }
        EnsureParentsExpanded(_currentFilePath);
        _focusedTreeEntryId = WorkspaceScanner.CanonicalPath(_currentFilePath);
        OnPropertyChanged(nameof(FocusedTreeEntryId));
    }

    private static FileTreeNode? FindNodeByCanonical(string canonical, FileTreeNode root)
    {
        if (root.Id == canonical) return root;
        foreach (var child in root.Children)
        {
            if (FindNodeByCanonical(canonical, child) is { } hit) return hit;
        }
        return null;
    }

    public void FocusBreadcrumbSegment(PathBreadcrumbSegment segment)
    {
        if (_workspaceFolderPath is null) return;
        if (!_isSidebarVisible)
        {
            _isSidebarVisible = true;
            OnPropertyChanged(nameof(IsSidebarVisible));
        }
        if (segment.IsDirectory)
        {
            _expandedFolderPaths.Add(segment.Id);
            RebuildVisibleTree();
        }
        else if (File.Exists(segment.FullPath))
        {
            EnsureParentsExpanded(segment.FullPath);
        }
        _focusedTreeEntryId = segment.Id;
        OnPropertyChanged(nameof(FocusedTreeEntryId));
    }

    public bool SaveDocument()
    {
        if (!_hasActiveDocument) return false;
        if (_currentFilePath is null)
        {
            return SaveDocumentAs();
        }
        var saved = WriteDocument(_currentFilePath);
        if (saved && _workspaceFolderPath is not null)
            RunWorkspaceLint(silent: true);
        return saved;
    }

    public bool SaveDocumentAs()
    {
        if (!_hasActiveDocument) return false;
        string title;
        string filter;
        string defaultExt;
        switch (_documentMode)
        {
            case DiagramDocumentMode.Bpmn:
                title = "Save BPMN 2.0 File";
                filter = "BPMN 2.0 Diagram (*.bpmn)|*.bpmn|BPMN 2 XML (*.bpmn2)|*.bpmn2|XML (*.xml)|*.xml";
                defaultExt = ".bpmn";
                break;
            case DiagramDocumentMode.Mermaid:
                title = "Save Mermaid Diagram";
                filter = "Mermaid Diagram (*.mmd)|*.mmd|Mermaid (*.mermaid)|*.mermaid|All Files|*.*";
                defaultExt = ".mmd";
                break;
            case DiagramDocumentMode.Whiteboard:
                title = "Save Whiteboard File";
                filter = "draw.io Whiteboard (*.drawio)|*.drawio|Topograph Whiteboard (*.topograph)|*.topograph|XML (*.xml)|*.xml";
                defaultExt = ".drawio";
                break;
            case DiagramDocumentMode.Markdown:
                title = "Save Markdown Document";
                filter = "Markdown (*.md)|*.md|Markdown (*.markdown)|*.markdown|All Files|*.*";
                defaultExt = ".md";
                break;
            case DiagramDocumentMode.Swagger:
                title = "Save Swagger / OpenAPI Spec";
                filter = "OpenAPI JSON (*.json)|*.json|OpenAPI YAML (*.yaml;*.yml)|*.yaml;*.yml|All Files|*.*";
                defaultExt = ".json";
                break;
            case DiagramDocumentMode.SqlDdl:
                title = _sqlDdlSyntax == SqlSchemaSyntax.Dbml ? "Save DBML Schema" : "Save SQL DDL Schema";
                filter = "SQL DDL (*.sql;*.ddl)|*.sql;*.ddl|DBML Schema (*.dbml)|*.dbml|All Files|*.*";
                defaultExt = _sqlDdlSyntax == SqlSchemaSyntax.Dbml ? ".dbml" : ".sql";
                break;
            case DiagramDocumentMode.JsonData:
                title = $"Save {_jsonDataFlavor.DisplayName()} Document";
                filter = "JSON (*.json)|*.json|JSONC / JSON5 (*.jsonc;*.json5)|*.jsonc;*.json5|JSONL (*.jsonl;*.ndjson)|*.jsonl;*.ndjson|YAML (*.yaml;*.yml)|*.yaml;*.yml|HTTP Requests (*.http;*.rest)|*.http;*.rest|TOML / INI (*.toml;*.ini;*.env)|*.toml;*.ini;*.env|All Files|*.*";
                defaultExt = $".{_jsonDataFlavor.DefaultExtension()}";
                break;
            default:
                title = "Save PlantUML File";
                filter = "PlantUML Diagram (*.puml)|*.puml|PlantUML (*.plantuml)|*.plantuml|All Files|*.*";
                defaultExt = ".puml";
                break;
        }
        var dlg = new SaveFileDialog
        {
            Title = title,
            Filter = filter,
            DefaultExt = defaultExt,
            FileName = _currentFilePath is not null ? Path.GetFileName(_currentFilePath) : $"{DocumentBaseName}{defaultExt}",
            InitialDirectory = _currentFilePath is not null
                ? Path.GetDirectoryName(_currentFilePath)
                : (_workspaceFolderPath ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))
        };
        if (dlg.ShowDialog() != true) return false;
        return WriteDocument(dlg.FileName);
    }

    public bool SaveAllDocuments()
    {
        if (_unsavedBuffers.Count == 0)
        {
            return _isDirty ? SaveDocument() : true;
        }

        foreach (var buf in _unsavedBuffers.Values.ToList())
        {
            try
            {
                File.WriteAllText(buf.FilePath, buf.Content, Encoding.UTF8);
                _unsavedBuffers.Remove(buf.CanonicalPath);
                if (_currentFilePath is not null && WorkspaceScanner.CanonicalPath(_currentFilePath) == buf.CanonicalPath)
                {
                    _currentSavedBaseline = buf.Content;
                    _isDirty = false;
                }
            }
            catch (Exception ex)
            {
                ErrorAlertRequested?.Invoke("Save All Failed", $"Failed to save {Path.GetFileName(buf.FilePath)}: {ex.Message}");
                return false;
            }
        }

        if (_isDirty && _currentFilePath is null)
        {
            if (!SaveDocumentAs()) return false;
        }

        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(HasAnyUnsavedChanges));
        OnPropertyChanged(nameof(UnsavedBufferCount));
        OnPropertyChanged(nameof(WindowTitle));
        RebuildVisibleTree();
        RefreshGitStatus();
        ShowTransientStatus("All changes saved");
        return true;
    }

    private bool WriteDocument(string path)
    {
        try
        {
            var fullPath = Path.GetFullPath(path);
            var dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(fullPath, _sourceCode, Encoding.UTF8);

            if (_currentFilePath is not null)
            {
                _unsavedBuffers.Remove(WorkspaceScanner.CanonicalPath(_currentFilePath));
            }
            _unsavedBuffers.Remove(WorkspaceScanner.CanonicalPath(fullPath));

            _currentFilePath = fullPath;
            _currentSavedBaseline = _sourceCode;
            _isDirty = false;
            RegisterOpenEditor(fullPath, asPreview: false);

            OnPropertyChanged(nameof(CurrentFilePath));
            OnPropertyChanged(nameof(IsDirty));
            OnPropertyChanged(nameof(HasAnyUnsavedChanges));
            OnPropertyChanged(nameof(UnsavedBufferCount));
            OnPropertyChanged(nameof(WindowTitle));
            OnPropertyChanged(nameof(TelemetryBufferPath));
            OpenEditorsChanged?.Invoke();
            RebuildBreadcrumbs();
            RefreshWorkspaceTree(silent: true);
            ShowTransientStatus($"Saved {Path.GetFileName(fullPath)}");
            return true;
        }
        catch (Exception ex)
        {
            ErrorAlertRequested?.Invoke("Save Failed", ex.Message);
            return false;
        }
    }

    public bool ConfirmDiscardIfDirty()
    {
        if (!HasAnyUnsavedChanges) return true;
        if (SaveBeforeDiscardRequested is null) return true;

        var title = _unsavedBuffers.Count > 1
            ? $"Save changes to {_unsavedBuffers.Count} unsaved files?"
            : $"Save changes to \"{(CurrentFilePath is not null ? Path.GetFileName(CurrentFilePath) : DefaultUntitledFilename)}\"?";
        var msg = "Your unsaved diagram edits will be lost if you don't save them.";

        bool? choice = SaveBeforeDiscardRequested.Invoke(title, msg);
        if (choice == true)
        {
            return SaveAllDocuments();
        }
        if (choice == false)
        {
            _unsavedBuffers.Clear();
            _isDirty = false;
            OnPropertyChanged(nameof(IsDirty));
            OnPropertyChanged(nameof(HasAnyUnsavedChanges));
            OnPropertyChanged(nameof(UnsavedBufferCount));
            OnPropertyChanged(nameof(WindowTitle));
            return true;
        }
        return false;
    }

    public void PromptNewFolder()
    {
        if (_workspaceFolderPath is null) return;
        var name = PromptTextRequested?.Invoke("New Folder", $"Enter folder name inside \"{Path.GetFileName(_workspaceFolderPath)}\":");
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            var newDir = Path.Combine(_workspaceFolderPath, name.Trim());
            Directory.CreateDirectory(newDir);
            _expandedFolderPaths.Add(WorkspaceScanner.CanonicalPath(newDir));
            RefreshWorkspaceTree(silent: true);
            ShowTransientStatus($"Created folder {name.Trim()}");
        }
        catch (Exception ex)
        {
            ErrorAlertRequested?.Invoke("Failed to Create Folder", ex.Message);
        }
    }

    public void RefreshWorkspaceTree(bool silent)
    {
        if (_workspaceFolderPath is null || !Directory.Exists(_workspaceFolderPath)) return;
        _workspaceScanResult = WorkspaceScanner.Scan(_workspaceFolderPath);
        ReloadWorkbenchMetadata();
        OnPropertyChanged(nameof(WorkspaceScanResult));
        RebuildVisibleTree();
        RefreshGitStatus();
        RunWorkspaceLint(silent: true);
        if (!silent) ShowTransientStatus("Workspace refreshed");
    }

    public string RelativeWorkspacePath(string filePath)
    {
        if (_workspaceFolderPath is null) return Path.GetFileName(filePath);
        return Path.GetRelativePath(_workspaceFolderPath, filePath).Replace('\\', '/');
    }

    public string BuildIncludeDirective(string targetFilePath)
    {
        var baseDir = _currentFilePath is not null
            ? Path.GetDirectoryName(_currentFilePath)
            : _workspaceFolderPath;
        if (!string.IsNullOrEmpty(baseDir))
        {
            var rel = Path.GetRelativePath(baseDir, targetFilePath).Replace('\\', '/');
            return $"!include {rel}";
        }
        return $"!include {Path.GetFileName(targetFilePath)}";
    }

    // MARK: - Exports

    public void OpenExportJpegSheet()
    {
        if (!_hasActiveDocument || !_documentMode.IsDiagramFormat())
        {
            ShowTransientStatus("Export is available for PlantUML, BPMN, and Whiteboard diagrams", isWarning: true);
            return;
        }
        if (_documentMode == DiagramDocumentMode.PlantUML && _params.CanvasBackgroundColor is { } bg)
        {
            ExportOptions.BackgroundColorHex = bg;
        }
        else if (_documentMode is DiagramDocumentMode.Bpmn or DiagramDocumentMode.Whiteboard)
        {
            ExportOptions.BackgroundColorHex = "#FFFFFF";
        }
        OpenExportSheetRequested?.Invoke();
    }

    public async Task<JpegExportResult> ExportCurrentDiagramJpegAsync(JpegExportOptions opts)
    {
        if (_documentMode == DiagramDocumentMode.Mermaid)
        {
            if (_syntaxError is { } err)
                throw PlantUmlServiceException.ExportError($"Fix Mermaid error at line {err.Line}: {err.Message}");
            if (_mermaidBridge is null)
                throw PlantUmlServiceException.ExportError("Show the Diagram pane (Ctrl+2) to export this Mermaid diagram.");

            var pngData = await _mermaidBridge.ExportPngBytesAsync(opts.SizingMode is JpegSizingMode.ScaleMultiplier sm ? sm.Factor : 2.0);
            var metrics = PlantUmlRenderService.ComputeExportMetrics(Math.Max(1, _diagramPixelWidth), Math.Max(1, _diagramPixelHeight), opts.SizingMode);
            return PlantUmlRenderService.CompositePngToJpeg(pngData, opts.Quality, opts.BackgroundColorHex, metrics.EffectiveDpi);
        }

        if (_documentMode == DiagramDocumentMode.SqlDdl)
        {
            if (_syntaxError is { } err)
                throw PlantUmlServiceException.ExportError($"Fix SQL DDL / DBML error at line {err.Line}: {err.Message}");
            if (_sqlDdlBridge is null)
                throw PlantUmlServiceException.ExportError("Show the Diagram pane (Ctrl+2) to export this schema diagram.");

            var svgInfo = await _sqlDdlBridge.ExportSvgAsync();
            var metrics = PlantUmlRenderService.ComputeExportMetrics(svgInfo.Width, svgInfo.Height, opts.SizingMode);
            var pngData = await _sqlDdlBridge.RasterizePngAsync(metrics.PixelWidth, metrics.PixelHeight, opts.BackgroundColorHex);
            return PlantUmlRenderService.CompositePngToJpeg(pngData, opts.Quality, opts.BackgroundColorHex, metrics.EffectiveDpi);
        }

        if (_documentMode == DiagramDocumentMode.Whiteboard)
        {
            if (_syntaxError is { } err)
                throw PlantUmlServiceException.ExportError($"Fix Whiteboard XML error at line {err.Line}: {err.Message}");
            if (_whiteboardBridge is null)
                throw PlantUmlServiceException.ExportError("Show the Diagram pane (Ctrl+2) to export this whiteboard diagram.");

            var svgInfo = await _whiteboardBridge.ExportSvgAsync();
            var metrics = PlantUmlRenderService.ComputeExportMetrics(svgInfo.Width, svgInfo.Height, opts.SizingMode);
            var pngData = await _whiteboardBridge.RasterizePngAsync(metrics.PixelWidth, metrics.PixelHeight, opts.BackgroundColorHex);
            return PlantUmlRenderService.CompositePngToJpeg(pngData, opts.Quality, opts.BackgroundColorHex, metrics.EffectiveDpi);
        }

        if (_documentMode == DiagramDocumentMode.Bpmn)
        {
            if (_syntaxError is { } err)
                throw PlantUmlServiceException.ExportError($"Fix BPMN XML error at line {err.Line}: {err.Message}");
            if (_bpmnBridge is null)
                throw PlantUmlServiceException.ExportError("Show the Diagram pane (Ctrl+2) to export this BPMN 2.0 diagram.");

            var svgInfo = await _bpmnBridge.ExportSvgAsync();
            var metrics = PlantUmlRenderService.ComputeExportMetrics(svgInfo.Width, svgInfo.Height, opts.SizingMode);
            var pngData = await _bpmnBridge.RasterizePngAsync(metrics.PixelWidth, metrics.PixelHeight, opts.BackgroundColorHex);
            return PlantUmlRenderService.CompositePngToJpeg(pngData, opts.Quality, opts.BackgroundColorHex, metrics.EffectiveDpi);
        }

        return await _renderService.ExportHighResJpegAsync(_sourceCode, Math.Max(1, _diagramPixelWidth), opts, EffectiveRenderDocumentPath);
    }

    public async Task<byte[]> ExportCurrentDiagramPngAsync(double scaleMultiplier = 2.0)
    {
        if (_documentMode == DiagramDocumentMode.Mermaid)
        {
            if (_syntaxError is { } err)
                throw PlantUmlServiceException.ExportError($"Fix Mermaid error at line {err.Line}: {err.Message}");
            if (_mermaidBridge is null)
                throw PlantUmlServiceException.ExportError("Show the Diagram pane (Ctrl+2) to export this Mermaid diagram.");

            return await _mermaidBridge.ExportPngBytesAsync(scaleMultiplier);
        }

        if (_documentMode == DiagramDocumentMode.SqlDdl)
        {
            if (_syntaxError is { } err)
                throw PlantUmlServiceException.ExportError($"Fix SQL DDL / DBML error at line {err.Line}: {err.Message}");
            if (_sqlDdlBridge is null)
                throw PlantUmlServiceException.ExportError("Show the Diagram pane (Ctrl+2) to export this schema diagram.");

            var svgInfo = await _sqlDdlBridge.ExportSvgAsync();
            var metrics = PlantUmlRenderService.ComputeExportMetrics(svgInfo.Width, svgInfo.Height, new JpegSizingMode.ScaleMultiplier(scaleMultiplier));
            return await _sqlDdlBridge.RasterizePngAsync(metrics.PixelWidth, metrics.PixelHeight, null);
        }

        if (_documentMode == DiagramDocumentMode.Whiteboard)
        {
            if (_syntaxError is { } err)
                throw PlantUmlServiceException.ExportError($"Fix Whiteboard XML error at line {err.Line}: {err.Message}");
            if (_whiteboardBridge is null)
                throw PlantUmlServiceException.ExportError("Show the Diagram pane (Ctrl+2) to export this whiteboard diagram.");

            var svgInfo = await _whiteboardBridge.ExportSvgAsync();
            var metrics = PlantUmlRenderService.ComputeExportMetrics(svgInfo.Width, svgInfo.Height, new JpegSizingMode.ScaleMultiplier(scaleMultiplier));
            return await _whiteboardBridge.RasterizePngAsync(metrics.PixelWidth, metrics.PixelHeight, null);
        }

        if (_documentMode == DiagramDocumentMode.Bpmn)
        {
            if (_syntaxError is { } err)
                throw PlantUmlServiceException.ExportError($"Fix BPMN XML error at line {err.Line}: {err.Message}");
            if (_bpmnBridge is null)
                throw PlantUmlServiceException.ExportError("Show the Diagram pane (Ctrl+2) to export this BPMN 2.0 diagram.");

            var svgInfo = await _bpmnBridge.ExportSvgAsync();
            var metrics = PlantUmlRenderService.ComputeExportMetrics(svgInfo.Width, svgInfo.Height, new JpegSizingMode.ScaleMultiplier(scaleMultiplier));
            return await _bpmnBridge.RasterizePngAsync(metrics.PixelWidth, metrics.PixelHeight, null);
        }

        return await _renderService.ExportPngAsync(_sourceCode, Math.Max(1, _diagramPixelWidth), scaleMultiplier, EffectiveRenderDocumentPath);
    }

    public async Task<byte[]> ExportCurrentDiagramSvgAsync()
    {
        if (_documentMode == DiagramDocumentMode.Mermaid)
        {
            if (_syntaxError is { } err)
                throw PlantUmlServiceException.ExportError($"Fix Mermaid error at line {err.Line}: {err.Message}");
            if (_mermaidBridge is null)
                throw PlantUmlServiceException.ExportError("Show the Diagram pane (Ctrl+2) to export this Mermaid diagram.");

            var svg = await _mermaidBridge.ExportSvgAsync();
            return Encoding.UTF8.GetBytes(svg);
        }

        if (_documentMode == DiagramDocumentMode.SqlDdl)
        {
            if (_syntaxError is { } err)
                throw PlantUmlServiceException.ExportError($"Fix SQL DDL / DBML error at line {err.Line}: {err.Message}");
            if (_sqlDdlBridge is null)
                throw PlantUmlServiceException.ExportError("Show the Diagram pane (Ctrl+2) to export this schema diagram.");

            var svgInfo = await _sqlDdlBridge.ExportSvgAsync();
            return Encoding.UTF8.GetBytes(svgInfo.Svg);
        }

        if (_documentMode == DiagramDocumentMode.Whiteboard)
        {
            if (_syntaxError is { } err)
                throw PlantUmlServiceException.ExportError($"Fix Whiteboard XML error at line {err.Line}: {err.Message}");
            if (_whiteboardBridge is null)
                throw PlantUmlServiceException.ExportError("Show the Diagram pane (Ctrl+2) to export this whiteboard diagram.");

            var svgInfo = await _whiteboardBridge.ExportSvgAsync();
            return Encoding.UTF8.GetBytes(svgInfo.Svg);
        }

        if (_documentMode == DiagramDocumentMode.Bpmn)
        {
            if (_syntaxError is { } err)
                throw PlantUmlServiceException.ExportError($"Fix BPMN XML error at line {err.Line}: {err.Message}");
            if (_bpmnBridge is null)
                throw PlantUmlServiceException.ExportError("Show the Diagram pane (Ctrl+2) to export this BPMN 2.0 diagram.");

            var svgInfo = await _bpmnBridge.ExportSvgAsync();
            return Encoding.UTF8.GetBytes(svgInfo.Svg);
        }

        return await _renderService.ExportSvgAsync(_sourceCode, EffectiveRenderDocumentPath);
    }

    public async Task CopyJpegToClipboardAsync()
    {
        if (!_hasActiveDocument || !_documentMode.IsDiagramFormat())
        {
            ShowTransientStatus("Copy JPEG is available for PlantUML, BPMN, and Whiteboard diagrams", isWarning: true);
            return;
        }
        var opts = new JpegExportOptions
        {
            SizingMode = ExportOptions.SizingMode,
            Quality = ExportOptions.Quality,
            BackgroundColorHex = (_documentMode == DiagramDocumentMode.PlantUML && _params.CanvasBackgroundColor is { } bg)
                ? bg
                : ExportOptions.BackgroundColorHex
        };

        _isExporting = true;
        OnPropertyChanged(nameof(IsExporting));
        try
        {
            var result = await ExportCurrentDiagramJpegAsync(opts);
            CopyImageToClipboardRequested?.Invoke(result.JpegData);
            ShowTransientStatus($"Copied JPEG to clipboard ({result.PixelWidth}\u00D7{result.PixelHeight} px)");
        }
        catch (Exception ex)
        {
            ErrorAlertRequested?.Invoke("Copy JPEG Failed", ex.Message);
        }
        finally
        {
            _isExporting = false;
            OnPropertyChanged(nameof(IsExporting));
        }
    }

    public async Task ExportPngWithDialogAsync()
    {
        if (!_hasActiveDocument || !_documentMode.IsDiagramFormat())
        {
            ShowTransientStatus("PNG Export is available for PlantUML and BPMN diagrams", isWarning: true);
            return;
        }
        var dlg = new SaveFileDialog
        {
            Title = "Export PNG Image",
            Filter = "PNG Image (*.png)|*.png",
            DefaultExt = ".png",
            FileName = $"{DocumentBaseName}.png",
            InitialDirectory = _currentFilePath is not null ? Path.GetDirectoryName(_currentFilePath) : _workspaceFolderPath
        };
        if (dlg.ShowDialog() != true) return;

        _isExporting = true;
        OnPropertyChanged(nameof(IsExporting));
        try
        {
            var bytes = await ExportCurrentDiagramPngAsync(2.0);
            await File.WriteAllBytesAsync(dlg.FileName, bytes);
            ShowTransientStatus($"Exported PNG to {Path.GetFileName(dlg.FileName)}");
        }
        catch (Exception ex)
        {
            ErrorAlertRequested?.Invoke("PNG Export Failed", ex.Message);
        }
        finally
        {
            _isExporting = false;
            OnPropertyChanged(nameof(IsExporting));
        }
    }

    public async Task ExportSvgWithDialogAsync()
    {
        if (!_hasActiveDocument || !_documentMode.IsDiagramFormat())
        {
            ShowTransientStatus("SVG Export is available for PlantUML and BPMN diagrams", isWarning: true);
            return;
        }
        var dlg = new SaveFileDialog
        {
            Title = "Export Vector SVG",
            Filter = "Scalable Vector Graphics (*.svg)|*.svg",
            DefaultExt = ".svg",
            FileName = $"{DocumentBaseName}.svg",
            InitialDirectory = _currentFilePath is not null ? Path.GetDirectoryName(_currentFilePath) : _workspaceFolderPath
        };
        if (dlg.ShowDialog() != true) return;

        _isExporting = true;
        OnPropertyChanged(nameof(IsExporting));
        try
        {
            var bytes = await ExportCurrentDiagramSvgAsync();
            await File.WriteAllBytesAsync(dlg.FileName, bytes);
            ShowTransientStatus($"Exported SVG to {Path.GetFileName(dlg.FileName)}");
        }
        catch (Exception ex)
        {
            ErrorAlertRequested?.Invoke("SVG Export Failed", ex.Message);
        }
        finally
        {
            _isExporting = false;
            OnPropertyChanged(nameof(IsExporting));
        }
    }

    // MARK: - Pane, Theme, Zoom & Navigation

    public void ToggleSidebarPane()
    {
        if (_isDiagramFullScreen) _isDiagramFullScreen = false;
        _isSidebarVisible = !_isSidebarVisible;
        OnPropertyChanged(nameof(IsDiagramFullScreen));
        OnPropertyChanged(nameof(IsSidebarVisible));
        SaveSettings();
    }

    public void ToggleActivityTab(SidebarTab tab)
    {
        if (_isDiagramFullScreen)
        {
            _isDiagramFullScreen = false;
            SidebarTab = tab;
            _isSidebarVisible = true;
            OnPropertyChanged(nameof(IsDiagramFullScreen));
            OnPropertyChanged(nameof(IsSidebarVisible));
            SaveSettings();
            return;
        }
        if (_isSidebarVisible && _sidebarTab == tab)
        {
            _isSidebarVisible = false;
        }
        else
        {
            SidebarTab = tab;
            _isSidebarVisible = true;
        }
        OnPropertyChanged(nameof(IsSidebarVisible));
        SaveSettings();
    }

    public void ToggleDiagramPlacement()
    {
        if (_isDiagramFullScreen)
        {
            _isDiagramFullScreen = false;
            OnPropertyChanged(nameof(IsDiagramFullScreen));
        }
        if (!_isDiagramVisible)
        {
            _isDiagramVisible = true;
            OnPropertyChanged(nameof(IsDiagramVisible));
        }
        _diagramPlacement = _diagramPlacement == DiagramPlacement.Beside ? DiagramPlacement.Below : DiagramPlacement.Beside;
        OnPropertyChanged(nameof(DiagramPlacement));
        SaveSettings();
    }

    public void UpdateSplitLayout(double? sidebarWidth = null, double? inspectorWidth = null, double? textSplitRatio = null, double? verticalSplitRatio = null)
    {
        if (sidebarWidth is double sw && double.IsFinite(sw))
            _sidebarWidth = Math.Clamp(sw, 220, 500);
        if (inspectorWidth is double iw && double.IsFinite(iw))
            _inspectorWidth = Math.Clamp(iw, 240, 520);
        if (textSplitRatio is double tr && double.IsFinite(tr))
            _textSplitRatio = Math.Clamp(tr, 0.15, 0.85);
        if (verticalSplitRatio is double vr && double.IsFinite(vr))
            _verticalSplitRatio = Math.Clamp(vr, 0.15, 0.85);
        SaveSettings();
    }

    public void UpdateWindowBounds(double left, double top, double width, double height, bool isMaximized)
    {
        if (double.IsFinite(left)) _windowLeft = left;
        if (double.IsFinite(top)) _windowTop = top;
        if (double.IsFinite(width) && width >= 600) _windowWidth = width;
        if (double.IsFinite(height) && height >= 400) _windowHeight = height;
        _isWindowMaximized = isMaximized;
        SaveSettings();
    }

    public void ToggleDiagramFullScreen()
    {
        if (!_hasActiveDocument) return;
        if (!_isDiagramFullScreen && !_isDiagramVisible)
        {
            _isDiagramVisible = true;
            OnPropertyChanged(nameof(IsDiagramVisible));
        }
        _isDiagramFullScreen = !_isDiagramFullScreen;
        OnPropertyChanged(nameof(IsDiagramFullScreen));
    }

    public void ToggleTextPane()
    {
        if (_isTextVisible && !_isDiagramVisible && !_isInspectorVisible)
        {
            ShowTransientStatus("At least one content pane must remain visible");
            return;
        }
        _isTextVisible = !_isTextVisible;
        OnPropertyChanged(nameof(IsTextVisible));
        SaveSessionVisibilityForMode(_documentMode);
        SaveSettings();
    }

    public void ToggleDiagramPane()
    {
        if (_isDiagramVisible && !_isTextVisible && !_isInspectorVisible)
        {
            ShowTransientStatus("At least one content pane must remain visible");
            return;
        }
        _isDiagramVisible = !_isDiagramVisible;
        OnPropertyChanged(nameof(IsDiagramVisible));
        SaveSettings();
    }

    public void ToggleParamsPane()
    {
        if (_isInspectorVisible && !_isTextVisible && !_isDiagramVisible)
        {
            ShowTransientStatus("At least one content pane must remain visible");
            return;
        }
        _isInspectorVisible = !_isInspectorVisible;
        OnPropertyChanged(nameof(IsInspectorVisible));
        SaveSessionVisibilityForMode(_documentMode);
        SaveSettings();
    }

    // MARK: - Open Editors & Start Page

    public IReadOnlyList<OpenEditorItem> OpenEditorsList
    {
        get
        {
            if (!_hasActiveDocument) return [];
            var activeCanon = _currentFilePath is not null ? WorkspaceScanner.CanonicalPath(_currentFilePath) : null;
            var items = _openEditorPaths.Select(p =>
            {
                var full = Path.GetFullPath(p);
                var canonical = WorkspaceScanner.CanonicalPath(full);
                bool isActive = activeCanon == canonical;
                bool dirty = isActive ? _isDirty : _unsavedBuffers.ContainsKey(canonical);
                var mode = isActive ? _documentMode : BpmnSupport.DetectMode(full, string.Empty);
                return new OpenEditorItem(
                    Id: canonical,
                    FilePath: full,
                    Title: Path.GetFileName(full),
                    SubtitlePath: OpenEditorSubtitlePath(full),
                    DocumentMode: mode,
                    IsDirty: dirty,
                    IsActive: isActive,
                    IsPreview: string.Equals(_previewEditorCanonicalPath, canonical, StringComparison.Ordinal) && !dirty);
            }).ToList();

            if (_currentFilePath is null)
            {
                items.Insert(0, new OpenEditorItem(
                    Id: $"untitled:{_untitledSessionId}",
                    FilePath: null,
                    Title: DefaultUntitledFilename,
                    SubtitlePath: null,
                    DocumentMode: _documentMode,
                    IsDirty: _isDirty,
                    IsActive: true,
                    IsPreview: false));
            }
            return items;
        }
    }

    public void ClearToWelcomePage()
    {
        if (_isCompareModeActive) ExitCompareMode();
        _isSyncingFromInspector = true;
        _isSyncingFromBpmnCanvas = true;
        _isSyncingFromWhiteboardCanvas = true;
        _renderCts?.Cancel();
        _bpmnImportCts?.Cancel();
        _whiteboardImportCts?.Cancel();
        _sqlDdlImportCts?.Cancel();
        _webPreviewCts?.Cancel();

        _hasActiveDocument = false;
        _isDiagramFullScreen = false;
        _currentFilePath = null;
        _currentSavedBaseline = null;
        _isDirty = false;
        _documentMode = DiagramDocumentMode.PlantUML;
        _isBpmnSimulationActive = false;
        _sourceCode = string.Empty;
        _lastValidSvg = string.Empty;
        _syntaxError = null;
        _rawErrorSvg = null;
        _showRawErrorDiagram = false;
        _engineErrorMessage = null;
        _bpmnElementCount = 0;
        _whiteboardElementCount = 0;
        _swaggerEndpointCount = 0;
        _swaggerSpecTitle = null;
        _markdownWordCount = 0;
        _params = new DiagramParameters();
        _isSyncingFromInspector = false;
        _isSyncingFromBpmnCanvas = false;
        _isSyncingFromWhiteboardCanvas = false;

        OnPropertyChanged(nameof(HasActiveDocument));
        OnPropertyChanged(nameof(IsDiagramFullScreen));
        OnPropertyChanged(nameof(CurrentFilePath));
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(HasAnyUnsavedChanges));
        OnPropertyChanged(nameof(DocumentMode));
        OnPropertyChanged(nameof(SourceCode));
        OnPropertyChanged(nameof(DisplayedSvg));
        OnPropertyChanged(nameof(SyntaxError));
        OnPropertyChanged(nameof(EngineErrorMessage));
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(TelemetryBufferPath));
        OnPropertyChanged(nameof(ActiveDocumentIdentity));
        OnPropertyChanged(nameof(LineCount));
        OnPropertyChanged(nameof(Params));
        OnPropertyChanged(nameof(CanCompareActiveWithGitHead));
        OpenEditorsChanged?.Invoke();
        RebuildBreadcrumbs();
    }

    public void SelectOpenEditor(OpenEditorItem item)
    {
        if (item.FilePath is not null)
        {
            bool keepPreview = item.IsPreview;
            OpenFile(item.FilePath, asPreview: keepPreview);
        }
    }

    public void PinOpenEditor(OpenEditorItem item)
    {
        if (item.FilePath is null) return;
        if (_previewEditorCanonicalPath == item.Id)
        {
            _previewEditorCanonicalPath = null;
            OpenEditorsChanged?.Invoke();
        }
    }

    public bool CanCloseOpenEditorsToRight(OpenEditorItem item)
    {
        var items = OpenEditorsList.ToList();
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Id == item.Id) return i < items.Count - 1;
        }
        return false;
    }

    public void CloseOpenEditorsToRight(OpenEditorItem item)
    {
        var items = OpenEditorsList.ToList();
        int idx = items.FindIndex(i => i.Id == item.Id);
        if (idx < 0 || idx >= items.Count - 1) return;
        foreach (var target in items.Skip(idx + 1).ToList())
        {
            CloseOpenEditor(target);
        }
    }

    public void CloseActiveTab()
    {
        if (!_hasActiveDocument) return;
        var active = OpenEditorsList.FirstOrDefault(e => e.IsActive);
        if (active is not null)
        {
            CloseOpenEditor(active);
        }
        else
        {
            if (!ConfirmDiscardIfDirty()) return;
            ClearToWelcomePage();
        }
    }

    public void CloseOpenEditor(OpenEditorItem item)
    {
        if (item.IsDirty && !ConfirmDiscardEditor(item)) return;

        if (item.FilePath is not null)
        {
            _unsavedBuffers.Remove(item.Id);
            if (_previewEditorCanonicalPath == item.Id) _previewEditorCanonicalPath = null;
            int removedIdx = _openEditorPaths.FindIndex(p => WorkspaceScanner.CanonicalPath(p) == item.Id);
            if (removedIdx >= 0) _openEditorPaths.RemoveAt(removedIdx);

            if (item.IsActive)
            {
                if (_openEditorPaths.Count > 0)
                {
                    int nextIdx = Math.Min(Math.Max(0, removedIdx), _openEditorPaths.Count - 1);
                    OpenFile(_openEditorPaths[nextIdx], asPreview: _previewEditorCanonicalPath == WorkspaceScanner.CanonicalPath(_openEditorPaths[nextIdx]));
                }
                else
                {
                    ClearToWelcomePage();
                }
            }
            else
            {
                OpenEditorsChanged?.Invoke();
            }
        }
        else if (item.IsActive)
        {
            if (_openEditorPaths.Count > 0)
            {
                OpenFile(_openEditorPaths[0]);
            }
            else
            {
                ClearToWelcomePage();
            }
        }
        OnPropertyChanged(nameof(HasAnyUnsavedChanges));
        OnPropertyChanged(nameof(UnsavedBufferCount));
        RebuildVisibleTree();
    }

    public void CloseAllOpenEditors()
    {
        var items = OpenEditorsList.ToList();
        if (items.Count == 0) return;
        if (!ConfirmDiscardIfDirty()) return;
        _unsavedBuffers.Clear();
        _previewEditorCanonicalPath = null;
        _openEditorPaths.Clear();
        ClearToWelcomePage();
        RebuildVisibleTree();
    }

    private bool ConfirmDiscardEditor(OpenEditorItem item)
    {
        if (!item.IsDirty || SaveBeforeDiscardRequested is null) return true;
        bool? choice = SaveBeforeDiscardRequested.Invoke($"Save changes to \"{item.Title}\"?", "Your unsaved edits will be lost if you don't save them.");
        if (choice == true)
        {
            if (item.IsActive) return SaveDocument();
            if (item.FilePath is not null && _unsavedBuffers.TryGetValue(item.Id, out var buf))
            {
                try
                {
                    File.WriteAllText(buf.FilePath, buf.Content, Encoding.UTF8);
                    _unsavedBuffers.Remove(item.Id);
                    return true;
                }
                catch (Exception ex)
                {
                    ErrorAlertRequested?.Invoke("Save Failed", ex.Message);
                    return false;
                }
            }
        }
        return choice == false;
    }

    private void RegisterOpenEditor(string filePath, bool asPreview)
    {
        var full = Path.GetFullPath(filePath);
        var canonical = WorkspaceScanner.CanonicalPath(full);

        if (_openEditorPaths.Any(p => WorkspaceScanner.CanonicalPath(p) == canonical))
        {
            if (!asPreview && _previewEditorCanonicalPath == canonical)
            {
                _previewEditorCanonicalPath = null;
            }
            OpenEditorsChanged?.Invoke();
            return;
        }

        if (asPreview)
        {
            if (_previewEditorCanonicalPath is { } prevCanon && !_unsavedBuffers.ContainsKey(prevCanon))
            {
                int prevIdx = _openEditorPaths.FindIndex(p => WorkspaceScanner.CanonicalPath(p) == prevCanon);
                if (prevIdx >= 0)
                {
                    _openEditorPaths[prevIdx] = full;
                    _previewEditorCanonicalPath = canonical;
                    OpenEditorsChanged?.Invoke();
                    return;
                }
            }
            _openEditorPaths.Add(full);
            _previewEditorCanonicalPath = canonical;
        }
        else
        {
            _openEditorPaths.Add(full);
        }
        OpenEditorsChanged?.Invoke();
    }

    private string? OpenEditorSubtitlePath(string filePath)
    {
        var dir = Path.GetDirectoryName(filePath);
        if (string.IsNullOrEmpty(dir)) return null;
        if (_workspaceFolderPath is null) return Path.GetFileName(dir);
        var rel = RelativeWorkspacePath(filePath);
        var slashIdx = rel.LastIndexOf('/');
        return slashIdx > 0 ? rel[..slashIdx] : null;
    }

    public void ToggleBpmnSimulation()
    {
        if (_documentMode != DiagramDocumentMode.Bpmn) return;
        if (!_isDiagramVisible)
        {
            _isDiagramVisible = true;
            OnPropertyChanged(nameof(IsDiagramVisible));
        }
        _isBpmnSimulationActive = !_isBpmnSimulationActive;
        _bpmnSimulationToggleNonce = Guid.NewGuid();
        OnPropertyChanged(nameof(IsBpmnSimulationActive));
        OnPropertyChanged(nameof(BpmnSimulationToggleNonce));
        ShowTransientStatus(_isBpmnSimulationActive
            ? "Token simulation started \u2014 click Start Event to run marbles"
            : "Token simulation stopped");
    }

    public void ResetBpmnSimulation()
    {
        if (_documentMode != DiagramDocumentMode.Bpmn) return;
        _bpmnSimulationResetNonce = Guid.NewGuid();
        OnPropertyChanged(nameof(BpmnSimulationResetNonce));
        ShowTransientStatus("Token simulation reset");
    }

    public void SetAppearanceTheme(StudioAppearanceTheme theme)
    {
        if (_appearanceTheme == theme) return;
        _appearanceTheme = theme;
        OnPropertyChanged(nameof(AppearanceTheme));
        ThemeChanged?.Invoke(_appearanceTheme);
        SaveSettings();
        ShowTransientStatus($"Theme: {theme.DisplayName()}");
    }

    public void ToggleAppearanceTheme() => SetAppearanceTheme(_appearanceTheme.Next());

    public void OpenSettings() => OpenSettingsRequested?.Invoke();

    public void UpdateRuntimeOverrides(string? javaPath, string? dotPath, string? jarPath)
    {
        ApplyRuntimeOverrides(javaPath, dotPath, jarPath, save: true);
        if (_hasActiveDocument && _documentMode == DiagramDocumentMode.PlantUML)
        {
            _ = _renderService.ShutdownAsync().ContinueWith(_ =>
            {
                Application.Current?.Dispatcher.Invoke(() => ScheduleRender(0));
            });
        }
    }

    private void ApplyRuntimeOverrides(string? javaPath, string? dotPath, string? jarPath, bool save)
    {
        _customJavaPath = string.IsNullOrWhiteSpace(javaPath) ? null : javaPath.Trim();
        _customGraphvizDotPath = string.IsNullOrWhiteSpace(dotPath) ? null : dotPath.Trim();
        _customPlantUmlJarPath = string.IsNullOrWhiteSpace(jarPath) ? null : jarPath.Trim();
        PlantUmlRenderService.CustomJavaPath = _customJavaPath;
        PlantUmlRenderService.CustomGraphvizDotPath = _customGraphvizDotPath;
        PlantUmlRenderService.CustomPlantUmlJarPath = _customPlantUmlJarPath;
        OnPropertyChanged(nameof(CustomJavaPath));
        OnPropertyChanged(nameof(CustomGraphvizDotPath));
        OnPropertyChanged(nameof(CustomPlantUmlJarPath));
        if (save && _hasFinishedInit) SaveSettings();
    }

    public void ZoomIn() => ZoomPercent = Math.Min(400, ZoomPercent + 20);
    public void ZoomOut() => ZoomPercent = Math.Max(25, ZoomPercent - 20);
    public void ResetZoom() => ZoomPercent = 100;
    public void ZoomToFit()
    {
        _zoomFitNonce = Guid.NewGuid();
        OnPropertyChanged(nameof(ZoomFitNonce));
    }

    public void JumpToSyntaxErrorLine()
    {
        if (_syntaxError is null) return;
        NavigateToSourceLine(_syntaxError.Line, "Syntax Error");
    }

    public BpmnProcessIndexEntry? ResolveCalledBpmnProcess(string calledElement)
    {
        var trimmed = (calledElement ?? string.Empty).Trim();
        if (trimmed.Length == 0) return null;

        var activeCanonical = _currentFilePath is not null ? WorkspaceScanner.CanonicalPath(_currentFilePath) : null;
        var preferredDir = _currentFilePath is not null ? Path.GetDirectoryName(_currentFilePath) : null;

        // 1. Check unsaved BPMN buffers
        var bufferMatches = new List<BpmnProcessIndexEntry>();
        foreach (var kvp in _unsavedBuffers)
        {
            if (kvp.Key == activeCanonical) continue;
            var buf = kvp.Value;
            if (BpmnSupport.DetectMode(buf.FilePath, buf.Content) != DiagramDocumentMode.Bpmn) continue;
            foreach (var def in BpmnProcessIndexer.ExtractProcesses(buf.Content))
            {
                if (def.Id == trimmed)
                {
                    bufferMatches.Add(new BpmnProcessIndexEntry(def.Id, def.Name, buf.FilePath, kvp.Key));
                }
            }
        }
        if (bufferMatches.Count > 0)
        {
            return BpmnProcessIndexer.Resolve(
                trimmed,
                new Dictionary<string, IReadOnlyList<BpmnProcessIndexEntry>>(StringComparer.Ordinal) { [trimmed] = bufferMatches },
                preferredDir);
        }

        // 2. Check workspace index
        if (_workspaceScanResult?.BpmnProcessIndex is { } index
            && index.TryGetValue(trimmed, out var rawBucket)
            && rawBucket.Count > 0)
        {
            var liveBucket = rawBucket.Where(entry =>
            {
                if (entry.CanonicalPath == activeCanonical) return false;
                if (_unsavedBuffers.TryGetValue(entry.CanonicalPath, out var dirtyBuf))
                {
                    return BpmnProcessIndexer.ExtractProcesses(dirtyBuf.Content).Any(p => p.Id == trimmed);
                }
                return true;
            }).ToList();

            if (liveBucket.Count > 0)
            {
                return BpmnProcessIndexer.Resolve(
                    trimmed,
                    new Dictionary<string, IReadOnlyList<BpmnProcessIndexEntry>>(StringComparer.Ordinal) { [trimmed] = liveBucket },
                    preferredDir);
            }
        }

        // 3. Fallback when opened without workspace folder
        if (_workspaceScanResult is null && !string.IsNullOrEmpty(preferredDir))
        {
            var siblingIndex = BpmnProcessIndexer.IndexDirectory(preferredDir);
            var hit = BpmnProcessIndexer.Resolve(trimmed, siblingIndex, preferredDir);
            if (hit is not null && hit.CanonicalPath != activeCanonical)
            {
                return hit;
            }
        }

        return null;
    }

    public void OpenCalledBpmnProcess(string calledElement, string? sourceElementId = null, string? elementName = null)
    {
        if (_isBpmnSimulationActive) return;
        var trimmed = (calledElement ?? string.Empty).Trim();
        if (trimmed.Length == 0) return;

        if (_callActivityNavigationError is not null)
        {
            _callActivityNavigationError = null;
            OnPropertyChanged(nameof(CallActivityNavigationError));
        }

        if (BpmnProcessIndexer.ExtractProcesses(_sourceCode).Any(p => p.Id == trimmed))
        {
            if (!string.IsNullOrEmpty(sourceElementId) && ResolveBpmnElementLine(sourceElementId) is int line)
            {
                JumpToLineRequested?.Invoke(line);
            }
            ShowTransientStatus($"Process \u201C{trimmed}\u201D is defined in this file");
            return;
        }

        var target = ResolveCalledBpmnProcess(trimmed);
        if (target is null)
        {
            bool needsWorkspace = _workspaceFolderPath is null;
            var msg = needsWorkspace
                ? $"Process \u201C{trimmed}\u201D not found in this folder \u2014 open a workspace folder to resolve cross-file Call Activities."
                : $"Called process \u201C{trimmed}\u201D was not found in any .bpmn file in this workspace.";
            _callActivityNavigationError = new CallActivityNavigationError(trimmed, sourceElementId, msg, needsWorkspace);
            OnPropertyChanged(nameof(CallActivityNavigationError));
            ShowTransientStatus($"Missing target process \u201C{trimmed}\u201D", isWarning: true);
            return;
        }

        if (!File.Exists(target.FilePath))
        {
            _callActivityNavigationError = new CallActivityNavigationError(
                trimmed,
                sourceElementId,
                $"Target file \u201C{Path.GetFileName(target.FilePath)}\u201D for process \u201C{trimmed}\u201D no longer exists on disk.",
                false);
            OnPropertyChanged(nameof(CallActivityNavigationError));
            RefreshWorkspaceTree(silent: true);
            ShowTransientStatus($"Target file missing for \u201C{trimmed}\u201D", isWarning: true);
            return;
        }

        if (_currentFilePath is null && _isDirty && !ConfirmDiscardIfDirty()) return;

        if (_currentFilePath is not null)
        {
            _navigationBackStack.Add(MakeHistoryEntry(_currentFilePath, sourceElementId, trimmed));
            if (_navigationBackStack.Count > 40)
            {
                _navigationBackStack.RemoveRange(0, _navigationBackStack.Count - 40);
            }
        }
        _navigationForwardStack.Clear();
        NotifyNavigationChanged();

        OpenFile(target.FilePath, preserveNavigationHistory: true);
        ShowTransientStatus($"Opened \u201C{trimmed}\u201D \u2192 {Path.GetFileName(target.FilePath)}");
    }

    public void NavigateBack()
    {
        if (_navigationBackStack.Count == 0) return;
        var target = _navigationBackStack[^1];
        if (_currentFilePath is null && _isDirty && !ConfirmDiscardIfDirty()) return;
        if (!File.Exists(target.FilePath))
        {
            _navigationBackStack.RemoveAt(_navigationBackStack.Count - 1);
            NotifyNavigationChanged();
            ShowTransientStatus($"Previous file \u201C{target.FileName}\u201D no longer exists", isWarning: true);
            return;
        }

        if (_currentFilePath is not null)
        {
            _navigationForwardStack.Add(MakeHistoryEntry(_currentFilePath));
        }
        _navigationBackStack.RemoveAt(_navigationBackStack.Count - 1);
        NotifyNavigationChanged();

        OpenFile(target.FilePath, preserveNavigationHistory: true);
        ShowTransientStatus($"Returned to {target.FileName}");
    }

    public void NavigateForward()
    {
        if (_navigationForwardStack.Count == 0) return;
        var target = _navigationForwardStack[^1];
        if (_currentFilePath is null && _isDirty && !ConfirmDiscardIfDirty()) return;
        if (!File.Exists(target.FilePath))
        {
            _navigationForwardStack.RemoveAt(_navigationForwardStack.Count - 1);
            NotifyNavigationChanged();
            ShowTransientStatus($"Forward file \u201C{target.FileName}\u201D no longer exists", isWarning: true);
            return;
        }

        if (_currentFilePath is not null)
        {
            _navigationBackStack.Add(MakeHistoryEntry(_currentFilePath));
        }
        _navigationForwardStack.RemoveAt(_navigationForwardStack.Count - 1);
        NotifyNavigationChanged();

        OpenFile(target.FilePath, preserveNavigationHistory: true);
        ShowTransientStatus($"Opened {target.FileName}");
    }

    public void DismissCallActivityNavigationError()
    {
        if (_callActivityNavigationError is null) return;
        _callActivityNavigationError = null;
        OnPropertyChanged(nameof(CallActivityNavigationError));
    }

    private void ClearNavigationHistory()
    {
        bool hadHistory = _navigationBackStack.Count > 0 || _navigationForwardStack.Count > 0;
        bool hadError = _callActivityNavigationError is not null;
        _navigationBackStack.Clear();
        _navigationForwardStack.Clear();
        _callActivityNavigationError = null;
        if (hadHistory) NotifyNavigationChanged();
        if (hadError) OnPropertyChanged(nameof(CallActivityNavigationError));
    }

    private void NotifyNavigationChanged()
    {
        OnPropertyChanged(nameof(CanNavigateBack));
        OnPropertyChanged(nameof(CanNavigateForward));
        OnPropertyChanged(nameof(NavigationBackEntry));
        OnPropertyChanged(nameof(NavigationForwardEntry));
        OnPropertyChanged(nameof(NavigationBackTooltip));
    }

    private static NavigationHistoryEntry MakeHistoryEntry(string filePath, string? sourceElementId = null, string? calledElement = null)
    {
        var full = Path.GetFullPath(filePath);
        return new NavigationHistoryEntry(
            full,
            WorkspaceScanner.CanonicalPath(full),
            Path.GetFileNameWithoutExtension(full),
            Path.GetFileName(full),
            sourceElementId,
            calledElement);
    }

    public DiagramSourceLocation? ResolveDiagramHit(DiagramHitContext hit) =>
        DiagramSourceNavigator.Resolve(hit, _sourceCode, _lastValidSourceLineOffset);

    public int? ResolveBpmnElementLine(string elementId) =>
        BpmnSourceNavigator.ResolveLine(elementId, _sourceCode);

    public void NavigateToSourceLine(int line, string label)
    {
        if (!_isTextVisible)
        {
            _isTextVisible = true;
            OnPropertyChanged(nameof(IsTextVisible));
            if (_documentMode == DiagramDocumentMode.Bpmn) _bpmnSessionTextVisible = true;
            else _plantUmlSessionTextVisible = true;
        }
        JumpToLineRequested?.Invoke(line);
        ShowTransientStatus($"Line {line}: {label}");
    }

    public void ReloadDiagramPreview()
    {
        _previewReloadNonce = Guid.NewGuid();
        OnPropertyChanged(nameof(PreviewReloadNonce));
        if (_documentMode == DiagramDocumentMode.Bpmn)
        {
            if (BpmnXmlValidator.Validate(_sourceCode) is { } err)
            {
                _syntaxError = err;
                OnPropertyChanged(nameof(SyntaxError));
            }
            else
            {
                _syntaxError = null;
                _isRendering = true;
                _bpmnCanvasXml = _sourceCode;
                _bpmnImportRevision++;
                OnPropertyChanged(nameof(SyntaxError));
                OnPropertyChanged(nameof(IsRendering));
                OnPropertyChanged(nameof(BpmnCanvasXml));
                OnPropertyChanged(nameof(BpmnImportRevision));
            }
        }
        else if (_documentMode == DiagramDocumentMode.SqlDdl)
        {
            if (SqlDdlValidator.Validate(_sourceCode) is { } err)
            {
                _syntaxError = err;
                OnPropertyChanged(nameof(SyntaxError));
            }
            else
            {
                _syntaxError = null;
                _isRendering = true;
                _sqlDdlCanvasSource = _sourceCode;
                _sqlDdlImportRevision++;
                OnPropertyChanged(nameof(SyntaxError));
                OnPropertyChanged(nameof(IsRendering));
                OnPropertyChanged(nameof(SqlDdlCanvasSource));
                OnPropertyChanged(nameof(SqlDdlImportRevision));
            }
        }
        else if (_documentMode == DiagramDocumentMode.Whiteboard)
        {
            if (WhiteboardXmlValidator.Validate(_sourceCode) is { } err)
            {
                _syntaxError = err;
                OnPropertyChanged(nameof(SyntaxError));
            }
            else
            {
                _syntaxError = null;
                _isRendering = true;
                _whiteboardCanvasXml = _sourceCode;
                _whiteboardImportRevision++;
                OnPropertyChanged(nameof(SyntaxError));
                OnPropertyChanged(nameof(IsRendering));
                OnPropertyChanged(nameof(WhiteboardCanvasXml));
                OnPropertyChanged(nameof(WhiteboardImportRevision));
            }
        }
        else
        {
            ScheduleRender(0);
        }
        ShowTransientStatus("Diagram reloaded");
    }

    public void OpenQuickOpen() => OpenQuickOpenRequested?.Invoke();
    public void OpenTemplateManager(string? initialId = null) => OpenTemplateManagerRequested?.Invoke(initialId);

    public void CreateNewTemplateInManager(bool fromCurrentEditor)
    {
        var kind = fromCurrentEditor
            ? (_documentMode switch
            {
                DiagramDocumentMode.Bpmn => DiagramKind.Bpmn,
                DiagramDocumentMode.Whiteboard => DiagramKind.Whiteboard,
                DiagramDocumentMode.SqlDdl => _sqlDdlSyntax == SqlSchemaSyntax.Dbml ? DiagramKind.Dbml : DiagramKind.SqlDdl,
                DiagramDocumentMode.Markdown => DiagramKind.Markdown,
                _ => DiagramKind.Custom
            })
            : (_documentMode switch
            {
                DiagramDocumentMode.Bpmn => DiagramKind.Bpmn,
                DiagramDocumentMode.Whiteboard => DiagramKind.Whiteboard,
                _ => DiagramKind.Custom
            });
        var code = fromCurrentEditor
            ? _sourceCode
            : (_documentMode switch
            {
                DiagramDocumentMode.Bpmn => TemplateStore.BlankBpmnTemplateCode,
                DiagramDocumentMode.Whiteboard => WhiteboardSupport.BlankWhiteboardXml,
                DiagramDocumentMode.SqlDdl => _sqlDdlSyntax == SqlSchemaSyntax.Dbml ? SqlDdlSupport.BlankDbml : SqlDdlSupport.BlankSqlDdl,
                DiagramDocumentMode.Markdown => TemplateStore.BlankMarkdownTemplateCode,
                _ => TemplateStore.BlankTemplateCode
            });
        var created = _templateStore.CreateCustomTemplate(fromCurrentEditor ? $"{DocumentBaseName} Template" : "Custom Template", kind, code);
        ReloadTemplates();
        OpenTemplateManager(created.Id);
    }

    public void OpenInExplorer(string path)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            var arg = File.Exists(path) ? $"/select,\"{path}\"" : $"\"{path}\"";
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", arg) { UseShellExecute = true });
        }
        catch { }
    }

    public void ShowTransientStatus(string msg, bool isWarning = false)
    {
        _statusIsWarning = isWarning;
        _statusMessage = msg;
        OnPropertyChanged(nameof(StatusIsWarning));
        OnPropertyChanged(nameof(StatusMessage));
        _statusClearCts?.Cancel();
        _statusClearCts = new CancellationTokenSource();
        var token = _statusClearCts.Token;
        int delayMs = isWarning ? 6000 : 4000;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delayMs, token);
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (!token.IsCancellationRequested)
                    {
                        _statusMessage = null;
                        _statusIsWarning = false;
                        OnPropertyChanged(nameof(StatusMessage));
                        OnPropertyChanged(nameof(StatusIsWarning));
                    }
                });
            }
            catch { }
        }, token);
    }

    private void OnExternalRecentWorkspacesUpdated(string settingsPath, IReadOnlyList<RecentWorkspaceEntry> updated)
    {
        if (!string.Equals(settingsPath, _settingsPath, StringComparison.OrdinalIgnoreCase)) return;
        _recentWorkspaces = [.. updated];
        OnPropertyChanged(nameof(RecentWorkspaces));
    }

    public void ClearRecentWorkspaces()
    {
        _recentWorkspaces = [];
        OnPropertyChanged(nameof(RecentWorkspaces));
        SaveSettings();
        RecentWorkspacesUpdated?.Invoke(_settingsPath, _recentWorkspaces);
    }

    public void RemoveRecentWorkspace(string path)
    {
        _recentWorkspaces = RecentWorkspacesHelper.Remove(_recentWorkspaces, path);
        OnPropertyChanged(nameof(RecentWorkspaces));
        SaveSettings();
        RecentWorkspacesUpdated?.Invoke(_settingsPath, _recentWorkspaces);
    }

    public void RequestNewWindow() => OpenNewWindowRequested?.Invoke();
    public void RequestOpenFolderInNewWindow(string? folderPath = null) => OpenFolderInNewWindowRequested?.Invoke(folderPath);
    public void RequestOpenManual(string? chapterId = null) => OpenManualRequested?.Invoke(chapterId);
    public void RequestOpenShortcuts() => OpenShortcutsRequested?.Invoke();

    public async ValueTask DisposeAsync()
    {
        RecentWorkspacesUpdated -= OnExternalRecentWorkspacesUpdated;
        _compareCts?.Cancel();
        _gitRefreshCts?.Cancel();
        _gitFileHistoryCts?.Cancel();
        _renderCts?.Cancel();
        _bpmnImportCts?.Cancel();
        _whiteboardImportCts?.Cancel();
        _sqlDdlImportCts?.Cancel();
        _webPreviewCts?.Cancel();
        _workspaceSearchCts?.Cancel();
        _markdownEmbedCts?.Cancel();
        _statusClearCts?.Cancel();
        _watchRefreshCts?.Cancel();
        StopWatchingFolder();
        if (_ownsRenderService)
        {
            await _renderService.DisposeAsync();
        }
    }

    // MARK: - Private Sync & Rendering

    private string? EffectiveRenderDocumentPath =>
        _currentFilePath ?? (_workspaceFolderPath is not null ? Path.Combine(_workspaceFolderPath, "Untitled.puml") : null);

    private void SyncActiveBufferDirtyState()
    {
        bool nowDirty = !string.Equals(_sourceCode, _currentSavedBaseline, StringComparison.Ordinal);
        _isDirty = nowDirty;

        if (_currentFilePath is not null)
        {
            var canonical = WorkspaceScanner.CanonicalPath(_currentFilePath);
            if (nowDirty)
            {
                _unsavedBuffers[canonical] = new UnsavedFileBuffer
                {
                    CanonicalPath = canonical,
                    FilePath = _currentFilePath,
                    Content = _sourceCode,
                    SavedBaseline = _currentSavedBaseline
                };
            }
            else
            {
                _unsavedBuffers.Remove(canonical);
            }
        }

        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(HasAnyUnsavedChanges));
        OnPropertyChanged(nameof(UnsavedBufferCount));
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(GitWorkingChangesCount));
        OpenEditorsChanged?.Invoke();
        GitStateChanged?.Invoke();
        RebuildVisibleTree();
    }

    private void SaveSessionVisibilityForMode(DiagramDocumentMode mode)
    {
        switch (mode)
        {
            case DiagramDocumentMode.PlantUML:
                _plantUmlSessionTextVisible = _isTextVisible;
                _plantUmlSessionInspectorVisible = _isInspectorVisible;
                break;
            case DiagramDocumentMode.Bpmn:
                _bpmnSessionTextVisible = _isTextVisible;
                _bpmnSessionInspectorVisible = _isInspectorVisible;
                break;
            case DiagramDocumentMode.Mermaid:
                _mermaidSessionTextVisible = _isTextVisible;
                _mermaidSessionInspectorVisible = _isInspectorVisible;
                break;
            case DiagramDocumentMode.Whiteboard:
                _whiteboardSessionTextVisible = _isTextVisible;
                _whiteboardSessionInspectorVisible = _isInspectorVisible;
                break;
            case DiagramDocumentMode.SqlDdl:
                _sqlDdlSessionTextVisible = _isTextVisible;
                _sqlDdlSessionInspectorVisible = _isInspectorVisible;
                break;
            case DiagramDocumentMode.Markdown:
                _markdownSessionTextVisible = _isTextVisible;
                _markdownSessionInspectorVisible = _isInspectorVisible;
                break;
            case DiagramDocumentMode.Swagger:
                _swaggerSessionTextVisible = _isTextVisible;
                _swaggerSessionInspectorVisible = _isInspectorVisible;
                break;
            case DiagramDocumentMode.JsonData:
                _jsonDataSessionTextVisible = _isTextVisible;
                _jsonDataSessionInspectorVisible = _isInspectorVisible;
                break;
        }
    }

    private void ApplyPaneVisibility(DiagramDocumentMode previousMode, DiagramDocumentMode nextMode)
    {
        if (_hasActiveDocument)
        {
            SaveSessionVisibilityForMode(previousMode);
        }

        if (_hasActiveDocument && previousMode == nextMode) return;

        if (_hasActiveDocument && previousMode.IsDiagramFormat() != nextMode.IsDiagramFormat())
        {
            if (previousMode.IsDiagramFormat())
            {
                _diagramZoomPercent = _zoomPercent;
                ZoomPercent = _webDocZoomPercent;
            }
            else
            {
                _webDocZoomPercent = _zoomPercent;
                ZoomPercent = _diagramZoomPercent;
            }
        }

        switch (nextMode)
        {
            case DiagramDocumentMode.Bpmn:
                _isTextVisible = _bpmnSessionTextVisible;
                _isInspectorVisible = _bpmnSessionInspectorVisible;
                break;
            case DiagramDocumentMode.Mermaid:
                _isTextVisible = _mermaidSessionTextVisible;
                _isInspectorVisible = _mermaidSessionInspectorVisible;
                break;
            case DiagramDocumentMode.Whiteboard:
                _isTextVisible = _whiteboardSessionTextVisible;
                _isInspectorVisible = _whiteboardSessionInspectorVisible;
                break;
            case DiagramDocumentMode.SqlDdl:
                _isTextVisible = _sqlDdlSessionTextVisible;
                _isInspectorVisible = _sqlDdlSessionInspectorVisible;
                break;
            case DiagramDocumentMode.Markdown:
                _isTextVisible = _markdownSessionTextVisible;
                _isInspectorVisible = _markdownSessionInspectorVisible;
                break;
            case DiagramDocumentMode.Swagger:
                _isTextVisible = _swaggerSessionTextVisible;
                _isInspectorVisible = _swaggerSessionInspectorVisible;
                break;
            case DiagramDocumentMode.JsonData:
                _isTextVisible = _jsonDataSessionTextVisible;
                _isInspectorVisible = _jsonDataSessionInspectorVisible;
                break;
            default:
                _isTextVisible = _plantUmlSessionTextVisible;
                _isInspectorVisible = _plantUmlSessionInspectorVisible;
                break;
        }

        if (!_isTextVisible && !_isDiagramVisible && !_isInspectorVisible) _isDiagramVisible = true;

        OnPropertyChanged(nameof(IsTextVisible));
        OnPropertyChanged(nameof(IsDiagramVisible));
        OnPropertyChanged(nameof(IsInspectorVisible));
    }

    private void LoadFreshContent(string code, string? filePath, string? savedBaseline, bool dirty, bool asPreview = false, DiagramDocumentMode? preferredMode = null)
    {
        if (_isCompareModeActive)
        {
            ExitCompareMode();
        }
        _isSyncingFromInspector = true;
        _isSyncingFromBpmnCanvas = true;
        _isSyncingFromWhiteboardCanvas = true;
        _renderCts?.Cancel();
        _bpmnImportCts?.Cancel();
        _whiteboardImportCts?.Cancel();
        _sqlDdlImportCts?.Cancel();
        _webPreviewCts?.Cancel();

        if (filePath is null) _untitledSessionId = Guid.NewGuid();

        var previousMode = _documentMode;
        var detectedMode = (filePath is null ? preferredMode : null) ?? BpmnSupport.DetectMode(filePath, code);
        ApplyPaneVisibility(previousMode, detectedMode);

        _hasActiveDocument = true;
        _documentMode = detectedMode;
        _isBpmnSimulationActive = false;
        _sourceCode = code;
        _currentFilePath = filePath;
        if (filePath is not null)
        {
            RegisterOpenEditor(filePath, asPreview: asPreview && !dirty);
        }
        _currentSavedBaseline = savedBaseline;
        _isDirty = dirty;
        _syntaxError = null;
        _rawErrorSvg = null;
        _showRawErrorDiagram = false;
        _engineErrorMessage = null;
        _swaggerEndpointCount = 0;
        _swaggerSpecTitle = null;
        _markdownWordCount = 0;

        OnPropertyChanged(nameof(HasActiveDocument));
        OnPropertyChanged(nameof(DocumentMode));
        OnPropertyChanged(nameof(IsBpmnSimulationActive));
        OnPropertyChanged(nameof(SourceCode));
        OnPropertyChanged(nameof(CurrentFilePath));
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(HasAnyUnsavedChanges));
        OnPropertyChanged(nameof(SyntaxError));
        OnPropertyChanged(nameof(RawErrorSvg));
        OnPropertyChanged(nameof(ShowRawErrorDiagram));
        OnPropertyChanged(nameof(EngineErrorMessage));
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(TelemetryBufferPath));
        OnPropertyChanged(nameof(LineCount));
        OnPropertyChanged(nameof(ActiveDocumentIdentity));
        OnPropertyChanged(nameof(SwaggerEndpointCount));
        OnPropertyChanged(nameof(SwaggerSpecTitle));
        OnPropertyChanged(nameof(MarkdownWordCount));
        OnPropertyChanged(nameof(CanCompareActiveWithGitHead));
        OpenEditorsChanged?.Invoke();
        RebuildBreadcrumbs();
        RefreshActiveFileGitHistory();

        if (detectedMode == DiagramDocumentMode.PlantUML)
        {
            _bpmnElementCount = 0;
            _whiteboardElementCount = 0;
            _params = DiagramParamsSyncEngine.Parse(code);
            OnPropertyChanged(nameof(BpmnElementCount));
            OnPropertyChanged(nameof(WhiteboardElementCount));
            OnPropertyChanged(nameof(Params));
            _isSyncingFromInspector = false;
            _isSyncingFromBpmnCanvas = false;
            _isSyncingFromWhiteboardCanvas = false;
            ScheduleRender(10);
        }
        else if (detectedMode == DiagramDocumentMode.Bpmn)
        {
            _whiteboardElementCount = 0;
            _params = new DiagramParameters();
            OnPropertyChanged(nameof(WhiteboardElementCount));
            OnPropertyChanged(nameof(Params));
            _isSyncingFromInspector = false;
            _isSyncingFromBpmnCanvas = false;
            _isSyncingFromWhiteboardCanvas = false;
            if (BpmnXmlValidator.Validate(code) is { } err)
            {
                _isRendering = false;
                _syntaxError = err;
                OnPropertyChanged(nameof(IsRendering));
                OnPropertyChanged(nameof(SyntaxError));
            }
            else
            {
                _isRendering = true;
                _bpmnCanvasXml = code;
                _bpmnImportRevision++;
                OnPropertyChanged(nameof(IsRendering));
                OnPropertyChanged(nameof(BpmnCanvasXml));
                OnPropertyChanged(nameof(BpmnImportRevision));
            }
        }
        else if (detectedMode == DiagramDocumentMode.Mermaid)
        {
            _bpmnElementCount = 0;
            _whiteboardElementCount = 0;
            _params = new DiagramParameters();
            OnPropertyChanged(nameof(BpmnElementCount));
            OnPropertyChanged(nameof(WhiteboardElementCount));
            OnPropertyChanged(nameof(Params));
            _isSyncingFromInspector = false;
            _isSyncingFromBpmnCanvas = false;
            _isSyncingFromWhiteboardCanvas = false;
            _isSyncingFromSqlDdlCanvas = false;
            ScheduleMermaidPreviewRefresh(0);
        }
        else if (detectedMode == DiagramDocumentMode.Whiteboard)
        {
            _bpmnElementCount = 0;
            _params = new DiagramParameters();
            OnPropertyChanged(nameof(BpmnElementCount));
            OnPropertyChanged(nameof(Params));
            _isSyncingFromInspector = false;
            _isSyncingFromBpmnCanvas = false;
            _isSyncingFromWhiteboardCanvas = false;
            if (WhiteboardXmlValidator.Validate(code) is { } err)
            {
                _isRendering = false;
                _syntaxError = err;
                OnPropertyChanged(nameof(IsRendering));
                OnPropertyChanged(nameof(SyntaxError));
            }
            else
            {
                _isRendering = true;
                _whiteboardCanvasXml = code;
                _whiteboardImportRevision++;
                OnPropertyChanged(nameof(IsRendering));
                OnPropertyChanged(nameof(WhiteboardCanvasXml));
                OnPropertyChanged(nameof(WhiteboardImportRevision));
            }
        }
        else if (detectedMode == DiagramDocumentMode.SqlDdl)
        {
            _bpmnElementCount = 0;
            _whiteboardElementCount = 0;
            _diagramPixelWidth = 0;
            _diagramPixelHeight = 0;
            _lastValidSvg = string.Empty;
            _params = new DiagramParameters();
            var summary = SqlDdlValidator.QuickSummary(code, filePath);
            _sqlDdlSyntax = summary.Syntax;
            _sqlDdlDialect = SqlDdlSupport.DetectDialect(code);
            _sqlDdlTableCount = summary.TableCount;
            _sqlDdlRelationCount = summary.RelationCount;
            _sqlWorkbenchMode = SqlDdlSupport.DetectRecommendedWorkbenchMode(filePath, code, _sqlDdlSyntax);
            OnPropertyChanged(nameof(BpmnElementCount));
            OnPropertyChanged(nameof(WhiteboardElementCount));
            OnPropertyChanged(nameof(DiagramPixelWidth));
            OnPropertyChanged(nameof(DiagramPixelHeight));
            OnPropertyChanged(nameof(DisplayedSvg));
            OnPropertyChanged(nameof(Params));
            OnPropertyChanged(nameof(SqlDdlSyntax));
            OnPropertyChanged(nameof(SqlDdlDialect));
            OnPropertyChanged(nameof(SqlDdlTableCount));
            OnPropertyChanged(nameof(SqlDdlRelationCount));
            OnPropertyChanged(nameof(SqlWorkbenchMode));
            _isSyncingFromInspector = false;
            _isSyncingFromBpmnCanvas = false;
            _isSyncingFromWhiteboardCanvas = false;
            _isSyncingFromSqlDdlCanvas = false;
            if (SqlDdlValidator.Validate(code) is { } sqlErr)
            {
                _isRendering = false;
                _syntaxError = sqlErr;
                OnPropertyChanged(nameof(IsRendering));
                OnPropertyChanged(nameof(SyntaxError));
            }
            else
            {
                _isRendering = true;
                _sqlDdlCanvasSource = code;
                _sqlDdlImportRevision++;
                OnPropertyChanged(nameof(IsRendering));
                OnPropertyChanged(nameof(SqlDdlCanvasSource));
                OnPropertyChanged(nameof(SqlDdlImportRevision));
            }
        }
        else
        {
            _bpmnElementCount = 0;
            _whiteboardElementCount = 0;
            _diagramPixelWidth = 0;
            _diagramPixelHeight = 0;
            _lastValidSvg = string.Empty;
            _params = new DiagramParameters();
            OnPropertyChanged(nameof(BpmnElementCount));
            OnPropertyChanged(nameof(WhiteboardElementCount));
            OnPropertyChanged(nameof(DiagramPixelWidth));
            OnPropertyChanged(nameof(DiagramPixelHeight));
            OnPropertyChanged(nameof(DisplayedSvg));
            OnPropertyChanged(nameof(Params));
            _isSyncingFromInspector = false;
            _isSyncingFromBpmnCanvas = false;
            _isSyncingFromWhiteboardCanvas = false;
            if (detectedMode == DiagramDocumentMode.Swagger && SwaggerValidator.Validate(code) is { } swaggerErr)
            {
                _isRendering = false;
                _syntaxError = swaggerErr;
                OnPropertyChanged(nameof(IsRendering));
                OnPropertyChanged(nameof(SyntaxError));
            }
            else if (detectedMode == DiagramDocumentMode.JsonData)
            {
                _jsonDataFlavor = JsonDataSupport.DetectFlavor(filePath, code);
                _jsonDataNodeCount = 0;
                OnPropertyChanged(nameof(JsonDataFlavor));
                OnPropertyChanged(nameof(JsonDataNodeCount));
                if (JsonDataValidator.Validate(code, filePath, _jsonDataFlavor) is { } jsonErr)
                {
                    _isRendering = false;
                    _syntaxError = jsonErr;
                    OnPropertyChanged(nameof(IsRendering));
                    OnPropertyChanged(nameof(SyntaxError));
                }
                else
                {
                    _isRendering = true;
                    _webPreviewRevision++;
                    OnPropertyChanged(nameof(IsRendering));
                    OnPropertyChanged(nameof(WebPreviewRevision));
                }
            }
            else
            {
                _webPreviewRevision++;
                OnPropertyChanged(nameof(WebPreviewRevision));
                if (detectedMode == DiagramDocumentMode.Markdown)
                {
                    ScheduleMarkdownEmbeddedPlantUmlRender(code, filePath);
                }
            }
        }
    }

    private void ScheduleRender(int debounceMs)
    {
        if (_documentMode != DiagramDocumentMode.PlantUML) return;
        _renderCts?.Cancel();
        _renderCts = new CancellationTokenSource();
        var token = _renderCts.Token;
        var sourceSnapshot = _sourceCode;
        var docPathSnapshot = EffectiveRenderDocumentPath;

        _ = Task.Run(async () =>
        {
            try
            {
                if (debounceMs > 0) await Task.Delay(debounceMs, token);
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (!token.IsCancellationRequested)
                    {
                        _isRendering = true;
                        _engineErrorMessage = null;
                        OnPropertyChanged(nameof(IsRendering));
                        OnPropertyChanged(nameof(EngineErrorMessage));
                    }
                });

                var result = await _renderService.RenderSvgAsync(sourceSnapshot, docPathSnapshot, token);
                if (token.IsCancellationRequested) return;

                Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (token.IsCancellationRequested) return;
                    _isRendering = false;
                    _renderDurationMs = result.RenderDurationMs;
                    if (result.SyntaxError is { } err)
                    {
                        _syntaxError = err;
                        _rawErrorSvg = result.SvgString;
                    }
                    else
                    {
                        _syntaxError = null;
                        _rawErrorSvg = null;
                        _showRawErrorDiagram = false;
                        _lastValidSvg = result.SvgString;
                        _lastValidSourceLineOffset = result.SourceLineOffset;
                        _diagramPixelWidth = result.DiagramWidth;
                        _diagramPixelHeight = result.DiagramHeight;
                    }
                    OnPropertyChanged(nameof(IsRendering));
                    OnPropertyChanged(nameof(RenderDurationMs));
                    OnPropertyChanged(nameof(SyntaxError));
                    OnPropertyChanged(nameof(RawErrorSvg));
                    OnPropertyChanged(nameof(ShowRawErrorDiagram));
                    OnPropertyChanged(nameof(DisplayedSvg));
                    OnPropertyChanged(nameof(DiagramPixelWidth));
                    OnPropertyChanged(nameof(DiagramPixelHeight));
                });
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (token.IsCancellationRequested) return;
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    _isRendering = false;
                    _engineErrorMessage = ex.Message;
                    OnPropertyChanged(nameof(IsRendering));
                    OnPropertyChanged(nameof(EngineErrorMessage));
                });
            }
        }, token);
    }

    private void ScheduleBpmnImportFromEditor(int debounceMs)
    {
        if (_documentMode != DiagramDocumentMode.Bpmn) return;
        _bpmnImportCts?.Cancel();
        _bpmnImportCts = new CancellationTokenSource();
        var token = _bpmnImportCts.Token;
        var xmlSnapshot = _sourceCode;

        _ = Task.Run(async () =>
        {
            try
            {
                if (debounceMs > 0) await Task.Delay(debounceMs, token);
                if (token.IsCancellationRequested) return;
                var validationErr = BpmnXmlValidator.Validate(xmlSnapshot);
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (token.IsCancellationRequested) return;
                    if (validationErr is not null)
                    {
                        _isRendering = false;
                        _syntaxError = validationErr;
                        OnPropertyChanged(nameof(IsRendering));
                        OnPropertyChanged(nameof(SyntaxError));
                    }
                    else
                    {
                        _syntaxError = null;
                        _isRendering = true;
                        _bpmnCanvasXml = xmlSnapshot;
                        _bpmnImportRevision++;
                        OnPropertyChanged(nameof(SyntaxError));
                        OnPropertyChanged(nameof(IsRendering));
                        OnPropertyChanged(nameof(BpmnCanvasXml));
                        OnPropertyChanged(nameof(BpmnImportRevision));
                    }
                });
            }
            catch (OperationCanceledException) { }
        }, token);
    }

    private void ScheduleWhiteboardImportFromEditor(int debounceMs)
    {
        if (_documentMode != DiagramDocumentMode.Whiteboard) return;
        _whiteboardImportCts?.Cancel();
        _sqlDdlImportCts?.Cancel();
        _whiteboardImportCts = new CancellationTokenSource();
        var token = _whiteboardImportCts.Token;
        var xmlSnapshot = _sourceCode;

        _ = Task.Run(async () =>
        {
            try
            {
                if (debounceMs > 0) await Task.Delay(debounceMs, token);
                if (token.IsCancellationRequested) return;
                var validationErr = WhiteboardXmlValidator.Validate(xmlSnapshot);
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (token.IsCancellationRequested) return;
                    if (validationErr is not null)
                    {
                        _isRendering = false;
                        _syntaxError = validationErr;
                        OnPropertyChanged(nameof(IsRendering));
                        OnPropertyChanged(nameof(SyntaxError));
                    }
                    else
                    {
                        _syntaxError = null;
                        _isRendering = true;
                        _whiteboardCanvasXml = xmlSnapshot;
                        _whiteboardImportRevision++;
                        OnPropertyChanged(nameof(SyntaxError));
                        OnPropertyChanged(nameof(IsRendering));
                        OnPropertyChanged(nameof(WhiteboardCanvasXml));
                        OnPropertyChanged(nameof(WhiteboardImportRevision));
                    }
                });
            }
            catch (OperationCanceledException) { }
        }, token);
    }

    private void ScheduleSqlDdlImportFromEditor(int debounceMs)
    {
        if (_documentMode != DiagramDocumentMode.SqlDdl) return;
        _sqlDdlImportCts?.Cancel();
        _sqlDdlImportCts = new CancellationTokenSource();
        var token = _sqlDdlImportCts.Token;
        var srcSnapshot = _sourceCode;
        var pathSnapshot = _currentFilePath;

        _ = Task.Run(async () =>
        {
            try
            {
                if (debounceMs > 0) await Task.Delay(debounceMs, token);
                if (token.IsCancellationRequested) return;
                var validationErr = SqlDdlValidator.Validate(srcSnapshot);
                var summary = SqlDdlValidator.QuickSummary(srcSnapshot, pathSnapshot);
                var dialect = SqlDdlSupport.DetectDialect(srcSnapshot);
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (token.IsCancellationRequested) return;
                    _sqlDdlSyntax = summary.Syntax;
                    _sqlDdlDialect = dialect;
                    _sqlDdlTableCount = summary.TableCount;
                    _sqlDdlRelationCount = summary.RelationCount;
                    OnPropertyChanged(nameof(SqlDdlSyntax));
                    OnPropertyChanged(nameof(SqlDdlDialect));
                    OnPropertyChanged(nameof(SqlDdlTableCount));
                    OnPropertyChanged(nameof(SqlDdlRelationCount));

                    if (validationErr is not null)
                    {
                        _isRendering = false;
                        _syntaxError = validationErr;
                        OnPropertyChanged(nameof(IsRendering));
                        OnPropertyChanged(nameof(SyntaxError));
                    }
                    else
                    {
                        _syntaxError = null;
                        _isRendering = true;
                        _sqlDdlCanvasSource = srcSnapshot;
                        _sqlDdlImportRevision++;
                        OnPropertyChanged(nameof(SyntaxError));
                        OnPropertyChanged(nameof(IsRendering));
                        OnPropertyChanged(nameof(SqlDdlCanvasSource));
                        OnPropertyChanged(nameof(SqlDdlImportRevision));
                    }
                });
            }
            catch (OperationCanceledException) { }
        }, token);
    }

    private void RebuildVisibleTree()
    {
        VisibleWorkspaceEntries.Clear();
        if (_workspaceScanResult is null) return;
        var scope = _explorerScopeFilter;
        foreach (var entry in WorkspaceScanner.FlattenVisible(
            _workspaceScanResult.RootNode,
            _expandedFolderPaths,
            _sidebarSearchQuery,
            _explorerFileTypeFilter))
        {
            if (scope != WorkspaceScopeFilter.All && _workspaceFolderPath is not null)
            {
                if (entry.Node.IsDirectory)
                {
                    if (!ContainsMatchingScopeDescendant(entry.Node, scope)) continue;
                }
                else
                {
                    bool isSb = IsSandboxFile(entry.Node.FullPath);
                    if (scope == WorkspaceScopeFilter.Sandbox && !isSb) continue;
                    if (scope == WorkspaceScopeFilter.Canonical && isSb) continue;
                }
            }
            VisibleWorkspaceEntries.Add(entry);
        }
    }

    private void RebuildBreadcrumbs()
    {
        ActiveFileBreadcrumbs.Clear();
        if (_workspaceFolderPath is null)
        {
            var filePath = _currentFilePath ?? DefaultUntitledFilename;
            var name = _currentFilePath is not null ? Path.GetFileName(_currentFilePath) : DefaultUntitledFilename;
            ActiveFileBreadcrumbs.Add(new PathBreadcrumbSegment(ActiveDocumentIdentity, name, filePath, false, true));
            return;
        }

        var rootCanonical = WorkspaceScanner.CanonicalPath(_workspaceFolderPath);
        ActiveFileBreadcrumbs.Add(new PathBreadcrumbSegment(
            rootCanonical,
            Path.GetFileName(_workspaceFolderPath),
            _workspaceFolderPath,
            true,
            false));

        if (_currentFilePath is null)
        {
            ActiveFileBreadcrumbs.Add(new PathBreadcrumbSegment(
                ActiveDocumentIdentity,
                DefaultUntitledFilename,
                Path.Combine(_workspaceFolderPath, DefaultUntitledFilename),
                false,
                true));
            return;
        }

        var fileCanonical = WorkspaceScanner.CanonicalPath(_currentFilePath);
        var rootPrefix = rootCanonical.EndsWith(Path.DirectorySeparatorChar) ? rootCanonical : rootCanonical + Path.DirectorySeparatorChar;
        if (fileCanonical.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var rel = Path.GetRelativePath(_workspaceFolderPath, _currentFilePath);
            var parts = rel.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
            var rolling = _workspaceFolderPath;
            for (int i = 0; i < parts.Length; i++)
            {
                bool isLast = i == parts.Length - 1;
                rolling = Path.Combine(rolling, parts[i]);
                ActiveFileBreadcrumbs.Add(new PathBreadcrumbSegment(
                    WorkspaceScanner.CanonicalPath(rolling),
                    parts[i],
                    rolling,
                    !isLast,
                    isLast));
            }
        }
        else
        {
            ActiveFileBreadcrumbs.Add(new PathBreadcrumbSegment(
                fileCanonical,
                Path.GetFileName(_currentFilePath),
                _currentFilePath,
                false,
                true));
        }
    }

    private void EnsureParentsExpanded(string filePath)
    {
        if (_workspaceFolderPath is null) return;
        var rootCanonical = WorkspaceScanner.CanonicalPath(_workspaceFolderPath);
        var dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
        bool changed = false;
        while (!string.IsNullOrEmpty(dir))
        {
            var canonical = WorkspaceScanner.CanonicalPath(dir);
            if (canonical == rootCanonical) break;
            if (!canonical.StartsWith(rootCanonical, StringComparison.OrdinalIgnoreCase)) break;
            if (_expandedFolderPaths.Add(canonical)) changed = true;
            dir = Path.GetDirectoryName(dir);
        }
        if (changed) RebuildVisibleTree();
    }

    private static string SuggestAvailableFilename(string directory, string stem, string ext)
    {
        var first = $"{stem}.{ext}";
        if (!File.Exists(Path.Combine(directory, first))) return first;
        for (int i = 2; i < 1000; i++)
        {
            var candidate = $"{stem}-{i}.{ext}";
            if (!File.Exists(Path.Combine(directory, candidate))) return candidate;
        }
        return $"{stem}-{Guid.NewGuid():N}.{ext}";
    }

    private static bool ShouldIgnoreWatcherPath(string? fullPath)
    {
        if (string.IsNullOrEmpty(fullPath)) return true;
        var norm = fullPath.Replace('\\', '/');
        return norm.EndsWith("/.git", StringComparison.OrdinalIgnoreCase)
            || norm.Contains("/.git/", StringComparison.OrdinalIgnoreCase)
            || norm.EndsWith(".lock", StringComparison.OrdinalIgnoreCase);
    }

    private void StartWatchingFolder(string path)
    {
        StopWatchingFolder();
        try
        {
            _folderWatcher = new FileSystemWatcher(path)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite
            };
            FileSystemEventHandler onChanged = (_, e) =>
            {
                if (!ShouldIgnoreWatcherPath(e.FullPath)) ScheduleWatcherRefresh();
            };
            RenamedEventHandler onRenamed = (_, e) =>
            {
                if (!ShouldIgnoreWatcherPath(e.FullPath) && !ShouldIgnoreWatcherPath(e.OldFullPath)) ScheduleWatcherRefresh();
            };
            _folderWatcher.Created += onChanged;
            _folderWatcher.Deleted += onChanged;
            _folderWatcher.Renamed += onRenamed;
            _folderWatcher.EnableRaisingEvents = true;
        }
        catch
        {
            // Ignore watcher failures on restricted paths
        }
    }

    private void ScheduleWatcherRefresh()
    {
        _watchRefreshCts?.Cancel();
        _watchRefreshCts = new CancellationTokenSource();
        var token = _watchRefreshCts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(350, token);
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (!token.IsCancellationRequested) RefreshWorkspaceTree(silent: true);
                });
            }
            catch { }
        }, token);
    }

    private void StopWatchingFolder()
    {
        if (_folderWatcher is not null)
        {
            _folderWatcher.EnableRaisingEvents = false;
            _folderWatcher.Dispose();
            _folderWatcher = null;
        }
    }

    private void RestoreLayoutSettings(PersistedSettings settings)
    {
        if (Enum.TryParse<DiagramPlacement>(settings.DiagramPlacement, out var placement))
            _diagramPlacement = placement;
        if (settings.IsSidebarVisible is bool sb)
            _isSidebarVisible = sb;
        if (Enum.TryParse<SidebarTab>(settings.SidebarTab, out var sbTab))
            _sidebarTab = sbTab;
        if (settings.IsDiagramVisible is bool dv)
            _isDiagramVisible = dv;

        if (settings.PlantUmlTextVisible is bool pt) _plantUmlSessionTextVisible = pt;
        if (settings.PlantUmlInspectorVisible is bool pi) _plantUmlSessionInspectorVisible = pi;
        if (settings.BpmnTextVisible is bool bt) _bpmnSessionTextVisible = bt;
        if (settings.BpmnInspectorVisible is bool bi) _bpmnSessionInspectorVisible = bi;
        if (settings.WhiteboardTextVisible is bool wt) _whiteboardSessionTextVisible = wt;
        if (settings.WhiteboardInspectorVisible is bool wi) _whiteboardSessionInspectorVisible = wi;
        if (settings.SqlDdlTextVisible is bool sdt) _sqlDdlSessionTextVisible = sdt;
        if (settings.SqlDdlInspectorVisible is bool sdi) _sqlDdlSessionInspectorVisible = sdi;
        if (settings.JsonDataTextVisible is bool jdt) _jsonDataSessionTextVisible = jdt;
        if (settings.JsonDataInspectorVisible is bool jdi) _jsonDataSessionInspectorVisible = jdi;
        if (settings.MarkdownTextVisible is bool mt) _markdownSessionTextVisible = mt;
        if (settings.MarkdownInspectorVisible is bool mi) _markdownSessionInspectorVisible = mi;
        if (settings.SwaggerTextVisible is bool st) _swaggerSessionTextVisible = st;
        if (settings.SwaggerInspectorVisible is bool si) _swaggerSessionInspectorVisible = si;
        if (settings.SqlConsoleSplitRatio is double csr && double.IsFinite(csr))
            _sqlConsoleSplitRatio = Math.Clamp(csr, 0.2, 0.8);
        if (settings.PgDockerConfig is not null)
        {
            _pgDockerConfig = settings.PgDockerConfig.Clone();
            _pgSelectedDatabase = _pgDockerConfig.Database;
        }

        _isTextVisible = _plantUmlSessionTextVisible;
        _isInspectorVisible = _plantUmlSessionInspectorVisible;
        if (!_isTextVisible && !_isDiagramVisible && !_isInspectorVisible)
        {
            _isDiagramVisible = true;
        }

        if (settings.SidebarWidth is double sw && double.IsFinite(sw))
            _sidebarWidth = Math.Clamp(sw, 220, 500);
        if (settings.InspectorWidth is double iw && double.IsFinite(iw))
            _inspectorWidth = Math.Clamp(iw, 240, 520);
        if (settings.TextSplitRatio is double tr && double.IsFinite(tr))
            _textSplitRatio = Math.Clamp(tr, 0.15, 0.85);
        if (settings.VerticalSplitRatio is double vr && double.IsFinite(vr))
            _verticalSplitRatio = Math.Clamp(vr, 0.15, 0.85);

        if (settings.WindowWidth is double ww && double.IsFinite(ww) && ww >= 600)
            _windowWidth = ww;
        if (settings.WindowHeight is double wh && double.IsFinite(wh) && wh >= 400)
            _windowHeight = wh;
        if (settings.WindowLeft is double wl && double.IsFinite(wl))
            _windowLeft = wl;
        if (settings.WindowTop is double wtop && double.IsFinite(wtop))
            _windowTop = wtop;
        if (settings.IsWindowMaximized is bool max)
            _isWindowMaximized = max;

        if (Enum.TryParse<CanvasBackdrop>(settings.CanvasBackdrop, out var bd))
            _canvasBackdrop = bd;
        if (Enum.TryParse<ExplorerViewMode>(settings.ExplorerViewMode, out var evm))
            _explorerViewMode = evm;
        if (Enum.TryParse<WorkspaceFileTypeFilter>(settings.ExplorerFileTypeFilter, out var eftf))
            _explorerFileTypeFilter = eftf;
        if (settings.WhiteboardSnapToGrid is bool snap)
            _whiteboardSnapToGrid = snap;

        RebuildVisibleTree();
    }

    private PersistedSettings LoadSettings()
    {
        try
        {
            if (!File.Exists(_settingsPath)) return new PersistedSettings();
            var json = File.ReadAllText(_settingsPath);
            return JsonSerializer.Deserialize<PersistedSettings>(json, SettingsJsonOptions) ?? new PersistedSettings();
        }
        catch
        {
            return new PersistedSettings();
        }
    }

    private void SaveSettings()
    {
        try
        {
            if (_hasActiveDocument)
            {
                SaveSessionVisibilityForMode(_documentMode);
            }
            var dir = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var settings = new PersistedSettings
            {
                LastWorkspaceFolderPath = _workspaceFolderPath,
                LastExpandedFolderPaths = [.. _expandedFolderPaths],
                AppearanceTheme = _appearanceTheme.ToString(),
                WindowLeft = _windowLeft,
                WindowTop = _windowTop,
                WindowWidth = _windowWidth,
                WindowHeight = _windowHeight,
                IsWindowMaximized = _isWindowMaximized,
                DiagramPlacement = _diagramPlacement.ToString(),
                IsSidebarVisible = _isSidebarVisible,
                SidebarTab = _sidebarTab.ToString(),
                IsDiagramVisible = _isDiagramVisible,
                PlantUmlTextVisible = _plantUmlSessionTextVisible,
                PlantUmlInspectorVisible = _plantUmlSessionInspectorVisible,
                BpmnTextVisible = _bpmnSessionTextVisible,
                BpmnInspectorVisible = _bpmnSessionInspectorVisible,
                WhiteboardTextVisible = _whiteboardSessionTextVisible,
                WhiteboardInspectorVisible = _whiteboardSessionInspectorVisible,
                SqlDdlTextVisible = _sqlDdlSessionTextVisible,
                SqlDdlInspectorVisible = _sqlDdlSessionInspectorVisible,
                JsonDataTextVisible = _jsonDataSessionTextVisible,
                JsonDataInspectorVisible = _jsonDataSessionInspectorVisible,
                MarkdownTextVisible = _markdownSessionTextVisible,
                MarkdownInspectorVisible = _markdownSessionInspectorVisible,
                SwaggerTextVisible = _swaggerSessionTextVisible,
                SwaggerInspectorVisible = _swaggerSessionInspectorVisible,
                SqlConsoleSplitRatio = _sqlConsoleSplitRatio,
                PgDockerConfig = _pgDockerConfig,
                RecentWorkspaces = _recentWorkspaces,
                SidebarWidth = _sidebarWidth,
                InspectorWidth = _inspectorWidth,
                TextSplitRatio = _textSplitRatio,
                VerticalSplitRatio = _verticalSplitRatio,
                CanvasBackdrop = _canvasBackdrop.ToString(),
                ExplorerViewMode = _explorerViewMode.ToString(),
                ExplorerFileTypeFilter = _explorerFileTypeFilter.ToString(),
                WhiteboardSnapToGrid = _whiteboardSnapToGrid,
                CustomJavaPath = _customJavaPath,
                CustomGraphvizDotPath = _customGraphvizDotPath,
                CustomPlantUmlJarPath = _customPlantUmlJarPath
            };
            File.WriteAllText(_settingsPath, JsonSerializer.Serialize(settings, SettingsJsonOptions));
        }
        catch { }
    }
}
