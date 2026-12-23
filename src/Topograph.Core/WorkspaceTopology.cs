using System.Text.Json;
using System.Text.Json.Serialization;

namespace Topograph.Core;

public sealed record MarkdownFrontmatterEntry(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("displayValue")] string DisplayValue,
    [property: JsonPropertyName("listValues")] IReadOnlyList<string>? ListValues = null);

public sealed record ParsedMarkdownFrontmatter(
    bool HasFrontmatter,
    IReadOnlyList<MarkdownFrontmatterEntry> Entries,
    string RawYaml,
    string Body,
    int BodyStartLine)
{
    public Dictionary<string, string> ToDictionary()
    {
        var dict = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in Entries) dict[entry.Key] = entry.DisplayValue;
        return dict;
    }
}

/// <summary>
/// Parses optional YAML frontmatter (`--- ... ---`) at the top of Markdown files without requiring any keys.
/// </summary>
public static class MarkdownFrontmatterParser
{
    public static ParsedMarkdownFrontmatter Parse(string? content)
    {
        var normalized = (content ?? string.Empty).Replace("\r\n", "\n").Replace("\r", "\n");
        var lines = normalized.Split('\n');
        if (lines.Length == 0 || lines[0].Trim() != "---")
        {
            return new ParsedMarkdownFrontmatter(false, [], string.Empty, normalized, 1);
        }

        int endIdx = -1;
        for (int idx = 1; idx < lines.Length; idx++)
        {
            var trimmed = lines[idx].Trim();
            if (trimmed is "---" or "...")
            {
                endIdx = idx;
                break;
            }
        }

        if (endIdx < 0)
        {
            return new ParsedMarkdownFrontmatter(false, [], string.Empty, normalized, 1);
        }

        var yamlLines = lines[1..endIdx];
        var rawYaml = string.Join('\n', yamlLines);
        var body = endIdx + 1 < lines.Length ? string.Join('\n', lines[(endIdx + 1)..]) : string.Empty;

        var entries = new List<MarkdownFrontmatterEntry>();
        int i = 0;
        while (i < yamlLines.Length)
        {
            var line = yamlLines[i];
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                i++;
                continue;
            }
            if (line.StartsWith(' ') || line.StartsWith('\t'))
            {
                i++;
                continue;
            }
            int colonIdx = trimmed.IndexOf(':');
            if (colonIdx <= 0)
            {
                i++;
                continue;
            }

            var key = trimmed[..colonIdx].Trim();
            var rawVal = trimmed[(colonIdx + 1)..].Trim();
            if (key.Length == 0)
            {
                i++;
                continue;
            }

            if (rawVal.Length == 0)
            {
                var listItems = new List<string>();
                var nestedPairs = new List<string>();
                int j = i + 1;
                while (j < yamlLines.Length)
                {
                    var subLine = yamlLines[j];
                    var subTrim = subLine.Trim();
                    if (subTrim.Length == 0 || subTrim.StartsWith('#'))
                    {
                        j++;
                        continue;
                    }
                    if (!subLine.StartsWith(' ') && !subLine.StartsWith('\t')) break;

                    if (subTrim.StartsWith("- ", StringComparison.Ordinal))
                    {
                        listItems.Add(StripQuotes(subTrim[2..].Trim()));
                    }
                    else
                    {
                        int subColon = subTrim.IndexOf(':');
                        if (subColon > 0)
                        {
                            var sk = subTrim[..subColon].Trim();
                            var sv = StripQuotes(subTrim[(subColon + 1)..].Trim());
                            nestedPairs.Add($"{sk}: {sv}");
                        }
                    }
                    j++;
                }

                if (listItems.Count > 0)
                {
                    entries.Add(new MarkdownFrontmatterEntry(key, string.Join(", ", listItems), listItems));
                }
                else if (nestedPairs.Count > 0)
                {
                    entries.Add(new MarkdownFrontmatterEntry(key, string.Join(" \u00B7 ", nestedPairs)));
                }
                i = j;
                continue;
            }

            if (rawVal.StartsWith('[') && rawVal.EndsWith(']'))
            {
                var inner = rawVal[1..^1];
                var items = inner.Split(',')
                    .Select(s => StripQuotes(s.Trim()))
                    .Where(s => s.Length > 0)
                    .ToList();
                entries.Add(new MarkdownFrontmatterEntry(key, string.Join(", ", items), items));
            }
            else
            {
                entries.Add(new MarkdownFrontmatterEntry(key, StripQuotes(rawVal)));
            }
            i++;
        }

