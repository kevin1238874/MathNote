using System.Text.Json;
using System.Text.Json.Serialization;

namespace MathNote.Domain;

public static class DocumentSchema
{
    public const int CurrentVersion = 1;
}

public sealed class NoteDocument
{
    /// <summary>Package manifest schema. Zero represents notebooks created before explicit versioning.</summary>
    public int DocumentSchemaVersion { get; set; } = DocumentSchema.CurrentVersion;
    /// <summary>Monotonic logical-edit revision used to reject stale background work and saves.</summary>
    public long Revision { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "Untitled note";
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
    // One continuous vertical notebook made of A4-proportioned physical pages.
    public int LayoutVersion { get; set; } // Missing in v0.1 => 0; v0.2 => 2.
    public int PageCount { get; set; } = 1;
    // Version 3 adds dotted and dark paper while preserving existing enum values.
    public int PaperStyleVersion { get; set; }
    public PaperStyle PaperStyle { get; set; } = PaperStyle.Plain;
    public bool ShowGrid { get; set; } = false;
    // Version 1 introduces per-page physical size, style and an optional embedded PDF background.
    // PageCount is retained for backward compatibility and is kept in sync with Pages.
    public int PageLayoutVersion { get; set; }
    public List<NotebookPage> Pages { get; set; } = new();
    public List<GeometryPoint> Points { get; set; } = new();
    public List<GeometryItem> Geometry { get; set; } = new();
    public List<GraphWidget> Graphs { get; set; } = new();
    public List<ThreeDWidget> ThreeDWorkspaces { get; set; } = new();
    public List<StatisticsWidget> StatisticsWorkspaces { get; set; } = new();
    public List<CasCell> CasCells { get; set; } = new();
    public List<GeometryGroup> Groups { get; set; } = new();
    public List<TextWidget> TextWidgets { get; set; } = new();
    public List<ImageWidget> ImageWidgets { get; set; } = new();

    /// <summary>Unknown top-level manifest members survive a load/save round trip.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    public NoteDocument Copy() => new()
    {
        DocumentSchemaVersion = DocumentSchemaVersion,
        Revision = Revision,
        Id = Id,
        Title = Title,
        CreatedUtc = CreatedUtc,
        UpdatedUtc = UpdatedUtc,
        LayoutVersion = LayoutVersion,
        PageCount = PageCount,
        PaperStyleVersion = PaperStyleVersion,
        PaperStyle = PaperStyle,
        ShowGrid = ShowGrid,
        PageLayoutVersion = PageLayoutVersion,
        Pages = (Pages ?? []).Select(value => value.Copy()).ToList(),
        Points = (Points ?? []).Select(value => value.Copy()).ToList(),
        Geometry = (Geometry ?? []).Select(value => value.Copy()).ToList(),
        Graphs = (Graphs ?? []).Select(value => value.Copy()).ToList(),
        ThreeDWorkspaces = (ThreeDWorkspaces ?? []).Select(value => value.Copy()).ToList(),
        StatisticsWorkspaces = (StatisticsWorkspaces ?? []).Select(value => value.Copy()).ToList(),
        CasCells = (CasCells ?? []).Select(value => value.Copy()).ToList(),
        Groups = (Groups ?? []).Select(value => value.Copy()).ToList(),
        TextWidgets = (TextWidgets ?? []).Select(value => value.Copy()).ToList(),
        ImageWidgets = (ImageWidgets ?? []).Select(value => value.Copy()).ToList(),
        ExtensionData = ExtensionData?.ToDictionary(pair => pair.Key, pair => pair.Value.Clone())
    };
}

/// <summary>An editable rich-text annotation positioned in notebook coordinates.</summary>
public sealed class TextWidget
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Text";
    public TextWidgetKind Kind { get; set; }
    public string Text { get; set; } = "Text";
    public double X { get; set; } = 120;
    public double Y { get; set; } = 140;
    public double Width { get; set; } = 280;
    public double Height { get; set; } = 110;
    public double FontSize { get; set; } = 22;
    public string FontFamily { get; set; } = "Segoe UI";
    public string Color { get; set; } = "#111827";
    public string BackgroundColor { get; set; } = "#00FFFFFF";
    public double Opacity { get; set; } = 1;
    public bool IsBold { get; set; }
    public bool IsItalic { get; set; }
    public bool IsVisible { get; set; } = true;
    public bool IsLocked { get; set; }
    public VariationTableData? VariationTable { get; set; }

