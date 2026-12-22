using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Topograph.Core;

public enum StructuredDataFlavor
{
    Json,
    Jsonc,
    Json5,
    Jsonl,
    Yaml,
    Http,
    Toml,
    Ini
}

public static class StructuredDataFlavorExtensions
{
    public static string WireValue(this StructuredDataFlavor flavor) => flavor switch
    {
        StructuredDataFlavor.Jsonc => "jsonc",
        StructuredDataFlavor.Json5 => "json5",
        StructuredDataFlavor.Jsonl => "jsonl",
        StructuredDataFlavor.Yaml => "yaml",
        StructuredDataFlavor.Http => "http",
        StructuredDataFlavor.Toml => "toml",
        StructuredDataFlavor.Ini => "ini",
        _ => "json"
    };

    public static StructuredDataFlavor ParseWireValue(string? value) =>
        (value ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "jsonc" => StructuredDataFlavor.Jsonc,
            "json5" => StructuredDataFlavor.Json5,
            "jsonl" or "ndjson" => StructuredDataFlavor.Jsonl,
            "yaml" or "yml" => StructuredDataFlavor.Yaml,
            "http" or "rest" => StructuredDataFlavor.Http,
            "toml" => StructuredDataFlavor.Toml,
            "ini" or "env" or "conf" or "cfg" or "properties" => StructuredDataFlavor.Ini,
            _ => StructuredDataFlavor.Json
        };

    public static string DisplayName(this StructuredDataFlavor flavor) => flavor switch
    {
        StructuredDataFlavor.Jsonc => "JSONC",
        StructuredDataFlavor.Json5 => "JSON5",
        StructuredDataFlavor.Jsonl => "JSON Lines",
        StructuredDataFlavor.Yaml => "YAML",
        StructuredDataFlavor.Http => "HTTP / REST",
        StructuredDataFlavor.Toml => "TOML",
        StructuredDataFlavor.Ini => "INI / Config",
        _ => "JSON"
    };

    public static string BadgeLabel(this StructuredDataFlavor flavor) => flavor switch
    {
        StructuredDataFlavor.Jsonc => "JSONC",
        StructuredDataFlavor.Json5 => "JSON5",
        StructuredDataFlavor.Jsonl => "JSONL",
        StructuredDataFlavor.Yaml => "YAML",
        StructuredDataFlavor.Http => "HTTP",
        StructuredDataFlavor.Toml => "TOML",
        StructuredDataFlavor.Ini => "INI",
        _ => "JSON"
    };

    public static string DefaultExtension(this StructuredDataFlavor flavor) => flavor switch
    {
        StructuredDataFlavor.Jsonc => "jsonc",
        StructuredDataFlavor.Json5 => "json5",
        StructuredDataFlavor.Jsonl => "jsonl",
        StructuredDataFlavor.Yaml => "yaml",
        StructuredDataFlavor.Http => "http",
        StructuredDataFlavor.Toml => "toml",
        StructuredDataFlavor.Ini => "ini",
        _ => "json"
    };

    public static bool SupportsJsonFormatting(this StructuredDataFlavor flavor) =>
        flavor is StructuredDataFlavor.Json or StructuredDataFlavor.Jsonc or StructuredDataFlavor.Json5;
}

