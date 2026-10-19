using MathNote.Domain;

namespace MathNote.Application.Commands;

public interface IDocumentCommand
{
    Guid CommandId { get; }
    string Name { get; }
    long ExpectedRevision { get; }
    long EstimatedBytes { get; }
    /// <remarks>Implementations must leave the document unchanged if this method throws.</remarks>
    void Apply(NoteDocument document);
    /// <remarks>Implementations must leave the document unchanged if this method throws.</remarks>
    void Revert(NoteDocument document);
}

public sealed class CompositeDocumentCommand : IDocumentCommand
{
    public CompositeDocumentCommand(string name, IEnumerable<IDocumentCommand> children, long expectedRevision = -1)
    {
        Name = string.IsNullOrWhiteSpace(name) ? "Composite edit" : name;
        Children = children?.ToList() ?? throw new ArgumentNullException(nameof(children));
        ExpectedRevision = expectedRevision;
    }

    public Guid CommandId { get; } = Guid.NewGuid();
    public string Name { get; }
    public long ExpectedRevision { get; }
    public long EstimatedBytes => Children.Sum(value => value.EstimatedBytes);
    public IReadOnlyList<IDocumentCommand> Children { get; }

    public void Apply(NoteDocument document)
    {
        int applied = 0;
        try
        {
            for (; applied < Children.Count; applied++) Children[applied].Apply(document);
        }
        catch
        {
            for (int index = applied - 1; index >= 0; index--) Children[index].Revert(document);
            throw;
        }
    }

    public void Revert(NoteDocument document)
    {
        int reverted = Children.Count - 1;
        try
        {
            for (; reverted >= 0; reverted--) Children[reverted].Revert(document);
        }
        catch
        {
            for (int index = reverted + 1; index < Children.Count; index++) Children[index].Apply(document);
            throw;
        }
    }
}

/// <summary>Bounded, transaction-safe command history. One gesture should be recorded as one command.</summary>
public sealed class DocumentCommandExecutor
{
    private readonly LinkedList<IDocumentCommand> _undo = new();
    private readonly LinkedList<IDocumentCommand> _redo = new();
    private long _undoBytes;

    public DocumentCommandExecutor(int maximumSteps = 100, long maximumBytes = 30 * 1024 * 1024)
    {
        if (maximumSteps < 1) throw new ArgumentOutOfRangeException(nameof(maximumSteps));
        if (maximumBytes < 1) throw new ArgumentOutOfRangeException(nameof(maximumBytes));
        MaximumSteps = maximumSteps;
        MaximumBytes = maximumBytes;
    }

    public int MaximumSteps { get; }
    public long MaximumBytes { get; }
    public int UndoCount => _undo.Count;
    public int RedoCount => _redo.Count;
    public long HistoryBytes => _undoBytes;

    public void Execute(NoteDocument document, IDocumentCommand command)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(command);
        if (command.ExpectedRevision >= 0 && command.ExpectedRevision != document.Revision)
            throw new InvalidOperationException(
                $"The edit was prepared for revision {command.ExpectedRevision}, but the document is at revision {document.Revision}.");
        ApplyAndValidate(document, command, forward: true);
        document.Revision++;
        RecordApplied(command);
    }

    /// <summary>Records a delta produced by a legacy UI path that has already applied its edit.</summary>
    public void RecordApplied(IDocumentCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.EstimatedBytes > MaximumBytes)
        {
            Clear();
            return;
        }
        _undo.AddLast(command);
        _undoBytes += System.Math.Max(0, command.EstimatedBytes);
        _redo.Clear();
        Trim();
    }

    public bool Undo(NoteDocument document)
    {
        if (_undo.Last is not { } node) return false;
        IDocumentCommand command = node.Value;
        ApplyAndValidate(document, command, forward: false);
        _undo.RemoveLast();
        _undoBytes -= System.Math.Max(0, command.EstimatedBytes);
        _redo.AddLast(command);
        document.Revision++;
        return true;
    }

    public bool Redo(NoteDocument document)
    {
        if (_redo.Last is not { } node) return false;
        IDocumentCommand command = node.Value;
        ApplyAndValidate(document, command, forward: true);
        _redo.RemoveLast();
        _undo.AddLast(command);
        _undoBytes += System.Math.Max(0, command.EstimatedBytes);
        document.Revision++;
        Trim();
        return true;
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
        _undoBytes = 0;
    }

    private static void ApplyAndValidate(NoteDocument document, IDocumentCommand command, bool forward)
    {
        if (forward) command.Apply(document); else command.Revert(document);
        try
        {
            GeometryDocumentIntegrity.ValidateOrThrow(document);
        }
        catch
        {
            if (forward) command.Revert(document); else command.Apply(document);
            throw;
        }
    }

    private void Trim()
    {
        while (_undo.Count > MaximumSteps || _undoBytes > MaximumBytes && _undo.Count > 1)
        {
            IDocumentCommand removed = _undo.First!.Value;
            _undo.RemoveFirst();
            _undoBytes -= System.Math.Max(0, removed.EstimatedBytes);
        }
    }
}
