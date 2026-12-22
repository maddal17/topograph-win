using System.Text.Json;

namespace Topograph.Core;

public static class StructuredDataDiffEngine
{
    public static DiagramDiffReport Diff(string baseSource, string targetSource)
    {
        var baseObj = ParseStructuredValue(baseSource);
        var targetObj = ParseStructuredValue(targetSource);

        if (baseObj is null || targetObj is null)
            return LineFallbackDiff(baseSource, targetSource);

        var items = new List<DiagramDiffItem>();
        int unchanged = 0;
        CompareValues(baseObj, targetObj, "$", baseSource, targetSource, items, ref unchanged, 500);

        int added = items.Count(i => i.Kind == DiagramDiffKind.Added);
        int removed = items.Count(i => i.Kind == DiagramDiffKind.Removed);
        int modified = items.Count(i => i.Kind == DiagramDiffKind.Modified);
        var warnings = items.Count >= 500 ? new List<string> { "Diff truncated at 500 changes." } : [];

        return new DiagramDiffReport(
            FormatWire: "jsonData",
            StrategyWire: CompareStrategy.JsonDataDiff.WireValue(),
            AlignOffsetX: 0,
            AlignOffsetY: 0,
            Counts: new DiagramDiffCounts(added, removed, modified, 0, unchanged),
            Items: items,
            UnchangedBaseIds: [],
            UnchangedTargetIds: [],
            MatchedIdPairs: new Dictionary<string, string>(),
            Warnings: warnings);
    }

    public static object? ParseStructuredValue(string source)
    {
        var trimmed = (source ?? string.Empty).Trim();
        if (trimmed.Length == 0) return new Dictionary<string, object?>();
        if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
        {
            var cleaned = JsonDataValidator.StripJsonCommentsAndTrailingCommas(trimmed);
            try
            {
                using var doc = JsonDocument.Parse(cleaned, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                return NormalizeJsonElement(doc.RootElement);
            }
            catch
            {
                // Fall through to YAML parser
            }
        }
        return SimpleYamlParser.Parse(trimmed);
    }

    internal static object? NormalizeJsonElement(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.Object => el.EnumerateObject().ToDictionary(p => p.Name, p => NormalizeJsonElement(p.Value), StringComparer.Ordinal),
        JsonValueKind.Array => el.EnumerateArray().Select(NormalizeJsonElement).ToList(),
        JsonValueKind.String => el.GetString(),
        JsonValueKind.Number => el.TryGetInt64(out var l) ? l : el.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => el.GetRawText()
    };