/// <summary>
/// Format detection, starters, and extension catalog for JSON & JSON-adjacent structured data formats.
/// </summary>
public static partial class JsonDataSupport
{
    public static readonly HashSet<string> StrictJsonExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "json", "geojson", "har", "avsc", "arb", "webmanifest", "ipynb", "mcmeta", "lottie"
    };

    public static readonly HashSet<string> RelaxedJsonExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "jsonc", "json5", "code-workspace", "eslintrc", "babelrc", "prettierrc"
    };

    public static readonly HashSet<string> JsonlExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "jsonl", "ndjson"
    };

    public static readonly HashSet<string> YamlExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "yaml", "yml"
    };

    public static readonly HashSet<string> HttpExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "http", "rest"
    };

    public static readonly HashSet<string> ConfigExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "toml", "ini", "env", "conf", "cfg", "properties"
    };

    public static readonly HashSet<string> AllExtensions = BuildAllExtensions();

    private static HashSet<string> BuildAllExtensions()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        set.UnionWith(StrictJsonExtensions);
        set.UnionWith(RelaxedJsonExtensions);
        set.UnionWith(JsonlExtensions);
        set.UnionWith(YamlExtensions);
        set.UnionWith(HttpExtensions);
        set.UnionWith(ConfigExtensions);
        return set;
    }

    public static bool IsJsonDataDotfile(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath)) return false;
        var name = Path.GetFileName(filePath).ToLowerInvariant();
        return name is ".eslintrc" or ".babelrc" or ".prettierrc" or ".env"
            || name.StartsWith(".env.", StringComparison.Ordinal);
    }

    public static bool IsJsonLineLogContent(string? content)
    {
        if (string.IsNullOrEmpty(content)) return false;
        var slice = content.Length > 16384 ? content[..16384] : content;
        var lines = slice.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        int jsonLineCount = 0;
        int checkedCount = 0;
        foreach (var raw in lines)
        {
            var trimmed = raw.Trim();
            if (trimmed.Length == 0) continue;
            checkedCount++;
            if (trimmed.StartsWith('{') && trimmed.EndsWith('}'))
            {
                try
                {
                    using var _ = JsonDocument.Parse(trimmed);
                    jsonLineCount++;
                    if (jsonLineCount >= 2) return true;
                }
                catch
                {
                    // Not valid JSON object line
                }
            }
            if (checkedCount >= 12) break;
        }
        return jsonLineCount >= 1 && checkedCount == jsonLineCount;
    }

    public static StructuredDataFlavor DetectFlavor(string? filePath, string content)
    {
        var ext = string.IsNullOrEmpty(filePath)
            ? string.Empty
            : Path.GetExtension(filePath).TrimStart('.').ToLowerInvariant();

        if (ext.Length > 0)
        {
            if (StrictJsonExtensions.Contains(ext)) return StructuredDataFlavor.Json;
            if (ext == "json5") return StructuredDataFlavor.Json5;
            if (RelaxedJsonExtensions.Contains(ext)) return StructuredDataFlavor.Jsonc;
            if (JsonlExtensions.Contains(ext)) return StructuredDataFlavor.Jsonl;
            if (YamlExtensions.Contains(ext)) return StructuredDataFlavor.Yaml;
            if (HttpExtensions.Contains(ext)) return StructuredDataFlavor.Http;
            if (ext == "toml") return StructuredDataFlavor.Toml;
            if (ConfigExtensions.Contains(ext)) return StructuredDataFlavor.Ini;
            if (ext == "log" && IsJsonLineLogContent(content)) return StructuredDataFlavor.Jsonl;
        }

        if (!string.IsNullOrEmpty(filePath))
        {
            var name = Path.GetFileName(filePath).ToLowerInvariant();
            if (name is ".eslintrc" or ".babelrc" or ".prettierrc") return StructuredDataFlavor.Jsonc;
            if (name == ".env" || name.StartsWith(".env.", StringComparison.Ordinal)) return StructuredDataFlavor.Ini;
        }

        var trimmed = (content ?? string.Empty).Trim();
        if (trimmed.Length == 0) return StructuredDataFlavor.Json;

        var sample = trimmed.Length > 8192 ? trimmed[..8192] : trimmed;

        if (HttpVerbLineRegex().IsMatch(sample) || sample.StartsWith("###", StringComparison.Ordinal))
            return StructuredDataFlavor.Http;

        if (IsJsonLineLogContent(sample))
        {
            var nonEmpty = sample.Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace('\r', '\n')
                .Split('\n')
                .Count(l => l.Trim().Length > 0);
            if (nonEmpty >= 2) return StructuredDataFlavor.Jsonl;
        }

        if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
        {
            if (sample.Contains("//", StringComparison.Ordinal) || sample.Contains("/*", StringComparison.Ordinal))
                return StructuredDataFlavor.Jsonc;
            return StructuredDataFlavor.Json;
        }

        if (TomlSectionLineRegex().IsMatch(sample) && KvEqualsLineRegex().IsMatch(sample))
            return StructuredDataFlavor.Toml;

        if (KvEqualsLineRegex().IsMatch(sample) && !YamlKeyLineRegex().IsMatch(sample))
            return StructuredDataFlavor.Ini;

        if (YamlKeyLineRegex().IsMatch(sample) || trimmed.StartsWith("---", StringComparison.Ordinal))
            return StructuredDataFlavor.Yaml;

        return StructuredDataFlavor.Json;
    }

    public static bool IsJsonOrAdjacentContent(string? content)
    {
        var trimmed = (content ?? string.Empty).Trim();
        if (trimmed.Length == 0) return false;

        var prefix = trimmed.Length > 1024 ? trimmed[..1024].ToLowerInvariant() : trimmed.ToLowerInvariant();
        if ((prefix.StartsWith("@start", StringComparison.Ordinal)
                || prefix.StartsWith('<')
                || prefix.StartsWith('#'))
            && !trimmed.StartsWith("###", StringComparison.Ordinal))
        {
            return false;
        }

        if (SqlDdlSupport.IsSqlDdlContent(trimmed))
            return false;

        var sample = trimmed.Length > 8192 ? trimmed[..8192] : trimmed;

        if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
            return true;
        if (HttpVerbLineRegex().IsMatch(sample) || sample.StartsWith("###", StringComparison.Ordinal))
            return true;
        if (IsJsonLineLogContent(sample))
            return true;
        if (TomlSectionLineRegex().IsMatch(sample) && KvEqualsLineRegex().IsMatch(sample))
            return true;
        if (trimmed.StartsWith("---", StringComparison.Ordinal) || YamlKeyLineRegex().Matches(sample).Count >= 2)
            return true;

        return false;
    }

    public const string BlankJson = """
        {
          "name": "untitled",
          "version": "1.0.0",
          "enabled": true,
          "items": []
        }
        """;

    public const string StarterJson = """
        {
          "service": "orders-api",
          "version": "2.1.0",
          "environment": "local",
          "features": {
            "idempotency": true,
            "retryCount": 3
          },
          "endpoints": [
            { "method": "POST", "path": "/api/v1/orders", "timeoutMs": 5000 },
            { "method": "GET", "path": "/api/v1/orders/{id}", "timeoutMs": 2000 }
          ]
        }
        """;

    public const string StarterHttpRequests = """
        @baseUrl = http://localhost:8080

        ### Create Order
        POST {{baseUrl}}/api/v1/orders
        Content-Type: application/json
        X-Request-Id: 7b9f9f60-2a44-4c6e-9173-9b8d1d4e6f11

        {
          "customerId": 1042,
          "currency": "USD",
          "amount": 125.50,
          "items": [
            { "sku": "ITEM-01", "quantity": 2 }
          ]
        }

        ### Get Order Status
        GET {{baseUrl}}/api/v1/orders/1001
        Accept: application/json
        """;

    [GeneratedRegex(@"^(?:GET|POST|PUT|PATCH|DELETE|HEAD|OPTIONS)\s+(?:https?://|/|\{\{)", RegexOptions.Multiline)]
    private static partial Regex HttpVerbLineRegex();

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_.-]*\s*:(?:\s|$)", RegexOptions.Multiline)]
    private static partial Regex YamlKeyLineRegex();

    [GeneratedRegex(@"^\s*\[{1,2}[A-Za-z0-9_.""' -]+\]{1,2}\s*$", RegexOptions.Multiline)]
    private static partial Regex TomlSectionLineRegex();

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_.-]*\s*=\s*\S+", RegexOptions.Multiline)]
    private static partial Regex KvEqualsLineRegex();
}

