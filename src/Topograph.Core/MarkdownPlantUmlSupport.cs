using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Topograph.Core;

public sealed record MarkdownPlantUmlBlock(
    int Index,
    string ContentHash,
    string RawCode,
    string NormalizedSource,
    int StartLine);

public sealed record MarkdownEmbeddedDiagramEntry(
    [property: JsonPropertyName("index")] int Index,
    [property: JsonPropertyName("hash")] string Hash,
    [property: JsonPropertyName("svg")] string? Svg,
    [property: JsonPropertyName("error")] string? Error,
    [property: JsonPropertyName("startLine")] int StartLine,
    [property: JsonPropertyName("pending")] bool Pending);

public static class MarkdownPlantUmlSupport
{
    public static string Sha256Hex(string text)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(text ?? string.Empty));
        return Convert.ToHexStringLower(bytes);
    }

    public static string NormalizePlantUmlSource(string raw)
    {
        var trimmed = (raw ?? string.Empty).Trim();
        if (trimmed.StartsWith("@start", StringComparison.OrdinalIgnoreCase))
            return raw ?? string.Empty;
        return $"@startuml\n{raw}\n@enduml";
    }

    public static List<MarkdownPlantUmlBlock> ExtractBlocks(string? markdown)
    {
        var normalized = (markdown ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
        var lines = normalized.Split('\n');

        var blocks = new List<MarkdownPlantUmlBlock>();
        char? activeFenceChar = null;
        int activeFenceLength = 0;
        bool activeIsPlantUml = false;
        int bodyStartLine = 1;
        var bodyLines = new List<string>();

        for (int zeroBasedIdx = 0; zeroBasedIdx < lines.Length; zeroBasedIdx++)
        {
            var line = lines[zeroBasedIdx];
            int lineNumber = zeroBasedIdx + 1;

            if (activeFenceChar is char fenceChar)
            {
                if (IsClosingFence(line, fenceChar, activeFenceLength))
                {
                    if (activeIsPlantUml)
                    {
                        var rawCode = string.Join('\n', bodyLines);
                        var normSource = NormalizePlantUmlSource(rawCode);
                        blocks.Add(new MarkdownPlantUmlBlock(
                            blocks.Count,
                            Sha256Hex(normSource),
                            rawCode,
                            normSource,
                            bodyStartLine));
                    }
                    activeFenceChar = null;
                    activeFenceLength = 0;
                    activeIsPlantUml = false;
                    bodyLines.Clear();
                }
                else if (activeIsPlantUml)
                {
                    bodyLines.Add(line);
                }
                continue;
            }

            if (TryParseOpeningFence(line, out char ch, out int len, out var info))
            {
                activeFenceChar = ch;
                activeFenceLength = len;
                var firstToken = info.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant() ?? string.Empty;
                activeIsPlantUml = firstToken is "plantuml" or "puml";
                bodyStartLine = lineNumber + 1;
                bodyLines.Clear();
            }
        }

        if (activeFenceChar is not null && activeIsPlantUml && bodyLines.Count > 0)
        {
            var rawCode = string.Join('\n', bodyLines);
            var normSource = NormalizePlantUmlSource(rawCode);
            blocks.Add(new MarkdownPlantUmlBlock(
                blocks.Count,
                Sha256Hex(normSource),
                rawCode,
                normSource,
                bodyStartLine));
        }

        return blocks;
    }

    private static ReadOnlySpan<char> StripLeadingSpaces(string line, int maxCount = 3)
    {
        int i = 0;
        while (i < line.Length && i < maxCount && line[i] == ' ')
            i++;
        return line.AsSpan(i);
    }

    private static bool TryParseOpeningFence(string line, out char fenceChar, out int fenceLength, out string info)
    {
        fenceChar = '\0';
        fenceLength = 0;
        info = string.Empty;

        var content = StripLeadingSpaces(line);
        if (content.Length < 3 || content[0] is not ('`' or '~'))
            return false;

        char first = content[0];
        int len = 0;
        while (len < content.Length && content[len] == first)
            len++;
        if (len < 3) return false;

        var rest = content[len..].Trim().ToString();
        if (first == '`' && rest.Contains('`', StringComparison.Ordinal))
            return false;

        fenceChar = first;
        fenceLength = len;
        info = rest;
        return true;
    }

    private static bool IsClosingFence(string line, char fenceChar, int minLength)
    {
        var content = StripLeadingSpaces(line);
        int len = 0;
        while (len < content.Length && content[len] == fenceChar)
            len++;
        if (len < minLength) return false;
        for (int i = len; i < content.Length; i++)
        {
            if (content[i] is not (' ' or '\t')) return false;
        }
        return true;
    }
}