    public TextWidget Copy() => new()
    {
        Id = Id, Name = Name, Kind = Kind, Text = Text, X = X, Y = Y, Width = Width, Height = Height,
        FontSize = FontSize, FontFamily = FontFamily, Color = Color,
        BackgroundColor = BackgroundColor, Opacity = Opacity,
        IsBold = IsBold, IsItalic = IsItalic, IsVisible = IsVisible, IsLocked = IsLocked,
        VariationTable = VariationTable?.Copy()
    };
}

public enum TextWidgetKind { Text, ValueTable, Equation, VariationTable }

public enum VariationDirection { Increasing, Decreasing, Constant, Undefined, Uncertain }

public sealed class VariationTableData
{
    public Guid GraphId { get; set; }
    public Guid ExpressionId { get; set; }
    public string FunctionName { get; set; } = "f";
    public string Expression { get; set; } = "x";
    public string RangeStart { get; set; } = "−∞";
    public string RangeEnd { get; set; } = "+∞";
    public List<VariationTableBoundaryData> Boundaries { get; set; } = new();
    public List<VariationTableIntervalData> Intervals { get; set; } = new();

    public VariationTableData Copy() => new()
    {
        GraphId = GraphId,
        ExpressionId = ExpressionId,
        FunctionName = FunctionName,
        Expression = Expression,
        RangeStart = RangeStart,
        RangeEnd = RangeEnd,
        Boundaries = Boundaries.Select(value => value.Copy()).ToList(),
        Intervals = Intervals.Select(value => value.Copy()).ToList()
    };
}

public sealed class VariationTableBoundaryData
{
    public string X { get; set; } = "0";
    public string Value { get; set; } = "";
    public string LeftLimit { get; set; } = "";
    public string RightLimit { get; set; } = "";
    public bool IsDefined { get; set; }
    public bool IsStationary { get; set; }
    public bool IsDiscontinuity { get; set; }
    public bool IsNonDifferentiable { get; set; }

    public VariationTableBoundaryData Copy() => new()
    {
        X = X, Value = Value, LeftLimit = LeftLimit, RightLimit = RightLimit,
        IsDefined = IsDefined, IsStationary = IsStationary,
        IsDiscontinuity = IsDiscontinuity,
        IsNonDifferentiable = IsNonDifferentiable
    };
}

public sealed class VariationTableIntervalData
{
    public VariationDirection Direction { get; set; }

    public VariationTableIntervalData Copy() => new() { Direction = Direction };
}

/// <summary>Physical and visual metadata for one notebook page.</summary>
public sealed class NotebookPage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public PaperSizeKind SizeKind { get; set; } = PaperSizeKind.A4;
    // PDF points (1/72 inch). A4 is 595.28 × 841.89 points.
    public double WidthPoints { get; set; } = 595.28;
    public double HeightPoints { get; set; } = 841.89;
    public PaperStyle PaperStyle { get; set; } = PaperStyle.Ruled;
    public string? BackgroundAssetKey { get; set; }
    public string? BackgroundSourceName { get; set; }
    public int? BackgroundSourcePage { get; set; }

    public bool HasPdfBackground => !string.IsNullOrWhiteSpace(BackgroundAssetKey);

    public NotebookPage Copy() => new()
    {
        Id = Id,
        SizeKind = SizeKind,
        WidthPoints = WidthPoints,
        HeightPoints = HeightPoints,
        PaperStyle = PaperStyle,
        BackgroundAssetKey = BackgroundAssetKey,
        BackgroundSourceName = BackgroundSourceName,
        BackgroundSourcePage = BackgroundSourcePage
    };

    public static NotebookPage Create(PaperSizeKind kind, bool landscape, PaperStyle style,
        double customWidthPoints = 595.28, double customHeightPoints = 841.89)
    {
        (double width, double height) = kind switch
        {
            PaperSizeKind.A5 => (419.53, 595.28),
            PaperSizeKind.Custom => (customWidthPoints, customHeightPoints),
            _ => (595.28, 841.89)
        };
        if (landscape && height > width || !landscape && width > height)
            (width, height) = (height, width);
        return new NotebookPage { SizeKind = kind, WidthPoints = width, HeightPoints = height, PaperStyle = style };
    }
}

