using System.Text.RegularExpressions;

namespace Topograph.Core;

public enum CompletionCategory
{
    Directive,
    Theme,
    Skinparam,
    Keyword,
    Symbol,
    Snippet
}

public sealed record CompletionItem(
    string Label,
    string InsertText,
    CompletionCategory Category,
    string Detail)
{
    public string Id => $"{Category}:{Label}";
}

public static partial class PlantUmlAutocompleteEngine
{
    private static readonly (string Name, string Detail)[] SkinparamNames =
    [
        ("backgroundColor", "Diagram canvas background (#hex)"),
        ("defaultFontName", "Default font family name"),
        ("defaultFontSize", "Default font size (pt)"),
        ("defaultFontColor", "Default font color (#hex)"),
        ("roundCorner", "Corner radius in pixels"),
        ("shadowing", "Drop shadows (true | false)"),
        ("linetype", "Edge routing (ortho | polyline)"),
        ("nodesep", "Horizontal spacing between nodes"),
        ("ranksep", "Vertical spacing between ranks"),
        ("padding", "Inner node padding in pixels"),
        ("ArrowColor", "Connector arrow stroke color"),
        ("ArrowThickness", "Connector stroke width"),
        ("monochrome", "Monochrome grayscale rendering (true | false)"),
        ("PackageStyle", "Package shape (rectangle | folder | frame | cloud | database)"),
        ("dpi", "Rasterization DPI (e.g. 192, 288)"),
        ("maxMessageSize", "Wrap sequence labels after N pixels"),
        ("ParticipantBackgroundColor", "Sequence participant fill"),
        ("ParticipantBorderColor", "Sequence participant border"),
        ("SequenceBoxBorderColor", "Sequence box frame border"),
        ("SequenceLifeLineBorderColor", "Sequence lifeline stroke"),
        ("ClassBackgroundColor", "Class box fill color"),
        ("ClassBorderColor", "Class box border color"),
        ("ComponentBackgroundColor", "Component fill color"),
        ("ComponentBorderColor", "Component border color"),
        ("NoteBackgroundColor", "Note box fill color"),
        ("NoteBorderColor", "Note box border color"),
        ("StateBackgroundColor", "State node fill color"),
        ("ActivityBackgroundColor", "Activity node fill color")
    ];

    private static readonly (string Name, string Detail)[] StartEndDirectives =
    [
        ("@startuml", "Start UML / Sequence / Class / Component diagram"),
        ("@enduml", "End UML diagram block"),
        ("@startmindmap", "Start MindMap diagram"),
        ("@endmindmap", "End MindMap diagram"),
        ("@startwbs", "Start Work Breakdown Structure"),
        ("@endwbs", "End Work Breakdown Structure"),
        ("@startjson", "Start JSON structure diagram"),
        ("@endjson", "End JSON diagram"),
        ("@startgantt", "Start Gantt timeline"),
        ("@endgantt", "End Gantt timeline")
    ];

    private static readonly (string Name, string Detail)[] PreprocessorDirectives =
    [
        ("!theme ", "Apply a built-in PlantUML theme"),
        ("!option handwritten true", "Enable sketchy hand-drawn rendering"),
        ("!option handwritten false", "Disable sketchy hand-drawn rendering"),
        ("!pragma layout smetana", "Use built-in Java layout engine"),
        ("!include ", "Include external .puml / .iuml file"),
        ("!define ", "Define preprocessor constant or macro")
    ];

    private static readonly (string Name, string Detail)[] StandardKeywords =
    [
        ("participant", "Sequence diagram participant"),
        ("actor", "Stick-figure actor"),
        ("boundary", "Boundary / interface actor"),
        ("control", "Control service / handler"),
        ("entity", "Domain entity"),
        ("database", "Database / persistence store"),
        ("collections", "Collection / multi-instance node"),
        ("queue", "Message queue / Kafka topic"),
        ("class", "Class definition"),
        ("interface", "Interface definition"),
        ("abstract", "Abstract class"),
        ("enum", "Enumeration type"),
        ("component", "Architecture component"),
        ("package", "Logical grouping package"),
        ("node", "Deployment / runtime node"),
        ("cloud", "Cloud boundary / external service"),
        ("rectangle", "Generic container / box"),
        ("state", "State machine state"),
        ("object", "Object instance"),
        ("skinparam", "Set diagram styling parameter"),
        ("scale", "Set width, height, or scale factor"),
        ("title", "Set diagram title"),
        ("caption", "Set bottom caption"),
        ("header", "Set page header"),
        ("footer", "Set page footer"),
        ("legend", "Add diagram legend"),
        ("note", "Attach annotation note"),
        ("activate", "Activate sequence lifeline"),
        ("deactivate", "Deactivate sequence lifeline"),
        ("autonumber", "Auto-number sequence messages"),
        ("left to right direction", "Horizontal flow layout"),
        ("top to bottom direction", "Vertical flow layout"),
        ("alt", "Conditional branch block"),
        ("else", "Alternative branch"),
        ("opt", "Optional fragment"),
        ("loop", "Loop fragment"),
        ("group", "Named sequence group"),
        ("box", "Group participants in box"),
        ("hide", "Hide members, footbox, or stereotypes"),
        ("show", "Show hidden elements")
    ];

