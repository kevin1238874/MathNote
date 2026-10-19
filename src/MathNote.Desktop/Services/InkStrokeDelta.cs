using System.Windows.Ink;
using MathNote.Application.Commands;
using MathNote.Domain;

namespace MathNote.Desktop.Services;

/// <summary>
/// A bounded ink edit. History owns cloned strokes and never serializes the complete
/// InkCanvas, so the cost of one undo step is proportional to the changed strokes.
/// </summary>
public sealed class InkStrokeDelta
{
    private static readonly Guid HistoryIdProperty = new("A828BCED-72CB-4C55-92B8-92CFBD516DC2");

    private InkStrokeDelta(IReadOnlyList<Stroke> added, IReadOnlyList<Stroke> removed)
    {
        AddedStrokes = added;
        RemovedStrokes = removed;
        EstimatedBytes = added.Concat(removed).Sum(EstimateStrokeBytes);
    }

    public IReadOnlyList<Stroke> AddedStrokes { get; }
    public IReadOnlyList<Stroke> RemovedStrokes { get; }
    public long EstimatedBytes { get; }
    public bool IsEmpty => AddedStrokes.Count == 0 && RemovedStrokes.Count == 0;

    public static InkStrokeDelta Empty { get; } = new([], []);

    public static InkStrokeDelta Create(IEnumerable<Stroke>? added, IEnumerable<Stroke>? removed)
    {
        var addedCopies = CloneWithStableIds(added);
        var removedCopies = CloneWithStableIds(removed);
        return new InkStrokeDelta(addedCopies, removedCopies);
    }

    public static InkStrokeDelta Replacement(IEnumerable<Stroke> before, IEnumerable<Stroke> after) =>
        Create(after, before);

    public static void EnsureStableId(Stroke stroke)
    {
        ArgumentNullException.ThrowIfNull(stroke);
        try
        {
            if (!stroke.ContainsPropertyData(HistoryIdProperty))
                stroke.AddPropertyData(HistoryIdProperty, Guid.NewGuid().ToString("D"));
        }
        catch (ArgumentException)
        {
            // WPF strokes accept string property data. If a third-party ISF provider
            // rejects it, replacement matching falls back to reference-independent IDs
            // assigned to the history clone below.
        }
    }

    public static void AssignNewStableId(Stroke stroke)
    {
        ArgumentNullException.ThrowIfNull(stroke);
        try
        {
            if (stroke.ContainsPropertyData(HistoryIdProperty))
                stroke.RemovePropertyData(HistoryIdProperty);
            stroke.AddPropertyData(HistoryIdProperty, Guid.NewGuid().ToString("D"));
        }
        catch (ArgumentException) { }
    }

    public void Apply(StrokeCollection target) => ApplyCore(target, AddedStrokes, RemovedStrokes);
    public void Revert(StrokeCollection target) => ApplyCore(target, RemovedStrokes, AddedStrokes);

    private static IReadOnlyList<Stroke> CloneWithStableIds(IEnumerable<Stroke>? source)
    {
        if (source is null) return [];
        var result = new List<Stroke>();
        foreach (Stroke stroke in source)
        {
            EnsureStableId(stroke);
            Stroke copy = stroke.Clone();
            EnsureStableId(copy);
            result.Add(copy);
        }
        return result;
    }

    private static void ApplyCore(
        StrokeCollection target, IReadOnlyList<Stroke> additions, IReadOnlyList<Stroke> removals)
    {
        var idsToRemove = removals.Select(GetStableId).Where(value => value is not null)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int index = target.Count - 1; index >= 0; index--)
        {
            string? id = GetStableId(target[index]);
            if (id is not null && idsToRemove.Contains(id))
                target.RemoveAt(index);
        }

        foreach (Stroke stroke in additions)
            target.Add(stroke.Clone());
    }

    private static string? GetStableId(Stroke stroke)
    {
        try
        {
            return stroke.ContainsPropertyData(HistoryIdProperty)
                ? stroke.GetPropertyData(HistoryIdProperty) as string
                : null;
        }
        catch (ArgumentException) { return null; }
    }

    private static long EstimateStrokeBytes(Stroke stroke)
    {
        // StylusPoint is mostly doubles plus pressure and packet metadata. This upper
        // estimate deliberately includes drawing attributes and custom property data.
        return 384L + stroke.StylusPoints.Count * 48L + stroke.GetPropertyDataIds().Length * 96L;
    }
}

/// <summary>A reusable command used by smoke tests and focused ink-only workflows.</summary>
public sealed class InkStrokeDeltaCommand : IDocumentCommand
{
    private readonly StrokeCollection _target;
    private readonly InkStrokeDelta _delta;

    public InkStrokeDeltaCommand(StrokeCollection target, InkStrokeDelta delta, string name = "Ink edit")
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _delta = delta ?? throw new ArgumentNullException(nameof(delta));
        Name = name;
    }

    public Guid CommandId { get; } = Guid.NewGuid();
    public string Name { get; }
    public long ExpectedRevision => -1;
    public long EstimatedBytes => _delta.EstimatedBytes;
    public void Apply(NoteDocument document) => _delta.Apply(_target);
    public void Revert(NoteDocument document) => _delta.Revert(_target);
}