    private static void CompareValues(
        object? baseVal,
        object? targetVal,
        string path,
        string baseSource,
        string targetSource,
        List<DiagramDiffItem> items,
        ref int unchanged,
        int limit)
    {
        if (items.Count >= limit) return;

        if (baseVal is Dictionary<string, object?> bDict && targetVal is Dictionary<string, object?> tDict)
        {
            var keys = new SortedSet<string>(bDict.Keys, StringComparer.Ordinal);
            keys.UnionWith(tDict.Keys);
            foreach (var key in keys)
            {
                if (items.Count >= limit) return;
                var childPath = path == "$" ? $"$.{key}" : $"{path}.{key}";
                bool hasB = bDict.TryGetValue(key, out var bv);
                bool hasT = tDict.TryGetValue(key, out var tv);
                if (!hasB && hasT)
                {
                    items.Add(new DiagramDiffItem(
                        Id: $"add:{childPath}",
                        KindWire: "added",
                        ElementType: TypeLabel(tv),
                        Label: childPath,
                        Summary: "Added",
                        PropertyDiffs: [new DiagramPropertyDiff("value", null, Preview(tv))],
                        TargetLine: ApproxLine(key, targetSource)));
                }
                else if (hasB && !hasT)
                {
                    items.Add(new DiagramDiffItem(
                        Id: $"rm:{childPath}",
                        KindWire: "removed",
                        ElementType: TypeLabel(bv),
                        Label: childPath,
                        Summary: "Removed",
                        PropertyDiffs: [new DiagramPropertyDiff("value", Preview(bv), null)],
                        BaseLine: ApproxLine(key, baseSource)));
                }
                else if (hasB && hasT)
                {
                    CompareValues(bv, tv, childPath, baseSource, targetSource, items, ref unchanged, limit);
                }
            }
            return;
        }

        if (baseVal is List<object?> bArr && targetVal is List<object?> tArr)
        {
            int maxCount = Math.Max(bArr.Count, tArr.Count);
            for (int i = 0; i < maxCount; i++)
            {
                if (items.Count >= limit) return;
                var elemPath = $"{path}[{i}]";
                if (i >= bArr.Count)
                {
                    items.Add(new DiagramDiffItem(
                        Id: $"add:{elemPath}",
                        KindWire: "added",
                        ElementType: TypeLabel(tArr[i]),
                        Label: elemPath,
                        Summary: "Array item added",
                        PropertyDiffs: [new DiagramPropertyDiff("value", null, Preview(tArr[i]))]));
                }
                else if (i >= tArr.Count)
                {
                    items.Add(new DiagramDiffItem(
                        Id: $"rm:{elemPath}",
                        KindWire: "removed",
                        ElementType: TypeLabel(bArr[i]),
                        Label: elemPath,
                        Summary: "Array item removed",
                        PropertyDiffs: [new DiagramPropertyDiff("value", Preview(bArr[i]), null)]));
                }
                else
                {
                    CompareValues(bArr[i], tArr[i], elemPath, baseSource, targetSource, items, ref unchanged, limit);
                }
            }
            return;
        }

        var bPrev = Preview(baseVal);
        var tPrev = Preview(targetVal);
        var bType = TypeLabel(baseVal);
        var tType = TypeLabel(targetVal);
        if (bPrev == tPrev && bType == tType)
        {
            unchanged++;
        }
        else
        {
            var seg = LastKeySegment(path);
            items.Add(new DiagramDiffItem(
                Id: $"mod:{path}",
                KindWire: "modified",
                ElementType: bType == tType ? tType : $"{bType} \u2192 {tType}",
                Label: path,
                Summary: "Value changed",
                PropertyDiffs: [new DiagramPropertyDiff("value", bPrev, tPrev)],
                BaseLine: ApproxLine(seg, baseSource),
                TargetLine: ApproxLine(seg, targetSource)));
        }
    }

