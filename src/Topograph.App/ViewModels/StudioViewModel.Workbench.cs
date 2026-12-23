using System.IO;
using Topograph.Core;

namespace Topograph.App.ViewModels;

public enum WorkspaceScopeFilter
{
    All,
    Canonical,
    Sandbox
}

public static class WorkspaceScopeFilterExtensions
{
    public static string DisplayName(this WorkspaceScopeFilter filter) => filter switch
    {
        WorkspaceScopeFilter.All => "All",
        WorkspaceScopeFilter.Canonical => "Main",
        WorkspaceScopeFilter.Sandbox => "Sandbox",
        _ => "All"
    };
}

public sealed record PendingPromotionItem(
    string SourcePath,
    string SourceCanonical,
    string SourceRelative,
    string DestinationRelative,
    string ModuleName,
    bool ReplacesExisting);

public sealed partial class StudioViewModel
{
    private TopographLintConfig _workspaceLintConfig = new();
    private List<string> _pinnedFilePaths = [];
    private WorkspaceScopeFilter _explorerScopeFilter = WorkspaceScopeFilter.All;
    private GitFileProvenance? _activeFileProvenance;
    private bool _isLoadingFileProvenance;
    private string _impactGraphJson = "{\"nodes\":[],\"edges\":[]}";

    public event Action<string>? OpenPromoteSandboxRequested;
    public event Action? OpenGitProvenanceRequested;
    public event Action? OpenImpactMapRequested;

    public TopographLintConfig WorkspaceLintConfig => _workspaceLintConfig;
    public IReadOnlyList<string> PinnedFilePaths => _pinnedFilePaths;
    public GitFileProvenance? ActiveFileProvenance => _activeFileProvenance;
    public bool IsLoadingFileProvenance => _isLoadingFileProvenance;
    public string ImpactGraphJson => _impactGraphJson;

    public WorkspaceScopeFilter ExplorerScopeFilter
    {
        get => _explorerScopeFilter;
        set
        {
            if (SetProperty(ref _explorerScopeFilter, value))
            {
                RebuildVisibleTree();
            }
        }
    }

    public void ReloadWorkbenchMetadata()
    {
        if (string.IsNullOrEmpty(_workspaceFolderPath))
        {
            _workspaceLintConfig = new TopographLintConfig();
            _pinnedFilePaths = [];
        }
        else
        {
            (_workspaceLintConfig, _) = TopographLintConfig.Load(_workspaceFolderPath);
            _pinnedFilePaths = PinnedFilesStore.LoadPinnedPaths(_workspaceFolderPath);
        }
        OnPropertyChanged(nameof(WorkspaceLintConfig));
        OnPropertyChanged(nameof(PinnedFilePaths));
        OnPropertyChanged(nameof(CanCompareActiveWithModuleBaseline));
    }

    public bool IsPinned(string fileOrCanonicalPath)
    {
        var canon = WorkspaceScanner.CanonicalPath(fileOrCanonicalPath);
        return _pinnedFilePaths.Any(p => string.Equals(WorkspaceScanner.CanonicalPath(p), canon, StringComparison.OrdinalIgnoreCase));
    }

    public void TogglePinned(string filePath)
    {
        if (string.IsNullOrEmpty(_workspaceFolderPath)) return;
        _pinnedFilePaths = PinnedFilesStore.TogglePin(_workspaceFolderPath, filePath);
        OnPropertyChanged(nameof(PinnedFilePaths));
        ShowTransientStatus(IsPinned(filePath) ? $"Pinned {Path.GetFileName(filePath)}" : $"Unpinned {Path.GetFileName(filePath)}");
    }

    public WorkspaceRole WorkspaceRoleFor(string filePath)
    {
        if (string.IsNullOrEmpty(_workspaceFolderPath)) return new WorkspaceRole(WorkspaceRoleKind.Root);
        return WorkspaceTopology.GetRole(filePath, _workspaceFolderPath, _workspaceLintConfig);
    }

    public bool IsSandboxFile(string filePath) => WorkspaceRoleFor(filePath).IsSandbox;

