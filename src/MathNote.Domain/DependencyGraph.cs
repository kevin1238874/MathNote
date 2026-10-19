namespace MathNote.Domain;

public readonly record struct DependencyNodeId(string Kind, Guid Id)
{
    public override string ToString() => $"{Kind}:{Id:N}";
}

/// <summary>Immutable reverse-indexed DAG used for dirty propagation and ordered recomputation.</summary>
public sealed class DependencyGraph
{
    private readonly Dictionary<DependencyNodeId, HashSet<DependencyNodeId>> _parents;
    private readonly Dictionary<DependencyNodeId, HashSet<DependencyNodeId>> _dependents;

    public DependencyGraph(IEnumerable<(DependencyNodeId Node, IEnumerable<DependencyNodeId> Parents)> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        _parents = new();
        _dependents = new();
        foreach (var (node, parents) in nodes)
        {
            _parents.TryAdd(node, []);
            _dependents.TryAdd(node, []);
            foreach (DependencyNodeId parent in parents.Distinct())
            {
                _parents[node].Add(parent);
                _parents.TryAdd(parent, []);
                _dependents.TryAdd(parent, []);
                _dependents[parent].Add(node);
            }
        }
        _ = TopologicalOrder(_parents.Keys);
    }

    public IReadOnlyCollection<DependencyNodeId> Nodes => _parents.Keys;

    public IReadOnlyList<DependencyNodeId> Descendants(IEnumerable<DependencyNodeId> changed)
    {
        var visited = new HashSet<DependencyNodeId>();
        var queue = new Queue<DependencyNodeId>(changed.Where(_parents.ContainsKey));
        while (queue.TryDequeue(out DependencyNodeId node))
        {
            if (!visited.Add(node)) continue;
            if (_dependents.TryGetValue(node, out var children))
                foreach (DependencyNodeId child in children) queue.Enqueue(child);
        }
        return TopologicalOrder(visited);
    }

    public IReadOnlyList<DependencyNodeId> TopologicalOrder(IEnumerable<DependencyNodeId> subset)
    {
        var selected = subset.ToHashSet();
        var state = new Dictionary<DependencyNodeId, byte>();
        var result = new List<DependencyNodeId>(selected.Count);
        void Visit(DependencyNodeId node)
        {
            if (!selected.Contains(node)) return;
            if (state.TryGetValue(node, out byte status))
            {
                if (status == 1)
                    throw new InvalidDataException($"Dependency cycle detected at {node}.");
                if (status == 2) return;
            }
            state[node] = 1;
            if (_parents.TryGetValue(node, out var parents))
                foreach (DependencyNodeId parent in parents) Visit(parent);
            state[node] = 2;
            result.Add(node);
        }
        foreach (DependencyNodeId node in selected.OrderBy(value => value.Kind).ThenBy(value => value.Id))
            Visit(node);
        return result;
    }

    public static DependencyGraph FromDocument(NoteDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var nodes = new List<(DependencyNodeId, IEnumerable<DependencyNodeId>)>();
        DependencyNodeId Point(Guid id) => new("point", id);
        DependencyNodeId Geometry(Guid id) => new("geometry", id);
        DependencyNodeId Expression(Guid id) => new("expression", id);
        foreach (GeometryPoint point in document.Points ?? [])
            nodes.Add((Point(point.Id), (point.Parents ?? []).Select(Point)));
        foreach (GeometryItem item in document.Geometry ?? [])
        {
            IEnumerable<DependencyNodeId> parents = (item.PointIds ?? []).Select(Point);
            if (item.OwnerId is Guid owner) parents = parents.Append(Geometry(owner));
            nodes.Add((Geometry(item.Id), parents));
        }
        foreach (GraphWidget graph in document.Graphs ?? [])
            foreach (GraphExpression expression in graph.Expressions ?? [])
            {
                var parents = new List<DependencyNodeId>();
                if (expression.SourceExpressionId is Guid source) parents.Add(Expression(source));
                if (expression.InnerExpressionId is Guid inner) parents.Add(Expression(inner));
                nodes.Add((Expression(expression.Id), parents));
            }
        foreach (TextWidget text in document.TextWidgets ?? [])
            if (text.VariationTable is { } variation)
                nodes.Add((new DependencyNodeId("text", text.Id),
                    [new DependencyNodeId("graph", variation.GraphId), Expression(variation.ExpressionId)]));
        return new DependencyGraph(nodes);
    }
}