    private static DiagramDiffReport LineFallbackDiff(string baseSource, string targetSource)
    {
        var bLines = (baseSource ?? string.Empty).Replace("\r\n", "\n").Split('\n');
        var tLines = (targetSource ?? string.Empty).Replace("\r\n", "\n").Split('\n');
        int maxN = Math.Max(bLines.Length, tLines.Length);
        var items = new List<DiagramDiffItem>();
        int unchanged = 0;
        for (int i = 0; i < maxN; i++)
        {
            var b = i < bLines.Length ? bLines[i] : null;
            var t = i < tLines.Length ? tLines[i] : null;
            if (b == t)
            {
                unchanged++;
            }
            else if (b is null && t is not null)
            {
                items.Add(new DiagramDiffItem(
                    Id: $"line:add:{i + 1}",
                    KindWire: "added",
                    ElementType: "Line",
                    Label: $"Line {i + 1}",
                    Summary: t.Trim(),
                    PropertyDiffs: [new DiagramPropertyDiff("text", null, Trunc(t, 120))],
                    TargetLine: i + 1));
            }
            else if (b is not null && t is null)
            {
                items.Add(new DiagramDiffItem(
                    Id: $"line:rm:{i + 1}",
                    KindWire: "removed",
                    ElementType: "Line",
                    Label: $"Line {i + 1}",
                    Summary: b.Trim(),
                    PropertyDiffs: [new DiagramPropertyDiff("text", Trunc(b, 120), null)],
                    BaseLine: i + 1));
            }
            else if (b is not null && t is not null)
            {
                items.Add(new DiagramDiffItem(
                    Id: $"line:mod:{i + 1}",
                    KindWire: "modified",
                    ElementType: "Line",
                    Label: $"Line {i + 1}",
                    Summary: "Content changed",
                    PropertyDiffs: [new DiagramPropertyDiff("text", Trunc(b, 120), Trunc(t, 120))],
                    BaseLine: i + 1,
                    TargetLine: i + 1));
            }
            if (items.Count >= 500) break;
        }
        return new DiagramDiffReport(
            FormatWire: "jsonData",
            StrategyWire: CompareStrategy.JsonDataDiff.WireValue(),
            AlignOffsetX: 0,
            AlignOffsetY: 0,
            Counts: new DiagramDiffCounts(
                items.Count(i => i.Kind == DiagramDiffKind.Added),
                items.Count(i => i.Kind == DiagramDiffKind.Removed),
                items.Count(i => i.Kind == DiagramDiffKind.Modified),
                0,
                unchanged),
            Items: items,
            UnchangedBaseIds: [],
            UnchangedTargetIds: [],
            MatchedIdPairs: new Dictionary<string, string>(),
            Warnings: ["Text-level diff used (input is not strict JSON)."]);
    }

    private static string Trunc(string s, int max) => s.Length > max ? s[..max] : s;

    private static string TypeLabel(object? value) => value switch
    {
        null => "Null",
        Dictionary<string, object?> => "Object",
        List<object?> => "Array",
        string => "String",
        bool => "Bool",
        long or int or double or decimal => "Number",
        _ => "Value"
    };

    private static string Preview(object? value) => value switch
    {
        null => "null",
        string s => $"\"{(s.Length > 80 ? s[..77] + "\u2026" : s)}\"",
        bool b => b ? "true" : "false",
        long l => l.ToString(System.Globalization.CultureInfo.InvariantCulture),
        double d => d.ToString(System.Globalization.CultureInfo.InvariantCulture),
        Dictionary<string, object?> dict => $"{{ {dict.Count} keys }}",
        List<object?> arr => $"[ {arr.Count} items ]",
        _ => value.ToString() ?? string.Empty
    };

    private static string LastKeySegment(string path)
    {
        int dot = path.LastIndexOf('.');
        if (dot < 0) return string.Empty;
        var seg = path[(dot + 1)..];
        int bracket = seg.IndexOf('[');
        return bracket >= 0 ? seg[..bracket] : seg;
    }

    internal static int? ApproxLine(string key, string text)
    {
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(text)) return null;
        var jsonNeedle = $"\"{key}\"";
        var yamlNeedle = $"{key}:";
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Contains(jsonNeedle, StringComparison.Ordinal)) return i + 1;
            var trimmed = lines[i].TrimStart();
            if (trimmed.StartsWith(yamlNeedle, StringComparison.Ordinal) || trimmed.StartsWith("- " + yamlNeedle, StringComparison.Ordinal))
                return i + 1;
        }
        return null;
    }
}

/// <summary>
/// Lightweight, dependency-free YAML block parser supporting nested maps, sequences,
/// block scalars, inline JSON collections, quoted/unquoted scalars, booleans, numbers, null, and comments.
/// </summary>
public static class SimpleYamlParser
{
    private readonly record struct Line(int Indent, string Text);

    public static object? Parse(string source)
    {
        if (string.IsNullOrEmpty(source)) return null;
        var rawLines = source.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
        var lines = new List<Line>();
        foreach (var raw in rawLines)
        {
            var stripped = StripComment(raw);
            var trimmed = stripped.Trim();
            if (trimmed.Length == 0 || trimmed == "---" || trimmed == "...") continue;
            int indent = 0;
            while (indent < stripped.Length && stripped[indent] == ' ') indent++;
            lines.Add(new Line(indent, trimmed));
        }
        if (lines.Count == 0) return null;

