using System.IO;
using System.Text;
using System.Windows;
using Topograph.Core;

namespace Topograph.App.ViewModels;

public sealed partial class StudioViewModel
{
    private WorkspaceLintReport? _workspaceLintReport;
    private bool _isLintingWorkspace;
    private MarkdownFormatAction? _pendingMarkdownFormatAction;
    private Guid _markdownFormatNonce;

    public event Action? OpenCommandPaletteRequested;
    public event Action? OpenLintDiagnosticsRequested;
    public event Action<MarkdownFormatAction>? ApplyMarkdownFormatRequested;
    public event Action<EditorTextUtilityAction>? ApplyEditorUtilityRequested;
    public event Action? ExportMarkdownPdfRequested;
    public event Action? ExportMarkdownHtmlRequested;

    public WorkspaceLintReport? WorkspaceLintReport => _workspaceLintReport;
    public bool IsLintingWorkspace => _isLintingWorkspace;
    public MarkdownFormatAction? PendingMarkdownFormatAction => _pendingMarkdownFormatAction;
    public Guid MarkdownFormatNonce => _markdownFormatNonce;

    public void RequestCommandPalette() => OpenCommandPaletteRequested?.Invoke();
    public void RequestLintDiagnostics()
    {
        OpenLintDiagnosticsRequested?.Invoke();
        if (_workspaceLintReport is null && _workspaceFolderPath is not null)
            RunWorkspaceLint(silent: true);
    }

    public void ApplyMarkdownFormat(MarkdownFormatAction action)
    {
        if (!_hasActiveDocument || _documentMode != DiagramDocumentMode.Markdown)
        {
            ShowTransientStatus("Markdown formatting tools are available in Markdown files");
            return;
        }
        if (_isDiagramFullScreen)
        {
            _isDiagramFullScreen = false;
            OnPropertyChanged(nameof(IsDiagramFullScreen));
        }
        if (!_isTextVisible)
        {
            _isTextVisible = true;
            OnPropertyChanged(nameof(IsTextVisible));
        }
        _pendingMarkdownFormatAction = action;
        _markdownFormatNonce = Guid.NewGuid();
        ApplyMarkdownFormatRequested?.Invoke(action);
    }

    public void ApplyEditorUtility(EditorTextUtilityAction action)
    {
        if (!_hasActiveDocument) return;
        if (_isDiagramFullScreen)
        {
            _isDiagramFullScreen = false;
            OnPropertyChanged(nameof(IsDiagramFullScreen));
        }
        if (!_isTextVisible)
        {
            _isTextVisible = true;
            OnPropertyChanged(nameof(IsTextVisible));
        }
        ApplyEditorUtilityRequested?.Invoke(action);
    }

    public void RequestExportMarkdownPdf()
    {
        if (_documentMode != DiagramDocumentMode.Markdown) return;
        ExportMarkdownPdfRequested?.Invoke();
    }

    public void RequestExportMarkdownHtml()
    {
        if (_documentMode != DiagramDocumentMode.Markdown) return;
        ExportMarkdownHtmlRequested?.Invoke();
    }

    public void RunWorkspaceLint(bool silent = false)
    {
        var rootPath = _workspaceFolderPath;
        var scan = _workspaceScanResult;
        if (string.IsNullOrEmpty(rootPath) || scan is null)
        {
            _workspaceLintReport = null;
            OnPropertyChanged(nameof(WorkspaceLintReport));
            return;
        }

        var (cfg, _) = TopographLintConfig.Load(rootPath);
        var files = WorkspaceLintEngine.CollectFiles(scan.RootNode, cfg.IgnoredPaths);
        var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in _unsavedBuffers)
            overrides[kv.Key] = kv.Value.Content;
        if (_currentFilePath is not null && _isDirty)
            overrides[WorkspaceScanner.CanonicalPath(_currentFilePath)] = _sourceCode;

        _isLintingWorkspace = true;
        OnPropertyChanged(nameof(IsLintingWorkspace));

        _ = Task.Run(() =>
        {
            var report = WorkspaceLintEngine.LintWorkspace(rootPath, files, overrides, cfg);
            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                _workspaceLintReport = report;
                _isLintingWorkspace = false;
                OnPropertyChanged(nameof(WorkspaceLintReport));
                OnPropertyChanged(nameof(IsLintingWorkspace));
                if (!silent)
                {
                    ShowTransientStatus($"Lint: {report.ErrorCount} error(s), {report.WarningCount} warning(s) across {report.ScannedFileCount} file(s)");
                }
            });
        });
    }

    public void OpenLintIssue(WorkspaceLintIssue issue)
    {
        if (!File.Exists(issue.FilePath))
        {
            ShowTransientStatus($"File no longer exists: {issue.RelativePath}", isWarning: true);
            return;
        }
        var canonical = WorkspaceScanner.CanonicalPath(issue.FilePath);
        if (ActiveDocumentIdentity != canonical)
        {
            OpenFile(issue.FilePath, asPreview: true);
        }
        if (_isDiagramFullScreen)
        {
            _isDiagramFullScreen = false;
            OnPropertyChanged(nameof(IsDiagramFullScreen));
        }
        if (!_isTextVisible)
        {
            _isTextVisible = true;
            OnPropertyChanged(nameof(IsTextVisible));
        }
        int line = Math.Max(1, issue.Line);
        Application.Current?.Dispatcher.BeginInvoke(() => JumpToLineRequested?.Invoke(line));
    }

    public void CreateOrOpenTopographConfig()
    {
        if (string.IsNullOrEmpty(_workspaceFolderPath))
        {
            ShowTransientStatus("Open a workspace folder first to configure .topograph.json", isWarning: true);
            return;
        }
        var cfgPath = Path.Combine(_workspaceFolderPath, TopographLintConfig.ConfigFilename);
        if (!File.Exists(cfgPath))
        {
            try
            {
                File.WriteAllText(cfgPath, TopographLintConfig.SampleConfigJson, new UTF8Encoding(false));
                RefreshWorkspaceTree(silent: true);
                ShowTransientStatus("Created .topograph.json");
            }
            catch (Exception ex)
            {
                ErrorAlertRequested?.Invoke("Could Not Create .topograph.json", ex.Message);
                return;
            }
        }
        OpenFile(cfgPath);
    }
}
