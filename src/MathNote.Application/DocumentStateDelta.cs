using System.Text.Json;
using MathNote.Application.Commands;
using MathNote.Domain;

namespace MathNote.Application;

/// <summary>
/// Entity-level transition used by the desktop compatibility bridge while UI mutations are
/// progressively moved to explicit commands. Unchanged notebook entities are never retained.
/// </summary>
public sealed class DocumentStateDelta : IDocumentCommand
{
    private readonly ScalarState _before;
    private readonly ScalarState _after;
    private readonly EntityCollectionDelta<NotebookPage> _pages;
    private readonly EntityCollectionDelta<GeometryPoint> _points;
    private readonly EntityCollectionDelta<GeometryItem> _geometry;
    private readonly EntityCollectionDelta<GraphWidget> _graphs;
    private readonly EntityCollectionDelta<ThreeDWidget> _threeD;
    private readonly EntityCollectionDelta<StatisticsWidget> _statistics;
    private readonly EntityCollectionDelta<CasCell> _cas;
    private readonly EntityCollectionDelta<GeometryGroup> _groups;
    private readonly EntityCollectionDelta<TextWidget> _texts;
    private readonly EntityCollectionDelta<ImageWidget> _images;

    private DocumentStateDelta(GeometryDocumentState before, GeometryDocumentState after)
    {
        _before = ScalarState.From(before);
        _after = ScalarState.From(after);
        _pages = EntityCollectionDelta<NotebookPage>.Create(before.Pages, after.Pages, value => value.Id, value => value.Copy());
        _points = EntityCollectionDelta<GeometryPoint>.Create(before.Points, after.Points, value => value.Id, value => value.Copy());
        _geometry = EntityCollectionDelta<GeometryItem>.Create(before.Geometry, after.Geometry, value => value.Id, value => value.Copy());
        _graphs = EntityCollectionDelta<GraphWidget>.Create(before.Graphs, after.Graphs, value => value.Id, value => value.Copy());
        _threeD = EntityCollectionDelta<ThreeDWidget>.Create(before.ThreeDWorkspaces, after.ThreeDWorkspaces, value => value.Id, value => value.Copy());
        _statistics = EntityCollectionDelta<StatisticsWidget>.Create(before.StatisticsWorkspaces, after.StatisticsWorkspaces, value => value.Id, value => value.Copy());
        _cas = EntityCollectionDelta<CasCell>.Create(before.CasCells, after.CasCells, value => value.Id, value => value.Copy());
        _groups = EntityCollectionDelta<GeometryGroup>.Create(before.Groups, after.Groups, value => value.Id, value => value.Copy());
        _texts = EntityCollectionDelta<TextWidget>.Create(before.TextWidgets, after.TextWidgets, value => value.Id, value => value.Copy());
        _images = EntityCollectionDelta<ImageWidget>.Create(before.ImageWidgets, after.ImageWidgets, value => value.Id, value => value.Copy());
        EstimatedBytes = 256 + _pages.EstimatedBytes + _points.EstimatedBytes + _geometry.EstimatedBytes +
            _graphs.EstimatedBytes + _threeD.EstimatedBytes + _statistics.EstimatedBytes + _cas.EstimatedBytes +
            _groups.EstimatedBytes + _texts.EstimatedBytes + _images.EstimatedBytes;
    }

    public Guid CommandId { get; } = Guid.NewGuid();
    public string Name => "Notebook edit";
    public long ExpectedRevision => -1;
    public long EstimatedBytes { get; }
    public bool IsEmpty => _before == _after && _pages.IsEmpty && _points.IsEmpty &&
        _geometry.IsEmpty && _graphs.IsEmpty && _threeD.IsEmpty && _statistics.IsEmpty &&
        _cas.IsEmpty && _groups.IsEmpty && _texts.IsEmpty && _images.IsEmpty;

    public static DocumentStateDelta Create(GeometryDocumentState before, GeometryDocumentState after) =>
        new(before, after);

    public void Apply(NoteDocument document) => Apply(document, forward: true);
    public void Revert(NoteDocument document) => Apply(document, forward: false);

    private void Apply(NoteDocument document, bool forward)
    {
        ScalarState state = forward ? _after : _before;
        state.Apply(document);
        _pages.Apply(document.Pages, forward);
        _points.Apply(document.Points, forward);
        _geometry.Apply(document.Geometry, forward);
        _graphs.Apply(document.Graphs, forward);
        _threeD.Apply(document.ThreeDWorkspaces, forward);
        _statistics.Apply(document.StatisticsWorkspaces, forward);
        _cas.Apply(document.CasCells, forward);
        _groups.Apply(document.Groups, forward);
        _texts.Apply(document.TextWidgets, forward);
        _images.Apply(document.ImageWidgets, forward);
    }