/// <summary>
/// Validates JSON and JSON-adjacent formats with 1-based line numbers.
/// </summary>
public static partial class JsonDataValidator
{
    public static DiagramSyntaxError? Validate(string? content, string? filePath = null, StructuredDataFlavor? flavor = null)
    {
        var raw = content ?? string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
            return new DiagramSyntaxError(1, "Document is empty.");

        var resolved = flavor ?? JsonDataSupport.DetectFlavor(filePath, raw);
        return resolved switch
        {
            StructuredDataFlavor.Json => ValidateStrictJson(raw, 0),
            StructuredDataFlavor.Jsonc => ValidateRelaxedJson(raw, allowJson5: false),
            StructuredDataFlavor.Json5 => ValidateRelaxedJson(raw, allowJson5: true),
            StructuredDataFlavor.Jsonl => ValidateJsonLines(raw),
            StructuredDataFlavor.Http => ValidateHttpRequests(raw),
            _ => ValidateBalancedStructure(raw, resolved)
        };
    }

    private static DiagramSyntaxError? ValidateStrictJson(string text, int lineOffset)
    {
        if (FindTrailingCommaLine(text) is int trailingLine)
        {
            return new DiagramSyntaxError(
                Math.Max(1, trailingLine + lineOffset),
                "Trailing comma is not allowed in strict JSON (use .jsonc or .json5).");
        }

        try
        {
            var opts = new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 128
            };
            using var _ = JsonDocument.Parse(text, opts);
            return null;
        }
        catch (JsonException ex)
        {
            int relLine = ex.LineNumber.HasValue ? (int)ex.LineNumber.Value + 1 : 1;
            var msg = (ex.Message ?? "Malformed JSON.").Trim();
            return new DiagramSyntaxError(Math.Max(1, relLine + lineOffset), msg.Length == 0 ? "Malformed JSON." : msg);
        }
        catch (Exception ex)
        {
            return new DiagramSyntaxError(Math.Max(1, 1 + lineOffset), ex.Message);
        }
    }

    private static int? FindTrailingCommaLine(string text)
    {
        int i = 0;
        int line = 1;
        bool inString = false;
        int len = text.Length;

        while (i < len)
        {
            char ch = text[i];
            if (ch == '\n')
            {
                line++;
                i++;
                continue;
            }
            if (inString)
            {
                if (ch == '\\' && i + 1 < len)
                {
                    if (text[i + 1] == '\n') line++;
                    i += 2;
                    continue;
                }
                if (ch == '"') inString = false;
                i++;
                continue;
            }
            if (ch == '"')
            {
                inString = true;
                i++;
                continue;
            }
            if (ch == ',')
            {
                int j = i + 1;
                while (j < len && char.IsWhiteSpace(text[j])) j++;
                if (j < len && text[j] is '}' or ']')
                    return line;
            }
            i++;
        }
        return null;
    }

    private static DiagramSyntaxError? ValidateRelaxedJson(string text, bool allowJson5)
    {
        if (CheckBalancedJsonBrackets(text, allowComments: true, allowSingleQuotes: allowJson5) is { } balErr)
            return balErr;

        var cleaned = StripJsonCommentsAndTrailingCommas(text, preserveNewlines: true);
        if (!allowJson5)
            return ValidateStrictJson(cleaned, 0);

        return null;
    }

    private static DiagramSyntaxError? ValidateJsonLines(string text)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        for (int idx = 0; idx < lines.Length; idx++)
        {
            var trimmed = lines[idx].Trim();
            if (trimmed.Length == 0) continue;
            if (!trimmed.StartsWith('{') && !trimmed.StartsWith('[')) continue;
            if (ValidateStrictJson(trimmed, idx) is { } err)
                return new DiagramSyntaxError(idx + 1, $"JSON line error: {err.Message}");
        }
        return null;
    }

    private static DiagramSyntaxError? ValidateHttpRequests(string text)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        int i = 0;
        while (i < lines.Length)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
            {
                bool prevIsBlank = i == 0 || lines[i - 1].Trim().Length == 0;
                if (prevIsBlank)
                {
                    int startIdx = i;
                    var blockLines = new List<string>();
                    while (i < lines.Length)
                    {
                        if (lines[i].Trim().StartsWith("###", StringComparison.Ordinal))
                            break;
                        blockLines.Add(lines[i]);
                        i++;
                    }
                    while (blockLines.Count > 0 && blockLines[^1].Trim().Length == 0)
                        blockLines.RemoveAt(blockLines.Count - 1);

                    var block = string.Join('\n', blockLines);
                    var stripped = HttpTemplateVarRegex().Replace(block, "0");
                    if (ValidateStrictJson(stripped, startIdx) is { } err)
                        return new DiagramSyntaxError(err.Line, $"Embedded HTTP JSON body error: {err.Message}");
                    continue;
                }
            }
            i++;
        }
        return null;
    }

    private static DiagramSyntaxError? ValidateBalancedStructure(string text, StructuredDataFlavor flavor)
    {
        int line = 1;
        int i = 0;
        int len = text.Length;
        var stack = new Stack<(char Ch, int Line)>();

        while (i < len)
        {
            char ch = text[i];
            if (ch == '\n') { line++; i++; continue; }
            if (ch == '#' || (flavor == StructuredDataFlavor.Ini && ch == ';'))
            {
                while (i < len && text[i] != '\n') i++;
                continue;
            }
            if (ch == '"')
            {
                int startLine = line;
                i++;
                bool closed = false;
                if (flavor == StructuredDataFlavor.Toml && i + 1 < len && text[i] == '"' && text[i + 1] == '"')
                {
                    i += 2;
                    while (i + 2 < len)
                    {
                        if (text[i] == '\n') line++;
                        if (text[i] == '"' && text[i + 1] == '"' && text[i + 2] == '"')
                        {
                            i += 3;
                            closed = true;
                            break;
                        }
                        i++;
                    }
                }
                else
                {
                    while (i < len)
                    {
                        if (text[i] == '\n') break;
                        if (text[i] == '\\' && i + 1 < len) { i += 2; continue; }
                        if (text[i] == '"') { i++; closed = true; break; }
                        i++;
                    }
                }
                if (!closed)
                    return new DiagramSyntaxError(startLine, "Unclosed double-quoted string.");
                continue;
            }
            if (ch is '[' or '{')
            {
                stack.Push((ch, line));
            }
            else if (ch is ']' or '}')
            {
                char expected = ch == ']' ? '[' : '{';
                if (stack.Count == 0)
                    return new DiagramSyntaxError(line, $"Unexpected '{ch}' without matching '{expected}'.");
                var top = stack.Pop();
                if (top.Ch != expected)
                    return new DiagramSyntaxError(line, $"Mismatched '{ch}' (expected close for '{top.Ch}' opened at line {top.Line}).");
            }
            i++;
        }

        if (stack.Count > 0)
        {
            var unclosed = stack.Peek();
            return new DiagramSyntaxError(unclosed.Line, $"Unclosed '{unclosed.Ch}' opened at line {unclosed.Line}.");
        }
        return null;
    }

    private static DiagramSyntaxError? CheckBalancedJsonBrackets(string text, bool allowComments, bool allowSingleQuotes)
    {
        int i = 0;
        int line = 1;
        int len = text.Length;
        var stack = new Stack<(char Ch, int Line)>();

        while (i < len)
        {
            char ch = text[i];
            char next = i + 1 < len ? text[i + 1] : '\0';
            if (ch == '\n') { line++; i++; continue; }
            if (allowComments && ch == '/' && next == '/')
            {
                while (i < len && text[i] != '\n') i++;
                continue;
            }
            if (allowComments && ch == '/' && next == '*')
            {
                int startLine = line;
                i += 2;
                bool closed = false;
                while (i < len)
                {
                    if (text[i] == '\n') line++;
                    if (text[i] == '*' && i + 1 < len && text[i + 1] == '/')
                    {
                        i += 2;
                        closed = true;
                        break;
                    }
                    i++;
                }
                if (!closed)
                    return new DiagramSyntaxError(startLine, "Unclosed block comment /* ... */.");
                continue;
            }
            if (ch == '"' || (allowSingleQuotes && ch == '\''))
            {
                char q = ch;
                int startLine = line;
                i++;
                bool closed = false;
                while (i < len)
                {
                    if (text[i] == '\n' && !allowSingleQuotes) break;
                    if (text[i] == '\n') line++;
                    if (text[i] == '\\' && i + 1 < len) { i += 2; continue; }
                    if (text[i] == q) { i++; closed = true; break; }
                    i++;
                }
                if (!closed)
                    return new DiagramSyntaxError(startLine, "Unclosed string literal.");
                continue;
            }
            if (ch is '{' or '[')
            {
                stack.Push((ch, line));
            }
            else if (ch is '}' or ']')
            {
                char expected = ch == '}' ? '{' : '[';
                if (stack.Count == 0)
                    return new DiagramSyntaxError(line, $"Unexpected '{ch}' without matching '{expected}'.");
                var top = stack.Pop();
                if (top.Ch != expected)
                    return new DiagramSyntaxError(line, $"Mismatched '{ch}' (expected close for '{top.Ch}' opened at line {top.Line}).");
            }
            i++;
        }

        if (stack.Count > 0)
        {
            var unclosed = stack.Peek();
            return new DiagramSyntaxError(unclosed.Line, $"Unclosed '{unclosed.Ch}' opened at line {unclosed.Line}.");
        }
        return null;
    }

    public static string StripJsonCommentsAndTrailingCommas(string text, bool preserveNewlines = true)
    {
        var sb = new StringBuilder(text.Length);
        int i = 0;
        int len = text.Length;
        bool inString = false;

        while (i < len)
        {
            char ch = text[i];
            char next = i + 1 < len ? text[i + 1] : '\0';
            if (inString)
            {
                sb.Append(ch);
                if (ch == '\\' && i + 1 < len)
                {
                    sb.Append(text[i + 1]);
                    i += 2;
                    continue;
                }
                if (ch == '"') inString = false;
                i++;
                continue;
            }
            if (ch == '"')
            {
                inString = true;
                sb.Append(ch);
                i++;
                continue;
            }
            if (ch == '/' && next == '/')
            {
                while (i < len && text[i] != '\n') i++;
                continue;
            }
            if (ch == '/' && next == '*')
            {
                i += 2;
                while (i < len)
                {
                    if (text[i] == '\n' && preserveNewlines) sb.Append('\n');
                    if (text[i] == '*' && i + 1 < len && text[i + 1] == '/')
                    {
                        i += 2;
                        break;
                    }
                    i++;
                }
                continue;
            }
            sb.Append(ch);
            i++;
        }

        return TrailingCommaRegex().Replace(sb.ToString(), "$1");
    }

    [GeneratedRegex(@"\{\{[^}]+\}\}")]
    private static partial Regex HttpTemplateVarRegex();

    [GeneratedRegex(@",(\s*[}\]])")]
    private static partial Regex TrailingCommaRegex();
}