    public WorkspaceCounterpart? SandboxCounterpart(string filePath)
    {
        if (string.IsNullOrEmpty(_workspaceFolderPath)) return null;
        return WorkspaceTopology.GetCounterpart(filePath, _workspaceFolderPath, _workspaceLintConfig);
    }

    public bool ContainsMatchingScopeDescendant(FileTreeNode node, WorkspaceScopeFilter scope)
    {
        if (scope == WorkspaceScopeFilter.All || string.IsNullOrEmpty(_workspaceFolderPath)) return true;
        foreach (var child in node.Children)
        {
            if (child.IsDirectory)
            {
                if (ContainsMatchingScopeDescendant(child, scope)) return true;
            }
            else
            {
                bool isSandbox = IsSandboxFile(child.FullPath);
                if (scope == WorkspaceScopeFilter.Sandbox && isSandbox) return true;
                if (scope == WorkspaceScopeFilter.Canonical && !isSandbox) return true;
            }
        }
        return false;
    }

    public bool CanCompareActiveWithModuleBaseline
    {
        get
        {
            if (string.IsNullOrEmpty(_currentFilePath) || !_documentMode.SupportsCompareMode()) return false;
            var cp = SandboxCounterpart(_currentFilePath);
            return cp is { IsSandboxToCanonical: true, Exists: true };
        }
    }

    public void CompareWithModuleBaseline(string? sandboxPath = null)
    {
        var targetPath = sandboxPath ?? _currentFilePath;
        if (string.IsNullOrEmpty(targetPath)) return;
        var cp = SandboxCounterpart(targetPath);
        if (cp is null || !cp.IsSandboxToCanonical || !cp.Exists)
        {
            ShowTransientStatus("No parent module baseline found for this sandbox file", isWarning: true);
            return;
        }

        string targetContent;
        if (_currentFilePath is not null &&
            string.Equals(WorkspaceScanner.CanonicalPath(targetPath), WorkspaceScanner.CanonicalPath(_currentFilePath), StringComparison.OrdinalIgnoreCase))
        {
            targetContent = _sourceCode;
        }
        else
        {
            try { targetContent = File.ReadAllText(targetPath); }
            catch (Exception ex) { ShowTransientStatus($"Could not read sandbox file: {ex.Message}", isWarning: true); return; }
        }

        string baseContent;
        try { baseContent = File.ReadAllText(cp.FullPath); }
        catch (Exception ex) { ShowTransientStatus($"Could not read baseline {cp.RelativePath}: {ex.Message}", isWarning: true); return; }

        EnterCompareMode(
            new CompareSideDescriptor(CompareSourceKind.File, $"{cp.RelativePath} (Main)", cp.FullPath, WorkspaceScanner.CanonicalPath(cp.FullPath)),
            new CompareSideDescriptor(CompareSourceKind.File, $"{Path.GetFileName(targetPath)} (Sandbox)", targetPath, WorkspaceScanner.CanonicalPath(targetPath)),
            baseContent,
            targetContent,
            cp.FullPath,
            targetPath);
    }

    public bool CanPromoteToModule(string filePath)
    {
        if (string.IsNullOrEmpty(_workspaceFolderPath)) return false;
        return WorkspaceRoleFor(filePath).Kind == WorkspaceRoleKind.ModuleSandbox;
    }

    public void RequestOpenPromoteSandbox(string filePath)
    {
        if (!CanPromoteToModule(filePath))
        {
            ShowTransientStatus($"Only files inside <module>/{_workspaceLintConfig.SandboxFolderName}/ can be promoted", isWarning: true);
            return;
        }
        OpenPromoteSandboxRequested?.Invoke(filePath);
    }

    public List<PendingPromotionItem> BuildPendingPromotionItems(IReadOnlyList<string> filePaths)
    {
        var items = new List<PendingPromotionItem>();
        if (string.IsNullOrEmpty(_workspaceFolderPath)) return items;

        foreach (var raw in filePaths)
        {
            var full = Path.GetFullPath(raw);
            var role = WorkspaceRoleFor(full);
            if (role.Kind != WorkspaceRoleKind.ModuleSandbox || string.IsNullOrEmpty(role.ModuleName)) continue;
            var cp = SandboxCounterpart(full);
            if (cp is null || !cp.IsSandboxToCanonical) continue;
            var srcRel = RelativeWorkspacePath(full);
            items.Add(new PendingPromotionItem(
                full,
                WorkspaceScanner.CanonicalPath(full),
                srcRel,
                cp.RelativePath,
                role.ModuleName,
                cp.Exists));
        }
        return items;
    }

