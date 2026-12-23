using System.Text.Json.Serialization;

namespace Topograph.Core;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CompareLens
{
    [JsonPropertyName("diff")] Diff,
    [JsonPropertyName("onion")] Onion,
    [JsonPropertyName("swipe")] Swipe,
    [JsonPropertyName("split")] Split
}

public enum CompareStrategy
{
    BpmnSemanticOverlay,
    PlantUmlUnifiedGraph,
    PlantUmlSvgOverlay,
    SqlSchemaDiff,
    OpenApiDiff,
    JsonDataDiff,
    MermaidStructuralDiff
}

public static class CompareStrategyExtensions
{
    public static string WireValue(this CompareStrategy strategy) => strategy switch
    {
        CompareStrategy.BpmnSemanticOverlay => "bpmnSemanticOverlay",
        CompareStrategy.PlantUmlUnifiedGraph => "plantUmlUnifiedGraph",
        CompareStrategy.PlantUmlSvgOverlay => "plantUmlSvgOverlay",
        CompareStrategy.SqlSchemaDiff => "sqlSchemaDiff",
        CompareStrategy.OpenApiDiff => "openApiDiff",
        CompareStrategy.JsonDataDiff => "jsonDataDiff",
        CompareStrategy.MermaidStructuralDiff => "mermaidStructuralDiff",
        _ => "plantUmlSvgOverlay"
    };

    public static string DisplayName(this CompareStrategy strategy) => strategy switch
    {
        CompareStrategy.BpmnSemanticOverlay => "BPMN Coordinate Overlay",
        CompareStrategy.PlantUmlUnifiedGraph => "Unified Diff Graph",
        CompareStrategy.PlantUmlSvgOverlay => "Aligned SVG Overlay",
        CompareStrategy.SqlSchemaDiff => "SQL / DBML Schema Diff",
        CompareStrategy.OpenApiDiff => "OpenAPI Contract Diff",
        CompareStrategy.JsonDataDiff => "Structured Data Diff",
        CompareStrategy.MermaidStructuralDiff => "Mermaid Structural Diff",
        _ => "Aligned SVG Overlay"
    };

    public static string WireValue(this CompareLens lens) => lens switch
    {
        CompareLens.Diff => "diff",
        CompareLens.Onion => "onion",
        CompareLens.Swipe => "swipe",
        CompareLens.Split => "split",
        _ => "diff"
    };
}

public enum CompareSourceKind
{
    ActiveDocument,
    File,
    SavedOnDisk,
    PastedSnapshot,
    CapturedSnapshot,
    GitRevision
}

public sealed record CompareSideDescriptor(
    CompareSourceKind Kind,
    string Label,
    string? FilePath = null,
    string? CanonicalPath = null);

public enum DiagramDiffKind
{
    Added,
    Removed,
    Modified,
    Moved
}

public static class DiagramDiffKindExtensions
{
    public static string WireValue(this DiagramDiffKind kind) => kind switch
    {
        DiagramDiffKind.Added => "added",
        DiagramDiffKind.Removed => "removed",
        DiagramDiffKind.Modified => "modified",
        DiagramDiffKind.Moved => "moved",
        _ => "modified"
    };

    public static string BadgeSymbol(this DiagramDiffKind kind) => kind switch
    {
        DiagramDiffKind.Added => "+",
        DiagramDiffKind.Removed => "\u2212",
        DiagramDiffKind.Modified => "~",
        DiagramDiffKind.Moved => "\u2194",
        _ => "?"
    };

    public static string DisplayTitle(this DiagramDiffKind kind) => kind switch
    {
        DiagramDiffKind.Added => "Added",
        DiagramDiffKind.Removed => "Removed",
        DiagramDiffKind.Modified => "Modified",
        DiagramDiffKind.Moved => "Moved",
        _ => "Changed"
    };
}

public sealed record DiagramPropertyDiff(
    [property: JsonPropertyName("field")] string Field,
    [property: JsonPropertyName("beforeValue")] string? BeforeValue,
    [property: JsonPropertyName("afterValue")] string? AfterValue);

public sealed record DiagramPoint(
    [property: JsonPropertyName("x")] double X,
    [property: JsonPropertyName("y")] double Y);

public sealed record DiagramRect(
    [property: JsonPropertyName("x")] double X,
    [property: JsonPropertyName("y")] double Y,
    [property: JsonPropertyName("width")] double Width,
    [property: JsonPropertyName("height")] double Height)
{
    [JsonIgnore]
    public DiagramPoint Center => new(X + Width / 2.0, Y + Height / 2.0);
}

