namespace Topograph.Core;

public enum WorkspaceFileKind
{
    Directory,
    PlantUML,
    Bpmn,
    Mermaid,
    Whiteboard,
    SqlDdl,
    Markdown,
    Swagger,
    JsonData,
    TextDocument,
    Other
}

public enum WorkspaceFileTypeFilter
{
    All,
    Diagrams,
    PlantUML,
    Bpmn,
    Mermaid,
    Whiteboard,
    SqlDdl,
    Markdown,
    Swagger,
    JsonData
}

public static class WorkspaceFileTypeFilterExtensions
{
    public static string ShortLabel(this WorkspaceFileTypeFilter filter) => filter switch
    {
        WorkspaceFileTypeFilter.All => "All",
        WorkspaceFileTypeFilter.Diagrams => "Diag",
        WorkspaceFileTypeFilter.PlantUML => "PUML",
        WorkspaceFileTypeFilter.Bpmn => "BPMN",
        WorkspaceFileTypeFilter.Mermaid => "MMD",
        WorkspaceFileTypeFilter.Whiteboard => "Draw",
        WorkspaceFileTypeFilter.SqlDdl => "SQL",
        WorkspaceFileTypeFilter.Markdown => "MD",
        WorkspaceFileTypeFilter.Swagger => "API",
        WorkspaceFileTypeFilter.JsonData => "JSON",
        _ => "All"
    };

    public static string DisplayName(this WorkspaceFileTypeFilter filter) => filter switch
    {
        WorkspaceFileTypeFilter.All => "All Files",
        WorkspaceFileTypeFilter.Diagrams => "All Diagrams",
        WorkspaceFileTypeFilter.PlantUML => "PlantUML (.puml)",
        WorkspaceFileTypeFilter.Bpmn => "BPMN 2.0 (.bpmn)",
        WorkspaceFileTypeFilter.Mermaid => "Mermaid (.mmd / .mermaid)",
        WorkspaceFileTypeFilter.Whiteboard => "Whiteboard (.drawio / .topograph)",
        WorkspaceFileTypeFilter.SqlDdl => "SQL DDL / DBML (.sql / .ddl / .dbml)",
        WorkspaceFileTypeFilter.Markdown => "Markdown (.md)",
        WorkspaceFileTypeFilter.Swagger => "Swagger / OpenAPI",
        WorkspaceFileTypeFilter.JsonData => "JSON / Data (.json / .yaml / .http / .toml)",
        _ => "All Files"
    };

    public static bool Matches(this WorkspaceFileTypeFilter filter, FileTreeNode node)
    {
        if (node.IsDirectory) return false;
        return filter switch
        {
            WorkspaceFileTypeFilter.All => true,
            WorkspaceFileTypeFilter.Diagrams => node.IsDiagramFile,
            WorkspaceFileTypeFilter.PlantUML => node.Kind == WorkspaceFileKind.PlantUML,
            WorkspaceFileTypeFilter.Bpmn => node.Kind == WorkspaceFileKind.Bpmn,
            WorkspaceFileTypeFilter.Mermaid => node.Kind == WorkspaceFileKind.Mermaid,
            WorkspaceFileTypeFilter.Whiteboard => node.Kind == WorkspaceFileKind.Whiteboard,
            WorkspaceFileTypeFilter.SqlDdl => node.Kind == WorkspaceFileKind.SqlDdl,
            WorkspaceFileTypeFilter.Markdown => node.Kind == WorkspaceFileKind.Markdown,
            WorkspaceFileTypeFilter.Swagger => node.Kind == WorkspaceFileKind.Swagger,
            WorkspaceFileTypeFilter.JsonData => node.Kind == WorkspaceFileKind.JsonData,
            _ => true
        };
    }
}

public enum ExplorerViewMode
{
    Compact,
    Extended
}