    private sealed record ScalarState(
        string Title, int LayoutVersion, int PageCount, int PaperStyleVersion,
        PaperStyle PaperStyle, bool ShowGrid, int PageLayoutVersion)
    {
        public static ScalarState From(GeometryDocumentState value) => new(
            value.Title, value.LayoutVersion, value.PageCount, value.PaperStyleVersion,
            value.PaperStyle, value.ShowGrid, value.PageLayoutVersion);

        public void Apply(NoteDocument document)
        {
            document.Title = Title;
            document.LayoutVersion = LayoutVersion;
            document.PageCount = PageCount;
            document.PaperStyleVersion = PaperStyleVersion;
            document.PaperStyle = PaperStyle;
            document.ShowGrid = ShowGrid;
            document.PageLayoutVersion = PageLayoutVersion;
        }
    }
}

internal sealed class EntityCollectionDelta<T>
{
    private static readonly JsonSerializerOptions ComparisonOptions = new() { WriteIndented = false };
    private readonly Func<T, Guid> _id;
    private readonly Func<T, T> _copy;
    private readonly Dictionary<Guid, T> _beforeChanged;
    private readonly Dictionary<Guid, T> _afterChanged;
    private readonly Guid[] _beforeOrder;
    private readonly Guid[] _afterOrder;

    private EntityCollectionDelta(
        Func<T, Guid> id, Func<T, T> copy,
        Dictionary<Guid, T> beforeChanged, Dictionary<Guid, T> afterChanged,
        Guid[] beforeOrder, Guid[] afterOrder, long estimatedBytes)
    {
        _id = id;
        _copy = copy;
        _beforeChanged = beforeChanged;
        _afterChanged = afterChanged;
        _beforeOrder = beforeOrder;
        _afterOrder = afterOrder;
        EstimatedBytes = estimatedBytes;
    }

    public bool IsEmpty => _beforeChanged.Count == 0 && _afterChanged.Count == 0 &&
        _beforeOrder.AsSpan().SequenceEqual(_afterOrder);
    public long EstimatedBytes { get; }

    public static EntityCollectionDelta<T> Create(
        IReadOnlyList<T> before, IReadOnlyList<T> after, Func<T, Guid> id, Func<T, T> copy)
    {
        var beforeMap = before.ToDictionary(id);
        var afterMap = after.ToDictionary(id);
        var beforeChanged = new Dictionary<Guid, T>();
        var afterChanged = new Dictionary<Guid, T>();
        Guid[] beforeIds = before.Select(id).ToArray();
        Guid[] afterIds = after.Select(id).ToArray();
        bool orderChanged = !beforeIds.AsSpan().SequenceEqual(afterIds);
        long bytes = orderChanged ? (before.Count + after.Count) * 16L : 0;
        foreach (Guid key in beforeMap.Keys.Union(afterMap.Keys))
        {
            bool hasBefore = beforeMap.TryGetValue(key, out T? oldValue);
            bool hasAfter = afterMap.TryGetValue(key, out T? newValue);
            bool same = hasBefore && hasAfter &&
                JsonSerializer.SerializeToUtf8Bytes(oldValue, ComparisonOptions)
                    .AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(newValue, ComparisonOptions));
            if (same) continue;
            if (hasBefore)
            {
                T owned = copy(oldValue!);
                beforeChanged[key] = owned;
                bytes += JsonSerializer.SerializeToUtf8Bytes(owned, ComparisonOptions).Length;
            }
            if (hasAfter)
            {
                T owned = copy(newValue!);
                afterChanged[key] = owned;
                bytes += JsonSerializer.SerializeToUtf8Bytes(owned, ComparisonOptions).Length;
            }
        }
        return new EntityCollectionDelta<T>(id, copy, beforeChanged, afterChanged,
            orderChanged ? beforeIds : [], orderChanged ? afterIds : [], bytes);
    }

    public void Apply(List<T> target, bool forward)
    {
        Dictionary<Guid, T> sourceChanged = forward ? _beforeChanged : _afterChanged;
        Dictionary<Guid, T> destinationChanged = forward ? _afterChanged : _beforeChanged;
        Guid[] destinationOrder = forward ? _afterOrder : _beforeOrder;
        if (destinationOrder.Length == 0)
        {
            for (int index = target.Count - 1; index >= 0; index--)
            {
                Guid key = _id(target[index]);
                if (!sourceChanged.ContainsKey(key)) continue;
                if (destinationChanged.TryGetValue(key, out T? replacement))
                    target[index] = _copy(replacement);
                else
                    target.RemoveAt(index);
            }
            foreach (var pair in destinationChanged)
                if (!sourceChanged.ContainsKey(pair.Key)) target.Add(_copy(pair.Value));
            return;
        }
        var values = target.ToDictionary(_id, _copy);
        foreach (Guid key in sourceChanged.Keys) values.Remove(key);
        foreach (var pair in destinationChanged) values[pair.Key] = _copy(pair.Value);
        target.Clear();
        foreach (Guid key in destinationOrder)
            if (values.Remove(key, out T? value)) target.Add(value);
        foreach (T value in values.Values) target.Add(value);
    }
}
