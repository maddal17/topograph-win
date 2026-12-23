namespace Topograph.Core;

public enum DiagramDocumentMode
{
    PlantUML,
    Bpmn,
    Mermaid,
    Whiteboard,
    SqlDdl,
    Markdown,
    Swagger,
    JsonData
}

public static class DiagramDocumentModeExtensions
{
    public static bool IsDiagramFormat(this DiagramDocumentMode mode) =>
        mode is DiagramDocumentMode.PlantUML or DiagramDocumentMode.Bpmn or DiagramDocumentMode.Mermaid or DiagramDocumentMode.Whiteboard or DiagramDocumentMode.SqlDdl;

    public static bool SupportsCompareMode(this DiagramDocumentMode mode) =>
        mode is DiagramDocumentMode.PlantUML or DiagramDocumentMode.Bpmn or DiagramDocumentMode.Mermaid or DiagramDocumentMode.SqlDdl or DiagramDocumentMode.Swagger or DiagramDocumentMode.JsonData;

    public static bool IsStructuredCompareMode(this DiagramDocumentMode mode) =>
        mode is DiagramDocumentMode.SqlDdl or DiagramDocumentMode.Swagger or DiagramDocumentMode.JsonData or DiagramDocumentMode.Mermaid;

    public static string DisplayName(this DiagramDocumentMode mode) => mode switch
    {
        DiagramDocumentMode.PlantUML => "PlantUML",
        DiagramDocumentMode.Bpmn => "BPMN 2.0",
        DiagramDocumentMode.Mermaid => "Mermaid",
        DiagramDocumentMode.Whiteboard => "Whiteboard",
        DiagramDocumentMode.SqlDdl => "SQL / DBML",
        DiagramDocumentMode.Markdown => "Markdown",
        DiagramDocumentMode.Swagger => "OpenAPI / Swagger",
        DiagramDocumentMode.JsonData => "JSON / Data",
        _ => mode.ToString()
    };
}

public enum LayoutDirection
{
    DefaultDirection,
    TopToBottom,
    LeftToRight
}

public enum LineRoutingType
{
    CurvedDefault,
    Orthogonal,
    Polyline
}

public enum SequenceMessageAlignment
{
    DefaultAlign,
    Left,
    Center,
    Right,
    Direction
}

public enum SequenceLifelineStrategy
{
    DefaultStrategy,
    Nosolid,
    Solid
}

public enum PackageVisualStyle
{
    DefaultStyle,
    Rectangle,
    Folder,
    Frame,
    Node,
    Cloud,
    Database
}

public enum ComponentVisualStyle
{
    DefaultStyle,
    Uml2,
    Uml1,
    Rectangle
}

public enum ActorVisualStyle
{
    DefaultStyle,
    Stickman,
    Awesome,
    Hollow
}

public enum ActivityConditionStyle
{
    DefaultStyle,
    Inside,
    Diamond,
    InsideDiamond
}

public sealed class DiagramParameters
{
    // General — Dimensions & Scale
    public int? TargetWidth { get; set; }
    public int? TargetHeight { get; set; }
    public double? ScaleFactor { get; set; }

    // General — Layout & Routing
    public LayoutDirection Direction { get; set; } = LayoutDirection.DefaultDirection;
    public LineRoutingType LineType { get; set; } = LineRoutingType.CurvedDefault;
    public int? NodeSpacing { get; set; }
    public int? RankSpacing { get; set; }
    public int? Padding { get; set; }

    // General — Theme & Effects
    public string? Theme { get; set; }
    public bool? Shadowing { get; set; }
    public bool? Monochrome { get; set; }
    public bool? Handwritten { get; set; }

    // General — Colors & Typography (uppercase #RRGGBB)
    public string? CanvasBackgroundColor { get; set; }
    public string? ElementBackgroundColor { get; set; }
    public string? ElementBorderColor { get; set; }
    public double? ElementBorderThickness { get; set; }
    public int? RoundCorner { get; set; }
    public string? FontName { get; set; }
    public int? FontSize { get; set; }
    public string? FontColor { get; set; }
    public string? ArrowColor { get; set; }
    public double? ArrowThickness { get; set; }

    // Diagram-Specific — Sequence
    public bool Autonumber { get; set; }
    public bool HideFootbox { get; set; }
    public SequenceMessageAlignment SequenceMessageAlign { get; set; } = SequenceMessageAlignment.DefaultAlign;
    public bool? ResponseMessageBelowArrow { get; set; }
    public SequenceLifelineStrategy LifelineStrategy { get; set; } = SequenceLifelineStrategy.DefaultStrategy;
    public int? BoxPadding { get; set; }
    public int? ParticipantPadding { get; set; }