public sealed record FileTreeNode(
    string Id,
    string FullPath,
    string Name,
    WorkspaceFileKind Kind,
    IReadOnlyList<FileTreeNode> Children,
    int PlantUmlDescendantCount = 0,
    DateTimeOffset? ModifiedDate = null)
{
    public bool IsDirectory => Kind == WorkspaceFileKind.Directory;
    public bool IsPlantUmlFile => Kind == WorkspaceFileKind.PlantUML;
    public bool IsBpmnFile => Kind == WorkspaceFileKind.Bpmn;
    public bool IsMermaidFile => Kind == WorkspaceFileKind.Mermaid;
    public bool IsWhiteboardFile => Kind == WorkspaceFileKind.Whiteboard;
    public bool IsSqlDdlFile => Kind == WorkspaceFileKind.SqlDdl;
    public bool IsMarkdownFile => Kind == WorkspaceFileKind.Markdown;
    public bool IsSwaggerFile => Kind == WorkspaceFileKind.Swagger;
    public bool IsJsonDataFile => Kind == WorkspaceFileKind.JsonData;
    public bool IsDiagramFile => Kind is WorkspaceFileKind.PlantUML or WorkspaceFileKind.Bpmn or WorkspaceFileKind.Mermaid or WorkspaceFileKind.Whiteboard or WorkspaceFileKind.SqlDdl;
    public bool IsEditableText => Kind is WorkspaceFileKind.PlantUML or WorkspaceFileKind.Bpmn or WorkspaceFileKind.Mermaid or WorkspaceFileKind.Whiteboard or WorkspaceFileKind.SqlDdl or WorkspaceFileKind.Markdown or WorkspaceFileKind.Swagger or WorkspaceFileKind.JsonData or WorkspaceFileKind.TextDocument;
}

public sealed record WorkspaceScanResult(
    FileTreeNode RootNode,
    int TotalFiles,
    int PlantUmlFiles,
    bool IsTruncated,
    IReadOnlyDictionary<string, IReadOnlyList<BpmnProcessIndexEntry>>? BpmnProcessIndex = null);

public sealed record FlatTreeEntry(
    FileTreeNode Node,
    int Depth,
    bool IsExpanded)
{
    public string Id => Node.Id;
}

public sealed record QuickOpenCandidate(
    FileTreeNode Node,
    string RelativePath,
    int Score)
{
    public string Id => Node.Id;
}

public sealed class UnsavedFileBuffer
{
    public required string CanonicalPath { get; init; }
    public required string FilePath { get; init; }
    public required string Content { get; set; }
    public string? SavedBaseline { get; set; }
}

