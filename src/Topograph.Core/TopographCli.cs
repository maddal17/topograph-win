using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Topograph.Core;

public static class TopographCli
{
    public const string Version = "2.0.0";

    private static readonly HashSet<string> HandledSubcommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "render", "validate", "encode", "templates", "extract-ddl", "diff", "promote", "provenance", "impact", "mcp", "help", "--help", "-h", "--version", "-v"
    };

    public static bool ShouldHandle(string[] args) =>
        args.Length >= 1 && HandledSubcommands.Contains(args[0]);

    public enum OutputFormat
    {
        Png,
        Jpeg,
        Svg
    }

    public sealed class RenderCommandOptions
    {
        public string? InputPath { get; set; }
        public string? InlineCode { get; set; }
        public string? BaseDir { get; set; }
        public string? OutputPath { get; set; }
        public OutputFormat Format { get; set; } = OutputFormat.Png;
        public double? Scale { get; set; }
        public int? CustomWidth { get; set; }
        public double Quality { get; set; } = 0.95;
        public string? BackgroundColorHex { get; set; }
        public string? Theme { get; set; }
        public LayoutDirection? Direction { get; set; }
        public LineRoutingType? LineType { get; set; }
        public bool NoShadow { get; set; }
        public bool JsonOutput { get; set; }
    }

    public sealed class ValidateCommandOptions
    {
        public string? InputPath { get; set; }
        public string? InlineCode { get; set; }
        public string? BaseDir { get; set; }
        public bool JsonOutput { get; set; }
        public bool RunLint { get; set; }
        public bool StrictLint { get; set; }
    }

    public sealed class EncodeCommandOptions
    {
        public string? InputPath { get; set; }
        public string? InlineCode { get; set; }
        public bool JsonOutput { get; set; }
    }

    public sealed class TemplatesCommandOptions
    {
        public bool JsonOutput { get; set; }
    }

    public sealed class ExtractDdlCommandOptions
    {
        public string InputPath { get; set; } = string.Empty;
        public string? OutputPath { get; set; }
        public bool Idempotent { get; set; } = true;
        public bool JsonOutput { get; set; }
    }

    public sealed class DiffCommandOptions
    {
        public string BasePath { get; set; } = string.Empty;
        public string TargetPath { get; set; } = string.Empty;
        public string OutputFormat { get; set; } = "markdown";
        public bool JsonOutput { get; set; }
    }

    public sealed class PromoteCommandOptions
    {
        public List<string> Paths { get; set; } = [];
        public string? WorkspacePath { get; set; }
        public string? Message { get; set; }
        public bool CreateCommit { get; set; } = true;
        public bool JsonOutput { get; set; }
    }

    public sealed class ProvenanceCommandOptions
    {
        public string Path { get; set; } = string.Empty;
        public string? WorkspacePath { get; set; }
        public int Limit { get; set; } = 15;
        public bool JsonOutput { get; set; }
    }

    public sealed class ImpactCommandOptions
    {
        public string WorkspacePath { get; set; } = string.Empty;
        public string? FocusFile { get; set; }
        public bool JsonOutput { get; set; }
    }

    public abstract record CliCommand
    {
        public sealed record Render(RenderCommandOptions Options) : CliCommand;
        public sealed record Validate(ValidateCommandOptions Options) : CliCommand;
        public sealed record Encode(EncodeCommandOptions Options) : CliCommand;
        public sealed record Templates(TemplatesCommandOptions Options) : CliCommand;
        public sealed record ExtractDdl(ExtractDdlCommandOptions Options) : CliCommand;
        public sealed record Diff(DiffCommandOptions Options) : CliCommand;
        public sealed record Promote(PromoteCommandOptions Options) : CliCommand;
        public sealed record Provenance(ProvenanceCommandOptions Options) : CliCommand;
        public sealed record Impact(ImpactCommandOptions Options) : CliCommand;
        public sealed record Mcp : CliCommand;
        public sealed record Help : CliCommand;
        public sealed record ShowVersion : CliCommand;
    }

    public sealed class CliParseException(string message) : Exception(message);

    public static CliCommand Parse(string[] args)
    {
        if (args.Length == 0) return new CliCommand.Help();
        var sub = args[0].ToLowerInvariant();
        var tail = args.Length > 1 ? args[1..] : [];

        return sub switch
        {
            "help" or "--help" or "-h" => new CliCommand.Help(),
            "--version" or "-v" => new CliCommand.ShowVersion(),
            "render" => ParseRender(tail),
            "validate" => ParseValidate(tail),
            "encode" => ParseEncode(tail),
            "templates" => ParseTemplates(tail),
            "extract-ddl" => ParseExtractDdl(tail),
            "diff" => ParseDiff(tail),
            "promote" => ParsePromote(tail),
            "provenance" => ParseProvenance(tail),
            "impact" => ParseImpact(tail),
            "mcp" => new CliCommand.Mcp(),
            _ => throw new CliParseException($"Unknown subcommand '{args[0]}'. Run `topograph --help` for usage.")
        };
    }

    private static CliCommand ParseRender(string[] args)
    {
        var opts = new RenderCommandOptions();
        OutputFormat? explicitFormat = null;

        for (int idx = 0; idx < args.Length; idx++)
        {
            var arg = args[idx];
            switch (arg)
            {
                case "-h":
                case "--help":
                    return new CliCommand.Help();
                case "-i":
                case "--input":
                    AssignInputPath(RequireValue(arg, args, ref idx), opts);
                    break;
                case "--code":
                    AssignInlineCode(RequireValue(arg, args, ref idx), opts);
                    break;
                case "--base-dir":
                    opts.BaseDir = RequireValue(arg, args, ref idx);
                    break;
                case "-o":
                case "--output":
                    opts.OutputPath = RequireValue(arg, args, ref idx);
                    break;
                case "-f":
                case "--format":
                    var fmtVal = RequireValue(arg, args, ref idx).ToLowerInvariant();
                    explicitFormat = fmtVal switch
                    {
                        "png" => OutputFormat.Png,
                        "jpg" or "jpeg" => OutputFormat.Jpeg,
                        "svg" => OutputFormat.Svg,
                        _ => throw new CliParseException($"Unsupported format '{fmtVal}'. Expected png, jpeg, or svg.")
                    };
                    break;
                case "--scale":
                    var scRaw = RequireValue(arg, args, ref idx);
                    if (!double.TryParse(scRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out double sc) || sc < 1.0 || sc > 8.0)
                        throw new CliParseException($"Invalid --scale '{scRaw}'. Expected a number between 1.0 and 8.0.");
                    opts.Scale = sc;
                    break;
                case "--width":
                    var wRaw = RequireValue(arg, args, ref idx);
                    if (!int.TryParse(wRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int w) || w < 200 || w > 10000)
                        throw new CliParseException($"Invalid --width '{wRaw}'. Expected an integer between 200 and 10000.");
                    opts.CustomWidth = w;
                    break;
                case "--quality":
                    var qRaw = RequireValue(arg, args, ref idx);
                    if (!double.TryParse(qRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out double q) || q < 0.5 || q > 1.0)
                        throw new CliParseException($"Invalid --quality '{qRaw}'. Expected a number between 0.5 and 1.0.");
                    opts.Quality = q;
                    break;
                case "--background":
                    var bgRaw = RequireValue(arg, args, ref idx);
                    var normBg = DiagramParamsSyncEngine.NormalizeHex(bgRaw)
                        ?? throw new CliParseException($"Invalid --background '{bgRaw}'. Expected a 3- or 6-digit hex color (e.g. #FFFFFF).");
                    opts.BackgroundColorHex = normBg;
                    break;
                case "--theme":
                    opts.Theme = RequireValue(arg, args, ref idx);
                    break;
                case "--direction":
                    var dRaw = RequireValue(arg, args, ref idx).ToLowerInvariant();
                    opts.Direction = dRaw switch
                    {
                        "tb" or "top-to-bottom" or "top_to_bottom" => LayoutDirection.TopToBottom,
                        "lr" or "left-to-right" or "left_to_right" => LayoutDirection.LeftToRight,
                        _ => throw new CliParseException($"Invalid --direction '{dRaw}'. Expected 'tb' or 'lr'.")
                    };
                    break;
                case "--linetype":
                    var ltRaw = RequireValue(arg, args, ref idx).ToLowerInvariant();
                    opts.LineType = ltRaw switch
                    {
                        "curved" => LineRoutingType.CurvedDefault,
                        "ortho" or "orthogonal" => LineRoutingType.Orthogonal,
                        "polyline" => LineRoutingType.Polyline,
                        _ => throw new CliParseException($"Invalid --linetype '{ltRaw}'. Expected curved, ortho, or polyline.")
                    };
                    break;
                case "--no-shadow":
                    opts.NoShadow = true;
                    break;
                case "--json":
                    opts.JsonOutput = true;
                    break;
                default:
                    if (arg.StartsWith('-') && arg != "-")
                        throw new CliParseException($"Unknown flag '{arg}' for `render`.");
                    AssignInputPath(arg, opts);
                    break;
            }
        }

        if (opts.InputPath is null && opts.InlineCode is null)
            throw new CliParseException("Missing input for `render`. Provide `<file.puml>`, `-i <path>`, `-i -`, or `--code \"...\"`.");
        if (opts.Scale is not null && opts.CustomWidth is not null)
            throw new CliParseException("Flags --scale and --width are mutually exclusive.");

        if (explicitFormat is { } fmt)
        {
            opts.Format = fmt;
        }
        else if (opts.OutputPath is { Length: > 0 } outP && outP != "-")
        {
            opts.Format = Path.GetExtension(outP).TrimStart('.').ToLowerInvariant() switch
            {
                "jpg" or "jpeg" => OutputFormat.Jpeg,
                "svg" => OutputFormat.Svg,
                _ => OutputFormat.Png
            };
        }
        else
        {
            opts.Format = OutputFormat.Png;
        }

        if (opts.OutputPath == "-" && opts.JsonOutput)
            throw new CliParseException("Cannot combine `-o -` (binary stdout) with `--json`.");

        if (opts.OutputPath is null)
        {
            if (opts.InputPath is { Length: > 0 } inPath && inPath != "-")
            {
                var fullIn = Path.GetFullPath(inPath);
                var dir = Path.GetDirectoryName(fullIn) ?? Environment.CurrentDirectory;
                var stem = Path.GetFileNameWithoutExtension(fullIn);
                var ext = opts.Format switch
                {
                    OutputFormat.Jpeg => "jpg",
                    OutputFormat.Svg => "svg",
                    _ => "png"
                };
                opts.OutputPath = Path.Combine(dir, $"{stem}.{ext}");
            }
            else
            {
                throw new CliParseException("When reading from stdin or `--code`, `-o/--output <path>` (or `-o -`) is required.");
            }
        }

        return new CliCommand.Render(opts);
    }

    private static CliCommand ParseValidate(string[] args)
    {
        var opts = new ValidateCommandOptions();
        for (int idx = 0; idx < args.Length; idx++)
        {
            var arg = args[idx];
            switch (arg)
            {
                case "-h":
                case "--help":
                    return new CliCommand.Help();
                case "-i":
                case "--input":
                    var ip = RequireValue(arg, args, ref idx);
                    if (opts.InlineCode is not null) throw new CliParseException($"Input file (`{ip}`) and `--code` are mutually exclusive.");
                    if (opts.InputPath is not null) throw new CliParseException("Only one input source may be specified.");
                    opts.InputPath = ip;
                    break;
                case "--code":
                    var ic = RequireValue(arg, args, ref idx);
                    if (opts.InputPath is not null) throw new CliParseException("`--code` and file/stdin input are mutually exclusive.");
                    if (opts.InlineCode is not null) throw new CliParseException("`--code` may only be specified once.");
                    opts.InlineCode = ic;
                    break;
                case "--base-dir":
                    opts.BaseDir = RequireValue(arg, args, ref idx);
                    break;
                case "--json":
                    opts.JsonOutput = true;
                    break;
                case "--lint":
                    opts.RunLint = true;
                    break;
                case "--strict":
                    opts.StrictLint = true;
                    opts.RunLint = true;
                    break;
                default:
                    if (arg.StartsWith('-') && arg != "-")
                        throw new CliParseException($"Unknown flag '{arg}' for `validate`.");
                    if (opts.InlineCode is not null) throw new CliParseException($"Input file (`{arg}`) and `--code` are mutually exclusive.");
                    if (opts.InputPath is not null) throw new CliParseException("Only one input source may be specified.");
                    opts.InputPath = arg;
                    break;
            }
        }

        if (opts.InputPath is null && opts.InlineCode is null)
            throw new CliParseException("Missing input for `validate`. Provide `<file-or-dir>`, `-i <path>`, `-i -`, or `--code \"...\"`.");

        return new CliCommand.Validate(opts);
    }

    private static CliCommand ParseEncode(string[] args)
    {
        var opts = new EncodeCommandOptions();
        for (int idx = 0; idx < args.Length; idx++)
        {
            var arg = args[idx];
            switch (arg)
            {
                case "-h":
                case "--help":
                    return new CliCommand.Help();
                case "-i":
                case "--input":
                    var ip = RequireValue(arg, args, ref idx);
                    if (opts.InlineCode is not null) throw new CliParseException($"Input file (`{ip}`) and `--code` are mutually exclusive.");
                    if (opts.InputPath is not null) throw new CliParseException("Only one input source may be specified.");
                    opts.InputPath = ip;
                    break;
                case "--code":
                    var ic = RequireValue(arg, args, ref idx);
                    if (opts.InputPath is not null) throw new CliParseException("`--code` and file/stdin input are mutually exclusive.");
                    if (opts.InlineCode is not null) throw new CliParseException("`--code` may only be specified once.");
                    opts.InlineCode = ic;
                    break;
                case "--json":
                    opts.JsonOutput = true;
                    break;
                default:
                    if (arg.StartsWith('-') && arg != "-")
                        throw new CliParseException($"Unknown flag '{arg}' for `encode`.");
                    if (opts.InlineCode is not null) throw new CliParseException($"Input file (`{arg}`) and `--code` are mutually exclusive.");
                    if (opts.InputPath is not null) throw new CliParseException("Only one input source may be specified.");
                    opts.InputPath = arg;
                    break;
            }
        }

        if (opts.InputPath is null && opts.InlineCode is null)
            throw new CliParseException("Missing input for `encode`. Provide `<file.puml>`, `-i <path>`, `-i -`, or `--code \"...\"`.");

        return new CliCommand.Encode(opts);
    }

    private static CliCommand ParseTemplates(string[] args)
    {
        var opts = new TemplatesCommandOptions();
        foreach (var arg in args)
        {
            switch (arg)
            {
                case "-h":
                case "--help":
                    return new CliCommand.Help();
                case "--json":
                    opts.JsonOutput = true;
                    break;
                default:
                    throw new CliParseException($"Unknown flag '{arg}' for `templates`.");
            }
        }
        return new CliCommand.Templates(opts);
    }

    private static CliCommand ParseExtractDdl(string[] args)
    {
        var opts = new ExtractDdlCommandOptions();
        string? inputPath = null;
        for (int idx = 0; idx < args.Length; idx++)
        {
            var arg = args[idx];
            switch (arg)
            {
                case "-h":
                case "--help":
                    return new CliCommand.Help();
                case "-o":
                case "--output":
                    opts.OutputPath = RequireValue(arg, args, ref idx);
                    break;
                case "--idempotent":
                    opts.Idempotent = true;
                    break;
                case "--no-idempotent":
                    opts.Idempotent = false;
                    break;
                case "--json":
                    opts.JsonOutput = true;
                    break;
                default:
                    if (arg.StartsWith('-'))
                        throw new CliParseException($"Unknown flag '{arg}' for `extract-ddl`.");
                    if (inputPath is not null)
                        throw new CliParseException("Only one input path may be specified for `extract-ddl`.");
                    inputPath = arg;
                    break;
            }
        }
        if (inputPath is null)
            throw new CliParseException("Missing input path for `extract-ddl`. Provide a `*ModelSnapshot.cs` file or migrations directory.");
        opts.InputPath = inputPath;
        return new CliCommand.ExtractDdl(opts);
    }

    private static CliCommand ParseDiff(string[] args)
    {
        var positionals = new List<string>();
        var opts = new DiffCommandOptions();
        for (int idx = 0; idx < args.Length; idx++)
        {
            var arg = args[idx];
            switch (arg)
            {
                case "-h":
                case "--help":
                    return new CliCommand.Help();
                case "--format":
                case "-f":
                    opts.OutputFormat = RequireValue(arg, args, ref idx).ToLowerInvariant();
                    break;
                case "--json":
                    opts.JsonOutput = true;
                    opts.OutputFormat = "json";
                    break;
                default:
                    if (arg.StartsWith('-')) throw new CliParseException($"Unknown flag '{arg}' for `diff`.");
                    positionals.Add(arg);
                    break;
            }
        }
        if (positionals.Count != 2)
            throw new CliParseException("Usage: topograph diff <base> <target> [--format json|markdown] [--json]");
        opts.BasePath = positionals[0];
        opts.TargetPath = positionals[1];
        return new CliCommand.Diff(opts);
    }

    private static CliCommand ParsePromote(string[] args)
    {
        var opts = new PromoteCommandOptions();
        for (int idx = 0; idx < args.Length; idx++)
        {
            var arg = args[idx];
            switch (arg)
            {
                case "-h":
                case "--help":
                    return new CliCommand.Help();
                case "--workspace":
                case "-w":
                    opts.WorkspacePath = RequireValue(arg, args, ref idx);
                    break;
                case "--message":
                case "-m":
                    opts.Message = RequireValue(arg, args, ref idx);
                    break;
                case "--no-commit":
                    opts.CreateCommit = false;
                    break;
                case "--json":
                    opts.JsonOutput = true;
                    break;
                default:
                    if (arg.StartsWith('-')) throw new CliParseException($"Unknown flag '{arg}' for `promote`.");
                    opts.Paths.Add(arg);
                    break;
            }
        }
        if (opts.Paths.Count == 0)
            throw new CliParseException("Usage: topograph promote <sandbox-file-or-dir>... [--workspace <dir>] [--message <msg>] [--no-commit] [--json]");
        return new CliCommand.Promote(opts);
    }

    private static CliCommand ParseProvenance(string[] args)
    {
        var opts = new ProvenanceCommandOptions();
        string? path = null;
        for (int idx = 0; idx < args.Length; idx++)
        {
            var arg = args[idx];
            switch (arg)
            {
                case "-h":
                case "--help":
                    return new CliCommand.Help();
                case "--workspace":
                case "-w":
                    opts.WorkspacePath = RequireValue(arg, args, ref idx);
                    break;
                case "--limit":
                case "-n":
                    if (int.TryParse(RequireValue(arg, args, ref idx), out var l)) opts.Limit = Math.Max(1, l);
                    break;
                case "--json":
                    opts.JsonOutput = true;
                    break;
                default:
                    if (arg.StartsWith('-')) throw new CliParseException($"Unknown flag '{arg}' for `provenance`.");
                    path = arg;
                    break;
            }
        }
        if (path is null)
            throw new CliParseException("Usage: topograph provenance <file-or-dir> [--workspace <dir>] [--limit N] [--json]");
        opts.Path = path;
        return new CliCommand.Provenance(opts);
    }

    private static CliCommand ParseImpact(string[] args)
    {
        var opts = new ImpactCommandOptions();
        string? wsPath = null;
        for (int idx = 0; idx < args.Length; idx++)
        {
            var arg = args[idx];
            switch (arg)
            {
                case "-h":
                case "--help":
                    return new CliCommand.Help();
                case "--file":
                case "-f":
                    opts.FocusFile = RequireValue(arg, args, ref idx);
                    break;
                case "--json":
                    opts.JsonOutput = true;
                    break;
                default:
                    if (arg.StartsWith('-')) throw new CliParseException($"Unknown flag '{arg}' for `impact`.");
                    wsPath = arg;
                    break;
            }
        }
        if (wsPath is null)
            throw new CliParseException("Usage: topograph impact <workspace-dir> [--file <rel-path>] [--json]");
        opts.WorkspacePath = wsPath;
        return new CliCommand.Impact(opts);
    }

    private static string RequireValue(string flag, string[] args, ref int idx)
    {
        if (idx + 1 >= args.Length) throw new CliParseException($"Flag '{flag}' requires a value.");
        idx++;
        return args[idx];
    }

    private static void AssignInputPath(string path, RenderCommandOptions opts)
    {
        if (opts.InlineCode is not null) throw new CliParseException($"Input file (`{path}`) and `--code` are mutually exclusive.");
        if (opts.InputPath is not null) throw new CliParseException("Only one input source may be specified.");
        opts.InputPath = path;
    }

    private static void AssignInlineCode(string code, RenderCommandOptions opts)
    {
        if (opts.InputPath is not null) throw new CliParseException("`--code` and file/stdin input are mutually exclusive.");
        if (opts.InlineCode is not null) throw new CliParseException("`--code` may only be specified once.");
        opts.InlineCode = code;
    }

    public static async Task<int> RunAsync(string[] args, byte[]? stdinData = null)
    {
        bool wantsJson = args.Contains("--json", StringComparer.Ordinal);
        try
        {
            var command = Parse(args);
            switch (command)
            {
                case CliCommand.Help:
                    Console.WriteLine(HelpText);
                    return 0;

                case CliCommand.ShowVersion:
                    Console.WriteLine($"topograph {Version}");
                    return 0;

                case CliCommand.Templates tplOpts:
                    var list = new TemplateStore().LoadTemplates();
                    if (tplOpts.Options.JsonOutput)
                    {
                        var payload = list.Select(t => new Dictionary<string, object>
                        {
                            ["id"] = t.Id,
                            ["name"] = t.Name,
                            ["kind"] = t.Kind.DisplayName(),
                            ["isBuiltIn"] = t.IsBuiltIn
                        }).ToList();
                        PrintJson(new Dictionary<string, object>
                        {
                            ["ok"] = true,
                            ["count"] = list.Count,
                            ["templates"] = payload
                        });
                    }
                    else
                    {
                        foreach (var tpl in list)
                        {
                            var origin = tpl.IsBuiltIn ? "built-in" : "custom";
                            Console.WriteLine($"{tpl.Id}\t{tpl.Kind.DisplayName()}\t{origin}\t{tpl.Name}");
                        }
                    }
                    return 0;

                case CliCommand.Encode encOpts:
                    var loaded = LoadSource(encOpts.Options.InputPath, encOpts.Options.InlineCode, null, stdinData);
                    var encoded = PlantUmlTranscoder.PrepareAndEncode(loaded.Source);
                    if (encOpts.Options.JsonOutput)
                    {
                        PrintJson(new Dictionary<string, object>
                        {
                            ["ok"] = true,
                            ["encoded"] = encoded.Encoded,
                            ["leadingTrimmedLines"] = encoded.LeadingTrimmedLines
                        });
                    }
                    else
                    {
                        Console.WriteLine(encoded.Encoded);
                    }
                    return 0;

                case CliCommand.Validate valOpts:
                    return await ExecuteValidateAsync(valOpts.Options, stdinData).ConfigureAwait(false);

                case CliCommand.Render renOpts:
                    return await ExecuteRenderAsync(renOpts.Options, stdinData).ConfigureAwait(false);

                case CliCommand.ExtractDdl ddlOpts:
                    return ExecuteExtractDdl(ddlOpts.Options);

                case CliCommand.Diff diffOpts:
                    return ExecuteDiff(diffOpts.Options);

                case CliCommand.Promote promoteOpts:
                    return ExecutePromote(promoteOpts.Options);

                case CliCommand.Provenance provOpts:
                    return ExecuteProvenance(provOpts.Options);

                case CliCommand.Impact impactOpts:
                    return ExecuteImpact(impactOpts.Options);

                case CliCommand.Mcp:
                {
                    await using var server = new TopographMcpServer();
                    return await server.RunStdioAsync().ConfigureAwait(false);
                }

                default:
                    return 1;
            }
        }
        catch (Exception ex)
        {
            return HandleError(ex, wantsJson);
        }
    }

    private static async Task<int> ExecuteValidateAsync(ValidateCommandOptions opts, byte[]? stdinData)
    {
        // Directory mode: run workspace design-code lint across all supported files
        if (!string.IsNullOrEmpty(opts.InputPath) && opts.InputPath != "-")
        {
            var fullDir = Path.GetFullPath(opts.InputPath);
            if (Directory.Exists(fullDir))
            {
                var scan = WorkspaceScanner.Scan(fullDir);
                var (cfg, _) = TopographLintConfig.Load(fullDir);
                var files = WorkspaceLintEngine.CollectFiles(scan.RootNode, cfg.IgnoredPaths);
                var report = WorkspaceLintEngine.LintWorkspace(fullDir, files, overrideConfig: cfg);
                bool failed = report.ErrorCount > 0 || (opts.StrictLint && report.WarningCount > 0);
                if (opts.JsonOutput)
                {
                    var issuePayloads = report.Issues.Select(issue =>
                    {
                        var d = new Dictionary<string, object>
                        {
                            ["ruleID"] = issue.RuleId,
                            ["severity"] = issue.Severity.WireValue(),
                            ["file"] = issue.RelativePath,
                            ["line"] = issue.Line,
                            ["message"] = issue.Message
                        };
                        if (issue.Suggestion is not null) d["suggestion"] = issue.Suggestion;
                        return d;
                    }).ToList();
                    PrintJson(new Dictionary<string, object>
                    {
                        ["ok"] = !failed,
                        ["mode"] = "workspace-lint",
                        ["workspacePath"] = report.WorkspacePath,
                        ["scannedFiles"] = report.ScannedFileCount,
                        ["errorCount"] = report.ErrorCount,
                        ["warningCount"] = report.WarningCount,
                        ["infoCount"] = report.InfoCount,
                        ["durationMs"] = report.DurationMs,
                        ["issues"] = issuePayloads
                    });
                }
                else
                {
                    foreach (var issue in report.Issues)
                        Console.WriteLine($"[{issue.Severity.WireValue().ToUpperInvariant()}] {issue.RelativePath}:{issue.Line} [{issue.RuleId}] {issue.Message}");
                    Console.WriteLine($"Scanned {report.ScannedFileCount} file(s): {report.ErrorCount} error(s), {report.WarningCount} warning(s), {report.InfoCount} info ({report.DurationMs} ms)");
                }
                return failed ? 2 : 0;
            }
        }

        await using var service = new PlantUmlRenderService();
        try
        {
            var (source, docPath) = LoadSource(opts.InputPath, opts.InlineCode, opts.BaseDir, stdinData);

            int FinishWithOptionalLint(Dictionary<string, object> payload, string humanMessage)
            {
                if (!opts.RunLint || string.IsNullOrEmpty(docPath))
                {
                    if (opts.JsonOutput) PrintJson(payload);
                    else Console.WriteLine(humanMessage);
                    return 0;
                }
                var rootDir = !string.IsNullOrEmpty(opts.BaseDir) ? Path.GetFullPath(opts.BaseDir) : (Path.GetDirectoryName(Path.GetFullPath(docPath)) ?? Environment.CurrentDirectory);
                var (cfg, _) = TopographLintConfig.Load(rootDir);
                var lintIssues = WorkspaceLintEngine.LintFile(docPath, source, rootDir, config: cfg);
                int errCount = lintIssues.Count(i => i.Severity == WorkspaceLintSeverity.Error);
                int warnCount = lintIssues.Count(i => i.Severity == WorkspaceLintSeverity.Warning);
                bool failed = errCount > 0 || (opts.StrictLint && warnCount > 0);
                if (opts.JsonOutput)
                {
                    payload["ok"] = !failed;
                    payload["lintErrorCount"] = errCount;
                    payload["lintWarningCount"] = warnCount;
                    payload["lintIssues"] = lintIssues.Select(i =>
                    {
                        var d = new Dictionary<string, object>
                        {
                            ["ruleID"] = i.RuleId,
                            ["severity"] = i.Severity.WireValue(),
                            ["line"] = i.Line,
                            ["message"] = i.Message
                        };
                        if (i.Suggestion is not null) d["suggestion"] = i.Suggestion;
                        return d;
                    }).ToList();
                    PrintJson(payload);
                }
                else
                {
                    Console.WriteLine(humanMessage);
                    foreach (var i in lintIssues)
                        Console.WriteLine($"[{i.Severity.WireValue().ToUpperInvariant()}] {i.RelativePath}:{i.Line} [{i.RuleId}] {i.Message}");
                }
                return failed ? 2 : 0;
            }

            var mode = BpmnSupport.DetectMode(docPath, source);
            if (mode == DiagramDocumentMode.Bpmn)
            {
                if (BpmnXmlValidator.Validate(source) is { } bpmnErr)
                    throw PlantUmlServiceException.FromSyntaxError(bpmnErr);
                return FinishWithOptionalLint(new Dictionary<string, object>
                {
                    ["ok"] = true, ["valid"] = true, ["mode"] = "bpmn",
                    ["diagramWidth"] = 0, ["diagramHeight"] = 0, ["renderDurationMs"] = 0
                }, "Valid BPMN 2.0 XML document");
            }

            if (mode == DiagramDocumentMode.Mermaid)
            {
                if (MermaidValidator.Validate(source) is { } mmdErr)
                    throw PlantUmlServiceException.FromSyntaxError(mmdErr);
                var diagType = MermaidSupport.DetectDiagramType(source) ?? "mermaid";
                return FinishWithOptionalLint(new Dictionary<string, object>
                {
                    ["ok"] = true, ["valid"] = true, ["mode"] = "mermaid",
                    ["diagramType"] = diagType,
                    ["diagramWidth"] = 0, ["diagramHeight"] = 0, ["renderDurationMs"] = 0
                }, $"Valid Mermaid diagram ({diagType})");
            }

            if (mode == DiagramDocumentMode.Whiteboard)
            {
                if (WhiteboardXmlValidator.Validate(source) is { } wbErr)
                    throw PlantUmlServiceException.FromSyntaxError(wbErr);
                return FinishWithOptionalLint(new Dictionary<string, object>
                {
                    ["ok"] = true, ["valid"] = true, ["mode"] = "whiteboard",
                    ["diagramWidth"] = 0, ["diagramHeight"] = 0, ["renderDurationMs"] = 0
                }, "Valid Whiteboard mxGraph XML document");
            }

            if (mode == DiagramDocumentMode.SqlDdl)
            {
                if (SqlDdlValidator.Validate(source) is { } sqlErr)
                    throw PlantUmlServiceException.FromSyntaxError(sqlErr);
                var summary = SqlDdlValidator.QuickSummary(source, docPath);
                return FinishWithOptionalLint(new Dictionary<string, object>
                {
                    ["ok"] = true, ["valid"] = true, ["mode"] = "sqlddl",
                    ["syntax"] = summary.Syntax.RawValue(), ["tableCount"] = summary.TableCount,
                    ["relationCount"] = summary.RelationCount, ["diagramWidth"] = 0,
                    ["diagramHeight"] = 0, ["renderDurationMs"] = 0
                }, $"Valid {summary.Syntax.DisplayName()} schema ({summary.TableCount} tables, {summary.RelationCount} relations)");
            }

            if (mode == DiagramDocumentMode.Swagger)
            {
                if (SwaggerValidator.Validate(source) is { } swaggerErr)
                    throw PlantUmlServiceException.FromSyntaxError(swaggerErr);
                return FinishWithOptionalLint(new Dictionary<string, object>
                {
                    ["ok"] = true, ["valid"] = true, ["mode"] = "swagger",
                    ["diagramWidth"] = 0, ["diagramHeight"] = 0, ["renderDurationMs"] = 0
                }, "Valid Swagger / OpenAPI specification");
            }

            if (mode == DiagramDocumentMode.Markdown)
            {
                return FinishWithOptionalLint(new Dictionary<string, object>
                {
                    ["ok"] = true, ["valid"] = true, ["mode"] = "markdown",
                    ["diagramWidth"] = 0, ["diagramHeight"] = 0, ["renderDurationMs"] = 0
                }, "Valid Markdown document");
            }

            if (mode == DiagramDocumentMode.JsonData)
            {
                var flavor = JsonDataSupport.DetectFlavor(docPath, source);
                if (JsonDataValidator.Validate(source, docPath, flavor) is { } jsonErr)
                    throw PlantUmlServiceException.FromSyntaxError(jsonErr);
                return FinishWithOptionalLint(new Dictionary<string, object>
                {
                    ["ok"] = true, ["valid"] = true, ["mode"] = "json",
                    ["flavor"] = flavor.WireValue(), ["diagramWidth"] = 0,
                    ["diagramHeight"] = 0, ["renderDurationMs"] = 0
                }, $"Valid {flavor.DisplayName()} document");
            }

            var result = await service.RenderSvgAsync(source, docPath).ConfigureAwait(false);
            if (result.SyntaxError is { } err)
                throw PlantUmlServiceException.FromSyntaxError(err);

            return FinishWithOptionalLint(new Dictionary<string, object>
            {
                ["ok"] = true, ["valid"] = true, ["mode"] = "plantuml",
                ["diagramWidth"] = result.DiagramWidth, ["diagramHeight"] = result.DiagramHeight,
                ["renderDurationMs"] = result.RenderDurationMs
            }, $"Valid diagram ({result.DiagramWidth}x{result.DiagramHeight}, {result.RenderDurationMs} ms)");
        }
        catch (Exception ex)
        {
            return HandleError(ex, opts.JsonOutput);
        }
    }

    private static int ExecuteExtractDdl(ExtractDdlCommandOptions opts)
    {
        try
        {
            var inputFull = Path.GetFullPath(opts.InputPath);
            var result = EfMigrationExtractor.Extract(inputFull, opts.Idempotent);
            if (!string.IsNullOrEmpty(opts.OutputPath))
            {
                var outFull = Path.GetFullPath(opts.OutputPath);
                var parent = Path.GetDirectoryName(outFull);
                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                File.WriteAllText(outFull, result.Sql, new UTF8Encoding(false));
                if (opts.JsonOutput)
                {
                    PrintJson(new Dictionary<string, object>
                    {
                        ["ok"] = true,
                        ["outputPath"] = outFull,
                        ["schemas"] = result.Schemas,
                        ["tableCount"] = result.TableCount,
                        ["relationCount"] = result.RelationCount,
                        ["enumCount"] = result.EnumCount,
                        ["snapshotCount"] = result.SnapshotCount,
                        ["warningCount"] = result.Warnings.Count
                    });
                }
                else
                {
                    Console.WriteLine($"Extracted PostgreSQL DDL to {outFull} ({result.TableCount} tables, {result.RelationCount} FKs, {result.EnumCount} enums, {result.SnapshotCount} snapshots)");
                }
            }
            else if (opts.JsonOutput)
            {
                PrintJson(new Dictionary<string, object>
                {
                    ["ok"] = true,
                    ["schemas"] = result.Schemas,
                    ["tableCount"] = result.TableCount,
                    ["relationCount"] = result.RelationCount,
                    ["enumCount"] = result.EnumCount,
                    ["snapshotCount"] = result.SnapshotCount,
                    ["warningCount"] = result.Warnings.Count,
                    ["sql"] = result.Sql
                });
            }
            else
            {
                Console.Write(result.Sql);
            }
            return 0;
        }
        catch (Exception ex)
        {
            return HandleError(ex, opts.JsonOutput);
        }
    }

    private static int ExecuteDiff(DiffCommandOptions opts)
    {
        try
        {
            var res = TopographDiffRunner.DiffFiles(Path.GetFullPath(opts.BasePath), Path.GetFullPath(opts.TargetPath));
            if (opts.JsonOutput || opts.OutputFormat == "json")
            {
                var payload = res.ToDictionary();
                payload["ok"] = true;
                Console.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            }
            else
            {
                Console.Write(res.ToMarkdown());
            }
            return 0;
        }
        catch (Exception ex)
        {
            return HandleError(ex, opts.JsonOutput);
        }
    }

    private static int ExecutePromote(PromoteCommandOptions opts)
    {
        try
        {
            var wsFull = string.IsNullOrEmpty(opts.WorkspacePath) ? Environment.CurrentDirectory : Path.GetFullPath(opts.WorkspacePath);
            var (cfg, _) = TopographLintConfig.Load(wsFull);
            var resolvedPaths = opts.Paths.Select(p => Path.IsPathRooted(p) ? Path.GetFullPath(p) : Path.GetFullPath(Path.Combine(wsFull, p))).ToList();
            var result = GitService.PromoteSandboxFiles(resolvedPaths, wsFull, cfg.SandboxFolderName, opts.Message, opts.CreateCommit);
            if (opts.JsonOutput)
            {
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
                Console.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            }
            else
            {
                foreach (var p in result.PromotedFiles)
                    Console.WriteLine($"Promoted {p.SourceRelativePath} \u2192 {p.DestinationRelativePath}");
                if (result.CommitShortHash is not null && result.CommitSubject is not null)
                    Console.WriteLine($"Committed {result.CommitShortHash}: {result.CommitSubject}");
            }
            return 0;
        }
        catch (Exception ex)
        {
            return HandleError(ex, opts.JsonOutput);
        }
    }

    private static int ExecuteProvenance(ProvenanceCommandOptions opts)
    {
        try
        {
            var fullTarget = Path.GetFullPath(opts.Path);
            var wsFull = !string.IsNullOrEmpty(opts.WorkspacePath)
                ? Path.GetFullPath(opts.WorkspacePath)
                : (Path.GetDirectoryName(fullTarget) ?? Environment.CurrentDirectory);
            var snap = GitService.InspectRepository(wsFull, maxCommits: 5);
            if (!snap.IsGitRepo || string.IsNullOrEmpty(snap.RepoRootPath))
                throw new InvalidOperationException($"Not inside a Git repository: {wsFull}");
            var prov = GitService.FileProvenance(fullTarget, snap.RepoRootPath, maxCommits: opts.Limit)
                ?? throw new InvalidOperationException($"Could not resolve Git provenance for {fullTarget}");

            if (opts.JsonOutput)
            {
                static Dictionary<string, object?> MapC(GitDetailedCommit c) => new()
                {
                    ["hash"] = c.Hash, ["shortHash"] = c.ShortHash, ["authorName"] = c.AuthorName,
                    ["isoDate"] = c.IsoDate, ["relativeDate"] = c.RelativeDate,
                    ["subject"] = c.Subject, ["body"] = c.Body, ["isPromoteCommit"] = c.IsPromoteCommit
                };
                var payload = new Dictionary<string, object?>
                {
                    ["ok"] = true,
                    ["relativePath"] = prov.RelativePath,
                    ["isPromotedAhead"] = prov.IsPromotedAhead,
                    ["recentCommits"] = prov.RecentCommits.Select(MapC).ToList()
                };
                if (prov.LatestCommit is { } l) payload["latestCommit"] = MapC(l);
                if (prov.LatestPromoteCommit is { } p) payload["latestPromoteCommit"] = MapC(p);
                Console.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            }
            else
            {
                Console.WriteLine($"File: {prov.RelativePath}{(prov.IsPromotedAhead ? " [PROMOTED AHEAD]" : string.Empty)}");
                if (prov.LatestCommit is { } l)
                    Console.WriteLine($"Latest: {l.ShortHash} ({l.IsoDate}) \u2014 {l.Subject}");
                if (prov.LatestPromoteCommit is { } p)
                    Console.WriteLine($"Last Promote: {p.ShortHash} ({p.IsoDate}) \u2014 {p.Subject}");
            }
            return 0;
        }
        catch (Exception ex)
        {
            return HandleError(ex, opts.JsonOutput);
        }
    }

    private static int ExecuteImpact(ImpactCommandOptions opts)
    {
        try
        {
            var wsFull = Path.GetFullPath(opts.WorkspacePath);
            var graph = WorkspaceImpactEngine.BuildGraph(wsFull);
            var active = !string.IsNullOrEmpty(opts.FocusFile) ? graph.Neighborhood(opts.FocusFile, maxHops: 2) : graph;
            if (opts.JsonOutput)
            {
                var payload = active.ToDictionary();
                payload["ok"] = true;
                Console.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            }
            else
            {
                Console.WriteLine($"Impact Graph: {active.Nodes.Count} file(s), {active.Edges.Count} link(s){(active.Truncated ? " (truncated)" : string.Empty)}");
                foreach (var edge in active.Edges)
                    Console.WriteLine($"  {edge.From} --[{edge.KindWire}]--> {edge.To}");
            }
            return 0;
        }
        catch (Exception ex)
        {
            return HandleError(ex, opts.JsonOutput);
        }
    }

    private static async Task<int> ExecuteRenderAsync(RenderCommandOptions opts, byte[]? stdinData)
    {
        await using var service = new PlantUmlRenderService();
        try
        {
            var sw = Stopwatch.StartNew();
            var (source, docPath) = LoadSource(opts.InputPath, opts.InlineCode, opts.BaseDir, stdinData);
            var finalSource = ApplyStyleOverrides(source, opts);

            byte[] outputData;
            int pixelWidth;
            int pixelHeight;
            int? effectiveDpi = null;

            switch (opts.Format)
            {
                case OutputFormat.Svg:
                    var svgRes = await service.RenderSvgAsync(finalSource, docPath).ConfigureAwait(false);
                    if (svgRes.SyntaxError is { } err)
                        throw PlantUmlServiceException.FromSyntaxError(err);
                    outputData = svgRes.SvgData;
                    pixelWidth = svgRes.DiagramWidth;
                    pixelHeight = svgRes.DiagramHeight;
                    break;

                case OutputFormat.Png:
                    JpegSizingMode pngSizing = opts.CustomWidth is int cw
                        ? new JpegSizingMode.CustomPixelWidth(cw)
                        : new JpegSizingMode.ScaleMultiplier(opts.Scale ?? 2.0);
                    var pngRes = await service.ExportHighResPngAsync(finalSource, 0, pngSizing, docPath).ConfigureAwait(false);
                    outputData = pngRes.PngData;
                    pixelWidth = pngRes.PixelWidth;
                    pixelHeight = pngRes.PixelHeight;
                    effectiveDpi = pngRes.EffectiveDpi;
                    break;

                case OutputFormat.Jpeg:
                    JpegSizingMode jpgSizing = opts.CustomWidth is int jw
                        ? new JpegSizingMode.CustomPixelWidth(jw)
                        : new JpegSizingMode.ScaleMultiplier(opts.Scale ?? 3.0);
                    var bgHex = opts.BackgroundColorHex
                        ?? DiagramParamsSyncEngine.Parse(finalSource).CanvasBackgroundColor
                        ?? "#FFFFFF";
                    var jpegOpts = new JpegExportOptions
                    {
                        SizingMode = jpgSizing,
                        Quality = opts.Quality,
                        BackgroundColorHex = bgHex
                    };
                    var jpegRes = await service.ExportHighResJpegAsync(finalSource, 0, jpegOpts, docPath).ConfigureAwait(false);
                    outputData = jpegRes.JpegData;
                    pixelWidth = jpegRes.PixelWidth;
                    pixelHeight = jpegRes.PixelHeight;
                    effectiveDpi = jpegRes.EffectiveDpi;
                    break;

                default:
                    throw new CliParseException("Unsupported output format.");
            }

            if (opts.OutputPath is null)
                throw new CliParseException("Missing output path.");

            if (opts.OutputPath == "-")
            {
                using var stdout = Console.OpenStandardOutput();
                await stdout.WriteAsync(outputData).ConfigureAwait(false);
                await stdout.FlushAsync().ConfigureAwait(false);
                return 0;
            }

            var outFull = Path.GetFullPath(opts.OutputPath);
            var parent = Path.GetDirectoryName(outFull);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
            await File.WriteAllBytesAsync(outFull, outputData).ConfigureAwait(false);
            sw.Stop();

            if (opts.JsonOutput)
            {
                var payload = new Dictionary<string, object>
                {
                    ["ok"] = true,
                    ["format"] = opts.Format.ToString().ToLowerInvariant(),
                    ["outputPath"] = outFull,
                    ["pixelWidth"] = pixelWidth,
                    ["pixelHeight"] = pixelHeight,
                    ["bytes"] = outputData.Length,
                    ["renderDurationMs"] = (int)sw.ElapsedMilliseconds
                };
                if (effectiveDpi is int dpi) payload["effectiveDPI"] = dpi;
                PrintJson(payload);
            }
            else
            {
                var dpiSuffix = effectiveDpi is int dpi ? $" @ {dpi} DPI" : string.Empty;
                Console.WriteLine($"Rendered {opts.Format.ToString().ToUpperInvariant()} to {outFull} ({pixelWidth}x{pixelHeight} px{dpiSuffix}, {outputData.Length} bytes, {(int)sw.ElapsedMilliseconds} ms)");
            }
            return 0;
        }
        catch (Exception ex)
        {
            return HandleError(ex, opts.JsonOutput);
        }
    }

    private static (string Source, string? DocumentPath) LoadSource(
        string? inputPath,
        string? inlineCode,
        string? baseDir,
        byte[]? stdinData)
    {
        var baseDocPath = string.IsNullOrEmpty(baseDir)
            ? null
            : Path.Combine(Path.GetFullPath(baseDir), "diagram.puml");

        if (inlineCode is not null) return (inlineCode, baseDocPath);
        if (inputPath is null) throw new CliParseException("No input specified.");

        if (inputPath == "-")
        {
            byte[] bytes;
            if (stdinData is not null)
            {
                bytes = stdinData;
            }
            else
            {
                using var ms = new MemoryStream();
                using var stdin = Console.OpenStandardInput();
                stdin.CopyTo(ms);
                bytes = ms.ToArray();
            }
            return (Encoding.UTF8.GetString(bytes), baseDocPath);
        }

        var fullFile = Path.GetFullPath(inputPath);
        return (File.ReadAllText(fullFile, Encoding.UTF8), baseDocPath ?? fullFile);
    }

    private static string ApplyStyleOverrides(string source, RenderCommandOptions opts)
    {
        if (opts.Theme is null && opts.Direction is null && opts.LineType is null && !opts.NoShadow)
            return source;

        var p = DiagramParamsSyncEngine.Parse(source);
        if (opts.Theme is not null) p.Theme = opts.Theme;
        if (opts.Direction is { } d) p.Direction = d;
        if (opts.LineType is { } lt) p.LineType = lt;
        if (opts.NoShadow) p.Shadowing = false;
        return DiagramParamsSyncEngine.Apply(p, source);
    }

    private static int HandleError(Exception ex, bool jsonOutput)
    {
        if (ex is PlantUmlServiceException pex && pex.Kind == PlantUmlServiceErrorKind.SyntaxError && pex.SyntaxError is { } syn)
        {
            if (jsonOutput)
            {
                PrintJson(new Dictionary<string, object>
                {
                    ["ok"] = false,
                    ["errorType"] = "syntax_error",
                    ["line"] = syn.Line,
                    ["message"] = syn.Message,
                    ["exitCode"] = 2
                });
            }
            else
            {
                Console.Error.WriteLine($"Syntax error at line {syn.Line}: {syn.Message}");
            }
            return 2;
        }

        var errorType = ex is CliParseException ? "invalid_arguments" : "runtime_error";
        if (jsonOutput)
        {
            PrintJson(new Dictionary<string, object>
            {
                ["ok"] = false,
                ["errorType"] = errorType,
                ["message"] = ex.Message,
                ["exitCode"] = 1
            });
        }
        else
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
        }
        return 1;
    }

    private static void PrintJson(Dictionary<string, object> obj)
    {
        Console.WriteLine(JsonSerializer.Serialize(obj, new JsonSerializerOptions { WriteIndented = true }));
    }

    public const string HelpText = $"""
topograph {Version} — Headless Systems & Process Drafting CLI

USAGE:
  topograph render [<file.puml> | -i <path|-> | --code <text>] [options]
  topograph validate [<file-or-dir> | -i <path|-> | --code <text>] [--base-dir <dir>] [--lint] [--strict] [--json]
  topograph extract-ddl <snapshot-or-dir> [-o <out.sql>] [--idempotent|--no-idempotent] [--json]
  topograph diff <base> <target> [--format json|markdown] [--json]
  topograph promote <sandbox-file-or-dir>... [--workspace <dir>] [--message <msg>] [--no-commit] [--json]
  topograph provenance <file-or-dir> [--workspace <dir>] [--limit N] [--json]
  topograph impact <workspace-dir> [--file <rel-path>] [--json]
  topograph mcp
  topograph encode [<file.puml> | -i <path|-> | --code <text>] [--json]
  topograph templates [--json]
  topograph --version | --help

VALIDATE / LINT OPTIONS:
      --lint               Run workspace/design-code lint rules on a single file (automatic for directories)
      --strict             Treat lint warnings as failures (exit code 2)
      --json               Emit structured JSON result on stdout

RENDER OPTIONS:
  -i, --input <path|->     Input .puml file path, or `-` to read from stdin
      --code <text>        Inline PlantUML source string
      --base-dir <dir>     Base directory for resolving local !include directives
  -o, --output <path|->    Output file path, or `-` to write raw bytes to stdout
                           (defaults to <input-dir>/<stem>.<ext> for file inputs)
  -f, --format <fmt>       Output format: png | jpeg | svg (inferred from -o if omitted)
      --scale <float>      Scale multiplier 1.0-8.0 (default: 2.0 PNG, 3.0 JPEG)
      --width <int>        Custom target pixel width 200-10000 (mutually exclusive with --scale)
      --quality <float>    JPEG compression quality 0.5-1.0 (default: 0.95)
      --background <hex>   JPEG opaque background fill hex color (default: diagram bg or #FFFFFF)
      --theme <name>       Override PlantUML !theme
      --direction <dir>    Override layout direction: tb | lr
      --linetype <type>    Override arrow routing: curved | ortho | polyline
      --no-shadow          Disable diagram shadows
      --json               Emit structured JSON result on stdout

EXIT CODES:
  0   Success
  1   CLI usage, I/O, or runtime error
  2   Syntax error or workspace lint failure
""";
}