        return new ParsedMarkdownFrontmatter(true, entries, rawYaml, body, endIdx + 2);
    }

    private static string StripQuotes(string raw)
    {
        if (raw.Length >= 2 &&
            ((raw[0] == '"' && raw[^1] == '"') || (raw[0] == '\'' && raw[^1] == '\'')))
        {
            return raw[1..^1];
        }
        return raw;
    }
}

public enum WorkspaceRoleKind
{
    Root,
    Common,
    RootSandbox,
    ModuleCanonical,
    ModuleSandbox
}

public readonly record struct WorkspaceRole(WorkspaceRoleKind Kind, string? ModuleName = null)
{
    public bool IsSandbox => Kind is WorkspaceRoleKind.RootSandbox or WorkspaceRoleKind.ModuleSandbox;

    public string Label => Kind switch
    {
        WorkspaceRoleKind.Root => "root",
        WorkspaceRoleKind.Common => "common",
        WorkspaceRoleKind.RootSandbox => "sandbox",
        WorkspaceRoleKind.ModuleCanonical => "module",
        WorkspaceRoleKind.ModuleSandbox => "sandbox",
        _ => "root"
    };
}

public sealed record WorkspaceCounterpart(
    string FullPath,
    string RelativePath,
    bool Exists,
    bool IsSandboxToCanonical);

public sealed record WorkspaceCatalogFile(
    string RelativePath,
    string Name,
    string Kind,
    string Role,
    string? CounterpartPath,
    bool CounterpartExists,
    string? LatestCommitHash,
    string? LatestCommitShortHash,
    string? LatestCommitDate,
    string? LatestCommitSubject,
    bool IsPromotedAhead)
{
    public Dictionary<string, object?> ToDictionary()
    {
        var dict = new Dictionary<string, object?>
        {
            ["path"] = RelativePath,
            ["name"] = Name,
            ["kind"] = Kind,
            ["role"] = Role,
            ["isPromotedAhead"] = IsPromotedAhead
        };
        if (CounterpartPath is not null)
        {
            dict["counterpartPath"] = CounterpartPath;
            dict["counterpartExists"] = CounterpartExists;
        }
        if (LatestCommitHash is not null) dict["latestCommitHash"] = LatestCommitHash;
        if (LatestCommitShortHash is not null) dict["latestCommitShortHash"] = LatestCommitShortHash;
        if (LatestCommitDate is not null) dict["latestCommitDate"] = LatestCommitDate;
        if (LatestCommitSubject is not null) dict["latestCommitSubject"] = LatestCommitSubject;
        return dict;
    }
}

public sealed record WorkspaceCatalogModule(
    string Name,
    string? ReadmePath,
    IReadOnlyDictionary<string, string> Frontmatter,
    IReadOnlyList<WorkspaceCatalogFile> CanonicalFiles,
    IReadOnlyList<WorkspaceCatalogFile> SandboxFiles)
{
    public Dictionary<string, object?> ToDictionary()
    {
        var dict = new Dictionary<string, object?>
        {
            ["name"] = Name,
            ["canonicalCount"] = CanonicalFiles.Count,
            ["sandboxCount"] = SandboxFiles.Count,
            ["canonicalFiles"] = CanonicalFiles.Select(f => f.ToDictionary()).ToList(),
            ["sandboxFiles"] = SandboxFiles.Select(f => f.ToDictionary()).ToList()
        };
        if (ReadmePath is not null) dict["readmePath"] = ReadmePath;
        if (Frontmatter.Count > 0) dict["frontmatter"] = Frontmatter;
        return dict;
    }
}