public sealed record DiagramDiffItem(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("kind")] string KindWire,
    [property: JsonPropertyName("elementType")] string ElementType,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("summary")] string Summary,
    [property: JsonPropertyName("baseElementId")] string? BaseElementId = null,
    [property: JsonPropertyName("targetElementId")] string? TargetElementId = null,
    [property: JsonPropertyName("propertyDiffs")] IReadOnlyList<DiagramPropertyDiff>? PropertyDiffs = null,
    [property: JsonPropertyName("baseLine")] int? BaseLine = null,
    [property: JsonPropertyName("targetLine")] int? TargetLine = null,
    [property: JsonPropertyName("baseBounds")] DiagramRect? BaseBounds = null,
    [property: JsonPropertyName("targetBounds")] DiagramRect? TargetBounds = null,
    [property: JsonPropertyName("hasLayoutShift")] bool HasLayoutShift = false,
    [property: JsonPropertyName("shiftDx")] double ShiftDx = 0,
    [property: JsonPropertyName("shiftDy")] double ShiftDy = 0)
{
    [JsonIgnore]
    public DiagramDiffKind Kind => KindWire switch
    {
        "added" => DiagramDiffKind.Added,
        "removed" => DiagramDiffKind.Removed,
        "modified" => DiagramDiffKind.Modified,
        "moved" => DiagramDiffKind.Moved,
        _ => DiagramDiffKind.Modified
    };

    [JsonIgnore]
    public IReadOnlyList<DiagramPropertyDiff> SafePropertyDiffs => PropertyDiffs ?? [];
}

public sealed record DiagramDiffCounts(
    [property: JsonPropertyName("added")] int Added,
    [property: JsonPropertyName("removed")] int Removed,
    [property: JsonPropertyName("modified")] int Modified,
    [property: JsonPropertyName("moved")] int Moved,
    [property: JsonPropertyName("unchanged")] int Unchanged)
{
    [JsonIgnore]
    public int TotalChanges => Added + Removed + Modified + Moved;
}

public sealed record DiagramDiffReport(
    [property: JsonPropertyName("format")] string FormatWire,
    [property: JsonPropertyName("strategy")] string StrategyWire,
    [property: JsonPropertyName("alignOffsetX")] double AlignOffsetX,
    [property: JsonPropertyName("alignOffsetY")] double AlignOffsetY,
    [property: JsonPropertyName("counts")] DiagramDiffCounts Counts,
    [property: JsonPropertyName("items")] IReadOnlyList<DiagramDiffItem> Items,
    [property: JsonPropertyName("unchangedBaseIds")] IReadOnlyList<string> UnchangedBaseIds,
    [property: JsonPropertyName("unchangedTargetIds")] IReadOnlyList<string> UnchangedTargetIds,
    [property: JsonPropertyName("matchedIdPairs")] IReadOnlyDictionary<string, string> MatchedIdPairs,
    [property: JsonPropertyName("warnings")] IReadOnlyList<string> Warnings)
{
    [JsonIgnore]
    public CompareStrategy Strategy => StrategyWire switch
    {
        "bpmnSemanticOverlay" => CompareStrategy.BpmnSemanticOverlay,
        "plantUmlUnifiedGraph" => CompareStrategy.PlantUmlUnifiedGraph,
        "sqlSchemaDiff" => CompareStrategy.SqlSchemaDiff,
        "openApiDiff" => CompareStrategy.OpenApiDiff,
        "jsonDataDiff" => CompareStrategy.JsonDataDiff,
        "mermaidStructuralDiff" => CompareStrategy.MermaidStructuralDiff,
        _ => CompareStrategy.PlantUmlSvgOverlay
    };

    public DiagramDiffReport WithStrategy(CompareStrategy newStrategy, string? appendingWarning = null)
    {
        var nextWarnings = new List<string>(Warnings);
        if (!string.IsNullOrEmpty(appendingWarning) && !nextWarnings.Contains(appendingWarning))
        {
            nextWarnings.Add(appendingWarning);
        }
        return this with
        {
            StrategyWire = newStrategy.WireValue(),
            Warnings = nextWarnings
        };
    }
}

public sealed record PlantUmlMergeResult(
    DiagramDiffReport Report,
    string? MergedSource,
    bool CanUseUnifiedGraph,
    string? FallbackReason = null);
