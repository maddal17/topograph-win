using System.Text.RegularExpressions;

namespace Topograph.Core;

public enum EditorLineMoveDirection
{
    Up,
    Down
}

public enum EditorTextUtilityAction
{
    Indent,
    Dedent,
    ToggleComment,
    DuplicateLine,
    MoveLineUp,
    MoveLineDown
}

public sealed record EditorTextEditResult(
    int ReplacementStart,
    int ReplacementLength,
    string ReplacementText,
    int NewSelectionStart,
    int NewSelectionLength);

public static class EditorTextUtilities
{
    public static EditorTextEditResult IndentSelection(string text, int selectionStart, int selectionLength, string indentUnit = "  ")
    {
        text ??= string.Empty;
        int start = Math.Clamp(selectionStart, 0, text.Length);
        int len = Math.Clamp(selectionLength, 0, text.Length - start);
        var (bStart, bLen) = MarkdownFormatter.LineBlockRange(text, start, len);
        var block = text.Substring(bStart, bLen);
        var (lines, trailing) = MarkdownFormatter.SplitPreservingTrailingNewline(block);
        var sep = trailing == "\r\n" || block.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

        int addedCount = 0;
        var transformed = new string[lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Length == 0 && lines.Length > 1)
                transformed[i] = lines[i];
            else
            {
                transformed[i] = indentUnit + lines[i];
                addedCount++;
            }
        }
        var rep = string.Join(sep, transformed) + trailing;
        int firstShift = lines.Length > 0 && lines[0].Length == 0 && lines.Length > 1 ? 0 : indentUnit.Length;
        int newLoc = Math.Clamp(start + firstShift, 0, bStart + rep.Length);
        int newLen = len == 0 ? 0 : Math.Max(0, len + Math.Max(0, addedCount - 1) * indentUnit.Length);
        newLen = Math.Clamp(newLen, 0, bStart + rep.Length - newLoc);
        return new EditorTextEditResult(bStart, bLen, rep, newLoc, newLen);
    }

    public static EditorTextEditResult DedentSelection(string text, int selectionStart, int selectionLength, string indentUnit = "  ")
    {
        text ??= string.Empty;
        int start = Math.Clamp(selectionStart, 0, text.Length);
        int len = Math.Clamp(selectionLength, 0, text.Length - start);
        var (bStart, bLen) = MarkdownFormatter.LineBlockRange(text, start, len);
        var block = text.Substring(bStart, bLen);
        var (lines, trailing) = MarkdownFormatter.SplitPreservingTrailingNewline(block);
        var sep = trailing == "\r\n" || block.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        int maxSpaces = Math.Max(1, indentUnit.Length);

        int removedOnFirst = 0;
        int totalRemoved = 0;
        var transformed = new string[lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            int rem = 0;
            if (lines[i].StartsWith('\t'))
                rem = 1;
            else
            {
                foreach (char ch in lines[i])
                {
                    if (ch == ' ' && rem < maxSpaces) rem++;
                    else break;
                }
            }
            if (i == 0) removedOnFirst = rem;
            totalRemoved += rem;
            transformed[i] = rem > 0 ? lines[i][rem..] : lines[i];
        }
        var rep = string.Join(sep, transformed) + trailing;
        int newLoc = Math.Max(bStart, start - removedOnFirst);
        int newLen = len == 0 ? 0 : Math.Max(0, len - Math.Max(0, totalRemoved - removedOnFirst));
        return new EditorTextEditResult(bStart, bLen, rep, newLoc, newLen);
    }

    public static EditorTextEditResult ToggleLineComment(
        string text,
        int selectionStart,
        int selectionLength,
        DiagramDocumentMode mode,
        StructuredDataFlavor jsonFlavor = StructuredDataFlavor.Json)
    {
        text ??= string.Empty;
        int start = Math.Clamp(selectionStart, 0, text.Length);
        int len = Math.Clamp(selectionLength, 0, text.Length - start);
        var (bStart, bLen) = MarkdownFormatter.LineBlockRange(text, start, len);
        var block = text.Substring(bStart, bLen);
        var (lines, trailing) = MarkdownFormatter.SplitPreservingTrailingNewline(block);
        var sep = trailing == "\r\n" || block.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

        if (mode is DiagramDocumentMode.Bpmn or DiagramDocumentMode.Whiteboard or DiagramDocumentMode.Markdown)
        {
            var joined = string.Join(sep, lines);
            var trimmed = joined.Trim();
            string repBody;
            if (trimmed.StartsWith("<!--", StringComparison.Ordinal) && trimmed.EndsWith("-->", StringComparison.Ordinal) && trimmed.Length >= 7)
                repBody = trimmed[4..^3].Trim();
            else
                repBody = $"<!-- {joined} -->";
            return new EditorTextEditResult(bStart, bLen, repBody + trailing, bStart, repBody.Length);
        }

        string prefix = mode switch
        {
            DiagramDocumentMode.PlantUML => "' ",
            DiagramDocumentMode.Mermaid => "%% ",
            DiagramDocumentMode.SqlDdl => "-- ",
            DiagramDocumentMode.JsonData => jsonFlavor is StructuredDataFlavor.Yaml or StructuredDataFlavor.Http or StructuredDataFlavor.Toml or StructuredDataFlavor.Ini ? "# " : "// ",
            DiagramDocumentMode.Swagger => text.TrimStart().StartsWith('{') ? "// " : "# ",
            _ => "// "
        };
        string bare = prefix.Trim();
        var nonEmpty = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        bool allCommented = nonEmpty.Count > 0 && nonEmpty.All(l => l.TrimStart().StartsWith(bare, StringComparison.Ordinal));

        var transformed = lines.Select(line =>
        {
            if (string.IsNullOrWhiteSpace(line) && lines.Length > 1) return line;
            if (allCommented)
            {
                int leadLen = 0;
                while (leadLen < line.Length && (line[leadLen] == ' ' || line[leadLen] == '\t')) leadLen++;
                var lead = line[..leadLen];
                var rest = line[leadLen..];
                if (rest.StartsWith(prefix, StringComparison.Ordinal)) return lead + rest[prefix.Length..];
                if (rest.StartsWith(bare, StringComparison.Ordinal)) return lead + rest[bare.Length..];
                return line;
            }
            return prefix + line;
        }).ToArray();

        var rep = string.Join(sep, transformed) + trailing;
        int contentLen = Math.Max(0, rep.Length - trailing.Length);
        return len == 0
            ? new EditorTextEditResult(bStart, bLen, rep, bStart + contentLen, 0)
            : new EditorTextEditResult(bStart, bLen, rep, bStart, contentLen);
    }

    public static EditorTextEditResult DuplicateLineOrSelection(string text, int selectionStart, int selectionLength)
    {
        text ??= string.Empty;
        int start = Math.Clamp(selectionStart, 0, text.Length);
        int len = Math.Clamp(selectionLength, 0, text.Length - start);

        if (len > 0)
        {
            var sel = text.Substring(start, len);
            return new EditorTextEditResult(start, len, sel + sel, start + sel.Length, sel.Length);
        }

        var (bStart, bLen) = MarkdownFormatter.LineBlockRange(text, start, 0);
        var lineRaw = text.Substring(bStart, bLen);
        var (lines, trailing) = MarkdownFormatter.SplitPreservingTrailingNewline(lineRaw);
        var body = string.Join("\n", lines);
        var sep = string.IsNullOrEmpty(trailing) ? "\n" : trailing;
        var rep = body + sep + body + trailing;
        int newCaret = start + body.Length + sep.Length;
        return new EditorTextEditResult(bStart, bLen, rep, newCaret, 0);
    }

    public static EditorTextEditResult? MoveLines(string text, int selectionStart, int selectionLength, EditorLineMoveDirection direction)
    {
        if (string.IsNullOrEmpty(text)) return null;
        int start = Math.Clamp(selectionStart, 0, text.Length);
        int len = Math.Clamp(selectionLength, 0, text.Length - start);
        var (bStart, bLen) = MarkdownFormatter.LineBlockRange(text, start, len);
        var sep = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

        if (direction == EditorLineMoveDirection.Up)
        {
            if (bStart == 0) return null;
            var (pStart, pLen) = MarkdownFormatter.LineBlockRange(text, bStart - 1, 0);
            var (prevLines, _) = MarkdownFormatter.SplitPreservingTrailingNewline(text.Substring(pStart, pLen));
            var (curLines, curTrailing) = MarkdownFormatter.SplitPreservingTrailingNewline(text.Substring(bStart, bLen));
            var combined = string.Join(sep, curLines.Concat(prevLines)) + curTrailing;
            int shift = string.Join(sep, prevLines).Length + sep.Length;
            int newLoc = Math.Max(pStart, start - shift);
            return new EditorTextEditResult(pStart, pLen + bLen, combined, newLoc, len);
        }
        else
        {
            int bEnd = bStart + bLen;
            if (bEnd >= text.Length) return null;
            var (nStart, nLen) = MarkdownFormatter.LineBlockRange(text, bEnd, 0);
            var (curLines, _) = MarkdownFormatter.SplitPreservingTrailingNewline(text.Substring(bStart, bLen));
            var (nextLines, nextTrailing) = MarkdownFormatter.SplitPreservingTrailingNewline(text.Substring(nStart, nLen));
            var combined = string.Join(sep, nextLines.Concat(curLines)) + nextTrailing;
            int shift = string.Join(sep, nextLines).Length + sep.Length;
            return new EditorTextEditResult(bStart, bLen + nLen, combined, start + shift, len);
        }
    }

    public static EditorTextEditResult? MarkdownSmartNewline(string text, int selectionStart, int selectionLength)
    {
        if (string.IsNullOrEmpty(text) || selectionLength != 0) return null;
        int start = Math.Clamp(selectionStart, 0, text.Length);
        var (lStart, lLen) = MarkdownFormatter.LineBlockRange(text, start, 0);
        var (lines, _) = MarkdownFormatter.SplitPreservingTrailingNewline(text.Substring(lStart, lLen));
        var line = lines.Length > 0 ? lines[0] : string.Empty;
        if (start - lStart != line.Length) return null;

        int leadLen = 0;
        while (leadLen < line.Length && (line[leadLen] == ' ' || line[leadLen] == '\t')) leadLen++;
        var lead = line[..leadLen];
        var body = line[leadLen..];
        var nl = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

        // Task list
        foreach (var taskMarker in new[] { "- [ ] ", "- [x] ", "- [X] ", "* [ ] ", "* [x] " })
        {
            if (body.StartsWith(taskMarker, StringComparison.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(body[6..]))
                    return new EditorTextEditResult(lStart, line.Length, string.Empty, lStart, 0);
                var nextMarker = body.StartsWith('*') ? "* [ ] " : "- [ ] ";
                var ins = $"{nl}{lead}{nextMarker}";
                return new EditorTextEditResult(start, 0, ins, start + ins.Length, 0);
            }
        }

        // Unordered list
        foreach (var m in new[] { "- ", "* ", "+ " })
        {
            if (body.StartsWith(m, StringComparison.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(body[m.Length..]))
                    return new EditorTextEditResult(lStart, line.Length, string.Empty, lStart, 0);
                var ins = $"{nl}{lead}{m}";
                return new EditorTextEditResult(start, 0, ins, start + ins.Length, 0);
            }
        }

        // Blockquote
        if (body.StartsWith("> ", StringComparison.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(body[2..]))
                return new EditorTextEditResult(lStart, line.Length, string.Empty, lStart, 0);
            var ins = $"{nl}{lead}> ";
            return new EditorTextEditResult(start, 0, ins, start + ins.Length, 0);
        }

        // Numbered list
        int idx = 0;
        while (idx < body.Length && char.IsAsciiDigit(body[idx])) idx++;
        if (idx > 0 && idx + 1 < body.Length && body[idx] == '.' && body[idx + 1] == ' ' && int.TryParse(body[..idx], out int num))
        {
            if (string.IsNullOrWhiteSpace(body[(idx + 2)..]))
                return new EditorTextEditResult(lStart, line.Length, string.Empty, lStart, 0);
            var ins = $"{nl}{lead}{num + 1}. ";
            return new EditorTextEditResult(start, 0, ins, start + ins.Length, 0);
        }

        return null;
    }
}