public enum PaperSizeKind { A4, A5, Custom, SourcePdf }

/// <summary>An embedded raster image. Binary data lives in the package asset table.</summary>
public sealed class ImageWidget
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Image";
    public string AssetKey { get; set; } = "";
    public string MimeType { get; set; } = "image/png";
    public double X { get; set; } = 120;
    public double Y { get; set; } = 140;
    public double Width { get; set; } = 360;
    public double Height { get; set; } = 240;
    /// <summary>Hidden source-image margins, normalized to the source bounds.</summary>
    public double CropLeft { get; set; }
    public double CropTop { get; set; }
    public double CropRight { get; set; }
    public double CropBottom { get; set; }
    /// <summary>Clockwise, non-destructive rotation applied when rendering the source image.</summary>
    public double RotationDegrees { get; set; }
    /// <summary>When enabled, corner resizing preserves the visible image aspect ratio.</summary>
    public bool LockAspectRatio { get; set; } = true;
    public double Opacity { get; set; } = 1;
    public bool IsVisible { get; set; } = true;
    public bool IsLocked { get; set; }

    public ImageWidget Copy() => new()
    {
        Id = Id, Name = Name, AssetKey = AssetKey, MimeType = MimeType,
        X = X, Y = Y, Width = Width, Height = Height,
        CropLeft = CropLeft, CropTop = CropTop,
        CropRight = CropRight, CropBottom = CropBottom,
        RotationDegrees = RotationDegrees, LockAspectRatio = LockAspectRatio,
        Opacity = Opacity, IsVisible = IsVisible, IsLocked = IsLocked
    };
}

public enum GeometryKind
{
    Segment = 0,
    Rectangle = 1,   // legacy v0.1 object, remains readable
    Ellipse = 2,     // legacy v0.1 object, remains readable
    Function = 3,
    Triangle = 4,
    Circle = 5,
    Line = 6,
    Ray = 7,
    Polygon = 8,
    Polyline = 9,
    Vector = 10,
    Semicircle = 11,
    CircularArc = 12,
    CircularSector = 13,
    Angle = 14,
    Measurement = 15,
    Hyperbola = 16,
    Parabola = 17,
    Conic = 18
}

public enum GeometryPointKind
{
    Free, Midpoint, Centroid, Circumcenter,
    Intersection, ParallelHelper, PerpendicularHelper,
    PointOnLine, PointOnCircle, AngleBisectorHelper,
    RegularPolygonVertex, FixedOffset, ReflectInLine,
    // Append-only values keep existing notebook JSON compatible.
    LineCircleIntersection, CircleCircleIntersection, CopyDistance,
    ReflectInPoint, TranslateByVector, RotateAroundPoint, DilateFromPoint,
    TangentPoint, PolarFoot, BestFitAnchor, BestFitDirection, InvertInCircle,
    RectangleCorner
}

public enum PaperStyle { Plain, Ruled, Grid, Dotted, Dark }

public sealed class GeometryTracePoint
{
    public double X { get; set; }
    public double Y { get; set; }
    public GeometryTracePoint Copy() => new() { X = X, Y = Y };
}

