using System.IO;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace MathNote.Pdf;

public sealed record PdfSourcePage(int Index, double WidthPoints, double HeightPoints);

public sealed record PdfSourceInfo(string FileName, IReadOnlyList<PdfSourcePage> Pages)
{
    public int PageCount => Pages.Count;
}

public sealed record RenderedPdfPage(
    int SourceIndex,
    double WidthPoints,
    double HeightPoints,
    byte[] PngData);

/// <summary>
/// Offline PDF inspection and rendering through the Windows PDF engine. The imported bitmap is
/// intentionally stored as a notebook page asset so reopening never depends on the source path.
/// </summary>
public static class PdfImportService
{
    public const int MaximumImportPages = 200;
    public const long MaximumSourceBytes = 250_000_000;

    public static async Task<PdfSourceInfo> InspectAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        PdfDocument document = await OpenAsync(filePath, cancellationToken);
        if (document.PageCount == 0 || document.PageCount > 5_000)
            throw new InvalidDataException("The PDF has an unsupported page count.");

        var pages = new List<PdfSourcePage>((int)document.PageCount);
        for (uint index = 0; index < document.PageCount; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using PdfPage page = document.GetPage(index);
            // PdfPage.Size is expressed in device-independent pixels (1/96 inch).
            double widthPoints = page.Size.Width * 0.75;
            double heightPoints = page.Size.Height * 0.75;
            EnsureSupportedPageDimensions(widthPoints, heightPoints);
            pages.Add(new PdfSourcePage((int)index, widthPoints, heightPoints));
        }
        return new PdfSourceInfo(Path.GetFileName(filePath), pages);
    }

    public static async Task<IReadOnlyList<RenderedPdfPage>> RenderAsync(
        string filePath,
        IReadOnlyList<int> zeroBasedPages,
        int targetWidth = 1600,
        IProgress<(int Completed, int Total)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zeroBasedPages);
        if (zeroBasedPages.Count == 0 || zeroBasedPages.Count > MaximumImportPages)
            throw new ArgumentOutOfRangeException(nameof(zeroBasedPages),
                $"Select between 1 and {MaximumImportPages} PDF pages per import.");
        targetWidth = System.Math.Clamp(targetWidth, 600, 2400);

        PdfDocument document = await OpenAsync(filePath, cancellationToken);
        if (zeroBasedPages.Distinct().Count() != zeroBasedPages.Count ||
            zeroBasedPages.Any(index => index < 0 || index >= document.PageCount))
            throw new ArgumentOutOfRangeException(nameof(zeroBasedPages), "The PDF page selection is invalid.");

        var result = new List<RenderedPdfPage>(zeroBasedPages.Count);
        for (int position = 0; position < zeroBasedPages.Count; position++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int sourceIndex = zeroBasedPages[position];
            using PdfPage page = document.GetPage((uint)sourceIndex);
            double widthPoints = page.Size.Width * 0.75;
            double heightPoints = page.Size.Height * 0.75;
            EnsureSupportedPageDimensions(widthPoints, heightPoints);
            double renderScale = System.Math.Min(
                targetWidth / System.Math.Max(1, page.Size.Width),
                4_800 / System.Math.Max(1, page.Size.Height));
            uint width = (uint)System.Math.Max(1, System.Math.Round(page.Size.Width * renderScale));
            uint height = (uint)System.Math.Max(1, System.Math.Round(page.Size.Height * renderScale));

            using var randomAccess = new InMemoryRandomAccessStream();
            var options = new PdfPageRenderOptions
            {
                DestinationWidth = width,
                DestinationHeight = height,
                BackgroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255)
            };
            await page.RenderToStreamAsync(randomAccess, options);
            randomAccess.Seek(0);
            if (randomAccess.Size > int.MaxValue)
                throw new InvalidDataException("A rendered PDF page is too large.");
            using var reader = new DataReader(randomAccess.GetInputStreamAt(0));
            await reader.LoadAsync((uint)randomAccess.Size);
            var bytes = new byte[checked((int)randomAccess.Size)];
            reader.ReadBytes(bytes);
            result.Add(new RenderedPdfPage(sourceIndex, widthPoints, heightPoints, bytes));
            progress?.Report((position + 1, zeroBasedPages.Count));
        }
        return result;
    }

    private static void EnsureSupportedPageDimensions(double widthPoints, double heightPoints)
    {
        double ratio = heightPoints / System.Math.Max(widthPoints, 0.001);
        if (!double.IsFinite(widthPoints) || !double.IsFinite(heightPoints) ||
            widthPoints is < 18 or > 14400 || heightPoints is < 18 or > 14400 ||
            ratio is < 0.35 or > 3.45)
            throw new InvalidDataException(
                "This PDF contains an unusually small, large, narrow, or tall page that MathNote cannot lay out safely.");
    }

    private static async Task<PdfDocument> OpenAsync(string filePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string fullPath = Path.GetFullPath(filePath);
        var info = new FileInfo(fullPath);
        if (!info.Exists) throw new FileNotFoundException("The PDF file was not found.", fullPath);
        if (info.Length == 0 || info.Length > MaximumSourceBytes)
            throw new InvalidDataException("PDF files must be between 1 byte and 250 MB.");
        try
        {
            StorageFile file = await StorageFile.GetFileFromPathAsync(fullPath);
            return await PdfDocument.LoadFromFileAsync(file);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new InvalidDataException(
                "MathNote could not open this PDF. It may be damaged, encrypted, password-protected, or use an unsupported format.",
                exception);
        }
    }
}
