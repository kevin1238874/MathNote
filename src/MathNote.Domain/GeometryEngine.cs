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
            if (vertex.Kind != GeometryPointKind.Midpoint || vertex.Parents.Count != 2)
                return (vertex.X, vertex.Y);

            var a = Resolve(document, vertex.Parents[0], visiting);
            var b = Resolve(document, vertex.Parents[1], visiting);
            return ((a.X + b.X) / 2, (a.Y + b.Y) / 2);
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
}
