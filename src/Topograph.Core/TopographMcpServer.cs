using System.Text;
using System.Text.Json;

namespace Topograph.Core;

public sealed record TopographStructuredDiffResult(
    DiagramDocumentMode Mode,
    string BaseLabel,
    string TargetLabel,
    DiagramDiffReport Report,
    string? MigrationSql = null)
{
    public Dictionary<string, object?> ToDictionary()
    {
        var dict = new Dictionary<string, object?>
        {
            ["format"] = Mode.ToString().ToLowerInvariant(),
            ["strategy"] = Report.Strategy.WireValue(),
            ["baseLabel"] = BaseLabel,
            ["targetLabel"] = TargetLabel,
            ["counts"] = new Dictionary<string, object>
            {
                ["added"] = Report.Counts.Added,
                ["removed"] = Report.Counts.Removed,
                ["modified"] = Report.Counts.Modified,
                ["moved"] = Report.Counts.Moved,
                ["unchanged"] = Report.Counts.Unchanged,
                ["totalChanges"] = Report.Counts.TotalChanges
            },
            ["warnings"] = Report.Warnings,
            ["items"] = Report.Items.Select(item =>
            {
                var itemDict = new Dictionary<string, object?>
                {
                    ["id"] = item.Id,
                    ["kind"] = item.KindWire,
                    ["elementType"] = item.ElementType,
                    ["label"] = item.Label,
                    ["summary"] = item.Summary
                };
                if (item.BaseLine is int bl) itemDict["baseLine"] = bl;
                if (item.TargetLine is int tl) itemDict["targetLine"] = tl;
                if (item.SafePropertyDiffs.Count > 0)
                {
                    itemDict["propertyDiffs"] = item.SafePropertyDiffs.Select(pd =>
                    {
                        var p = new Dictionary<string, object?> { ["field"] = pd.Field };
                        if (pd.BeforeValue is not null) p["before"] = pd.BeforeValue;
                        if (pd.AfterValue is not null) p["after"] = pd.AfterValue;
                        return p;
                    }).ToList();
                }
                return itemDict;
            }).ToList()
        };
        if (!string.IsNullOrEmpty(MigrationSql)) dict["migrationSQL"] = MigrationSql;
        return dict;
    }

    public string ToMarkdown() =>
        CompareReportExporter.ToMarkdown(Report, BaseLabel, TargetLabel, MigrationSql);
}

public static class TopographDiffRunner
{
    public static TopographStructuredDiffResult DiffFiles(string basePath, string targetPath)
    {
        var baseSource = File.ReadAllText(basePath, Encoding.UTF8);
        var targetSource = File.ReadAllText(targetPath, Encoding.UTF8);
        var mode = BpmnSupport.DetectMode(targetPath, targetSource);
        return DiffSources(baseSource, targetSource, Path.GetFileName(basePath), Path.GetFileName(targetPath), mode);
    }

    public static TopographStructuredDiffResult DiffSources(
        string baseSource,
        string targetSource,
        string baseLabel,
        string targetLabel,
        DiagramDocumentMode mode)
    {
        switch (mode)
        {
            case DiagramDocumentMode.PlantUML:
            {
                var merged = PlantUmlDiffEngine.AnalyzeAndMerge(baseSource, targetSource);
                return new TopographStructuredDiffResult(mode, baseLabel, targetLabel, merged.Report);
            }
            case DiagramDocumentMode.Bpmn:
            {
                var report = BpmnDiffEngine.Diff(baseSource, targetSource);
                return new TopographStructuredDiffResult(mode, baseLabel, targetLabel, report);
            }
            case DiagramDocumentMode.Mermaid:
            {
                var report = MermaidDiffEngine.Diff(baseSource, targetSource);
                return new TopographStructuredDiffResult(mode, baseLabel, targetLabel, report);
            }
            case DiagramDocumentMode.SqlDdl:
            {
                var res = SqlSchemaDiffEngine.Diff(baseSource, targetSource);
                return new TopographStructuredDiffResult(mode, baseLabel, targetLabel, res.Report, res.MigrationSql);
            }
            case DiagramDocumentMode.Swagger:
            {
                var report = OpenApiDiffEngine.Diff(baseSource, targetSource);
                return new TopographStructuredDiffResult(mode, baseLabel, targetLabel, report);
            }
            case DiagramDocumentMode.JsonData:
            {
                var report = StructuredDataDiffEngine.Diff(baseSource, targetSource);
                return new TopographStructuredDiffResult(mode, baseLabel, targetLabel, report);
            }
            default:
            {
                var report = BuildLineDiffReport(baseSource, targetSource, mode);
                return new TopographStructuredDiffResult(mode, baseLabel, targetLabel, report);
            }
        }
    }

