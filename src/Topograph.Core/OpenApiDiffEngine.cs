using System.Text.Json;

namespace Topograph.Core;

public static class OpenApiDiffEngine
{
    private static readonly string[] HttpMethods = ["get", "post", "put", "patch", "delete", "head", "options"];

    public static DiagramDiffReport Diff(string baseSource, string targetSource)
    {
        var baseDict = ParseSpecObject(baseSource);
        var targetDict = ParseSpecObject(targetSource);

        if (baseDict is null || targetDict is null)
        {
            var errWarnings = new List<string>();
            if (baseDict is null) errWarnings.Add("Could not parse Base OpenAPI document.");
            if (targetDict is null) errWarnings.Add("Could not parse Target OpenAPI document.");
            return new DiagramDiffReport(
                FormatWire: "swagger",
                StrategyWire: CompareStrategy.OpenApiDiff.WireValue(),
                AlignOffsetX: 0,
                AlignOffsetY: 0,
                Counts: new DiagramDiffCounts(0, 0, 0, 0, 0),
                Items: [],
                UnchangedBaseIds: [],
                UnchangedTargetIds: [],
                MatchedIdPairs: new Dictionary<string, string>(),
                Warnings: errWarnings);
        }

        var items = new List<DiagramDiffItem>();
        int added = 0, removed = 0, modified = 0, unchanged = 0, breakingCount = 0;

        // 1. Compare Paths & Operations
        var basePaths = AsDict(baseDict, "paths");
        var targetPaths = AsDict(targetDict, "paths");
        var allPaths = new SortedSet<string>(basePaths.Keys, StringComparer.Ordinal);
        allPaths.UnionWith(targetPaths.Keys);

        foreach (var path in allPaths)
        {
            var bPathObj = GetDict(basePaths, path);
            var tPathObj = GetDict(targetPaths, path);

            var allMethods = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var m in HttpMethods)
            {
                if (GetDict(bPathObj, m) is not null || GetDict(tPathObj, m) is not null)
                    allMethods.Add(m);
            }

            foreach (var method in allMethods)
            {
                var opLabel = $"{method.ToUpperInvariant()} {path}";
                var bOp = GetDict(bPathObj, method);
                var tOp = GetDict(tPathObj, method);

                if (tOp is not null && bOp is null)
                {
                    added++;
                    items.Add(new DiagramDiffItem(
                        Id: $"ep:add:{method}:{path}",
                        KindWire: "added",
                        ElementType: "NON-BREAKING \u2022 Endpoint",
                        Label: opLabel,
                        Summary: "New endpoint added",
                        TargetLine: ApproxSpecLine(path, targetSource)));
                    continue;
                }
                if (bOp is not null && tOp is null)
                {
                    removed++;
                    breakingCount++;
                    items.Add(new DiagramDiffItem(
                        Id: $"ep:rm:{method}:{path}",
                        KindWire: "removed",
                        ElementType: "BREAKING \u2022 Endpoint",
                        Label: opLabel,
                        Summary: "Endpoint removed",
                        BaseLine: ApproxSpecLine(path, baseSource)));
                    continue;
                }
                if (bOp is null || tOp is null) continue;

                bool opChanged = false;

                // Parameters
                var bParams = ExtractParamsMap(bOp);
                var tParams = ExtractParamsMap(tOp);
                var allPKeys = new SortedSet<string>(bParams.Keys, StringComparer.Ordinal);
                allPKeys.UnionWith(tParams.Keys);

                foreach (var pKey in allPKeys)
                {
                    bParams.TryGetValue(pKey, out var bp);
                    tParams.TryGetValue(pKey, out var tp);
                    if (tp is not null && bp is null)
                    {
                        opChanged = true;
                        added++;
                        bool isReq = GetBool(tp, "required");
                        if (isReq) breakingCount++;
                        items.Add(new DiagramDiffItem(
                            Id: $"param:add:{method}:{path}:{pKey}",
                            KindWire: "added",
                            ElementType: $"{(isReq ? "BREAKING" : "NON-BREAKING")} \u2022 Parameter",
                            Label: $"{opLabel} \u2192 {pKey}",
                            Summary: isReq ? "New required parameter" : "Optional parameter added",
                            TargetLine: ApproxSpecLine(path, targetSource)));
                    }
                    else if (bp is not null && tp is null)
                    {
                        opChanged = true;
                        removed++;
                        breakingCount++;
                        items.Add(new DiagramDiffItem(
                            Id: $"param:rm:{method}:{path}:{pKey}",
                            KindWire: "removed",
                            ElementType: "BREAKING \u2022 Parameter",
                            Label: $"{opLabel} \u2192 {pKey}",
                            Summary: "Parameter removed",
                            BaseLine: ApproxSpecLine(path, baseSource)));
                    }
                    else if (bp is not null && tp is not null)
                    {
                        bool bReq = GetBool(bp, "required");
                        bool tReq = GetBool(tp, "required");
                        var bType = ParamTypeString(bp);
                        var tType = ParamTypeString(tp);
                        var pDiffs = new List<DiagramPropertyDiff>();
                        bool isBreaking = false;
                        if (bReq != tReq)
                        {
                            pDiffs.Add(new DiagramPropertyDiff("required", bReq ? "true" : "false", tReq ? "true" : "false"));
                            if (!bReq && tReq) isBreaking = true;
                        }
                        if (bType != tType)
                        {
                            pDiffs.Add(new DiagramPropertyDiff("type", bType, tType));
                            isBreaking = true;
                        }
                        if (pDiffs.Count > 0)
                        {
                            opChanged = true;
                            modified++;
                            if (isBreaking) breakingCount++;
                            items.Add(new DiagramDiffItem(
                                Id: $"param:mod:{method}:{path}:{pKey}",
                                KindWire: "modified",
                                ElementType: $"{(isBreaking ? "BREAKING" : "NON-BREAKING")} \u2022 Parameter",
                                Label: $"{opLabel} \u2192 {pKey}",
                                Summary: string.Join(", ", pDiffs.Select(d => d.Field)) + " changed",
                                PropertyDiffs: pDiffs,
                                BaseLine: ApproxSpecLine(path, baseSource),
                                TargetLine: ApproxSpecLine(path, targetSource)));
                        }
                    }
                }

                // Response status codes
                var bResps = AsDict(bOp, "responses");
                var tResps = AsDict(tOp, "responses");
                var allCodes = new SortedSet<string>(bResps.Keys, StringComparer.Ordinal);
                allCodes.UnionWith(tResps.Keys);
                foreach (var code in allCodes)
                {
                    bool hasB = bResps.ContainsKey(code);
                    bool hasT = tResps.ContainsKey(code);
                    if (hasT && !hasB)
                    {
                        opChanged = true;
                        added++;
                        items.Add(new DiagramDiffItem(
                            Id: $"resp:add:{method}:{path}:{code}",
                            KindWire: "added",
                            ElementType: "NON-BREAKING \u2022 Response",
                            Label: $"{opLabel} [{code}]",
                            Summary: "Response status added",
                            TargetLine: ApproxSpecLine(path, targetSource)));
                    }
                    else if (hasB && !hasT)
                    {
                        opChanged = true;
                        removed++;
                        bool is2xx = code.StartsWith('2');
                        if (is2xx) breakingCount++;
                        items.Add(new DiagramDiffItem(
                            Id: $"resp:rm:{method}:{path}:{code}",
                            KindWire: "removed",
                            ElementType: $"{(is2xx ? "BREAKING" : "NON-BREAKING")} \u2022 Response",
                            Label: $"{opLabel} [{code}]",
                            Summary: "Response status removed",
                            BaseLine: ApproxSpecLine(path, baseSource)));
                    }
                }

                if (!opChanged) unchanged++;
            }
        }

