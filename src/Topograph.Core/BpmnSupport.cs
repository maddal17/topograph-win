using System.Text.RegularExpressions;
using System.Xml;

namespace Topograph.Core;

public static class BpmnSupport
{
    public static readonly HashSet<string> BpmnExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "bpmn", "bpmn2"
    };

    public static readonly HashSet<string> MarkdownExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "md", "markdown"
    };

    public static readonly HashSet<string> SwaggerExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "json", "yaml", "yml"
    };

    public static DiagramDocumentMode DetectMode(string? filePath, string content)
    {
        if (!string.IsNullOrEmpty(filePath))
        {
            var ext = Path.GetExtension(filePath).TrimStart('.').ToLowerInvariant();
            if (!string.IsNullOrEmpty(ext))
            {
                if (BpmnExtensions.Contains(ext)) return DiagramDocumentMode.Bpmn;
                if (MermaidSupport.Extensions.Contains(ext)) return DiagramDocumentMode.Mermaid;
                if (WhiteboardSupport.Extensions.Contains(ext)) return DiagramDocumentMode.Whiteboard;
                if (SqlDdlSupport.Extensions.Contains(ext)) return DiagramDocumentMode.SqlDdl;
                if (WorkspaceScanner.PlantUmlExtensions.Contains(ext)) return DiagramDocumentMode.PlantUML;
                if (MarkdownExtensions.Contains(ext)) return DiagramDocumentMode.Markdown;
                if (SwaggerExtensions.Contains(ext))
                {
                    var name = Path.GetFileName(filePath);
                    if (name.Contains("swagger", StringComparison.OrdinalIgnoreCase)
                        || name.Contains("openapi", StringComparison.OrdinalIgnoreCase)
                        || SwaggerValidator.IsSwaggerContent(content))
                    {
                        return DiagramDocumentMode.Swagger;
                    }
                }
                if (JsonDataSupport.AllExtensions.Contains(ext))
                {
                    return DiagramDocumentMode.JsonData;
                }
                if (ext == "log" && JsonDataSupport.IsJsonLineLogContent(content))
                {
                    return DiagramDocumentMode.JsonData;
                }
            }

            if (JsonDataSupport.IsJsonDataDotfile(filePath))
            {
                return DiagramDocumentMode.JsonData;
            }
        }

        var trimmed = (content ?? string.Empty).Trim();
        if (trimmed.Length == 0) return DiagramDocumentMode.PlantUML;

        if (WhiteboardSupport.IsWhiteboardContent(trimmed))
        {
            return DiagramDocumentMode.Whiteboard;
        }

        var sample = trimmed.Length > 2048 ? trimmed[..2048].ToLowerInvariant() : trimmed.ToLowerInvariant();
        if (sample.Contains("http://www.omg.org/spec/bpmn/20100524/model", StringComparison.Ordinal)
            || sample.Contains("<bpmn:definitions", StringComparison.Ordinal)
            || sample.Contains("<bpmn2:definitions", StringComparison.Ordinal)
            || (sample.Contains("<definitions", StringComparison.Ordinal) && sample.Contains("bpmndi", StringComparison.Ordinal)))
        {
            return DiagramDocumentMode.Bpmn;
        }

        if (SqlDdlSupport.IsSqlDdlContent(trimmed))
        {
            return DiagramDocumentMode.SqlDdl;
        }

        if (SwaggerValidator.IsSwaggerContent(trimmed))
        {
            return DiagramDocumentMode.Swagger;
        }

        if (string.IsNullOrEmpty(filePath) && MermaidSupport.IsMermaidContent(trimmed))
        {
            return DiagramDocumentMode.Mermaid;
        }

        if (string.IsNullOrEmpty(filePath) && JsonDataSupport.IsJsonOrAdjacentContent(trimmed))
        {
            return DiagramDocumentMode.JsonData;
        }

        return DiagramDocumentMode.PlantUML;
    }
}

public static class BpmnXmlValidator
{
    public static DiagramSyntaxError? Validate(string xml)
    {
        var trimmed = (xml ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return new DiagramSyntaxError(1, "BPMN XML document is empty.");
        }

        string? rootName = null;
        int rootLine = 1;

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            XmlResolver = null
        };

