namespace Topograph.Core;

public enum MarkdownFormatAction
{
    Bold,
    Italic,
    Strikethrough,
    InlineCode,
    Link,
    Image,
    Heading1,
    Heading2,
    Heading3,
    BulletList,
    NumberedList,
    TaskList,
    Blockquote,
    CodeBlock,
    PlantUmlBlock,
    Table,
    HorizontalRule
}

public static class MarkdownFormatActionExtensions
{
    public static string Title(this MarkdownFormatAction action) => action switch
    {
        MarkdownFormatAction.Bold => "Bold",
        MarkdownFormatAction.Italic => "Italic",
        MarkdownFormatAction.Strikethrough => "Strikethrough",
        MarkdownFormatAction.InlineCode => "Inline Code",
        MarkdownFormatAction.Link => "Insert Link",
        MarkdownFormatAction.Image => "Insert Image",
        MarkdownFormatAction.Heading1 => "Heading 1",
        MarkdownFormatAction.Heading2 => "Heading 2",
        MarkdownFormatAction.Heading3 => "Heading 3",
        MarkdownFormatAction.BulletList => "Bullet List",
        MarkdownFormatAction.NumberedList => "Numbered List",
        MarkdownFormatAction.TaskList => "Task Checklist",
        MarkdownFormatAction.Blockquote => "Blockquote",
        MarkdownFormatAction.CodeBlock => "Code Block",
        MarkdownFormatAction.PlantUmlBlock => "Insert PlantUML Block",
        MarkdownFormatAction.Table => "Insert Table",
        MarkdownFormatAction.HorizontalRule => "Horizontal Rule",
        _ => action.ToString()
    };

    public static string? ShortcutHint(this MarkdownFormatAction action) => action switch
    {
        MarkdownFormatAction.Bold => "Ctrl+Shift+B",
        MarkdownFormatAction.Italic => "Ctrl+I",
        MarkdownFormatAction.InlineCode => "Ctrl+Shift+K",
        MarkdownFormatAction.Link => "Ctrl+K",
        _ => null
    };
}

public sealed record MarkdownFormatEditResult(
    int ReplacementStart,
    int ReplacementLength,
    string ReplacementText,
    int NewSelectionStart,
    int NewSelectionLength);

public static class MarkdownFormatter
{
    public static MarkdownFormatEditResult ComputeEdit(
        MarkdownFormatAction action,
        string text,
        int selectionStart,
        int selectionLength)
    {
        text ??= string.Empty;
        int start = Math.Clamp(selectionStart, 0, text.Length);
        int len = Math.Clamp(selectionLength, 0, text.Length - start);

        return action switch
        {
            MarkdownFormatAction.Bold => ToggleInlineWrapper("**", "bold text", text, start, len),
            MarkdownFormatAction.Italic => ToggleInlineWrapper("*", "italic text", text, start, len),
            MarkdownFormatAction.Strikethrough => ToggleInlineWrapper("~~", "strikethrough", text, start, len),
            MarkdownFormatAction.InlineCode => ToggleInlineWrapper("`", "code", text, start, len),
            MarkdownFormatAction.Link => FormatLink(text, start, len),
            MarkdownFormatAction.Image => FormatImage(text, start, len),
            MarkdownFormatAction.Heading1 => ToggleHeading(1, text, start, len),
            MarkdownFormatAction.Heading2 => ToggleHeading(2, text, start, len),
            MarkdownFormatAction.Heading3 => ToggleHeading(3, text, start, len),
            MarkdownFormatAction.BulletList => ToggleLinePrefix("- ", false, text, start, len),
            MarkdownFormatAction.NumberedList => ToggleLinePrefix("1. ", true, text, start, len),
            MarkdownFormatAction.TaskList => ToggleLinePrefix("- [ ] ", false, text, start, len),
            MarkdownFormatAction.Blockquote => ToggleLinePrefix("> ", false, text, start, len),
            MarkdownFormatAction.CodeBlock => InsertFencedBlock("", "code", text, start, len),
            MarkdownFormatAction.PlantUmlBlock => InsertPlantUmlBlock(text, start, len),
            MarkdownFormatAction.Table => InsertTable(text, start, len),
            MarkdownFormatAction.HorizontalRule => InsertHorizontalRule(text, start, len),
            _ => new MarkdownFormatEditResult(start, 0, string.Empty, start, len)
        };
    }

