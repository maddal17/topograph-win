using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Topograph.Core;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WorkspaceLintSeverity
{
    Error,
    Warning,
    Info
}

public static class WorkspaceLintSeverityExtensions
{
    public static string WireValue(this WorkspaceLintSeverity sev) => sev switch
    {
        WorkspaceLintSeverity.Error => "error",
        WorkspaceLintSeverity.Warning => "warning",
        WorkspaceLintSeverity.Info => "info",
        _ => "info"
    };

    public static int SortRank(this WorkspaceLintSeverity sev) => sev switch
    {
        WorkspaceLintSeverity.Error => 0,
        WorkspaceLintSeverity.Warning => 1,
        WorkspaceLintSeverity.Info => 2,
        _ => 3
    };
}

public sealed class TopographLintConfig
{
    public const string ConfigFilename = ".topograph.json";

    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
    [JsonPropertyName("checkPlantUMLIncludes")] public bool CheckPlantUmlIncludes { get; set; } = true;
    [JsonPropertyName("checkBPMNCallActivities")] public bool CheckBpmnCallActivities { get; set; } = true;
    [JsonPropertyName("checkSQLPrimaryKeys")] public bool CheckSqlPrimaryKeys { get; set; } = true;
    [JsonPropertyName("checkSQLForeignKeyIndexes")] public bool CheckSqlForeignKeyIndexes { get; set; } = true;
    [JsonPropertyName("checkOpenAPIRefs")] public bool CheckOpenApiRefs { get; set; } = true;
    [JsonPropertyName("checkMarkdownLinks")] public bool CheckMarkdownLinks { get; set; } = true;
    [JsonPropertyName("plantUMLRequiredFont")] public string? PlantUmlRequiredFont { get; set; }
    [JsonPropertyName("plantUMLRequireTitle")] public bool PlantUmlRequireTitle { get; set; }
    [JsonPropertyName("plantUMLDisallowHandwritten")] public bool PlantUmlDisallowHandwritten { get; set; }
    [JsonPropertyName("plantUMLRequireStandalone")] public bool PlantUmlRequireStandalone { get; set; }
    [JsonPropertyName("plantUMLRequireSmetanaForGraphvizDiagrams")] public bool PlantUmlRequireSmetanaForGraphvizDiagrams { get; set; }

    private string _sandboxFolderName = "sandbox";
    [JsonPropertyName("sandboxFolderName")]
    public string SandboxFolderName
    {
        get => _sandboxFolderName;
        set => _sandboxFolderName = string.IsNullOrWhiteSpace(value) ? "sandbox" : value.Trim();
    }

    private string _commonFolderName = "common";
    [JsonPropertyName("commonFolderName")]
    public string CommonFolderName
    {
        get => _commonFolderName;
        set => _commonFolderName = string.IsNullOrWhiteSpace(value) ? "common" : value.Trim();
    }

