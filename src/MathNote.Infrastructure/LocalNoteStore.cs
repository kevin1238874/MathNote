using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using MathNote.Application;
using MathNote.Domain;
using Microsoft.Data.Sqlite;

namespace MathNote.Infrastructure;

/// <summary>Offline packages + small searchable SQLite metadata index. No network calls.</summary>
public sealed class LocalNoteStore : INoteStore
{
    private const long MaximumAssetBytes = 50_000_000;
    private const long MaximumTotalAssetBytes = 500_000_000;
    private readonly string _notesDirectory;
    private readonly string _backupDirectory;
    private readonly string _databasePath;
    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string DataDirectory { get; }

    public LocalNoteStore(string? dataDirectory = null)
    {
        DataDirectory = dataDirectory ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MathNote");
        _notesDirectory = Path.Combine(DataDirectory, "Notes");
        _backupDirectory = Path.Combine(DataDirectory, "Backups");
        _databasePath = Path.Combine(DataDirectory, "notes.db");
        Directory.CreateDirectory(_notesDirectory);
        Directory.CreateDirectory(_backupDirectory);

        using var database = OpenDatabase();
        using var command = database.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Notes (
                Id TEXT PRIMARY KEY,
                Title TEXT NOT NULL,
                UpdatedUtc TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();
    }

    private SqliteConnection OpenDatabase()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString());
        connection.Open();
        return connection;
    }

    private string NotePath(Guid id) => Path.Combine(_notesDirectory, $"{id:N}.mathnote");

    public Task<IReadOnlyList<NoteSummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var database = OpenDatabase();
        using var command = database.CreateCommand();
        command.CommandText = "SELECT Id, Title, UpdatedUtc FROM Notes ORDER BY UpdatedUtc DESC";
        using var reader = command.ExecuteReader();
        var notes = new List<NoteSummary>();
        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id = Guid.Parse(reader.GetString(0));
            if (!File.Exists(NotePath(id))) continue;
            notes.Add(new NoteSummary(id, reader.GetString(1),
                DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind)));
        }
        return Task.FromResult<IReadOnlyList<NoteSummary>>(notes);
    }

    public Task<NotePackage?> LoadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = NotePath(id);
        return !File.Exists(path)
            ? Task.FromResult<NotePackage?>(null)
            : ReadPackageAsync(path, cancellationToken);
    }

    private static async Task<NotePackage?> ReadPackageAsync(string path, CancellationToken cancellationToken)
    {
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            81920, FileOptions.Asynchronous);
        using var zip = new ZipArchive(file, ZipArchiveMode.Read);
        var manifest = zip.GetEntry("manifest.json") ??
            throw new InvalidDataException("Missing manifest.json in .mathnote file.");
        var ink = zip.GetEntry("ink.isf") ??
            throw new InvalidDataException("Missing ink.isf in .mathnote file.");
        if (manifest.Length > 1_000_000 || ink.Length > 100_000_000)
            throw new InvalidDataException("Note package is too large.");
        using var metadataStream = manifest.Open();
        var document = await JsonSerializer.DeserializeAsync<NoteDocument>(
            metadataStream, JsonOptions, cancellationToken) ??
            throw new InvalidDataException("Invalid note manifest.");
        document.Points ??= new List<GeometryPoint>();
        document.Geometry ??= new List<GeometryItem>();
        document.TextWidgets ??= new List<TextWidget>();
        document.ImageWidgets ??= new List<ImageWidget>();
        document.Pages ??= new List<NotebookPage>();
        foreach (var point in document.Points) point.Parents ??= new List<Guid>();
        foreach (var item in document.Geometry) item.PointIds ??= new List<Guid>();
        GeometryDocumentIntegrity.ValidateOrThrow(document);
        using var inkStream = ink.Open();
        using var bytes = new MemoryStream();
        await inkStream.CopyToAsync(bytes, cancellationToken);
        var assets = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        long totalAssetBytes = 0;
        foreach (var entry in zip.Entries.Where(value => value.FullName.StartsWith("assets/", StringComparison.Ordinal)))
        {
            string key = entry.FullName["assets/".Length..];
            if (!IsSafeAssetKey(key) || entry.Length > MaximumAssetBytes)
                throw new InvalidDataException("Invalid or oversized embedded asset.");
            totalAssetBytes += entry.Length;
            if (totalAssetBytes > MaximumTotalAssetBytes)
                throw new InvalidDataException("Embedded assets exceed 500 MB.");
            await using var assetStream = entry.Open();
            using var assetBytes = new MemoryStream();
            await assetStream.CopyToAsync(assetBytes, cancellationToken);
            assets[key] = assetBytes.ToArray();
        }
        if (document.ImageWidgets.Any(value => !assets.ContainsKey(value.AssetKey)))
            throw new InvalidDataException("A notebook image references a missing embedded asset.");
        if (document.Pages.Any(value => value.HasPdfBackground &&
            !assets.ContainsKey(value.BackgroundAssetKey!)))
            throw new InvalidDataException("A notebook page references a missing PDF background asset.");
        return new NotePackage(document, bytes.ToArray(), assets);
    }

    public async Task SaveAsync(NotePackage package, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (package.InkData.Length > 100_000_000)
            throw new InvalidDataException("Ink data exceeds 100 MB.");
        var assets = package.Assets ?? new Dictionary<string, byte[]>();
        if (assets.Any(pair => !IsSafeAssetKey(pair.Key) || pair.Value is null || pair.Value.LongLength > MaximumAssetBytes) ||
            assets.Sum(pair => pair.Value.LongLength) > MaximumTotalAssetBytes)
            throw new InvalidDataException("Embedded assets are invalid or exceed package limits.");
        if (package.Document.ImageWidgets.Any(value => !assets.ContainsKey(value.AssetKey)))
            throw new InvalidDataException("A notebook image references a missing embedded asset.");
        if ((package.Document.Pages ?? new List<NotebookPage>()).Any(value => value.HasPdfBackground &&
            !assets.ContainsKey(value.BackgroundAssetKey!)))
            throw new InvalidDataException("A notebook page references a missing PDF background asset.");
        GeometryDocumentIntegrity.ValidateOrThrow(package.Document);
        await _writeGate.WaitAsync(cancellationToken);
        try
        {
            package.Document.Title = string.IsNullOrWhiteSpace(package.Document.Title)
                ? "Untitled note" : package.Document.Title.Trim()[..System.Math.Min(120, package.Document.Title.Trim().Length)];

            string destination = NotePath(package.Document.Id);
            string temporary = Path.Combine(_notesDirectory, $".{Guid.NewGuid():N}.tmp");
            try
            {
                await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, 81920, FileOptions.Asynchronous))
                {
                    using var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true);
                    var manifest = zip.CreateEntry("manifest.json", CompressionLevel.Optimal);
                    await using (var entryStream = manifest.Open())
                    {
                        await JsonSerializer.SerializeAsync(entryStream, package.Document, JsonOptions,
                            cancellationToken);
                    }
                    var ink = zip.CreateEntry("ink.isf", CompressionLevel.Optimal);
                    await using (var entryStream = ink.Open())
                    {
                        await entryStream.WriteAsync(package.InkData, cancellationToken);
                    }
                    foreach (var pair in assets.OrderBy(value => value.Key, StringComparer.Ordinal))
                    {
                        var asset = zip.CreateEntry($"assets/{pair.Key}", CompressionLevel.Optimal);
                        await using var entryStream = asset.Open();
                        await entryStream.WriteAsync(pair.Value, cancellationToken);
                    }
                }

                if (File.Exists(destination))
                {
                    string backup = Path.Combine(_backupDirectory,
                        $"{package.Document.Id:N}-{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.mathnote");
                    File.Copy(destination, backup);
                    foreach (var stale in Directory.GetFiles(_backupDirectory,
                        $"{package.Document.Id:N}-*.mathnote").OrderByDescending(File.GetCreationTimeUtc).Skip(3))
                        File.Delete(stale);
                }
                File.Move(temporary, destination, overwrite: true);
                using var database = OpenDatabase();
                using var command = database.CreateCommand();
                command.CommandText = """
                    INSERT INTO Notes (Id, Title, UpdatedUtc) VALUES ($id, $title, $updated)
                    ON CONFLICT(Id) DO UPDATE SET Title=excluded.Title, UpdatedUtc=excluded.UpdatedUtc;
                    """;
                command.Parameters.AddWithValue("$id", package.Document.Id.ToString("N"));
                command.Parameters.AddWithValue("$title", package.Document.Title);
                command.Parameters.AddWithValue("$updated", package.Document.UpdatedUtc.ToString("O"));
                command.ExecuteNonQuery();
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
        finally
        {
            _writeGate.Release();
        }
    }

    private static bool IsSafeAssetKey(string key) =>
        !string.IsNullOrWhiteSpace(key) && key.Length <= 100 &&
        !key.Contains('/') && !key.Contains('\\') && key is not "." and not "..";

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _writeGate.WaitAsync(cancellationToken);
        try
        {
            var path = NotePath(id);
            if (File.Exists(path)) File.Delete(path);
            foreach (var file in Directory.GetFiles(_backupDirectory, $"{id:N}-*.mathnote"))
                File.Delete(file);
            using var database = OpenDatabase();
            using var command = database.CreateCommand();
            command.CommandText = "DELETE FROM Notes WHERE Id=$id";
            command.Parameters.AddWithValue("$id", id.ToString("N"));
            command.ExecuteNonQuery();
        }
        finally
        {
            _writeGate.Release();
        }
    }

    public Task ExportAsync(Guid id, string outputPath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string original = NotePath(id);
        if (!File.Exists(original)) throw new FileNotFoundException("Note was not found.", original);
        File.Copy(original, outputPath, overwrite: true);
        return Task.CompletedTask;
    }

    public async Task<NotePackage> ImportAsync(string inputPath, CancellationToken cancellationToken = default)
    {
        var incoming = await ReadPackageAsync(inputPath, cancellationToken) ??
            throw new InvalidDataException("Unable to import this note.");
        // Never overwrite an existing note merely because imported packages share the same ID.
        incoming.Document.Id = Guid.NewGuid();
        incoming.Document.Title += " (imported)";
        incoming.Document.CreatedUtc = DateTimeOffset.UtcNow;
        incoming.Document.UpdatedUtc = DateTimeOffset.UtcNow;
        await SaveAsync(incoming, cancellationToken);
        return incoming;
    }
}