    private static MarkdownFormatEditResult ToggleInlineWrapper(string marker, string placeholder, string text, int start, int len)
    {
        int mLen = marker.Length;
        var selected = text.Substring(start, len);

        if (len == 0)
        {
            var rep = $"{marker}{placeholder}{marker}";
            return new MarkdownFormatEditResult(start, 0, rep, start + mLen, placeholder.Length);
        }

        // Case 1: Selection itself starts and ends with marker
        if (selected.Length >= mLen * 2 && selected.StartsWith(marker, StringComparison.Ordinal) && selected.EndsWith(marker, StringComparison.Ordinal))
        {
            bool doubleStarConflict = marker == "*" && selected.StartsWith("**", StringComparison.Ordinal) && selected.EndsWith("**", StringComparison.Ordinal) && selected.Length >= 4;
            if (!doubleStarConflict)
            {
                var inner = selected[mLen..^mLen];
                return new MarkdownFormatEditResult(start, len, inner, start, inner.Length);
            }
        }

        // Case 2: Markers surround selection
        int end = start + len;
        if (start >= mLen && end + mLen <= text.Length)
        {
            var before = text.Substring(start - mLen, mLen);
            var after = text.Substring(end, mLen);
            if (before == marker && after == marker)
            {
                bool skip = false;
                if (marker == "*" && start >= 2 && end + 2 <= text.Length)
                {
                    var b2 = text.Substring(start - 2, 2);
                    var a2 = text.Substring(end, 2);
                    if (b2 == "**" && a2 == "**")
                    {
                        bool tripleB = start >= 3 && text.Substring(start - 3, 3) == "***";
                        bool tripleA = end + 3 <= text.Length && text.Substring(end, 3) == "***";
                        if (!(tripleB && tripleA)) skip = true;
                    }
                }
                if (!skip)
                {
                    return new MarkdownFormatEditResult(start - mLen, len + mLen * 2, selected, start - mLen, len);
                }
            }
        }

        // Wrap selection
        var wrapped = $"{marker}{selected}{marker}";
        return new MarkdownFormatEditResult(start, len, wrapped, start + mLen, len);
    }

    private static MarkdownFormatEditResult FormatLink(string text, int start, int len)
    {
        var selected = text.Substring(start, len);
        if (len == 0)
            return new MarkdownFormatEditResult(start, 0, "[link text](https://)", start + 1, "link text".Length);

        var trimmed = selected.Trim();
        var lower = trimmed.ToLowerInvariant();
        if (lower.StartsWith("http://", StringComparison.Ordinal) || lower.StartsWith("https://", StringComparison.Ordinal))
            return new MarkdownFormatEditResult(start, len, $"[link text]({trimmed})", start + 1, "link text".Length);

        const string placeholder = "https://";
        var rep = $"[{selected}]({placeholder})";
        return new MarkdownFormatEditResult(start, len, rep, start + 1 + selected.Length + 2, placeholder.Length);
    }

    private static MarkdownFormatEditResult FormatImage(string text, int start, int len)
    {
        var selected = text.Substring(start, len);
        if (len == 0)
            return new MarkdownFormatEditResult(start, 0, "![alt text](./image.png)", start + 2, "alt text".Length);

        const string placeholder = "./image.png";
        var rep = $"![{selected}]({placeholder})";
        return new MarkdownFormatEditResult(start, len, rep, start + 2 + selected.Length + 2, placeholder.Length);
    }

    internal static (int Start, int Length) LineBlockRange(string text, int start, int len)
    {
        if (text.Length == 0) return (0, 0);
        int end = start + len;
        if (len > 0 && end > 0 && text[end - 1] == '\n')
        {
            end--;
            if (end > start && text[end - 1] == '\r') end--;
        }

        int blockStart = start;
        while (blockStart > 0 && text[blockStart - 1] != '\n') blockStart--;

        int blockEnd = end;
        while (blockEnd < text.Length && text[blockEnd] != '\n') blockEnd++;
        if (blockEnd < text.Length && text[blockEnd] == '\n') blockEnd++;

        return (blockStart, blockEnd - blockStart);
    }

    internal static (string[] Lines, string Trailing) SplitPreservingTrailingNewline(string block)
    {
        if (block.EndsWith("\r\n", StringComparison.Ordinal))
        {
            var body = block[..^2];
            return (body.Split("\r\n"), "\r\n");
        }
        if (block.EndsWith('\n'))
        {
            var body = block[..^1];
            return (body.Split('\n'), "\n");
        }
        return (block.Contains("\r\n", StringComparison.Ordinal) ? block.Split("\r\n") : block.Split('\n'), string.Empty);
    }

    private static (int? Level, string Remainder) StripHeadingPrefix(string line)
    {
        int i = 0;
        while (i < line.Length && line[i] == '#' && i < 6) i++;
        if (i > 0 && i < line.Length && line[i] == ' ')
            return (i, line[(i + 1)..]);
        return (null, line);
    }

    private static MarkdownFormatEditResult ToggleHeading(int level, string text, int start, int len)
    {
        var (bStart, bLen) = LineBlockRange(text, start, len);
        var block = text.Substring(bStart, bLen);
        var (lines, trailing) = SplitPreservingTrailingNewline(block);
        var sep = trailing == "\r\n" || block.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var prefix = new string('#', level) + " ";

        var nonEmpty = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        bool allAtLevel = nonEmpty.Count > 0 && nonEmpty.All(l => StripHeadingPrefix(l).Level == level);

        var transformed = lines.Select(line =>
        {
            if (string.IsNullOrWhiteSpace(line) && lines.Length > 1) return line;
            var (_, rem) = StripHeadingPrefix(line);
            return allAtLevel ? rem : prefix + rem;
        }).ToArray();

        var rep = string.Join(sep, transformed) + trailing;
        int contentLen = Math.Max(0, rep.Length - trailing.Length);
        return len == 0
            ? new MarkdownFormatEditResult(bStart, bLen, rep, bStart + contentLen, 0)
            : new MarkdownFormatEditResult(bStart, bLen, rep, bStart, contentLen);
    }

