namespace MathNote.Domain;

/// <summary>
/// Deterministic shared-point dependency core. No WPF types or UI assumptions.
/// UI geometry and persistence both use the same stable Guid-based graph.
/// </summary>
public static class GeometryEngine
{
    public static (double X, double Y) Resolve(NoteDocument document, Guid vertexId) =>
        Resolve(document, vertexId, new HashSet<Guid>());

    private static (double X, double Y) Resolve(
        NoteDocument document, Guid vertexId, HashSet<Guid> visiting)
    {
        GeometryPoint? vertex = document.Points.FirstOrDefault(p => p.Id == vertexId);
        if (vertex is null) throw new ArgumentException("Unknown geometry point.", nameof(vertexId));
        if (!visiting.Add(vertexId))
            throw new InvalidDataException("Cycle in dependent geometry points.");

        try
        {
            if (vertex.Kind == GeometryPointKind.Midpoint && vertex.Parents.Count == 2)
            {
                var a = Resolve(document, vertex.Parents[0], visiting);
                var b = Resolve(document, vertex.Parents[1], visiting);
                return ((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            }
            if (vertex.Kind == GeometryPointKind.Centroid && vertex.Parents.Count >= 3)
            {
                var positions = vertex.Parents.Select(id => Resolve(document, id, visiting)).ToList();
                return (positions.Average(p => p.X), positions.Average(p => p.Y));
            }
            if (vertex.Kind == GeometryPointKind.Circumcenter && vertex.Parents.Count == 3)
            {
                var a = Resolve(document, vertex.Parents[0], visiting);
                var b = Resolve(document, vertex.Parents[1], visiting);
                var c = Resolve(document, vertex.Parents[2], visiting);
                double d = 2 * (a.X * (b.Y - c.Y) + b.X * (c.Y - a.Y) + c.X * (a.Y - b.Y));
                if (System.Math.Abs(d) < 0.000001)
                    throw new InvalidDataException("A circle cannot pass through three collinear points.");
                double a2 = a.X * a.X + a.Y * a.Y;
                double b2 = b.X * b.X + b.Y * b.Y;
                double c2 = c.X * c.X + c.Y * c.Y;
                return (
                    (a2 * (b.Y - c.Y) + b2 * (c.Y - a.Y) + c2 * (a.Y - b.Y)) / d,
                    (a2 * (c.X - b.X) + b2 * (a.X - c.X) + c2 * (b.X - a.X)) / d);
            }
            if (vertex.Kind == GeometryPointKind.Intersection && vertex.Parents.Count == 4)
            {
                var a = Resolve(document, vertex.Parents[0], visiting);
                var b = Resolve(document, vertex.Parents[1], visiting);
                var c = Resolve(document, vertex.Parents[2], visiting);
                var d = Resolve(document, vertex.Parents[3], visiting);
                double abX = b.X - a.X, abY = b.Y - a.Y;
                double cdX = d.X - c.X, cdY = d.Y - c.Y;
                double denominator = abX * cdY - abY * cdX;
                if (System.Math.Abs(denominator) < 0.000001)
                    throw new InvalidDataException("Parallel lines do not have a finite intersection.");
                double t = ((c.X - a.X) * cdY - (c.Y - a.Y) * cdX) / denominator;
                return (a.X + t * abX, a.Y + t * abY);
            }
            if (vertex.Kind == GeometryPointKind.LineCircleIntersection && vertex.Parents.Count == 4)
            {
                var a = Resolve(document, vertex.Parents[0], visiting);
                var b = Resolve(document, vertex.Parents[1], visiting);
                var center = Resolve(document, vertex.Parents[2], visiting);
                var radiusPoint = Resolve(document, vertex.Parents[3], visiting);
                double dx = b.X - a.X, dy = b.Y - a.Y;
                double fx = a.X - center.X, fy = a.Y - center.Y;
                double radiusX = radiusPoint.X - center.X;
                double radiusY = radiusPoint.Y - center.Y;
                double qa = dx * dx + dy * dy;
                if (qa < 0.000001)
                    throw new InvalidDataException("A line needs two distinct points.");
                double qb = 2 * (fx * dx + fy * dy);
                double qc = fx * fx + fy * fy - radiusX * radiusX - radiusY * radiusY;
                double discriminant = qb * qb - 4 * qa * qc;
                if (discriminant < -0.000001)
                    throw new InvalidDataException("The line and circle do not intersect.");
                double root = System.Math.Sqrt(System.Math.Max(0, discriminant));
                double first = (-qb - root) / (2 * qa);
                double second = (-qb + root) / (2 * qa);
                double t = vertex.Parameter1 < 0.5 ? first : second;
                return (a.X + t * dx, a.Y + t * dy);
            }
            if (vertex.Kind == GeometryPointKind.CircleCircleIntersection && vertex.Parents.Count == 4)
            {
                var firstCenter = Resolve(document, vertex.Parents[0], visiting);
                var firstRadiusPoint = Resolve(document, vertex.Parents[1], visiting);
                var secondCenter = Resolve(document, vertex.Parents[2], visiting);
                var secondRadiusPoint = Resolve(document, vertex.Parents[3], visiting);
                double dx = secondCenter.X - firstCenter.X;
                double dy = secondCenter.Y - firstCenter.Y;
                double distance = System.Math.Sqrt(dx * dx + dy * dy);
                double firstRadius = System.Math.Sqrt(
                    System.Math.Pow(firstRadiusPoint.X - firstCenter.X, 2) +
                    System.Math.Pow(firstRadiusPoint.Y - firstCenter.Y, 2));
                double secondRadius = System.Math.Sqrt(
                    System.Math.Pow(secondRadiusPoint.X - secondCenter.X, 2) +
                    System.Math.Pow(secondRadiusPoint.Y - secondCenter.Y, 2));
                if (distance < 0.000001)
                    throw new InvalidDataException("Concentric circles do not have a unique intersection.");
                if (distance > firstRadius + secondRadius + 0.000001 ||
                    distance < System.Math.Abs(firstRadius - secondRadius) - 0.000001)
                    throw new InvalidDataException("The circles do not intersect.");
                double along = (firstRadius * firstRadius - secondRadius * secondRadius +
                    distance * distance) / (2 * distance);
                double heightSquared = firstRadius * firstRadius - along * along;
                if (heightSquared < -0.000001)
                    throw new InvalidDataException("The circles do not intersect.");
                double height = System.Math.Sqrt(System.Math.Max(0, heightSquared));
                double baseX = firstCenter.X + along * dx / distance;
                double baseY = firstCenter.Y + along * dy / distance;
                double sign = vertex.Parameter1 < 0.5 ? -1 : 1;
                return (baseX + sign * -dy * height / distance,
                    baseY + sign * dx * height / distance);
            }
            if (vertex.Kind is GeometryPointKind.ParallelHelper or GeometryPointKind.PerpendicularHelper &&
                vertex.Parents.Count == 3)
            {
                var through = Resolve(document, vertex.Parents[0], visiting);
                var a = Resolve(document, vertex.Parents[1], visiting);
                var b = Resolve(document, vertex.Parents[2], visiting);
                double dx = b.X - a.X, dy = b.Y - a.Y;
                if (dx * dx + dy * dy < 0.000001)
                    throw new InvalidDataException("A direction needs two distinct points.");
                return vertex.Kind == GeometryPointKind.ParallelHelper
                    ? (through.X + dx, through.Y + dy)
                    : (through.X - dy, through.Y + dx);
            }
            if (vertex.Kind == GeometryPointKind.PointOnLine && vertex.Parents.Count == 2)
            {
                var a = Resolve(document, vertex.Parents[0], visiting);
                var b = Resolve(document, vertex.Parents[1], visiting);
                return (a.X + vertex.Parameter1 * (b.X - a.X),
                    a.Y + vertex.Parameter1 * (b.Y - a.Y));
            }
            if (vertex.Kind == GeometryPointKind.PointOnCircle && vertex.Parents.Count == 2)
            {
                var center = Resolve(document, vertex.Parents[0], visiting);
                var radiusPoint = Resolve(document, vertex.Parents[1], visiting);
                double radius = System.Math.Sqrt(
                    System.Math.Pow(radiusPoint.X - center.X, 2) +
                    System.Math.Pow(radiusPoint.Y - center.Y, 2));
                return (center.X + radius * System.Math.Cos(vertex.Parameter1),
                    center.Y + radius * System.Math.Sin(vertex.Parameter1));
            }
            if (vertex.Kind == GeometryPointKind.AngleBisectorHelper && vertex.Parents.Count == 3)
            {
                var a = Resolve(document, vertex.Parents[0], visiting);
                var vertexPoint = Resolve(document, vertex.Parents[1], visiting);
                var c = Resolve(document, vertex.Parents[2], visiting);
                double ax = a.X - vertexPoint.X, ay = a.Y - vertexPoint.Y;
                double cx = c.X - vertexPoint.X, cy = c.Y - vertexPoint.Y;
                double al = System.Math.Sqrt(ax * ax + ay * ay);
                double cl = System.Math.Sqrt(cx * cx + cy * cy);
                if (al < 0.000001 || cl < 0.000001)
                    throw new InvalidDataException("An angle needs three distinct points.");
                double dx = ax / al + cx / cl, dy = ay / al + cy / cl;
                if (dx * dx + dy * dy < 0.000001)
                    throw new InvalidDataException("A straight angle has no unique internal bisector.");
                return (vertexPoint.X + dx, vertexPoint.Y + dy);
            }
            if (vertex.Kind == GeometryPointKind.RegularPolygonVertex && vertex.Parents.Count == 2)
            {
                var a = Resolve(document, vertex.Parents[0], visiting);
                var b = Resolve(document, vertex.Parents[1], visiting);
                double dx = b.X - a.X, dy = b.Y - a.Y;
                int index = System.Math.Max(2, (int)System.Math.Round(vertex.Parameter1));
                int count = System.Math.Max(3, (int)System.Math.Round(vertex.Parameter2));
                double x = a.X, y = a.Y;
                for (int edge = 0; edge < index; edge++)
                {
                    double angle = 2 * System.Math.PI * edge / count;
                    x += dx * System.Math.Cos(angle) - dy * System.Math.Sin(angle);
                    y += dx * System.Math.Sin(angle) + dy * System.Math.Cos(angle);
                }
                return (x, y);
            }
            if (vertex.Kind == GeometryPointKind.FixedOffset && vertex.Parents.Count == 1)
            {
                var parent = Resolve(document, vertex.Parents[0], visiting);
                return (parent.X + vertex.Parameter1, parent.Y + vertex.Parameter2);
            }
            if (vertex.Kind == GeometryPointKind.CopyDistance && vertex.Parents.Count == 3)
            {
                var center = Resolve(document, vertex.Parents[0], visiting);
                var first = Resolve(document, vertex.Parents[1], visiting);
                var second = Resolve(document, vertex.Parents[2], visiting);
                double dx = second.X - first.X, dy = second.Y - first.Y;
                double distance = System.Math.Sqrt(dx * dx + dy * dy);
                if (distance < 0.000001)
                    throw new InvalidDataException("A compass radius needs two distinct points.");
                return (center.X + distance, center.Y);
            }
            if (vertex.Kind == GeometryPointKind.ReflectInLine && vertex.Parents.Count == 3)
            {
                var source = Resolve(document, vertex.Parents[0], visiting);
                var a = Resolve(document, vertex.Parents[1], visiting);
                var b = Resolve(document, vertex.Parents[2], visiting);
                double dx = b.X - a.X, dy = b.Y - a.Y;
                double denominator = dx * dx + dy * dy;
                if (denominator < 0.000001)
                    throw new InvalidDataException("A mirror line needs two distinct points.");
                double t = ((source.X - a.X) * dx + (source.Y - a.Y) * dy) / denominator;
                double px = a.X + t * dx, py = a.Y + t * dy;
                return (2 * px - source.X, 2 * py - source.Y);
            }
            if (vertex.Kind == GeometryPointKind.ReflectInPoint && vertex.Parents.Count == 2)
            {
                var source = Resolve(document, vertex.Parents[0], visiting);
                var center = Resolve(document, vertex.Parents[1], visiting);
                return (2 * center.X - source.X, 2 * center.Y - source.Y);
            }
            if (vertex.Kind == GeometryPointKind.TranslateByVector && vertex.Parents.Count == 3)
            {
                var source = Resolve(document, vertex.Parents[0], visiting);
                var vectorStart = Resolve(document, vertex.Parents[1], visiting);
                var vectorEnd = Resolve(document, vertex.Parents[2], visiting);
                return (source.X + vectorEnd.X - vectorStart.X,
                    source.Y + vectorEnd.Y - vectorStart.Y);
            }
            if (vertex.Kind == GeometryPointKind.RotateAroundPoint && vertex.Parents.Count == 2)
            {
                var source = Resolve(document, vertex.Parents[0], visiting);
                var center = Resolve(document, vertex.Parents[1], visiting);
                double cosine = System.Math.Cos(vertex.Parameter1);
                double sine = System.Math.Sin(vertex.Parameter1);
                double dx = source.X - center.X, dy = source.Y - center.Y;
                return (center.X + dx * cosine - dy * sine,
                    center.Y + dx * sine + dy * cosine);
            }
            if (vertex.Kind == GeometryPointKind.DilateFromPoint && vertex.Parents.Count == 2)
            {
                var source = Resolve(document, vertex.Parents[0], visiting);
                var center = Resolve(document, vertex.Parents[1], visiting);
                return (center.X + (source.X - center.X) * vertex.Parameter1,
                    center.Y + (source.Y - center.Y) * vertex.Parameter1);
            }
            if (vertex.Kind == GeometryPointKind.TangentPoint && vertex.Parents.Count == 3)
            {
                var source = Resolve(document, vertex.Parents[0], visiting);
                var center = Resolve(document, vertex.Parents[1], visiting);
                var radiusPoint = Resolve(document, vertex.Parents[2], visiting);
                double px = source.X - center.X, py = source.Y - center.Y;
                double distanceSquared = px * px + py * py;
                double rx = radiusPoint.X - center.X, ry = radiusPoint.Y - center.Y;
                double radiusSquared = rx * rx + ry * ry;
                if (radiusSquared < 0.000001 || distanceSquared < radiusSquared - 0.000001)
                    throw new InvalidDataException("A tangent point must be on or outside the circle.");
                double scale = radiusSquared / System.Math.Max(distanceSquared, 0.000001);
                double offset = System.Math.Sqrt(System.Math.Max(0,
                    radiusSquared * (distanceSquared - radiusSquared))) / System.Math.Max(distanceSquared, 0.000001);
                double sign = vertex.Parameter1 < 0.5 ? -1 : 1;
                return (center.X + scale * px + sign * offset * -py,
                    center.Y + scale * py + sign * offset * px);
            }
            if (vertex.Kind == GeometryPointKind.PolarFoot && vertex.Parents.Count == 3)
            {
                var source = Resolve(document, vertex.Parents[0], visiting);
                var center = Resolve(document, vertex.Parents[1], visiting);
                var radiusPoint = Resolve(document, vertex.Parents[2], visiting);
                double px = source.X - center.X, py = source.Y - center.Y;
                double distanceSquared = px * px + py * py;
                double rx = radiusPoint.X - center.X, ry = radiusPoint.Y - center.Y;
                double radiusSquared = rx * rx + ry * ry;
                if (distanceSquared < 0.000001)
                    return (center.X, center.Y);
                double scale = radiusSquared / distanceSquared;
                return (center.X + scale * px, center.Y + scale * py);
            }
            if (vertex.Kind is GeometryPointKind.BestFitAnchor or GeometryPointKind.BestFitDirection &&
                vertex.Parents.Count >= 2)
            {
                var samples = vertex.Parents.Select(id => Resolve(document, id, visiting)).ToList();
                double meanX = samples.Average(point => point.X);
                double meanY = samples.Average(point => point.Y);
                if (vertex.Kind == GeometryPointKind.BestFitAnchor) return (meanX, meanY);
                double variance = samples.Sum(point => (point.X - meanX) * (point.X - meanX));
                if (variance < 0.000001) return (meanX, meanY + 1);
                double covariance = samples.Sum(point => (point.X - meanX) * (point.Y - meanY));
                return (meanX + 1, meanY + covariance / variance);
            }
            if (vertex.Kind == GeometryPointKind.InvertInCircle && vertex.Parents.Count == 3)
            {
                var source = Resolve(document, vertex.Parents[0], visiting);
                var center = Resolve(document, vertex.Parents[1], visiting);
                var radiusPoint = Resolve(document, vertex.Parents[2], visiting);
                double dx = source.X - center.X, dy = source.Y - center.Y;
                double distanceSquared = dx * dx + dy * dy;
                double rx = radiusPoint.X - center.X, ry = radiusPoint.Y - center.Y;
                double radiusSquared = rx * rx + ry * ry;
                if (distanceSquared < 0.000001)
                    throw new InvalidDataException("The circle centre has no finite inverse.");
                double scale = radiusSquared / distanceSquared;
                return (center.X + scale * dx, center.Y + scale * dy);
            }
            if (vertex.Kind == GeometryPointKind.RectangleCorner && vertex.Parents.Count == 2)
            {
                var first = Resolve(document, vertex.Parents[0], visiting);
                var opposite = Resolve(document, vertex.Parents[1], visiting);
                return vertex.Parameter1 < 0.5
                    ? (opposite.X, first.Y)
                    : (first.X, opposite.Y);
            }
            return (vertex.X, vertex.Y);
        }
        finally { visiting.Remove(vertexId); }
    }

    /// <summary>
    /// Recomputes only the dirty point subgraph caused by the supplied source points.
    /// The reverse dependency walk and topological ordering keep interactive dragging
    /// proportional to the affected construction instead of the whole document.
    /// </summary>
    public static IReadOnlyList<Guid> RecomputeAffected(
        NoteDocument document, IEnumerable<Guid> changedPointIds)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(changedPointIds);
        var graph = DependencyGraph.FromDocument(document);
        var sourceNodes = changedPointIds.Distinct()
            .Select(id => new DependencyNodeId("point", id))
            .ToList();
        IReadOnlyList<DependencyNodeId> descendants = graph.Descendants(sourceNodes);
        IReadOnlyList<DependencyNodeId> ordered = graph.TopologicalOrder(descendants);
        var recomputed = new List<Guid>();
        foreach (DependencyNodeId node in ordered)
        {
            if (node.Kind != "point") continue;
            GeometryPoint? point = document.Points.FirstOrDefault(value => value.Id == node.Id);
            if (point is null || point.Kind == GeometryPointKind.Free) continue;
            var resolved = Resolve(document, point.Id);
            point.X = resolved.X;
            point.Y = resolved.Y;
            recomputed.Add(point.Id);
        }
        return recomputed;
    }

    public static string NextLabel(NoteDocument document)
    {
        var used = document.Points.Select(p => p.Label)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < 5000; i++)
        {
            string label = i < 26 ? ((char)('A' + i)).ToString()
                : $"{(char)('A' + (i - 26) % 26)}_{(i - 26) / 26 + 1}";
            if (!used.Contains(label)) return label;
        }
        throw new InvalidOperationException("Too many named points.");
    }

