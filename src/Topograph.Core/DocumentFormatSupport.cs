using System.Text.Json;
using System.Text.RegularExpressions;

namespace Topograph.Core;

public static partial class SwaggerValidator
{
    public static bool IsSwaggerContent(string? content)
    {
        var trimmed = (content ?? string.Empty).Trim();
        if (trimmed.Length == 0) return false;

        var sample = trimmed.Length > 8192 ? trimmed[..8192] : trimmed;
        if (trimmed.StartsWith('{'))
        {
            return JsonSpecRegex().IsMatch(sample);
        }
        return YamlSpecRegex().IsMatch(sample);
    }

    public static DiagramSyntaxError? Validate(string? content)
    {
        var raw = content ?? string.Empty;
        var trimmed = raw.Trim();
        if (trimmed.Length == 0)
        {
            return new DiagramSyntaxError(1, "Swagger/OpenAPI document is empty.");
        }

        if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
        {
            try
            {
                using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions
                {
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow
                });
                if (doc.RootElement.ValueKind != JsonValueKind.Object
                    || (!doc.RootElement.TryGetProperty("openapi", out _) && !doc.RootElement.TryGetProperty("swagger", out _)))
                {
                    return new DiagramSyntaxError(1, "JSON document is missing top-level \"openapi\" or \"swagger\" field.");
                }
                return null;
            }
            catch (JsonException ex)
            {
                int line = ex.LineNumber is long ln ? Math.Max(1, (int)ln + 1) : 1;
                var msg = string.IsNullOrWhiteSpace(ex.Message) ? "Malformed JSON specification." : ex.Message;
                return new DiagramSyntaxError(line, msg);
            }
            catch (Exception ex)
            {
                return new DiagramSyntaxError(1, ex.Message);
            }
        }

        if (!YamlSpecRegex().IsMatch(raw))
        {
            return new DiagramSyntaxError(1, "YAML document is missing top-level \"openapi:\" or \"swagger:\" field.");
        }
        return null;
    }

    [GeneratedRegex(@"""(?:openapi|swagger)""\s*:\s*""", RegexOptions.IgnoreCase)]
    private static partial Regex JsonSpecRegex();

    [GeneratedRegex(@"^(?:openapi|swagger)\s*:", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex YamlSpecRegex();
}

internal static class RegexTokenCollector
{
    public static List<HighlightToken> Collect(
        string text,
        IReadOnlyList<(Regex Regex, PlantUmlTokenKind Kind)> rules)
    {
        if (string.IsNullOrEmpty(text)) return [];

        var occupied = new bool[text.Length];
        var tokens = new List<HighlightToken>();

        foreach (var (regex, kind) in rules)
        {
            foreach (Match m in regex.Matches(text))
            {
                if (!m.Success || m.Length <= 0) continue;
                int start = m.Index;
                int end = start + m.Length;
                bool overlap = false;
                for (int i = start; i < end; i++)
                {
                    if (occupied[i])
                    {
                        overlap = true;
                        break;
                    }
                }
                if (overlap) continue;
                for (int i = start; i < end; i++) occupied[i] = true;
                tokens.Add(new HighlightToken(start, m.Length, kind));
            }
        }

        return tokens;
    }
}

public static partial class MarkdownSyntaxHighlighter
{
    public static List<HighlightToken> Tokenize(string text) => RegexTokenCollector.Collect(text,
    [
        (FencedCodeRegex(), PlantUmlTokenKind.Preprocessor),
        (InlineCodeRegex(), PlantUmlTokenKind.Skinparam),
        (HeadingRegex(), PlantUmlTokenKind.Directive),
        (LinkRegex(), PlantUmlTokenKind.String),
        (BlockquoteRegex(), PlantUmlTokenKind.Comment),
        (EmphasisRegex(), PlantUmlTokenKind.Keyword)
    ]);

    [GeneratedRegex(@"```[\s\S]*?```")]
    private static partial Regex FencedCodeRegex();

    [GeneratedRegex(@"`[^`\r\n]+`")]
    private static partial Regex InlineCodeRegex();

    [GeneratedRegex(@"^#{1,6}\s+.*$", RegexOptions.Multiline)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"!?\[[^\]]*\]\([^\)\r\n]+\)")]
    private static partial Regex LinkRegex();

    [GeneratedRegex(@"^\s*>.*$", RegexOptions.Multiline)]
    private static partial Regex BlockquoteRegex();

    [GeneratedRegex(@"\*\*[^*\r\n]+\*\*|__[^_\r\n]+__|\*[^*\r\n]+\*")]
    private static partial Regex EmphasisRegex();
}

public static partial class JsonSyntaxHighlighter
{
    public static List<HighlightToken> Tokenize(string text) => RegexTokenCollector.Collect(text,
    [
        (KeyRegex(), PlantUmlTokenKind.TypeKeyword),
        (StringRegex(), PlantUmlTokenKind.String),
        (BoolNullRegex(), PlantUmlTokenKind.Keyword),
        (NumberRegex(), PlantUmlTokenKind.ColorHex)
    ]);

    [GeneratedRegex(@"""(?:\\.|[^""\\\r\n])*""(?=\s*:)")]
    private static partial Regex KeyRegex();

    [GeneratedRegex(@"""(?:\\.|[^""\\\r\n])*""")]
    private static partial Regex StringRegex();

    [GeneratedRegex(@"\b(?:true|false|null)\b")]
    private static partial Regex BoolNullRegex();

    [GeneratedRegex(@"-?\b\d+(?:\.\d+)?(?:[eE][+-]?\d+)?\b")]
    private static partial Regex NumberRegex();
}