/// <summary>A persistent selection group. Objects keep their own dependency graph.</summary>
public sealed class GeometryGroup
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Group";
    public List<Guid> PointIds { get; set; } = new();
    public List<Guid> ItemIds { get; set; } = new();

    public GeometryGroup Copy() => new()
    {
        Id = Id, Name = Name,
        PointIds = new List<Guid>(PointIds), ItemIds = new List<Guid>(ItemIds)
    };
}

public enum GraphAnalysisKind { Point, Root, Extremum, Intersection, Integral, Derivative, Inflection, Asymptote }

public enum GraphTransformKind { None, Affine, Composition }

public sealed class GraphExpression
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Expression { get; set; } = "x^2";
    public string Color { get; set; } = "#2563EB";
    public double Thickness { get; set; } = 2.5;
    public bool IsVisible { get; set; } = true;
    public GraphTransformKind TransformKind { get; set; }
    public Guid? SourceExpressionId { get; set; }
    public Guid? InnerExpressionId { get; set; }
    public double HorizontalShift { get; set; }
    public double VerticalShift { get; set; }
    public double HorizontalScale { get; set; } = 1;
    public double VerticalScale { get; set; } = 1;

    public GraphExpression Copy() => new()
    {
        Id = Id, Name = Name, Expression = Expression, Color = Color,
        Thickness = Thickness, IsVisible = IsVisible,
        TransformKind = TransformKind, SourceExpressionId = SourceExpressionId,
        InnerExpressionId = InnerExpressionId, HorizontalShift = HorizontalShift,
        VerticalShift = VerticalShift, HorizontalScale = HorizontalScale,
        VerticalScale = VerticalScale
    };
}

public sealed class GraphSlider
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "a";
    public double Value { get; set; } = 1;
    public double Minimum { get; set; } = -5;
    public double Maximum { get; set; } = 5;
    public double Step { get; set; } = 0.1;

    public GraphSlider Copy() => new()
    {
        Id = Id, Name = Name, Value = Value,
        Minimum = Minimum, Maximum = Maximum, Step = Step
    };
}

public sealed class GraphAnalysisObject
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public GraphAnalysisKind Kind { get; set; }
    public Guid? FirstExpressionId { get; set; }
    public Guid? SecondExpressionId { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double EndX { get; set; }
    public string Label { get; set; } = "";
    public string Color { get; set; } = "#DC2626";
    public bool IsVisible { get; set; } = true;

    public GraphAnalysisObject Copy() => new()
    {
        Id = Id, Kind = Kind, FirstExpressionId = FirstExpressionId,
        SecondExpressionId = SecondExpressionId, X = X, Y = Y, EndX = EndX,
        Label = Label, Color = Color, IsVisible = IsVisible
    };
}

/// <summary>Independent, embedded 2D graph workspace stored in notebook coordinates.</summary>
public sealed class GraphWidget
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Graph";
    public double X { get; set; } = 150;
    public double Y { get; set; } = 180;
    public double Width { get; set; } = 620;
    public double Height { get; set; } = 420;
    public double XMin { get; set; } = -10;
    public double XMax { get; set; } = 10;
    public double YMin { get; set; } = -7;
    public double YMax { get; set; } = 7;
    public bool ShowAxes { get; set; } = true;
    public bool ShowGrid { get; set; } = true;
    public bool IsVisible { get; set; } = true;
    public bool IsLocked { get; set; }
    public List<GraphExpression> Expressions { get; set; } = new();
    public List<GraphSlider> Sliders { get; set; } = new();
    public List<GraphAnalysisObject> Analysis { get; set; } = new();

    public GraphWidget Copy() => new()
    {
        Id = Id, Name = Name, X = X, Y = Y, Width = Width, Height = Height,
        XMin = XMin, XMax = XMax, YMin = YMin, YMax = YMax,
        ShowAxes = ShowAxes, ShowGrid = ShowGrid, IsVisible = IsVisible,
        IsLocked = IsLocked,
        Expressions = Expressions.Select(value => value.Copy()).ToList(),
        Sliders = Sliders.Select(value => value.Copy()).ToList(),
        Analysis = Analysis.Select(value => value.Copy()).ToList()
    };
}

