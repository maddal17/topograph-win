using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Topograph.Core;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WorkspaceImpactEdgeKind
{
    [JsonPropertyName("markdownLink")] MarkdownLink,
    [JsonPropertyName("plantUMLInclude")] PlantUmlInclude,
    [JsonPropertyName("bpmnCallActivity")] BpmnCallActivity,
    [JsonPropertyName("sqlForeignKey")] SqlForeignKey,
    [JsonPropertyName("sandboxOverride")] SandboxOverride
}

public static class WorkspaceImpactEdgeKindExtensions
{
    public static string WireValue(this WorkspaceImpactEdgeKind kind) => kind switch
    {
        WorkspaceImpactEdgeKind.MarkdownLink => "markdownLink",
        WorkspaceImpactEdgeKind.PlantUmlInclude => "plantUMLInclude",
        WorkspaceImpactEdgeKind.BpmnCallActivity => "bpmnCallActivity",
        WorkspaceImpactEdgeKind.SqlForeignKey => "sqlForeignKey",
        WorkspaceImpactEdgeKind.SandboxOverride => "sandboxOverride",
        _ => "markdownLink"
    };

    public static string DisplayName(this WorkspaceImpactEdgeKind kind) => kind switch
    {
        WorkspaceImpactEdgeKind.MarkdownLink => "Markdown Link",
        WorkspaceImpactEdgeKind.PlantUmlInclude => "PlantUML Include",
        WorkspaceImpactEdgeKind.BpmnCallActivity => "BPMN Call Activity",
        WorkspaceImpactEdgeKind.SqlForeignKey => "SQL Foreign Key",
        WorkspaceImpactEdgeKind.SandboxOverride => "Sandbox Override",
        _ => "Link"
    };
}

public sealed record WorkspaceImpactNode(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("module")] string Module,
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("isSandbox")] bool IsSandbox);

public sealed record WorkspaceImpactEdge(
    [property: JsonPropertyName("from")] string From,
    [property: JsonPropertyName("to")] string To,
    [property: JsonPropertyName("kind")] string KindWire,
    [property: JsonPropertyName("detail")] string? Detail = null)
{
    [JsonIgnore]
    public WorkspaceImpactEdgeKind Kind => KindWire switch
    {
        "plantUMLInclude" => WorkspaceImpactEdgeKind.PlantUmlInclude,
        "bpmnCallActivity" => WorkspaceImpactEdgeKind.BpmnCallActivity,
        "sqlForeignKey" => WorkspaceImpactEdgeKind.SqlForeignKey,
        "sandboxOverride" => WorkspaceImpactEdgeKind.SandboxOverride,
        _ => WorkspaceImpactEdgeKind.MarkdownLink
    };
}

