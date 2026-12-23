using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Topograph.App.Theme;
using Topograph.App.ViewModels;
using Topograph.App.Windows;
using Topograph.Core;

namespace Topograph.App;

public partial class MainWindow : Window
{
    private readonly StudioViewModel _vm;
    private readonly string? _initialLaunchPath;
    private bool _hasRestoredWindowBounds;
    private bool _hasInitializedSplitWidths;
    private bool _isSyncingUi;
    private bool _isDisposing;
    private bool _hasDisposed;
    private ManualWindow? _manualWindow;

    internal StudioViewModel ViewModel => _vm;
    internal bool SuppressDirtyClosePrompt { get; set; }
    internal bool SuppressModalDialogs { get; set; }
    internal Controls.DiagramPreviewControl PlantUmlPreviewControl => PlantUmlPreview;
    internal Controls.BpmnPreviewControl BpmnPreviewControl => BpmnPreview;
    internal Controls.MermaidPreviewControl MermaidPreviewControl => MermaidPreview;
    internal Controls.WhiteboardPreviewControl WhiteboardPreviewControl => WhiteboardPreview;
    internal Controls.SqlDdlPreviewControl SqlDdlPreviewControl => SqlDdlPreview;
    internal Controls.MarkdownPreviewControl MarkdownPreviewControl => MarkdownPreview;
    internal Controls.SwaggerPreviewControl SwaggerPreviewControl => SwaggerPreview;
    internal Controls.JsonDataPreviewControl JsonDataPreviewControl => JsonDataPreview;
    internal Controls.DatabaseNavigatorSidebarControl DatabaseNavigatorControl => DatabaseNavigator;
    internal Controls.WorkspaceSearchSidebarControl WorkspaceSearchSidebarControl => WorkspaceSearchSidebar;
    internal Controls.CodeEditorControl CodeEditorControlPanel => CodeEditor;
    internal Controls.PgWorkbenchResultsControl PgResultsControlPanel => PgResultsControl;
    internal Controls.ComparePreviewControl ComparePreviewControl => ComparePreview;
    internal Controls.StructuredCompareControl StructuredCompareControlPanel => StructuredCompare;
    internal Controls.InspectorPanelControl InspectorPanel => InspectorControl;
    internal Controls.CodeEditorControl CodeEditorPanel => CodeEditor;
    internal Controls.WelcomeStartControl WelcomeStartControl => WelcomeStart;

    public MainWindow(string? initialLaunchPath = null, StudioViewModel? viewModelOverride = null)
    {
        _initialLaunchPath = initialLaunchPath;
        _isSyncingUi = true;
        InitializeComponent();
        _isSyncingUi = false;
        _vm = viewModelOverride ?? new StudioViewModel();

        RestoreSavedWindowBounds();
        WireViewModel();
        WireControls();
        RegisterShortcuts();

        Loaded += OnLoaded;
        Closing += OnClosing;
        Closed += OnClosed;
        Drop += OnFileDrop;
        SystemEvents.UserPreferenceChanged += OnSystemUserPreferenceChanged;
    }

