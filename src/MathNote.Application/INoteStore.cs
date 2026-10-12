using MathNote.Domain;

namespace MathNote.Application;

public sealed record NotePackage(
    NoteDocument Document,
    byte[] InkData,
    IReadOnlyDictionary<string, byte[]>? Assets = null);

public interface INoteStore
{
    Task<IReadOnlyList<NoteSummary>> ListAsync(CancellationToken cancellationToken = default);
    Task<NotePackage?> LoadAsync(Guid id, CancellationToken cancellationToken = default);
    Task SaveAsync(NotePackage package, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task ExportAsync(Guid id, string outputPath, CancellationToken cancellationToken = default);
    Task<NotePackage> ImportAsync(string inputPath, CancellationToken cancellationToken = default);
}