        // 2. Compare Component Schemas / Swagger 2.0 Definitions
        var baseSchemas = ExtractSchemas(baseDict);
        var targetSchemas = ExtractSchemas(targetDict);
        var allSchemas = new SortedSet<string>(baseSchemas.Keys, StringComparer.Ordinal);
        allSchemas.UnionWith(targetSchemas.Keys);

        foreach (var sName in allSchemas)
        {
            baseSchemas.TryGetValue(sName, out var bs);
            targetSchemas.TryGetValue(sName, out var ts);
            if (ts is not null && bs is null)
            {
                added++;
                items.Add(new DiagramDiffItem(
                    Id: $"schema:add:{sName}",
                    KindWire: "added",
                    ElementType: "NON-BREAKING \u2022 Schema",
                    Label: sName,
                    Summary: "New schema added",
                    TargetLine: ApproxSpecLine(sName, targetSource)));
            }
            else if (bs is not null && ts is null)
            {
                removed++;
                breakingCount++;
                items.Add(new DiagramDiffItem(
                    Id: $"schema:rm:{sName}",
                    KindWire: "removed",
                    ElementType: "BREAKING \u2022 Schema",
                    Label: sName,
                    Summary: "Schema removed",
                    BaseLine: ApproxSpecLine(sName, baseSource)));
            }
            else if (bs is not null && ts is not null)
            {
                bool schemaChanged = false;
                var bReqSet = GetStringSet(bs, "required");
                var tReqSet = GetStringSet(ts, "required");
                var bProps = AsDict(bs, "properties");
                var tProps = AsDict(ts, "properties");
                var allProps = new SortedSet<string>(bProps.Keys, StringComparer.Ordinal);
                allProps.UnionWith(tProps.Keys);

                foreach (var propName in allProps)
                {
                    var bp = GetDict(bProps, propName);
                    var tp = GetDict(tProps, propName);
                    if (tp is not null && bp is null)
                    {
                        schemaChanged = true;
                        added++;
                        bool isReq = tReqSet.Contains(propName);
                        if (isReq) breakingCount++;
                        items.Add(new DiagramDiffItem(
                            Id: $"sprop:add:{sName}.{propName}",
                            KindWire: "added",
                            ElementType: $"{(isReq ? "BREAKING" : "NON-BREAKING")} \u2022 Schema Property",
                            Label: $"{sName}.{propName}",
                            Summary: isReq ? "New required property" : "Optional property added",
                            TargetLine: ApproxSpecLine(sName, targetSource)));
                    }
                    else if (bp is not null && tp is null)
                    {
                        schemaChanged = true;
                        removed++;
                        breakingCount++;
                        items.Add(new DiagramDiffItem(
                            Id: $"sprop:rm:{sName}.{propName}",
                            KindWire: "removed",
                            ElementType: "BREAKING \u2022 Schema Property",
                            Label: $"{sName}.{propName}",
                            Summary: "Property removed",
                            BaseLine: ApproxSpecLine(sName, baseSource)));
                    }
                    else if (bp is not null && tp is not null)
                    {
                        var bType = SchemaTypeString(bp);
                        var tType = SchemaTypeString(tp);
                        bool bReq = bReqSet.Contains(propName);
                        bool tReq = tReqSet.Contains(propName);
                        var pDiffs = new List<DiagramPropertyDiff>();
                        bool isBreaking = false;
                        if (bType != tType)
                        {
                            pDiffs.Add(new DiagramPropertyDiff("type", bType, tType));
                            isBreaking = true;
                        }
                        if (bReq != tReq)
                        {
                            pDiffs.Add(new DiagramPropertyDiff("required", bReq ? "true" : "false", tReq ? "true" : "false"));
                            if (!bReq && tReq) isBreaking = true;
                        }
                        if (pDiffs.Count > 0)
                        {
                            schemaChanged = true;
                            modified++;
                            if (isBreaking) breakingCount++;
                            items.Add(new DiagramDiffItem(
                                Id: $"sprop:mod:{sName}.{propName}",
                                KindWire: "modified",
                                ElementType: $"{(isBreaking ? "BREAKING" : "NON-BREAKING")} \u2022 Schema Property",
                                Label: $"{sName}.{propName}",
                                Summary: string.Join(", ", pDiffs.Select(d => d.Field)) + " changed",
                                PropertyDiffs: pDiffs,
                                BaseLine: ApproxSpecLine(sName, baseSource),
                                TargetLine: ApproxSpecLine(sName, targetSource)));
                        }
                    }
                }
                if (!schemaChanged) unchanged++;
            }
        }

