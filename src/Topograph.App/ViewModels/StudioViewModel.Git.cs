using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows;
using Topograph.Core;

namespace Topograph.App.ViewModels;

public enum SidebarTab
{
    Files,
    Search,
    Git,
    Database
}

public enum GitHistoryScope
{
    File,
    Repo
}

public sealed partial class StudioViewModel
{
    private SidebarTab _sidebarTab = SidebarTab.Files;
    private GitRepositorySnapshot _gitSnapshot = GitRepositorySnapshot.NotAGitRepo;
    private bool _isLoadingGit;
    private GitHistoryScope _gitHistoryScope = GitHistoryScope.File;
    private bool _isLoadingActiveFileCommits;
    private bool _gitShowDiagramsOnly = true;
    private string _gitCommitMessage = string.Empty;
    private bool _isRunningGitAction;
    private string? _gitActionStatusText;
    private string? _gitLastErrorMessage;

    private readonly HashSet<string> _expandedGitCommitHashes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<GitCommitFileChange>> _gitCommitFilesCache = new(StringComparer.Ordinal);
    private readonly HashSet<string> _loadingGitCommitHashes = new(StringComparer.Ordinal);

    private CancellationTokenSource? _gitRefreshCts;
    private CancellationTokenSource? _gitFileHistoryCts;

    public ObservableCollection<GitCommitEntry> ActiveFileGitCommits { get; } = [];

    public event Action? GitStateChanged;

    public SidebarTab SidebarTab
    {
        get => _sidebarTab;
        set
        {
            if (SetProperty(ref _sidebarTab, value))
                GitStateChanged?.Invoke();
        }
    }

    public GitRepositorySnapshot GitSnapshot => _gitSnapshot;
    public bool IsGitRepository => _gitSnapshot.IsGitRepo;
    public bool IsLoadingGit => _isLoadingGit;

    public GitHistoryScope GitHistoryScope
    {
        get => _gitHistoryScope;
        set
        {
            if (SetProperty(ref _gitHistoryScope, value))
                GitStateChanged?.Invoke();
        }
    }

    public bool IsLoadingActiveFileCommits => _isLoadingActiveFileCommits;

    public bool GitShowDiagramsOnly
    {
        get => _gitShowDiagramsOnly;
        set
        {
            if (SetProperty(ref _gitShowDiagramsOnly, value))
                GitStateChanged?.Invoke();
        }
    }