    private void OnSystemUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.VisualStyle or UserPreferenceCategory.Color)
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_vm.AppearanceTheme == StudioAppearanceTheme.System)
                {
                    ApplyTheme(_vm.AppearanceTheme);
                    CodeEditor.RefreshTheme();
                }
            });
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnSystemUserPreferenceChanged;
    }

    private void RestoreSavedWindowBounds()
    {
        Width = _vm.WindowWidth;
        Height = _vm.WindowHeight;
        if (_vm.WindowLeft is double left && _vm.WindowTop is double top)
        {
            var virtLeft = SystemParameters.VirtualScreenLeft;
            var virtTop = SystemParameters.VirtualScreenTop;
            var virtRight = virtLeft + SystemParameters.VirtualScreenWidth;
            var virtBottom = virtTop + SystemParameters.VirtualScreenHeight;
            if (left + Width >= virtLeft + 80 && left <= virtRight - 80
                && top + Height >= virtTop + 80 && top <= virtBottom - 80)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = left;
                Top = top;
            }
        }
        if (_vm.IsWindowMaximized)
        {
            WindowState = WindowState.Maximized;
        }
        _hasRestoredWindowBounds = true;
    }

    private void PersistCurrentWindowBounds()
    {
        if (!_hasRestoredWindowBounds) return;
        bool isMax = WindowState == WindowState.Maximized;
        var rect = (WindowState == WindowState.Normal || RestoreBounds.IsEmpty)
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;
        _vm.UpdateWindowBounds(rect.Left, rect.Top, rect.Width, rect.Height, isMax);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyTheme(_vm.AppearanceTheme);
        if (!string.IsNullOrEmpty(_initialLaunchPath))
        {
            if (Directory.Exists(_initialLaunchPath))
                _vm.OpenFolder(_initialLaunchPath);
            else if (File.Exists(_initialLaunchPath))
                _vm.OpenFile(_initialLaunchPath);
        }
        SyncAllUI();
    }

    private void RunOnUi(Action action)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
        if (Dispatcher.CheckAccess())
            action();
        else
            Dispatcher.BeginInvoke(action);
    }

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_hasDisposed) return;

        if (!SuppressDirtyClosePrompt && !_vm.ConfirmDiscardIfDirty())
        {
            e.Cancel = true;
            return;
        }

        PersistCurrentWindowBounds();
        if (_isDisposing)
        {
            e.Cancel = true;
            return;
        }

        e.Cancel = true;
        _isDisposing = true;
        try
        {
            await _vm.DisposeAsync();
        }
        catch { }
        _hasDisposed = true;
        _isDisposing = false;
        _ = Dispatcher.BeginInvoke(Close);
    }

    private void WireViewModel()
    {
        _vm.PropertyChanged += (_, _) => RunOnUi(SyncAllUI);
        _vm.GitStateChanged += () => RunOnUi(SyncAllUI);
        _vm.ActiveFileBreadcrumbs.CollectionChanged += (_, _) => RunOnUi(RebuildBreadcrumbs);
        _vm.JumpToLineRequested += line => RunOnUi(() => CodeEditor.ScrollToLine(line));
        _vm.OpenExportSheetRequested += () => RunOnUi(() => new ExportJpegWindow(_vm) { Owner = this }.ShowDialog());
        _vm.OpenTemplateManagerRequested += id => RunOnUi(() => new TemplateManagerWindow(_vm, id) { Owner = this }.ShowDialog());
        _vm.OpenQuickOpenRequested += () => RunOnUi(() => new QuickOpenWindow(_vm) { Owner = this }.ShowDialog());
        _vm.OpenSettingsRequested += () => RunOnUi(() => new SettingsWindow(_vm) { Owner = this }.ShowDialog());
        _vm.OpenNewWindowRequested += () => RunOnUi(() => (Application.Current as App)?.OpenNewWindow());
        _vm.OpenFolderInNewWindowRequested += path => RunOnUi(() =>
        {
            var app = Application.Current as App;
            if (app is null) return;
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
            {
                app.OpenNewWindow(path);
            }
            else
            {
                var dlg = new OpenFolderDialog { Title = "Open Folder in New Window" };
                if (dlg.ShowDialog() == true && !string.IsNullOrEmpty(dlg.FolderName))
                    app.OpenNewWindow(dlg.FolderName);
            }
        });
        _vm.OpenManualRequested += chapterId => RunOnUi(() => OpenManual(chapterId));
        _vm.OpenShortcutsRequested += () => RunOnUi(() => new ShortcutsWindow(_vm.AppearanceTheme) { Owner = this }.ShowDialog());
        _vm.OpenPromoteSandboxRequested += path => RunOnUi(() => new PromoteSandboxWindow(_vm, path) { Owner = this }.ShowDialog());
        _vm.OpenGitProvenanceRequested += () => RunOnUi(() => new GitProvenanceWindow(_vm) { Owner = this }.ShowDialog());
        _vm.OpenImpactMapRequested += () => RunOnUi(() => new WorkspaceImpactMapWindow(_vm) { Owner = this }.ShowDialog());
        _vm.OpenCommandPaletteRequested += () => RunOnUi(() => new CommandPaletteWindow(_vm) { Owner = this }.ShowDialog());
        _vm.OpenLintDiagnosticsRequested += () => RunOnUi(() => new LintDiagnosticsWindow(_vm) { Owner = this }.ShowDialog());
        _vm.ApplyMarkdownFormatRequested += action => RunOnUi(() => CodeEditor.ApplyMarkdownFormat(action));
        _vm.ApplyEditorUtilityRequested += action => RunOnUi(() => CodeEditor.ApplyEditorUtility(action));
        _vm.ExportMarkdownPdfRequested += () => RunOnUi(() => _ = ExportMarkdownPdfWithDialogAsync());
        _vm.ExportMarkdownHtmlRequested += () => RunOnUi(() => _ = ExportMarkdownHtmlWithDialogAsync());
        _vm.OpenCompareSnapshotRequested += () => RunOnUi(() => new CompareSnapshotWindow(_vm) { Owner = this }.ShowDialog());
        _vm.ThemeChanged += theme => RunOnUi(() => ApplyTheme(theme));

        _vm.CopyImageToClipboardRequested += jpegBytes => RunOnUi(() =>
        {
            using var ms = new MemoryStream(jpegBytes);
            var decoder = new JpegBitmapDecoder(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            if (decoder.Frames.Count > 0)
            {
                Clipboard.SetImage(decoder.Frames[0]);
            }
        });

        _vm.ErrorAlertRequested += (title, msg) => RunOnUi(() =>
        {
            if (SuppressModalDialogs) return;
            MessageBox.Show(this, msg, title, MessageBoxButton.OK, MessageBoxImage.Warning);
        });

        _vm.SaveBeforeDiscardRequested += (title, msg) =>
        {
            if (SuppressModalDialogs) return false;
            var res = MessageBox.Show(this, $"{title}\n\n{msg}", "Topograph", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            return res switch
            {
                MessageBoxResult.Yes => true,
                MessageBoxResult.No => false,
                _ => null
            };
        };

        _vm.PromptTextRequested += (title, message) =>
        {
            if (SuppressModalDialogs) return null;
            var dlg = new TextPromptDialog(title, message, _vm.AppearanceTheme) { Owner = this };
            return dlg.ShowDialog() == true ? dlg.EnteredText : null;
        };

        _vm.ConfirmActionRequested += (title, message) =>
        {
            if (SuppressModalDialogs) return true;
            var res = MessageBox.Show(this, message, title, MessageBoxButton.OKCancel, MessageBoxImage.Warning);
            return res == MessageBoxResult.OK;
        };
    }

    private void WireControls()
    {
        SidebarControl.Bind(_vm);
        WorkspaceSearchSidebar.Bind(_vm);
        DatabaseNavigator.Bind(_vm);
        DatabaseNavigator.OpenSettingsRequested += () => _vm.OpenSettings();
        PgResultsControl.Bind(_vm);
        InspectorControl.Bind(_vm);
        WelcomeStart.Bind(_vm);
        _vm.AttachBpmnBridge(BpmnPreview);
        _vm.AttachMermaidBridge(MermaidPreview);
        _vm.AttachWhiteboardBridge(WhiteboardPreview);
        _vm.AttachSqlDdlBridge(SqlDdlPreview);
        _vm.AttachJsonDataBridge(JsonDataPreview);
        PlantUmlFormatBar.Bind(_vm);

        CodeEditor.TextEdited += text => _vm.UpdateCodeFromEditor(text);
        CodeEditor.CursorPositionChanged += (line, col) => _vm.UpdateCursorPosition(line, col);
        CodeEditor.SelectionRangeChanged += (start, len) => { _vm.EditorSelectedStart = start; _vm.EditorSelectedLength = len; };
        CodeEditor.RunStatementShortcutRequested += () => _ = _vm.RunCurrentStatementInPgDockerAsync(explain: false);
        CodeEditor.RunScriptShortcutRequested += () => _ = _vm.RunActiveSqlInPgDockerAsync(freshDatabase: false);

        PlantUmlPreview.ResolveHit = hit => _vm.ResolveDiagramHit(hit);
        PlantUmlPreview.NavigateToLocationRequested += loc => _vm.NavigateToSourceLine(loc.Line, loc.DisplayLabel);
        PlantUmlPreview.ReloadRequested += () => _vm.ReloadDiagramPreview();
        PlantUmlPreview.ZoomToFitRequested += () => _vm.ZoomToFit();
        PlantUmlPreview.ResetZoomRequested += () => _vm.ResetZoom();
        PlantUmlPreview.CopyJpegRequested += () => _ = _vm.CopyJpegToClipboardAsync();
        PlantUmlPreview.ExportJpegRequested += () => _vm.OpenExportJpegSheet();
        PlantUmlPreview.ZoomChangedFromViewport += z => _vm.ZoomPercent = z;

        MarkdownPreview.Rendered += (ms, words) => RunOnUi(() => _vm.HandleMarkdownRendered(ms, words));
        MarkdownPreview.ZoomChangedFromViewport += z => RunOnUi(() => _vm.ZoomPercent = z);
        MarkdownPreview.CopyTextRequested += (text, label) => RunOnUi(() => _vm.CopyTextWithStatus(text, label));

        SwaggerPreview.Rendered += (ms, ep, title) => RunOnUi(() => _vm.HandleSwaggerRendered(ms, ep, title));
        SwaggerPreview.ErrorOccurred += (line, msg) => RunOnUi(() => _vm.HandleSwaggerError(line, msg));
        SwaggerPreview.ZoomChangedFromViewport += z => RunOnUi(() => _vm.ZoomPercent = z);

        JsonDataPreview.Rendered += (flv, nodes, ms) => RunOnUi(() => _vm.HandleJsonDataRendered(flv, nodes, ms));
        JsonDataPreview.ErrorOccurred += err => RunOnUi(() => _vm.HandleJsonDataError(err));
        JsonDataPreview.CodeChanged += (code, action) => RunOnUi(() => _vm.HandleJsonDataCodeChanged(code, action));
        JsonDataPreview.CopyTextRequested += (text, label) => RunOnUi(() => _vm.CopyTextWithStatus(text, label));

        BpmnPreview.XmlChangedFromCanvas += (xml, w, h, count) => _vm.UpdateCodeFromBpmnCanvas(xml, w, h, count);
        BpmnPreview.Rendered += (w, h, ms, zp, count) => _vm.HandleBpmnRendered(w, h, ms, zp, count);
        BpmnPreview.ImportError += err => _vm.HandleBpmnImportError(err);
        BpmnPreview.ZoomChangedFromViewport += z => _vm.ZoomPercent = z;
        BpmnPreview.SimulationChanged += active => _vm.HandleBpmnSimulationStateChanged(active);
        BpmnPreview.ResolveElementLine = id => _vm.ResolveBpmnElementLine(id);
        BpmnPreview.ResolveCalledProcessLabel = pid => _vm.ResolveCalledBpmnProcess(pid) is { } entry ? Path.GetFileName(entry.FilePath) : null;
        BpmnPreview.OpenCalledProcessRequested += (called, srcId, name) => _vm.OpenCalledBpmnProcess(called, srcId, name);
        BpmnPreview.NavigateToLineRequested += (line, label) => _vm.NavigateToSourceLine(line, label);
        BpmnPreview.ReloadRequested += () => _vm.ReloadDiagramPreview();
        BpmnPreview.ZoomToFitRequested += () => _vm.ZoomToFit();
        BpmnPreview.ResetZoomRequested += () => _vm.ResetZoom();
        BpmnPreview.CopyJpegRequested += () => _ = _vm.CopyJpegToClipboardAsync();
        BpmnPreview.ExportJpegRequested += () => _vm.OpenExportJpegSheet();

        MermaidPreview.Rendered += (ok, w, h, ms, err) => RunOnUi(() => _vm.HandleMermaidRendered(ok, w, h, ms, err));
        MermaidPreview.ZoomChangedFromViewport += z => RunOnUi(() => _vm.ZoomPercent = z);

        WhiteboardPreview.XmlChangedFromCanvas += (xml, w, h, count) => _vm.UpdateCodeFromWhiteboardCanvas(xml, w, h, count);
        WhiteboardPreview.Rendered += (w, h, ms, zp, count) => _vm.HandleWhiteboardRendered(w, h, ms, zp, count);
        WhiteboardPreview.ImportError += err => _vm.HandleWhiteboardImportError(err);
        WhiteboardPreview.SelectionChanged += st => RunOnUi(() => _vm.HandleWhiteboardSelectionChanged(st));
        WhiteboardPreview.ZoomChangedFromViewport += z => _vm.ZoomPercent = z;

        SqlDdlPreview.CodeChangedFromCanvas += (code, w, h, tables, rels, syn, dia) => RunOnUi(() => _vm.UpdateCodeFromSqlDdlCanvas(code, w, h, tables, rels, syn, dia));
        SqlDdlPreview.Rendered += (w, h, ms, zp, tables, rels, syn, dia) => RunOnUi(() => _vm.HandleSqlDdlRendered(w, h, ms, zp, tables, rels, syn, dia));
        SqlDdlPreview.ImportError += err => RunOnUi(() => _vm.HandleSqlDdlImportError(err));
        SqlDdlPreview.SelectionChanged += st => RunOnUi(() => _vm.HandleSqlDdlSelectionChanged(st));
        SqlDdlPreview.NavigateToLineRequested += (line, label) => RunOnUi(() => _vm.NavigateToSourceLine(line, label));
        SqlDdlPreview.OpenPlantUmlErRequested += code => RunOnUi(() => _vm.OpenGeneratedPlantUmlEr(code));
        SqlDdlPreview.ZoomChangedFromViewport += z => RunOnUi(() => _vm.ZoomPercent = z);

        ComparePreview.CompareReady += (strategy, drift) => RunOnUi(() => _vm.HandleCompareReady(strategy, drift));
        ComparePreview.CompareError += msg => RunOnUi(() => _vm.HandleCompareError(msg));
        ComparePreview.CompareItemSelected += id => RunOnUi(() => _vm.SelectedDiffItemId = id);
        ComparePreview.CompareLensRequested += lens => RunOnUi(() => _vm.CompareLens = lens);
        ComparePreview.ZoomChangedFromViewport += z => RunOnUi(() => _vm.ZoomPercent = z);
        StructuredCompare.Bind(_vm);
        MarkdownFormatBar.FormatRequested += action => _vm.ApplyMarkdownFormat(action);
    }

    private void RegisterShortcuts()
    {
        void AddShortcut(Key key, ModifierKeys mods, Action action)
        {
            var cmd = new RelayCommand(action);
            InputBindings.Add(new KeyBinding(cmd, key, mods));
        }

        AddShortcut(Key.N, ModifierKeys.Control, () => _vm.NewDocument());
        AddShortcut(Key.N, ModifierKeys.Control | ModifierKeys.Shift, () => _vm.RequestNewWindow());
        AddShortcut(Key.F1, ModifierKeys.None, () => _vm.RequestOpenManual(null));
        AddShortcut(Key.OemQuestion, ModifierKeys.Control, () => _vm.RequestOpenShortcuts());
        AddShortcut(Key.P, ModifierKeys.Control | ModifierKeys.Shift, () => _vm.RequestCommandPalette());
        AddShortcut(Key.I, ModifierKeys.Control | ModifierKeys.Shift, () => _vm.RequestLintDiagnostics());
        AddShortcut(Key.K, ModifierKeys.Control, () => { if (_vm.DocumentMode == DiagramDocumentMode.Markdown) _vm.ApplyMarkdownFormat(MarkdownFormatAction.Link); });
        AddShortcut(Key.K, ModifierKeys.Control | ModifierKeys.Shift, () => { if (_vm.DocumentMode == DiagramDocumentMode.Markdown) _vm.ApplyMarkdownFormat(MarkdownFormatAction.InlineCode); });
        AddShortcut(Key.I, ModifierKeys.Control, () => { if (_vm.DocumentMode == DiagramDocumentMode.Markdown) _vm.ApplyMarkdownFormat(MarkdownFormatAction.Italic); });
        AddShortcut(Key.N, ModifierKeys.Control | ModifierKeys.Alt, () => _vm.CreateNewDiagramInFolder());
        AddShortcut(Key.T, ModifierKeys.Control | ModifierKeys.Shift, () => _vm.OpenTemplateManager());
        AddShortcut(Key.O, ModifierKeys.Control, () => _vm.OpenDocumentPanel());
        AddShortcut(Key.P, ModifierKeys.Control, () => _vm.OpenQuickOpen());
        AddShortcut(Key.O, ModifierKeys.Control | ModifierKeys.Shift, () => _vm.OpenFolderPanel());
        AddShortcut(Key.S, ModifierKeys.Control, () => _vm.SaveDocument());
        AddShortcut(Key.S, ModifierKeys.Control | ModifierKeys.Shift, () => _vm.SaveDocumentAs());
        AddShortcut(Key.S, ModifierKeys.Control | ModifierKeys.Alt, () => _vm.SaveAllDocuments());
        AddShortcut(Key.C, ModifierKeys.Control | ModifierKeys.Shift, () => _ = _vm.CopyJpegToClipboardAsync());
        AddShortcut(Key.E, ModifierKeys.Control | ModifierKeys.Shift, () => _vm.OpenExportJpegSheet());
        AddShortcut(Key.B, ModifierKeys.Control, () => _vm.ToggleSidebarPane());
        AddShortcut(Key.D1, ModifierKeys.Control, () => _vm.ToggleTextPane());
        AddShortcut(Key.D2, ModifierKeys.Control, () => _vm.ToggleDiagramPane());
        AddShortcut(Key.D3, ModifierKeys.Control, () => _vm.ToggleParamsPane());
        AddShortcut(Key.T, ModifierKeys.Control | ModifierKeys.Alt, () => _vm.ToggleAppearanceTheme());
        AddShortcut(Key.OemComma, ModifierKeys.Control, () => _vm.OpenSettings());
        AddShortcut(Key.L, ModifierKeys.Control | ModifierKeys.Shift, () => _vm.LocateActiveFileInSidebar());
        AddShortcut(Key.Left, ModifierKeys.Alt, () => _vm.NavigateBack());
        AddShortcut(Key.Right, ModifierKeys.Alt, () => _vm.NavigateForward());
        AddShortcut(Key.OemPlus, ModifierKeys.Control, () => _vm.ZoomIn());
        AddShortcut(Key.OemMinus, ModifierKeys.Control, () => _vm.ZoomOut());
        AddShortcut(Key.D0, ModifierKeys.Control, () => _vm.ResetZoom());
        AddShortcut(Key.D9, ModifierKeys.Control, () => _vm.ZoomToFit());
        AddShortcut(Key.D, ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift, () => _vm.OpenCompareFilePanel());
        AddShortcut(Key.D, ModifierKeys.Control | ModifierKeys.Alt, () => _vm.CompareActiveWithGitHead());
        AddShortcut(Key.D, ModifierKeys.Control, () => _vm.ApplyEditorUtility(EditorTextUtilityAction.DuplicateLine));
        AddShortcut(Key.OemQuestion, ModifierKeys.Control | ModifierKeys.Alt, () => _vm.ApplyEditorUtility(EditorTextUtilityAction.ToggleComment));
        AddShortcut(Key.W, ModifierKeys.Control, () => _vm.CloseActiveTab());
        AddShortcut(Key.W, ModifierKeys.Control | ModifierKeys.Shift, Close);
        AddShortcut(Key.D, ModifierKeys.Control | ModifierKeys.Shift, () => _vm.ToggleActivityTab(SidebarTab.Database));
        AddShortcut(Key.B, ModifierKeys.Control | ModifierKeys.Shift, () =>
        {
            if (_vm.DocumentMode == DiagramDocumentMode.Markdown && _vm.IsTextVisible)
                _vm.ApplyMarkdownFormat(MarkdownFormatAction.Bold);
        });
        AddShortcut(Key.F, ModifierKeys.Control, () => CodeEditor.OpenFind(showReplace: false));
        AddShortcut(Key.H, ModifierKeys.Control, () => CodeEditor.OpenFind(showReplace: true));
        AddShortcut(Key.F3, ModifierKeys.None, () => CodeEditor.FindNext());
        AddShortcut(Key.F3, ModifierKeys.Shift, () => CodeEditor.FindPrevious());
        AddShortcut(Key.F, ModifierKeys.Control | ModifierKeys.Shift, () => _vm.ShowWorkspaceSearchSidebar());
        AddShortcut(Key.G, ModifierKeys.Control | ModifierKeys.Shift, () => _vm.ToggleGitSidebarFromStatusBar());
        AddShortcut(Key.F11, ModifierKeys.None, () => _vm.ToggleDiagramFullScreen());
        AddShortcut(Key.Escape, ModifierKeys.None, () =>
        {
            if (CodeEditor.IsFindBarOpen) CodeEditor.CloseFind();
            else if (_vm.IsDiagramFullScreen) _vm.ToggleDiagramFullScreen();
        });
    }

    private void ApplyTheme(StudioAppearanceTheme theme)
    {
        StudioThemePalette.ApplyToResources(Application.Current.Resources, theme);
        WindowsChromeHelper.ApplyTitleBarTheme(this, theme);
        SyncAllUI();
    }

    private void SyncAllUI()
    {
        _isSyncingUi = true;
        try
        {
            Title = _vm.WindowTitle;
            bool hasDoc = _vm.HasActiveDocument;
            bool fullScreen = hasDoc && _vm.IsDiagramFullScreen;

        var chromeVis = fullScreen ? Visibility.Collapsed : Visibility.Visible;
        MainMenuBar.Visibility = chromeVis;
        TopToolbarDock.Visibility = chromeVis;
        ToolbarDivider1.Visibility = chromeVis;
        BreadcrumbBar.Visibility = (fullScreen || !hasDoc) ? Visibility.Collapsed : Visibility.Visible;
        ToolbarDivider2.Visibility = (fullScreen || !hasDoc) ? Visibility.Collapsed : Visibility.Visible;
        FooterDivider.Visibility = chromeVis;
        StatusBarBorder.Visibility = chromeVis;
        ActivityBarBorder.Visibility = chromeVis;
        ActivityBarSep.Visibility = chromeVis;
        ActivityBarCol.Width = fullScreen ? new GridLength(0) : new GridLength(42);
        ActivityBarSepCol.Width = fullScreen ? new GridLength(0) : new GridLength(1);
        ExitFullScreenButton.Visibility = fullScreen ? Visibility.Visible : Visibility.Collapsed;

        // Activity Bar states
        SetToggleHighlight(ActivityFilesBtn, _vm.IsSidebarVisible && _vm.SidebarTab == SidebarTab.Files);
        SetToggleHighlight(ActivitySearchBtn, _vm.IsSidebarVisible && _vm.SidebarTab == SidebarTab.Search);
        SetToggleHighlight(ActivityGitBtn, _vm.IsSidebarVisible && _vm.SidebarTab == SidebarTab.Git);
        SetToggleHighlight(ActivityDatabaseBtn, _vm.IsSidebarVisible && _vm.SidebarTab == SidebarTab.Database);
        int gitCount = _vm.IsGitRepository ? _vm.GitWorkingChangesCount : 0;
        ActivityGitBadge.Visibility = gitCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        ActivityGitBadgeText.Text = gitCount.ToString();
        int dbCount = _vm.PgDockerStatus.ContainerRunning ? _vm.PgDockerStatus.Databases.Count : 0;
        ActivityDbBadge.Visibility = dbCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        ActivityDbBadgeText.Text = dbCount.ToString();

        // Top toolbar state
        ActiveFileNameText.Text = hasDoc
            ? (_vm.CurrentFilePath is not null ? Path.GetFileName(_vm.CurrentFilePath) : _vm.DefaultUntitledFilename)
            : "Topograph";
        DirtyDot.Visibility = (hasDoc && _vm.IsDirty) ? Visibility.Visible : Visibility.Collapsed;

        bool isBpmn = _vm.DocumentMode == DiagramDocumentMode.Bpmn;
        bool isMermaid = _vm.DocumentMode == DiagramDocumentMode.Mermaid;
        bool isWhiteboard = _vm.DocumentMode == DiagramDocumentMode.Whiteboard;
        bool isSqlDdl = _vm.DocumentMode == DiagramDocumentMode.SqlDdl;
        bool isMarkdown = _vm.DocumentMode == DiagramDocumentMode.Markdown;
        bool isSwagger = _vm.DocumentMode == DiagramDocumentMode.Swagger;
        bool isJsonData = _vm.DocumentMode == DiagramDocumentMode.JsonData;
        bool isDiagram = _vm.DocumentMode.IsDiagramFormat();
        bool isSqlConsole = isSqlDdl && _vm.SqlWorkbenchMode == SqlWorkbenchViewMode.Console && !_vm.IsCompareModeActive;
        bool canCompareDiagram = _vm.DocumentMode.SupportsCompareMode();

        SqlConsoleToolbar.Visibility = (hasDoc && isSqlDdl && !_vm.IsCompareModeActive) ? Visibility.Visible : Visibility.Collapsed;
        MarkdownFormatBar.Visibility = (hasDoc && isMarkdown) ? Visibility.Visible : Visibility.Collapsed;
        PlantUmlFormatBar.Visibility = (hasDoc && _vm.DocumentMode == DiagramDocumentMode.PlantUML) ? Visibility.Visible : Visibility.Collapsed;

        bool canPromoteActive = hasDoc && _vm.CurrentFilePath is { } actPath && _vm.CanPromoteToModule(actPath);
        DiffBaselineButton.Visibility = (canPromoteActive && _vm.CanCompareActiveWithModuleBaseline) ? Visibility.Visible : Visibility.Collapsed;
        PromoteSandboxButton.Visibility = canPromoteActive ? Visibility.Visible : Visibility.Collapsed;
        OpenApiToPumlButton.Visibility = (hasDoc && isSwagger) ? Visibility.Visible : Visibility.Collapsed;

        if (hasDoc && _vm.IsGitRepository && _vm.ActiveFileLastCommit is { } lastCommit && !string.IsNullOrEmpty(lastCommit.EffectiveShortHash))
        {
            GitProvenanceButton.Visibility = Visibility.Visible;
            GitProvenanceText.Text = lastCommit.IsPromoteCommit ? $"{lastCommit.EffectiveShortHash} PROMOTED" : lastCommit.EffectiveShortHash;
            GitProvenanceButton.ToolTip = $"Inspect exact Git commit provenance ({lastCommit.Subject})";
            GitProvenanceText.SetResourceReference(TextBlock.ForegroundProperty, lastCommit.IsPromoteCommit ? "AccentNominalBrush" : "AccentBrush");
        }
        else
        {
            GitProvenanceButton.Visibility = Visibility.Collapsed;
        }
        MenuMarkdownFormat.IsEnabled = hasDoc && isMarkdown;
        MenuExportMdPdf.IsEnabled = hasDoc && isMarkdown;
        MenuExportMdHtml.IsEnabled = hasDoc && isMarkdown;
        MenuCloseTab.IsEnabled = hasDoc;
        if (isSqlDdl)
        {
            SetToggleHighlight(SqlModeErBtn, _vm.SqlWorkbenchMode != SqlWorkbenchViewMode.Console);
            SetToggleHighlight(SqlModeConsoleBtn, _vm.SqlWorkbenchMode == SqlWorkbenchViewMode.Console);
            SqlPgDbText.Text = $"DB: {_vm.PgSelectedDatabase}";
        }

        BpmnSimToolbarPanel.Visibility = (hasDoc && _vm.IsDiagramVisible && isBpmn && !_vm.IsCompareModeActive)
            ? Visibility.Visible
            : Visibility.Collapsed;
        SimToggleButton.Content = _vm.IsBpmnSimulationActive ? "■ Stop" : "▶ Simulate";
        SimResetButton.Visibility = _vm.IsBpmnSimulationActive ? Visibility.Visible : Visibility.Collapsed;

        ZoomToolbarPanel.Visibility = (hasDoc && _vm.IsDiagramVisible) ? Visibility.Visible : Visibility.Collapsed;
        ZoomText.Text = $"{_vm.ZoomPercent}%";
        BackdropCombo.SelectedIndex = (int)_vm.CanvasBackdrop;
        QuickOpenButton.Visibility = _vm.WorkspaceFolderPath is not null ? Visibility.Visible : Visibility.Collapsed;

        CompareToolbarButton.Visibility = (hasDoc && canCompareDiagram) ? Visibility.Visible : Visibility.Collapsed;
        CompareToolbarButton.Content = _vm.IsCompareModeActive ? "Comparing ▾" : "Compare ▾";
        CompareToolbarButton.SetResourceReference(Control.ForegroundProperty, _vm.IsCompareModeActive ? "AccentBrush" : "PrimaryTextBrush");

        ExportJpegPrimaryButton.Visibility = (hasDoc && isDiagram) ? Visibility.Visible : Visibility.Collapsed;
        ExportMoreButton.Visibility = (hasDoc && (isDiagram || isMarkdown)) ? Visibility.Visible : Visibility.Collapsed;
        ExportMoreButton.Content = isMarkdown ? "Export \u25BE" : "\u25BE";
        ExportMoreButton.ToolTip = isMarkdown ? "Export Markdown (PDF / HTML)" : "More Export Formats";

        // Menu enabled states
        bool hasFolder = _vm.WorkspaceFolderPath is not null;
        MenuCloseFolder.IsEnabled = hasFolder;
        MenuQuickOpen.IsEnabled = hasFolder;
        MenuNewFolder.IsEnabled = hasFolder;
        MenuLocateActive.IsEnabled = hasFolder && _vm.CurrentFilePath is not null;
        MenuSave.IsEnabled = hasDoc;
        MenuSaveAs.IsEnabled = hasDoc;
        MenuSaveAll.IsEnabled = _vm.HasAnyUnsavedChanges;
        MenuCopyJpeg.IsEnabled = hasDoc && isDiagram;
        MenuExportJpeg.IsEnabled = hasDoc && isDiagram;
        MenuExportPng.IsEnabled = hasDoc && isDiagram;
        MenuExportSvg.IsEnabled = hasDoc && isDiagram;
        MenuFullScreen.IsEnabled = hasDoc;
        MenuFullScreen.IsChecked = fullScreen;
        MenuZoomIn.IsEnabled = hasDoc;
        MenuZoomOut.IsEnabled = hasDoc;
        MenuResetZoom.IsEnabled = hasDoc;
        MenuZoomFit.IsEnabled = hasDoc && isDiagram;
        MenuCompareFile.IsEnabled = hasDoc && canCompareDiagram;
        MenuCompareSaved.IsEnabled = hasDoc && canCompareDiagram && _vm.CanCompareSavedOnDisk;
        MenuCompareGitHead.IsEnabled = hasDoc && canCompareDiagram && _vm.CanCompareActiveWithGitHead;
        MenuComparePasted.IsEnabled = hasDoc && canCompareDiagram;
        MenuCaptureSnapshot.IsEnabled = hasDoc && canCompareDiagram;
        MenuExitCompare.IsEnabled = _vm.IsCompareModeActive;
        MenuToggleGitTab.IsEnabled = hasFolder;

        bool gitBusy = _vm.IsRunningGitAction;
        MenuGitRefresh.IsEnabled = _vm.IsGitRepository && !gitBusy;
        MenuGitStageAll.IsEnabled = _vm.IsGitRepository && !gitBusy && _vm.GitWorkingChangesCount > 0;
        MenuGitCommitPush.IsEnabled = _vm.IsGitRepository && !gitBusy;
        MenuGitPush.IsEnabled = _vm.CanGitPush;
        MenuGitPull.IsEnabled = _vm.IsGitRepository && !gitBusy && _vm.GitSnapshot.HasRemote;
        MenuGitFetch.IsEnabled = _vm.IsGitRepository && !gitBusy && _vm.GitSnapshot.HasRemote;
        MenuGitNewBranch.IsEnabled = _vm.IsGitRepository && !gitBusy;

        // Render / header status badge
        if (!hasDoc)
        {
            if (_vm.StatusMessage is { } startMsg)
            {
                RenderStatusText.Text = startMsg;
                RenderStatusText.SetResourceReference(TextBlock.ForegroundProperty, _vm.StatusIsWarning ? "AccentAmberBrush" : "AccentNominalBrush");
            }
            else
            {
                RenderStatusText.Text = _vm.WorkspaceFolderPath is { } wsPath
                    ? $"Folder: {Path.GetFileName(wsPath)}"
                    : "Start";
                RenderStatusText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            }
        }
        else if (_vm.IsRendering)
        {
            RenderStatusText.Text = "Rendering\u2026";
            RenderStatusText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        }
        else if (_vm.EngineErrorMessage is { } engErr)
        {
            RenderStatusText.Text = engErr;
            RenderStatusText.SetResourceReference(TextBlock.ForegroundProperty, "AccentDangerBrush");
        }
        else if (_vm.SyntaxError is { } synErr)
        {
            RenderStatusText.Text = $"Syntax Error (Line {synErr.Line})";
            RenderStatusText.SetResourceReference(TextBlock.ForegroundProperty, "AccentAmberBrush");
        }
        else if (_vm.StatusMessage is { } transient)
        {
            RenderStatusText.Text = transient;
            RenderStatusText.SetResourceReference(TextBlock.ForegroundProperty, _vm.StatusIsWarning ? "AccentAmberBrush" : "AccentNominalBrush");
        }
        else if (isMarkdown)
        {
            RenderStatusText.Text = $"Markdown \u2022 {_vm.MarkdownWordCount} words \u2022 {_vm.RenderDurationMs} ms";
            RenderStatusText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        }
        else if (isSwagger)
        {
            var titlePrefix = string.IsNullOrEmpty(_vm.SwaggerSpecTitle) ? "Swagger" : _vm.SwaggerSpecTitle;
            RenderStatusText.Text = $"{titlePrefix} \u2022 {_vm.SwaggerEndpointCount} endpoints \u2022 {_vm.RenderDurationMs} ms";
            RenderStatusText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        }
        else if (isJsonData)
        {
            RenderStatusText.Text = $"{_vm.JsonDataFlavor.DisplayName()} \u2022 {_vm.JsonDataNodeCount} nodes \u2022 {_vm.RenderDurationMs} ms";
            RenderStatusText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        }
        else
        {
            var dimPart = _vm.DiagramPixelWidth > 0 ? $" ({_vm.DiagramPixelWidth}\u00D7{_vm.DiagramPixelHeight})" : string.Empty;
            RenderStatusText.Text = $"Live \u2022 {_vm.RenderDurationMs} ms{dimPart}";
            RenderStatusText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        }

        // Syntax Error Banner
        if (hasDoc && _vm.SyntaxError is { } bannerErr)
        {
            SyntaxErrorBanner.Visibility = Visibility.Visible;
            SyntaxErrorDetailText.Text = $"Line {bannerErr.Line}: {bannerErr.Message}";
            ToggleErrorDiagramButton.Visibility = (_vm.DocumentMode == DiagramDocumentMode.PlantUML && !string.IsNullOrEmpty(_vm.RawErrorSvg))
                ? Visibility.Visible
                : Visibility.Collapsed;
            ToggleErrorDiagramButton.Content = _vm.ShowRawErrorDiagram ? "Last Valid" : "Error View";
        }
        else
        {
            SyntaxErrorBanner.Visibility = Visibility.Collapsed;
        }

        // CallActivity Navigation History & Missing Target Banner
        bool hasHistory = hasDoc && (_vm.CanNavigateBack || _vm.CanNavigateForward);
        NavHistoryPanel.Visibility = hasHistory ? Visibility.Visible : Visibility.Collapsed;
        if (_vm.NavigationBackEntry is { } backEntry)
        {
            NavBackButton.Visibility = Visibility.Visible;
            NavBackText.Text = $"\u2190 {backEntry.DisplayName}";
            NavBackButton.ToolTip = _vm.NavigationBackTooltip;
        }
        else
        {
            NavBackButton.Visibility = Visibility.Collapsed;
        }
        if (_vm.NavigationForwardEntry is { } fwdEntry)
        {
            NavForwardButton.Visibility = Visibility.Visible;
            NavForwardButton.ToolTip = $"Forward to {fwdEntry.FileName} (Alt+Right)";
        }
        else
        {
            NavForwardButton.Visibility = Visibility.Collapsed;
        }
        MenuNavigateBack.IsEnabled = hasDoc && _vm.CanNavigateBack;
        MenuNavigateForward.IsEnabled = hasDoc && _vm.CanNavigateForward;

        if (hasDoc && isBpmn && _vm.CallActivityNavigationError is { } navErr)
        {
            CallNavErrorBanner.Visibility = Visibility.Visible;
            CallNavErrorText.Text = navErr.Message;
            if (navErr.NeedsWorkspaceFolder)
            {
                CallNavErrorActionButton.Content = "Open Folder\u2026";
                CallNavErrorActionButton.Visibility = Visibility.Visible;
            }
            else if (!string.IsNullOrEmpty(navErr.SourceElementId) && _vm.ResolveBpmnElementLine(navErr.SourceElementId) is not null)
            {
                CallNavErrorActionButton.Content = "Inspect XML";
                CallNavErrorActionButton.Visibility = Visibility.Visible;
            }
            else
            {
                CallNavErrorActionButton.Visibility = Visibility.Collapsed;
            }
        }
        else
        {
            CallNavErrorBanner.Visibility = Visibility.Collapsed;
        }

        // Pane Visibility & Column Widths
        ApplyColumnVisibility();

        // Update Child Controls
        if (hasDoc)
        {
            CodeEditor.UpdateState(
                _vm.SourceCode,
                _vm.ActiveDocumentIdentity,
                _vm.DocumentMode,
                _vm.AppearanceTheme,
                _vm.SyntaxError?.Line,
                _vm.JsonDataFlavor,
                _vm.PgActiveCatalog,
                _vm.InsertTextPayload,
                _vm.InsertTextNonce);

            // Configure PG Results pane inside PreviewContainer
            bool showPgDrawer = isSqlDdl && !isSqlConsole && _vm.IsPgResultsDrawerVisible && !_vm.IsCompareModeActive;
            if (isSqlConsole)
            {
                MainPreviewHost.Visibility = Visibility.Collapsed;
                MainPreviewRow.Height = new GridLength(0);
                PgResultsSplitter.Visibility = Visibility.Collapsed;
                PgResultsSplitterRow.Height = new GridLength(0);
                PgResultsControl.ShowDismissButton = false;
                PgResultsControl.Visibility = Visibility.Visible;
                PgResultsRow.Height = new GridLength(1, GridUnitType.Star);
            }
            else if (showPgDrawer)
            {
                MainPreviewHost.Visibility = Visibility.Visible;
                MainPreviewRow.Height = new GridLength(1, GridUnitType.Star);
                PgResultsSplitter.Visibility = Visibility.Visible;
                PgResultsSplitterRow.Height = new GridLength(5);
                PgResultsControl.ShowDismissButton = true;
                PgResultsControl.Visibility = Visibility.Visible;
                PgResultsRow.Height = new GridLength(220);
            }
            else
            {
                MainPreviewHost.Visibility = Visibility.Visible;
                MainPreviewRow.Height = new GridLength(1, GridUnitType.Star);
                PgResultsSplitter.Visibility = Visibility.Collapsed;
                PgResultsSplitterRow.Height = new GridLength(0);
                PgResultsControl.Visibility = Visibility.Collapsed;
                PgResultsRow.Height = new GridLength(0);
            }

            if (_vm.IsCompareModeActive)
            {
                PlantUmlPreview.Visibility = Visibility.Collapsed;
                BpmnPreview.Visibility = Visibility.Collapsed;
                MermaidPreview.Visibility = Visibility.Collapsed;
                WhiteboardPreview.Visibility = Visibility.Collapsed;
                SqlDdlPreview.Visibility = Visibility.Collapsed;
                MarkdownPreview.Visibility = Visibility.Collapsed;
                SwaggerPreview.Visibility = Visibility.Collapsed;
                JsonDataPreview.Visibility = Visibility.Collapsed;
                CompareHostGrid.Visibility = Visibility.Visible;

                CompareComputingText.Visibility = _vm.IsCompareComputing ? Visibility.Visible : Visibility.Collapsed;
                CompareBaseLabel.Text = $"BASE: {_vm.CompareBaseDescriptor?.Label ?? "None"}";
                CompareTargetLabel.Text = $"TARGET: {_vm.CompareTargetDescriptor?.Label ?? "Active"}";

                bool isStructuredCompare = _vm.CompareDocumentMode.IsStructuredCompareMode();
                bool isCompareBpmn = _vm.CompareDocumentMode == DiagramDocumentMode.Bpmn;

                SetToggleHighlight(LensDiffBtn, _vm.CompareLens == CompareLens.Diff);
                SetToggleHighlight(LensOnionBtn, _vm.CompareLens == CompareLens.Onion);
                SetToggleHighlight(LensSwipeBtn, _vm.CompareLens == CompareLens.Swipe);
                SetToggleHighlight(LensSplitBtn, _vm.CompareLens == CompareLens.Split);

                LensDiffBtn.Visibility = isStructuredCompare ? Visibility.Collapsed : Visibility.Visible;
                LensOnionBtn.Visibility = isStructuredCompare ? Visibility.Collapsed : Visibility.Visible;
                LensSwipeBtn.Visibility = isStructuredCompare ? Visibility.Collapsed : Visibility.Visible;
                LensSplitBtn.Visibility = isStructuredCompare ? Visibility.Collapsed : Visibility.Visible;

                OnionControlsPanel.Visibility = (!isStructuredCompare && _vm.CompareLens == CompareLens.Onion) ? Visibility.Visible : Visibility.Collapsed;
                DiffControlsPanel.Visibility = (!isStructuredCompare && _vm.CompareLens == CompareLens.Diff) ? Visibility.Visible : Visibility.Collapsed;
                bool showOverlayAlign = !isStructuredCompare && (isCompareBpmn || !_vm.ComparePreferUnifiedPlantUml || _vm.CompareReport?.Strategy == CompareStrategy.PlantUmlSvgOverlay);
                OverlayAlignControlsPanel.Visibility = showOverlayAlign ? Visibility.Visible : Visibility.Collapsed;
                TogglePlantUmlStrategyBtn.Visibility = (!isStructuredCompare && !isCompareBpmn && _vm.CompareCanToggleUnifiedPlantUml) ? Visibility.Visible : Visibility.Collapsed;
                TogglePlantUmlStrategyBtn.Content = _vm.ComparePreferUnifiedPlantUml ? "Unified" : "SVG Overlay";
                BlinkBaseBtn.Content = _vm.IsCompareBlinkingBase ? "Base ON" : "Blink";

                if (isStructuredCompare)
                {
                    ComparePreview.Visibility = Visibility.Collapsed;
                    StructuredCompare.Visibility = Visibility.Visible;
                    StructuredCompare.Rebuild();
                }
                else
                {
                    StructuredCompare.Visibility = Visibility.Collapsed;
                    ComparePreview.Visibility = Visibility.Visible;
                }

                if (Math.Abs(OnionOpacitySlider.Value - _vm.CompareOnionOpacity) > 0.01)
                    OnionOpacitySlider.Value = _vm.CompareOnionOpacity;
                if (Math.Abs(ContextOpacitySlider.Value - _vm.CompareContextOpacity) > 0.01)
                    ContextOpacitySlider.Value = _vm.CompareContextOpacity;
                CompareAutoAlignCheck.IsChecked = _vm.CompareAutoAlign;

                if (!isStructuredCompare)
                {
                    ComparePreview.UpdateState(
                    _vm.ComparePayloadJson,
                    _vm.ComparePayloadRevision,
                    _vm.CompareSessionNonce,
                    _vm.CompareLens,
                    _vm.CompareOnionOpacity,
                    _vm.CompareContextOpacity,
                    _vm.CompareAutoAlign,
                    _vm.CompareShowAdded,
                    _vm.CompareShowRemoved,
                    _vm.CompareShowModified,
                    _vm.CompareShowMoved,
                    _vm.SelectedDiffItemId,
                    _vm.FocusDiffItemId,
                    _vm.FocusDiffItemNonce,
                    _vm.IsCompareBlinkingBase,
                    _vm.CanvasBackdrop,
                    _vm.ZoomPercent,
                    _vm.ZoomFitNonce);
                }
            }
            else if (isBpmn)
            {
                CompareHostGrid.Visibility = Visibility.Collapsed;
                PlantUmlPreview.Visibility = Visibility.Collapsed;
                WhiteboardPreview.Visibility = Visibility.Collapsed;
                SqlDdlPreview.Visibility = Visibility.Collapsed;
                MarkdownPreview.Visibility = Visibility.Collapsed;
                SwaggerPreview.Visibility = Visibility.Collapsed;
                JsonDataPreview.Visibility = Visibility.Collapsed;
                BpmnPreview.Visibility = Visibility.Visible;
                BpmnPreview.UpdateState(
                    _vm.BpmnCanvasXml,
                    _vm.BpmnImportRevision,
                    _vm.ActiveDocumentIdentity,
                    _vm.ZoomPercent,
                    _vm.CanvasBackdrop,
                    _vm.ZoomFitNonce,
                    _vm.PreviewReloadNonce,
                    _vm.IsBpmnSimulationActive,
                    _vm.BpmnSimulationToggleNonce,
                    _vm.BpmnSimulationResetNonce);
            }
            else if (isMermaid)
            {
                CompareHostGrid.Visibility = Visibility.Collapsed;
                PlantUmlPreview.Visibility = Visibility.Collapsed;
                BpmnPreview.Visibility = Visibility.Collapsed;
                WhiteboardPreview.Visibility = Visibility.Collapsed;
                SqlDdlPreview.Visibility = Visibility.Collapsed;
                MarkdownPreview.Visibility = Visibility.Collapsed;
                SwaggerPreview.Visibility = Visibility.Collapsed;
                JsonDataPreview.Visibility = Visibility.Collapsed;
                MermaidPreview.Visibility = Visibility.Visible;
                MermaidPreview.UpdateState(
                    _vm.SourceCode,
                    _vm.ActiveDocumentIdentity,
                    _vm.WebPreviewRevision,
                    _vm.CanvasBackdrop,
                    _vm.ZoomPercent,
                    _vm.ZoomFitNonce,
                    _vm.PreviewReloadNonce);
            }
            else if (isWhiteboard)
            {
                CompareHostGrid.Visibility = Visibility.Collapsed;
                PlantUmlPreview.Visibility = Visibility.Collapsed;
                BpmnPreview.Visibility = Visibility.Collapsed;
                MermaidPreview.Visibility = Visibility.Collapsed;
                SqlDdlPreview.Visibility = Visibility.Collapsed;
                MarkdownPreview.Visibility = Visibility.Collapsed;
                SwaggerPreview.Visibility = Visibility.Collapsed;
                JsonDataPreview.Visibility = Visibility.Collapsed;
                WhiteboardPreview.Visibility = Visibility.Visible;
                WhiteboardPreview.UpdateState(
                    _vm.WhiteboardCanvasXml,
                    _vm.WhiteboardImportRevision,
                    _vm.ActiveDocumentIdentity,
                    _vm.ZoomPercent,
                    _vm.CanvasBackdrop,
                    _vm.WhiteboardSnapToGrid,
                    _vm.ZoomFitNonce,
                    _vm.PreviewReloadNonce);
            }
            else if (isSqlDdl)
            {
                CompareHostGrid.Visibility = Visibility.Collapsed;
                PlantUmlPreview.Visibility = Visibility.Collapsed;
                BpmnPreview.Visibility = Visibility.Collapsed;
                MermaidPreview.Visibility = Visibility.Collapsed;
                WhiteboardPreview.Visibility = Visibility.Collapsed;
                MarkdownPreview.Visibility = Visibility.Collapsed;
                SwaggerPreview.Visibility = Visibility.Collapsed;
                JsonDataPreview.Visibility = Visibility.Collapsed;
                SqlDdlPreview.Visibility = isSqlConsole ? Visibility.Collapsed : Visibility.Visible;
                if (!isSqlConsole)
                {
                    SqlDdlPreview.UpdateState(
                        _vm.SqlDdlCanvasSource,
                        _vm.SqlDdlImportRevision,
                        _vm.ActiveDocumentIdentity,
                        _vm.SqlDdlSyntax,
                        _vm.ZoomPercent,
                        _vm.CanvasBackdrop,
                        _vm.ZoomFitNonce,
                        _vm.PreviewReloadNonce);
                }
            }
            else if (isMarkdown)
            {
                CompareHostGrid.Visibility = Visibility.Collapsed;
                PlantUmlPreview.Visibility = Visibility.Collapsed;
                BpmnPreview.Visibility = Visibility.Collapsed;
                MermaidPreview.Visibility = Visibility.Collapsed;
                WhiteboardPreview.Visibility = Visibility.Collapsed;
                SqlDdlPreview.Visibility = Visibility.Collapsed;
                SwaggerPreview.Visibility = Visibility.Collapsed;
                JsonDataPreview.Visibility = Visibility.Collapsed;
                MarkdownPreview.Visibility = Visibility.Visible;
                MarkdownPreview.UpdateState(
                    _vm.SourceCode,
                    _vm.CurrentFilePath,
                    _vm.ActiveDocumentIdentity,
                    _vm.WebPreviewRevision,
                    _vm.ZoomPercent,
                    _vm.CanvasBackdrop,
                    _vm.PreviewReloadNonce,
                    _vm.MarkdownEmbeddedPlantUmlJson,
                    _vm.MarkdownEmbeddedPlantUmlRevision);
            }
            else if (isSwagger)
            {
                CompareHostGrid.Visibility = Visibility.Collapsed;
                PlantUmlPreview.Visibility = Visibility.Collapsed;
                BpmnPreview.Visibility = Visibility.Collapsed;
                MermaidPreview.Visibility = Visibility.Collapsed;
                WhiteboardPreview.Visibility = Visibility.Collapsed;
                SqlDdlPreview.Visibility = Visibility.Collapsed;
                MarkdownPreview.Visibility = Visibility.Collapsed;
                JsonDataPreview.Visibility = Visibility.Collapsed;
                SwaggerPreview.Visibility = Visibility.Visible;
                SwaggerPreview.UpdateState(
                    _vm.SourceCode,
                    _vm.CurrentFilePath,
                    _vm.ActiveDocumentIdentity,
                    _vm.WebPreviewRevision,
                    _vm.ZoomPercent,
                    _vm.CanvasBackdrop,
                    _vm.PreviewReloadNonce);
            }
            else if (isJsonData)
            {
                CompareHostGrid.Visibility = Visibility.Collapsed;
                PlantUmlPreview.Visibility = Visibility.Collapsed;
                BpmnPreview.Visibility = Visibility.Collapsed;
                MermaidPreview.Visibility = Visibility.Collapsed;
                WhiteboardPreview.Visibility = Visibility.Collapsed;
                SqlDdlPreview.Visibility = Visibility.Collapsed;
                MarkdownPreview.Visibility = Visibility.Collapsed;
                SwaggerPreview.Visibility = Visibility.Collapsed;
                JsonDataPreview.Visibility = Visibility.Visible;
                JsonDataPreview.UpdateState(
                    _vm.SourceCode,
                    _vm.WebPreviewRevision,
                    _vm.ActiveDocumentIdentity,
                    _vm.JsonDataFlavor,
                    _vm.ZoomPercent,
                    _vm.CanvasBackdrop,
                    _vm.PreviewReloadNonce);
            }
            else
            {
                CompareHostGrid.Visibility = Visibility.Collapsed;
                BpmnPreview.Visibility = Visibility.Collapsed;
                MermaidPreview.Visibility = Visibility.Collapsed;
                WhiteboardPreview.Visibility = Visibility.Collapsed;
                SqlDdlPreview.Visibility = Visibility.Collapsed;
                MarkdownPreview.Visibility = Visibility.Collapsed;
                SwaggerPreview.Visibility = Visibility.Collapsed;
                JsonDataPreview.Visibility = Visibility.Collapsed;
                PlantUmlPreview.Visibility = Visibility.Visible;
                PlantUmlPreview.UpdateState(_vm.DisplayedSvg, _vm.ZoomPercent, _vm.CanvasBackdrop, _vm.ZoomFitNonce, _vm.PreviewReloadNonce);
            }
        }
        else
        {
            WelcomeStart.RefreshUI();
        }

        // Telemetry Bar
        if (!hasDoc)
        {
            TelemetryModeText.Text = "MODE:START";
            TelemetryHealthText.Text = "READY";
            TelemetryDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentBrush");
            TelemetryHealthText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            TelemetryMetricsText.Text = string.Empty;
        }
        else
        {
            TelemetryModeText.Text = _vm.IsCompareModeActive
                ? $"COMPARE:{_vm.CompareLens.WireValue().ToUpperInvariant()}"
                : _vm.DocumentMode switch
                {
                    DiagramDocumentMode.Bpmn => "MODE:BPMN-2.0",
                    DiagramDocumentMode.Mermaid => "MODE:MERMAID",
                    DiagramDocumentMode.Whiteboard => "MODE:DRAW.IO",
                    DiagramDocumentMode.SqlDdl => _vm.SqlWorkbenchMode == SqlWorkbenchViewMode.Console
                        ? "MODE:SQL:CONSOLE"
                        : (_vm.SqlDdlSyntax == SqlSchemaSyntax.Dbml ? "MODE:DBML" : $"MODE:SQL-{_vm.SqlDdlDialect.ShortLabel().ToUpperInvariant()}"),
                    DiagramDocumentMode.Markdown => "MODE:MARKDOWN",
                    DiagramDocumentMode.Swagger => "MODE:SWAGGER",
                    DiagramDocumentMode.JsonData => $"MODE:{_vm.JsonDataFlavor.BadgeLabel()}",
                    _ => "MODE:PLANTUML"
                };

            var modeMetric = _vm.DocumentMode switch
            {
                DiagramDocumentMode.Bpmn when _vm.BpmnElementCount > 0 => $"NODES:{_vm.BpmnElementCount}  |  ",
                DiagramDocumentMode.Whiteboard when _vm.WhiteboardElementCount > 0 => $"ITEMS:{_vm.WhiteboardElementCount}  |  ",
                DiagramDocumentMode.Swagger when _vm.SwaggerEndpointCount > 0 => $"ENDPOINTS:{_vm.SwaggerEndpointCount}  |  ",
                DiagramDocumentMode.Markdown when _vm.MarkdownWordCount > 0 => $"WORDS:{_vm.MarkdownWordCount}  |  ",
                DiagramDocumentMode.JsonData when _vm.JsonDataNodeCount > 0 => $"NODES:{_vm.JsonDataNodeCount}  |  ",
                _ => string.Empty
            };
            var pxDim = _vm.DiagramPixelWidth > 0 ? $"{_vm.DiagramPixelWidth}\u00D7{_vm.DiagramPixelHeight}px  |  " : string.Empty;
            TelemetryMetricsText.Text = $"{modeMetric}{pxDim}{_vm.RenderDurationMs}ms  |  {_vm.ZoomPercent}%  |  LN {_vm.CursorLine}:{_vm.CursorColumn} \u2022 {_vm.LineCount}L \u2022 UTF-8";

            if (_vm.IsRendering)
            {
                TelemetryHealthText.Text = "RENDERING";
                TelemetryDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentBrush");
                TelemetryHealthText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            }
            else if (_vm.EngineErrorMessage is not null)
            {
                TelemetryHealthText.Text = "ENGINE_ERR";
                TelemetryDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentDangerBrush");
                TelemetryHealthText.SetResourceReference(TextBlock.ForegroundProperty, "AccentDangerBrush");
            }
            else if (_vm.SyntaxError is { } tErr)
            {
                TelemetryHealthText.Text = $"SYNTAX_ERR L{tErr.Line}";
                TelemetryDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentAmberBrush");
                TelemetryHealthText.SetResourceReference(TextBlock.ForegroundProperty, "AccentAmberBrush");
            }
            else if (isBpmn && _vm.IsBpmnSimulationActive)
            {
                TelemetryHealthText.Text = "SIM:LIVE";
                TelemetryDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentNominalBrush");
                TelemetryHealthText.SetResourceReference(TextBlock.ForegroundProperty, "AccentNominalBrush");
            }
            else
            {
                TelemetryHealthText.Text = "NOMINAL";
                TelemetryDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentNominalBrush");
                TelemetryHealthText.SetResourceReference(TextBlock.ForegroundProperty, "AccentNominalBrush");
            }
        }

        if (_vm.IsGitRepository)
        {
            TelemetryGitButton.Visibility = Visibility.Visible;
            var bPrefix = _vm.GitSnapshot.IsDetachedHead ? $"⎇ @{_vm.GitSnapshot.BranchName}" : $"⎇ {_vm.GitSnapshot.BranchName}";
            var chCount = _vm.GitWorkingChangesCount;
            TelemetryGitText.Text = chCount > 0 ? $"{bPrefix} • {chCount}" : bPrefix;
            TelemetryGitText.SetResourceReference(TextBlock.ForegroundProperty,
                (_vm.SidebarTab == SidebarTab.Git && _vm.IsSidebarVisible) ? "AccentBrush" : (chCount > 0 ? "AccentAmberBrush" : "SecondaryTextBrush"));
        }
        else
        {
            TelemetryGitButton.Visibility = Visibility.Collapsed;
        }
        if (_vm.WorkspaceFolderPath is not null)
        {
            TelemetryLintButton.Visibility = Visibility.Visible;
            if (_vm.WorkspaceLintReport is { } lint)
            {
                if (lint.ErrorCount > 0)
                {
                    TelemetryLintText.Text = $"✖ {lint.ErrorCount}  ⚠ {lint.WarningCount}";
                    TelemetryLintText.SetResourceReference(TextBlock.ForegroundProperty, "AccentDangerBrush");
                }
                else if (lint.WarningCount > 0)
                {
                    TelemetryLintText.Text = $"⚠ {lint.WarningCount}";
                    TelemetryLintText.SetResourceReference(TextBlock.ForegroundProperty, "AccentAmberBrush");
                }
                else
                {
                    TelemetryLintText.Text = "✓ 0";
                    TelemetryLintText.SetResourceReference(TextBlock.ForegroundProperty, "AccentNominalBrush");
                }
            }
            else
            {
                TelemetryLintText.Text = "LINT";
                TelemetryLintText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            }
        }
        else
        {
            TelemetryLintButton.Visibility = Visibility.Collapsed;
        }
        TelemetryPathText.Text = _vm.TelemetryBufferPath;
        TelemetryThemeText.Text = _vm.AppearanceTheme.StatusBadgeLabel();

        // Menu check states + toggle button highlights
        MenuToggleSidebar.IsChecked = _vm.IsSidebarVisible;
        MenuToggleText.IsChecked = _vm.IsTextVisible;
        MenuToggleDiagram.IsChecked = _vm.IsDiagramVisible;
        MenuToggleParams.IsChecked = _vm.IsInspectorVisible;
        MenuDiagramPlacement.IsChecked = _vm.DiagramPlacement == DiagramPlacement.Below;
        MenuCycleTheme.Header = $"Cycle _Theme ({_vm.AppearanceTheme.DisplayName()})";

        SetToggleHighlight(PanePlacementBtn, _vm.DiagramPlacement == DiagramPlacement.Below);
        PanePlacementBtn.Content = _vm.DiagramPlacement == DiagramPlacement.Below ? "Below" : "Beside";
        SetToggleHighlight(PaneFilesBtn, _vm.IsSidebarVisible);
        SetToggleHighlight(PaneTextBtn, _vm.IsTextVisible);
        SetToggleHighlight(PaneDiagramBtn, _vm.IsDiagramVisible);
        SetToggleHighlight(PaneParamsBtn, _vm.IsInspectorVisible);
        SetToggleHighlight(PaneFullScreenBtn, fullScreen);
        ThemeToggleBtn.Content = _vm.AppearanceTheme.DisplayName();
        SetToggleHighlight(ThemeToggleBtn, _vm.AppearanceTheme != StudioAppearanceTheme.System);
        }
        finally
        {
            _isSyncingUi = false;
        }
    }

    private static void SetToggleHighlight(Button btn, bool active)
    {
        btn.SetResourceReference(Control.ForegroundProperty, active ? "AccentBrush" : "SecondaryTextBrush");
        btn.FontWeight = active ? FontWeights.Bold : FontWeights.Normal;
    }

    private void ApplyColumnVisibility()
    {
        bool hasDoc = _vm.HasActiveDocument;
        bool fullScreen = hasDoc && _vm.IsDiagramFullScreen;

        if (!_hasInitializedSplitWidths)
        {
            SidebarCol.Width = new GridLength(_vm.SidebarWidth);
            InspectorCol.Width = new GridLength(_vm.InspectorWidth);
            TextCol.Width = new GridLength(_vm.TextSplitRatio, GridUnitType.Star);
            DiagramCol.Width = new GridLength(1.0 - _vm.TextSplitRatio, GridUnitType.Star);
            TextRow.Height = new GridLength(_vm.VerticalSplitRatio, GridUnitType.Star);
            DiagramRow.Height = new GridLength(1.0 - _vm.VerticalSplitRatio, GridUnitType.Star);
            _hasInitializedSplitWidths = true;
        }

        if (!hasDoc)
        {
            bool s = _vm.IsSidebarVisible;
            bool showDb = s && _vm.SidebarTab == SidebarTab.Database;
            bool showSearch = s && _vm.SidebarTab == SidebarTab.Search;
            SidebarControl.Visibility = (s && !showDb && !showSearch) ? Visibility.Visible : Visibility.Collapsed;
            WorkspaceSearchSidebar.Visibility = showSearch ? Visibility.Visible : Visibility.Collapsed;
            DatabaseNavigator.Visibility = showDb ? Visibility.Visible : Visibility.Collapsed;
            SidebarCol.MinWidth = s ? 220 : 0;
            SidebarCol.Width = s ? new GridLength(_vm.SidebarWidth) : new GridLength(0);
            Splitter1.Visibility = s ? Visibility.Visible : Visibility.Collapsed;
            Splitter1Col.Width = s ? new GridLength(5) : new GridLength(0);

            WelcomeStart.Visibility = Visibility.Visible;
            EditorDiagramGrid.Visibility = Visibility.Collapsed;
            InspectorControl.Visibility = Visibility.Collapsed;
            Splitter3.Visibility = Visibility.Collapsed;

            CenterCol.MinWidth = 200;
            CenterCol.Width = new GridLength(1, GridUnitType.Star);
            Splitter3Col.Width = new GridLength(0);
            InspectorCol.MinWidth = 0;
            InspectorCol.Width = new GridLength(0);
            return;
        }

        WelcomeStart.Visibility = Visibility.Collapsed;

        bool sPane = !fullScreen && _vm.IsSidebarVisible;
        bool t = !fullScreen && _vm.IsTextVisible;
        bool d = fullScreen || _vm.IsDiagramVisible;
        bool p = !fullScreen && _vm.IsInspectorVisible;
        bool isSqlConsoleMode = _vm.DocumentMode == DiagramDocumentMode.SqlDdl && _vm.SqlWorkbenchMode == SqlWorkbenchViewMode.Console && !_vm.IsCompareModeActive;
        bool below = !fullScreen && (_vm.DiagramPlacement == DiagramPlacement.Below || isSqlConsoleMode);

        bool showDbNav = sPane && _vm.SidebarTab == SidebarTab.Database;
        bool showSearchNav = sPane && _vm.SidebarTab == SidebarTab.Search;
        SidebarControl.Visibility = (sPane && !showDbNav && !showSearchNav) ? Visibility.Visible : Visibility.Collapsed;
        WorkspaceSearchSidebar.Visibility = showSearchNav ? Visibility.Visible : Visibility.Collapsed;
        DatabaseNavigator.Visibility = showDbNav ? Visibility.Visible : Visibility.Collapsed;
        SidebarCol.MinWidth = sPane ? 220 : 0;
        SidebarCol.Width = sPane ? new GridLength(_vm.SidebarWidth) : new GridLength(0);
        bool showS1 = sPane && (t || d || p);
        Splitter1.Visibility = showS1 ? Visibility.Visible : Visibility.Collapsed;
        Splitter1Col.Width = showS1 ? new GridLength(5) : new GridLength(0);

        bool showCenter = t || d;
        EditorDiagramGrid.Visibility = showCenter ? Visibility.Visible : Visibility.Collapsed;
        CenterCol.MinWidth = showCenter ? 200 : 0;
        CenterCol.Width = showCenter ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

        EditorContainer.Visibility = t ? Visibility.Visible : Visibility.Collapsed;
        PreviewContainer.Visibility = d ? Visibility.Visible : Visibility.Collapsed;
        bool showS2 = t && d;
        Splitter2.Visibility = showS2 ? Visibility.Visible : Visibility.Collapsed;

        if (below)
        {
            Grid.SetColumn(EditorContainer, 0);
            Grid.SetRow(EditorContainer, 0);
            Grid.SetColumn(Splitter2, 0);
            Grid.SetRow(Splitter2, 1);
            Grid.SetColumn(PreviewContainer, 0);
            Grid.SetRow(PreviewContainer, 2);

            Splitter2.Width = double.NaN;
            Splitter2.Height = 5;
            Splitter2.ResizeDirection = GridResizeDirection.Rows;

            TextCol.MinWidth = showCenter ? 200 : 0;
            TextCol.Width = new GridLength(1, GridUnitType.Star);
            Splitter2Col.Width = new GridLength(0);
            DiagramCol.MinWidth = 0;
            DiagramCol.Width = new GridLength(0);

            TextRow.MinHeight = t ? 150 : 0;
            TextRow.Height = t
                ? (d ? new GridLength(_vm.VerticalSplitRatio, GridUnitType.Star) : new GridLength(1, GridUnitType.Star))
                : new GridLength(0);
            Splitter2Row.Height = showS2 ? new GridLength(5) : new GridLength(0);
            DiagramRow.MinHeight = d ? 150 : 0;
            DiagramRow.Height = d
                ? (t ? new GridLength(1.0 - _vm.VerticalSplitRatio, GridUnitType.Star) : new GridLength(1, GridUnitType.Star))
                : new GridLength(0);
        }
        else
        {
            Grid.SetColumn(EditorContainer, 0);
            Grid.SetRow(EditorContainer, 0);
            Grid.SetColumn(Splitter2, 1);
            Grid.SetRow(Splitter2, 0);
            Grid.SetColumn(PreviewContainer, 2);
            Grid.SetRow(PreviewContainer, 0);

            Splitter2.Width = 5;
            Splitter2.Height = double.NaN;
            Splitter2.ResizeDirection = GridResizeDirection.Columns;

            TextRow.MinHeight = 0;
            TextRow.Height = new GridLength(1, GridUnitType.Star);
            Splitter2Row.Height = new GridLength(0);
            DiagramRow.MinHeight = 0;
            DiagramRow.Height = new GridLength(0);

            TextCol.MinWidth = t ? 200 : 0;
            TextCol.Width = t
                ? (d ? new GridLength(_vm.TextSplitRatio, GridUnitType.Star) : new GridLength(1, GridUnitType.Star))
                : new GridLength(0);
            Splitter2Col.Width = showS2 ? new GridLength(5) : new GridLength(0);
            DiagramCol.MinWidth = d ? 200 : 0;
            DiagramCol.Width = d
                ? (t ? new GridLength(1.0 - _vm.TextSplitRatio, GridUnitType.Star) : new GridLength(1, GridUnitType.Star))
                : new GridLength(0);
        }

        bool showS3 = showCenter && p;
        Splitter3.Visibility = showS3 ? Visibility.Visible : Visibility.Collapsed;
        Splitter3Col.Width = showS3 ? new GridLength(5) : new GridLength(0);

        InspectorControl.Visibility = p ? Visibility.Visible : Visibility.Collapsed;
        InspectorCol.MinWidth = p ? 240 : 0;
        InspectorCol.Width = p ? new GridLength(_vm.InspectorWidth) : new GridLength(0);
    }

    private void OnSidebarSplitterDragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        if (SidebarCol.ActualWidth >= 220)
        {
            _vm.UpdateSplitLayout(sidebarWidth: SidebarCol.ActualWidth);
        }
    }

    private void OnEditorDiagramSplitterDragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        if (_vm.DiagramPlacement == DiagramPlacement.Below)
        {
            double total = TextRow.ActualHeight + DiagramRow.ActualHeight;
            if (total > 10)
            {
                _vm.UpdateSplitLayout(verticalSplitRatio: TextRow.ActualHeight / total);
            }
        }
        else
        {
            double total = TextCol.ActualWidth + DiagramCol.ActualWidth;
            if (total > 10)
            {
                _vm.UpdateSplitLayout(textSplitRatio: TextCol.ActualWidth / total);
            }
        }
    }

    private void OnInspectorSplitterDragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        if (InspectorCol.ActualWidth >= 240)
        {
            _vm.UpdateSplitLayout(inspectorWidth: InspectorCol.ActualWidth);
        }
    }

    private void RebuildBreadcrumbs()
    {
        BreadcrumbsHost.Items.Clear();
        for (int i = 0; i < _vm.ActiveFileBreadcrumbs.Count; i++)
        {
            if (i > 0)
            {
                var sep = new TextBlock
                {
                    Text = " / ",
                    FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
                    FontSize = 10.5,
                    VerticalAlignment = VerticalAlignment.Center
                };
                sep.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
                BreadcrumbsHost.Items.Add(sep);
            }

            var seg = _vm.ActiveFileBreadcrumbs[i];
            var btn = new Button
            {
                Content = seg.Name,
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
                FontSize = 11,
                FontWeight = seg.IsActiveFile ? FontWeights.SemiBold : FontWeights.Normal,
                Padding = new Thickness(4, 1, 4, 1)
            };
            btn.SetResourceReference(StyleProperty, "FlatIconButtonStyle");
            btn.SetResourceReference(Control.ForegroundProperty, seg.IsActiveFile ? "PrimaryTextBrush" : "SecondaryTextBrush");
            btn.Click += (_, _) => _vm.FocusBreadcrumbSegment(seg);
            BreadcrumbsHost.Items.Add(btn);
        }
    }

    private void OnFileDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;

        var first = paths[0];
        if (Directory.Exists(first))
        {
            _vm.OpenFolder(first);
        }
        else if (File.Exists(first) && _vm.ConfirmDiscardIfDirty())
        {
            _vm.OpenFile(first);
        }
    }

    // Menu & Toolbar Handlers
    private void OnTemplatesSubmenuOpened(object sender, RoutedEventArgs e)
    {
        TemplatesSubmenu.Items.Clear();
        foreach (var tpl in _vm.BuiltInTemplates)
        {
            var mi = new MenuItem { Header = tpl.Name };
            mi.Click += (_, _) => _vm.CreateFromTemplate(tpl);
            TemplatesSubmenu.Items.Add(mi);
        }
        var customs = _vm.CustomTemplates.ToList();
        if (customs.Count > 0)
        {
            TemplatesSubmenu.Items.Add(new Separator());
            foreach (var tpl in customs)
            {
                var mi = new MenuItem { Header = tpl.Name };
                mi.Click += (_, _) => _vm.CreateFromTemplate(tpl);
                TemplatesSubmenu.Items.Add(mi);
            }
        }
    }

    private void OnMenuNewClick(object sender, RoutedEventArgs e) => _vm.NewDocument();
    private void OnMenuNewWindowClick(object sender, RoutedEventArgs e) => _vm.RequestNewWindow();
    private void OnMenuOpenFolderInNewWindowClick(object sender, RoutedEventArgs e) => _vm.RequestOpenFolderInNewWindow(null);
    private void OnMenuManualClick(object sender, RoutedEventArgs e) => _vm.RequestOpenManual(null);
    private void OnMenuShortcutsClick(object sender, RoutedEventArgs e) => _vm.RequestOpenShortcuts();
    private void OnMenuCommandPaletteClick(object sender, RoutedEventArgs e) => _vm.RequestCommandPalette();
    private void OnMenuLintDiagnosticsClick(object sender, RoutedEventArgs e) => _vm.RequestLintDiagnostics();

    private void OnMarkdownFormatMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } && Enum.TryParse<MarkdownFormatAction>(tag, out var action))
            _vm.ApplyMarkdownFormat(action);
    }

    private void OnEditorUtilityMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } && Enum.TryParse<EditorTextUtilityAction>(tag, out var action))
            _vm.ApplyEditorUtility(action);
    }

    private void OnMenuCloseTabClick(object sender, RoutedEventArgs e) => _vm.CloseActiveTab();
    private void OnMenuCloseWindowClick(object sender, RoutedEventArgs e) => Close();
    private void OnMenuExportMdPdfClick(object sender, RoutedEventArgs e) => _vm.RequestExportMarkdownPdf();
    private void OnMenuExportMdHtmlClick(object sender, RoutedEventArgs e) => _vm.RequestExportMarkdownHtml();

    private async Task ExportMarkdownPdfWithDialogAsync()
    {
        var dlg = new SaveFileDialog
        {
            Title = "Export Markdown as PDF",
            FileName = $"{Path.GetFileNameWithoutExtension(_vm.CurrentFilePath ?? "document")}.pdf",
            Filter = "PDF Files (*.pdf)|*.pdf"
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            bool ok = await MarkdownPreview.ExportPdfAsync(dlg.FileName);
            _vm.ShowTransientStatus(ok ? $"Exported PDF: {Path.GetFileName(dlg.FileName)}" : "PDF export did not complete", isWarning: !ok);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "PDF Export Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async Task ExportMarkdownHtmlWithDialogAsync()
    {
        var dlg = new SaveFileDialog
        {
            Title = "Export Markdown as Standalone HTML",
            FileName = $"{Path.GetFileNameWithoutExtension(_vm.CurrentFilePath ?? "document")}.html",
            Filter = "HTML Files (*.html)|*.html"
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var title = Path.GetFileNameWithoutExtension(_vm.CurrentFilePath ?? "Document");
            var html = await MarkdownPreview.BuildStandaloneHtmlAsync(title);
            await File.WriteAllTextAsync(dlg.FileName, html, new System.Text.UTF8Encoding(false));
            _vm.ShowTransientStatus($"Exported HTML: {Path.GetFileName(dlg.FileName)}");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "HTML Export Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenManual(string? chapterId)
    {
        if (_manualWindow is { IsLoaded: true })
        {
            if (!string.IsNullOrEmpty(chapterId)) _manualWindow.SelectChapter(chapterId);
            _manualWindow.Activate();
            return;
        }
        _manualWindow = new ManualWindow(_vm, _vm.SharedRenderService, chapterId) { Owner = this };
        _manualWindow.Closed += (_, _) => _manualWindow = null;
        _manualWindow.Show();
    }

    private void OnRecentWorkspacesSubmenuOpened(object sender, RoutedEventArgs e)
    {
        RecentWorkspacesSubmenu.Items.Clear();
        var recents = _vm.RecentWorkspaces;
        if (recents.Count == 0)
        {
            RecentWorkspacesSubmenu.Items.Add(new MenuItem { Header = "(No recent workspaces)", IsEnabled = false });
            return;
        }
        foreach (var entry in recents)
        {
            var captured = entry.Path;
            var mi = new MenuItem { Header = $"{entry.Name}  —  {entry.Path}" };
            mi.Click += (_, _) => _vm.OpenFolder(captured);
            RecentWorkspacesSubmenu.Items.Add(mi);
        }
        RecentWorkspacesSubmenu.Items.Add(new Separator());
        var clearItem = new MenuItem { Header = "Clear Recent Workspaces" };
        clearItem.Click += (_, _) => _vm.ClearRecentWorkspaces();
        RecentWorkspacesSubmenu.Items.Add(clearItem);
    }
    private void OnMenuNewBlankClick(object sender, RoutedEventArgs e) => _vm.CreateBlankDiagram();
    private void OnMenuNewBlankBpmnClick(object sender, RoutedEventArgs e) => _vm.CreateBlankBpmnDiagram();
    private void OnMenuNewBlankMermaidClick(object sender, RoutedEventArgs e) => _vm.CreateBlankMermaidDiagram();
    private void OnMenuNewBlankWhiteboardClick(object sender, RoutedEventArgs e) => _vm.CreateBlankWhiteboardDiagram();
    private void OnOpenApiToPumlClick(object sender, RoutedEventArgs e) => _vm.ConvertActiveOpenApiToPlantUml();
    private void OnGitProvenanceClick(object sender, RoutedEventArgs e) => _vm.RequestOpenGitProvenance();
    private void OnPromoteSandboxClick(object sender, RoutedEventArgs e)
    {
        if (_vm.CurrentFilePath is { } p) _vm.RequestOpenPromoteSandbox(p);
    }
    private void OnDiffBaselineClick(object sender, RoutedEventArgs e) => _vm.CompareWithModuleBaseline();
    private void OnMenuNewBlankSqlDdlClick(object sender, RoutedEventArgs e) => _vm.CreateBlankSqlDdlDiagram();
    private void OnMenuNewBlankDbmlClick(object sender, RoutedEventArgs e) => _vm.CreateBlankDbmlDiagram();
    private void OnMenuNewBlankSqlConsoleClick(object sender, RoutedEventArgs e) => _vm.CreateBlankSqlConsole();
    private void OnMenuNewBlankJsonClick(object sender, RoutedEventArgs e) => _vm.CreateBlankJsonDocument();
    private void OnMenuNewBlankHttpClick(object sender, RoutedEventArgs e) => _vm.CreateBlankHttpDocument();
    private void OnMenuNewBlankMarkdownClick(object sender, RoutedEventArgs e) => _vm.CreateBlankMarkdownDocument();
    private void OnMenuImportEfClick(object sender, RoutedEventArgs e) => _vm.ImportEfMigrationsDialog();
    private void OnSqlRunStatementClick(object sender, RoutedEventArgs e) => _ = _vm.RunCurrentStatementInPgDockerAsync(explain: false);
    private void OnSqlExplainClick(object sender, RoutedEventArgs e) => _ = _vm.RunCurrentStatementInPgDockerAsync(explain: true);
    private void OnSqlRunScriptClick(object sender, RoutedEventArgs e) => _ = _vm.RunActiveSqlInPgDockerAsync(freshDatabase: false);
    private void OnSqlModeErClick(object sender, RoutedEventArgs e) => _vm.SqlWorkbenchMode = SqlWorkbenchViewMode.ErDiagram;
    private void OnSqlModeConsoleClick(object sender, RoutedEventArgs e) => _vm.SqlWorkbenchMode = SqlWorkbenchViewMode.Console;
    private void OnActivityDatabaseClick(object sender, RoutedEventArgs e) => _vm.ToggleActivityTab(SidebarTab.Database);
    private void OnSettingsClick(object sender, RoutedEventArgs e) => _vm.OpenSettings();
    private void OnMenuNewInFolderClick(object sender, RoutedEventArgs e) => _vm.CreateNewDiagramInFolder();
    private void OnMenuManageTemplatesClick(object sender, RoutedEventArgs e) => _vm.OpenTemplateManager();
    private void OnMenuOpenFileClick(object sender, RoutedEventArgs e) => _vm.OpenDocumentPanel();
    private void OnMenuQuickOpenClick(object sender, RoutedEventArgs e) => _vm.OpenQuickOpen();
    private void OnMenuOpenFolderClick(object sender, RoutedEventArgs e) => _vm.OpenFolderPanel();
    private void OnMenuNewFolderClick(object sender, RoutedEventArgs e) => _vm.PromptNewFolder();
    private void OnMenuCloseFolderClick(object sender, RoutedEventArgs e) => _vm.CloseWorkspaceFolder();
    private void OnMenuSaveClick(object sender, RoutedEventArgs e) => _vm.SaveDocument();
    private void OnMenuSaveAsClick(object sender, RoutedEventArgs e) => _vm.SaveDocumentAs();
    private void OnMenuSaveAllClick(object sender, RoutedEventArgs e) => _vm.SaveAllDocuments();
    private void OnMenuCopyJpegClick(object sender, RoutedEventArgs e) => _ = _vm.CopyJpegToClipboardAsync();
    private void OnMenuExportJpegClick(object sender, RoutedEventArgs e) => _vm.OpenExportJpegSheet();
    private void OnMenuExportPngClick(object sender, RoutedEventArgs e) => _ = _vm.ExportPngWithDialogAsync();
    private void OnMenuExportSvgClick(object sender, RoutedEventArgs e) => _ = _vm.ExportSvgWithDialogAsync();
    private void OnMenuExitClick(object sender, RoutedEventArgs e) => Close();

    private void OnToggleSidebarClick(object sender, RoutedEventArgs e) => _vm.ToggleSidebarPane();
    private void OnToggleTextClick(object sender, RoutedEventArgs e) => _vm.ToggleTextPane();
    private void OnToggleDiagramClick(object sender, RoutedEventArgs e) => _vm.ToggleDiagramPane();
    private void OnToggleParamsClick(object sender, RoutedEventArgs e) => _vm.ToggleParamsPane();
    private void OnTogglePlacementClick(object sender, RoutedEventArgs e) => _vm.ToggleDiagramPlacement();
    private void OnToggleFullScreenClick(object sender, RoutedEventArgs e) => _vm.ToggleDiagramFullScreen();
    private void OnActivityFilesClick(object sender, RoutedEventArgs e) => _vm.ToggleActivityTab(SidebarTab.Files);
    private void OnEditUndoClick(object sender, RoutedEventArgs e) => CodeEditor.Undo();
    private void OnEditRedoClick(object sender, RoutedEventArgs e) => CodeEditor.Redo();
    private void OnEditCutClick(object sender, RoutedEventArgs e) => CodeEditor.Cut();
    private void OnEditCopyClick(object sender, RoutedEventArgs e) => CodeEditor.Copy();
    private void OnEditPasteClick(object sender, RoutedEventArgs e) => CodeEditor.Paste();
    private void OnEditSelectAllClick(object sender, RoutedEventArgs e) => CodeEditor.SelectAll();
    private void OnEditFindClick(object sender, RoutedEventArgs e) => CodeEditor.OpenFind(showReplace: false);
    private void OnEditReplaceClick(object sender, RoutedEventArgs e) => CodeEditor.OpenFind(showReplace: true);
    private void OnEditFindNextClick(object sender, RoutedEventArgs e) => CodeEditor.FindNext();
    private void OnEditFindPrevClick(object sender, RoutedEventArgs e) => CodeEditor.FindPrevious();
    private void OnEditFindInWorkspaceClick(object sender, RoutedEventArgs e) => _vm.ShowWorkspaceSearchSidebar();

    private void OnActivitySearchClick(object sender, RoutedEventArgs e) => _vm.ShowWorkspaceSearchSidebar();
    private void OnActivityGitClick(object sender, RoutedEventArgs e) => _vm.ToggleActivityTab(SidebarTab.Git);
    private void OnGitRefreshClick(object sender, RoutedEventArgs e) => _vm.RefreshGitStatus();
    private void OnGitStageAllClick(object sender, RoutedEventArgs e) => _vm.GitStageAll();
    private void OnGitCommitPushClick(object sender, RoutedEventArgs e)
    {
        if (_vm.CanGitCommit)
        {
            _vm.GitCommit(andPush: true);
        }
        else
        {
            _vm.ShowGitSidebarTab();
            _vm.ShowTransientStatus("Enter a commit message in Source Control");
        }
    }
    private void OnGitPushClick(object sender, RoutedEventArgs e) => _vm.GitPush();
    private void OnGitPullClick(object sender, RoutedEventArgs e) => _vm.GitPull();
    private void OnGitFetchClick(object sender, RoutedEventArgs e) => _vm.GitFetch();
    private void OnGitNewBranchClick(object sender, RoutedEventArgs e) => _vm.PromptGitNewBranch();
    private void OnToggleThemeClick(object sender, RoutedEventArgs e) => _vm.ToggleAppearanceTheme();
    private void OnLocateActiveClick(object sender, RoutedEventArgs e) => _vm.LocateActiveFileInSidebar();
    private void OnNavigateBackClick(object sender, RoutedEventArgs e) => _vm.NavigateBack();
    private void OnNavigateForwardClick(object sender, RoutedEventArgs e) => _vm.NavigateForward();
    private void OnDismissCallNavErrorClick(object sender, RoutedEventArgs e) => _vm.DismissCallActivityNavigationError();
    private void OnCallNavErrorActionClick(object sender, RoutedEventArgs e)
    {
        if (_vm.CallActivityNavigationError is not { } err) return;
        if (err.NeedsWorkspaceFolder)
        {
            _vm.OpenFolderPanel();
        }
        else if (!string.IsNullOrEmpty(err.SourceElementId) && _vm.ResolveBpmnElementLine(err.SourceElementId) is int line)
        {
            _vm.NavigateToSourceLine(line, err.SourceElementId);
        }
    }

    private void OnZoomInClick(object sender, RoutedEventArgs e) => _vm.ZoomIn();
    private void OnZoomOutClick(object sender, RoutedEventArgs e) => _vm.ZoomOut();
    private void OnResetZoomClick(object sender, RoutedEventArgs e) => _vm.ResetZoom();
    private void OnZoomFitClick(object sender, RoutedEventArgs e) => _vm.ZoomToFit();
    private void OnToggleSimClick(object sender, RoutedEventArgs e) => _vm.ToggleBpmnSimulation();
    private void OnResetSimClick(object sender, RoutedEventArgs e) => _vm.ResetBpmnSimulation();
    private void OnRenderStatusClick(object sender, RoutedEventArgs e) => _vm.JumpToSyntaxErrorLine();
    private void OnJumpToErrorClick(object sender, RoutedEventArgs e) => _vm.JumpToSyntaxErrorLine();
    private void OnToggleErrorViewClick(object sender, RoutedEventArgs e) => _vm.ShowRawErrorDiagram = !_vm.ShowRawErrorDiagram;

    private void OnBackdropChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSyncingUi || _vm is null) return;
        if (BackdropCombo.SelectedIndex >= 0 && BackdropCombo.SelectedIndex <= 2)
        {
            _vm.CanvasBackdrop = (CanvasBackdrop)BackdropCombo.SelectedIndex;
        }
    }

    private void OnExportMoreClick(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        if (_vm.DocumentMode == DiagramDocumentMode.Markdown)
        {
            var pdf = new MenuItem { Header = "Export Markdown as PDF\u2026" };
            pdf.Click += (_, _) => _vm.RequestExportMarkdownPdf();
            menu.Items.Add(pdf);
            var html = new MenuItem { Header = "Export Markdown as Standalone HTML\u2026" };
            html.Click += (_, _) => _vm.RequestExportMarkdownHtml();
            menu.Items.Add(html);
        }
        else
        {
            var copy = new MenuItem { Header = "Copy High-Res JPEG to Clipboard" };
            copy.Click += (_, _) => _ = _vm.CopyJpegToClipboardAsync();
            menu.Items.Add(copy);
            menu.Items.Add(new Separator());
            var jpeg = new MenuItem { Header = "Export High-Res JPEG\u2026" };
            jpeg.Click += (_, _) => _vm.OpenExportJpegSheet();
            menu.Items.Add(jpeg);
            var png = new MenuItem { Header = "Export PNG (2\u00D7)\u2026" };
            png.Click += (_, _) => _ = _vm.ExportPngWithDialogAsync();
            menu.Items.Add(png);
            var svg = new MenuItem { Header = "Export Vector SVG\u2026" };
            svg.Click += (_, _) => _ = _vm.ExportSvgWithDialogAsync();
            menu.Items.Add(svg);
        }

        menu.PlacementTarget = ExportMoreButton;
        menu.IsOpen = true;
    }

    private void OnAboutClick(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            this,
            "Topograph 2.0.0\nSystems & Process Drafting Workbench for PlantUML, BPMN 2.0, Mermaid 11, Whiteboard, SQL DDL/DBML, Markdown, OpenAPI/Swagger, and JSON/YAML/HTTP — with local MCP Server support.\n\nRequires Java (OpenJDK 17+), Graphviz, and Microsoft Edge WebView2 Runtime.",
            "About Topograph",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    // Compare Mode Handlers
    private void OnCompareWithFileClick(object sender, RoutedEventArgs e) => _vm.OpenCompareFilePanel();
    private void OnCompareGitHeadClick(object sender, RoutedEventArgs e) => _vm.CompareActiveWithGitHead();
    private void OnToggleGitSidebarClick(object sender, RoutedEventArgs e) => _vm.ToggleGitSidebarFromStatusBar();
    private void OnCompareSavedClick(object sender, RoutedEventArgs e) => _vm.StartCompareWithSavedOnDisk();
    private void OnComparePastedClick(object sender, RoutedEventArgs e) => _vm.OpenCompareSnapshotDialog();
    private void OnCaptureCompareSnapshotClick(object sender, RoutedEventArgs e) => _vm.CaptureSnapshotAndCompare();
    private void OnExitCompareClick(object sender, RoutedEventArgs e) => _vm.ExitCompareMode();
    private void OnSwapCompareClick(object sender, RoutedEventArgs e) => _vm.SwapCompareSides();
    private void OnLensDiffClick(object sender, RoutedEventArgs e) => _vm.CompareLens = CompareLens.Diff;
    private void OnLensOnionClick(object sender, RoutedEventArgs e) => _vm.CompareLens = CompareLens.Onion;
    private void OnLensSwipeClick(object sender, RoutedEventArgs e) => _vm.CompareLens = CompareLens.Swipe;
    private void OnLensSplitClick(object sender, RoutedEventArgs e) => _vm.CompareLens = CompareLens.Split;
    private void OnOnionOpacityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isSyncingUi || _vm is null) return;
        _vm.CompareOnionOpacity = e.NewValue;
    }

    private void OnContextOpacityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isSyncingUi || _vm is null) return;
        _vm.CompareContextOpacity = e.NewValue;
    }

    private void OnAutoAlignChanged(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || _vm is null) return;
        _vm.CompareAutoAlign = CompareAutoAlignCheck.IsChecked == true;
    }
    private void OnBlinkBaseClick(object sender, RoutedEventArgs e) => _vm.IsCompareBlinkingBase = !_vm.IsCompareBlinkingBase;
    private void OnTogglePlantUmlStrategyClick(object sender, RoutedEventArgs e) => _vm.SetComparePreferUnifiedPlantUml(!_vm.ComparePreferUnifiedPlantUml);

    private void OnCompareToolbarClick(object sender, RoutedEventArgs e) => ShowCompareSourceMenu(CompareToolbarButton);
    private void OnCompareBaseMenuClick(object sender, RoutedEventArgs e) => ShowCompareSourceMenu(CompareBaseButton);

    private void ShowCompareSourceMenu(FrameworkElement target)
    {
        var menu = new ContextMenu();
        var fileItem = new MenuItem { Header = "Compare with File\u2026 (Ctrl+Alt+Shift+D)" };
        fileItem.Click += (_, _) => _vm.OpenCompareFilePanel();
        menu.Items.Add(fileItem);

        var gitItem = new MenuItem { Header = "Compare with Git HEAD (Ctrl+Alt+D)", IsEnabled = _vm.CanCompareActiveWithGitHead };
        gitItem.Click += (_, _) => _vm.CompareActiveWithGitHead();
        menu.Items.Add(gitItem);

        var savedItem = new MenuItem { Header = "Compare Unsaved vs. Saved on Disk", IsEnabled = _vm.CanCompareSavedOnDisk };
        savedItem.Click += (_, _) => _vm.StartCompareWithSavedOnDisk();
        menu.Items.Add(savedItem);

        var pasteItem = new MenuItem { Header = "Compare with Pasted Code\u2026" };
        pasteItem.Click += (_, _) => _vm.OpenCompareSnapshotDialog();
        menu.Items.Add(pasteItem);

        if (_vm.DocumentMode == DiagramDocumentMode.SqlDdl)
        {
            menu.Items.Add(new Separator());
            var pgDiffItem = new MenuItem { Header = "Diff vs. Live PostgreSQL DB" };
            pgDiffItem.Click += async (_, _) => await _vm.DiffActiveSqlAgainstPgDatabaseAsync();
            menu.Items.Add(pgDiffItem);
        }

        var snapItem = new MenuItem { Header = "Capture Snapshot as Base" };
        snapItem.Click += (_, _) => _vm.CaptureSnapshotAndCompare();
        menu.Items.Add(snapItem);

        if (_vm.IsCompareModeActive)
        {
            menu.Items.Add(new Separator());
            var swapItem = new MenuItem { Header = "Swap Base \u2194 Target" };
            swapItem.Click += (_, _) => _vm.SwapCompareSides();
            menu.Items.Add(swapItem);

            var exitItem = new MenuItem { Header = "Exit Compare Mode" };
            exitItem.Click += (_, _) => _vm.ExitCompareMode();
            menu.Items.Add(exitItem);
        }

        menu.PlacementTarget = target;
        menu.IsOpen = true;
    }
}
