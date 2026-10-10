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
            return (vertex.X, vertex.Y);
        }
        finally { visiting.Remove(vertexId); }
    }

    public static string NextLabel(NoteDocument document)
    {
        var used = document.Points.Select(p => p.Label)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < 5000; i++)
        {
            string label = i < 26 ? ((char)('A' + i)).ToString()
                : $"{(char)('A' + i % 26)}{i / 26}";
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
        document.Geometry.RemoveAll(item =>
            (item.PointIds ?? new List<Guid>()).Any(deleted.Contains));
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
