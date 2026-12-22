using System.IO;
using System.Text.Json;
using System.Windows;
using Topograph.Core;

namespace Topograph.App.ViewModels;

public sealed partial class StudioViewModel
{
    private string _workspaceSearchQuery = string.Empty;
    private bool _workspaceSearchCaseSensitive;
    private bool _workspaceSearchWholeWord;
    private bool _workspaceSearchUseRegex;
    private WorkspaceFileTypeFilter _workspaceSearchFileTypeFilter = WorkspaceFileTypeFilter.All;
    private WorkspaceSearchResult _workspaceSearchResult = WorkspaceSearchResult.Empty;
    private bool _isSearchingWorkspace;
    private CancellationTokenSource? _workspaceSearchCts;

    private readonly Dictionary<string, string> _embeddedPlantUmlSvgCache = new(StringComparer.Ordinal);
    private string _markdownEmbeddedPlantUmlJson = "[]";
    private ulong _markdownEmbeddedPlantUmlRevision;
    private CancellationTokenSource? _markdownEmbedCts;

    public event Action? FocusWorkspaceSearchRequested;

    public string WorkspaceSearchQuery
    {
        get => _workspaceSearchQuery;
        set
        {
            var next = value ?? string.Empty;
            if (string.Equals(_workspaceSearchQuery, next, StringComparison.Ordinal)) return;
            _workspaceSearchQuery = next;
            OnPropertyChanged();
            ScheduleWorkspaceSearch(140);
        }
    }

    public bool WorkspaceSearchCaseSensitive
    {
        get => _workspaceSearchCaseSensitive;
        set
        {
            if (_workspaceSearchCaseSensitive == value) return;
            _workspaceSearchCaseSensitive = value;
            OnPropertyChanged();
            ScheduleWorkspaceSearch(60);
        }
    }

    public bool WorkspaceSearchWholeWord
    {
        get => _workspaceSearchWholeWord;
        set
        {
            if (_workspaceSearchWholeWord == value) return;
            _workspaceSearchWholeWord = value;
            OnPropertyChanged();
            ScheduleWorkspaceSearch(60);
        }
    }

    public bool WorkspaceSearchUseRegex
    {
        get => _workspaceSearchUseRegex;
        set
        {
            if (_workspaceSearchUseRegex == value) return;
            _workspaceSearchUseRegex = value;
            OnPropertyChanged();
            ScheduleWorkspaceSearch(60);
        }
    }

    public WorkspaceFileTypeFilter WorkspaceSearchFileTypeFilter
    {
        get => _workspaceSearchFileTypeFilter;
        set
        {
            if (_workspaceSearchFileTypeFilter == value) return;
            _workspaceSearchFileTypeFilter = value;
            OnPropertyChanged();
            ScheduleWorkspaceSearch(60);
        }
    }

    public WorkspaceSearchResult WorkspaceSearchResult
    {
        get => _workspaceSearchResult;
        private set
        {
            _workspaceSearchResult = value;
            OnPropertyChanged();
        }
    }

    public bool IsSearchingWorkspace
    {
        get => _isSearchingWorkspace;
        private set
        {
            if (_isSearchingWorkspace == value) return;
            _isSearchingWorkspace = value;
            OnPropertyChanged();
        }
    }

    public string MarkdownEmbeddedPlantUmlJson => _markdownEmbeddedPlantUmlJson;
    public ulong MarkdownEmbeddedPlantUmlRevision => _markdownEmbeddedPlantUmlRevision;

    public void ShowWorkspaceSearchSidebar()
    {
        if (_isDiagramFullScreen)
        {
            _isDiagramFullScreen = false;
            OnPropertyChanged(nameof(IsDiagramFullScreen));
        }
        SidebarTab = SidebarTab.Search;
        _isSidebarVisible = true;
        OnPropertyChanged(nameof(IsSidebarVisible));
        SaveSettings();
        FocusWorkspaceSearchRequested?.Invoke();
    }