    // Diagram-Specific — ER & Class
    public bool HideCircle { get; set; }
    public bool HideEmptyMembers { get; set; }
    public int? ClassAttributeIconSize { get; set; }
    public PackageVisualStyle PackageStyle { get; set; } = PackageVisualStyle.DefaultStyle;

    // Diagram-Specific — Component, Deployment & Use Case
    public ComponentVisualStyle ComponentStyle { get; set; } = ComponentVisualStyle.DefaultStyle;
    public ActorVisualStyle ActorStyle { get; set; } = ActorVisualStyle.DefaultStyle;

    // Diagram-Specific — Activity & State
    public bool HideEmptyDescription { get; set; }
    public ActivityConditionStyle ConditionStyle { get; set; } = ActivityConditionStyle.DefaultStyle;

    // Diagram-Specific — MindMap & WBS
    public int? WrapWidth { get; set; }
    public int? MindmapNodePadding { get; set; }
    public int? MindmapNodeMargin { get; set; }

    public DiagramParameters Clone() => (DiagramParameters)MemberwiseClone();

    public int GeneralActiveCount
    {
        get
        {
            int count = 0;
            if (TargetWidth is not null) count++;
            if (TargetHeight is not null) count++;
            if (ScaleFactor is not null) count++;
            if (Direction != LayoutDirection.DefaultDirection) count++;
            if (LineType != LineRoutingType.CurvedDefault) count++;
            if (NodeSpacing is not null) count++;
            if (RankSpacing is not null) count++;
            if (Padding is not null) count++;
            if (!string.IsNullOrEmpty(Theme)) count++;
            if (Shadowing is not null) count++;
            if (Monochrome is not null) count++;
            if (Handwritten is not null) count++;
            if (CanvasBackgroundColor is not null) count++;
            if (ElementBackgroundColor is not null) count++;
            if (ElementBorderColor is not null) count++;
            if (ElementBorderThickness is not null) count++;
            if (RoundCorner is not null) count++;
            if (!string.IsNullOrEmpty(FontName)) count++;
            if (FontSize is not null) count++;
            if (FontColor is not null) count++;
            if (ArrowColor is not null) count++;
            if (ArrowThickness is not null) count++;
            return count;
        }
    }

    public int SequenceActiveCount
    {
        get
        {
            int count = 0;
            if (Autonumber) count++;
            if (HideFootbox) count++;
            if (SequenceMessageAlign != SequenceMessageAlignment.DefaultAlign) count++;
            if (ResponseMessageBelowArrow is not null) count++;
            if (LifelineStrategy != SequenceLifelineStrategy.DefaultStrategy) count++;
            if (BoxPadding is not null) count++;
            if (ParticipantPadding is not null) count++;
            return count;
        }
    }

    public int ErClassActiveCount
    {
        get
        {
            int count = 0;
            if (HideCircle) count++;
            if (HideEmptyMembers) count++;
            if (ClassAttributeIconSize is not null) count++;
            if (PackageStyle != PackageVisualStyle.DefaultStyle) count++;
            return count;
        }
    }

    public int ComponentActiveCount
    {
        get
        {
            int count = 0;
            if (ComponentStyle != ComponentVisualStyle.DefaultStyle) count++;
            if (ActorStyle != ActorVisualStyle.DefaultStyle) count++;
            return count;
        }
    }

    public int ActivityStateActiveCount
    {
        get
        {
            int count = 0;
            if (HideEmptyDescription) count++;
            if (ConditionStyle != ActivityConditionStyle.DefaultStyle) count++;
            return count;
        }
    }

    public int MindmapActiveCount
    {
        get
        {
            int count = 0;
            if (WrapWidth is not null) count++;
            if (MindmapNodePadding is not null) count++;
            if (MindmapNodeMargin is not null) count++;
            return count;
        }
    }

    public void ResetSequence()
    {
        Autonumber = false;
        HideFootbox = false;
        SequenceMessageAlign = SequenceMessageAlignment.DefaultAlign;
        ResponseMessageBelowArrow = null;
        LifelineStrategy = SequenceLifelineStrategy.DefaultStrategy;
        BoxPadding = null;
        ParticipantPadding = null;
    }

    public void ResetErClass()
    {
        HideCircle = false;
        HideEmptyMembers = false;
        ClassAttributeIconSize = null;
        PackageStyle = PackageVisualStyle.DefaultStyle;
    }

    public void ResetComponentDeployment()
    {
        ComponentStyle = ComponentVisualStyle.DefaultStyle;
        ActorStyle = ActorVisualStyle.DefaultStyle;
    }

    public void ResetActivityState()
    {
        HideEmptyDescription = false;
        ConditionStyle = ActivityConditionStyle.DefaultStyle;
    }