        bool looksLikeYaml = lines.Any(l => l.Text.StartsWith("- ", StringComparison.Ordinal) || l.Text == "-" || SplitKeyValue(l.Text) is not null);
        if (!looksLikeYaml) return null;

        int index = 0;
        return ParseNode(lines, ref index, lines[0].Indent);
    }

    private static object? ParseNode(List<Line> lines, ref int index, int minIndent)
    {
        if (index >= lines.Count) return null;
        var line = lines[index];
        if (line.Indent < minIndent) return null;
        if (line.Text == "-" || line.Text.StartsWith("- ", StringComparison.Ordinal))
            return ParseSequence(lines, ref index, line.Indent);
        if (SplitKeyValue(line.Text) is not null)
            return ParseMapping(lines, ref index, line.Indent);
        index++;
        return ParseScalar(line.Text);
    }

    private static Dictionary<string, object?> ParseMapping(List<Line> lines, ref int index, int baseIndent)
    {
        var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
        while (index < lines.Count)
        {
            var line = lines[index];
            if (line.Indent < baseIndent) break;
            if (line.Indent > baseIndent) { index++; continue; }
            if (line.Text == "-" || line.Text.StartsWith("- ", StringComparison.Ordinal)) break;
            var kv = SplitKeyValue(line.Text);
            if (kv is null) { index++; continue; }
            var (key, rest) = kv.Value;
            index++;
            var trimmedRest = rest.Trim();
            if (trimmedRest.Length == 0 || trimmedRest is "|" or ">" or "|-" or ">-")
            {
                if (trimmedRest.StartsWith('|') || trimmedRest.StartsWith('>'))
                {
                    var blockLines = new List<string>();
                    int blockMin = baseIndent + 1;
                    while (index < lines.Count && lines[index].Indent >= blockMin)
                    {
                        blockLines.Add(lines[index].Text);
                        index++;
                    }
                    dict[key] = string.Join(trimmedRest.StartsWith('|') ? "\n" : " ", blockLines);
                }
                else if (index < lines.Count && lines[index].Indent > baseIndent)
                {
                    dict[key] = ParseNode(lines, ref index, lines[index].Indent);
                }
                else if (index < lines.Count && lines[index].Indent == baseIndent && (lines[index].Text == "-" || lines[index].Text.StartsWith("- ", StringComparison.Ordinal)))
                {
                    dict[key] = ParseSequence(lines, ref index, baseIndent);
                }
                else
                {
                    dict[key] = null;
                }
            }
            else
            {
                dict[key] = ParseScalar(trimmedRest);
            }
        }
        return dict;
    }

    private static List<object?> ParseSequence(List<Line> lines, ref int index, int baseIndent)
    {
        var arr = new List<object?>();
        while (index < lines.Count)
        {
            var line = lines[index];
            if (line.Indent < baseIndent) break;
            if (line.Indent > baseIndent) { index++; continue; }
            if (line.Text != "-" && !line.Text.StartsWith("- ", StringComparison.Ordinal)) break;
            var afterDash = line.Text == "-" ? string.Empty : line.Text[2..].Trim();
            index++;

            if (afterDash.Length == 0)
            {
                arr.Add(index < lines.Count && lines[index].Indent > baseIndent ? ParseNode(lines, ref index, lines[index].Indent) : null);
            }
            else if (SplitKeyValue(afterDash) is { } kv)
            {
                var itemDict = new Dictionary<string, object?>(StringComparer.Ordinal);
                var trimmedRest = kv.Value.Trim();
                if (trimmedRest.Length == 0)
                    itemDict[kv.Key] = index < lines.Count && lines[index].Indent > baseIndent ? ParseNode(lines, ref index, lines[index].Indent) : null;
                else
                    itemDict[kv.Key] = ParseScalar(trimmedRest);

                while (index < lines.Count && lines[index].Indent > baseIndent)
                {
                    var sub = lines[index];
                    if (sub.Text == "-" || sub.Text.StartsWith("- ", StringComparison.Ordinal)) break;
                    var skv = SplitKeyValue(sub.Text);
                    if (skv is null) { index++; continue; }
                    int subIndent = sub.Indent;
                    index++;
                    var tRest = skv.Value.Value.Trim();
                    if (tRest.Length == 0)
                        itemDict[skv.Value.Key] = index < lines.Count && lines[index].Indent > subIndent ? ParseNode(lines, ref index, lines[index].Indent) : null;
                    else
                        itemDict[skv.Value.Key] = ParseScalar(tRest);
                }
                arr.Add(itemDict);
            }
            else
            {
                arr.Add(ParseScalar(afterDash));
            }
        }
        return arr;
    }

