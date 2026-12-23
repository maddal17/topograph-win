using System.Text.RegularExpressions;

namespace Topograph.Core;

public static class MermaidSupport
{
    public static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "mmd", "mermaid"
    };

    public const string BlankFlowchart = """
        flowchart LR
          A[Client] --> B[API Gateway]
          B --> C[Service]
          C --> D[(Database)]
        """;

    public const string SequenceTemplate = """
        sequenceDiagram
          autonumber
          actor Client
          participant API as API Gateway
          participant Svc as Service
          database DB as PostgreSQL
          Client->>API: POST /v2/orders
          API->>Svc: Create Order
          Svc->>DB: INSERT order
          DB-->>Svc: OK
          Svc-->>API: 201 Created
          API-->>Client: Order Created
        """;

    public const string StateTemplate = """
        stateDiagram-v2
          [*] --> Draft
          Draft --> Pending : Submit
          Pending --> Approved : Approve
          Pending --> Rejected : Reject
          Approved --> [*]
          Rejected --> [*]
        """;

    public const string ErTemplate = """
        erDiagram
          CUSTOMER ||--o{ ORDER : places
          ORDER ||--|{ LINE_ITEM : contains
          CUSTOMER {
            uuid id PK
            string email
          }
          ORDER {
            uuid id PK
            uuid customer_id FK
            string status
          }
          LINE_ITEM {
            uuid id PK
            uuid order_id FK
            decimal amount
          }
        """;

    private static readonly string[] HeaderKeywords =
    [
        "flowchart", "graph ", "graph\n", "sequenceDiagram", "stateDiagram", "stateDiagram-v2",
        "erDiagram", "classDiagram", "gantt", "journey", "mindmap", "pie", "gitGraph",
        "C4Context", "C4Container", "C4Component", "timeline", "quadrantChart", "xychart-beta"
    ];

    public static bool IsMermaidContent(string? content)
    {
        if (string.IsNullOrWhiteSpace(content)) return false;
        var lines = content.Replace("\r\n", "\n").Split('\n');
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("%%", StringComparison.Ordinal)) continue;
            return HeaderKeywords.Any(kw => trimmed.StartsWith(kw, StringComparison.OrdinalIgnoreCase));
        }
        return false;
    }

    public static string? DetectDiagramType(string? content)
    {
        if (string.IsNullOrWhiteSpace(content)) return null;
        var lines = content.Replace("\r\n", "\n").Split('\n');
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("%%", StringComparison.Ordinal)) continue;
            var parts = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length > 0 ? parts[0] : null;
        }
        return null;
    }
}

public static class MermaidValidator
{
    private static readonly HashSet<string> KnownHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "flowchart", "graph", "sequencediagram", "statediagram", "statediagram-v2",
        "erdiagram", "classdiagram", "gantt", "journey", "mindmap", "pie", "gitgraph",
        "c4context", "c4container", "c4component", "c4dynamic", "c4deployment",
        "timeline", "quadrantchart", "xychart-beta", "zenuml", "sankey-beta", "block-beta"
    };

    public static DiagramSyntaxError? Validate(string? source)
    {
        var lines = (source ?? string.Empty).Replace("\r\n", "\n").Split('\n');
        bool headerFound = false;
        int headerLine = 1;
        int subgraphDepth = 0;
        int blockDepth = 0;
        int braceDepth = 0;
        string headerToken = string.Empty;

        for (int idx = 0; idx < lines.Length; idx++)
        {
            int lineNum = idx + 1;
            var trimmed = lines[idx].Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("%%", StringComparison.Ordinal)) continue;

            if (!headerFound)
            {
                var parts = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                var firstWord = parts.Length > 0 ? parts[0].ToLowerInvariant() : string.Empty;
                if (!KnownHeaders.Contains(firstWord))
                {
                    return new DiagramSyntaxError(
                        lineNum,
                        $"Unknown or missing Mermaid diagram header '{firstWord}'. Expected e.g. flowchart, sequenceDiagram, stateDiagram-v2, erDiagram.");
                }
                headerFound = true;
                headerLine = lineNum;
                headerToken = firstWord;
                continue;
            }

            var lower = trimmed.ToLowerInvariant();
            if (lower.StartsWith("subgraph ", StringComparison.Ordinal) || lower == "subgraph")
            {
                subgraphDepth++;
            }
            else if (headerToken == "sequencediagram" &&
                     (lower.StartsWith("alt ", StringComparison.Ordinal)
                      || lower.StartsWith("opt ", StringComparison.Ordinal)
                      || lower.StartsWith("loop ", StringComparison.Ordinal)
                      || lower.StartsWith("par ", StringComparison.Ordinal)
                      || lower.StartsWith("critical ", StringComparison.Ordinal)
                      || lower.StartsWith("break ", StringComparison.Ordinal)
                      || lower.StartsWith("rect ", StringComparison.Ordinal)))
            {
                blockDepth++;
            }
            else if (lower == "end")
            {
                if (blockDepth > 0) blockDepth--;
                else if (subgraphDepth > 0) subgraphDepth--;
                else return new DiagramSyntaxError(lineNum, "Unexpected 'end' without a matching subgraph or control block.");
            }

            if (headerToken != "erdiagram" || !trimmed.Contains("--", StringComparison.Ordinal))
            {
                foreach (var ch in trimmed)
                {
                    if (ch == '{') braceDepth++;
                    else if (ch == '}') braceDepth--;
                }
                if (braceDepth < 0)
                {
                    return new DiagramSyntaxError(lineNum, "Unmatched closing brace '}'.");
                }
            }
        }

        if (!headerFound)
            return new DiagramSyntaxError(1, "Mermaid diagram is empty.");
        if (subgraphDepth > 0)
            return new DiagramSyntaxError(headerLine, "Unclosed 'subgraph' block (missing 'end').");
        if (blockDepth > 0)
            return new DiagramSyntaxError(headerLine, "Unclosed sequence control block (missing 'end').");
        if (braceDepth != 0)
            return new DiagramSyntaxError(headerLine, "Unbalanced curly braces '{' / '}' in Mermaid diagram.");
        return null;
    }
}