        try
        {
            using var sr = new StringReader(trimmed);
            using var reader = XmlReader.Create(sr, settings);
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element && rootName is null)
                {
                    rootName = reader.Name;
                    if (reader is IXmlLineInfo lineInfo && lineInfo.HasLineInfo())
                    {
                        rootLine = Math.Max(1, lineInfo.LineNumber);
                    }
                }
            }
        }
        catch (XmlException ex)
        {
            return new DiagramSyntaxError(Math.Max(1, ex.LineNumber), ex.Message);
        }
        catch (Exception ex)
        {
            return new DiagramSyntaxError(1, ex.Message);
        }

        if (string.IsNullOrEmpty(rootName))
        {
            return new DiagramSyntaxError(1, "No root XML element found.");
        }

        int colonIdx = rootName.LastIndexOf(':');
        var localName = colonIdx >= 0 ? rootName[(colonIdx + 1)..] : rootName;
        if (!string.Equals(localName, "definitions", StringComparison.OrdinalIgnoreCase))
        {
            return new DiagramSyntaxError(rootLine, $"Root element must be BPMN <definitions> (found <{rootName}>).");
        }

        return null;
    }
}

public static partial class XmlSyntaxHighlighter
{
    public static List<HighlightToken> Tokenize(string text)
    {
        if (string.IsNullOrEmpty(text)) return [];

        var occupied = new bool[text.Length];
        var tokens = new List<HighlightToken>();

        void ClaimMatches(Regex regex, PlantUmlTokenKind kind)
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

        ClaimMatches(CommentRegex(), PlantUmlTokenKind.Comment);
        ClaimMatches(CDataRegex(), PlantUmlTokenKind.ColorHex);
        ClaimMatches(ProcessingInstructionRegex(), PlantUmlTokenKind.Preprocessor);
        ClaimMatches(DoubleQuotedStringRegex(), PlantUmlTokenKind.String);
        ClaimMatches(SingleQuotedStringRegex(), PlantUmlTokenKind.String);
        ClaimMatches(TagNameRegex(), PlantUmlTokenKind.Directive);
        ClaimMatches(AttrNameRegex(), PlantUmlTokenKind.Keyword);
        ClaimMatches(EntityRegex(), PlantUmlTokenKind.TypeKeyword);

        return tokens;
    }

    [GeneratedRegex(@"<!--[\s\S]*?-->")]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"<!\[CDATA\[[\s\S]*?\]\]>")]
    private static partial Regex CDataRegex();

    [GeneratedRegex(@"<\?[\s\S]*?\?>")]
    private static partial Regex ProcessingInstructionRegex();

    [GeneratedRegex("\"[^\"\\r\\n]*\"")]
    private static partial Regex DoubleQuotedStringRegex();

    [GeneratedRegex(@"'[^'\r\n]*'")]
    private static partial Regex SingleQuotedStringRegex();

    [GeneratedRegex(@"</?[A-Za-z_][A-Za-z0-9_.:-]*|/?>")]
    private static partial Regex TagNameRegex();

    [GeneratedRegex(@"\b[A-Za-z_][A-Za-z0-9_.:-]*(?=\s*=)")]
    private static partial Regex AttrNameRegex();

    [GeneratedRegex(@"&(?:#\d+|#x[0-9A-Fa-f]+|[A-Za-z][A-Za-z0-9]+);")]
    private static partial Regex EntityRegex();
}

public static class BpmnSourceNavigator
{
    public static int? ResolveLine(string elementId, string xml)
    {
        var trimmed = (elementId ?? string.Empty).Trim();
        if (trimmed.Length == 0 || string.IsNullOrEmpty(xml)) return null;

        var doubleQuoted = $"id=\"{trimmed}\"";
        var singleQuoted = $"id='{trimmed}'";
        var lines = xml.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');

        int? fallbackLine = null;
        for (int idx = 0; idx < lines.Length; idx++)
        {
            var line = lines[idx];
            if (line.Contains(doubleQuoted, StringComparison.Ordinal) || line.Contains(singleQuoted, StringComparison.Ordinal))
            {
                int oneBased = idx + 1;
                if (!line.Contains("bpmndi:", StringComparison.Ordinal) && !line.Contains("bpmnElement=", StringComparison.Ordinal))
                {
                    return oneBased;
                }
                fallbackLine ??= oneBased;
            }
        }
        return fallbackLine;
    }
}

public sealed record BpmnProcessDefinition(string Id, string? Name = null);

public sealed record BpmnProcessIndexEntry(
    string ProcessId,
    string? ProcessName,
    string FilePath,
    string CanonicalPath);

