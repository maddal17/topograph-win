using System.Text.RegularExpressions;

namespace Topograph.Core;

public sealed class DiagramHitContext
{
    public int? RawSourceLine { get; set; }
    public string? QualifiedName { get; set; }
    public string? ClickedText { get; set; }
    public List<string> GroupTexts { get; set; } = [];
    public string? ElementClass { get; set; }
}

public sealed record DiagramSourceLocation(int Line, string DisplayLabel);

public static class DiagramSourceNavigator
{
    public static DiagramSourceLocation? Resolve(
        DiagramHitContext hit,
        string source,
        int sourceLineOffset = 0)
    {
        var normalized = (source ?? string.Empty)
            .Replace("\r\n", "\n")
            .Replace("\r", "\n");
        var lines = normalized.Split('\n');
        if (lines.Length == 0) return null;

        if (hit.RawSourceLine is int rawLine)
        {
            int candidateLine = Math.Min(Math.Max(1, rawLine + 1 + sourceLineOffset), lines.Length);
            var lineText = lines[candidateLine - 1];
            var trimmed = lineText.Trim();
            bool isNonSemanticLine = trimmed.Length == 0
                || trimmed.StartsWith('\'')
                || trimmed.StartsWith("@start", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("@end", StringComparison.OrdinalIgnoreCase);

            if (!isNonSemanticLine)
            {
                if (ResolveMemberSubLine(hit.ClickedText, candidateLine - 1, lines) is int memberLine)
                {
                    var memberLabel = CleanDisplayLabel(hit.ClickedText ?? lines[memberLine - 1]);
                    return new DiagramSourceLocation(memberLine, memberLabel);
                }

                var label = PreferredDisplayLabel(hit, trimmed);
                return new DiagramSourceLocation(candidateLine, label);
            }

            if (ResolveByTextMatching(hit, lines) is { } fallback)
            {
                return fallback;
            }

            return new DiagramSourceLocation(candidateLine, PreferredDisplayLabel(hit, trimmed));
        }

        return ResolveByTextMatching(hit, lines);
    }

    private static int? ResolveMemberSubLine(string? clickedText, int blockHeaderLineIndex, string[] lines)
    {
        if (string.IsNullOrEmpty(clickedText)) return null;
        var normalizedClicked = NormalizePlantUmlText(clickedText);
        if (string.IsNullOrWhiteSpace(normalizedClicked)) return null;

        int? openLineIdx = null;
        if (lines[blockHeaderLineIndex].Contains('{'))
        {
            openLineIdx = blockHeaderLineIndex;
        }
        else
        {
            int lookahead = blockHeaderLineIndex + 1;
            while (lookahead < lines.Length && lookahead <= blockHeaderLineIndex + 2)
            {
                var t = lines[lookahead].Trim();
                if (t.Length == 0)
                {
                    lookahead++;
                    continue;
                }
                if (t.Contains('{'))
                {
                    openLineIdx = lookahead;
                }
                break;
            }
        }
        if (openLineIdx is not int startIdx) return null;

        var strippedClicked = StripMemberDecorators(normalizedClicked);
        if (strippedClicked.Length == 0) return null;

        var headerStripped = lines[blockHeaderLineIndex].Replace("\"", string.Empty).Trim();
        if (HeaderMatchesClick(headerStripped, strippedClicked))
        {
            return null;
        }

        var clickedIdentifier = ExtractLeadingIdentifier(strippedClicked);

        int depth = 0;
        int? partialNameMatchLine = null;
        for (int idx = startIdx; idx < lines.Length; idx++)
        {
            var raw = lines[idx];
            foreach (char ch in raw)
            {
                if (ch == '{') depth++;
                else if (ch == '}') depth--;
            }

            if (idx > startIdx)
            {
                var innerTrimmed = raw.Trim();
                if (innerTrimmed.Length > 0 && !innerTrimmed.StartsWith('\'') && !innerTrimmed.StartsWith("--", StringComparison.Ordinal) && !innerTrimmed.StartsWith("==", StringComparison.Ordinal))
                {
                    var normalizedMember = NormalizePlantUmlText(StripMemberDecorators(innerTrimmed));
                    if (string.Equals(normalizedMember, strippedClicked, StringComparison.OrdinalIgnoreCase))
                    {
                        return idx + 1;
                    }
                    if (normalizedMember.Contains(strippedClicked, StringComparison.OrdinalIgnoreCase))
                    {
                        return idx + 1;
                    }
                    if (clickedIdentifier is not null
                        && ExtractLeadingIdentifier(normalizedMember) is { } memberIdentifier
                        && string.Equals(memberIdentifier, clickedIdentifier, StringComparison.OrdinalIgnoreCase)
                        && partialNameMatchLine is null)
                    {
                        partialNameMatchLine = idx + 1;
                    }
                }
            }

            if (idx > startIdx && depth <= 0)
            {
                break;
            }
        }

        return partialNameMatchLine;
    }

    private static bool HeaderMatchesClick(string headerText, string clicked)
    {
        if (!headerText.Contains(clicked, StringComparison.OrdinalIgnoreCase)) return false;
        var escaped = Regex.Escape(clicked);
        var pattern = $@"(?:^|[^A-Za-z0-9_]){escaped}(?:$|[^A-Za-z0-9_])";
        return Regex.IsMatch(headerText, pattern, RegexOptions.IgnoreCase);
    }

    private static string StripMemberDecorators(string text)
    {
        var s = text.Trim();
        int idx = 0;
        while (idx < s.Length && s[idx] is '*' or '+' or '-' or '#' or '~' or ' ')
        {
            idx++;
        }
        return CollapseSpaces(s[idx..]);
    }

    private static string? ExtractLeadingIdentifier(string text)
    {
        int sepIdx = text.IndexOfAny([' ', ':', '(', '\t']);
        var head = (sepIdx >= 0 ? text[..sepIdx] : text).Trim();
        return head.Length == 0 ? null : head;
    }

    private static DiagramSourceLocation? ResolveByTextMatching(DiagramHitContext hit, string[] lines)
    {
        var candidates = new List<string>();

        void AppendCandidate(string? raw)
        {
            if (string.IsNullOrEmpty(raw)) return;
            var norm = CollapseSpaces(NormalizePlantUmlText(raw));
            if (norm.Length < 2) return;
            if (!candidates.Contains(norm)) candidates.Add(norm);
            if (norm.StartsWith('[') && norm.EndsWith(']') && norm.Length > 2)
            {
                var inner = norm[1..^1].Trim();
                if (inner.Length >= 2 && !candidates.Contains(inner)) candidates.Add(inner);
            }
        }

        AppendCandidate(hit.ClickedText);
        foreach (var text in hit.GroupTexts) AppendCandidate(text);
        AppendCandidate(hit.QualifiedName);

        if (candidates.Count == 0) return null;

        bool insideManagedBlock = false;
        (int Line, int Score, string Label, int LineLen)? bestMatch = null;

        for (int idx = 0; idx < lines.Length; idx++)
        {
            var trimmed = lines[idx].Trim();
            if (DiagramParamsSyncEngine.IsManagedStartMarker(trimmed))
            {
                insideManagedBlock = true;
                continue;
            }
            if (DiagramParamsSyncEngine.IsManagedEndMarker(trimmed))
            {
                insideManagedBlock = false;
                continue;
            }
            if (insideManagedBlock || trimmed.Length == 0 || trimmed.StartsWith('\'')) continue;

            if (trimmed.StartsWith("@start", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("@end", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var normalizedLine = CollapseSpaces(trimmed);

            for (int candIdx = 0; candIdx < candidates.Count; candIdx++)
            {
                var cand = candidates[candIdx];
                int candBonus = Math.Max(0, 8 - candIdx * 2);
                int score = 0;

                if (IsStructuralExactMatch(normalizedLine, cand))
                {
                    score = 100 + candBonus;
                }
                else if (normalizedLine.Contains(cand, StringComparison.Ordinal))
                {
                    score = 70 + candBonus;
                }
                else if (normalizedLine.Contains(cand, StringComparison.OrdinalIgnoreCase))
                {
                    score = 50 + candBonus;
                }

                if (score > 0)
                {
                    if (bestMatch is null
                        || score > bestMatch.Value.Score
                        || (score == bestMatch.Value.Score && normalizedLine.Length < bestMatch.Value.LineLen))
                    {
                        bestMatch = (idx + 1, score, cand, normalizedLine.Length);
                    }
                }
            }
        }

        return bestMatch is { } best
            ? new DiagramSourceLocation(best.Line, CleanDisplayLabel(best.Label))
            : null;
    }

    private static bool IsStructuralExactMatch(string line, string candidate)
    {
        var escaped = Regex.Escape(candidate);
        string[] patterns =
        [
            @"^\s*:\s*" + escaped + @"\s*;?\s*$",
            @"^\s*\*+[+\-_]?\s+" + escaped + @"\s*$",
            @"^\s*(?:else)?if\s*\(\s*" + escaped + @"\s*\)",
            @"^\s*(?:else|while)\s*\(\s*" + escaped + @"\s*\)",
            @"^\s*(?:alt|else|opt|loop|group|par|title|header|footer|caption)\s+" + escaped + @"\s*$",
            @"\bas\s+" + escaped + @"(?:\s|$|\{)"
        ];

        foreach (var p in patterns)
        {
            if (Regex.IsMatch(line, p, RegexOptions.IgnoreCase))
            {
                return true;
            }
        }

        return line.Contains($"\"{candidate}\"", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizePlantUmlText(string raw) =>
        raw.Replace("\u00AB", "<<").Replace("\u00BB", ">>");

    private static string CollapseSpaces(string raw) =>
        string.Join(' ', raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string PreferredDisplayLabel(DiagramHitContext hit, string fallbackLine)
    {
        if (!string.IsNullOrEmpty(hit.ClickedText))
        {
            var clean = CollapseSpaces(hit.ClickedText);
            if (clean.Length > 0) return CleanDisplayLabel(clean);
        }
        var firstGroup = hit.GroupTexts.FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
        if (firstGroup is not null) return CleanDisplayLabel(firstGroup);
        if (!string.IsNullOrEmpty(hit.QualifiedName)) return CleanDisplayLabel(hit.QualifiedName);
        return CleanDisplayLabel(fallbackLine);
    }

    private static string CleanDisplayLabel(string text)
    {
        var collapsed = CollapseSpaces(text);
        return collapsed.Length <= 36 ? collapsed : collapsed[..35] + "\u2026";
    }
}