    private static (string Key, string Value)? SplitKeyValue(string text)
    {
        bool inSingle = false, inDouble = false, escaped = false;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (escaped) { escaped = false; continue; }
            if (inDouble && ch == '\\') { escaped = true; continue; }
            if (ch == '\'' && !inDouble) { inSingle = !inSingle; continue; }
            if (ch == '"' && !inSingle) { inDouble = !inDouble; continue; }
            if (ch == ':' && !inSingle && !inDouble)
            {
                bool boundary = i + 1 == text.Length || text[i + 1] == ' ' || text[i + 1] == '\t';
                if (boundary)
                {
                    var rawKey = text[..i].Trim();
                    if (rawKey.Length == 0) return null;
                    var val = i + 1 < text.Length ? text[(i + 1)..] : string.Empty;
                    return (Unquote(rawKey), val);
                }
            }
        }
        return null;
    }

    private static object? ParseScalar(string raw)
    {
        var trimmed = raw.Trim();
        if (trimmed.Length == 0) return null;
        if ((trimmed.StartsWith('[') && trimmed.EndsWith(']')) || (trimmed.StartsWith('{') && trimmed.EndsWith('}')))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                return StructuredDataDiffEngine.NormalizeJsonElement(doc.RootElement);
            }
            catch { }
        }
        if ((trimmed.StartsWith('"') && trimmed.EndsWith('"') && trimmed.Length >= 2) ||
            (trimmed.StartsWith('\'') && trimmed.EndsWith('\'') && trimmed.Length >= 2))
            return Unquote(trimmed);

        var lower = trimmed.ToLowerInvariant();
        if (lower is "null" or "~") return null;
        if (lower == "true") return true;
        if (lower == "false") return false;
        if (long.TryParse(trimmed, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var l)) return l;
        if ((trimmed.Contains('.') || lower.Contains('e')) && double.TryParse(trimmed, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d)) return d;
        return trimmed;
    }

    private static string Unquote(string s)
    {
        if (s.StartsWith('"') && s.EndsWith('"') && s.Length >= 2)
            return s[1..^1].Replace("\\\"", "\"").Replace("\\n", "\n").Replace("\\\\", "\\");
        if (s.StartsWith('\'') && s.EndsWith('\'') && s.Length >= 2)
            return s[1..^1].Replace("''", "'");
        return s;
    }

    private static string StripComment(string line)
    {
        bool inSingle = false, inDouble = false, escaped = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (escaped) { escaped = false; continue; }
            if (inDouble && ch == '\\') { escaped = true; continue; }
            if (ch == '\'' && !inDouble) inSingle = !inSingle;
            else if (ch == '"' && !inSingle) inDouble = !inDouble;
            else if (ch == '#' && !inSingle && !inDouble && (i == 0 || line[i - 1] is ' ' or '\t'))
                return line[..i];
        }
        return line;
    }
}