    public string? GitRelativePathForActiveFile
    {
        get
        {
            if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _currentFilePath is null) return null;
            return GitService.RelativePath(_currentFilePath, _gitSnapshot.RepoRootPath);
        }
    }

    public bool CanCompareActiveWithGitHead =>
        _hasActiveDocument
        && _documentMode.SupportsCompareMode()
        && _gitSnapshot.IsGitRepo
        && _currentFilePath is not null
        && GitRelativePathForActiveFile is not null;

    public string GitCommitMessage
    {
        get => _gitCommitMessage;
        set
        {
            if (SetProperty(ref _gitCommitMessage, value))
            {
                OnPropertyChanged(nameof(CanGitCommit));
                GitStateChanged?.Invoke();
            }
        }
    }

    public bool IsRunningGitAction => _isRunningGitAction;
    public string? GitActionStatusText => _gitActionStatusText;
    public string? GitLastErrorMessage => _gitLastErrorMessage;

    public IReadOnlyList<GitChangedFile> StagedGitChanges =>
        VisibleGitChanges.Where(c => c.StagedStatus is not null).ToList();

    public IReadOnlyList<GitChangedFile> UnstagedGitChanges =>
        VisibleGitChanges.Where(c => c.UnstagedStatus is not null || c.StagedStatus is null).ToList();

    public bool CanGitCommit =>
        _gitSnapshot.IsGitRepo
        && !_isRunningGitAction
        && !string.IsNullOrWhiteSpace(_gitCommitMessage)
        && (GitWorkingChangesCount > 0 || HasAnyUnsavedChanges);

    public bool CanGitPush =>
        _gitSnapshot.IsGitRepo
        && !_isRunningGitAction
        && !_gitSnapshot.IsDetachedHead
        && _gitSnapshot.HasRemote;

    public IReadOnlyList<GitChangedFile> EffectiveGitChanges
    {
        get
        {
            if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null) return [];
            var result = _gitSnapshot.Changes.ToList();
            var existing = new HashSet<string>(
                result.Select(c => c.CanonicalPath),
                OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

            foreach (var kvp in _unsavedBuffers)
            {
                if (existing.Contains(kvp.Key)) continue;
                var rel = GitService.RelativePath(kvp.Value.FilePath, _gitSnapshot.RepoRootPath);
                if (rel is null) continue;
                var ext = Path.GetExtension(kvp.Value.FilePath).TrimStart('.').ToLowerInvariant();
                result.Add(new GitChangedFile(
                    RelativePath: rel,
                    OriginalRelativePath: null,
                    FullPath: kvp.Value.FilePath,
                    CanonicalPath: kvp.Key,
                    StagedStatus: null,
                    UnstagedStatus: GitChangeStatus.Modified,
                    EffectiveStatus: GitChangeStatus.Modified,
                    IsPlantUmlFile: WorkspaceScanner.PlantUmlExtensions.Contains(ext),
                    IsBpmnFile: WorkspaceScanner.BpmnExtensions.Contains(ext),
                    IsWhiteboardFile: WorkspaceScanner.WhiteboardExtensions.Contains(ext)));
                existing.Add(kvp.Key);
            }

            return result
                .OrderByDescending(c => c.IsDiagramFile)
                .ThenBy(c => c.RelativePath, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    public IReadOnlyList<GitChangedFile> VisibleGitChanges
    {
        get
        {
            var all = EffectiveGitChanges;
            return _gitShowDiagramsOnly ? all.Where(c => c.IsDiagramFile).ToList() : all;
        }
    }

    public int GitWorkingChangesCount => EffectiveGitChanges.Count;

    public GitFileLastCommit? FileLastCommitForCanonicalPath(string canonicalPath)
    {
        if (_gitSnapshot.FileLastCommitByCanonicalPath is { } map && map.TryGetValue(canonicalPath, out var info))
        {
            return info;
        }
        return null;
    }

    public GitChangeStatus? GitStatusForCanonicalPath(string canonicalPath)
    {
        if (_gitSnapshot.StatusByCanonicalPath.TryGetValue(canonicalPath, out var status))
        {
            return status;
        }
        if (_gitSnapshot.IsGitRepo && _gitSnapshot.RepoRootPath is not null
            && _unsavedBuffers.TryGetValue(canonicalPath, out var buf)
            && GitService.RelativePath(buf.FilePath, _gitSnapshot.RepoRootPath) is not null)
        {
            return GitChangeStatus.Modified;
        }
        return null;
    }

    public bool DirectoryHasGitChanges(FileTreeNode node)
    {
        if (!_gitSnapshot.IsGitRepo) return false;
        var changes = EffectiveGitChanges;
        if (changes.Count == 0) return false;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var sep = node.Id.EndsWith(Path.DirectorySeparatorChar) ? string.Empty : Path.DirectorySeparatorChar.ToString();
        var prefix = node.Id + sep;
        return changes.Any(c => c.CanonicalPath.StartsWith(prefix, comparison));
    }

    public bool IsGitCommitExpanded(string hash) => _expandedGitCommitHashes.Contains(hash);
    public bool IsGitCommitLoading(string hash) => _loadingGitCommitHashes.Contains(hash);

    public IReadOnlyList<GitCommitFileChange> VisibleCommitFiles(string hash)
    {
        if (!_gitCommitFilesCache.TryGetValue(hash, out var all)) return [];
        return _gitShowDiagramsOnly ? all.Where(f => f.IsDiagramFile).ToList() : all;
    }

    public int TotalCommitFilesCount(string hash) =>
        _gitCommitFilesCache.TryGetValue(hash, out var all) ? all.Count : 0;

    public void ToggleGitSidebarFromStatusBar()
    {
        if (!_isSidebarVisible)
        {
            _isSidebarVisible = true;
            OnPropertyChanged(nameof(IsSidebarVisible));
            SidebarTab = SidebarTab.Git;
        }
        else if (_sidebarTab == SidebarTab.Git)
        {
            SidebarTab = SidebarTab.Files;
        }
        else
        {
            SidebarTab = SidebarTab.Git;
        }
        SaveSettings();
    }

    public void ShowGitSidebarTab()
    {
        if (!_isSidebarVisible)
        {
            _isSidebarVisible = true;
            OnPropertyChanged(nameof(IsSidebarVisible));
        }
        SidebarTab = SidebarTab.Git;
        SaveSettings();
    }

    public void ClearGitState()
    {
        _gitRefreshCts?.Cancel();
        _gitFileHistoryCts?.Cancel();
        _gitSnapshot = GitRepositorySnapshot.NotAGitRepo;
        _isLoadingGit = false;
        _isLoadingActiveFileCommits = false;
        ActiveFileGitCommits.Clear();
        _expandedGitCommitHashes.Clear();
        _gitCommitFilesCache.Clear();
        _loadingGitCommitHashes.Clear();
        _gitCommitMessage = string.Empty;
        _isRunningGitAction = false;
        _gitActionStatusText = null;
        _gitLastErrorMessage = null;
        if (_sidebarTab == SidebarTab.Git) _sidebarTab = SidebarTab.Files;
        NotifyGitProperties();
    }

    public void RefreshGitStatus()
    {
        if (string.IsNullOrWhiteSpace(_workspaceFolderPath))
        {
            ClearGitState();
            return;
        }

        var wsPath = _workspaceFolderPath;
        var prevHead = _gitSnapshot.RecentCommits.FirstOrDefault()?.Hash;
        _gitRefreshCts?.Cancel();
        _gitRefreshCts = new CancellationTokenSource();
        var token = _gitRefreshCts.Token;

        _isLoadingGit = true;
        OnPropertyChanged(nameof(IsLoadingGit));
        GitStateChanged?.Invoke();

        _ = Task.Run(() =>
        {
            var snap = GitService.InspectRepository(wsPath, maxCommits: 50, cancellationToken: token);
            if (token.IsCancellationRequested) return;
            Application.Current?.Dispatcher.Invoke(() =>
            {
                if (token.IsCancellationRequested) return;
                if (prevHead != snap.RecentCommits.FirstOrDefault()?.Hash)
                {
                    _gitCommitFilesCache.Clear();
                }
                _gitSnapshot = snap;
                _isLoadingGit = false;
                NotifyGitProperties();
                RefreshActiveFileGitHistory();
            });
        }, token);
    }

    public void RefreshActiveFileGitHistory()
    {
        _gitFileHistoryCts?.Cancel();
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _currentFilePath is null
            || GitService.RelativePath(_currentFilePath, _gitSnapshot.RepoRootPath) is null)
        {
            ActiveFileGitCommits.Clear();
            _isLoadingActiveFileCommits = false;
            OnPropertyChanged(nameof(IsLoadingActiveFileCommits));
            OnPropertyChanged(nameof(CanCompareActiveWithGitHead));
            GitStateChanged?.Invoke();
            return;
        }

        var filePath = _currentFilePath;
        var repoRoot = _gitSnapshot.RepoRootPath;
        _gitFileHistoryCts = new CancellationTokenSource();
        var token = _gitFileHistoryCts.Token;

        _isLoadingActiveFileCommits = true;
        OnPropertyChanged(nameof(IsLoadingActiveFileCommits));
        OnPropertyChanged(nameof(CanCompareActiveWithGitHead));
        GitStateChanged?.Invoke();

        _ = Task.Run(() =>
        {
            var commits = GitService.FileCommits(filePath, repoRoot, maxCommits: 40);
            if (token.IsCancellationRequested) return;
            Application.Current?.Dispatcher.Invoke(() =>
            {
                if (token.IsCancellationRequested) return;
                ActiveFileGitCommits.Clear();
                foreach (var c in commits) ActiveFileGitCommits.Add(c);
                _isLoadingActiveFileCommits = false;
                OnPropertyChanged(nameof(IsLoadingActiveFileCommits));
                GitStateChanged?.Invoke();
            });
        }, token);
    }

    public void ToggleGitCommitExpanded(string hash)
    {
        if (!_expandedGitCommitHashes.Add(hash))
        {
            _expandedGitCommitHashes.Remove(hash);
            GitStateChanged?.Invoke();
            return;
        }

        GitStateChanged?.Invoke();
        if (_gitCommitFilesCache.ContainsKey(hash) || _loadingGitCommitHashes.Contains(hash) || _gitSnapshot.RepoRootPath is null)
        {
            return;
        }

        var repoRoot = _gitSnapshot.RepoRootPath;
        _loadingGitCommitHashes.Add(hash);
        GitStateChanged?.Invoke();

        _ = Task.Run(() =>
        {
            var files = GitService.CommitFiles(hash, repoRoot);
            Application.Current?.Dispatcher.Invoke(() =>
            {
                _loadingGitCommitHashes.Remove(hash);
                _gitCommitFilesCache[hash] = files;
                GitStateChanged?.Invoke();
            });
        });
    }

    public void CompareActiveWithGitHead()
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _currentFilePath is null)
        {
            ShowTransientStatus("Open a Git-tracked diagram file to compare with HEAD", isWarning: true);
            return;
        }
        var relPath = GitService.RelativePath(_currentFilePath, _gitSnapshot.RepoRootPath);
        if (relPath is null)
        {
            ShowTransientStatus("Active file is outside the Git repository", isWarning: true);
            return;
        }

        var repoRoot = _gitSnapshot.RepoRootPath;
        var filePath = _currentFilePath;
        var fileName = Path.GetFileName(filePath);
        var targetDesc = ActiveSideDescriptor();
        var targetSrc = _sourceCode;
        var mode = _documentMode;

        _ = Task.Run(() =>
        {
            var headContent = GitService.FileContentAtRevision("HEAD", relPath, repoRoot);
            Application.Current?.Dispatcher.Invoke(() =>
            {
                var label = headContent is null ? $"{fileName} (New \u2014 not in HEAD)" : $"{fileName} (HEAD)";
                EnterCompareMode(
                    new CompareSideDescriptor(CompareSourceKind.GitRevision, label, filePath, WorkspaceScanner.CanonicalPath(filePath)),
                    targetDesc,
                    headContent ?? string.Empty,
                    targetSrc,
                    filePath,
                    filePath,
                    mode);
            });
        });
    }

    public void CompareFileWithGitHead(string filePath)
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null)
        {
            ShowTransientStatus("Workspace is not a Git repository", isWarning: true);
            return;
        }
        var fullPath = Path.GetFullPath(filePath);
        var relPath = GitService.RelativePath(fullPath, _gitSnapshot.RepoRootPath);
        if (relPath is null)
        {
            ShowTransientStatus("File is outside the Git repository", isWarning: true);
            return;
        }

        if (File.Exists(fullPath))
        {
            if (_currentFilePath is null || WorkspaceScanner.CanonicalPath(_currentFilePath) != WorkspaceScanner.CanonicalPath(fullPath))
            {
                OpenFile(fullPath);
            }
            CompareActiveWithGitHead();
            return;
        }

        var repoRoot = _gitSnapshot.RepoRootPath;
        _ = Task.Run(() =>
        {
            var headContent = GitService.FileContentAtRevision("HEAD", relPath, repoRoot);
            Application.Current?.Dispatcher.Invoke(() =>
            {
                if (headContent is null)
                {
                    ShowTransientStatus($"No HEAD version found for {Path.GetFileName(fullPath)}", isWarning: true);
                    return;
                }
                var mode = BpmnSupport.DetectMode(fullPath, headContent);
                EnterCompareMode(
                    new CompareSideDescriptor(CompareSourceKind.GitRevision, $"{Path.GetFileName(fullPath)} (HEAD)"),
                    new CompareSideDescriptor(CompareSourceKind.GitRevision, $"{Path.GetFileName(fullPath)} (Deleted)"),
                    headContent,
                    string.Empty,
                    fullPath,
                    fullPath,
                    mode);
            });
        });
    }

    public void CompareWorkingChangeWithGitHead(GitChangedFile change)
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null) return;

        if (change.EffectiveStatus == GitChangeStatus.Deleted || !File.Exists(change.FullPath))
        {
            var urlMode = BpmnSupport.DetectMode(change.FullPath, string.Empty);
            if (!change.IsDiagramFile && !urlMode.SupportsCompareMode())
            {
                ShowTransientStatus($"{change.FileName} was deleted in the working tree", isWarning: true);
                return;
            }
            var repoRoot = _gitSnapshot.RepoRootPath;
            var lookupRel = change.OriginalRelativePath ?? change.RelativePath;
            _ = Task.Run(() =>
            {
                var headContent = GitService.FileContentAtRevision("HEAD", lookupRel, repoRoot);
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    var mode = change.IsBpmnFile
                        ? DiagramDocumentMode.Bpmn
                        : (change.IsPlantUmlFile ? DiagramDocumentMode.PlantUML : BpmnSupport.DetectMode(change.FullPath, headContent ?? string.Empty));
                    if (!mode.SupportsCompareMode())
                    {
                        ShowTransientStatus($"{change.FileName} was deleted in the working tree", isWarning: true);
                        return;
                    }
                    EnterCompareMode(
                        new CompareSideDescriptor(CompareSourceKind.GitRevision, $"{change.FileName} (HEAD)"),
                        new CompareSideDescriptor(CompareSourceKind.GitRevision, $"{change.FileName} (Deleted)"),
                        headContent ?? string.Empty,
                        string.Empty,
                        change.FullPath,
                        change.FullPath,
                        mode);
                });
            });
            return;
        }

        string diskSample = string.Empty;
        try { diskSample = File.ReadAllText(change.FullPath, Encoding.UTF8); } catch { }
        var detectedMode = BpmnSupport.DetectMode(change.FullPath, diskSample);
        if (!detectedMode.SupportsCompareMode())
        {
            OpenFile(change.FullPath);
            ShowTransientStatus($"Opened {change.FileName} (Compare Mode supports PlantUML, BPMN, SQL/DBML, OpenAPI & JSON/YAML)");
            return;
        }

        if (_currentFilePath is null || WorkspaceScanner.CanonicalPath(_currentFilePath) != change.CanonicalPath)
        {
            OpenFile(change.FullPath);
        }
        CompareActiveWithGitHead();
    }

    public void CompareActiveWithGitCommit(GitCommitEntry commit)
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _currentFilePath is null) return;
        var relPath = GitService.RelativePath(_currentFilePath, _gitSnapshot.RepoRootPath);
        if (relPath is null) return;

        var repoRoot = _gitSnapshot.RepoRootPath;
        var filePath = _currentFilePath;
        var fileName = Path.GetFileName(filePath);
        var targetDesc = ActiveSideDescriptor();
        var targetSrc = _sourceCode;
        var mode = _documentMode;

        _ = Task.Run(() =>
        {
            var content = GitService.FileContentAtRevision(commit.Hash, relPath, repoRoot);
            Application.Current?.Dispatcher.Invoke(() =>
            {
                if (content is null)
                {
                    ShowTransientStatus($"{fileName} did not exist at {commit.ShortHash}", isWarning: true);
                    return;
                }
                EnterCompareMode(
                    new CompareSideDescriptor(CompareSourceKind.GitRevision, $"{fileName} @ {commit.ShortHash}"),
                    targetDesc,
                    content,
                    targetSrc,
                    filePath,
                    filePath,
                    mode);
            });
        });
    }

    public void CompareActiveFileCommitDiff(GitCommitEntry commit)
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _currentFilePath is null) return;
        var relPath = GitService.RelativePath(_currentFilePath, _gitSnapshot.RepoRootPath);
        if (relPath is null) return;

        var fileChange = new GitCommitFileChange(
            GitChangeStatus.Modified,
            relPath,
            null,
            _currentFilePath,
            _documentMode == DiagramDocumentMode.PlantUML,
            _documentMode == DiagramDocumentMode.Bpmn);
        CompareCommitFileDiff(commit, fileChange);
    }

    public void CompareCommitFileDiff(GitCommitEntry commit, GitCommitFileChange file)
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null) return;
        if (!file.IsDiagramFile)
        {
            if (File.Exists(file.FullPath))
            {
                OpenFile(file.FullPath);
                ShowTransientStatus($"Opened {file.FileName} (visual diff overlay supports PlantUML & BPMN)");
            }
            return;
        }

        var repoRoot = _gitSnapshot.RepoRootPath;
        var mode = file.IsBpmnFile ? DiagramDocumentMode.Bpmn : DiagramDocumentMode.PlantUML;
        var fileName = file.FileName;

        _ = Task.Run(() =>
        {
            var parentHash = GitService.ParentRevision(commit.Hash, repoRoot);
            var baseRel = file.OriginalRelativePath ?? file.RelativePath;
            var baseSrc = (file.Status == GitChangeStatus.Added || parentHash is null)
                ? string.Empty
                : (GitService.FileContentAtRevision(parentHash, baseRel, repoRoot) ?? string.Empty);
            var targetSrc = file.Status == GitChangeStatus.Deleted
                ? string.Empty
                : (GitService.FileContentAtRevision(commit.Hash, file.RelativePath, repoRoot) ?? string.Empty);
            var pShort = parentHash is not null && parentHash.Length >= 7 ? parentHash[..7] : parentHash;

            Application.Current?.Dispatcher.Invoke(() =>
            {
                if (baseSrc.Length == 0 && targetSrc.Length == 0)
                {
                    ShowTransientStatus($"Could not read diagram snapshots for {commit.ShortHash}", isWarning: true);
                    return;
                }
                var baseLabel = pShort is not null ? $"{fileName} @ {pShort}" : $"{fileName} (Empty)";
                var targetLabel = file.Status == GitChangeStatus.Deleted
                    ? $"{fileName} (Deleted @ {commit.ShortHash})"
                    : $"{fileName} @ {commit.ShortHash}";

                EnterCompareMode(
                    new CompareSideDescriptor(CompareSourceKind.GitRevision, baseLabel),
                    new CompareSideDescriptor(CompareSourceKind.GitRevision, targetLabel),
                    baseSrc,
                    targetSrc,
                    file.FullPath,
                    file.FullPath,
                    mode);
            });
        });
    }

    public void CompareCommitFileWithWorking(GitCommitEntry commit, GitCommitFileChange file)
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || !file.IsDiagramFile) return;
        var repoRoot = _gitSnapshot.RepoRootPath;
        var fileName = file.FileName;
        var mode = file.IsBpmnFile ? DiagramDocumentMode.Bpmn : DiagramDocumentMode.PlantUML;
        var canonical = WorkspaceScanner.CanonicalPath(file.FullPath);

        string? workingContent = null;
        if (_currentFilePath is not null && WorkspaceScanner.CanonicalPath(_currentFilePath) == canonical)
        {
            workingContent = _sourceCode;
        }
        else if (_unsavedBuffers.TryGetValue(canonical, out var buf))
        {
            workingContent = buf.Content;
        }
        else if (File.Exists(file.FullPath))
        {
            try { workingContent = File.ReadAllText(file.FullPath, Encoding.UTF8); } catch { }
        }

        _ = Task.Run(() =>
        {
            var commitSrc = GitService.FileContentAtRevision(commit.Hash, file.RelativePath, repoRoot) ?? string.Empty;
            Application.Current?.Dispatcher.Invoke(() =>
            {
                EnterCompareMode(
                    new CompareSideDescriptor(CompareSourceKind.GitRevision, $"{fileName} @ {commit.ShortHash}"),
                    new CompareSideDescriptor(CompareSourceKind.File, $"{fileName} (Working)", file.FullPath, canonical),
                    commitSrc,
                    workingContent ?? string.Empty,
                    file.FullPath,
                    file.FullPath,
                    mode);
            });
        });
    }

    // MARK: - Git Write, Branch & Remote Actions

    public void DismissGitError()
    {
        _gitLastErrorMessage = null;
        OnPropertyChanged(nameof(GitLastErrorMessage));
        GitStateChanged?.Invoke();
    }

    public void GitStageFile(GitChangedFile change)
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _isRunningGitAction) return;
        if (!SaveDirtyBufferIfNeeded(change)) return;
        var repoRoot = _gitSnapshot.RepoRootPath;
        var relPath = change.RelativePath;
        PerformGitAction(
            $"Staging {change.FileName}\u2026",
            $"Staged {change.FileName}",
            reloadWorkspaceAndBuffer: false,
            () => GitService.StageFiles([relPath], repoRoot));
    }

    public void GitUnstageFile(GitChangedFile change)
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _isRunningGitAction) return;
        var repoRoot = _gitSnapshot.RepoRootPath;
        var relPath = change.RelativePath;
        PerformGitAction(
            $"Unstaging {change.FileName}\u2026",
            $"Unstaged {change.FileName}",
            reloadWorkspaceAndBuffer: false,
            () => GitService.UnstageFiles([relPath], repoRoot));
    }

    public void GitStageAll()
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _isRunningGitAction) return;
        if (HasAnyUnsavedChanges && !SaveAllDocuments()) return;
        var repoRoot = _gitSnapshot.RepoRootPath;
        PerformGitAction(
            "Staging all changes\u2026",
            "Staged all changes",
            reloadWorkspaceAndBuffer: false,
            () => GitService.StageAll(repoRoot));
    }

    public void GitUnstageAll()
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _isRunningGitAction) return;
        var repoRoot = _gitSnapshot.RepoRootPath;
        PerformGitAction(
            "Unstaging all changes\u2026",
            "Unstaged all changes",
            reloadWorkspaceAndBuffer: false,
            () => GitService.UnstageAll(repoRoot));
    }

    public void GitDiscardFile(GitChangedFile change)
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _isRunningGitAction) return;
        bool isDeleteUntracked = change.EffectiveStatus == GitChangeStatus.Untracked && !change.IsStaged;
        var title = isDeleteUntracked
            ? $"Delete untracked file \"{change.FileName}\"?"
            : $"Discard changes in \"{change.FileName}\"?";
        var msg = isDeleteUntracked
            ? "This untracked file will be permanently removed from disk."
            : $"All uncommitted changes to {change.RelativePath} will be lost.";

        if (ConfirmActionRequested is not null && !ConfirmActionRequested.Invoke(title, msg)) return;

        ClearUnsavedBufferForDiscard(change.CanonicalPath);
        var repoRoot = _gitSnapshot.RepoRootPath;
        PerformGitAction(
            $"Discarding {change.FileName}\u2026",
            $"Discarded {change.FileName}",
            reloadWorkspaceAndBuffer: true,
            () => GitService.DiscardFileChanges(change, repoRoot));
    }

    public void GitCommit(bool andPush = false)
    {
        var trimmed = (_gitCommitMessage ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            _gitLastErrorMessage = "Enter a commit message before committing.";
            OnPropertyChanged(nameof(GitLastErrorMessage));
            ShowTransientStatus("Enter a commit message", isWarning: true);
            GitStateChanged?.Invoke();
            return;
        }
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _isRunningGitAction) return;
        if (HasAnyUnsavedChanges && !SaveAllDocuments()) return;

        var repoRoot = _gitSnapshot.RepoRootPath;
        PerformGitAction(
            andPush ? "Committing & pushing\u2026" : "Committing changes\u2026",
            andPush ? "Committed changes" : $"Committed: {trimmed}",
            reloadWorkspaceAndBuffer: false,
            () => GitService.Commit(trimmed, stageAllIfNoneStaged: true, repoRoot),
            onSuccess: _ =>
            {
                GitCommitMessage = string.Empty;
                if (andPush)
                {
                    GitPush();
                }
            });
    }

    public void GitPush()
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _isRunningGitAction) return;
        var repoRoot = _gitSnapshot.RepoRootPath;
        var branch = _gitSnapshot.IsDetachedHead ? null : _gitSnapshot.BranchName;
        PerformGitAction(
            "Pushing to remote\u2026",
            "Pushed to remote",
            reloadWorkspaceAndBuffer: false,
            () => GitService.Push(repoRoot, branch, setUpstreamIfNeeded: true));
    }

    public void GitPull()
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _isRunningGitAction) return;
        if (HasAnyUnsavedChanges && !ConfirmDiscardIfDirty()) return;
        var repoRoot = _gitSnapshot.RepoRootPath;
        PerformGitAction(
            "Pulling from remote\u2026",
            "Pulled latest changes",
            reloadWorkspaceAndBuffer: true,
            () => GitService.Pull(repoRoot));
    }

    public void GitFetch()
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _isRunningGitAction) return;
        var repoRoot = _gitSnapshot.RepoRootPath;
        PerformGitAction(
            "Fetching from remote\u2026",
            "Fetched remote updates",
            reloadWorkspaceAndBuffer: false,
            () => GitService.Fetch(repoRoot));
    }

    public void GitSwitchBranch(string branchName)
    {
        if (branchName == _gitSnapshot.BranchName || !_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _isRunningGitAction)
            return;
        if (HasAnyUnsavedChanges && !ConfirmDiscardIfDirty()) return;
        var repoRoot = _gitSnapshot.RepoRootPath;
        PerformGitAction(
            $"Switching to {branchName}\u2026",
            $"Switched to branch {branchName}",
            reloadWorkspaceAndBuffer: true,
            () => GitService.CheckoutBranch(branchName, createNew: false, repoRoot));
    }

    public void PromptGitNewBranch()
    {
        if (!_gitSnapshot.IsGitRepo || _gitSnapshot.RepoRootPath is null || _isRunningGitAction) return;
        if (HasAnyUnsavedChanges && !ConfirmDiscardIfDirty()) return;
        var entered = PromptTextRequested?.Invoke("Create New Git Branch", $"Enter a name for the new branch checked out from {_gitSnapshot.BranchName}:");
        if (entered is null) return;
        var branchName = entered.Trim();
        if (branchName.Length == 0)
        {
            ShowTransientStatus("Branch name cannot be empty", isWarning: true);
            return;
        }
        var repoRoot = _gitSnapshot.RepoRootPath;
        PerformGitAction(
            $"Creating branch {branchName}\u2026",
            $"Switched to new branch {branchName}",
            reloadWorkspaceAndBuffer: true,
            () => GitService.CheckoutBranch(branchName, createNew: true, repoRoot));
    }

    private void PerformGitAction(
        string statusText,
        string successStatus,
        bool reloadWorkspaceAndBuffer,
        Func<GitCommandResult> operation,
        Action<GitCommandResult>? onSuccess = null)
    {
        _gitLastErrorMessage = null;
        _gitActionStatusText = statusText;
        _isRunningGitAction = true;
        NotifyGitProperties();

        _ = Task.Run(() =>
        {
            var result = operation();
            Application.Current?.Dispatcher.Invoke(() =>
            {
                _isRunningGitAction = false;
                _gitActionStatusText = null;
                if (result.Succeeded)
                {
                    ShowTransientStatus(successStatus);
                    if (reloadWorkspaceAndBuffer)
                    {
                        RefreshWorkspaceTree(silent: true);
                        ReloadActiveFileFromDiskIfClean();
                    }
                    RefreshGitStatus();
                    onSuccess?.Invoke(result);
                }
                else
                {
                    _gitLastErrorMessage = result.DisplayMessage;
                    ShowTransientStatus("Git command failed", isWarning: true);
                    RefreshGitStatus();
                }
            });
        });
    }

    private bool SaveDirtyBufferIfNeeded(GitChangedFile change)
    {
        if (_currentFilePath is not null && WorkspaceScanner.CanonicalPath(_currentFilePath) == change.CanonicalPath)
        {
            return _isDirty ? SaveDocument() : true;
        }
        if (_unsavedBuffers.TryGetValue(change.CanonicalPath, out var buf))
        {
            try
            {
                File.WriteAllText(buf.FilePath, buf.Content, Encoding.UTF8);
                _unsavedBuffers.Remove(change.CanonicalPath);
                OnPropertyChanged(nameof(HasAnyUnsavedChanges));
                OnPropertyChanged(nameof(UnsavedBufferCount));
                return true;
            }
            catch (Exception ex)
            {
                ErrorAlertRequested?.Invoke("Save Failed", ex.Message);
                return false;
            }
        }
        return true;
    }

    private void ClearUnsavedBufferForDiscard(string canonicalPath)
    {
        _unsavedBuffers.Remove(canonicalPath);
        if (_currentFilePath is not null && WorkspaceScanner.CanonicalPath(_currentFilePath) == canonicalPath)
        {
            _isDirty = false;
            OnPropertyChanged(nameof(IsDirty));
        }
        OnPropertyChanged(nameof(HasAnyUnsavedChanges));
        OnPropertyChanged(nameof(UnsavedBufferCount));
    }

    private void ReloadActiveFileFromDiskIfClean()
    {
        if (_currentFilePath is null || _isDirty || !File.Exists(_currentFilePath)) return;
        try
        {
            var text = File.ReadAllText(_currentFilePath, Encoding.UTF8);
            LoadFreshContent(text, _currentFilePath, text, dirty: false);
        }
        catch { }
    }

    private void NotifyGitProperties()
    {
        OnPropertyChanged(nameof(GitSnapshot));
        OnPropertyChanged(nameof(IsGitRepository));
        OnPropertyChanged(nameof(IsLoadingGit));
        OnPropertyChanged(nameof(GitWorkingChangesCount));
        OnPropertyChanged(nameof(CanCompareActiveWithGitHead));
        OnPropertyChanged(nameof(IsRunningGitAction));
        OnPropertyChanged(nameof(GitActionStatusText));
        OnPropertyChanged(nameof(GitLastErrorMessage));
        OnPropertyChanged(nameof(CanGitCommit));
        OnPropertyChanged(nameof(CanGitPush));
        OnPropertyChanged(nameof(SidebarTab));
        GitStateChanged?.Invoke();
    }
}