public sealed record WorkspaceCatalog(
    string WorkspacePath,
    string? ConfigPath,
    string SandboxFolderName,
    string CommonFolderName,
    string? DesignCodePath,
    bool IsGitRepo,
    string? GitBranch,
    IReadOnlyList<WorkspaceCatalogFile> CommonFiles,
    IReadOnlyList<WorkspaceCatalogFile> RootSandboxFiles,
    IReadOnlyList<WorkspaceCatalogFile> RootFiles,
    IReadOnlyList<WorkspaceCatalogModule> Modules)
{
    public Dictionary<string, object?> ToDictionary()
    {
        var dict = new Dictionary<string, object?>
        {
            ["workspacePath"] = WorkspacePath,
            ["sandboxFolderName"] = SandboxFolderName,
            ["commonFolderName"] = CommonFolderName,
            ["isGitRepo"] = IsGitRepo,
            ["commonFiles"] = CommonFiles.Select(f => f.ToDictionary()).ToList(),
            ["rootSandboxFiles"] = RootSandboxFiles.Select(f => f.ToDictionary()).ToList(),
            ["rootFiles"] = RootFiles.Select(f => f.ToDictionary()).ToList(),
            ["modules"] = Modules.Select(m => m.ToDictionary()).ToList()
        };
        if (ConfigPath is not null) dict["configPath"] = ConfigPath;
        if (DesignCodePath is not null) dict["designCodePath"] = DesignCodePath;
        if (GitBranch is not null) dict["gitBranch"] = GitBranch;
        return dict;
    }
}

public static class WorkspaceTopology
{
    public static WorkspaceRole GetRole(string filePath, string workspacePath, TopographLintConfig config)
    {
        var rel = TryRelativeNormalized(filePath, workspacePath);
        if (rel is null) return new WorkspaceRole(WorkspaceRoleKind.Root);
        return GetRoleForRelativePath(rel, config);
    }

    public static WorkspaceRole GetRoleForRelativePath(string relativePath, TopographLintConfig config)
    {
        var normalized = (relativePath ?? string.Empty).Replace('\\', '/').Trim('/');
        if (normalized.Length == 0) return new WorkspaceRole(WorkspaceRoleKind.Root);
        var parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            if (parts.Length == 1)
            {
                if (string.Equals(parts[0], config.CommonFolderName, StringComparison.OrdinalIgnoreCase))
                    return new WorkspaceRole(WorkspaceRoleKind.Common);
                if (string.Equals(parts[0], config.SandboxFolderName, StringComparison.OrdinalIgnoreCase))
                    return new WorkspaceRole(WorkspaceRoleKind.RootSandbox);
            }
            return new WorkspaceRole(WorkspaceRoleKind.Root);
        }

