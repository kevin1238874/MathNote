using MathNote.Domain;

namespace MathNote.Application;

public sealed class NoteService(INoteStore store)
{
    public Task<IReadOnlyList<NoteSummary>> ListAsync(CancellationToken ct = default) =>
        store.ListAsync(ct);

    public Task<NotePackage?> OpenAsync(Guid id, CancellationToken ct = default) =>
        store.LoadAsync(id, ct);

    public async Task<NotePackage> CreateAsync(CancellationToken ct = default)
    {
        DateTimeOffset createdUtc = DateTimeOffset.UtcNow;
        var document = new NoteDocument
        {
            Title = VietnamTime.NotebookTitle(createdUtc),
            CreatedUtc = createdUtc,
            UpdatedUtc = createdUtc,
            LayoutVersion = 2,
            PaperStyleVersion = 2,
            PaperStyle = PaperStyle.Ruled,
            ShowGrid = true,
            PageLayoutVersion = 1,
            Pages = new List<NotebookPage> { NotebookPage.Create(PaperSizeKind.A4, false, PaperStyle.Ruled) }
        };
        var package = new NotePackage(document, []);
        await store.SaveAsync(package, ct);
        return package;
    }

    public Task SaveAsync(NotePackage note, CancellationToken ct = default) => store.SaveAsync(note, ct);
    public Task DeleteAsync(Guid id, CancellationToken ct = default) => store.DeleteAsync(id, ct);
    public Task ExportAsync(Guid id, string file, CancellationToken ct = default) => store.ExportAsync(id, file, ct);
    public Task<NotePackage> ImportAsync(string file, CancellationToken ct = default) => store.ImportAsync(file, ct);
}
