using System.Globalization;
using System.Text.RegularExpressions;

namespace Topograph.Core;

public static partial class DiagramParamsSyncEngine
{
    public const string StartMarker = "' === Topograph Parameters ===";
    public const string EndMarker = "' === End Topograph Parameters ===";
    public const string LegacyStartMarker = "' === PlantUML Studio Parameters ===";
    public const string LegacyEndMarker = "' === End PlantUML Studio Parameters ===";
    public const string OverridesStartMarker = "' === Design Code Overrides ===";
    public const string OverridesEndMarker = "' === End Design Code Overrides ===";

    public static bool IsManagedStartMarker(string trimmedLine) =>
        trimmedLine == StartMarker || trimmedLine == LegacyStartMarker;

    public static bool IsManagedEndMarker(string trimmedLine) =>
        trimmedLine == EndMarker || trimmedLine == LegacyEndMarker;

    private enum StyleContext
    {
        Root,
        Document,
        Element,
        Arrow,
        SequenceDiagram,
        Participant,
        MindmapDiagram,
        MindmapNode,
        Other
    }

    private static readonly HashSet<string> ManagedSkinparamKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "linetype", "nodesep", "ranksep", "padding",
        "shadowing", "monochrome", "handwritten",
        "backgroundcolor", "defaultfontname", "defaultfontsize",
        "defaultfontcolor", "roundcorner", "arrowcolor", "arrowthickness",
        "sequencemessagealign", "responsemessagebelowarrow", "lifelinestrategy",
        "boxpadding", "participantpadding",
        "classattributeiconsize", "packagestyle",
        "componentstyle", "actorstyle",
        "conditionstyle", "wrapwidth"
    };

    private static readonly HashSet<string> ManagedStandaloneDirectives = new(StringComparer.OrdinalIgnoreCase)
    {
        "left to right direction",
        "top to bottom direction",
        "autonumber",
        "hide footbox",
        "hide circle",
        "hide empty members",
        "hide empty description"
    };

    public static DiagramParameters Parse(string source)
    {
        var p = new DiagramParameters();
        var lines = (source ?? string.Empty)
            .Replace("\r\n", "\n")
            .Replace("\r", "\n")
            .Split('\n');

        var contextStack = new List<StyleContext>();

        foreach (var rawLine in lines)
        {
            var trimmed = rawLine.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('\'')) continue;

            var lower = trimmed.ToLowerInvariant();
            var collapsedLower = CollapsedWhitespaceLower(trimmed);

            if (collapsedLower == "<style>")
            {
                contextStack.Clear();
                contextStack.Add(StyleContext.Root);
                continue;
            }
            if (collapsedLower == "</style>")
            {
                contextStack.Clear();
                continue;
            }

            if (contextStack.Count > 0)
            {
                var current = contextStack[^1];
                if (trimmed.Contains('{') && !trimmed.Contains('}'))
                {
                    var header = collapsedLower.Replace("{", string.Empty).Trim();
                    var childContext = (current, header) switch
                    {
                        (StyleContext.Root, "document") => StyleContext.Document,
                        (StyleContext.Root, "element") => StyleContext.Element,
                        (StyleContext.Root, "arrow") => StyleContext.Arrow,
                        (StyleContext.Root, "sequencediagram") => StyleContext.SequenceDiagram,
                        (StyleContext.Root, "participant") or (StyleContext.SequenceDiagram, "participant") => StyleContext.Participant,
                        (StyleContext.Root, "mindmapdiagram") or (StyleContext.Root, "wbsdiagram") => StyleContext.MindmapDiagram,
                        (StyleContext.MindmapDiagram, "node") => StyleContext.MindmapNode,
                        _ => StyleContext.Other
                    };
                    contextStack.Add(childContext);
                    continue;
                }
                if (trimmed.Contains('}') && !trimmed.Contains('{'))
                {
                    if (contextStack.Count > 1)
                    {
                        contextStack.RemoveAt(contextStack.Count - 1);
                    }
                    continue;
                }
                ParseStyleProperty(trimmed, current, p);
                continue;
            }

            if (TryMatchIntPair(trimmed, ScalePairRegex(), out var wPair, out var hPair))
            {
                p.TargetWidth = wPair;
                p.TargetHeight = hPair;
            }
            else if (TryMatchInt(trimmed, ScaleWidthRegex(), out var w))
            {
                p.TargetWidth = w;
            }
            else if (TryMatchInt(trimmed, ScaleHeightRegex(), out var h))
            {
                p.TargetHeight = h;
            }
            else if (TryMatchDouble(trimmed, ScaleFactorRegex(), out var factor))
            {
                p.ScaleFactor = factor;
            }
            else if (collapsedLower == "left to right direction")
            {
                p.Direction = LayoutDirection.LeftToRight;
            }
            else if (collapsedLower == "top to bottom direction")
            {
                p.Direction = LayoutDirection.TopToBottom;
            }
            else if (TryMatchString(trimmed, ThemeRegex(), out var themeName))
            {
                p.Theme = themeName;
            }
            else if (TryMatchString(trimmed, OptionHandwrittenRegex(), out var hwOpt) && ParseBool(hwOpt.ToLowerInvariant()) is { } hwBool)
            {
                p.Handwritten = hwBool;
            }
            else if (collapsedLower == "autonumber")
            {
                p.Autonumber = true;
            }
            else if (collapsedLower == "hide footbox")
            {
                p.HideFootbox = true;
            }
            else if (collapsedLower == "hide circle")
            {
                p.HideCircle = true;
            }
            else if (collapsedLower == "hide empty members")
            {
                p.HideEmptyMembers = true;
            }
            else if (collapsedLower == "hide empty description")
            {
                p.HideEmptyDescription = true;
            }
            else if (lower.StartsWith("skinparam ", StringComparison.Ordinal) || lower.StartsWith("skinparam\t", StringComparison.Ordinal))
            {
                ParseSkinparamLine(trimmed, p);
            }
        }

        return p;
    }

    public static string Apply(DiagramParameters p, string source)
    {
        var normalized = (source ?? string.Empty)
            .Replace("\r\n", "\n")
            .Replace("\r", "\n");

        bool isUmlDiagram = DetectIsUmlDiagram(normalized);
        bool isWbsDiagram = DetectIsWbsDiagram(normalized);

        var lines = normalized.Split('\n').ToList();
        lines = StripManagedBlock(lines);
        lines = StripStandaloneManagedDirectives(lines);

        if (!p.HasAnyCustomValue)
        {
            return string.Join('\n', CleanupExcessBlankLines(lines));
        }

        var blockLines = RenderManagedBlock(p, isUmlDiagram, isWbsDiagram);
        if (blockLines.Count <= 2)
        {
            return string.Join('\n', CleanupExcessBlankLines(lines));
        }

        int startIdx = lines.FindIndex(l => l.TrimStart().StartsWith("@start", StringComparison.OrdinalIgnoreCase));
        if (startIdx >= 0)
        {
            lines.InsertRange(startIdx + 1, blockLines);
        }
        else
        {
            var wrapped = new List<string> { "@startuml" };
            wrapped.AddRange(blockLines);
            wrapped.AddRange(lines);
            wrapped.Add("@enduml");
            lines = wrapped;
        }

        return string.Join('\n', CleanupExcessBlankLines(lines));
    }

    /// <summary>
    /// Applies `' === Topograph Parameters ===` and `' === Design Code Overrides ===` blocks from a
    /// design-code template into a target diagram while preserving traceability comments, `title`, and body.
    /// </summary>
    public static string ApplyDesignCode(string templateSource, string targetSource)
    {
        var tplLines = (templateSource ?? string.Empty)
            .Replace("\r\n", "\n")
            .Replace("\r", "\n")
            .Split('\n');

        var extractedParams = ExtractBlock(tplLines, IsManagedStartMarker, IsManagedEndMarker);
        var extractedOverrides = ExtractBlock(
            tplLines,
            s => s == OverridesStartMarker,
            s => s == OverridesEndMarker);

        var combined = new List<string>();
        if (extractedParams is not null) combined.AddRange(extractedParams);
        if (extractedOverrides is not null) combined.AddRange(extractedOverrides);
        if (combined.Count == 0) return targetSource ?? string.Empty;

        var targetLines = (targetSource ?? string.Empty)
            .Replace("\r\n", "\n")
            .Replace("\r", "\n")
            .Split('\n')
            .ToList();

        targetLines = StripManagedBlock(targetLines);
        if (extractedOverrides is not null)
        {
            targetLines = StripBlock(
                targetLines,
                s => s == OverridesStartMarker,
                s => s == OverridesEndMarker);
        }
        targetLines = StripStandaloneManagedDirectives(targetLines);

        int startIdx = targetLines.FindIndex(l => l.TrimStart().StartsWith("@start", StringComparison.OrdinalIgnoreCase));
        if (startIdx >= 0)
        {
            targetLines.InsertRange(startIdx + 1, combined);
        }
        else
        {
            var wrapped = new List<string> { "@startuml" };
            wrapped.AddRange(combined);
            wrapped.AddRange(targetLines);
            wrapped.Add("@enduml");
            targetLines = wrapped;
        }

        return string.Join('\n', CleanupExcessBlankLines(targetLines));
    }

    private static List<string>? ExtractBlock(
        IReadOnlyList<string> lines,
        Func<string, bool> startCheck,
        Func<string, bool> endCheck)
    {
        bool capturing = false;
        var outLines = new List<string>();
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (!capturing && startCheck(trimmed))
            {
                capturing = true;
                outLines.Add(line);
                continue;
            }
            if (capturing)
            {
                outLines.Add(line);
                if (endCheck(trimmed)) return outLines;
            }
        }
        return null;
    }

    private static List<string> StripBlock(
        List<string> lines,
        Func<string, bool> startCheck,
        Func<string, bool> endCheck)
    {
        var outLines = new List<string>(lines.Count);
        bool skipping = false;
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (!skipping && startCheck(trimmed))
            {
                skipping = true;
                continue;
            }
            if (skipping)
            {
                if (endCheck(trimmed)) skipping = false;
                continue;
            }
            outLines.Add(line);
        }
        return outLines;
    }

    public static string? NormalizeHex(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var cleaned = raw.Trim();
        if (!cleaned.StartsWith('#'))
        {
            cleaned = "#" + cleaned;
        }
        var hexPart = cleaned[1..];
        if (hexPart.Length == 3 && hexPart.All(Uri.IsHexDigit))
        {
            return $"#{char.ToUpperInvariant(hexPart[0])}{char.ToUpperInvariant(hexPart[0])}{char.ToUpperInvariant(hexPart[1])}{char.ToUpperInvariant(hexPart[1])}{char.ToUpperInvariant(hexPart[2])}{char.ToUpperInvariant(hexPart[2])}";
        }
        if (hexPart.Length == 6 && hexPart.All(Uri.IsHexDigit))
        {
            return "#" + hexPart.ToUpperInvariant();
        }
        return null;
    }

    private static bool DetectIsUmlDiagram(string normalizedSource)
    {
        foreach (var rawLine in normalizedSource.Split('\n'))
        {
            var trimmed = rawLine.Trim().ToLowerInvariant();
            if (trimmed.Length == 0 || trimmed.StartsWith('\'')) continue;
            if (trimmed.StartsWith("@startmindmap", StringComparison.Ordinal)
                || trimmed.StartsWith("@startwbs", StringComparison.Ordinal)
                || trimmed.StartsWith("@startgantt", StringComparison.Ordinal)
                || trimmed.StartsWith("@startjson", StringComparison.Ordinal)
                || trimmed.StartsWith("@startyaml", StringComparison.Ordinal))
            {
                return false;
            }
            return true;
        }
        return true;
    }

    private static bool DetectIsWbsDiagram(string normalizedSource)
    {
        foreach (var rawLine in normalizedSource.Split('\n'))
        {
            var trimmed = rawLine.Trim().ToLowerInvariant();
            if (trimmed.Length == 0 || trimmed.StartsWith('\'')) continue;
            return trimmed.StartsWith("@startwbs", StringComparison.Ordinal);
        }
        return false;
    }

    private static string CollapsedWhitespaceLower(string text)
    {
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
    }

    private static void ParseStyleProperty(string line, StyleContext context, DiagramParameters p)
    {
        var parts = line.Split([' ', '\t'], 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2) return;
        var key = parts[0].ToLowerInvariant();
        var val = parts[1].Trim();

        switch (context)
        {
            case StyleContext.Document:
                if (key == "backgroundcolor" && NormalizeHex(val) is { } docBg)
                    p.CanvasBackgroundColor = docBg;
                break;

            case StyleContext.Element:
                switch (key)
                {
                    case "backgroundcolor":
                        if (NormalizeHex(val) is { } elBg) p.ElementBackgroundColor = elBg;
                        break;
                    case "linecolor":
                        if (NormalizeHex(val) is { } elBorder) p.ElementBorderColor = elBorder;
                        break;
                    case "linethickness":
                        if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out var th))
                            p.ElementBorderThickness = th;
                        break;
                    case "fontcolor":
                        if (NormalizeHex(val) is { } fc) p.FontColor = fc;
                        break;
                    case "fontname":
                        p.FontName = val.Trim('"');
                        break;
                    case "fontsize":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fs))
                            p.FontSize = fs;
                        break;
                    case "roundcorner":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rc))
                            p.RoundCorner = rc;
                        break;
                }
                break;

            case StyleContext.Arrow:
                switch (key)
                {
                    case "linecolor":
                        if (NormalizeHex(val) is { } ac) p.ArrowColor = ac;
                        break;
                    case "linethickness":
                        if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out var at))
                            p.ArrowThickness = at;
                        break;
                }
                break;

            case StyleContext.Participant:
                if (key == "padding" && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pp))
                    p.ParticipantPadding = pp;
                break;

            case StyleContext.MindmapNode:
                switch (key)
                {
                    case "padding":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mp))
                            p.MindmapNodePadding = mp;
                        break;
                    case "margin":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mm))
                            p.MindmapNodeMargin = mm;
                        break;
                }
                break;
        }
    }

    private static void ParseSkinparamLine(string line, DiagramParameters p)
    {
        var match = SkinparamRegex().Match(line);
        if (!match.Success) return;

        var key = match.Groups[1].Value.ToLowerInvariant();
        var val = match.Groups[2].Value.Trim();
        var valLower = val.ToLowerInvariant();

        switch (key)
        {
            case "linetype":
                if (valLower == "ortho") p.LineType = LineRoutingType.Orthogonal;
                else if (valLower == "polyline") p.LineType = LineRoutingType.Polyline;
                break;
            case "nodesep":
                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ns)) p.NodeSpacing = ns;
                break;
            case "ranksep":
                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rs)) p.RankSpacing = rs;
                break;
            case "padding":
                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pad)) p.Padding = pad;
                break;
            case "shadowing":
                if (ParseBool(valLower) is { } sh) p.Shadowing = sh;
                break;
            case "monochrome":
                if (ParseBool(valLower) is { } mono) p.Monochrome = mono;
                break;
            case "handwritten":
                if (ParseBool(valLower) is { } hw) p.Handwritten = hw;
                break;
            case "backgroundcolor":
                if (NormalizeHex(val) is { } bg) p.CanvasBackgroundColor = bg;
                break;
            case "defaultfontname":
                p.FontName = val.Trim('"');
                break;
            case "defaultfontsize":
                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var dfs)) p.FontSize = dfs;
                break;
            case "defaultfontcolor":
                if (NormalizeHex(val) is { } dfc) p.FontColor = dfc;
                break;
            case "roundcorner":
                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rc)) p.RoundCorner = rc;
                break;
            case "arrowcolor":
                if (NormalizeHex(val) is { } ac) p.ArrowColor = ac;
                break;
            case "arrowthickness":
                if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out var at)) p.ArrowThickness = at;
                break;
            case "sequencemessagealign":
                p.SequenceMessageAlign = valLower switch
                {
                    "left" => SequenceMessageAlignment.Left,
                    "center" => SequenceMessageAlignment.Center,
                    "right" => SequenceMessageAlignment.Right,
                    "direction" => SequenceMessageAlignment.Direction,
                    _ => p.SequenceMessageAlign
                };
                break;
            case "responsemessagebelowarrow":
                if (ParseBool(valLower) is { } rm) p.ResponseMessageBelowArrow = rm;
                break;
            case "lifelinestrategy":
                p.LifelineStrategy = valLower switch
                {
                    "nosolid" => SequenceLifelineStrategy.Nosolid,
                    "solid" => SequenceLifelineStrategy.Solid,
                    _ => p.LifelineStrategy
                };
                break;
            case "boxpadding":
                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var bp)) p.BoxPadding = bp;
                break;
            case "participantpadding":
                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pp)) p.ParticipantPadding = pp;
                break;
            case "classattributeiconsize":
                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var cis)) p.ClassAttributeIconSize = cis;
                break;
            case "packagestyle":
                p.PackageStyle = valLower switch
                {
                    "rectangle" => PackageVisualStyle.Rectangle,
                    "folder" => PackageVisualStyle.Folder,
                    "frame" => PackageVisualStyle.Frame,
                    "node" => PackageVisualStyle.Node,
                    "cloud" => PackageVisualStyle.Cloud,
                    "database" => PackageVisualStyle.Database,
                    _ => p.PackageStyle
                };
                break;
            case "componentstyle":
                p.ComponentStyle = valLower switch
                {
                    "uml2" => ComponentVisualStyle.Uml2,
                    "uml1" => ComponentVisualStyle.Uml1,
                    "rectangle" => ComponentVisualStyle.Rectangle,
                    _ => p.ComponentStyle
                };
                break;
            case "actorstyle":
                p.ActorStyle = valLower switch
                {
                    "stickman" => ActorVisualStyle.Stickman,
                    "awesome" => ActorVisualStyle.Awesome,
                    "hollow" => ActorVisualStyle.Hollow,
                    _ => p.ActorStyle
                };
                break;
            case "conditionstyle":
                p.ConditionStyle = valLower switch
                {
                    "inside" => ActivityConditionStyle.Inside,
                    "diamond" => ActivityConditionStyle.Diamond,
                    "insidediamond" => ActivityConditionStyle.InsideDiamond,
                    _ => p.ConditionStyle
                };
                break;
            case "wrapwidth":
                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ww)) p.WrapWidth = ww;
                break;
        }
    }

    private static List<string> StripManagedBlock(List<string> lines)
    {
        var result = new List<string>(lines.Count);
        bool inside = false;
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (IsManagedStartMarker(trimmed))
            {
                inside = true;
                continue;
            }
            if (IsManagedEndMarker(trimmed))
            {
                inside = false;
                continue;
            }
            if (!inside)
            {
                result.Add(line);
            }
        }
        return result;
    }

    private static List<string> StripStandaloneManagedDirectives(List<string> lines)
    {
        var result = new List<string>(lines.Count);
        bool insideStyle = false;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            var lower = trimmed.ToLowerInvariant();
            var collapsedLower = CollapsedWhitespaceLower(trimmed);

            if (collapsedLower == "<style>")
            {
                insideStyle = true;
                result.Add(line);
                continue;
            }
            if (collapsedLower == "</style>")
            {
                insideStyle = false;
                result.Add(line);
                continue;
            }
            if (insideStyle)
            {
                result.Add(line);
                continue;
            }

            if (ScalePairRegex().IsMatch(trimmed)
                || ScaleWidthRegex().IsMatch(trimmed)
                || ScaleHeightRegex().IsMatch(trimmed)
                || ScaleFactorRegex().IsMatch(trimmed)
                || ManagedStandaloneDirectives.Contains(collapsedLower)
                || ThemeRegex().IsMatch(trimmed)
                || OptionHandwrittenRegex().IsMatch(trimmed))
            {
                continue;
            }

            if (lower.StartsWith("skinparam ", StringComparison.Ordinal) || lower.StartsWith("skinparam\t", StringComparison.Ordinal))
            {
                var parts = lower.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && ManagedSkinparamKeys.Contains(parts[1]))
                {
                    continue;
                }
            }

            result.Add(line);
        }

        return result;
    }

    private static List<string> RenderManagedBlock(DiagramParameters p, bool isUmlDiagram, bool isWbsDiagram)
    {
        var outLines = new List<string> { StartMarker };

        if (!string.IsNullOrEmpty(p.Theme))
        {
            outLines.Add($"!theme {p.Theme}");
        }

        if (p.TargetWidth is int tw && p.TargetHeight is int th)
        {
            outLines.Add($"scale {tw}*{th}");
        }
        else if (p.TargetWidth is int onlyW)
        {
            outLines.Add($"scale {onlyW} width");
        }
        else if (p.TargetHeight is int onlyH)
        {
            outLines.Add($"scale {onlyH} height");
        }
        else if (p.ScaleFactor is double factor)
        {
            outLines.Add(string.Create(CultureInfo.InvariantCulture, $"scale {factor:F2}"));
        }

        if (isUmlDiagram)
        {
            switch (p.Direction)
            {
                case LayoutDirection.LeftToRight: outLines.Add("left to right direction"); break;
                case LayoutDirection.TopToBottom: outLines.Add("top to bottom direction"); break;
            }
        }

        switch (p.LineType)
        {
            case LineRoutingType.Orthogonal: outLines.Add("skinparam linetype ortho"); break;
            case LineRoutingType.Polyline: outLines.Add("skinparam linetype polyline"); break;
        }

        if (p.NodeSpacing is int ns) outLines.Add($"skinparam nodesep {ns}");
        if (p.RankSpacing is int rs) outLines.Add($"skinparam ranksep {rs}");
        if (p.Padding is int pad) outLines.Add($"skinparam padding {pad}");

        if (p.Shadowing is bool sh) outLines.Add($"skinparam shadowing {(sh ? "true" : "false")}");
        if (p.Monochrome is bool mono) outLines.Add($"skinparam monochrome {(mono ? "true" : "false")}");
        if (p.Handwritten is bool hw) outLines.Add($"!option handwritten {(hw ? "true" : "false")}");

        if (isUmlDiagram)
        {
            if (p.Autonumber) outLines.Add("autonumber");
            if (p.HideFootbox) outLines.Add("hide footbox");
            if (p.HideCircle) outLines.Add("hide circle");
            if (p.HideEmptyMembers) outLines.Add("hide empty members");
            if (p.HideEmptyDescription) outLines.Add("hide empty description");
        }

        switch (p.SequenceMessageAlign)
        {
            case SequenceMessageAlignment.Left: outLines.Add("skinparam sequenceMessageAlign left"); break;
            case SequenceMessageAlignment.Center: outLines.Add("skinparam sequenceMessageAlign center"); break;
            case SequenceMessageAlignment.Right: outLines.Add("skinparam sequenceMessageAlign right"); break;
            case SequenceMessageAlignment.Direction: outLines.Add("skinparam sequenceMessageAlign direction"); break;
        }

        if (p.ResponseMessageBelowArrow is bool rm)
        {
            outLines.Add($"skinparam responseMessageBelowArrow {(rm ? "true" : "false")}");
        }

        switch (p.LifelineStrategy)
        {
            case SequenceLifelineStrategy.Nosolid: outLines.Add("skinparam lifelineStrategy nosolid"); break;
            case SequenceLifelineStrategy.Solid: outLines.Add("skinparam lifelineStrategy solid"); break;
        }

        if (p.BoxPadding is int bp) outLines.Add($"skinparam BoxPadding {bp}");

        if (p.ClassAttributeIconSize is int cis) outLines.Add($"skinparam classAttributeIconSize {cis}");
        switch (p.PackageStyle)
        {
            case PackageVisualStyle.Rectangle: outLines.Add("skinparam packageStyle rectangle"); break;
            case PackageVisualStyle.Folder: outLines.Add("skinparam packageStyle folder"); break;
            case PackageVisualStyle.Frame: outLines.Add("skinparam packageStyle frame"); break;
            case PackageVisualStyle.Node: outLines.Add("skinparam packageStyle node"); break;
            case PackageVisualStyle.Cloud: outLines.Add("skinparam packageStyle cloud"); break;
            case PackageVisualStyle.Database: outLines.Add("skinparam packageStyle database"); break;
        }

        switch (p.ComponentStyle)
        {
            case ComponentVisualStyle.Uml2: outLines.Add("skinparam componentStyle uml2"); break;
            case ComponentVisualStyle.Uml1: outLines.Add("skinparam componentStyle uml1"); break;
            case ComponentVisualStyle.Rectangle: outLines.Add("skinparam componentStyle rectangle"); break;
        }

        switch (p.ActorStyle)
        {
            case ActorVisualStyle.Stickman: outLines.Add("skinparam actorStyle stickman"); break;
            case ActorVisualStyle.Awesome: outLines.Add("skinparam actorStyle awesome"); break;
            case ActorVisualStyle.Hollow: outLines.Add("skinparam actorStyle hollow"); break;
        }

        switch (p.ConditionStyle)
        {
            case ActivityConditionStyle.Inside: outLines.Add("skinparam ConditionStyle inside"); break;
            case ActivityConditionStyle.Diamond: outLines.Add("skinparam ConditionStyle diamond"); break;
            case ActivityConditionStyle.InsideDiamond: outLines.Add("skinparam ConditionStyle InsideDiamond"); break;
        }

        if (p.WrapWidth is int ww) outLines.Add($"skinparam wrapWidth {ww}");

        var documentStyle = new List<string>();
        if (NormalizeHex(p.CanvasBackgroundColor) is { } bg)
        {
            documentStyle.Add($"    BackgroundColor {bg}");
        }

        var elementStyle = new List<string>();
        if (NormalizeHex(p.ElementBackgroundColor) is { } elBg) elementStyle.Add($"    BackgroundColor {elBg}");
        if (NormalizeHex(p.ElementBorderColor) is { } elBorder) elementStyle.Add($"    LineColor {elBorder}");
        if (p.ElementBorderThickness is double bThick)
            elementStyle.Add(string.Create(CultureInfo.InvariantCulture, $"    LineThickness {bThick:F1}"));
        if (NormalizeHex(p.FontColor) is { } fColor) elementStyle.Add($"    FontColor {fColor}");
        if (!string.IsNullOrEmpty(p.FontName)) elementStyle.Add($"    FontName {p.FontName}");
        if (p.FontSize is int fSize) elementStyle.Add($"    FontSize {fSize}");
        if (p.RoundCorner is int rc) elementStyle.Add($"    RoundCorner {rc}");

        var arrowStyle = new List<string>();
        if (NormalizeHex(p.ArrowColor) is { } aColor) arrowStyle.Add($"    LineColor {aColor}");
        if (p.ArrowThickness is double aThick)
            arrowStyle.Add(string.Create(CultureInfo.InvariantCulture, $"    LineThickness {aThick:F1}"));

        var participantStyle = new List<string>();
        if (p.ParticipantPadding is int partPad) participantStyle.Add($"    Padding {partPad}");

        var mindmapNodeStyle = new List<string>();
        if (p.MindmapNodePadding is int mmPad) mindmapNodeStyle.Add($"      Padding {mmPad}");
        if (p.MindmapNodeMargin is int mmMargin) mindmapNodeStyle.Add($"      Margin {mmMargin}");

        if (documentStyle.Count > 0 || elementStyle.Count > 0 || arrowStyle.Count > 0 || participantStyle.Count > 0 || mindmapNodeStyle.Count > 0)
        {
            outLines.Add("<style>");
            if (documentStyle.Count > 0)
            {
                outLines.Add("  document {");
                outLines.AddRange(documentStyle);
                outLines.Add("  }");
            }
            if (elementStyle.Count > 0)
            {
                outLines.Add("  element {");
                outLines.AddRange(elementStyle);
                outLines.Add("  }");
            }
            if (arrowStyle.Count > 0)
            {
                outLines.Add("  arrow {");
                outLines.AddRange(arrowStyle);
                outLines.Add("  }");
            }
            if (participantStyle.Count > 0)
            {
                outLines.Add("  participant {");
                outLines.AddRange(participantStyle);
                outLines.Add("  }");
            }
            if (mindmapNodeStyle.Count > 0)
            {
                outLines.Add(isWbsDiagram ? "  wbsDiagram {" : "  mindmapDiagram {");
                outLines.Add("    node {");
                outLines.AddRange(mindmapNodeStyle);
                outLines.Add("    }");
                outLines.Add("  }");
            }
            outLines.Add("</style>");
        }

        outLines.Add(EndMarker);
        return outLines;
    }

    private static List<string> CleanupExcessBlankLines(List<string> lines)
    {
        var result = new List<string>(lines.Count);
        bool prevBlank = false;
        foreach (var line in lines)
        {
            bool isBlank = string.IsNullOrWhiteSpace(line);
            if (isBlank && prevBlank) continue;
            result.Add(line);
            prevBlank = isBlank;
        }
        return result;
    }

    private static bool? ParseBool(string s) => s switch
    {
        "true" or "yes" => true,
        "false" or "no" => false,
        _ => null
    };

    private static bool TryMatchIntPair(string line, Regex regex, out int first, out int second)
    {
        first = 0;
        second = 0;
        var m = regex.Match(line);
        if (!m.Success) return false;
        return int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out first)
            && int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out second);
    }

    private static bool TryMatchInt(string line, Regex regex, out int value)
    {
        value = 0;
        var m = regex.Match(line);
        return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryMatchDouble(string line, Regex regex, out double value)
    {
        value = 0;
        var m = regex.Match(line);
        return m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryMatchString(string line, Regex regex, out string value)
    {
        value = string.Empty;
        var m = regex.Match(line);
        if (!m.Success) return false;
        value = m.Groups[1].Value;
        return true;
    }

    [GeneratedRegex(@"^scale\s+(\d+)\*(\d+)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ScalePairRegex();

    [GeneratedRegex(@"^scale\s+(\d+)\s+width\b", RegexOptions.IgnoreCase)]
    private static partial Regex ScaleWidthRegex();

    [GeneratedRegex(@"^scale\s+(\d+)\s+height\b", RegexOptions.IgnoreCase)]
    private static partial Regex ScaleHeightRegex();

    [GeneratedRegex(@"^scale\s+(\d+(?:\.\d+)?)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex ScaleFactorRegex();

    [GeneratedRegex(@"^!theme\s+([A-Za-z0-9_-]+)", RegexOptions.IgnoreCase)]
    private static partial Regex ThemeRegex();

    [GeneratedRegex(@"^!option\s+handwritten\s+(true|false|yes|no)\b", RegexOptions.IgnoreCase)]
    private static partial Regex OptionHandwrittenRegex();

    [GeneratedRegex(@"^skinparam\s+([A-Za-z0-9_]+)\s+(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex SkinparamRegex();
}