public sealed record MarkdownOutlineHeading(string Id, int Level, string Title, int Line);

public sealed record MarkdownDocumentOutline(
    IReadOnlyList<MarkdownOutlineHeading> Headings,
    int WordCount,
    int ReadingMinutes);

public static partial class MarkdownOutlineParser
{
    [GeneratedRegex(@"\s+#+\s*$")]
    private static partial Regex TrailingHashesRegex();

    public static MarkdownDocumentOutline Parse(string markdown)
    {
        var lines = (markdown ?? string.Empty).Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
        var headings = new List<MarkdownOutlineHeading>();
        bool inFence = false;
        char fenceChar = '`';
        int fenceLen = 0;
        int wordCount = 0;

        for (int i = 0; i < lines.Length; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
            {
                char ch = trimmed[0];
                int runLen = 0;
                while (runLen < trimmed.Length && trimmed[runLen] == ch) runLen++;
                if (!inFence) { inFence = true; fenceChar = ch; fenceLen = runLen; }
                else if (ch == fenceChar && runLen >= fenceLen) inFence = false;
                continue;
            }
            if (inFence) continue;

            if (trimmed.StartsWith('#'))
            {
                int level = 0;
                while (level < trimmed.Length && trimmed[level] == '#' && level < 6) level++;
                if (level is >= 1 and <= 4 && level < trimmed.Length && trimmed[level] == ' ')
                {
                    var rawTitle = trimmed[(level + 1)..].Trim();
                    var cleanTitle = TrailingHashesRegex().Replace(rawTitle, string.Empty).Trim();
                    if (cleanTitle.Length > 0)
                        headings.Add(new MarkdownOutlineHeading($"h:{i + 1}:{cleanTitle}", level, cleanTitle, i + 1));
                }
            }

            wordCount += lines[i].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        }

        int minutes = wordCount == 0 ? 0 : Math.Max(1, (int)Math.Ceiling(wordCount / 200.0));
        return new MarkdownDocumentOutline(headings, wordCount, minutes);
    }
}
