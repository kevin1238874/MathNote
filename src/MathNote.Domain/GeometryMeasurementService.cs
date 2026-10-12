namespace MathNote.Domain;

/// <summary>Computes measurements from resolved model coordinates.</summary>
public static class GeometryMeasurementService
{
    public static double Measure(NoteDocument document, GeometryItem measurement)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(measurement);
        var points = measurement.PointIds
            .Select(id => GeometryEngine.Resolve(document, id)).ToList();
        return measurement.Expression switch
        {
            "Distance" when points.Count >= 2 => PolylineLength(points, false),
            "DistanceClosed" when points.Count >= 2 => PolylineLength(points, true),
            "DistanceCircle" when points.Count >= 2 =>
                2 * System.Math.PI * Distance(points[0], points[1]),
            "Radius" when points.Count >= 2 => Distance(points[0], points[1]),
            "Area" when points.Count >= 3 => PolygonArea(points),
            "AreaCircle" when points.Count >= 2 =>
                System.Math.PI * System.Math.Pow(Distance(points[0], points[1]), 2),
            "Slope" when points.Count >= 2 => Slope(points[0], points[1]),
            _ => throw new InvalidDataException(
                $"Unsupported measurement '{measurement.Expression}' for {points.Count} point(s).")
        };
    }

    public static double AngleDegrees(NoteDocument document, GeometryItem angle)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(angle);
        if (angle.PointIds.Count < 3) throw new InvalidDataException("An angle needs three points.");
        var first = GeometryEngine.Resolve(document, angle.PointIds[0]);
        var vertex = GeometryEngine.Resolve(document, angle.PointIds[1]);
        var third = GeometryEngine.Resolve(document, angle.PointIds[2]);
        double firstX = first.X - vertex.X, firstY = first.Y - vertex.Y;
        double secondX = third.X - vertex.X, secondY = third.Y - vertex.Y;
        double firstLength = System.Math.Sqrt(firstX * firstX + firstY * firstY);
        double secondLength = System.Math.Sqrt(secondX * secondX + secondY * secondY);
        if (firstLength < 0.000001 || secondLength < 0.000001)
            throw new InvalidDataException("An angle needs three distinct positions.");
        double dot = (firstX * secondX + firstY * secondY) / (firstLength * secondLength);
        return System.Math.Acos(System.Math.Clamp(dot, -1, 1)) * 180 / System.Math.PI;
    }

    private static double PolylineLength(IReadOnlyList<(double X, double Y)> points, bool close)
    {
        double length = 0;
        for (int index = 1; index < points.Count; index++)
            length += Distance(points[index - 1], points[index]);
        if (close && points.Count > 2) length += Distance(points[^1], points[0]);
        return length;
    }

    private static double PolygonArea(IReadOnlyList<(double X, double Y)> points)
    {
        double sum = 0;
        for (int index = 0; index < points.Count; index++)
            sum += points[index].X * points[(index + 1) % points.Count].Y -
                points[(index + 1) % points.Count].X * points[index].Y;
        return System.Math.Abs(sum) / 2;
    }

    private static double Slope((double X, double Y) first, (double X, double Y) second)
    {
        double deltaX = second.X - first.X;
        if (System.Math.Abs(deltaX) < 0.000001) return double.PositiveInfinity;
        return (second.Y - first.Y) / deltaX;
    }

    private static double Distance((double X, double Y) first, (double X, double Y) second)
    {
        double dx = second.X - first.X;
        double dy = second.Y - first.Y;
        return System.Math.Sqrt(dx * dx + dy * dy);
    }
}