/// <summary>
/// Regex tokenizer for JSON and JSON-adjacent source files reusing HighlightToken / PlantUmlTokenKind.
/// </summary>
public static partial class StructuredDataSyntaxHighlighter
{
    public static List<HighlightToken> Tokenize(string text, StructuredDataFlavor flavor)
    {
        if (string.IsNullOrEmpty(text)) return [];
        return flavor switch
        {
            StructuredDataFlavor.Json or StructuredDataFlavor.Jsonl => RegexTokenCollector.Collect(text,
            [
                (JsonKeyRegex(), PlantUmlTokenKind.TypeKeyword),
                (DoubleStringRegex(), PlantUmlTokenKind.String),
                (BoolNullRegex(), PlantUmlTokenKind.Keyword),
                (NumberRegex(), PlantUmlTokenKind.ColorHex)
            ]),
            StructuredDataFlavor.Jsonc or StructuredDataFlavor.Json5 => RegexTokenCollector.Collect(text,
            [
                (BlockCommentRegex(), PlantUmlTokenKind.Comment),
                (SlashLineCommentRegex(), PlantUmlTokenKind.Comment),
                (JsonKeyRegex(), PlantUmlTokenKind.TypeKeyword),
                (DoubleStringRegex(), PlantUmlTokenKind.String),
                (SingleStringRegex(), PlantUmlTokenKind.String),
                (BoolNullRegex(), PlantUmlTokenKind.Keyword),
                (NumberRegex(), PlantUmlTokenKind.ColorHex)
            ]),
            StructuredDataFlavor.Yaml => RegexTokenCollector.Collect(text,
            [
                (HashLineCommentRegex(), PlantUmlTokenKind.Comment),
                (YamlDocMarkerRegex(), PlantUmlTokenKind.Directive),
                (YamlKeyRegex(), PlantUmlTokenKind.TypeKeyword),
                (DoubleStringRegex(), PlantUmlTokenKind.String),
                (SingleStringRegex(), PlantUmlTokenKind.String),
                (BoolNullRegex(), PlantUmlTokenKind.Keyword),
                (NumberRegex(), PlantUmlTokenKind.ColorHex)
            ]),
            StructuredDataFlavor.Http => RegexTokenCollector.Collect(text,
            [
                (HttpSeparatorRegex(), PlantUmlTokenKind.Preprocessor),
                (SlashLineCommentRegex(), PlantUmlTokenKind.Comment),
                (HttpVerbRegex(), PlantUmlTokenKind.Directive),
                (HttpVarRegex(), PlantUmlTokenKind.Skinparam),
                (HttpUrlRegex(), PlantUmlTokenKind.String),
                (JsonKeyRegex(), PlantUmlTokenKind.TypeKeyword),
                (HttpHeaderRegex(), PlantUmlTokenKind.TypeKeyword),
                (DoubleStringRegex(), PlantUmlTokenKind.String),
                (BoolNullRegex(), PlantUmlTokenKind.Keyword),
                (NumberRegex(), PlantUmlTokenKind.ColorHex)
            ]),
            _ => RegexTokenCollector.Collect(text,
            [
                (IniCommentRegex(), PlantUmlTokenKind.Comment),
                (TomlSectionRegex(), PlantUmlTokenKind.Directive),
                (TomlKeyRegex(), PlantUmlTokenKind.TypeKeyword),
                (DoubleStringRegex(), PlantUmlTokenKind.String),
                (SingleStringRegex(), PlantUmlTokenKind.String),
                (BoolNullRegex(), PlantUmlTokenKind.Keyword),
                (NumberRegex(), PlantUmlTokenKind.ColorHex)
            ])
        };
    }

