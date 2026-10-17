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
        var document = CreateDocument(createdUtc, VietnamTime.NotebookTitle(createdUtc),
            [NotebookPage.Create(PaperSizeKind.A4, false, PaperStyle.Ruled)]);
        var package = new NotePackage(document, []);
        await store.SaveAsync(package, ct);
        return package;
    }

    public async Task<NotePackage> CreateFromPagesAsync(
        string title,
        IReadOnlyList<NotebookPage> pages,
        IReadOnlyDictionary<string, byte[]> assets,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(assets);
        if (pages.Count == 0)
            throw new ArgumentException("A notebook must contain at least one page.", nameof(pages));

        DateTimeOffset createdUtc = DateTimeOffset.UtcNow;
        var document = CreateDocument(createdUtc, title.Trim(),
            pages.Select(page => page.Copy()).ToList());
        var ownedAssets = assets.ToDictionary(
            pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
        var package = new NotePackage(document, [], ownedAssets);
        await store.SaveAsync(package, ct);
        return package;
    }

    private static NoteDocument CreateDocument(
        DateTimeOffset createdUtc, string title, List<NotebookPage> pages) => new()
    {
        Title = title,
        CreatedUtc = createdUtc,
        UpdatedUtc = createdUtc,
        LayoutVersion = 2,
        PaperStyleVersion = 2,
        PaperStyle = pages[0].PaperStyle,
        ShowGrid = true,
        PageLayoutVersion = 1,
        PageCount = pages.Count,
        Pages = pages
    };

    public Task SaveAsync(NotePackage note, CancellationToken ct = default) => store.SaveAsync(note, ct);
    public Task DeleteAsync(Guid id, CancellationToken ct = default) => store.DeleteAsync(id, ct);
    public Task ExportAsync(Guid id, string file, CancellationToken ct = default) => store.ExportAsync(id, file, ct);
    public Task<NotePackage> ImportAsync(string file, CancellationToken ct = default) => store.ImportAsync(file, ct);
}