    public (bool Succeeded, string? ErrorMessage, GitPromotionResult? Result) ExecutePromotion(
        IReadOnlyList<PendingPromotionItem> items,
        string? summary,
        bool createGitCommit)
    {
        if (string.IsNullOrEmpty(_workspaceFolderPath) || items.Count == 0)
            return (false, "No sandbox files selected for promotion.", null);

        var pendingCanon = new HashSet<string>(items.Select(i => i.SourceCanonical), StringComparer.OrdinalIgnoreCase);
        if (_currentFilePath is not null && pendingCanon.Contains(WorkspaceScanner.CanonicalPath(_currentFilePath)) && _isDirty)
        {
            if (!SaveDocument()) return (false, "Failed to save active sandbox file before promotion.", null);
        }

        try
        {
            var result = GitService.PromoteSandboxFiles(
                items.Select(i => i.SourcePath).ToList(),
                _workspaceFolderPath,
                _workspaceLintConfig.SandboxFolderName,
                summary,
                createGitCommit && IsGitRepository);

            RefreshWorkspaceTree(silent: true);
            if (result.PromotedFiles.Count > 0)
            {
                OpenFile(result.PromotedFiles[0].DestinationPath, asPreview: false);
            }

            if (!string.IsNullOrEmpty(result.CommitShortHash))
                ShowTransientStatus($"Promoted & committed ({result.CommitShortHash})");
            else
                ShowTransientStatus($"Promoted {result.PromotedFiles.Count} file(s) to module");

            return (true, null, result);
        }
        catch (Exception ex)
        {
            return (false, ex.Message, null);
        }
    }

    public GitFileLastCommit? ActiveFileLastCommit
    {
        get
        {
            if (string.IsNullOrEmpty(_currentFilePath)) return null;
            return FileLastCommitForCanonicalPath(WorkspaceScanner.CanonicalPath(_currentFilePath));
        }
    }

    public void RequestOpenGitProvenance()
    {
        if (!IsGitRepository || string.IsNullOrEmpty(_currentFilePath)) return;
        OpenGitProvenanceRequested?.Invoke();
    }

    public async Task LoadActiveFileProvenanceAsync()
    {
        var repoRoot = GitSnapshot.RepoRootPath;
        var filePath = _currentFilePath;
        if (!IsGitRepository || string.IsNullOrEmpty(repoRoot) || string.IsNullOrEmpty(filePath))
        {
            _activeFileProvenance = null;
            OnPropertyChanged(nameof(ActiveFileProvenance));
            return;
        }

        _isLoadingFileProvenance = true;
        OnPropertyChanged(nameof(IsLoadingFileProvenance));
        try
        {
            var prov = await Task.Run(() => GitService.FileProvenance(filePath, repoRoot, maxCommits: 20));
            _activeFileProvenance = prov;
        }
        catch
        {
            _activeFileProvenance = null;
        }
        finally
        {
            _isLoadingFileProvenance = false;
            OnPropertyChanged(nameof(ActiveFileProvenance));
            OnPropertyChanged(nameof(IsLoadingFileProvenance));
        }
    }

    public void ApplyWorkspaceDesignCodeToActive()
    {
        if (_documentMode != DiagramDocumentMode.PlantUML) return;
        var tplPath = WorkspaceTopology.ResolveDesignCodeTemplate(_sourceCode, _workspaceFolderPath, _workspaceLintConfig);
        if (tplPath is null)
        {
            ShowTransientStatus("No matching design-code template found (configure designCodePath in .topograph.json)", isWarning: true);
            return;
        }
        string tplSource;
        try { tplSource = File.ReadAllText(tplPath); }
        catch (Exception ex) { ShowTransientStatus($"Could not read design-code template: {ex.Message}", isWarning: true); return; }

        var updated = DiagramParamsSyncEngine.ApplyDesignCode(tplSource, _sourceCode);
        if (!string.Equals(updated, _sourceCode, StringComparison.Ordinal))
        {
            UpdateCodeFromEditor(updated);
            ShowTransientStatus($"Applied design code from {Path.GetFileName(tplPath)}");
        }
        else
        {
            ShowTransientStatus($"Diagram already matches {Path.GetFileName(tplPath)}");
        }
    }

