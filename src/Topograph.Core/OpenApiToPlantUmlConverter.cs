using System.Text;

namespace Topograph.Core;

public static class OpenApiToPlantUmlConverter
{
    private static readonly HashSet<string> HttpMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "get", "post", "put", "patch", "delete", "head", "options"
    };

    public static string Convert(
        string specSource,
        string? designCodeTemplateSource = null,
        bool includeSmetana = true)
    {
        var trimmed = (specSource ?? string.Empty).Trim();
        if (trimmed.Length == 0)
            throw new InvalidOperationException("OpenAPI document is empty.");

        if (StructuredDataDiffEngine.ParseStructuredValue(trimmed) is not Dictionary<string, object?> root)
            throw new InvalidOperationException("Could not parse OpenAPI JSON or YAML document.");

        var info = root.TryGetValue("info", out var infoObj) ? infoObj as Dictionary<string, object?> : null;
        var title = GetString(info, "title")?.Trim();
        if (string.IsNullOrEmpty(title)) title = "OpenAPI Overview";
        var version = GetString(info, "version")?.Trim() ?? string.Empty;

        var paths = root.TryGetValue("paths", out var pathsObj) ? pathsObj as Dictionary<string, object?> : null;
        var endpointsByTag = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        if (paths is not null)
        {
            foreach (var pathKey in paths.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                if (paths[pathKey] is not Dictionary<string, object?> pathItem) continue;
                foreach (var methodKey in pathItem.Keys.OrderBy(k => k, StringComparer.Ordinal))
                {
                    if (!HttpMethods.Contains(methodKey)) continue;
                    if (pathItem[methodKey] is not Dictionary<string, object?> op) continue;

                    string tag = "General";
                    if (op.TryGetValue("tags", out var tagsObj) && tagsObj is List<object?> tagsList && tagsList.Count > 0 && tagsList[0] is string firstTag && !string.IsNullOrWhiteSpace(firstTag))
                    {
                        tag = firstTag.Trim();
                    }

                    var summary = GetString(op, "summary") ?? GetString(op, "operationId") ?? string.Empty;
                    var methodUpper = methodKey.ToUpperInvariant();
                    var entry = string.IsNullOrWhiteSpace(summary)
                        ? $"  {methodUpper} {pathKey}"
                        : $"  {methodUpper} {pathKey} : {summary}";

                    if (!endpointsByTag.TryGetValue(tag, out var list))
                    {
                        list = [];
                        endpointsByTag[tag] = list;
                    }
                    list.Add(entry);
                }
            }
        }

        Dictionary<string, object?>? schemas = null;
        if (root.TryGetValue("components", out var compsObj)
            && compsObj is Dictionary<string, object?> comps
            && comps.TryGetValue("schemas", out var schemasObj)
            && schemasObj is Dictionary<string, object?> sDict)
        {
            schemas = sDict;
        }
        else if (root.TryGetValue("definitions", out var defsObj) && defsObj is Dictionary<string, object?> dDict)
        {
            schemas = dDict;
        }

        var lines = new List<string> { "@startuml" };
        if (includeSmetana)
        {
            lines.Add(DiagramParamsSyncEngine.OverridesStartMarker);
            lines.Add("!pragma layout smetana");
            lines.Add(DiagramParamsSyncEngine.OverridesEndMarker);
        }
        lines.Add($"title {title}{(version.Length == 0 ? string.Empty : $" (v{version})")}");
        lines.Add(string.Empty);

        if (endpointsByTag.Count > 0)
        {
            lines.Add("package \"Endpoints\" {");
            foreach (var tag in endpointsByTag.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
            {
                var alias = SanitizeAlias($"ep_{tag}");
                lines.Add($"  class \"{EscapeQuoted(tag)}\" as {alias} {{");
                foreach (var ep in endpointsByTag[tag])
                    lines.Add($"  {ep}");
                lines.Add("  }");
            }
            lines.Add("}");
            lines.Add(string.Empty);
        }

        if (schemas is not null && schemas.Count > 0)
        {
            lines.Add("package \"Schemas\" {");
            foreach (var schemaName in schemas.Keys.OrderBy(k => k, StringComparer.Ordinal).Take(40))
            {
                var alias = SanitizeAlias($"sc_{schemaName}");
                var schemaDict = schemas[schemaName] as Dictionary<string, object?>;
                var props = schemaDict is not null && schemaDict.TryGetValue("properties", out var propsObj)
                    ? propsObj as Dictionary<string, object?>
                    : null;

                var required = new HashSet<string>(StringComparer.Ordinal);
                if (schemaDict is not null && schemaDict.TryGetValue("required", out var reqObj))
                {
                    if (reqObj is List<object?> reqList)
                    {
                        foreach (var item in reqList)
                            if (item is string rs && !string.IsNullOrEmpty(rs)) required.Add(rs);
                    }
                    else if (reqObj is string rawReq)
                    {
                        var rt = rawReq.Trim();
                        if (rt.StartsWith('[') && rt.EndsWith(']'))
                        {
                            foreach (var item in rt[1..^1].Split(','))
                            {
                                var cleaned = item.Trim(' ', '"', '\'');
                                if (cleaned.Length > 0) required.Add(cleaned);
                            }
                        }
                    }
                }

                lines.Add($"  class \"{EscapeQuoted(schemaName)}\" as {alias} {{");
                if (props is not null)
                {
                    foreach (var propName in props.Keys.OrderBy(k => k, StringComparer.Ordinal).Take(20))
                    {
                        var propDict = props[propName] as Dictionary<string, object?>;
                        var refStr = GetString(propDict, "$ref");
                        var refName = !string.IsNullOrEmpty(refStr)
                            ? refStr.Split('/')[^1]
                            : null;
                        var typeStr = GetString(propDict, "type") ?? refName ?? "object";
                        var star = required.Contains(propName) ? "* " : string.Empty;
                        lines.Add($"    {star}{propName} : {typeStr}");
                    }
                }
                lines.Add("  }");
            }
            lines.Add("}");
        }

        lines.Add("@enduml");
        var output = string.Join('\n', lines) + "\n";
        if (!string.IsNullOrEmpty(designCodeTemplateSource))
        {
            output = DiagramParamsSyncEngine.ApplyDesignCode(designCodeTemplateSource, output);
        }
        return output;
    }

    private static string? GetString(Dictionary<string, object?>? dict, string key) =>
        dict is not null && dict.TryGetValue(key, out var val) && val is string s ? s : null;

    private static string SanitizeAlias(string raw)
    {
        var sb = new StringBuilder(raw.Length);
        foreach (var ch in raw)
            sb.Append(char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_');
        return sb.ToString();
    }

    private static string EscapeQuoted(string raw) => raw.Replace("\"", "'", StringComparison.Ordinal);
}
