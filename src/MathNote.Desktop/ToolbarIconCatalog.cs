using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MathNote.Desktop;

internal enum ToolMode
{
    Pen, Highlighter, Eraser, RegionEraser, InkSelect, Move, Delete,
    Pan, ShowHideObject, ShowHideLabel, CopyVisualStyle, ViewDelete,
    Point, PointOnObject, AttachDetach, Midpoint, Intersect,
    Segment, SegmentLength, Line, Ray, Polyline, Vector, VectorFromPoint,
    Parallel, Perpendicular, PerpendicularBisector, AngleBisector, Tangent, Polar, BestFit,
    Polygon, RegularPolygon, RigidPolygon, Triangle, Rectangle, Square,
    Circle, CircleRadius, Compass, CircleThreePoints, Semicircle, CircularArc, CircumcircularArc,
    CircularSector, CircumcircularSector,
    Ellipse, Hyperbola, Parabola, ConicFivePoints,
    Angle, AngleGivenSize, Distance, Area, Perimeter, Slope, Radius, Circumference,
    ReflectLine, ReflectPoint, ReflectCircle, RotatePoint, TranslateVector, DilatePoint,
    Locus, Text
}

internal static class ToolbarIconCatalog
{
    private static readonly IReadOnlyDictionary<ToolMode, string> ToolIcons =
        new Dictionary<ToolMode, string>
        {
            [ToolMode.Move] = "move",
            [ToolMode.Pen] = "pen",
            [ToolMode.Highlighter] = "highlighter",
            [ToolMode.Eraser] = "ink-eraser",
            [ToolMode.RegionEraser] = "ink-eraser",
            [ToolMode.InkSelect] = "ink-select",
            [ToolMode.Delete] = "delete",
            [ToolMode.Point] = "point",
            [ToolMode.PointOnObject] = "point-on-object",
            [ToolMode.AttachDetach] = "attach-detach-point",
            [ToolMode.Intersect] = "intersect",
            [ToolMode.Midpoint] = "midpoint-centre",
            [ToolMode.Line] = "line",
            [ToolMode.Segment] = "segment",
            [ToolMode.SegmentLength] = "segment-fixed-length",
            [ToolMode.Ray] = "ray",
            [ToolMode.Polyline] = "polyline",
            [ToolMode.Vector] = "vector",
            [ToolMode.VectorFromPoint] = "vector-from-point",
            [ToolMode.Perpendicular] = "perpendicular-line",
            [ToolMode.Parallel] = "parallel-line",
            [ToolMode.PerpendicularBisector] = "perpendicular-bisector",
            [ToolMode.AngleBisector] = "angle-bisector",
            [ToolMode.Tangent] = "tangent",
            [ToolMode.Polar] = "polar-line",
            [ToolMode.BestFit] = "best-fit-line",
            [ToolMode.Locus] = "locus",
            [ToolMode.Polygon] = "polygon",
            [ToolMode.RegularPolygon] = "regular-polygon",
            [ToolMode.RigidPolygon] = "rigid-polygon",
            [ToolMode.Triangle] = "triangle",
            [ToolMode.Rectangle] = "rectangle",
            [ToolMode.Square] = "square",
            [ToolMode.Circle] = "circle-center-point",
            [ToolMode.CircleRadius] = "circle-center-radius",
            [ToolMode.Compass] = "compass",
            [ToolMode.CircleThreePoints] = "circle-three-points",
            [ToolMode.Semicircle] = "semicircle",
            [ToolMode.CircularArc] = "circular-arc",
            [ToolMode.CircumcircularArc] = "circumcircular-arc",
            [ToolMode.CircularSector] = "circular-sector",
            [ToolMode.CircumcircularSector] = "circumcircular-sector",
            [ToolMode.Ellipse] = "ellipse",
            [ToolMode.Hyperbola] = "hyperbola",
            [ToolMode.Parabola] = "parabola",
            [ToolMode.ConicFivePoints] = "conic-five-points",
            [ToolMode.Angle] = "angle",
            [ToolMode.AngleGivenSize] = "angle-given-size",
            [ToolMode.Distance] = "distance-length",
            [ToolMode.Area] = "area",
            [ToolMode.Perimeter] = "perimeter",
            [ToolMode.Slope] = "slope",
            [ToolMode.Radius] = "radius",
            [ToolMode.Circumference] = "circumference",
            [ToolMode.ReflectLine] = "reflect-line",
            [ToolMode.ReflectPoint] = "reflect-point",
            [ToolMode.ReflectCircle] = "reflect-circle",
            [ToolMode.RotatePoint] = "rotate-point",
            [ToolMode.TranslateVector] = "translate-vector",
            [ToolMode.DilatePoint] = "dilate-point",
            [ToolMode.Pan] = "pan-view",
            [ToolMode.ShowHideObject] = "show-hide-object",
            [ToolMode.ShowHideLabel] = "show-hide-label",
            [ToolMode.CopyVisualStyle] = "copy-visual-style",
            [ToolMode.ViewDelete] = "delete",
            [ToolMode.Text] = "graph-insert"
        };

    public static FrameworkElement Create(string key, double size = 24)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(
            $"pack://application:,,,/MathNote;component/Assets/Icons/Toolbar/{key}.png",
            UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();

        var icon = new Border
        {
            Width = size,
            Height = size,
            SnapsToDevicePixels = true,
            IsHitTestVisible = false,
            OpacityMask = new ImageBrush(bitmap)
            {
                Stretch = Stretch.Uniform,
                AlignmentX = AlignmentX.Center,
                AlignmentY = AlignmentY.Center
            }
        };
        icon.SetResourceReference(Panel.BackgroundProperty, "TextPrimaryBrush");
        return icon;
    }

    public static FrameworkElement Create(ToolMode tool, double size = 28) =>
        Create(ToolIcons.TryGetValue(tool, out string? key) ? key : "group-move", size);
}

[MarkupExtensionReturnType(typeof(FrameworkElement))]
public sealed class ToolIconExtension : MarkupExtension
{
    public string Key { get; set; } = "group-move";
    public double Size { get; set; } = 22;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        ToolbarIconCatalog.Create(Key, Size);
}