    [GeneratedRegex(@"/\*[\s\S]*?\*/")]
    private static partial Regex BlockCommentRegex();

    [GeneratedRegex(@"//.*$", RegexOptions.Multiline)]
    private static partial Regex SlashLineCommentRegex();

    [GeneratedRegex(@"(?:^|\s)#.*$", RegexOptions.Multiline)]
    private static partial Regex HashLineCommentRegex();

    [GeneratedRegex(@"^\s*[#;].*$", RegexOptions.Multiline)]
    private static partial Regex IniCommentRegex();

    [GeneratedRegex(@"""(?:\\.|[^""\\\n])*""(?=\s*:)")]
    private static partial Regex JsonKeyRegex();

    [GeneratedRegex(@"""(?:\\.|[^""\\\n])*""")]
    private static partial Regex DoubleStringRegex();

    [GeneratedRegex(@"'(?:\\.|[^'\\\n])*'")]
    private static partial Regex SingleStringRegex();

    [GeneratedRegex(@"\b(?:true|false|null|True|False|NULL|None|yes|no)\b")]
    private static partial Regex BoolNullRegex();

    [GeneratedRegex(@"-?\b\d+(?:\.\d+)?(?:[eE][+-]?\d+)?\b")]
    private static partial Regex NumberRegex();

    [GeneratedRegex(@"^(?:---|\.\.\.)\s*$", RegexOptions.Multiline)]
    private static partial Regex YamlDocMarkerRegex();

    [GeneratedRegex(@"^\s*(?:-\s+)?[A-Za-z_][A-Za-z0-9_./-]*(?=\s*:)", RegexOptions.Multiline)]
    private static partial Regex YamlKeyRegex();

    [GeneratedRegex(@"^###.*$", RegexOptions.Multiline)]
    private static partial Regex HttpSeparatorRegex();

    [GeneratedRegex(@"^(?:GET|POST|PUT|PATCH|DELETE|HEAD|OPTIONS)\b", RegexOptions.Multiline)]
    private static partial Regex HttpVerbRegex();

    [GeneratedRegex(@"\{\{[A-Za-z0-9_.-]+\}\}|^@[A-Za-z_][A-Za-z0-9_]*", RegexOptions.Multiline)]
    private static partial Regex HttpVarRegex();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9-]*(?=\s*:)", RegexOptions.Multiline)]
    private static partial Regex HttpHeaderRegex();

    [GeneratedRegex(@"https?://[^\s]+")]
    private static partial Regex HttpUrlRegex();

    [GeneratedRegex(@"^\s*\[{1,2}[^\]\n]+\]{1,2}\s*$", RegexOptions.Multiline)]
    private static partial Regex TomlSectionRegex();

    [GeneratedRegex(@"^\s*[A-Za-z0-9_.""' -]+(?=\s*=)", RegexOptions.Multiline)]
    private static partial Regex TomlKeyRegex();
}

/// <summary>
/// Formatting helpers for JSON & JSONC documents.
/// </summary>
public static class JsonDataFormatter
{
    public static string PrettyPrintJson(string text, bool sortedKeys = false)
    {
        var cleaned = JsonDataValidator.StripJsonCommentsAndTrailingCommas(text, preserveNewlines: true);
        var node = JsonNode.Parse(cleaned, documentOptions: new JsonDocumentOptions { MaxDepth = 128 });
        if (sortedKeys && node is not null)
            node = SortNodeKeys(node);

        var opts = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        var formatted = node is null ? "null" : node.ToJsonString(opts);
        return formatted.Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
    }

    public static string MinifyJson(string text)
    {
        var cleaned = JsonDataValidator.StripJsonCommentsAndTrailingCommas(text, preserveNewlines: true);
        var node = JsonNode.Parse(cleaned, documentOptions: new JsonDocumentOptions { MaxDepth = 128 });
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        return node is null ? "null" : node.ToJsonString(opts);
    }

    private static JsonNode? SortNodeKeys(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                var sorted = new JsonObject();
                foreach (var kv in obj.OrderBy(k => k.Key, StringComparer.Ordinal))
                {
                    sorted[kv.Key] = SortNodeKeys(kv.Value?.DeepClone());
                }
                return sorted;
            case JsonArray arr:
                var newArr = new JsonArray();
                foreach (var item in arr)
                {
                    newArr.Add(SortNodeKeys(item?.DeepClone()));
                }
                return newArr;
            default:
                return node?.DeepClone();
        }
    }
}
