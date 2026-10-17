using System.Globalization;
using System.Windows;
using System.Windows.Media;
using MathNote.Domain;

namespace MathNote.Desktop;

internal sealed class VariationTableControl : FrameworkElement
{
    private static readonly Typeface UiTypeface = new("Segoe UI");
    private static readonly Typeface MathTypeface = new(new FontFamily("Cambria Math"),
        FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private readonly VariationTableData _table;

    public VariationTableControl(VariationTableData table)
    {
        _table = table;
        SnapsToDevicePixels = true;
        IsHitTestVisible = false;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsFinite(availableSize.Width) ? availableSize.Width : 640;
        double height = double.IsFinite(availableSize.Height) ? availableSize.Height : 214;
        return new Size(System.Math.Max(360, width), System.Math.Max(180, height));
    }

    protected override void OnRender(DrawingContext context)
    {
        base.OnRender(context);
        if (_table.Boundaries.Count < 2) return;

        double width = ActualWidth;
        double height = ActualHeight;
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var ink = Brush("#172033");
        var muted = Brush("#64748B");
        var accent = Brush("#4F46E5");
        var softAccent = Brush("#EEF2FF");
        var line = Brush("#94A3B8");
        var faint = Brush("#F8FAFC");
        var undefined = Brush("#F1F5F9");
        string functionName = GeometryNameService.ToDisplayName(_table.FunctionName);

        context.DrawRoundedRectangle(Brushes.White, null, new Rect(0, 0, width, height), 9, 9);
        context.DrawRoundedRectangle(softAccent, null, new Rect(10, 8, 31, 25), 7, 7);
        DrawText(context, functionName, 13, FontWeights.SemiBold, accent,
            new Point(25.5, 20.5), TextAlignment.Center, dpi, MathTypeface);
        DrawText(context, _table.Expression, 13, FontWeights.Normal, ink,
            new Point(49, 20), TextAlignment.Left, dpi, MathTypeface);
        DrawText(context, $"Domain  {_table.RangeStart}  →  {_table.RangeEnd}", 11,
            FontWeights.Normal, muted, new Point(width - 12, 20), TextAlignment.Right, dpi);

        const double top = 41;
        const double labelWidth = 70;
        const double xRowHeight = 35;
        const double derivativeRowHeight = 36;
        double valueTop = top + xRowHeight + derivativeRowHeight;
        double bottom = height - 5;
        if (bottom - valueTop < 58) bottom = valueTop + 58;
        var tableRect = new Rect(.5, top + .5, width - 1, bottom - top - 1);
        context.DrawRectangle(Brushes.White, new Pen(ink, 1.15), tableRect);
        context.DrawRectangle(faint, null, new Rect(1, top + 1, labelWidth - 1, bottom - top - 2));
        context.DrawLine(new Pen(ink, 1.05), new Point(labelWidth, top), new Point(labelWidth, bottom));
        context.DrawLine(new Pen(line, .9), new Point(0, top + xRowHeight), new Point(width, top + xRowHeight));
        context.DrawLine(new Pen(line, .9), new Point(0, valueTop), new Point(width, valueTop));

        DrawText(context, "x", 14, FontWeights.SemiBold, ink,
            new Point(labelWidth / 2, top + xRowHeight / 2), TextAlignment.Center, dpi, MathTypeface);
        DrawText(context, $"{functionName}′(x)", 13, FontWeights.SemiBold, ink,
            new Point(labelWidth / 2, top + xRowHeight + derivativeRowHeight / 2), TextAlignment.Center, dpi, MathTypeface);
        DrawText(context, functionName, 14, FontWeights.SemiBold, ink,
            new Point(labelWidth / 2, valueTop + (bottom - valueTop) / 2), TextAlignment.Center, dpi, MathTypeface);

        int boundaryCount = _table.Boundaries.Count;
        double plotLeft = labelWidth + 22;
        double plotRight = width - 22;
        double segmentWidth = (plotRight - plotLeft) / (boundaryCount - 1);
        var nodes = Enumerable.Range(0, boundaryCount)
            .Select(index => plotLeft + index * segmentWidth).ToArray();

        for (int index = 0; index < boundaryCount; index++)
        {
            VariationTableBoundaryData boundary = _table.Boundaries[index];
            DrawText(context, boundary.X, 13.5, FontWeights.SemiBold, ink,
                new Point(nodes[index], top + xRowHeight / 2), TextAlignment.Center, dpi, MathTypeface);

            if (boundary.IsDiscontinuity)
            {
                var barPen = new Pen(ink, 1.5);
                context.DrawLine(barPen, new Point(nodes[index] - 2.5, top + xRowHeight),
                    new Point(nodes[index] - 2.5, bottom));
                context.DrawLine(barPen, new Point(nodes[index] + 2.5, top + xRowHeight),
                    new Point(nodes[index] + 2.5, bottom));
            }
            else if (boundary.IsStationary)
            {
                DrawText(context, "0", 13, FontWeights.SemiBold, accent,
                    new Point(nodes[index], top + xRowHeight + derivativeRowHeight / 2),
                    TextAlignment.Center, dpi, MathTypeface);
            }
            else if (boundary.IsNonDifferentiable)
            {
                DrawText(context, "∄", 13, FontWeights.SemiBold, Brush("#C2410C"),
                    new Point(nodes[index], top + xRowHeight + derivativeRowHeight / 2),
                    TextAlignment.Center, dpi, MathTypeface);
            }
        }

        for (int index = 0; index < _table.Intervals.Count; index++)
        {
            VariationDirection direction = _table.Intervals[index].Direction;
            double center = (nodes[index] + nodes[index + 1]) / 2;
            string sign = direction switch
            {
                VariationDirection.Increasing => "+",
                VariationDirection.Decreasing => "−",
                VariationDirection.Constant => "0",
                VariationDirection.Undefined => "∅",
                _ => "?"
            };
            Brush signBrush = direction == VariationDirection.Undefined ? muted :
                direction == VariationDirection.Uncertain ? Brush("#B45309") : ink;
            DrawText(context, sign, 15, FontWeights.SemiBold, signBrush,
                new Point(center, top + xRowHeight + derivativeRowHeight / 2),
                TextAlignment.Center, dpi, MathTypeface);

            if (direction == VariationDirection.Undefined)
            {
                context.DrawRectangle(undefined, null,
                    new Rect(nodes[index] + 4, valueTop + 1,
                        System.Math.Max(0, nodes[index + 1] - nodes[index] - 8), bottom - valueTop - 2));
                continue;
            }

            double yStart = SideY(index, rightSide: true, valueTop, bottom);
            double yEnd = SideY(index + 1, rightSide: false, valueTop, bottom);
            if (direction == VariationDirection.Uncertain)
            {
                var dashPen = new Pen(Brush("#B45309"), 1.35) { DashStyle = DashStyles.Dash };
                context.DrawLine(dashPen, new Point(nodes[index] + 13, yStart),
                    new Point(nodes[index + 1] - 13, yEnd));
            }
            else
            {
                DrawArrow(context, new Point(nodes[index] + 13, yStart),
                    new Point(nodes[index + 1] - 13, yEnd), accent);
            }
        }

        for (int index = 0; index < boundaryCount; index++)
        {
            VariationTableBoundaryData boundary = _table.Boundaries[index];
            if (boundary.IsDiscontinuity)
            {
                if (index > 0 && !string.IsNullOrWhiteSpace(boundary.LeftLimit))
                    DrawValue(context, boundary.LeftLimit, nodes[index] - 9,
                        SideY(index, false, valueTop, bottom), TextAlignment.Right, dpi, ink);
                if (index + 1 < boundaryCount && !string.IsNullOrWhiteSpace(boundary.RightLimit))
                    DrawValue(context, boundary.RightLimit, nodes[index] + 9,
                        SideY(index, true, valueTop, bottom), TextAlignment.Left, dpi, ink);
            }
            else
            {
                string label = boundary.IsDefined ? boundary.Value :
                    index == 0 ? boundary.RightLimit : boundary.LeftLimit;
                if (!string.IsNullOrWhiteSpace(label))
                    DrawValue(context, label, nodes[index],
                        BoundaryY(index, valueTop, bottom), TextAlignment.Center, dpi, ink);
            }
        }
    }

    private double BoundaryY(int index, double valueTop, double bottom)
    {
        VariationDirection? before = index > 0 ? _table.Intervals[index - 1].Direction : null;
        VariationDirection? after = index < _table.Intervals.Count ? _table.Intervals[index].Direction : null;
        if (before == VariationDirection.Decreasing && after == VariationDirection.Increasing)
            return bottom - 18;
        if (before == VariationDirection.Increasing && after == VariationDirection.Decreasing)
            return valueTop + 18;
        if (before is not null) return EndY(before.Value, valueTop, bottom);
        if (after is not null) return StartY(after.Value, valueTop, bottom);
        return (valueTop + bottom) / 2;
    }

    private double SideY(int boundaryIndex, bool rightSide, double valueTop, double bottom)
    {
        int intervalIndex = rightSide ? boundaryIndex : boundaryIndex - 1;
        if (intervalIndex < 0 || intervalIndex >= _table.Intervals.Count)
            return BoundaryY(boundaryIndex, valueTop, bottom);
        VariationDirection direction = _table.Intervals[intervalIndex].Direction;
        return rightSide ? StartY(direction, valueTop, bottom) : EndY(direction, valueTop, bottom);
    }

    private static double StartY(VariationDirection direction, double top, double bottom) => direction switch
    {
        VariationDirection.Increasing => bottom - 18,
        VariationDirection.Decreasing => top + 18,
        _ => (top + bottom) / 2
    };

    private static double EndY(VariationDirection direction, double top, double bottom) => direction switch
    {
        VariationDirection.Increasing => top + 18,
        VariationDirection.Decreasing => bottom - 18,
        _ => (top + bottom) / 2
    };

    private static void DrawArrow(DrawingContext context, Point start, Point end, Brush brush)
    {
        var pen = new Pen(brush, 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        context.DrawLine(pen, start, end);
        Vector vector = start - end;
        if (vector.Length < 1) return;
        vector.Normalize();
        Vector normal = new(-vector.Y, vector.X);
        const double length = 7;
        const double width = 3.5;
        context.DrawLine(pen, end, end + vector * length + normal * width);
        context.DrawLine(pen, end, end + vector * length - normal * width);
    }

    private static void DrawValue(DrawingContext context, string text, double x, double y,
        TextAlignment alignment, double dpi, Brush brush)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight, MathTypeface, 13, brush, dpi);
        double left = alignment switch
        {
            TextAlignment.Center => x - formatted.Width / 2,
            TextAlignment.Right => x - formatted.Width,
            _ => x
        };
        var background = new SolidColorBrush(Color.FromArgb(238, 255, 255, 255));
        background.Freeze();
        context.DrawRoundedRectangle(background, null,
            new Rect(left - 2.5, y - formatted.Height / 2 - 1,
                formatted.Width + 5, formatted.Height + 2), 3, 3);
        context.DrawText(formatted, new Point(left, y - formatted.Height / 2));
    }

    private static void DrawText(DrawingContext context, string text, double size,
        FontWeight weight, Brush brush, Point anchor, TextAlignment alignment, double dpi,
        Typeface? typeface = null)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight, typeface ?? UiTypeface, size, brush, dpi);
        double x = alignment switch
        {
            TextAlignment.Center => anchor.X - formatted.Width / 2,
            TextAlignment.Right => anchor.X - formatted.Width,
            _ => anchor.X
        };
        context.DrawText(formatted, new Point(x, anchor.Y - formatted.Height / 2));
    }

    private static SolidColorBrush Brush(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