public sealed record WorkspaceImpactGraph(
    [property: JsonPropertyName("workspacePath")] string WorkspacePath,
    [property: JsonPropertyName("nodes")] IReadOnlyList<WorkspaceImpactNode> Nodes,
    [property: JsonPropertyName("edges")] IReadOnlyList<WorkspaceImpactEdge> Edges,
    [property: JsonPropertyName("truncated")] bool Truncated,
    [property: JsonPropertyName("totalDiscoveredFiles")] int TotalDiscoveredFiles)
{
    public List<WorkspaceImpactEdge> UpstreamDependents(string relativePath)
    {
        var norm = (relativePath ?? string.Empty).Replace('\\', '/');
        return Edges.Where(e => string.Equals(e.To, norm, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public List<WorkspaceImpactEdge> DownstreamDependencies(string relativePath)
    {
        var norm = (relativePath ?? string.Empty).Replace('\\', '/');
        return Edges.Where(e => string.Equals(e.From, norm, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public WorkspaceImpactGraph Neighborhood(string focusPath, int maxHops = 2)
    {
        var normFocus = (focusPath ?? string.Empty).Replace('\\', '/');
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { normFocus };
        var frontier = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { normFocus };
        var keptEdges = new List<WorkspaceImpactEdge>();
        var edgeSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int hop = 0; hop < Math.Max(1, maxHops); hop++)
        {
            var nextFrontier = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var edge in Edges)
            {
                if (frontier.Contains(edge.From) || frontier.Contains(edge.To))
                {
                    var key = $"{edge.From}->{edge.To}:{edge.KindWire}";
                    if (edgeSet.Add(key)) keptEdges.Add(edge);
                    if (visited.Add(edge.From)) nextFrontier.Add(edge.From);
                    if (visited.Add(edge.To)) nextFrontier.Add(edge.To);
                }
            }
            if (nextFrontier.Count == 0) break;
            frontier = nextFrontier;
        }

        var keptNodes = Nodes.Where(n => visited.Contains(n.Id)).ToList();
        return new WorkspaceImpactGraph(WorkspacePath, keptNodes, keptEdges, Truncated, TotalDiscoveredFiles);
    }

    public string ToJsonString() =>
        JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });

    public Dictionary<string, object?> ToDictionary() => new()
    {
        ["workspacePath"] = WorkspacePath,
        ["nodes"] = Nodes.Select(n => new Dictionary<string, object?>
        {
            ["id"] = n.Id,
            ["label"] = n.Label,
            ["module"] = n.Module,
            ["kind"] = n.Kind,
            ["role"] = n.Role,
            ["isSandbox"] = n.IsSandbox
        }).ToList(),
        ["edges"] = Edges.Select(e =>
        {
            var d = new Dictionary<string, object?>
            {
                ["from"] = e.From,
                ["to"] = e.To,
                ["kind"] = e.KindWire
            };
            if (e.Detail is not null) d["detail"] = e.Detail;
            return d;
        }).ToList(),
        ["truncated"] = Truncated,
        ["totalDiscoveredFiles"] = TotalDiscoveredFiles
    };
}

public static partial class WorkspaceImpactEngine
{
    public const int DefaultMaxNodes = 400;

    [GeneratedRegex(@"!?\[[^\]]*\]\(([^)\s]+)(?:\s+[""'][^""']*[""'])?\)")]
    private static partial Regex MarkdownLinkRegex();

    [GeneratedRegex(@"^\s*!(?:include|include_once|include_many)\s+(.+?)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex PlantUmlIncludeRegex();

    [GeneratedRegex(@"<(?:[A-Za-z0-9_]+:)?process\b[^>]*\bid\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex BpmnProcessIdRegex();

    [GeneratedRegex(@"<(?:[A-Za-z0-9_]+:)?callActivity\b[^>]*\bcalledElement\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex BpmnCallActivityRegex();

    public static WorkspaceImpactGraph BuildGraph(
        string workspacePath,
        int maxNodes = DefaultMaxNodes,
        TopographLintConfig? overrideConfig = null)
    {
        var wsRoot = Path.GetFullPath(workspacePath);
        var (loadedConfig, _) = TopographLintConfig.Load(wsRoot);
        var config = overrideConfig ?? loadedConfig;
        var scan = WorkspaceScanner.Scan(wsRoot);
        var allFiles = WorkspaceLintEngine.CollectFiles(scan.RootNode, config.IgnoredPaths);
        var ignoredSet = new HashSet<string>(config.IgnoredPaths, StringComparer.OrdinalIgnoreCase);

        var entries = new List<(string FullPath, string Rel, DiagramDocumentMode Mode, string Content, WorkspaceRole Role)>();
        var pathSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var canonicalRelMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var bpmnProcessOwner = new Dictionary<string, string>(StringComparer.Ordinal);
        var sqlTableOwner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        bool truncated = false;
        foreach (var filePath in allFiles)
        {
            var rel = WorkspaceTopology.TryRelativeNormalized(filePath, wsRoot);
            if (rel is null) continue;
            var parts = rel.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Any(p => ignoredSet.Contains(p))) continue;
            if (WorkspaceTopology.MatchesIgnoredRelativePattern(rel, config.IgnoredPaths)) continue;

            if (entries.Count >= maxNodes)
            {
                truncated = true;
                break;
            }

            string content;
            try { content = File.ReadAllText(filePath); }
            catch { content = string.Empty; }

            var mode = BpmnSupport.DetectMode(filePath, content);
            var role = WorkspaceTopology.GetRoleForRelativePath(rel, config);
            entries.Add((filePath, rel, mode, content, role));
            pathSet.Add(rel);
            canonicalRelMap[rel] = rel;

            if (mode == DiagramDocumentMode.Bpmn)
            {
                foreach (Match m in BpmnProcessIdRegex().Matches(content))
                    bpmnProcessOwner[m.Groups[1].Value] = rel;
            }
            else if (mode == DiagramDocumentMode.SqlDdl)
            {
                var model = SqlSchemaParser.Parse(content);
                foreach (var table in model.Tables)
                {
                    sqlTableOwner[table.Name] = rel;
                    sqlTableOwner[table.DisplayName] = rel;
                }
            }
        }

        var nodes = entries
            .Select(e =>
            {
                var parts = e.Rel.Split('/', StringSplitOptions.RemoveEmptyEntries);
                var mod = parts.Length >= 2 ? parts[0] : "(root)";
                return new WorkspaceImpactNode(
                    Id: e.Rel,
                    Label: Path.GetFileName(e.FullPath),
                    Module: mod,
                    Kind: e.Mode.ToString().ToLowerInvariant(),
                    Role: e.Role.Label,
                    IsSandbox: e.Role.IsSandbox);
            })
            .OrderBy(n => n.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var edges = new List<WorkspaceImpactEdge>();
        var seenEdges = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddEdge(string from, string to, WorkspaceImpactEdgeKind kind, string? detail = null)
        {
            if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase)) return;
            if (!canonicalRelMap.TryGetValue(from, out var exactFrom)) return;
            if (!canonicalRelMap.TryGetValue(to, out var exactTo)) return;
            var key = $"{exactFrom}->{exactTo}:{kind.WireValue()}:{detail ?? string.Empty}";
            if (!seenEdges.Add(key)) return;
            edges.Add(new WorkspaceImpactEdge(exactFrom, exactTo, kind.WireValue(), detail));
        }

        foreach (var e in entries)
        {
            var fileDir = Path.GetDirectoryName(e.FullPath) ?? wsRoot;

            // 1. Sandbox override pairing
            var cp = WorkspaceTopology.GetCounterpart(e.FullPath, wsRoot, config);
            if (cp is { IsSandboxToCanonical: true, Exists: true })
            {
                AddEdge(e.Rel, cp.RelativePath, WorkspaceImpactEdgeKind.SandboxOverride, "overrides baseline");
            }

            // 2. Markdown relative links
            if (e.Mode == DiagramDocumentMode.Markdown)
            {
                var lines = e.Content.Replace("\r\n", "\n").Split('\n');
                bool inFence = false;
                foreach (var line in lines)
                {
                    var t = line.Trim();
                    if (t.StartsWith("```", StringComparison.Ordinal) || t.StartsWith("~~~", StringComparison.Ordinal))
                    {
                        inFence = !inFence;
                        continue;
                    }
                    if (inFence) continue;
                    foreach (Match m in MarkdownLinkRegex().Matches(line))
                    {
                        var raw = m.Groups[1].Value.Trim();
                        if (raw.Length == 0 || raw.StartsWith('#')) continue;
                        var lower = raw.ToLowerInvariant();
                        if (lower.StartsWith("http://", StringComparison.Ordinal)
                            || lower.StartsWith("https://", StringComparison.Ordinal)
                            || lower.StartsWith("mailto:", StringComparison.Ordinal)
                            || lower.StartsWith("file://", StringComparison.Ordinal))
                        {
                            continue;
                        }
                        int hashIdx = raw.IndexOf('#');
                        if (hashIdx >= 0) raw = raw[..hashIdx];
                        int qIdx = raw.IndexOf('?');
                        if (qIdx >= 0) raw = raw[..qIdx];
                        if (raw.Length == 0) continue;
                        var decoded = Uri.UnescapeDataString(raw);
                        var candidate = decoded.StartsWith('/')
                            ? Path.GetFullPath(Path.Combine(wsRoot, decoded.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)))
                            : Path.GetFullPath(Path.Combine(fileDir, decoded.Replace('/', Path.DirectorySeparatorChar)));
                        var targetRel = WorkspaceTopology.TryRelativeNormalized(candidate, wsRoot);
                        if (targetRel is not null)
                            AddEdge(e.Rel, targetRel, WorkspaceImpactEdgeKind.MarkdownLink);
                    }
                }
            }

            // 3. PlantUML !include
            if (e.Mode == DiagramDocumentMode.PlantUML)
            {
                foreach (var line in e.Content.Replace("\r\n", "\n").Split('\n'))
                {
                    var m = PlantUmlIncludeRegex().Match(line);
                    if (!m.Success) continue;
                    var raw = m.Groups[1].Value.Trim();
                    if (raw.StartsWith('<') || raw.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
                    if (raw.StartsWith('"'))
                    {
                        int end = raw.IndexOf('"', 1);
                        if (end > 1) raw = raw[1..end];
                    }
                    int bang = raw.IndexOf('!');
                    if (bang >= 0) raw = raw[..bang];
                    if (raw.Length == 0) continue;
                    var candidate = Path.GetFullPath(Path.Combine(fileDir, raw.Replace('/', Path.DirectorySeparatorChar)));
                    var targetRel = WorkspaceTopology.TryRelativeNormalized(candidate, wsRoot);
                    if (targetRel is not null)
                        AddEdge(e.Rel, targetRel, WorkspaceImpactEdgeKind.PlantUmlInclude, raw);
                }
            }

            // 4. BPMN Call Activities
            if (e.Mode == DiagramDocumentMode.Bpmn)
            {
                foreach (Match m in BpmnCallActivityRegex().Matches(e.Content))
                {
                    var called = m.Groups[1].Value;
                    if (bpmnProcessOwner.TryGetValue(called, out var ownerRel))
                        AddEdge(e.Rel, ownerRel, WorkspaceImpactEdgeKind.BpmnCallActivity, called);
                }
            }

            // 5. Cross-file SQL FK references
            if (e.Mode == DiagramDocumentMode.SqlDdl)
            {
                var model = SqlSchemaParser.Parse(e.Content);
                foreach (var table in model.Tables)
                {
                    foreach (var fk in table.ForeignKeys)
                    {
                        if (sqlTableOwner.TryGetValue(fk.TargetTable, out var ownerRel) &&
                            !string.Equals(ownerRel, e.Rel, StringComparison.OrdinalIgnoreCase))
                        {
                            AddEdge(e.Rel, ownerRel, WorkspaceImpactEdgeKind.SqlForeignKey,
                                $"{table.Name}.{fk.SourceColumn} \u2192 {fk.TargetTable}");
                        }
                    }
                }
            }
        }

        return new WorkspaceImpactGraph(wsRoot, nodes, edges, truncated, allFiles.Count);
    }
}
