namespace MathNote.Domain;

public sealed record GeometryIntersectionCandidate(double X, double Y, int Branch);

/// <summary>Finds finite intersections without any renderer or screen-type dependency.</summary>
public static class GeometryIntersectionService
{
    private const double Epsilon = 0.000001;

    public static IReadOnlyList<GeometryIntersectionCandidate> Find(
        NoteDocument document, GeometryItem first, GeometryItem second)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var result = new List<GeometryIntersectionCandidate>();
        bool firstLine = IsLineLike(first), secondLine = IsLineLike(second);
        bool firstCircle = IsCircle(first), secondCircle = IsCircle(second);

        if (firstLine && secondLine)
        {
            var one = Endpoints(document, first);
            var two = Endpoints(document, second);
            double rx = one.Second.X - one.First.X;
            double ry = one.Second.Y - one.First.Y;
            double sx = two.Second.X - two.First.X;
            double sy = two.Second.Y - two.First.Y;
            double denominator = rx * sy - ry * sx;
            if (System.Math.Abs(denominator) < Epsilon) return result;
            double ox = two.First.X - one.First.X;
            double oy = two.First.Y - one.First.Y;
            double t = (ox * sy - oy * sx) / denominator;
            double u = (ox * ry - oy * rx) / denominator;
            if (AcceptLineParameter(first, t) && AcceptLineParameter(second, u))
                result.Add(new GeometryIntersectionCandidate(
                    one.First.X + t * rx, one.First.Y + t * ry, 0));
            return result;
        }

        if ((firstLine && secondCircle) || (secondLine && firstCircle))
        {
            GeometryItem line = firstLine ? first : second;
            GeometryItem circle = firstLine ? second : first;
            var linePoints = Endpoints(document, line);
            var circlePoints = Endpoints(document, circle);
            double dx = linePoints.Second.X - linePoints.First.X;
            double dy = linePoints.Second.Y - linePoints.First.Y;
            double fx = linePoints.First.X - circlePoints.First.X;
            double fy = linePoints.First.Y - circlePoints.First.Y;
            double qa = dx * dx + dy * dy;
            if (qa < Epsilon) return result;
            double qb = 2 * (fx * dx + fy * dy);
            double radiusX = circlePoints.Second.X - circlePoints.First.X;
            double radiusY = circlePoints.Second.Y - circlePoints.First.Y;
            double qc = fx * fx + fy * fy - radiusX * radiusX - radiusY * radiusY;
            double discriminant = qb * qb - 4 * qa * qc;
            if (discriminant < -Epsilon) return result;
            double root = System.Math.Sqrt(System.Math.Max(0, discriminant));
            double[] parameters = [(-qb - root) / (2 * qa), (-qb + root) / (2 * qa)];
            for (int branch = 0; branch < parameters.Length; branch++)
            {
                double parameter = parameters[branch];
                double x = linePoints.First.X + parameter * dx;
                double y = linePoints.First.Y + parameter * dy;
                if (AcceptLineParameter(line, parameter) &&
                    !result.Any(candidate => SquaredDistance(candidate.X, candidate.Y, x, y) < Epsilon))
                    result.Add(new GeometryIntersectionCandidate(x, y, branch));
            }
            return result;
        }

        if (!firstCircle || !secondCircle) return result;
        var firstPoints = Endpoints(document, first);
        var secondPoints = Endpoints(document, second);
        double centerX = secondPoints.First.X - firstPoints.First.X;
        double centerY = secondPoints.First.Y - firstPoints.First.Y;
        double distance = System.Math.Sqrt(centerX * centerX + centerY * centerY);
        double firstRadius = Distance(firstPoints.First, firstPoints.Second);
        double secondRadius = Distance(secondPoints.First, secondPoints.Second);
        if (distance < Epsilon || distance > firstRadius + secondRadius + Epsilon ||
            distance < System.Math.Abs(firstRadius - secondRadius) - Epsilon) return result;
        double along = (firstRadius * firstRadius - secondRadius * secondRadius +
            distance * distance) / (2 * distance);
        double heightSquared = firstRadius * firstRadius - along * along;
        if (heightSquared < -Epsilon) return result;
        double basisX = firstPoints.First.X + centerX * along / distance;
        double basisY = firstPoints.First.Y + centerY * along / distance;
        double height = System.Math.Sqrt(System.Math.Max(0, heightSquared));
        double offsetX = -centerY * height / distance;
        double offsetY = centerX * height / distance;
        result.Add(new GeometryIntersectionCandidate(basisX - offsetX, basisY - offsetY, 0));
        if (height > Epsilon)
            result.Add(new GeometryIntersectionCandidate(basisX + offsetX, basisY + offsetY, 1));
        return result;
    }

    public static bool Supports(GeometryItem item) => IsLineLike(item) || IsCircle(item);

    private static bool IsLineLike(GeometryItem item) =>
        item.Kind is GeometryKind.Segment or GeometryKind.Line or GeometryKind.Ray or GeometryKind.Vector &&
        item.PointIds.Count >= 2;

    private static bool IsCircle(GeometryItem item) =>
        item.Kind == GeometryKind.Circle && item.PointIds.Count >= 2;

    private static bool AcceptLineParameter(GeometryItem item, double value) => item.Kind switch
    {
        GeometryKind.Segment or GeometryKind.Vector => value >= -0.0001 && value <= 1.0001,
        GeometryKind.Ray => value >= -0.0001,
        _ => true
    };

    private static ((double X, double Y) First, (double X, double Y) Second) Endpoints(
        NoteDocument document, GeometryItem item)
    {
        if (item.PointIds.Count < 2) throw new InvalidDataException("The object needs two points.");
        return (GeometryEngine.Resolve(document, item.PointIds[0]),
            GeometryEngine.Resolve(document, item.PointIds[1]));
    }

    private static double Distance((double X, double Y) first, (double X, double Y) second) =>
        System.Math.Sqrt(SquaredDistance(first.X, first.Y, second.X, second.Y));

    private static double SquaredDistance(double firstX, double firstY, double secondX, double secondY)
    {
        double dx = secondX - firstX;
        double dy = secondY - firstY;
        return dx * dx + dy * dy;
    }
}