    public void ResetMindmap()
    {
        WrapWidth = null;
        MindmapNodePadding = null;
        MindmapNodeMargin = null;
    }

    public bool HasAnyCustomValue =>
        GeneralActiveCount > 0
        || SequenceActiveCount > 0
        || ErClassActiveCount > 0
        || ComponentActiveCount > 0
        || ActivityStateActiveCount > 0
        || MindmapActiveCount > 0;
}

public sealed record DiagramSyntaxError(int Line, string Message);

public sealed record RenderResult(
    byte[] SvgData,
    string SvgString,
    int DiagramWidth,
    int DiagramHeight,
    string? DiagramDescription,
    DiagramSyntaxError? SyntaxError,
    int RenderDurationMs,
    int SourceLineOffset = 0
);

public abstract record JpegSizingMode
{
    public sealed record ScaleMultiplier(double Factor) : JpegSizingMode;
    public sealed record CustomPixelWidth(int TargetWidth) : JpegSizingMode;
}

public sealed class JpegExportOptions
{
    public JpegSizingMode SizingMode { get; set; } = new JpegSizingMode.ScaleMultiplier(3.0);
    public double Quality { get; set; } = 0.95;
    public string BackgroundColorHex { get; set; } = "#FFFFFF";
}

public sealed record JpegExportResult(byte[] JpegData, int PixelWidth, int PixelHeight, int EffectiveDpi);

public sealed record PngExportResult(byte[] PngData, int PixelWidth, int PixelHeight, int EffectiveDpi);

public static class PlantUmlCatalog
{
    public static readonly string[] AvailableThemes =
    [
        "plain", "cerulean", "cerulean-outline", "blueprint", "carbon-gray",
        "aws-orange", "black-knight", "bluegray", "cloudscape-design",
        "crt-amber", "crt-green", "cyborg", "hacker", "lightgray", "mars",
        "materia", "metal", "mimeograph", "minty", "mono",
        "reddress-darkblue", "sandstone", "silver", "sketchy",
        "sketchy-outline", "spacelab", "superhero", "toy", "united", "vibrant"
    ];

    public static readonly string[] AvailableFonts =
    [
        "Segoe UI",
        "Cascadia Mono",
        "Consolas",
        "Arial",
        "Georgia",
        "Courier New",
        "Helvetica Neue"
    ];

    public static string DisplayName(LayoutDirection direction) => direction switch
    {
        LayoutDirection.TopToBottom => "Top \u2192 Bottom",
        LayoutDirection.LeftToRight => "Left \u2192 Right",
        _ => "Default"
    };

    public static string DisplayName(LineRoutingType lineType) => lineType switch
    {
        LineRoutingType.Orthogonal => "Orthogonal",
        LineRoutingType.Polyline => "Polyline",
        _ => "Curved"
    };

    public static string DisplayName(SequenceMessageAlignment align) => align switch
    {
        SequenceMessageAlignment.Left => "Left",
        SequenceMessageAlignment.Center => "Center",
        SequenceMessageAlignment.Right => "Right",
        SequenceMessageAlignment.Direction => "Direction",
        _ => "Auto"
    };

    public static string DisplayName(SequenceLifelineStrategy strategy) => strategy switch
    {
        SequenceLifelineStrategy.Nosolid => "Dashed",
        SequenceLifelineStrategy.Solid => "Solid",
        _ => "Auto"
    };

    public static string DisplayName(PackageVisualStyle style) => style switch
    {
        PackageVisualStyle.Rectangle => "Rectangle",
        PackageVisualStyle.Folder => "Folder",
        PackageVisualStyle.Frame => "Frame",
        PackageVisualStyle.Node => "Node",
        PackageVisualStyle.Cloud => "Cloud",
        PackageVisualStyle.Database => "Database",
        _ => "Auto"
    };

    public static string DisplayName(ComponentVisualStyle style) => style switch
    {
        ComponentVisualStyle.Uml2 => "UML 2",
        ComponentVisualStyle.Uml1 => "UML 1",
        ComponentVisualStyle.Rectangle => "Rectangle",
        _ => "Auto"
    };

    public static string DisplayName(ActorVisualStyle style) => style switch
    {
        ActorVisualStyle.Stickman => "Stickman",
        ActorVisualStyle.Awesome => "Awesome",
        ActorVisualStyle.Hollow => "Hollow",
        _ => "Auto"
    };

    public static string DisplayName(ActivityConditionStyle style) => style switch
    {
        ActivityConditionStyle.Inside => "Inside",
        ActivityConditionStyle.Diamond => "Diamond",
        ActivityConditionStyle.InsideDiamond => "Inside + Diamond",
        _ => "Auto"
    };
}