        items.Sort((lhs, rhs) =>
        {
            bool lBreak = lhs.ElementType.StartsWith("BREAKING", StringComparison.Ordinal);
            bool rBreak = rhs.ElementType.StartsWith("BREAKING", StringComparison.Ordinal);
            if (lBreak != rBreak) return lBreak ? -1 : 1;
            return string.Compare(lhs.Label, rhs.Label, StringComparison.Ordinal);
        });

        var warnings = breakingCount > 0
            ? new List<string> { $"{breakingCount} BREAKING change{(breakingCount == 1 ? "" : "s")} detected." }
            : [];

        return new DiagramDiffReport(
            FormatWire: "swagger",
            StrategyWire: CompareStrategy.OpenApiDiff.WireValue(),
            AlignOffsetX: 0,
            AlignOffsetY: 0,
            Counts: new DiagramDiffCounts(added, removed, modified, 0, unchanged),
            Items: items,
            UnchangedBaseIds: [],
            UnchangedTargetIds: [],
            MatchedIdPairs: new Dictionary<string, string>(),
            Warnings: warnings);
    }

    private static Dictionary<string, object?>? ParseSpecObject(string source)
    {
        var trimmed = (source ?? string.Empty).Trim();
        if (trimmed.Length == 0) return null;
        if (trimmed.StartsWith('{'))
        {
            var cleaned = JsonDataValidator.StripJsonCommentsAndTrailingCommas(trimmed);
            try
            {
                using var doc = JsonDocument.Parse(cleaned, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                if (StructuredDataDiffEngine.NormalizeJsonElement(doc.RootElement) is Dictionary<string, object?> d)
                    return d;
            }
            catch { }
        }
        return SimpleYamlParser.Parse(trimmed) as Dictionary<string, object?>;
    }

    private static Dictionary<string, object?> AsDict(Dictionary<string, object?> parent, string key) =>
        parent.TryGetValue(key, out var val) && val is Dictionary<string, object?> d ? d : [];

    private static Dictionary<string, object?>? GetDict(Dictionary<string, object?>? parent, string key) =>
        parent is not null && parent.TryGetValue(key, out var val) && val is Dictionary<string, object?> d ? d : null;

    private static bool GetBool(Dictionary<string, object?> dict, string key) =>
        dict.TryGetValue(key, out var val) && val is true;

    private static HashSet<string> GetStringSet(Dictionary<string, object?> dict, string key)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (dict.TryGetValue(key, out var val) && val is List<object?> list)
        {
            foreach (var item in list)
                if (item is string s) set.Add(s);
        }
        return set;
    }

    private static Dictionary<string, Dictionary<string, object?>> ExtractSchemas(Dictionary<string, object?> spec)
    {
        Dictionary<string, object?>? raw = null;
        if (GetDict(spec, "components") is { } components && GetDict(components, "schemas") is { } schemas)
            raw = schemas;
        else if (GetDict(spec, "definitions") is { } defs)
            raw = defs;

        var result = new Dictionary<string, Dictionary<string, object?>>(StringComparer.Ordinal);
        if (raw is not null)
        {
            foreach (var kv in raw)
                if (kv.Value is Dictionary<string, object?> d) result[kv.Key] = d;
        }
        return result;
    }

    private static Dictionary<string, Dictionary<string, object?>> ExtractParamsMap(Dictionary<string, object?> op)
    {
        var map = new Dictionary<string, Dictionary<string, object?>>(StringComparer.Ordinal);
        if (!op.TryGetValue("parameters", out var raw) || raw is not List<object?> list) return map;
        foreach (var item in list)
        {
            if (item is Dictionary<string, object?> p && p.TryGetValue("name", out var nObj) && nObj is string name)
            {
                var loc = p.TryGetValue("in", out var lObj) && lObj is string l ? l : "param";
                map[$"{loc}:{name}"] = p;
            }
        }
        return map;
    }

    private static string ParamTypeString(Dictionary<string, object?> param) =>
        GetDict(param, "schema") is { } schema ? SchemaTypeString(schema) : SchemaTypeString(param);

    private static string SchemaTypeString(Dictionary<string, object?> schema)
    {
        if (schema.TryGetValue("$ref", out var refObj) && refObj is string refStr)
        {
            var last = refStr.Split('/').LastOrDefault();
            return string.IsNullOrEmpty(last) ? refStr : last;
        }
        var typeStr = schema.TryGetValue("type", out var tObj) && tObj is string t ? t : "object";
        if (schema.TryGetValue("format", out var fObj) && fObj is string fmt)
            return $"{typeStr}({fmt})";
        if (typeStr == "array" && GetDict(schema, "items") is { } items)
            return $"array<{SchemaTypeString(items)}>";
        return typeStr;
    }

    private static int? ApproxSpecLine(string token, string text)
    {
        var line = StructuredDataDiffEngine.ApproxLine(token, text);
        if (line is not null) return line;
        var lines = (text ?? string.Empty).Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Contains(token, StringComparison.Ordinal)) return i + 1;
        }
        return null;
    }
}