    public void CopyStandalonePlantUml()
    {
        if (_documentMode != DiagramDocumentMode.PlantUML) return;
        var warnings = new List<string>();
        if (WorkspaceLintEngine.RequiresSmetanaLayout(_sourceCode) && !WorkspaceLintEngine.HasSmetanaPragma(_sourceCode))
            warnings.Add("missing !pragma layout smetana");
        if (_sourceCode.Split('\n').Any(l => l.TrimStart().StartsWith("!include ", StringComparison.OrdinalIgnoreCase) && !l.Contains('<')))
            warnings.Add("contains external !include");

        CopyTextWithStatus(_sourceCode, "standalone PlantUML");
        if (warnings.Count > 0)
            ShowTransientStatus($"Copied PlantUML (warning: {string.Join(", ", warnings)})", isWarning: true);
    }

    public void RequestOpenImpactMap()
    {
        if (string.IsNullOrEmpty(_workspaceFolderPath))
        {
            ShowTransientStatus("Open a workspace folder to view the Impact Map", isWarning: true);
            return;
        }
        OpenImpactMapRequested?.Invoke();
    }

    public async Task RefreshImpactMapAsync()
    {
        var wsPath = _workspaceFolderPath;
        if (string.IsNullOrEmpty(wsPath)) return;
        var cfg = _workspaceLintConfig;
        try
        {
            var json = await Task.Run(() => WorkspaceImpactEngine.BuildGraph(wsPath, overrideConfig: cfg).ToJsonString());
            _impactGraphJson = json;
            OnPropertyChanged(nameof(ImpactGraphJson));
        }
        catch (Exception ex)
        {
            ShowTransientStatus($"Impact map failed: {ex.Message}", isWarning: true);
        }
    }

    public void ConvertActiveOpenApiToPlantUml()
    {
        if (_documentMode != DiagramDocumentMode.Swagger) return;
        string? designTpl = null;
        var tplPath = WorkspaceTopology.ResolveDesignCodeTemplate("class Endpoint", _workspaceFolderPath, _workspaceLintConfig);
        if (tplPath is not null)
        {
            try { designTpl = File.ReadAllText(tplPath); } catch { }
        }
        try
        {
            var puml = OpenApiToPlantUmlConverter.Convert(_sourceCode, designTpl, includeSmetana: true);
            _suggestedUntitledStem = $"{DocumentBaseName}-overview";
            LoadFreshContent(puml, null, null, dirty: true, preferredMode: DiagramDocumentMode.PlantUML);
            ShowTransientStatus("Generated PlantUML overview from OpenAPI");
        }
        catch (Exception ex)
        {
            ErrorAlertRequested?.Invoke("Could Not Convert OpenAPI", ex.Message);
        }
    }

    public void ExportCompareReport(string outputPath, bool asHtml)
    {
        if (_compareReport is null) return;
        var baseLabel = _compareBaseDescriptor?.Label ?? "Base";
        var targetLabel = _compareTargetDescriptor?.Label ?? "Target";
        var content = asHtml
            ? CompareReportExporter.ToHtml(_compareReport, baseLabel, targetLabel, _compareGeneratedMigrationSql)
            : CompareReportExporter.ToMarkdown(_compareReport, baseLabel, targetLabel, _compareGeneratedMigrationSql);
        try
        {
            File.WriteAllText(outputPath, content);
            ShowTransientStatus($"Exported {Path.GetFileName(outputPath)}");
        }
        catch (Exception ex)
        {
            ErrorAlertRequested?.Invoke("Export Failed", ex.Message);
        }
    }
}
