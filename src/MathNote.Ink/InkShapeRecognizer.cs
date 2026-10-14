using System.Windows;
using System.Windows.Ink;

namespace MathNote.Ink;

public enum RecognizedInkShapeKind { Line, Circle, Triangle, Rectangle }

public sealed record RecognizedInkShape(
    RecognizedInkShapeKind Kind,
    double Confidence,
    Rect Bounds,
    IReadOnlyList<Point> Vertices,
    Point Center,
    double Radius);

/// <summary>
/// Small deterministic recognizer for intentional, selected pen strokes. It is
/// deliberately conservative: low-confidence scribbles stay as ink.
/// </summary>
public static class InkShapeRecognizer
{
    public static RecognizedInkShape? Recognize(StrokeCollection strokes)
    {
        if (strokes is null || strokes.Count == 0) return null;
        var points = strokes.SelectMany(stroke => stroke.StylusPoints)
            .Select(point => new Point(point.X, point.Y)).ToList();
        if (points.Count < 4) return null;
        Rect bounds = BoundsOf(points);
        double diagonal = new Vector(bounds.Width, bounds.Height).Length;
        if (diagonal < 12) return null;

        if (strokes.Count == 1)
        {
            double path = PathLength(points);
            double direct = Distance(points[0], points[^1]);
            double lineDeviation = MaximumLineDeviation(points, points[0], points[^1]);
            if (direct / System.Math.Max(path, 1) > 0.88 && lineDeviation / diagonal < 0.07)
            {
                double confidence = Clamp01(1 - lineDeviation / (diagonal * 0.12));
                return new(RecognizedInkShapeKind.Line, confidence, bounds,
                    [points[0], points[^1]], bounds.Location, 0);
            }
        }

        bool closed = strokes.Count > 1 || Distance(points[0], points[^1]) <= System.Math.Max(20, diagonal * 0.22);
        if (!closed) return null;

        Point center = new(points.Average(point => point.X), points.Average(point => point.Y));
        var radii = points.Select(point => Distance(point, center)).ToList();
        double meanRadius = radii.Average();
        double radialDeviation = System.Math.Sqrt(radii.Average(radius =>
            (radius - meanRadius) * (radius - meanRadius))) / System.Math.Max(meanRadius, 1);
        double aspect = System.Math.Min(bounds.Width, bounds.Height) /
                        System.Math.Max(bounds.Width, bounds.Height);
        if (radialDeviation < 0.18 && aspect > 0.68)
        {
            double confidence = Clamp01(1 - radialDeviation / 0.25) * (0.65 + 0.35 * aspect);
            return new(RecognizedInkShapeKind.Circle, confidence, bounds, Array.Empty<Point>(),
                center, meanRadius);
        }

        List<Point> outline = strokes.Count == 1
            ? SimplifyClosed(points, diagonal * 0.055)
            : SimplifyHull(ConvexHull(points), diagonal * 0.045);
        outline = MergeNearCollinear(outline, 0.16);
        if (outline.Count == 3)
        {
            double confidence = PolygonConfidence(points, outline, diagonal);
            return confidence < 0.52 ? null : new(RecognizedInkShapeKind.Triangle,
                confidence, bounds, outline, center, 0);
        }
        if (outline.Count == 4)
        {
            double rightAngles = outline.Select((point, index) => RightAngleScore(
                outline[(index + outline.Count - 1) % outline.Count], point,
                outline[(index + 1) % outline.Count])).Average();
            double confidence = 0.55 * PolygonConfidence(points, outline, diagonal) + 0.45 * rightAngles;
            return confidence < 0.5 ? null : new(RecognizedInkShapeKind.Rectangle,
                confidence, bounds, outline, center, 0);
        }
        return null;
    }

    private static Rect BoundsOf(IReadOnlyList<Point> points)
    {
        double left = points.Min(point => point.X), right = points.Max(point => point.X);
        double top = points.Min(point => point.Y), bottom = points.Max(point => point.Y);
        return new Rect(left, top, System.Math.Max(0.1, right - left), System.Math.Max(0.1, bottom - top));
    }

    private static double PathLength(IReadOnlyList<Point> points)
    {
        double length = 0;
        for (int index = 1; index < points.Count; index++) length += Distance(points[index - 1], points[index]);
        return length;
    }

    private static double MaximumLineDeviation(IEnumerable<Point> points, Point first, Point second)
        => points.Max(point => DistanceToLine(point, first, second));