public enum ThreeDObjectKind
{
    Point, Line, Plane, Vector, Sphere, Box, Cylinder, Cone, Surface,
    ParametricCurve, ParametricSurface
}

public sealed class ThreeDObject
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public ThreeDObjectKind Kind { get; set; }
    public string Name { get; set; } = "Object";
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public double X2 { get; set; } = 1;
    public double Y2 { get; set; } = 1;
    public double Z2 { get; set; } = 1;
    public double Radius { get; set; } = 1;
    public double Height { get; set; } = 2;
    public string Expression { get; set; } = "sin(x)*cos(y)";
    public string Color { get; set; } = "#4F46E5";
    public bool IsVisible { get; set; } = true;

    public ThreeDObject Copy() => new()
    {
        Id = Id, Kind = Kind, Name = Name, X = X, Y = Y, Z = Z,
        X2 = X2, Y2 = Y2, Z2 = Z2, Radius = Radius, Height = Height,
        Expression = Expression, Color = Color, IsVisible = IsVisible
    };
}

public sealed class ThreeDWidget
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "3D View";
    public double X { get; set; } = 150;
    public double Y { get; set; } = 180;
    public double Width { get; set; } = 620;
    public double Height { get; set; } = 430;
    public double Yaw { get; set; } = -35;
    public double Pitch { get; set; } = 24;
    public double Zoom { get; set; } = 46;
    public double PanX { get; set; }
    public double PanY { get; set; }
    public bool IsLocked { get; set; }
    public List<ThreeDObject> Objects { get; set; } = new();

    public ThreeDWidget Copy() => new()
    {
        Id = Id, Name = Name, X = X, Y = Y, Width = Width, Height = Height,
        Yaw = Yaw, Pitch = Pitch, Zoom = Zoom, PanX = PanX, PanY = PanY,
        IsLocked = IsLocked, Objects = Objects.Select(value => value.Copy()).ToList()
    };
}

public enum StatisticsChartKind
{
    Histogram, BoxPlot, Scatter, NormalDistribution, BinomialDistribution,
    Table, BarChart, FrequencyPolygon, CumulativeCurve
}

public enum StatisticsDataKind { Discrete, Continuous }
public enum StatisticsInputMode { Raw, Frequency, RelativeFrequency }

public sealed class StatisticsWidget
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Statistics";
    public double X { get; set; } = 170;
    public double Y { get; set; } = 180;
    public double Width { get; set; } = 600;
    public double Height { get; set; } = 390;
    public StatisticsChartKind ChartKind { get; set; } = StatisticsChartKind.Histogram;
    public StatisticsDataKind DataKind { get; set; } = StatisticsDataKind.Continuous;
    public StatisticsInputMode InputMode { get; set; } = StatisticsInputMode.Raw;
    public string Data { get; set; } = "1, 2, 2, 3, 4, 5";
    public double Parameter1 { get; set; }
    public double Parameter2 { get; set; } = 1;
    public bool IsLocked { get; set; }

    public StatisticsWidget Copy() => new()
    {
        Id = Id, Name = Name, X = X, Y = Y, Width = Width, Height = Height,
        ChartKind = ChartKind, DataKind = DataKind, InputMode = InputMode,
        Data = Data, Parameter1 = Parameter1,
        Parameter2 = Parameter2, IsLocked = IsLocked
    };
}

public sealed class CasCell
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Operation { get; set; } = "Simplify";
    public string Input { get; set; } = "";
    public string Output { get; set; } = "";
    public string Latex { get; set; } = "";
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;

    public CasCell Copy() => new()
    {
        Id = Id, Operation = Operation, Input = Input, Output = Output,
        Latex = Latex, CreatedUtc = CreatedUtc
    };
}