    private string? _designCodePath;
    [JsonPropertyName("designCodePath")]
    public string? DesignCodePath
    {
        get => _designCodePath;
        set => _designCodePath = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    [JsonPropertyName("ignoredPaths")] public List<string> IgnoredPaths { get; set; } = [".git", "node_modules", ".build", "dist", "bin", "obj"];

    public static (TopographLintConfig Config, string? ConfigFilePath) Load(string? workspacePath)
    {
        if (string.IsNullOrWhiteSpace(workspacePath)) return (new TopographLintConfig(), null);
        var candidate = Path.Combine(workspacePath, ConfigFilename);
        if (!File.Exists(candidate)) return (new TopographLintConfig(), null);
        try
        {
            var json = File.ReadAllText(candidate, Encoding.UTF8);
            var cfg = JsonSerializer.Deserialize<TopographLintConfig>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return (cfg ?? new TopographLintConfig(), candidate);
        }
        catch
        {
            return (new TopographLintConfig(), candidate);
        }
    }

    public const string SampleConfigJson = """
        {
          "enabled": true,
          "sandboxFolderName": "sandbox",
          "commonFolderName": "common",
          "designCodePath": "common/design-code",
          "checkPlantUMLIncludes": true,
          "checkBPMNCallActivities": true,
          "checkSQLPrimaryKeys": true,
          "checkSQLForeignKeyIndexes": true,
          "checkOpenAPIRefs": true,
          "checkMarkdownLinks": true,
          "plantUMLRequiredFont": null,
          "plantUMLRequireTitle": false,
          "plantUMLDisallowHandwritten": false,
          "plantUMLRequireStandalone": false,
          "plantUMLRequireSmetanaForGraphvizDiagrams": false,
          "ignoredPaths": [".git", "node_modules", ".build", "dist", "bin", "obj"]
        }
        """;
}

public sealed record WorkspaceLintIssue(
    string Id,
    string RuleId,
    WorkspaceLintSeverity Severity,
    string FilePath,
    string RelativePath,
    int Line,
    string Message,
    string? Suggestion = null);

public sealed record WorkspaceLintReport(
    string WorkspacePath,
    string? ConfigPath,
    int ScannedFileCount,
    IReadOnlyList<WorkspaceLintIssue> Issues,
    int DurationMs)
{
    public int ErrorCount => Issues.Count(i => i.Severity == WorkspaceLintSeverity.Error);
    public int WarningCount => Issues.Count(i => i.Severity == WorkspaceLintSeverity.Warning);
    public int InfoCount => Issues.Count(i => i.Severity == WorkspaceLintSeverity.Info);
}

public static partial class WorkspaceLintEngine
{
    [GeneratedRegex(@"^\s*!(?:include|include_once|include_many)\s+(.+?)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex IncludeDirectiveRegex();

    [GeneratedRegex(@"<(?:[A-Za-z0-9_]+:)?process\b[^>]*\bid\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex BpmnProcessIdRegex();

    [GeneratedRegex(@"<(?:[A-Za-z0-9_]+:)?callActivity\b[^>]*\bcalledElement\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex BpmnCallActivityRegex();

    [GeneratedRegex(@"^\s*skinparam\s+defaultFontName\s+[""']?([^""'\r\n]+)[""']?", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex PlantUmlFontRegex();

    [GeneratedRegex(@"^\s*title\s+.+$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex PlantUmlTitleRegex();

    [GeneratedRegex(@"^\s*skinparam\s+handwritten\s+true\b", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex PlantUmlHandwrittenRegex();

    [GeneratedRegex(@"^\s*!pragma\s+layout\s+smetana\b", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex PlantUmlSmetanaRegex();

    [GeneratedRegex(@"^\s*(?:state|entity|class|abstract\s+class|interface|enum|object|component|package|rectangle|node|cloud|database|folder|frame)\s+", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex PlantUmlGraphvizTypeRegex();

    [GeneratedRegex(@"^\s*(?:Person|Person_Ext|System|System_Ext|SystemDb|SystemQueue|Container|ContainerDb|ContainerQueue|Component|ComponentDb|ComponentQueue)\s*\(", RegexOptions.Multiline)]
    private static partial Regex PlantUmlC4MacroRegex();

    [GeneratedRegex(@"^\s*(?:participant|actor|autonumber|activate|deactivate|boundary|control|collections)\b|(?<![-<])->>?(?!>)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex PlantUmlSequenceHintRegex();

    [GeneratedRegex(@"^\s*(?:start|stop|end)\s*$|^\s*:[^;]+;", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex PlantUmlActivityHintRegex();

    [GeneratedRegex(@"!?\[[^\]]*\]\(([^)\s]+)(?:\s+[""'][^""']*[""'])?\)")]
    private static partial Regex MarkdownLinkRegex();

    public static bool RequiresSmetanaLayout(string content)
    {
        var stripped = StripPlantUmlCommentsAndStyle(content ?? string.Empty);
        // Check C4 macros first (always require Graphviz/Smetana)
        if (PlantUmlC4MacroRegex().IsMatch(stripped))
            return true;
        // Pure sequence/activity diagrams do not require Graphviz dot (even if they declare `database` participants)
        if (PlantUmlSequenceHintRegex().IsMatch(stripped) || PlantUmlActivityHintRegex().IsMatch(stripped))
            return false;
        if (PlantUmlGraphvizTypeRegex().IsMatch(stripped))
            return true;
        return false;
    }

    public static bool HasSmetanaPragma(string content) =>
        PlantUmlSmetanaRegex().IsMatch(content ?? string.Empty);

    private static string StripPlantUmlCommentsAndStyle(string content)
    {
        var normalized = content.Replace("\r\n", "\n");
        var outLines = new List<string>();
        bool inStyle = false;
        foreach (var line in normalized.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("<style>", StringComparison.OrdinalIgnoreCase)) { inStyle = true; continue; }
            if (trimmed.StartsWith("</style>", StringComparison.OrdinalIgnoreCase)) { inStyle = false; continue; }
            if (inStyle || trimmed.StartsWith('\'')) continue;
            outLines.Add(line);
        }
        return string.Join('\n', outLines);
    }

    public static List<string> CollectFiles(FileTreeNode rootNode, IReadOnlyCollection<string>? ignoredPaths = null)
    {
        var files = new List<string>();
        var ignored = new HashSet<string>(ignoredPaths ?? [], StringComparer.OrdinalIgnoreCase);
        void Walk(FileTreeNode node)
        {
            if (ignored.Contains(node.Name)) return;
            if (node.IsDirectory)
            {
                if (node.Children is not null)
                    foreach (var child in node.Children) Walk(child);
            }
            else if (node.IsEditableText)
            {
                files.Add(node.FullPath);
            }
        }
        Walk(rootNode);
        return files;
    }

    public static WorkspaceLintReport LintWorkspace(
        string rootPath,
        IReadOnlyList<string> files,
        IReadOnlyDictionary<string, string>? unsavedOverrides = null,
        TopographLintConfig? overrideConfig = null)
    {
        var sw = Stopwatch.StartNew();
        var (loadedCfg, cfgPath) = TopographLintConfig.Load(rootPath);
        var config = overrideConfig ?? loadedCfg;

        if (!config.Enabled)
        {
            sw.Stop();
            return new WorkspaceLintReport(rootPath, cfgPath, 0, [], (int)sw.ElapsedMilliseconds);
        }

        var ignoredSet = new HashSet<string>(config.IgnoredPaths, StringComparer.OrdinalIgnoreCase);
        var fullRoot = Path.GetFullPath(rootPath);
        var entries = new List<(string Path, string Content, DiagramDocumentMode Mode)>();
        var knownBpmnProcessIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var filePath in files)
        {
            var full = Path.GetFullPath(filePath);
            var rel = RelativePath(full, fullRoot);
            var parts = rel.Replace('\\', '/').Split('/');
            if (parts.Any(p => ignoredSet.Contains(p))) continue;
            if (WorkspaceTopology.MatchesIgnoredRelativePattern(rel, config.IgnoredPaths)) continue;

            var canonical = WorkspaceScanner.CanonicalPath(full);
            string content;
            if (unsavedOverrides is not null && unsavedOverrides.TryGetValue(canonical, out var ov))
            {
                content = ov;
            }
            else if (File.Exists(full))
            {
                try { content = File.ReadAllText(full, Encoding.UTF8); }
                catch { continue; }
            }
            else continue;

            var mode = BpmnSupport.DetectMode(full, content);
            if (mode is not (DiagramDocumentMode.PlantUML or DiagramDocumentMode.Bpmn or DiagramDocumentMode.SqlDdl or DiagramDocumentMode.Swagger or DiagramDocumentMode.Markdown))
                continue;

            if (mode == DiagramDocumentMode.Bpmn)
            {
                foreach (var pid in ExtractBpmnProcessIds(content))
                    knownBpmnProcessIds.Add(pid);
            }
            entries.Add((full, content, mode));
        }

        var allIssues = new List<WorkspaceLintIssue>();
        foreach (var entry in entries)
        {
            allIssues.AddRange(LintFile(entry.Path, entry.Content, fullRoot, knownBpmnProcessIds, config, entry.Mode));
        }

        allIssues.Sort((a, b) =>
        {
            int sr = a.Severity.SortRank().CompareTo(b.Severity.SortRank());
            if (sr != 0) return sr;
            int pr = string.Compare(a.RelativePath, b.RelativePath, StringComparison.OrdinalIgnoreCase);
            if (pr != 0) return pr;
            return a.Line.CompareTo(b.Line);
        });

        sw.Stop();
        return new WorkspaceLintReport(fullRoot, cfgPath, entries.Count, allIssues, (int)sw.ElapsedMilliseconds);
    }

    public static List<WorkspaceLintIssue> LintFile(
        string filePath,
        string content,
        string? workspaceRoot,
        IReadOnlySet<string>? knownBpmnProcessIds = null,
        TopographLintConfig? config = null,
        DiagramDocumentMode? detectedMode = null)
    {
        config ??= new TopographLintConfig();
        if (!config.Enabled) return [];

        var full = Path.GetFullPath(filePath);
        var rel = !string.IsNullOrWhiteSpace(workspaceRoot) ? RelativePath(full, Path.GetFullPath(workspaceRoot)) : Path.GetFileName(full);
        var mode = detectedMode ?? BpmnSupport.DetectMode(full, content);

        return mode switch
        {
            DiagramDocumentMode.PlantUML => LintPlantUml(full, rel, content, workspaceRoot, config),
            DiagramDocumentMode.Bpmn => config.CheckBpmnCallActivities
                ? LintBpmn(full, rel, content, MergeSets(knownBpmnProcessIds, ExtractBpmnProcessIds(content)))
                : [],
            DiagramDocumentMode.SqlDdl => LintSql(full, rel, content, config),
            DiagramDocumentMode.Swagger => config.CheckOpenApiRefs ? LintOpenApi(full, rel, content) : [],
            DiagramDocumentMode.Markdown => config.CheckMarkdownLinks ? LintMarkdownLinks(full, rel, content, workspaceRoot) : [],
            _ => []
        };
    }

    private static HashSet<string> MergeSets(IReadOnlySet<string>? a, HashSet<string> b)
    {
        if (a is not null) foreach (var s in a) b.Add(s);
        return b;
    }

    private static List<WorkspaceLintIssue> LintPlantUml(string full, string rel, string content, string? workspaceRoot, TopographLintConfig config)
    {
        var issues = new List<WorkspaceLintIssue>();
        var lines = content.Replace("\r\n", "\n").Split('\n');
        var fileDir = Path.GetDirectoryName(full) ?? string.Empty;

        if (config.CheckPlantUmlIncludes)
        {
            for (int i = 0; i < lines.Length; i++)
            {
                var m = IncludeDirectiveRegex().Match(lines[i]);
                if (!m.Success) continue;
                var rawTarget = m.Groups[1].Value.Trim();
                if (rawTarget.Length == 0) continue;

                if (rawTarget.StartsWith('<') && rawTarget.Contains('>')) continue;
                if (rawTarget.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || rawTarget.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) continue;

                if (rawTarget.StartsWith('"'))
                {
                    int closeQ = rawTarget.IndexOf('"', 1);
                    if (closeQ > 1) rawTarget = rawTarget[1..closeQ];
                }
                else
                {
                    int commentIdx = rawTarget.IndexOf(" '", StringComparison.Ordinal);
                    if (commentIdx >= 0) rawTarget = rawTarget[..commentIdx].Trim();
                }

                int bangIdx = rawTarget.IndexOf('!');
                if (bangIdx >= 0) rawTarget = rawTarget[..bangIdx];
                if (rawTarget.Length == 0 || rawTarget.Contains('$')) continue;

                var relCandidate = Path.Combine(fileDir, rawTarget);
                var rootCandidate = !string.IsNullOrWhiteSpace(workspaceRoot) ? Path.Combine(workspaceRoot, rawTarget) : null;
                bool exists = File.Exists(relCandidate) || (rootCandidate is not null && File.Exists(rootCandidate));
                if (!exists)
                {
                    issues.Add(new WorkspaceLintIssue(
                        $"puml-inc:{rel}:{i + 1}:{rawTarget}",
                        "puml-broken-include",
                        WorkspaceLintSeverity.Error,
                        full,
                        rel,
                        i + 1,
                        $"Cannot resolve !include target '{rawTarget}'.",
                        $"Verify the path relative to {Path.GetFileName(fileDir)}/ or the workspace root."));
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(config.PlantUmlRequiredFont))
        {
            var req = config.PlantUmlRequiredFont.Trim();
            bool hasFont = PlantUmlFontRegex().Matches(content)
                .Any(m => string.Equals(m.Groups[1].Value.Trim(), req, StringComparison.OrdinalIgnoreCase));
            if (!hasFont)
            {
                issues.Add(new WorkspaceLintIssue(
                    $"puml-font:{rel}",
                    "puml-design-code",
                    WorkspaceLintSeverity.Warning,
                    full,
                    rel,
                    1,
                    $"Missing required font 'skinparam defaultFontName {req}'.",
                    $"Add `skinparam defaultFontName {req}` to match your workspace design code."));
            }
        }

        if (config.PlantUmlRequireTitle && !PlantUmlTitleRegex().IsMatch(content))
        {
            issues.Add(new WorkspaceLintIssue(
                $"puml-title:{rel}",
                "puml-design-code",
                WorkspaceLintSeverity.Warning,
                full,
                rel,
                1,
                "Diagram is missing a 'title' directive.",
                "Add a descriptive `title ...` line near the top of the diagram."));
        }

        if (config.PlantUmlDisallowHandwritten)
        {
            var m = PlantUmlHandwrittenRegex().Match(content);
            if (m.Success)
            {
                int lineNum = LineNumberAtOffset(content, m.Index);
                issues.Add(new WorkspaceLintIssue(
                    $"puml-hand:{rel}:{lineNum}",
                    "puml-design-code",
                    WorkspaceLintSeverity.Warning,
                    full,
                    rel,
                    lineNum,
                    "Handwritten style is disallowed by workspace design code.",
                    "Remove `skinparam handwritten true`."));
            }
        }

        if (config.PlantUmlRequireStandalone)
        {
            for (int i = 0; i < lines.Length; i++)
            {
                var trimmed = lines[i].Trim();
                if (trimmed.StartsWith('\'')) continue;
                var m = IncludeDirectiveRegex().Match(lines[i]);
                if (!m.Success) continue;
                var target = m.Groups[1].Value.Trim();
                if (target.StartsWith('<') && target.Contains('>')) continue;
                issues.Add(new WorkspaceLintIssue(
                    $"puml-standalone:{rel}:{i + 1}:{target}",
                    "puml-standalone",
                    WorkspaceLintSeverity.Warning,
                    full,
                    rel,
                    i + 1,
                    $"External !include '{target}' breaks standalone diagram portability.",
                    "Inline the required styling or definitions so this diagram renders identically everywhere."));
            }
        }

        if (config.PlantUmlRequireSmetanaForGraphvizDiagrams && RequiresSmetanaLayout(content) && !HasSmetanaPragma(content))
        {
            issues.Add(new WorkspaceLintIssue(
                $"puml-smetana:{rel}",
                "puml-smetana-required",
                WorkspaceLintSeverity.Warning,
                full,
                rel,
                1,
                "Non-sequence/non-activity diagram is missing '!pragma layout smetana'.",
                "Add `!pragma layout smetana` inside `' === Design Code Overrides ===` for Graphviz-free rendering."));
        }

        return issues;
    }

    private static List<WorkspaceLintIssue> LintMarkdownLinks(string full, string rel, string content, string? workspaceRoot)
    {
        var issues = new List<WorkspaceLintIssue>();
        var lines = content.Replace("\r\n", "\n").Split('\n');
        var fileDir = Path.GetDirectoryName(full) ?? string.Empty;
        bool inCodeFence = false;

        for (int i = 0; i < lines.Length; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
            {
                inCodeFence = !inCodeFence;
                continue;
            }
            if (inCodeFence) continue;

            foreach (Match m in MarkdownLinkRegex().Matches(lines[i]))
            {
                var rawTarget = m.Groups[1].Value.Trim();
                if (rawTarget.Length == 0 || rawTarget.StartsWith('#')) continue;
                var lower = rawTarget.ToLowerInvariant();
                if (lower.StartsWith("http://", StringComparison.Ordinal)
                    || lower.StartsWith("https://", StringComparison.Ordinal)
                    || lower.StartsWith("mailto:", StringComparison.Ordinal)
                    || lower.StartsWith("file://", StringComparison.Ordinal)
                    || lower.StartsWith("tel:", StringComparison.Ordinal)
                    || lower.StartsWith("data:", StringComparison.Ordinal)
                    || lower.StartsWith("conversation://", StringComparison.Ordinal))
                {
                    continue;
                }
                if (rawTarget.StartsWith('<') && rawTarget.EndsWith('>') && rawTarget.Length >= 2)
                    rawTarget = rawTarget[1..^1];
                int hashIdx = rawTarget.IndexOf('#');
                if (hashIdx >= 0) rawTarget = rawTarget[..hashIdx];
                int qIdx = rawTarget.IndexOf('?');
                if (qIdx >= 0) rawTarget = rawTarget[..qIdx];
                if (rawTarget.Length == 0) continue;

                var decoded = Uri.UnescapeDataString(rawTarget);
                var candidate = decoded.StartsWith('/')
                    ? (!string.IsNullOrWhiteSpace(workspaceRoot)
                        ? Path.GetFullPath(Path.Combine(workspaceRoot, decoded.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)))
                        : Path.GetFullPath(decoded))
                    : Path.GetFullPath(Path.Combine(fileDir, decoded.Replace('/', Path.DirectorySeparatorChar)));

                if (!File.Exists(candidate) && !Directory.Exists(candidate))
                {
                    issues.Add(new WorkspaceLintIssue(
                        $"md-link:{rel}:{i + 1}:{rawTarget}",
                        "md-broken-link",
                        WorkspaceLintSeverity.Warning,
                        full,
                        rel,
                        i + 1,
                        $"Broken relative Markdown link '{rawTarget}'.",
                        $"Update the path or create the referenced file relative to {Path.GetFileName(fileDir)}/."));
                }
            }
        }
        return issues;
    }

    private static HashSet<string> ExtractBpmnProcessIds(string xml)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in BpmnProcessIdRegex().Matches(xml))
            ids.Add(m.Groups[1].Value);
        return ids;
    }

    private static List<WorkspaceLintIssue> LintBpmn(string full, string rel, string content, HashSet<string> knownIds)
    {
        var issues = new List<WorkspaceLintIssue>();
        foreach (Match m in BpmnCallActivityRegex().Matches(content))
        {
            var called = m.Groups[1].Value.Trim();
            if (called.Length == 0 || called.Contains("${", StringComparison.Ordinal) || called.Contains("#{", StringComparison.Ordinal))
                continue;
            if (!knownIds.Contains(called))
            {
                int lineNum = LineNumberAtOffset(content, m.Index);
                issues.Add(new WorkspaceLintIssue(
                    $"bpmn-call:{rel}:{lineNum}:{called}",
                    "bpmn-unresolved-call-activity",
                    WorkspaceLintSeverity.Warning,
                    full,
                    rel,
                    lineNum,
                    $"CallActivity target process '{called}' was not found in the workspace.",
                    $"Ensure a BPMN file in this workspace defines `<bpmn:process id=\"{called}\">`."));
            }
        }
        return issues;
    }

    private static List<WorkspaceLintIssue> LintSql(string full, string rel, string content, TopographLintConfig config)
    {
        if (!config.CheckSqlPrimaryKeys && !config.CheckSqlForeignKeyIndexes) return [];
        var model = SqlSchemaParser.Parse(content);
        if (model.Tables.Count == 0) return [];

        var issues = new List<WorkspaceLintIssue>();
        foreach (var table in model.Tables)
        {
            var pkCols = new HashSet<string>(table.Columns.Where(c => c.IsPrimaryKey).Select(c => c.Name), StringComparer.OrdinalIgnoreCase);
            if (config.CheckSqlPrimaryKeys && pkCols.Count == 0)
            {
                issues.Add(new WorkspaceLintIssue(
                    $"sql-pk:{rel}:{table.DisplayName}",
                    "sql-missing-pk",
                    WorkspaceLintSeverity.Warning,
                    full,
                    rel,
                    table.Line,
                    $"Table '{table.DisplayName}' does not define a primary key.",
                    "Add a `PRIMARY KEY` column or composite primary key constraint."));
            }

            if (config.CheckSqlForeignKeyIndexes)
            {
                var leadingIdx = new HashSet<string>(
                    table.Indexes.Where(idx => idx.Columns.Count > 0).Select(idx => idx.Columns[0]),
                    StringComparer.OrdinalIgnoreCase);
                foreach (var fk in table.ForeignKeys)
                {
                    if (!pkCols.Contains(fk.SourceColumn) && !leadingIdx.Contains(fk.SourceColumn))
                    {
                        issues.Add(new WorkspaceLintIssue(
                            $"sql-fk-idx:{rel}:{table.DisplayName}.{fk.SourceColumn}",
                            "sql-unindexed-fk",
                            WorkspaceLintSeverity.Warning,
                            full,
                            rel,
                            fk.Line,
                            $"Foreign key '{table.DisplayName}.{fk.SourceColumn}' is not indexed.",
                            $"Add `CREATE INDEX idx_{table.Name}_{fk.SourceColumn} ON {table.DisplayName} ({fk.SourceColumn});`."));
                    }
                }
            }
        }
        return issues;
    }

    private static List<WorkspaceLintIssue> LintOpenApi(string full, string rel, string content)
    {
        var rootObj = StructuredDataDiffEngine.ParseStructuredValue(content);
        if (rootObj is not Dictionary<string, object?> rootDict) return [];

        var refs = new List<string>();
        CollectLocalRefs(rootDict, refs);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var issues = new List<WorkspaceLintIssue>();
        foreach (var r in refs)
        {
            if (!r.StartsWith("#/", StringComparison.Ordinal) || !seen.Add(r)) continue;
            if (!ResolveJsonPointer(r, rootDict))
            {
                issues.Add(new WorkspaceLintIssue(
                    $"openapi-ref:{rel}:{r}",
                    "openapi-broken-ref",
                    WorkspaceLintSeverity.Error,
                    full,
                    rel,
                    ApproxLine(r, content),
                    $"Unresolved OpenAPI $ref pointer '{r}'.",
                    "Check the component/definition path spelling in this specification."));
            }
        }
        return issues;
    }

    private static void CollectLocalRefs(object? node, List<string> outRefs)
    {
        if (node is Dictionary<string, object?> dict)
        {
            if (dict.TryGetValue("$ref", out var refObj) && refObj is string refStr)
                outRefs.Add(refStr);
            foreach (var v in dict.Values)
                CollectLocalRefs(v, outRefs);
        }
        else if (node is List<object?> list)
        {
            foreach (var item in list)
                CollectLocalRefs(item, outRefs);
        }
    }

    public static bool ResolveJsonPointer(string pointer, object? root)
    {
        if (!pointer.StartsWith("#/", StringComparison.Ordinal) || root is null) return false;
        var rawTokens = pointer[2..].Split('/');
        object? current = root;
        foreach (var raw in rawTokens)
        {
            var token = raw.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
            if (current is Dictionary<string, object?> dict)
            {
                if (!dict.TryGetValue(token, out var next)) return false;
                current = next;
            }
            else if (current is List<object?> arr && int.TryParse(token, out int idx) && idx >= 0 && idx < arr.Count)
            {
                current = arr[idx];
            }
            else return false;
        }
        return true;
    }

    private static string RelativePath(string fullPath, string rootPath)
    {
        try { return Path.GetRelativePath(rootPath, fullPath).Replace('\\', '/'); }
        catch { return Path.GetFileName(fullPath); }
    }

    private static int LineNumberAtOffset(string text, int offset)
    {
        int clamped = Math.Clamp(offset, 0, text.Length);
        int line = 1;
        for (int i = 0; i < clamped; i++)
            if (text[i] == '\n') line++;
        return line;
    }

    private static int ApproxLine(string token, string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
            if (lines[i].Contains(token, StringComparison.Ordinal)) return i + 1;
        return 1;
    }
}