    private static double DistanceToLine(Point point, Point first, Point second)
    {
        Vector line = second - first;
        if (line.LengthSquared < 0.001) return Distance(point, first);
        double t = Vector.Multiply(point - first, line) / line.LengthSquared;
        Point projection = first + line * t;
        return Distance(point, projection);
    }

    private static List<Point> SimplifyClosed(IReadOnlyList<Point> source, double tolerance)
    {
        var points = source.ToList();
        if (Distance(points[0], points[^1]) > tolerance) points.Add(points[0]);
        int farthest = 0;
        for (int index = 1; index < points.Count - 1; index++)
            if (Distance(points[index], points[0]) > Distance(points[farthest], points[0])) farthest = index;
        var rotated = points.Skip(farthest).Concat(points.Take(farthest + 1)).ToList();
        var simplified = SimplifyOpen(rotated, tolerance);
        if (simplified.Count > 1 && Distance(simplified[0], simplified[^1]) <= tolerance * 1.5)
            simplified.RemoveAt(simplified.Count - 1);
        return simplified;
    }

    private static List<Point> SimplifyOpen(IReadOnlyList<Point> points, double tolerance)
    {
        if (points.Count <= 2) return points.ToList();
        double max = 0; int split = 0;
        for (int index = 1; index < points.Count - 1; index++)
        {
            double distance = DistanceToLine(points[index], points[0], points[^1]);
            if (distance > max) { max = distance; split = index; }
        }
        if (max <= tolerance) return [points[0], points[^1]];
        List<Point> left = SimplifyOpen(points.Take(split + 1).ToList(), tolerance);
        List<Point> right = SimplifyOpen(points.Skip(split).ToList(), tolerance);
        left.RemoveAt(left.Count - 1); left.AddRange(right); return left;
    }

    private static List<Point> ConvexHull(IEnumerable<Point> source)
    {
        var points = source.Distinct().OrderBy(point => point.X).ThenBy(point => point.Y).ToList();
        if (points.Count <= 3) return points;
        static double Cross(Point o, Point a, Point b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        var lower = new List<Point>();
        foreach (Point point in points)
        {
            while (lower.Count >= 2 && Cross(lower[^2], lower[^1], point) <= 0) lower.RemoveAt(lower.Count - 1);
            lower.Add(point);
        }
        var upper = new List<Point>();
        for (int index = points.Count - 1; index >= 0; index--)
        {
            Point point = points[index];
            while (upper.Count >= 2 && Cross(upper[^2], upper[^1], point) <= 0) upper.RemoveAt(upper.Count - 1);
            upper.Add(point);
        }
        lower.RemoveAt(lower.Count - 1); upper.RemoveAt(upper.Count - 1); lower.AddRange(upper);
        return lower;
    }

    private static List<Point> SimplifyHull(List<Point> hull, double tolerance)
    {
        if (hull.Count <= 4) return hull;
        var closed = hull.Append(hull[0]).ToList();
        return SimplifyClosed(closed, tolerance);
    }

    private static List<Point> MergeNearCollinear(List<Point> points, double threshold)
    {
        bool changed = true;
        while (changed && points.Count > 3)
        {
            changed = false;
            for (int index = 0; index < points.Count; index++)
            {
                Point previous = points[(index + points.Count - 1) % points.Count];
                Point current = points[index];
                Point next = points[(index + 1) % points.Count];
                Vector a = previous - current, b = next - current;
                if (a.Length < 1 || b.Length < 1) { points.RemoveAt(index); changed = true; break; }
                double sine = System.Math.Abs(a.X * b.Y - a.Y * b.X) / (a.Length * b.Length);
                if (sine < threshold) { points.RemoveAt(index); changed = true; break; }
            }
        }
        return points;
    }

    private static double PolygonConfidence(IReadOnlyList<Point> samples, IReadOnlyList<Point> vertices, double diagonal)
    {
        double average = samples.Average(point => Enumerable.Range(0, vertices.Count)
            .Min(index => DistanceToLine(point, vertices[index], vertices[(index + 1) % vertices.Count])));
        return Clamp01(1 - average / System.Math.Max(diagonal * 0.14, 1));
    }

    private static double RightAngleScore(Point previous, Point current, Point next)
    {
        Vector a = previous - current, b = next - current;
        if (a.Length < 1 || b.Length < 1) return 0;
        double cosine = System.Math.Abs(Vector.Multiply(a, b) / (a.Length * b.Length));
        return Clamp01(1 - cosine / 0.45);
    }

    private static double Distance(Point first, Point second) => (first - second).Length;
    private static double Clamp01(double value) => System.Math.Clamp(value, 0, 1);
}