public static partial class MermaidSyntaxHighlighter
{
    [GeneratedRegex(@"^\s*%%.*$", RegexOptions.Multiline)]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"""(?:\\.|[^""\\\n])*""")]
    private static partial Regex StringRegex();

    [GeneratedRegex(@"\b(?:flowchart|graph|sequenceDiagram|stateDiagram|stateDiagram-v2|erDiagram|classDiagram|subgraph|end|participant|actor|database|alt|else|opt|loop|par|and|rect|autonumber|Note|over|right of|left of|state|class|as|TB|TD|BT|RL|LR)\b")]
    private static partial Regex KeywordRegex();

    [GeneratedRegex(@"-->>|->>|-->|---|-\.-|==>|\|\|--o\{|\|\|--\|\{|\}o--\|\||\.\.>")]
    private static partial Regex ArrowRegex();

    public static List<HighlightToken> Tokenize(string text)
    {
        if (string.IsNullOrEmpty(text)) return [];
        var occupied = new bool[text.Length];
        var tokens = new List<HighlightToken>();

        void Claim(Regex regex, PlantUmlTokenKind kind)
        {
            foreach (Match m in regex.Matches(text))
            {
                if (!m.Success || m.Length <= 0) continue;
                int start = m.Index;
                int end = start + m.Length;
                bool overlap = false;
                for (int i = start; i < end; i++)
                {
                    if (occupied[i]) { overlap = true; break; }
                }
                if (overlap) continue;
                for (int i = start; i < end; i++) occupied[i] = true;
                tokens.Add(new HighlightToken(start, m.Length, kind));
            }
        }

        Claim(CommentRegex(), PlantUmlTokenKind.Comment);
        Claim(StringRegex(), PlantUmlTokenKind.String);
        Claim(KeywordRegex(), PlantUmlTokenKind.Keyword);
        Claim(ArrowRegex(), PlantUmlTokenKind.Arrow);
        return tokens;
    }
}

public static partial class MermaidDiffEngine
{
    [GeneratedRegex(@"^\s*([A-Za-z0-9_.\-]+)(?:\s*(?:\[\(|\(\(|\{\{|\[\[|\[|\(|\{)([^\]\)\}]+)(?:\)\]|\]\]|\)\)|\}\}|\]|\)|\}))?\s*(?:-->>|->>|-->|---|-\.->|==>|\|\|--o\{|\|\|--\|\{|\}o--o\{|->)(?:\s*\|([^|]*)\|)?\s*([A-Za-z0-9_.\-]+)(?:\s*(?:\[\(|\(\(|\{\{|\[\[|\[|\(|\{)([^\]\)\}]+)(?:\)\]|\]\]|\)\)|\}\}|\]|\)|\}))?(?:\s*[:|]\s*(.*))?$")]
    private static partial Regex EdgeRegex();

    [GeneratedRegex(@"^\s*([A-Za-z0-9_.\-]+)\s*(?:\[\(|\(\(|\{\{|\[\[|\[|\(|\{)([^\]\)\}]+)(?:\)\]|\]\]|\)\)|\}\}|\]|\)|\})\s*$")]
    private static partial Regex FlowchartNodeRegex();

    [GeneratedRegex(@"^\s*(?:participant|actor|database|state|class|entity|subgraph)\s+([A-Za-z0-9_.\-]+)(?:\s+as\s+(.+))?$", RegexOptions.IgnoreCase)]
    private static partial Regex DeclRegex();

    private readonly record struct Elem(string Kind, string Label, string Detail, int Line);