    public void ClearWorkspaceSearch()
    {
        _workspaceSearchCts?.Cancel();
        _workspaceSearchQuery = string.Empty;
        _workspaceSearchResult = WorkspaceSearchResult.Empty;
        _isSearchingWorkspace = false;
        OnPropertyChanged(nameof(WorkspaceSearchQuery));
        OnPropertyChanged(nameof(WorkspaceSearchResult));
        OnPropertyChanged(nameof(IsSearchingWorkspace));
    }

    public void ScheduleWorkspaceSearch(int debounceMs = 150)
    {
        _workspaceSearchCts?.Cancel();
        var root = _workspaceScanResult?.RootNode;
        var query = _workspaceSearchQuery;
        if (root is null || string.IsNullOrEmpty(query))
        {
            WorkspaceSearchResult = WorkspaceSearchResult.Empty;
            IsSearchingWorkspace = false;
            return;
        }

        _workspaceSearchCts = new CancellationTokenSource();
        var token = _workspaceSearchCts.Token;
        var options = new WorkspaceSearchOptions(
            Query: query,
            IsCaseSensitive: _workspaceSearchCaseSensitive,
            IsWholeWord: _workspaceSearchWholeWord,
            IsRegex: _workspaceSearchUseRegex,
            FileTypeFilter: _workspaceSearchFileTypeFilter);

        var unsavedMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in _unsavedBuffers)
            unsavedMap[kv.Key] = kv.Value.Content;
        if (_hasActiveDocument && !string.IsNullOrEmpty(_currentFilePath) && _isDirty)
            unsavedMap[WorkspaceScanner.CanonicalPath(_currentFilePath)] = _sourceCode;