    /// <summary>
    /// Remove a point, every dependent point (transitively), and the figures
    /// referencing them. Unrelated free points and figures are preserved.
    /// </summary>
    public static bool DeletePoint(NoteDocument document, Guid id)
    {
        if (!document.Points.Any(p => p.Id == id)) return false;
        var deleted = new HashSet<Guid> { id };
        bool grew;
        do
        {
            int previous = deleted.Count;
            foreach (var point in document.Points)
                if ((point.Parents ?? new List<Guid>()).Any(deleted.Contains))
                    deleted.Add(point.Id);
            grew = deleted.Count > previous;
        } while (grew);
        document.Points.RemoveAll(p => deleted.Contains(p.Id));
        var deletedItems = document.Geometry
            .Where(item => (item.PointIds ?? new List<Guid>()).Any(deleted.Contains))
            .Select(item => item.Id).ToHashSet();
        do
        {
            int previous = deletedItems.Count;
            foreach (var item in document.Geometry)
                if (item.OwnerId is Guid ownerId && deletedItems.Contains(ownerId))
                    deletedItems.Add(item.Id);
            grew = deletedItems.Count > previous;
        } while (grew);
        document.Geometry.RemoveAll(item => deletedItems.Contains(item.Id));
        return true;
    }

    /// <summary>Resolve every movable free ancestor behind direct or dependent vertices.</summary>
    public static IReadOnlyList<GeometryPoint> FreeAncestors(
        NoteDocument document, IEnumerable<Guid> pointIds)
    {
        var result = new Dictionary<Guid, GeometryPoint>();
        var visited = new HashSet<Guid>();
        void Visit(Guid id)
        {
            if (!visited.Add(id)) return;
            var point = document.Points.FirstOrDefault(p => p.Id == id);
            if (point is null) return;
            if (point.Kind == GeometryPointKind.Free)
            {
                result[point.Id] = point;
                return;
            }
            foreach (Guid parent in point.Parents ?? new List<Guid>()) Visit(parent);
        }
        foreach (Guid id in pointIds) Visit(id);
        return result.Values.ToList();
    }
}