        var top = parts[0];
        if (string.Equals(top, config.CommonFolderName, StringComparison.OrdinalIgnoreCase))
            return new WorkspaceRole(WorkspaceRoleKind.Common);
        if (string.Equals(top, config.SandboxFolderName, StringComparison.OrdinalIgnoreCase))
            return new WorkspaceRole(WorkspaceRoleKind.RootSandbox);
        if (string.Equals(parts[1], config.SandboxFolderName, StringComparison.OrdinalIgnoreCase))
            return new WorkspaceRole(WorkspaceRoleKind.ModuleSandbox, top);
        return new WorkspaceRole(WorkspaceRoleKind.ModuleCanonical, top);
    }

    /// <summary>
    /// Maps `<module>/<sandbox>/<rel>` &lt;-&gt; `<module>/<rel>` so sandbox drafts pair automatically with their baseline.
    /// </summary>
    public static WorkspaceCounterpart? GetCounterpart(string filePath, string workspacePath, TopographLintConfig config)
    {
        var wsRoot = Path.GetFullPath(workspacePath);
        var rel = TryRelativeNormalized(filePath, wsRoot);
        if (rel is null) return null;
        var parts = rel.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return null;

        var top = parts[0];
        if (string.Equals(top, config.CommonFolderName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(top, config.SandboxFolderName, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (parts.Length >= 3 && string.Equals(parts[1], config.SandboxFolderName, StringComparison.OrdinalIgnoreCase))
        {
            var targetRel = string.Join('/', new[] { top }.Concat(parts.Skip(2)));
            var targetPath = Path.GetFullPath(Path.Combine(wsRoot, targetRel.Replace('/', Path.DirectorySeparatorChar)));
            return new WorkspaceCounterpart(targetPath, targetRel, File.Exists(targetPath), IsSandboxToCanonical: true);
        }
        else
        {
            var targetRel = string.Join('/', new[] { top, config.SandboxFolderName }.Concat(parts.Skip(1)));
            var targetPath = Path.GetFullPath(Path.Combine(wsRoot, targetRel.Replace('/', Path.DirectorySeparatorChar)));
            return new WorkspaceCounterpart(targetPath, targetRel, File.Exists(targetPath), IsSandboxToCanonical: false);
        }
    }

    public static WorkspaceCatalog BuildCatalog(
        string workspacePath,
        TopographLintConfig? overrideConfig = null,
        string? moduleFilter = null,
        bool includeGit = true)
    {
        var wsRoot = Path.GetFullPath(workspacePath);
        var (loadedConfig, configPath) = TopographLintConfig.Load(wsRoot);
        var config = overrideConfig ?? loadedConfig;
        var scan = WorkspaceScanner.Scan(wsRoot);
        var files = WorkspaceLintEngine.CollectFiles(scan.RootNode, config.IgnoredPaths);
        var ignoredSet = new HashSet<string>(config.IgnoredPaths, StringComparer.OrdinalIgnoreCase);

        var gitSnapshot = includeGit ? GitService.InspectRepository(wsRoot, maxCommits: 20) : GitRepositorySnapshot.NotAGitRepo;

        var commonFiles = new List<WorkspaceCatalogFile>();
        var rootSandboxFiles = new List<WorkspaceCatalogFile>();
        var rootFiles = new List<WorkspaceCatalogFile>();
        var moduleCanonicalMap = new Dictionary<string, List<WorkspaceCatalogFile>>(StringComparer.OrdinalIgnoreCase);
        var moduleSandboxMap = new Dictionary<string, List<WorkspaceCatalogFile>>(StringComparer.OrdinalIgnoreCase);
        var moduleReadmeMap = new Dictionary<string, (string Path, Dictionary<string, string> Frontmatter)>(StringComparer.OrdinalIgnoreCase);
        var knownModules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var child in scan.RootNode.Children.Where(c => c.IsDirectory))
        {
            var name = child.Name;
            if (ignoredSet.Contains(name)
                || string.Equals(name, config.CommonFolderName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, config.SandboxFolderName, StringComparison.OrdinalIgnoreCase)
                || name.StartsWith('.'))
            {
                continue;
            }
            if (!string.IsNullOrEmpty(moduleFilter) && !string.Equals(name, moduleFilter, StringComparison.OrdinalIgnoreCase))
                continue;
            knownModules.Add(name);
        }

        foreach (var filePath in files)
        {
            var rel = TryRelativeNormalized(filePath, wsRoot);
            if (rel is null) continue;
            var parts = rel.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Any(p => ignoredSet.Contains(p))) continue;
            if (MatchesIgnoredRelativePattern(rel, config.IgnoredPaths)) continue;

            var role = GetRoleForRelativePath(rel, config);
            if (!string.IsNullOrEmpty(moduleFilter) && !string.Equals(role.ModuleName, moduleFilter, StringComparison.OrdinalIgnoreCase))
                continue;

            var counterpart = GetCounterpart(filePath, wsRoot, config);
            var canon = WorkspaceScanner.CanonicalPath(filePath);
            GitFileLastCommit? lastCommit = null;
            gitSnapshot.FileLastCommitByCanonicalPath?.TryGetValue(canon, out lastCommit);
            var kind = BpmnSupport.DetectMode(filePath, string.Empty).ToString().ToLowerInvariant();

            var item = new WorkspaceCatalogFile(
                RelativePath: rel,
                Name: Path.GetFileName(filePath),
                Kind: kind,
                Role: role.Label,
                CounterpartPath: (counterpart?.Exists == true || role.IsSandbox) ? counterpart?.RelativePath : null,
                CounterpartExists: counterpart?.Exists ?? false,
                LatestCommitHash: string.IsNullOrEmpty(lastCommit?.Hash) ? null : lastCommit.Hash,
                LatestCommitShortHash: string.IsNullOrEmpty(lastCommit?.ShortHash) ? null : lastCommit.ShortHash,
                LatestCommitDate: lastCommit is not null && lastCommit.Timestamp > 0 ? lastCommit.IsoDate : null,
                LatestCommitSubject: lastCommit?.Subject,
                IsPromotedAhead: lastCommit?.IsPromoteCommit ?? false);

            switch (role.Kind)
            {
                case WorkspaceRoleKind.Common:
                    commonFiles.Add(item);
                    break;
                case WorkspaceRoleKind.RootSandbox:
                    rootSandboxFiles.Add(item);
                    break;
                case WorkspaceRoleKind.Root:
                    rootFiles.Add(item);
                    break;
                case WorkspaceRoleKind.ModuleCanonical:
                {
                    var mod = role.ModuleName!;
                    knownModules.Add(mod);
                    if (!moduleCanonicalMap.TryGetValue(mod, out var list))
                    {
                        list = [];
                        moduleCanonicalMap[mod] = list;
                    }
                    list.Add(item);
                    if (parts.Length == 2 && string.Equals(Path.GetFileName(filePath), "readme.md", StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            var md = File.ReadAllText(filePath);
                            var parsed = MarkdownFrontmatterParser.Parse(md);
                            moduleReadmeMap[mod] = (rel, parsed.ToDictionary());
                        }
                        catch { }
                    }
                    break;
                }
                case WorkspaceRoleKind.ModuleSandbox:
                {
                    var mod = role.ModuleName!;
                    knownModules.Add(mod);
                    if (!moduleSandboxMap.TryGetValue(mod, out var list))
                    {
                        list = [];
                        moduleSandboxMap[mod] = list;
                    }
                    list.Add(item);
                    break;
                }
            }
        }

        var modules = knownModules
            .OrderBy(m => m, StringComparer.OrdinalIgnoreCase)
            .Select(mod =>
            {
                moduleReadmeMap.TryGetValue(mod, out var readmeInfo);
                var canonicals = moduleCanonicalMap.TryGetValue(mod, out var cl)
                    ? cl.OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase).ToList()
                    : [];
                var sandboxes = moduleSandboxMap.TryGetValue(mod, out var sl)
                    ? sl.OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase).ToList()
                    : [];
                return new WorkspaceCatalogModule(
                    Name: mod,
                    ReadmePath: readmeInfo.Path,
                    Frontmatter: readmeInfo.Frontmatter ?? new Dictionary<string, string>(StringComparer.Ordinal),
                    CanonicalFiles: canonicals,
                    SandboxFiles: sandboxes);
            })
            .ToList();

        return new WorkspaceCatalog(
            WorkspacePath: wsRoot,
            ConfigPath: configPath,
            SandboxFolderName: config.SandboxFolderName,
            CommonFolderName: config.CommonFolderName,
            DesignCodePath: config.DesignCodePath,
            IsGitRepo: gitSnapshot.IsGitRepo,
            GitBranch: gitSnapshot.IsGitRepo ? gitSnapshot.BranchName : null,
            CommonFiles: commonFiles.OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase).ToList(),
            RootSandboxFiles: rootSandboxFiles.OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase).ToList(),
            RootFiles: rootFiles.OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase).ToList(),
            Modules: modules);
    }

    public static string? ResolveDesignCodeTemplate(
        string plantUmlSource,
        string? workspacePath,
        TopographLintConfig config)
    {
        if (string.IsNullOrWhiteSpace(workspacePath) || string.IsNullOrWhiteSpace(config.DesignCodePath))
            return null;

        var dir = Path.GetFullPath(Path.Combine(workspacePath, config.DesignCodePath.Replace('/', Path.DirectorySeparatorChar)));
        if (!Directory.Exists(dir)) return null;

        var lower = (plantUmlSource ?? string.Empty).ToLowerInvariant();
        string[] candidates;
        if (lower.Contains("entity ", StringComparison.Ordinal) || lower.Contains("||--", StringComparison.Ordinal) || lower.Contains("}|--", StringComparison.Ordinal))
            candidates = ["er-diagram.puml", "er.puml", "database.puml"];
        else if (lower.Contains("state ", StringComparison.Ordinal))
            candidates = ["state.puml", "sequence.puml"];
        else if (lower.Contains("component ", StringComparison.Ordinal) || lower.Contains("container(", StringComparison.Ordinal) || lower.Contains("system(", StringComparison.Ordinal))
            candidates = ["component.puml", "c4.puml", "er-diagram.puml"];
        else if (lower.Contains("class ", StringComparison.Ordinal))
            candidates = ["class.puml", "er-diagram.puml"];
        else
            candidates = ["sequence.puml", "activity.puml"];

        foreach (var name in candidates)
        {
            var full = Path.Combine(dir, name);
            if (File.Exists(full)) return full;
        }
        return null;
    }

    internal static bool MatchesIgnoredRelativePattern(string normalizedRelativePath, IReadOnlyList<string> ignoredPaths)
    {
        foreach (var pattern in ignoredPaths)
        {
            var norm = pattern.Replace('\\', '/').Trim('/');
            if (norm.Contains('/', StringComparison.Ordinal) &&
                (string.Equals(normalizedRelativePath, norm, StringComparison.OrdinalIgnoreCase)
                 || normalizedRelativePath.StartsWith(norm + "/", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }
        return false;
    }

    internal static string? TryRelativeNormalized(string filePath, string workspacePath)
    {
        try
        {
            var fullFile = Path.GetFullPath(filePath);
            var fullRoot = Path.GetFullPath(workspacePath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var prefix = fullRoot + Path.DirectorySeparatorChar;
            if (!fullFile.StartsWith(prefix, comparison)) return null;
            return fullFile[prefix.Length..].Replace('\\', '/');
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>
/// Persists pinned/starred workspace file paths per workspace folder.
/// </summary>
public static class PinnedFilesStore
{
    private static string DefaultStorePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Topograph", "pinned-files.json");

    public static List<string> LoadPinnedPaths(string workspacePath, string? storePath = null)
    {
        var wsKey = WorkspaceScanner.CanonicalPath(workspacePath);
        var map = ReadAll(storePath ?? DefaultStorePath);
        if (!map.TryGetValue(wsKey, out var list) || list is null) return [];
        return list.Where(File.Exists).ToList();
    }

    public static void SavePinnedPaths(string workspacePath, IReadOnlyList<string> paths, string? storePath = null)
    {
        var resolvedStore = storePath ?? DefaultStorePath;
        var wsKey = WorkspaceScanner.CanonicalPath(workspacePath);
        var map = ReadAll(resolvedStore);
        map[wsKey] = [.. paths];
        WriteAll(resolvedStore, map);
    }

    public static List<string> TogglePin(string workspacePath, string filePath, string? storePath = null)
    {
        var canon = WorkspaceScanner.CanonicalPath(filePath);
        var list = LoadPinnedPaths(workspacePath, storePath);
        int existingIdx = list.FindIndex(p => string.Equals(WorkspaceScanner.CanonicalPath(p), canon, StringComparison.OrdinalIgnoreCase));
        if (existingIdx >= 0)
            list.RemoveAt(existingIdx);
        else
            list.Insert(0, Path.GetFullPath(filePath));
        SavePinnedPaths(workspacePath, list, storePath);
        return list;
    }

    private static Dictionary<string, List<string>> ReadAll(string path)
    {
        try
        {
            if (!File.Exists(path)) return new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var json = File.ReadAllText(path);
            var loaded = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(json);
            return loaded is null
                ? new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, List<string>>(loaded, StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static void WriteAll(string path, Dictionary<string, List<string>> map)
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(map, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
        }
        catch { }
    }
}