    private static string? StripNumberedPrefix(string line)
    {
        int i = 0;
        while (i < line.Length && char.IsAsciiDigit(line[i])) i++;
        if (i > 0 && i + 1 < line.Length && line[i] == '.' && line[i + 1] == ' ')
            return line[(i + 2)..];
        return null;
    }

    private static MarkdownFormatEditResult ToggleLinePrefix(string prefix, bool numbered, string text, int start, int len)
    {
        var (bStart, bLen) = LineBlockRange(text, start, len);
        var block = text.Substring(bStart, bLen);
        var (lines, trailing) = SplitPreservingTrailingNewline(block);
        var sep = trailing == "\r\n" || block.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

        var nonEmpty = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        bool allHave = nonEmpty.Count > 0 && (numbered
            ? nonEmpty.All(l => StripNumberedPrefix(l) is not null)
            : nonEmpty.All(l => l.StartsWith(prefix, StringComparison.Ordinal)));

        int counter = 1;
        var transformed = lines.Select(line =>
        {
            if (string.IsNullOrWhiteSpace(line) && lines.Length > 1) return line;
            if (allHave)
            {
                if (numbered) return StripNumberedPrefix(line) ?? line;
                return line.StartsWith(prefix, StringComparison.Ordinal) ? line[prefix.Length..] : line;
            }
            if (numbered) return $"{counter++}. {line}";
            return prefix + line;
        }).ToArray();

        var rep = string.Join(sep, transformed) + trailing;
        int contentLen = Math.Max(0, rep.Length - trailing.Length);
        return len == 0
            ? new MarkdownFormatEditResult(bStart, bLen, rep, bStart + contentLen, 0)
            : new MarkdownFormatEditResult(bStart, bLen, rep, bStart, contentLen);
    }

    private static (string Prefix, string Suffix) BlockLineAffixes(string text, int start, int len)
    {
        bool needLead = start > 0 && text[start - 1] != '\n';
        bool needTrail = start + len < text.Length && text[start + len] != '\n';
        return (needLead ? "\n" : string.Empty, needTrail ? "\n" : string.Empty);
    }

    private static MarkdownFormatEditResult InsertFencedBlock(string language, string placeholder, string text, int start, int len)
    {
        var (lead, trail) = BlockLineAffixes(text, start, len);
        var body = len == 0 ? placeholder : text.Substring(start, len);
        var header = $"```{language}\n";
        var rep = $"{lead}{header}{body}\n```{trail}";
        return new MarkdownFormatEditResult(start, len, rep, start + lead.Length + header.Length, body.Length);
    }

    private static MarkdownFormatEditResult InsertPlantUmlBlock(string text, int start, int len)
    {
        var (lead, trail) = BlockLineAffixes(text, start, len);
        var selected = text.Substring(start, len).Trim('\r', '\n');
        string body;
        int selOff, selLen;
        if (len > 0 && selected.Length > 0)
        {
            body = selected.Contains("@startuml", StringComparison.OrdinalIgnoreCase) ? selected : $"@startuml\n{selected}\n@enduml";
            selOff = 0;
            selLen = body.Length;
        }
        else
        {
            const string line = "Alice -> Bob : Request";
            body = $"@startuml\n{line}\n@enduml";
            selOff = "@startuml\n".Length;
            selLen = line.Length;
        }
        const string header = "```plantuml\n";
        var rep = $"{lead}{header}{body}\n```{trail}";
        return new MarkdownFormatEditResult(start, len, rep, start + lead.Length + header.Length + selOff, selLen);
    }

    private static MarkdownFormatEditResult InsertTable(string text, int start, int len)
    {
        var (lead, trail) = BlockLineAffixes(text, start, len);
        const string table = "| Column 1 | Column 2 | Column 3 |\n| --- | --- | --- |\n| Value 1 | Value 2 | Value 3 |\n| Value 4 | Value 5 | Value 6 |";
        var rep = $"{lead}{table}{trail}";
        return new MarkdownFormatEditResult(start, len, rep, start + lead.Length + 2, "Column 1".Length);
    }

    private static MarkdownFormatEditResult InsertHorizontalRule(string text, int start, int len)
    {
        string lead;
        if (start == 0) lead = string.Empty;
        else if (text[start - 1] == '\n') lead = (start >= 2 && text[start - 2] == '\n') ? string.Empty : "\n";
        else lead = "\n\n";
        var rep = $"{lead}---\n\n";
        return new MarkdownFormatEditResult(start, len, rep, start + rep.Length, 0);
    }
}