public static class WorkspaceScanner
{
    public static readonly HashSet<string> PlantUmlExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "puml", "plantuml", "iuml", "wsd", "pu"
    };

    public static readonly HashSet<string> BpmnExtensions = BpmnSupport.BpmnExtensions;
    public static readonly HashSet<string> MermaidExtensions = MermaidSupport.Extensions;
    public static readonly HashSet<string> WhiteboardExtensions = WhiteboardSupport.Extensions;
    public static readonly HashSet<string> SqlDdlExtensions = SqlDdlSupport.Extensions;
    public static readonly HashSet<string> JsonDataExtensions = JsonDataSupport.AllExtensions;

    public static readonly HashSet<string> MarkdownExtensions = BpmnSupport.MarkdownExtensions;
    public static readonly HashSet<string> SwaggerExtensions = BpmnSupport.SwaggerExtensions;

    public static readonly HashSet<string> TextDocumentExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "txt", "adoc", "rst", "json", "yaml", "yml", "xml", "csv"
    };

    private static readonly HashSet<string> IgnoredDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", ".svn", ".hg", ".build", ".swiftpm",
        "node_modules", "deriveddata", "pods", "carthage",
        "build", "target", "venv", ".venv", "__pycache__", "bin", "obj"
    };

    public static string CanonicalPath(string path)
    {
        var full = Path.GetFullPath(path);
        var trimmed = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var canonical = trimmed.Length == 0 ? full : trimmed;
        return OperatingSystem.IsWindows() ? canonical.ToLowerInvariant() : canonical;
    }

    public static WorkspaceFileKind ClassifyFile(string path, bool isDirectory)
    {
        if (isDirectory) return WorkspaceFileKind.Directory;
        var ext = Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
        if (PlantUmlExtensions.Contains(ext)) return WorkspaceFileKind.PlantUML;
        if (BpmnExtensions.Contains(ext)) return WorkspaceFileKind.Bpmn;
        if (MermaidExtensions.Contains(ext)) return WorkspaceFileKind.Mermaid;
        if (WhiteboardExtensions.Contains(ext)) return WorkspaceFileKind.Whiteboard;
        if (SqlDdlExtensions.Contains(ext)) return WorkspaceFileKind.SqlDdl;
        if (MarkdownExtensions.Contains(ext)) return WorkspaceFileKind.Markdown;
        if (SwaggerExtensions.Contains(ext))
        {
            var name = Path.GetFileName(path);
            if (name.Contains("swagger", StringComparison.OrdinalIgnoreCase)
                || name.Contains("openapi", StringComparison.OrdinalIgnoreCase))
            {
                return WorkspaceFileKind.Swagger;
            }
            if (IsSwaggerSpecFileOnDisk(path))
            {
                return WorkspaceFileKind.Swagger;
            }
        }
        if (JsonDataSupport.AllExtensions.Contains(ext) || JsonDataSupport.IsJsonDataDotfile(path))
            return WorkspaceFileKind.JsonData;
        if (TextDocumentExtensions.Contains(ext)) return WorkspaceFileKind.TextDocument;
        return WorkspaceFileKind.Other;
    }

    private static bool IsSwaggerSpecFileOnDisk(string path)
    {
        try
        {
            if (!File.Exists(path)) return false;
            var fi = new FileInfo(path);
            if (fi.Length == 0 || fi.Length > 20_000_000) return false;
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs, System.Text.Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            var buf = new char[4096];
            int read = sr.Read(buf, 0, buf.Length);
            if (read <= 0) return false;
            return SwaggerValidator.IsSwaggerContent(new string(buf, 0, read));
        }
        catch
        {
            return false;
        }
    }

    public static WorkspaceScanResult Scan(string rootPath, int maxDepth = 10, int maxEntries = 6000)
    {
        var fullRoot = Path.GetFullPath(rootPath);
        var state = new ScanState(maxEntries);
        var rootNode = ScanDirectory(fullRoot, 0, maxDepth, state);
        var processIndex = state.BpmnProcessIndex.ToDictionary(
            kvp => kvp.Key,
            kvp => (IReadOnlyList<BpmnProcessIndexEntry>)kvp.Value.OrderBy(e => e.CanonicalPath, StringComparer.Ordinal).ToList(),
            StringComparer.Ordinal);
        return new WorkspaceScanResult(rootNode, state.TotalFiles, rootNode.PlantUmlDescendantCount, state.IsTruncated, processIndex);
    }

    public static List<FlatTreeEntry> FlattenVisible(
        FileTreeNode root,
        IReadOnlySet<string> expandedPaths,
        string searchQuery,
        bool plantUmlOnly) =>
        FlattenVisible(
            root,
            expandedPaths,
            searchQuery,
            plantUmlOnly ? WorkspaceFileTypeFilter.Diagrams : WorkspaceFileTypeFilter.All);

    public static List<FlatTreeEntry> FlattenVisible(
        FileTreeNode root,
        IReadOnlySet<string> expandedPaths,
        string searchQuery,
        WorkspaceFileTypeFilter fileTypeFilter)
    {
        var trimmedQuery = (searchQuery ?? string.Empty).Trim();
        var entries = new List<FlatTreeEntry>();

        if (trimmedQuery.Length == 0)
        {
            AppendVisible(root.Children, 0, expandedPaths, fileTypeFilter, entries);
        }
        else
        {
            AppendFiltered(root.Children, 0, trimmedQuery, fileTypeFilter, entries);
        }

        return entries;
    }

    public static FileTreeNode? FirstDiagramFile(FileTreeNode node)
    {
        if (node.IsDiagramFile) return node;
        foreach (var child in node.Children)
        {
            if (FirstDiagramFile(child) is { } match) return match;
        }
        return null;
    }

    public static bool ContainsDescendant(FileTreeNode node, IReadOnlySet<string> dirtyPaths)
    {
        if (dirtyPaths.Count == 0) return false;
        if (!node.IsDirectory) return dirtyPaths.Contains(node.Id);
        foreach (var child in node.Children)
        {
            if (ContainsDescendant(child, dirtyPaths)) return true;
        }
        return false;
    }

    public static HashSet<string> AllDirectoryPaths(FileTreeNode node)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var child in node.Children)
        {
            if (child.IsDirectory)
            {
                paths.Add(child.Id);
                paths.UnionWith(AllDirectoryPaths(child));
            }
        }
        return paths;
    }

    public static List<QuickOpenCandidate> QuickOpenMatches(FileTreeNode root, string query, int limit = 40)
    {
        var collected = new List<(FileTreeNode Node, string RelativePath)>();
        CollectEditableFiles(root.Children, string.Empty, collected);

        var trimmed = (query ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return collected
                .Select(item => new QuickOpenCandidate(
                    item.Node,
                    item.RelativePath,
                    item.Node.IsDiagramFile ? 100 : (item.Node.IsMarkdownFile || item.Node.IsSwaggerFile ? 80 : 50)))
                .OrderByDescending(c => c.Score)
                .ThenBy(c => c.RelativePath, StringComparer.OrdinalIgnoreCase)
                .Take(limit)
                .ToList();
        }

        var needle = trimmed.ToLowerInvariant();
        var matches = new List<QuickOpenCandidate>();

        foreach (var item in collected)
        {
            if (FuzzyScore(needle, item.Node.Name.ToLowerInvariant(), item.RelativePath.ToLowerInvariant(), item.Node.IsDiagramFile) is int score)
            {
                matches.Add(new QuickOpenCandidate(item.Node, item.RelativePath, score));
            }
        }

        return matches
            .OrderByDescending(m => m.Score)
            .ThenBy(m => m.RelativePath.Length)
            .ThenBy(m => m.RelativePath, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToList();
    }

    private static void CollectEditableFiles(
        IReadOnlyList<FileTreeNode> children,
        string prefix,
        List<(FileTreeNode Node, string RelativePath)> into)
    {
        foreach (var child in children)
        {
            var rel = string.IsNullOrEmpty(prefix) ? child.Name : $"{prefix}/{child.Name}";
            if (child.IsDirectory)
            {
                CollectEditableFiles(child.Children, rel, into);
            }
            else if (child.IsEditableText)
            {
                into.Add((child, rel));
            }
        }
    }

    private static int? FuzzyScore(string query, string filename, string relativePath, bool isDiagram)
    {
        if (query.Length == 0 || query.Length > relativePath.Length) return null;

        int qIdx = 0;
        int consecutiveRun = 0;
        int runScore = 0;
        int boundaryScore = 0;

        for (int i = 0; i < relativePath.Length; i++)
        {
            char ch = relativePath[i];
            if (qIdx < query.Length && ch == query[qIdx])
            {
                consecutiveRun++;
                runScore += consecutiveRun * 14;
                if (i == 0)
                {
                    boundaryScore += 25;
                }
                else
                {
                    char prev = relativePath[i - 1];
                    if (prev is '/' or '_' or '-' or '.' or ' ')
                    {
                        boundaryScore += 22;
                    }
                }
                qIdx++;
            }
            else
            {
                consecutiveRun = 0;
            }
        }

        if (qIdx != query.Length) return null;

        int total = runScore + boundaryScore;
        if (filename.StartsWith(query, StringComparison.Ordinal)) total += 1000;
        else if (filename.Contains(query, StringComparison.Ordinal)) total += 600;
        else if (relativePath.Contains(query, StringComparison.Ordinal)) total += 350;

        if (isDiagram) total += 40;
        total -= relativePath.Length;
        return total;
    }

    private sealed class ScanState(int maxEntries)
    {
        public int MaxEntries { get; } = maxEntries;
        public int VisitedEntries { get; set; }
        public int TotalFiles { get; set; }
        public bool IsTruncated { get; set; }
        public Dictionary<string, List<BpmnProcessIndexEntry>> BpmnProcessIndex { get; } = new(StringComparer.Ordinal);
    }

    private static FileTreeNode ScanDirectory(string dirPath, int depth, int maxDepth, ScanState state)
    {
        var canonical = CanonicalPath(dirPath);
        var name = Path.GetFileName(dirPath);
        if (string.IsNullOrEmpty(name)) name = dirPath;

        if (depth >= maxDepth || !Directory.Exists(dirPath))
        {
            if (depth >= maxDepth) state.IsTruncated = true;
            return new FileTreeNode(canonical, dirPath, name, WorkspaceFileKind.Directory, []);
        }

        var builtChildren = new List<FileTreeNode>();
        int pumlCount = 0;

        IEnumerable<FileSystemInfo> entries;
        try
        {
            entries = new DirectoryInfo(dirPath).EnumerateFileSystemInfos();
        }
        catch
        {
            entries = [];
        }

        foreach (var entry in entries)
        {
            if (state.VisitedEntries >= state.MaxEntries)
            {
                state.IsTruncated = true;
                break;
            }

            if (entry.Name.StartsWith('.')) continue;
            if ((entry.Attributes & FileAttributes.Hidden) != 0) continue;

            bool isDir = (entry.Attributes & FileAttributes.Directory) != 0;
            bool isReparse = (entry.Attributes & FileAttributes.ReparsePoint) != 0;

            if (isDir && IgnoredDirectories.Contains(entry.Name)) continue;
            if (isDir && isReparse) continue;

            state.VisitedEntries++;

            if (isDir)
            {
                var sub = ScanDirectory(entry.FullName, depth + 1, maxDepth, state);
                builtChildren.Add(sub);
                pumlCount += sub.PlantUmlDescendantCount;
            }
            else
            {
                state.TotalFiles++;
                var kind = ClassifyFile(entry.FullName, false);
                int leafCount = (kind is WorkspaceFileKind.PlantUML or WorkspaceFileKind.Bpmn or WorkspaceFileKind.Whiteboard or WorkspaceFileKind.SqlDdl) ? 1 : 0;
                pumlCount += leafCount;
                var fullFilePath = Path.GetFullPath(entry.FullName);
                var canonicalFilePath = CanonicalPath(fullFilePath);
                DateTimeOffset? modifiedDate = entry is FileInfo fiDate
                    ? new DateTimeOffset(fiDate.LastWriteTimeUtc, TimeSpan.Zero)
                    : null;
                if (kind == WorkspaceFileKind.Bpmn && entry is FileInfo fileInfo && fileInfo.Length <= 2_000_000)
                {
                    try
                    {
                        var xml = File.ReadAllText(fullFilePath, System.Text.Encoding.UTF8);
                        foreach (var def in BpmnProcessIndexer.ExtractProcesses(xml))
                        {
                            if (!state.BpmnProcessIndex.TryGetValue(def.Id, out var list))
                            {
                                list = [];
                                state.BpmnProcessIndex[def.Id] = list;
                            }
                            list.Add(new BpmnProcessIndexEntry(def.Id, def.Name, fullFilePath, canonicalFilePath));
                        }
                    }
                    catch { }
                }
                builtChildren.Add(new FileTreeNode(
                    canonicalFilePath,
                    fullFilePath,
                    entry.Name,
                    kind,
                    [],
                    leafCount,
                    modifiedDate));
            }
        }

        builtChildren.Sort((a, b) =>
        {
            if (a.IsDirectory != b.IsDirectory) return a.IsDirectory ? -1 : 1;
            return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });

        return new FileTreeNode(canonical, dirPath, name, WorkspaceFileKind.Directory, builtChildren, pumlCount);
    }

    private static bool NodeHasMatchingFile(FileTreeNode node, WorkspaceFileTypeFilter filter)
    {
        if (filter == WorkspaceFileTypeFilter.All) return true;
        if (!node.IsDirectory) return filter.Matches(node);
        foreach (var child in node.Children)
        {
            if (NodeHasMatchingFile(child, filter)) return true;
        }
        return false;
    }

    private static void AppendVisible(
        IReadOnlyList<FileTreeNode> children,
        int depth,
        IReadOnlySet<string> expandedPaths,
        WorkspaceFileTypeFilter fileTypeFilter,
        List<FlatTreeEntry> entries)
    {
        foreach (var child in children)
        {
            if (fileTypeFilter != WorkspaceFileTypeFilter.All)
            {
                if (child.IsDirectory && !NodeHasMatchingFile(child, fileTypeFilter)) continue;
                if (!child.IsDirectory && !fileTypeFilter.Matches(child)) continue;
            }

            bool isExpanded = child.IsDirectory && expandedPaths.Contains(child.Id);
            entries.Add(new FlatTreeEntry(child, depth, isExpanded));

            if (isExpanded)
            {
                AppendVisible(child.Children, depth + 1, expandedPaths, fileTypeFilter, entries);
            }
        }
    }

    private static bool AppendFiltered(
        IReadOnlyList<FileTreeNode> children,
        int depth,
        string query,
        WorkspaceFileTypeFilter fileTypeFilter,
        List<FlatTreeEntry> entries)
    {
        bool anyAdded = false;
        foreach (var child in children)
        {
            if (child.IsDirectory)
            {
                if (fileTypeFilter != WorkspaceFileTypeFilter.All && !NodeHasMatchingFile(child, fileTypeFilter)) continue;
                var nested = new List<FlatTreeEntry>();
                bool childMatched = AppendFiltered(child.Children, depth + 1, query, fileTypeFilter, nested);
                bool dirMatched = child.Name.Contains(query, StringComparison.OrdinalIgnoreCase);

                if (dirMatched || childMatched)
                {
                    entries.Add(new FlatTreeEntry(child, depth, nested.Count > 0));
                    if (nested.Count > 0)
                    {
                        entries.AddRange(nested);
                    }
                    else if (dirMatched)
                    {
                        AppendVisible(child.Children, depth + 1, new HashSet<string>(), fileTypeFilter, entries);
                    }
                    anyAdded = true;
                }
            }
            else
            {
                if (fileTypeFilter != WorkspaceFileTypeFilter.All && !fileTypeFilter.Matches(child)) continue;
                if (child.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                {
                    entries.Add(new FlatTreeEntry(child, depth, false));
                    anyAdded = true;
                }
            }
        }
        return anyAdded;
    }
}