    public static DiagramDiffReport Diff(string baseSource, string targetSource)
    {
        var (baseType, baseEntries) = ExtractElements(baseSource ?? string.Empty);
        var (targetType, targetEntries) = ExtractElements(targetSource ?? string.Empty);

        var items = new List<DiagramDiffItem>();
        int added = 0, removed = 0, modified = 0, unchanged = 0;

        if (!string.Equals(baseType, targetType, StringComparison.Ordinal) &&
            (baseType.Length > 0 || targetType.Length > 0))
        {
            modified++;
            items.Add(new DiagramDiffItem(
                Id: "mmd:type",
                KindWire: DiagramDiffKind.Modified.WireValue(),
                ElementType: "header",
                Label: "Diagram Type",
                Summary: $"{baseType} \u2192 {targetType}",
                PropertyDiffs: [new DiagramPropertyDiff("type", baseType, targetType)],
                BaseLine: 1,
                TargetLine: 1));
        }

        var allKeys = baseEntries.Keys.Union(targetEntries.Keys, StringComparer.Ordinal)
            .OrderBy(k => k, StringComparer.Ordinal);

        foreach (var key in allKeys)
        {
            bool hasB = baseEntries.TryGetValue(key, out var bv);
            bool hasT = targetEntries.TryGetValue(key, out var tv);
            if (!hasB && hasT)
            {
                added++;
                items.Add(new DiagramDiffItem(
                    Id: $"mmd:add:{key}",
                    KindWire: DiagramDiffKind.Added.WireValue(),
                    ElementType: tv.Kind,
                    Label: tv.Label,
                    Summary: $"Added {tv.Kind}: {tv.Label}",
                    TargetLine: tv.Line));
            }
            else if (hasB && !hasT)
            {
                removed++;
                items.Add(new DiagramDiffItem(
                    Id: $"mmd:rem:{key}",
                    KindWire: DiagramDiffKind.Removed.WireValue(),
                    ElementType: bv.Kind,
                    Label: bv.Label,
                    Summary: $"Removed {bv.Kind}: {bv.Label}",
                    BaseLine: bv.Line));
            }
            else if (hasB && hasT)
            {
                if (!string.Equals(bv.Detail, tv.Detail, StringComparison.Ordinal))
                {
                    modified++;
                    items.Add(new DiagramDiffItem(
                        Id: $"mmd:mod:{key}",
                        KindWire: DiagramDiffKind.Modified.WireValue(),
                        ElementType: tv.Kind,
                        Label: tv.Label,
                        Summary: $"{bv.Detail} \u2192 {tv.Detail}",
                        PropertyDiffs: [new DiagramPropertyDiff("label", bv.Detail, tv.Detail)],
                        BaseLine: bv.Line,
                        TargetLine: tv.Line));
                }
                else
                {
                    unchanged++;
                }
            }
        }

        return new DiagramDiffReport(
            FormatWire: "mermaid",
            StrategyWire: CompareStrategy.MermaidStructuralDiff.WireValue(),
            AlignOffsetX: 0,
            AlignOffsetY: 0,
            Counts: new DiagramDiffCounts(added, removed, modified, 0, unchanged),
            Items: items,
            UnchangedBaseIds: [],
            UnchangedTargetIds: [],
            MatchedIdPairs: new Dictionary<string, string>(StringComparer.Ordinal),
            Warnings: []);
    }

    private static (string Type, Dictionary<string, Elem> Entries) ExtractElements(string source)
    {
        var type = MermaidSupport.DetectDiagramType(source) ?? string.Empty;
        var entries = new Dictionary<string, Elem>(StringComparer.Ordinal);
        var lines = source.Replace("\r\n", "\n").Split('\n');
        for (int idx = 0; idx < lines.Length; idx++)
        {
            var line = lines[idx];
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("%%", StringComparison.Ordinal)) continue;

            var dm = DeclRegex().Match(line);
            if (dm.Success)
            {
                var id = dm.Groups[1].Value;
                var alias = dm.Groups[2].Success ? dm.Groups[2].Value.Trim() : id;
                entries[$"node:{id}"] = new Elem("node", id, alias, idx + 1);
                continue;
            }

            var em = EdgeRegex().Match(line);
            if (em.Success)
            {
                var from = em.Groups[1].Value;
                var fromLabel = em.Groups[2].Success ? em.Groups[2].Value.Trim() : string.Empty;
                var pipeLabel = em.Groups[3].Success ? em.Groups[3].Value.Trim() : string.Empty;
                var to = em.Groups[4].Value;
                var toLabel = em.Groups[5].Success ? em.Groups[5].Value.Trim() : string.Empty;
                var tailLabel = em.Groups[6].Success ? em.Groups[6].Value.Trim() : string.Empty;

                if (fromLabel.Length > 0)
                    entries[$"node:{from}"] = new Elem("node", from, fromLabel, idx + 1);
                if (toLabel.Length > 0)
                    entries[$"node:{to}"] = new Elem("node", to, toLabel, idx + 1);

                var lbl = pipeLabel.Length > 0 ? pipeLabel : tailLabel;
                var baseKey = $"edge:{from}->{to}";
                var finalKey = entries.ContainsKey(baseKey) ? $"{baseKey}#{idx}" : baseKey;
                entries[finalKey] = new Elem("edge", $"{from} \u2192 {to}", lbl, idx + 1);
                continue;
            }

            var fn = FlowchartNodeRegex().Match(line);
            if (fn.Success)
            {
                var id = fn.Groups[1].Value;
                var label = fn.Groups[2].Value.Trim();
                entries[$"node:{id}"] = new Elem("node", id, label, idx + 1);
            }
        }
        return (type, entries);
    }
}