        IsSearchingWorkspace = true;
        _ = Task.Run(async () =>
        {
            try
            {
                if (debounceMs > 0)
                    await Task.Delay(debounceMs, token).ConfigureAwait(false);
                if (token.IsCancellationRequested) return;

                var result = WorkspaceSearchEngine.Search(root, options, unsavedMap);
                if (token.IsCancellationRequested) return;

                Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (token.IsCancellationRequested) return;
                    WorkspaceSearchResult = result;
                    IsSearchingWorkspace = false;
                });
            }
            catch (OperationCanceledException) { }
            catch
            {
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (!token.IsCancellationRequested) IsSearchingWorkspace = false;
                });
            }
        }, token);
    }

    public Task RunWorkspaceSearchNowAsync()
    {
        _workspaceSearchCts?.Cancel();
        var root = _workspaceScanResult?.RootNode;
        var query = _workspaceSearchQuery;
        if (root is null || string.IsNullOrEmpty(query))
        {
            WorkspaceSearchResult = WorkspaceSearchResult.Empty;
            IsSearchingWorkspace = false;
            return Task.CompletedTask;
        }

        var options = new WorkspaceSearchOptions(
            Query: query,
            IsCaseSensitive: _workspaceSearchCaseSensitive,
            IsWholeWord: _workspaceSearchWholeWord,
            IsRegex: _workspaceSearchUseRegex,
            FileTypeFilter: _workspaceSearchFileTypeFilter);

        var unsavedMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in _unsavedBuffers)
            unsavedMap[kv.Key] = kv.Value.Content;
        if (_hasActiveDocument && !string.IsNullOrEmpty(_currentFilePath) && _isDirty)
            unsavedMap[WorkspaceScanner.CanonicalPath(_currentFilePath)] = _sourceCode;

        var result = WorkspaceSearchEngine.Search(root, options, unsavedMap);
        WorkspaceSearchResult = result;
        IsSearchingWorkspace = false;
        return Task.CompletedTask;
    }

    public void OpenWorkspaceSearchMatch(WorkspaceSearchFileResult file, WorkspaceSearchMatch match)
    {
        if (!_isTextVisible)
        {
            _isTextVisible = true;
            OnPropertyChanged(nameof(IsTextVisible));
        }

        var targetCanon = WorkspaceScanner.CanonicalPath(file.Node.FullPath);
        var currentCanon = !string.IsNullOrEmpty(_currentFilePath) ? WorkspaceScanner.CanonicalPath(_currentFilePath) : null;
        if (!string.Equals(targetCanon, currentCanon, StringComparison.OrdinalIgnoreCase))
        {
            OpenFile(file.Node.FullPath, asPreview: true);
        }
        NavigateToSourceLine(match.LineNumber, $"{file.Node.Name}:{match.LineNumber}");
    }

    // MARK: - Embedded PlantUML in Markdown

    private void ScheduleMarkdownEmbeddedPlantUmlRender(string markdown, string? documentPath)
    {
        _markdownEmbedCts?.Cancel();
        var blocks = MarkdownPlantUmlSupport.ExtractBlocks(markdown);
        if (blocks.Count == 0)
        {
            _markdownEmbeddedPlantUmlJson = "[]";
            _markdownEmbeddedPlantUmlRevision++;
            OnPropertyChanged(nameof(MarkdownEmbeddedPlantUmlJson));
            OnPropertyChanged(nameof(MarkdownEmbeddedPlantUmlRevision));
            return;
        }

        var entries = new List<MarkdownEmbeddedDiagramEntry>(blocks.Count);
        var pendingBlocks = new List<MarkdownPlantUmlBlock>();
        lock (_embeddedPlantUmlSvgCache)
        {
            foreach (var b in blocks)
            {
                if (_embeddedPlantUmlSvgCache.TryGetValue(b.ContentHash, out var cachedSvg))
                {
                    entries.Add(new MarkdownEmbeddedDiagramEntry(b.Index, b.ContentHash, cachedSvg, null, b.StartLine, Pending: false));
                }
                else
                {
                    entries.Add(new MarkdownEmbeddedDiagramEntry(b.Index, b.ContentHash, null, null, b.StartLine, Pending: true));
                    pendingBlocks.Add(b);
                }
            }
        }

        PublishMarkdownEmbedEntries(entries);
        if (pendingBlocks.Count == 0) return;

        _markdownEmbedCts = new CancellationTokenSource();
        var token = _markdownEmbedCts.Token;
        _ = Task.Run(async () =>
        {
            foreach (var block in pendingBlocks)
            {
                if (token.IsCancellationRequested) return;
                MarkdownEmbeddedDiagramEntry updated;
                try
                {
                    var res = await _renderService.RenderSvgAsync(block.NormalizedSource, documentPath, token).ConfigureAwait(false);
                    if (res.SyntaxError is { } synErr)
                    {
                        updated = new MarkdownEmbeddedDiagramEntry(block.Index, block.ContentHash, null, $"Line {synErr.Line}: {synErr.Message}", block.StartLine, Pending: false);
                    }
                    else
                    {
                        lock (_embeddedPlantUmlSvgCache)
                        {
                            if (_embeddedPlantUmlSvgCache.Count > 200) _embeddedPlantUmlSvgCache.Clear();
                            _embeddedPlantUmlSvgCache[block.ContentHash] = res.SvgString;
                        }
                        updated = new MarkdownEmbeddedDiagramEntry(block.Index, block.ContentHash, res.SvgString, null, block.StartLine, Pending: false);
                    }
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    updated = new MarkdownEmbeddedDiagramEntry(block.Index, block.ContentHash, null, ex.Message, block.StartLine, Pending: false);
                }

                if (token.IsCancellationRequested) return;
                int pos = entries.FindIndex(e => e.Index == block.Index);
                if (pos >= 0) entries[pos] = updated;
                var snapshot = entries.ToList();
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (!token.IsCancellationRequested && _documentMode == DiagramDocumentMode.Markdown)
                        PublishMarkdownEmbedEntries(snapshot);
                });
            }
        }, token);
    }

    private void PublishMarkdownEmbedEntries(List<MarkdownEmbeddedDiagramEntry> entries)
    {
        _markdownEmbeddedPlantUmlJson = JsonSerializer.Serialize(entries);
        _markdownEmbeddedPlantUmlRevision++;
        OnPropertyChanged(nameof(MarkdownEmbeddedPlantUmlJson));
        OnPropertyChanged(nameof(MarkdownEmbeddedPlantUmlRevision));
    }
}