public static partial class BpmnProcessIndexer
{
    public static List<BpmnProcessDefinition> ExtractProcesses(string xml)
    {
        if (string.IsNullOrEmpty(xml)) return [];

        var stripped = CommentRegex().Replace(xml, string.Empty);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var results = new List<BpmnProcessDefinition>();

        foreach (Match match in ProcessTagRegex().Matches(stripped))
        {
            var attrs = match.Groups[1].Value;
            string? id = null;
            string? name = null;

            foreach (Match attrMatch in AttrRegex().Matches(attrs))
            {
                var key = attrMatch.Groups[1].Value;
                var rawVal = attrMatch.Groups[2].Success ? attrMatch.Groups[2].Value : attrMatch.Groups[3].Value;
                var decoded = DecodeEntities(rawVal).Trim();

                if (key == "id" && decoded.Length > 0)
                {
                    id = decoded;
                }
                else if (key == "name" && decoded.Length > 0)
                {
                    name = decoded;
                }
            }

            if (id is not null && seen.Add(id))
            {
                results.Add(new BpmnProcessDefinition(id, name));
            }
        }

        return results;
    }

    public static Dictionary<string, IReadOnlyList<BpmnProcessIndexEntry>> IndexDirectory(string directoryPath)
    {
        if (string.IsNullOrEmpty(directoryPath) || !Directory.Exists(directoryPath))
            return new Dictionary<string, IReadOnlyList<BpmnProcessIndexEntry>>(StringComparer.Ordinal);

        var buckets = new Dictionary<string, List<BpmnProcessIndexEntry>>(StringComparer.Ordinal);
        IEnumerable<FileInfo> files;
        try
        {
            files = new DirectoryInfo(directoryPath).EnumerateFiles();
        }
        catch
        {
            return new Dictionary<string, IReadOnlyList<BpmnProcessIndexEntry>>(StringComparer.Ordinal);
        }

        foreach (var file in files)
        {
            if (file.Name.StartsWith('.')) continue;
            var ext = file.Extension.TrimStart('.').ToLowerInvariant();
            if (!BpmnSupport.BpmnExtensions.Contains(ext)) continue;
            if (file.Length > 2_000_000) continue;

            string xml;
            try
            {
                xml = File.ReadAllText(file.FullName);
            }
            catch
            {
                continue;
            }

            var fullPath = Path.GetFullPath(file.FullName);
            var canonical = WorkspaceScanner.CanonicalPath(fullPath);
            foreach (var def in ExtractProcesses(xml))
            {
                if (!buckets.TryGetValue(def.Id, out var list))
                {
                    list = [];
                    buckets[def.Id] = list;
                }
                list.Add(new BpmnProcessIndexEntry(def.Id, def.Name, fullPath, canonical));
            }
        }

        return buckets.ToDictionary(
            kvp => kvp.Key,
            kvp => (IReadOnlyList<BpmnProcessIndexEntry>)kvp.Value.OrderBy(e => e.CanonicalPath, StringComparer.Ordinal).ToList(),
            StringComparer.Ordinal);
    }

    public static BpmnProcessIndexEntry? Resolve(
        string processId,
        IReadOnlyDictionary<string, IReadOnlyList<BpmnProcessIndexEntry>>? index,
        string? preferredDirectory = null)
    {
        var trimmed = (processId ?? string.Empty).Trim();
        if (trimmed.Length == 0 || index is null || !index.TryGetValue(trimmed, out var candidates) || candidates.Count == 0)
            return null;

        if (candidates.Count == 1)
            return candidates[0];

        if (!string.IsNullOrEmpty(preferredDirectory))
        {
            var preferredCanonical = WorkspaceScanner.CanonicalPath(preferredDirectory);
            var local = candidates.FirstOrDefault(c =>
            {
                var dir = Path.GetDirectoryName(c.FilePath);
                return !string.IsNullOrEmpty(dir)
                    && string.Equals(WorkspaceScanner.CanonicalPath(dir), preferredCanonical, StringComparison.Ordinal);
            });
            if (local is not null)
                return local;
        }

        return candidates.OrderBy(c => c.CanonicalPath, StringComparer.Ordinal).First();
    }

    private static string DecodeEntities(string text)
    {
        if (!text.Contains('&', StringComparison.Ordinal)) return text;
        return text
            .Replace("&amp;", "&", StringComparison.Ordinal)
            .Replace("&lt;", "<", StringComparison.Ordinal)
            .Replace("&gt;", ">", StringComparison.Ordinal)
            .Replace("&quot;", "\"", StringComparison.Ordinal)
            .Replace("&apos;", "'", StringComparison.Ordinal)
            .Replace("&#10;", "\n", StringComparison.Ordinal)
            .Replace("&#xA;", "\n", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"<!--[\s\S]*?-->")]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"<(?:[A-Za-z_][A-Za-z0-9_.-]*:)?process\b([^>]*)/?>")]
    private static partial Regex ProcessTagRegex();

    [GeneratedRegex(@"\b([A-Za-z_][A-Za-z0-9_.:-]*)\s*=\s*(?:""([^""]*)""|'([^']*)')")]
    private static partial Regex AttrRegex();
}