    private static DiagramDiffReport BuildLineDiffReport(string baseSource, string targetSource, DiagramDocumentMode mode)
    {
        var baseLines = (baseSource ?? string.Empty).Replace("\r\n", "\n").Split('\n');
        var targetLines = (targetSource ?? string.Empty).Replace("\r\n", "\n").Split('\n');
        var baseSet = new Dictionary<string, Queue<int>>(StringComparer.Ordinal);
        for (int i = 0; i < baseLines.Length; i++)
        {
            if (!baseSet.TryGetValue(baseLines[i], out var q))
            {
                q = new Queue<int>();
                baseSet[baseLines[i]] = q;
            }
            q.Enqueue(i + 1);
        }

        var matchedBase = new HashSet<int>();
        var items = new List<DiagramDiffItem>();
        int added = 0, removed = 0;
        for (int i = 0; i < targetLines.Length; i++)
        {
            var line = targetLines[i];
            if (baseSet.TryGetValue(line, out var q) && q.Count > 0)
            {
                matchedBase.Add(q.Dequeue());
            }
            else
            {
                added++;
                if (items.Count < 200)
                {
                    items.Add(new DiagramDiffItem(
                        $"add:{i}",
                        DiagramDiffKind.Added.WireValue(),
                        "line",
                        $"Line {i + 1}",
                        line.Trim(),
                        TargetLine: i + 1));
                }
            }
        }

        for (int i = 0; i < baseLines.Length; i++)
        {
            if (!matchedBase.Contains(i + 1))
            {
                removed++;
                if (items.Count < 200)
                {
                    items.Add(new DiagramDiffItem(
                        $"rem:{i}",
                        DiagramDiffKind.Removed.WireValue(),
                        "line",
                        $"Line {i + 1}",
                        baseLines[i].Trim(),
                        BaseLine: i + 1));
                }
            }
        }

        int unchanged = Math.Max(0, targetLines.Length - added);
        return new DiagramDiffReport(
            mode.ToString().ToLowerInvariant(),
            CompareStrategy.PlantUmlSvgOverlay.WireValue(),
            0, 0,
            new DiagramDiffCounts(added, removed, 0, 0, unchanged),
            items,
            [], [],
            new Dictionary<string, string>(StringComparer.Ordinal),
            items.Count >= 200 ? ["Diff truncated to first 200 line changes."] : []);
    }
}

/// <summary>
/// Local stdio JSON-RPC 2.0 MCP server for Topograph (`topograph mcp`).
/// </summary>
public sealed class TopographMcpServer : IAsyncDisposable
{
    private const string ProtocolVersion = "2024-11-05";
    private readonly PlantUmlRenderService _renderService = new();
    private static readonly JsonSerializerOptions CompactJson = new() { WriteIndented = false };
    private static readonly JsonSerializerOptions PrettyJson = new() { WriteIndented = true };

    public async Task<int> RunStdioAsync(CancellationToken ct = default)
    {
        var utf8NoBom = new UTF8Encoding(false);
        using var reader = new StreamReader(Console.OpenStandardInput(), utf8NoBom);
        using var writer = new StreamWriter(Console.OpenStandardOutput(), utf8NoBom) { AutoFlush = true, NewLine = "\n" };

        try
        {
            while (!ct.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                if (line is null) break;
                var trimmed = line.Trim();
                if (trimmed.Length == 0) continue;

                var response = await HandleJsonLineAsync(trimmed).ConfigureAwait(false);
                if (response is not null)
                {
                    try
                    {
                        await writer.WriteLineAsync(response).ConfigureAwait(false);
                    }
                    catch (IOException)
                    {
                        break;
                    }
                }
            }
        }
        finally
        {
            await _renderService.DisposeAsync().ConfigureAwait(false);
        }
        return 0;
    }