/// <summary>Named, reusable geometric vertex. Dependent points resolve from their parents.</summary>
public sealed class GeometryPoint
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Label { get; set; } = "A";
    public GeometryPointKind Kind { get; set; } = GeometryPointKind.Free;
    public double X { get; set; }
    public double Y { get; set; }
    public string Color { get; set; } = "#2563EB";
    public double Opacity { get; set; } = 1;
    public double Size { get; set; } = 10;
    public bool ShowLabel { get; set; } = true;
    public bool IsVisible { get; set; } = true;
    public bool IsLocked { get; set; }
    public bool ShowTrace { get; set; }
    public bool IsAnimating { get; set; }
    public List<GeometryTracePoint> Trace { get; set; } = new();
    public double LabelOffsetX { get; set; } = 9;
    public double LabelOffsetY { get; set; } = -20;
    public List<Guid> Parents { get; set; } = new();
    // The owning line/segment/ray/circle keeps the movement domain unambiguous.
    // Older notebooks may leave this null and are resolved from Parents.
    public Guid? ConstraintItemId { get; set; }
    // Generic parameters used by constrained points (line t, circle angle,
    // regular-polygon vertex index/count, or fixed x/y offset).
    public double Parameter1 { get; set; }
    public double Parameter2 { get; set; }

    public GeometryPoint Copy() => new()
    {
        Id = Id, Label = Label, Kind = Kind, X = X, Y = Y,
        Color = Color, Opacity = Opacity, Size = Size, ShowLabel = ShowLabel,
        IsVisible = IsVisible, IsLocked = IsLocked, ShowTrace = ShowTrace, IsAnimating = IsAnimating,
        Trace = Trace.Select(value => value.Copy()).ToList(),
        LabelOffsetX = LabelOffsetX, LabelOffsetY = LabelOffsetY,
        Parents = new List<Guid>(Parents), ConstraintItemId = ConstraintItemId,
        Parameter1 = Parameter1, Parameter2 = Parameter2
    };
}

public sealed class GeometryItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public GeometryKind Kind { get; set; }
    // Free-form legacy coordinates, or position + size for embedded graph cards.
    public double X1 { get; set; }
    public double Y1 { get; set; }
    public double X2 { get; set; }
    public double Y2 { get; set; }
    // When provided, the geometry follows its shared named points while dragging.
    public List<Guid> PointIds { get; set; } = new();
    // Generated polygon sides are real selectable objects, but remain owned by
    // their polygon so deleting the polygon can remove only its own sides.
    public Guid? OwnerId { get; set; }
    // Distinguishes migrated polygons from modern polygons whose sides may have
    // intentionally been deleted by the user.
    public bool PolygonEdgesInitialized { get; set; }
    public string Name { get; set; } = "";
    public string Expression { get; set; } = "";
    public string Color { get; set; } = "#374151";
    public string FillColor { get; set; } = "#374151";
    public double Opacity { get; set; } = 1;
    public bool ShowLabel { get; set; }
    public bool IsVisible { get; set; } = true;
    public bool IsLocked { get; set; }
    public bool ShowTrace { get; set; }
    public List<GeometryTracePoint> Trace { get; set; } = new();
    public double Thickness { get; set; } = 2.5;
    public double LabelOffsetX { get; set; }
    public double LabelOffsetY { get; set; }

    public GeometryItem Copy() => new()
    {
        Id = Id, Kind = Kind, X1 = X1, Y1 = Y1, X2 = X2, Y2 = Y2,
        PointIds = new List<Guid>(PointIds ?? new List<Guid>()),
        OwnerId = OwnerId, PolygonEdgesInitialized = PolygonEdgesInitialized,
        Name = Name, Expression = Expression, Color = Color, FillColor = FillColor,
        Opacity = Opacity, ShowLabel = ShowLabel, IsVisible = IsVisible,
        IsLocked = IsLocked, ShowTrace = ShowTrace,
        Trace = Trace.Select(value => value.Copy()).ToList(), Thickness = Thickness,
        LabelOffsetX = LabelOffsetX, LabelOffsetY = LabelOffsetY
    };
}

public sealed record NoteSummary(Guid Id, string Title, DateTimeOffset UpdatedUtc)
{
    public string UpdatedHanoiText => VietnamTime.Format(UpdatedUtc);
}