    private static readonly (string Label, string InsertText, string Detail)[] Snippets =
    [
        ("participant \"Name\" as Alias", "participant \"Service Name\" as Svc", "Participant with display label & alias"),
        ("class Name { ... }", "class ClassName {\n  +id: UUID\n  +execute(): void\n}", "Class block with fields & methods"),
        ("alt / else / end", "alt condition\n  \nelse fallback\n  \nend", "Sequence conditional block"),
        ("note right of", "note right of ", "Inline note attached to participant/node"),
        ("package \"Name\" { ... }", "package \"Layer Name\" {\n  \n}", "Component / Class package container")
    ];

    public static (int ReplaceStart, int ReplaceLength, List<CompletionItem> Items) Complete(
        string text,
        int cursorOffset,
        bool forceTrigger = false)
    {
        text ??= string.Empty;
        int clampedOffset = Math.Clamp(cursorOffset, 0, text.Length);

        int lineStart = text.LastIndexOf('\n', Math.Max(0, clampedOffset - 1));
        lineStart = lineStart < 0 ? 0 : lineStart + 1;
        string lineUpToCursor = text[lineStart..clampedOffset];
        string trimmedLine = lineUpToCursor.TrimStart();

        if (trimmedLine.StartsWith('\''))
        {
            return (clampedOffset, 0, []);
        }

        var (tokenStart, tokenLength) = TrailingTokenRange(lineUpToCursor, lineStart);
        string prefix = text.Substring(tokenStart, tokenLength);
        string lowerLine = trimmedLine.ToLowerInvariant();

        if (lowerLine.StartsWith("!theme ", StringComparison.Ordinal))
        {
            string afterTheme = trimmedLine["!theme ".Length..].TrimStart();
            bool atTrailingSpace = afterTheme.Length == 0 && lineUpToCursor.EndsWith(' ');
            int repStart = atTrailingSpace ? clampedOffset : tokenStart;
            int repLen = atTrailingSpace ? 0 : tokenLength;
            var candidates = PlantUmlCatalog.AvailableThemes
                .Select(t => new CompletionItem(t, t, CompletionCategory.Theme, "Built-in PlantUML theme"))
                .ToList();
            return (repStart, repLen, FilterAndRank(candidates, afterTheme));
        }

        if (TryMatchSkinparamValueContext(trimmedLine, out var spName, out var spValuePrefix))
        {
            int repStart = spValuePrefix.Length == 0 ? clampedOffset : tokenStart;
            int repLen = spValuePrefix.Length == 0 ? 0 : tokenLength;
            var values = ValueSuggestions(spName);
            if (values.Count > 0)
            {
                return (repStart, repLen, FilterAndRank(values, spValuePrefix));
            }
        }

        if (lowerLine == "skinparam" || lowerLine.StartsWith("skinparam ", StringComparison.Ordinal))
        {
            string afterSkinparam = trimmedLine["skinparam".Length..].TrimStart();
            bool atTrailingSpace = afterSkinparam.Length == 0 && lineUpToCursor.EndsWith(' ');
            int repStart = atTrailingSpace ? clampedOffset : tokenStart;
            int repLen = atTrailingSpace ? 0 : tokenLength;
            var items = SkinparamNames
                .Select(s => new CompletionItem(s.Name, s.Name + " ", CompletionCategory.Skinparam, s.Detail))
                .ToList();
            return (repStart, repLen, FilterAndRank(items, afterSkinparam));
        }

        if (prefix.StartsWith('@'))
        {
            var items = StartEndDirectives
                .Select(d => new CompletionItem(d.Name, d.Name, CompletionCategory.Directive, d.Detail))
                .ToList();
            return (tokenStart, tokenLength, FilterAndRank(items, prefix));
        }

        if (prefix.StartsWith('!'))
        {
            var items = PreprocessorDirectives
                .Select(d => new CompletionItem(d.Name.Trim(), d.Name, CompletionCategory.Directive, d.Detail))
                .ToList();
            return (tokenStart, tokenLength, FilterAndRank(items, prefix));
        }

        if (!forceTrigger && prefix.Length < 2)
        {
            return (clampedOffset, 0, []);
        }

        var pool = new List<CompletionItem>();
        foreach (var sym in ExtractDocumentSymbols(text))
        {
            if (sym != prefix)
            {
                pool.Add(new CompletionItem(sym, sym, CompletionCategory.Symbol, "Declared in diagram"));
            }
        }

        foreach (var kw in StandardKeywords)
        {
            pool.Add(new CompletionItem(kw.Name, kw.Name, CompletionCategory.Keyword, kw.Detail));
        }

        foreach (var snip in Snippets)
        {
            pool.Add(new CompletionItem(snip.Label, snip.InsertText, CompletionCategory.Snippet, snip.Detail));
        }

        var ranked = FilterAndRank(pool, prefix).Take(20).ToList();
        return (tokenStart, tokenLength, ranked);
    }