    public async Task<string?> HandleJsonLineAsync(string jsonLine)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(jsonLine);
        }
        catch
        {
            return MakeErrorResponse(null, -32700, "Parse error: invalid JSON");
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return MakeErrorResponse(null, -32700, "Parse error: expected JSON object");

            var root = doc.RootElement;
            if (!root.TryGetProperty("id", out var idEl))
            {
                // Notifications carry no `id` and expect no response
                return null;
            }

            object? idValue = idEl.ValueKind switch
            {
                JsonValueKind.String => idEl.GetString(),
                JsonValueKind.Number => idEl.TryGetInt64(out var l) ? l : idEl.GetDouble(),
                _ => null
            };

            var method = root.TryGetProperty("method", out var mEl) && mEl.ValueKind == JsonValueKind.String
                ? mEl.GetString() ?? string.Empty
                : string.Empty;

            var paramsEl = root.TryGetProperty("params", out var pEl) && pEl.ValueKind == JsonValueKind.Object
                ? pEl
                : default;

            switch (method)
            {
                case "initialize":
                {
                    var clientProto = GetStringArg(paramsEl, "protocolVersion");
                    var negotiated = string.IsNullOrEmpty(clientProto) ? ProtocolVersion : clientProto;
                    return MakeResultResponse(idValue, new Dictionary<string, object?>
                    {
                        ["protocolVersion"] = negotiated,
                        ["capabilities"] = new Dictionary<string, object?>
                        {
                            ["tools"] = new Dictionary<string, object?> { ["listChanged"] = false }
                        },
                        ["serverInfo"] = new Dictionary<string, object?>
                        {
                            ["name"] = "topograph",
                            ["version"] = TopographCli.Version
                        }
                    });
                }

                case "ping":
                    return MakeResultResponse(idValue, new Dictionary<string, object?>());

                case "tools/list":
                    return MakeResultResponse(idValue, new Dictionary<string, object?>
                    {
                        ["tools"] = ToolDefinitions()
                    });

                case "tools/call":
                {
                    var toolName = GetStringArg(paramsEl, "name");
                    if (string.IsNullOrEmpty(toolName))
                        return MakeErrorResponse(idValue, -32602, "Missing tool name in tools/call");
                    var argsEl = paramsEl.ValueKind == JsonValueKind.Object
                        && paramsEl.TryGetProperty("arguments", out var aEl)
                        && aEl.ValueKind == JsonValueKind.Object
                        ? aEl
                        : default;
                    var result = await CallToolAsync(toolName, argsEl).ConfigureAwait(false);
                    return MakeResultResponse(idValue, result);
                }

                case "resources/list":
                    return MakeResultResponse(idValue, new Dictionary<string, object?> { ["resources"] = Array.Empty<object>() });

                case "prompts/list":
                    return MakeResultResponse(idValue, new Dictionary<string, object?> { ["prompts"] = Array.Empty<object>() });

                default:
                    return MakeErrorResponse(idValue, -32601, $"Method not found: {method}");
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _renderService.DisposeAsync().ConfigureAwait(false);
    }

    public static List<Dictionary<string, object?>> ToolDefinitions() =>
    [
        new()
        {
            ["name"] = "topograph_workspace_catalog",
            ["description"] = "Scan a Topograph workspace folder and return common/, root sandbox/, and module canonical vs sandbox files, optional README frontmatter, paired baselines, and Git provenance.",
            ["inputSchema"] = new Dictionary<string, object?>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object?>
                {
                    ["workspace_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Absolute path to the workspace folder." },
                    ["module"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Optional module folder name filter." },
                    ["include_git"] = new Dictionary<string, object?> { ["type"] = "boolean", ["description"] = "Include latest Git commit & promotion flags (default true)." }
                },
                ["required"] = new[] { "workspace_path" }
            }
        },
        new()
        {
            ["name"] = "topograph_git_provenance",
            ["description"] = "Inspect exact Git commit provenance for a file (latest commit SHA, author, ISO date, subject, body, latest sandbox promote commit, and whether the file is promoted ahead of code).",
            ["inputSchema"] = new Dictionary<string, object?>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object?>
                {
                    ["file_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Absolute path to the tracked file." },
                    ["workspace_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Optional workspace/repository root path." },
                    ["limit"] = new Dictionary<string, object?> { ["type"] = "integer", ["description"] = "Max recent commits to return (default 15)." }
                },
                ["required"] = new[] { "file_path" }
            }
        },
        new()
        {
            ["name"] = "topograph_validate",
            ["description"] = "Validate a single diagram/spec file or lint an entire workspace directory (syntax, design-code, standalone/smetana rules, SQL PK/FK, OpenAPI $ref, broken Markdown links).",
            ["inputSchema"] = new Dictionary<string, object?>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object?>
                {
                    ["path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Absolute path to a file or workspace directory." },
                    ["lint"] = new Dictionary<string, object?> { ["type"] = "boolean", ["description"] = "Run workspace lint rules on a single file (default true)." },
                    ["strict"] = new Dictionary<string, object?> { ["type"] = "boolean", ["description"] = "Treat warnings as failures (default false)." }
                },
                ["required"] = new[] { "path" }
            }
        },
        new()
        {
            ["name"] = "topograph_render",
            ["description"] = "Render a PlantUML diagram to SVG, PNG, or JPEG file (or inline SVG string) using Topograph's bundled offline engine.",
            ["inputSchema"] = new Dictionary<string, object?>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object?>
                {
                    ["input_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Absolute path to a .puml file." },
                    ["code"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Inline PlantUML source (alternative to input_path)." },
                    ["output_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Optional output file path. Required for png/jpeg." },
                    ["format"] = new Dictionary<string, object?> { ["type"] = "string", ["enum"] = new[] { "svg", "png", "jpeg" }, ["description"] = "Output format (default svg)." },
                    ["scale"] = new Dictionary<string, object?> { ["type"] = "number", ["description"] = "Scale multiplier 1.0-8.0 (default 2.0)." }
                }
            }
        },
        new()
        {
            ["name"] = "topograph_diff",
            ["description"] = "Run Topograph's structured diff engine on two files, OR pass sandbox_path + workspace_path to auto-compare against the parent module baseline.",
            ["inputSchema"] = new Dictionary<string, object?>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object?>
                {
                    ["base_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Absolute path to base/old file." },
                    ["target_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Absolute path to target/new file." },
                    ["sandbox_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Absolute path to a file inside <module>/<sandbox>/ to auto-pair against <module>/<file>." },
                    ["workspace_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Workspace root path (used with sandbox_path)." },
                    ["format"] = new Dictionary<string, object?> { ["type"] = "string", ["enum"] = new[] { "json", "markdown" }, ["description"] = "Summary format (default json)." }
                }
            }
        },
        new()
        {
            ["name"] = "topograph_promote_sandbox",
            ["description"] = "Promote one or more files from <module>/<sandbox>/ into <module>/ (preserving the sandbox folder) and optionally create an atomic Git commit promote(<module>): ... with Promoted-From trailer.",
            ["inputSchema"] = new Dictionary<string, object?>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object?>
                {
                    ["workspace_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Absolute path to workspace root." },
                    ["paths"] = new Dictionary<string, object?> { ["type"] = "array", ["items"] = new Dictionary<string, object?> { ["type"] = "string" }, ["description"] = "Absolute paths to sandbox files or directories to promote." },
                    ["summary"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Short commit summary without promote() prefix." },
                    ["create_commit"] = new Dictionary<string, object?> { ["type"] = "boolean", ["description"] = "Create atomic Git promotion commit (default true)." }
                },
                ["required"] = new[] { "workspace_path", "paths" }
            }
        },
        new()
        {
            ["name"] = "topograph_impact_map",
            ["description"] = "Return cross-file and cross-module dependency edges (Markdown links, PlantUML includes, BPMN CallActivities, SQL FKs, sandbox overrides) for a workspace or single file.",
            ["inputSchema"] = new Dictionary<string, object?>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object?>
                {
                    ["workspace_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Absolute path to workspace root." },
                    ["file_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Optional absolute or relative path to focus dependencies/dependents on." }
                },
                ["required"] = new[] { "workspace_path" }
            }
        },
        new()
        {
            ["name"] = "topograph_openapi_to_puml",
            ["description"] = "Convert an OpenAPI 3.x / Swagger 2.0 JSON or YAML specification into a standalone PlantUML overview diagram (endpoints grouped by tag + schema entities).",
            ["inputSchema"] = new Dictionary<string, object?>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object?>
                {
                    ["input_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Absolute path to OpenAPI JSON or YAML file." },
                    ["workspace_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Optional workspace root to apply matching design-code template." },
                    ["include_smetana"] = new Dictionary<string, object?> { ["type"] = "boolean", ["description"] = "Include !pragma layout smetana (default true)." }
                },
                ["required"] = new[] { "input_path" }
            }
        },
        new()
        {
            ["name"] = "topograph_extract_ddl",
            ["description"] = "Extract PostgreSQL DDL from an EF Core *ModelSnapshot.cs file or migrations directory.",
            ["inputSchema"] = new Dictionary<string, object?>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object?>
                {
                    ["input_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Absolute path to snapshot file or migrations directory." },
                    ["output_path"] = new Dictionary<string, object?> { ["type"] = "string", ["description"] = "Optional output .sql path." },
                    ["idempotent"] = new Dictionary<string, object?> { ["type"] = "boolean", ["description"] = "Emit idempotent SQL guards (default true)." }
                },
                ["required"] = new[] { "input_path" }
            }
        },
        new()
        {
            ["name"] = "topograph_templates",
            ["description"] = "List all built-in and custom Topograph starter templates.",
            ["inputSchema"] = new Dictionary<string, object?>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object?>()
            }
        }
    ];

    private async Task<Dictionary<string, object?>> CallToolAsync(string name, JsonElement args)
    {
        try
        {
            switch (name)
            {
                case "topograph_workspace_catalog":
                {
                    var wsPath = GetStringArg(args, "workspace_path");
                    if (string.IsNullOrEmpty(wsPath)) return ToolError("Missing required argument 'workspace_path'.");
                    var module = GetStringArg(args, "module");
                    bool includeGit = GetBoolArg(args, "include_git") ?? true;
                    var catalog = WorkspaceTopology.BuildCatalog(Path.GetFullPath(wsPath), moduleFilter: module, includeGit: includeGit);
                    return ToolJson(catalog.ToDictionary());
                }

                case "topograph_git_provenance":
                {
                    var filePath = GetStringArg(args, "file_path");
                    if (string.IsNullOrEmpty(filePath)) return ToolError("Missing required argument 'file_path'.");
                    var fullFile = Path.GetFullPath(filePath);
                    var wsPath = GetStringArg(args, "workspace_path") ?? Path.GetDirectoryName(fullFile) ?? Environment.CurrentDirectory;
                    int limit = GetIntArg(args, "limit") ?? 15;
                    var snap = GitService.InspectRepository(Path.GetFullPath(wsPath), maxCommits: 5);
                    if (!snap.IsGitRepo || string.IsNullOrEmpty(snap.RepoRootPath))
                        return ToolError($"'{wsPath}' is not inside a Git repository.");
                    var prov = GitService.FileProvenance(fullFile, snap.RepoRootPath, maxCommits: limit);
                    if (prov is null)
                        return ToolError($"Could not resolve Git provenance for '{fullFile}'.");

                    static Dictionary<string, object?> MapCommit(GitDetailedCommit c) => new()
                    {
                        ["hash"] = c.Hash,
                        ["shortHash"] = c.ShortHash,
                        ["authorName"] = c.AuthorName,
                        ["isoDate"] = c.IsoDate,
                        ["relativeDate"] = c.RelativeDate,
                        ["subject"] = c.Subject,
                        ["body"] = c.Body,
                        ["isPromoteCommit"] = c.IsPromoteCommit,
                        ["promotedFrom"] = c.PromotedFrom
                    };

                    var payload = new Dictionary<string, object?>
                    {
                        ["ok"] = true,
                        ["relativePath"] = prov.RelativePath,
                        ["branch"] = snap.BranchName,
                        ["isPromotedAhead"] = prov.IsPromotedAhead,
                        ["recentCommits"] = prov.RecentCommits.Select(MapCommit).ToList()
                    };
                    if (prov.WorkingStatus is { } ws) payload["workingStatus"] = ws.ToString().ToLowerInvariant();
                    if (prov.LatestCommit is { } latest) payload["latestCommit"] = MapCommit(latest);
                    if (prov.LatestPromoteCommit is { } promote) payload["latestPromoteCommit"] = MapCommit(promote);
                    return ToolJson(payload);
                }

                case "topograph_validate":
                {
                    var path = GetStringArg(args, "path");
                    if (string.IsNullOrEmpty(path)) return ToolError("Missing required argument 'path'.");
                    var full = Path.GetFullPath(path);
                    bool runLint = GetBoolArg(args, "lint") ?? true;
                    bool strict = GetBoolArg(args, "strict") ?? false;

                    if (Directory.Exists(full))
                    {
                        var scan = WorkspaceScanner.Scan(full);
                        var (cfg, _) = TopographLintConfig.Load(full);
                        var files = WorkspaceLintEngine.CollectFiles(scan.RootNode, cfg.IgnoredPaths);
                        var report = WorkspaceLintEngine.LintWorkspace(full, files, overrideConfig: cfg);
                        bool failed = report.ErrorCount > 0 || (strict && report.WarningCount > 0);
                        return ToolJson(new Dictionary<string, object?>
                        {
                            ["ok"] = !failed,
                            ["mode"] = "workspace-lint",
                            ["workspacePath"] = report.WorkspacePath,
                            ["scannedFiles"] = report.ScannedFileCount,
                            ["errorCount"] = report.ErrorCount,
                            ["warningCount"] = report.WarningCount,
                            ["infoCount"] = report.InfoCount,
                            ["durationMs"] = report.DurationMs,
                            ["issues"] = report.Issues.Select(issue =>
                            {
                                var d = new Dictionary<string, object?>
                                {
                                    ["ruleID"] = issue.RuleId,
                                    ["severity"] = issue.Severity.WireValue(),
                                    ["file"] = issue.RelativePath,
                                    ["line"] = issue.Line,
                                    ["message"] = issue.Message
                                };
                                if (issue.Suggestion is not null) d["suggestion"] = issue.Suggestion;
                                return d;
                            }).ToList()
                        });
                    }

                    if (!File.Exists(full)) return ToolError($"Path does not exist: {full}");
                    var content = File.ReadAllText(full, Encoding.UTF8);
                    var mode = BpmnSupport.DetectMode(full, content);
                    DiagramSyntaxError? syntaxError = null;
                    int width = 0, height = 0;

                    switch (mode)
                    {
                        case DiagramDocumentMode.PlantUML:
                        {
                            var res = await _renderService.RenderSvgAsync(content, full).ConfigureAwait(false);
                            syntaxError = res.SyntaxError;
                            width = res.DiagramWidth;
                            height = res.DiagramHeight;
                            break;
                        }
                        case DiagramDocumentMode.Bpmn:
                            syntaxError = BpmnXmlValidator.Validate(content);
                            break;
                        case DiagramDocumentMode.Mermaid:
                            syntaxError = MermaidValidator.Validate(content);
                            break;
                        case DiagramDocumentMode.Whiteboard:
                            syntaxError = WhiteboardXmlValidator.Validate(content);
                            break;
                        case DiagramDocumentMode.SqlDdl:
                            syntaxError = SqlDdlValidator.Validate(content);
                            break;
                        case DiagramDocumentMode.Swagger:
                            syntaxError = SwaggerValidator.Validate(content);
                            break;
                        case DiagramDocumentMode.JsonData:
                            syntaxError = JsonDataValidator.Validate(content, full, JsonDataSupport.DetectFlavor(full, content));
                            break;
                        case DiagramDocumentMode.Markdown:
                            syntaxError = null;
                            break;
                    }

                    var payload = new Dictionary<string, object?>
                    {
                        ["ok"] = syntaxError is null,
                        ["valid"] = syntaxError is null,
                        ["mode"] = mode.ToString().ToLowerInvariant(),
                        ["file"] = full,
                        ["diagramWidth"] = width,
                        ["diagramHeight"] = height
                    };
                    if (syntaxError is not null)
                        payload["syntaxError"] = new Dictionary<string, object?> { ["line"] = syntaxError.Line, ["message"] = syntaxError.Message };

                    if (runLint)
                    {
                        var wsRoot = FindWorkspaceRoot(Path.GetDirectoryName(full) ?? Environment.CurrentDirectory);
                        var (cfg, _) = TopographLintConfig.Load(wsRoot);
                        var lintIssues = WorkspaceLintEngine.LintFile(full, content, wsRoot, config: cfg, detectedMode: mode);
                        int errs = lintIssues.Count(i => i.Severity == WorkspaceLintSeverity.Error);
                        int warns = lintIssues.Count(i => i.Severity == WorkspaceLintSeverity.Warning);
                        payload["lintErrorCount"] = errs;
                        payload["lintWarningCount"] = warns;
                        payload["lintIssues"] = lintIssues.Select(issue =>
                        {
                            var d = new Dictionary<string, object?>
                            {
                                ["ruleID"] = issue.RuleId,
                                ["severity"] = issue.Severity.WireValue(),
                                ["line"] = issue.Line,
                                ["message"] = issue.Message
                            };
                            if (issue.Suggestion is not null) d["suggestion"] = issue.Suggestion;
                            return d;
                        }).ToList();
                        if (errs > 0 || (strict && warns > 0)) payload["ok"] = false;
                    }
                    return ToolJson(payload);
                }

                case "topograph_render":
                {
                    var inputPath = GetStringArg(args, "input_path");
                    var code = GetStringArg(args, "code");
                    if (inputPath is null && code is null)
                        return ToolError("Provide either 'input_path' or 'code'.");

                    var docPath = inputPath is not null ? Path.GetFullPath(inputPath) : null;
                    var source = code ?? File.ReadAllText(docPath!, Encoding.UTF8);
                    var format = (GetStringArg(args, "format") ?? "svg").ToLowerInvariant();
                    double scale = GetDoubleArg(args, "scale") ?? 2.0;
                    var outputPath = GetStringArg(args, "output_path");

                    if (format == "svg")
                    {
                        var res = await _renderService.RenderSvgAsync(source, docPath).ConfigureAwait(false);
                        if (res.SyntaxError is { } err)
                            return ToolJson(new Dictionary<string, object?> { ["ok"] = false, ["syntaxError"] = new Dictionary<string, object?> { ["line"] = err.Line, ["message"] = err.Message } }, isError: true);

                        if (!string.IsNullOrEmpty(outputPath))
                        {
                            var outFull = Path.GetFullPath(outputPath);
                            var dir = Path.GetDirectoryName(outFull);
                            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                            File.WriteAllBytes(outFull, res.SvgData);
                            return ToolJson(new Dictionary<string, object?>
                            {
                                ["ok"] = true, ["format"] = "svg", ["outputPath"] = outFull,
                                ["diagramWidth"] = res.DiagramWidth, ["diagramHeight"] = res.DiagramHeight,
                                ["bytes"] = res.SvgData.Length
                            });
                        }
                        return ToolJson(new Dictionary<string, object?>
                        {
                            ["ok"] = true, ["format"] = "svg",
                            ["diagramWidth"] = res.DiagramWidth, ["diagramHeight"] = res.DiagramHeight,
                            ["svg"] = res.SvgString
                        });
                    }
                    if (format is "png" or "jpeg")
                    {
                        if (string.IsNullOrEmpty(outputPath))
                            return ToolError($"'output_path' is required when format is '{format}'.");
                        var outFull = Path.GetFullPath(outputPath);
                        var dir = Path.GetDirectoryName(outFull);
                        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                        if (format == "png")
                        {
                            var res = await _renderService.ExportHighResPngAsync(source, 0, new JpegSizingMode.ScaleMultiplier(scale), docPath).ConfigureAwait(false);
                            File.WriteAllBytes(outFull, res.PngData);
                            return ToolJson(new Dictionary<string, object?> { ["ok"] = true, ["format"] = "png", ["outputPath"] = outFull, ["pixelWidth"] = res.PixelWidth, ["pixelHeight"] = res.PixelHeight, ["bytes"] = res.PngData.Length });
                        }
                        else
                        {
                            var bgHex = DiagramParamsSyncEngine.Parse(source).CanvasBackgroundColor ?? "#FFFFFF";
                            var res = await _renderService.ExportHighResJpegAsync(source, 0, new JpegExportOptions
                            {
                                SizingMode = new JpegSizingMode.ScaleMultiplier(scale),
                                Quality = 0.95,
                                BackgroundColorHex = bgHex
                            }, docPath).ConfigureAwait(false);
                            File.WriteAllBytes(outFull, res.JpegData);
                            return ToolJson(new Dictionary<string, object?> { ["ok"] = true, ["format"] = "jpeg", ["outputPath"] = outFull, ["pixelWidth"] = res.PixelWidth, ["pixelHeight"] = res.PixelHeight, ["bytes"] = res.JpegData.Length });
                        }
                    }
                    return ToolError($"Unsupported format '{format}'. Expected svg, png, or jpeg.");
                }

                case "topograph_diff":
                {
                    var outFormat = (GetStringArg(args, "format") ?? "json").ToLowerInvariant();
                    var sandboxPath = GetStringArg(args, "sandbox_path");
                    string basePath, targetPath;
                    if (!string.IsNullOrEmpty(sandboxPath))
                    {
                        var fullSandbox = Path.GetFullPath(sandboxPath);
                        var wsPath = GetStringArg(args, "workspace_path")
                            ?? FindWorkspaceRoot(Path.GetDirectoryName(fullSandbox) ?? Environment.CurrentDirectory);
                        var (cfg, _) = TopographLintConfig.Load(wsPath);
                        var cp = WorkspaceTopology.GetCounterpart(fullSandbox, wsPath, cfg);
                        if (cp is null || !cp.IsSandboxToCanonical)
                            return ToolError($"'{sandboxPath}' is not inside a module sandbox folder (<module>/{cfg.SandboxFolderName}/<file>).");
                        if (!cp.Exists)
                        {
                            var targetSource = File.ReadAllText(fullSandbox, Encoding.UTF8);
                            var mode = BpmnSupport.DetectMode(fullSandbox, targetSource);
                            var res = TopographDiffRunner.DiffSources(string.Empty, targetSource, $"{cp.RelativePath} (new \u2014 no baseline)", Path.GetFileName(fullSandbox), mode);
                            return outFormat == "markdown" ? ToolText(res.ToMarkdown()) : ToolJson(res.ToDictionary());
                        }
                        basePath = cp.FullPath;
                        targetPath = fullSandbox;
                    }
                    else
                    {
                        var bp = GetStringArg(args, "base_path");
                        var tp = GetStringArg(args, "target_path");
                        if (string.IsNullOrEmpty(bp) || string.IsNullOrEmpty(tp))
                            return ToolError("Provide either ('base_path' and 'target_path') or 'sandbox_path'.");
                        basePath = Path.GetFullPath(bp);
                        targetPath = Path.GetFullPath(tp);
                    }

                    var diffRes = TopographDiffRunner.DiffFiles(basePath, targetPath);
                    return outFormat == "markdown" ? ToolText(diffRes.ToMarkdown()) : ToolJson(diffRes.ToDictionary());
                }

                case "topograph_promote_sandbox":
                {
                    var wsPath = GetStringArg(args, "workspace_path");
                    var paths = GetStringListArg(args, "paths");
                    if (string.IsNullOrEmpty(wsPath) || paths.Count == 0)
                        return ToolError("Missing required arguments 'workspace_path' and 'paths'.");
                    var wsRoot = Path.GetFullPath(wsPath);
                    var (cfg, _) = TopographLintConfig.Load(wsRoot);
                    var resolvedPaths = paths.Select(p => Path.IsPathRooted(p) ? Path.GetFullPath(p) : Path.GetFullPath(Path.Combine(wsRoot, p))).ToList();
                    var summary = GetStringArg(args, "summary");
                    bool createCommit = GetBoolArg(args, "create_commit") ?? true;
                    var result = GitService.PromoteSandboxFiles(resolvedPaths, wsRoot, cfg.SandboxFolderName, summary, createCommit);
                    var payload = new Dictionary<string, object?>
                    {
                        ["ok"] = true,
                        ["promotedCount"] = result.PromotedFiles.Count,
                        ["promotedFiles"] = result.PromotedFiles.Select(p => new Dictionary<string, object?>
                        {
                            ["from"] = p.SourceRelativePath,
                            ["to"] = p.DestinationRelativePath,
                            ["module"] = p.ModuleName,
                            ["replacedExistingBaseline"] = p.ReplacedExistingBaseline
                        }).ToList(),
                        ["warnings"] = result.SafeWarnings
                    };
                    if (result.CommitHash is not null) payload["commitHash"] = result.CommitHash;
                    if (result.CommitShortHash is not null) payload["commitShortHash"] = result.CommitShortHash;
                    if (result.CommitSubject is not null) payload["commitSubject"] = result.CommitSubject;
                    return ToolJson(payload);
                }

                case "topograph_impact_map":
                {
                    var wsPath = GetStringArg(args, "workspace_path");
                    if (string.IsNullOrEmpty(wsPath)) return ToolError("Missing required argument 'workspace_path'.");
                    var wsRoot = Path.GetFullPath(wsPath);
                    var graph = WorkspaceImpactEngine.BuildGraph(wsRoot);
                    var focusPath = GetStringArg(args, "file_path");
                    if (!string.IsNullOrEmpty(focusPath))
                    {
                        var relFocus = WorkspaceTopology.TryRelativeNormalized(focusPath, wsRoot) ?? focusPath.Replace('\\', '/');
                        var sub = graph.Neighborhood(relFocus, maxHops: 2);
                        var dict = sub.ToDictionary();
                        dict["ok"] = true;
                        dict["focusFile"] = relFocus;
                        dict["upstreamCount"] = graph.UpstreamDependents(relFocus).Count;
                        dict["downstreamCount"] = graph.DownstreamDependencies(relFocus).Count;
                        return ToolJson(dict);
                    }
                    var fullDict = graph.ToDictionary();
                    fullDict["ok"] = true;
                    return ToolJson(fullDict);
                }

                case "topograph_openapi_to_puml":
                {
                    var inputPath = GetStringArg(args, "input_path");
                    if (string.IsNullOrEmpty(inputPath)) return ToolError("Missing required argument 'input_path'.");
                    var specSource = File.ReadAllText(Path.GetFullPath(inputPath), Encoding.UTF8);
                    bool includeSmetana = GetBoolArg(args, "include_smetana") ?? true;
                    string? designTpl = null;
                    var wsPath = GetStringArg(args, "workspace_path");
                    if (!string.IsNullOrEmpty(wsPath))
                    {
                        var wsRoot = Path.GetFullPath(wsPath);
                        var (cfg, _) = TopographLintConfig.Load(wsRoot);
                        var tplPath = WorkspaceTopology.ResolveDesignCodeTemplate("class Endpoint", wsRoot, cfg);
                        if (tplPath is not null)
                        {
                            try { designTpl = File.ReadAllText(tplPath, Encoding.UTF8); } catch { }
                        }
                    }
                    var puml = OpenApiToPlantUmlConverter.Convert(specSource, designTpl, includeSmetana);
                    return ToolText(puml);
                }

                case "topograph_extract_ddl":
                {
                    var inputPath = GetStringArg(args, "input_path");
                    if (string.IsNullOrEmpty(inputPath)) return ToolError("Missing required argument 'input_path'.");
                    bool idempotent = GetBoolArg(args, "idempotent") ?? true;
                    var res = EfMigrationExtractor.Extract(Path.GetFullPath(inputPath), idempotent);
                    var outPath = GetStringArg(args, "output_path");
                    if (!string.IsNullOrEmpty(outPath))
                    {
                        var outFull = Path.GetFullPath(outPath);
                        var dir = Path.GetDirectoryName(outFull);
                        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                        File.WriteAllText(outFull, res.Sql, new UTF8Encoding(false));
                        return ToolJson(new Dictionary<string, object?>
                        {
                            ["ok"] = true, ["outputPath"] = outFull,
                            ["tableCount"] = res.TableCount, ["relationCount"] = res.RelationCount, ["enumCount"] = res.EnumCount
                        });
                    }
                    return ToolJson(new Dictionary<string, object?>
                    {
                        ["ok"] = true, ["tableCount"] = res.TableCount,
                        ["relationCount"] = res.RelationCount, ["enumCount"] = res.EnumCount,
                        ["sql"] = res.Sql
                    });
                }

                case "topograph_templates":
                {
                    var list = new TemplateStore().LoadTemplates()
                        .Select(t => new Dictionary<string, object?>
                        {
                            ["id"] = t.Id,
                            ["name"] = t.Name,
                            ["kind"] = t.Kind.DisplayName(),
                            ["isBuiltIn"] = t.IsBuiltIn
                        }).ToList();
                    return ToolJson(new Dictionary<string, object?> { ["ok"] = true, ["count"] = list.Count, ["templates"] = list });
                }

                default:
                    return ToolError($"Unknown tool '{name}'.");
            }
        }
        catch (Exception ex)
        {
            return ToolError(ex.Message);
        }
    }

    private static string FindWorkspaceRoot(string startDir)
    {
        var cur = Path.GetFullPath(startDir);
        for (int i = 0; i < 8; i++)
        {
            if (File.Exists(Path.Combine(cur, TopographLintConfig.ConfigFilename))
                || Directory.Exists(Path.Combine(cur, ".git"))
                || File.Exists(Path.Combine(cur, ".git")))
            {
                return cur;
            }
            var parent = Path.GetDirectoryName(cur);
            if (string.IsNullOrEmpty(parent) || string.Equals(parent, cur, StringComparison.OrdinalIgnoreCase)) break;
            cur = parent;
        }
        return Path.GetFullPath(startDir);
    }

    private static string? GetStringArg(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;

    private static bool? GetBoolArg(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var el) && el.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? el.GetBoolean()
            : null;

    private static int? GetIntArg(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var v)
            ? v
            : null;

    private static double? GetDoubleArg(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Number
            ? el.GetDouble()
            : null;

    private static List<string> GetStringListArg(JsonElement obj, string name)
    {
        var list = new List<string>();
        if (obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in el.EnumerateArray())
                if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } s)
                    list.Add(s);
        }
        return list;
    }

    private static Dictionary<string, object?> ToolJson(object obj, bool isError = false)
    {
        var text = JsonSerializer.Serialize(obj, PrettyJson);
        return ToolText(text, isError);
    }

    private static Dictionary<string, object?> ToolText(string text, bool isError = false) => new()
    {
        ["content"] = new[] { new Dictionary<string, object?> { ["type"] = "text", ["text"] = text } },
        ["isError"] = isError
    };

    private static Dictionary<string, object?> ToolError(string message) =>
        ToolText($"Error: {message}", isError: true);

    private static string MakeResultResponse(object? id, object result) =>
        JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["result"] = result
        }, CompactJson);

    private static string MakeErrorResponse(object? id, int code, string message) =>
        JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["error"] = new Dictionary<string, object?> { ["code"] = code, ["message"] = message }
        }, CompactJson);
}