    public static List<string> ExtractDocumentSymbols(string text)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var ordered = new List<string>();

        void Collect(Regex regex)
        {
            foreach (Match m in regex.Matches(text))
            {
                if (!m.Success || m.Groups.Count < 2) continue;
                var sym = m.Groups[1].Value;
                if (seen.Add(sym))
                {
                    ordered.Add(sym);
                }
            }
        }

        Collect(AliasRegex());
        Collect(DeclRegex());
        return ordered;
    }

    private static (int Start, int Length) TrailingTokenRange(string lineUpToCursor, int lineStartOffset)
    {
        int len = lineUpToCursor.Length;
        int start = len;
        while (start > 0)
        {
            char ch = lineUpToCursor[start - 1];
            bool isTokenChar = char.IsLetterOrDigit(ch) || ch is '_' or '-' or '@' or '!' or '#';
            if (!isTokenChar) break;
            start--;
        }
        return (lineStartOffset + start, len - start);
    }

    private static bool TryMatchSkinparamValueContext(string trimmedLine, out string name, out string valuePrefix)
    {
        name = string.Empty;
        valuePrefix = string.Empty;
        var parts = trimmedLine.Split(' ');
        if (parts.Length < 3 || !parts[0].Equals("skinparam", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        name = parts[1];
        valuePrefix = string.Join(' ', parts[2..]).Trim();
        return true;
    }

    private static List<CompletionItem> ValueSuggestions(string name)
    {
        var lower = name.ToLowerInvariant();
        if (lower == "linetype")
        {
            return
            [
                new CompletionItem("ortho", "ortho", CompletionCategory.Keyword, "Orthogonal right-angle edges"),
                new CompletionItem("polyline", "polyline", CompletionCategory.Keyword, "Straight polyline edges")
            ];
        }
        if (lower is "shadowing" or "monochrome")
        {
            return
            [
                new CompletionItem("true", "true", CompletionCategory.Keyword, $"Enable {name}"),
                new CompletionItem("false", "false", CompletionCategory.Keyword, $"Disable {name}")
            ];
        }
        if (lower == "packagestyle")
        {
            return new[] { "rectangle", "folder", "frame", "cloud", "database", "node" }
                .Select(s => new CompletionItem(s, s, CompletionCategory.Keyword, "Package border style"))
                .ToList();
        }
        if (lower.Contains("color", StringComparison.Ordinal))
        {
            (string Hex, string Label)[] presets =
            [
                ("#FFFFFF", "Pure White"),
                ("#F8FAFC", "Slate 50"),
                ("#EFF6FF", "Blue 50"),
                ("#DBEAFE", "Blue 100"),
                ("#2563EB", "Blue 600"),
                ("#0F172A", "Slate 900"),
                ("#1E293B", "Slate 800"),
                ("#10B981", "Emerald 500"),
                ("#F59E0B", "Amber 500")
            ];
            return presets
                .Select(p => new CompletionItem($"{p.Hex} ({p.Label})", p.Hex, CompletionCategory.Keyword, "Hex color preset"))
                .ToList();
        }
        return [];
    }

    private static List<CompletionItem> FilterAndRank(List<CompletionItem> items, string prefix)
    {
        var cleanPrefix = prefix.Trim().ToLowerInvariant();
        if (cleanPrefix.Length == 0) return items;

        var prefixMatches = items.Where(i => i.Label.StartsWith(cleanPrefix, StringComparison.OrdinalIgnoreCase));
        var substringMatches = items.Where(i =>
            !i.Label.StartsWith(cleanPrefix, StringComparison.OrdinalIgnoreCase)
            && i.Label.Contains(cleanPrefix, StringComparison.OrdinalIgnoreCase));

        return [.. prefixMatches, .. substringMatches];
    }

    [GeneratedRegex(@"\bas\s+([A-Za-z_][A-Za-z0-9_]*)", RegexOptions.IgnoreCase)]
    private static partial Regex AliasRegex();

    [GeneratedRegex(@"^\s*(?:actor|participant|boundary|control|entity|database|collections|queue|class|interface|abstract|enum|component|node|cloud|state|object|rectangle)\s+""?([A-Za-z_][A-Za-z0-9_]*)""?", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex DeclRegex();
}
