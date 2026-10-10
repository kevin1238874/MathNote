using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MathNote.Pdf;

/// <summary>Offline, paginated JPEG-backed PDF writer (one actual PDF page per note page).</summary>
public static class PdfPageExporter
{
    public static void Export(BitmapSource bitmap, string filePath) => ExportPages(new[] { bitmap }, filePath);

    public static void ExportPages(IReadOnlyList<BitmapSource> pages, string filePath)
    {
        if (pages.Count == 0) throw new ArgumentException("At least one page is required.");
        if (pages.Count > 500) throw new ArgumentOutOfRangeException(nameof(pages));

        var images = new List<(byte[] Data, int Width, int Height)>();
        foreach (var bitmap in pages)
        {
            var bgr = new FormatConvertedBitmap(bitmap, PixelFormats.Bgr24, null, 0);
            var jpeg = new JpegBitmapEncoder { QualityLevel = 90 };
            jpeg.Frames.Add(BitmapFrame.Create(bgr));
            using var memory = new MemoryStream();
            jpeg.Save(memory);
            images.Add((memory.ToArray(), bitmap.PixelWidth, bitmap.PixelHeight));
        }

        const double pw = 595.28, ph = 841.89; // A4 portrait
        static string N(double n) => n.ToString("0.###", CultureInfo.InvariantCulture);
        using var output = new FileStream(filePath, FileMode.Create, FileAccess.Write);
        int objectCount = 2 + 3 * images.Count;
        long[] offsets = new long[objectCount + 1];
        void Write(string s) { var b = Encoding.ASCII.GetBytes(s); output.Write(b); }
        void Begin(int n) { offsets[n] = output.Position; Write($"{n} 0 obj\n"); }
        void End() => Write("\nendobj\n");

        Write("%PDF-1.4\n");
        Begin(1); Write("<< /Type /Catalog /Pages 2 0 R >>"); End();
        Begin(2);
        Write($"<< /Type /Pages /Count {images.Count} /Kids [");
        for (int p = 0; p < images.Count; p++) Write($"{3 + 3 * p} 0 R ");
        Write("] >>"); End();

        for (int i = 0; i < images.Count; i++)
        {
            int pageObj = 3 + 3 * i, imageObj = pageObj + 1, contentObj = pageObj + 2;
            var img = images[i];
            Begin(pageObj);
            Write($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(pw)} {N(ph)}] ");
            Write($"/Resources << /XObject << /Im0 {imageObj} 0 R >> >> /Contents {contentObj} 0 R >>");
            End();

            Begin(imageObj);
            Write($"<< /Type /XObject /Subtype /Image /Width {img.Width} /Height {img.Height} ");
            Write($"/ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {img.Data.Length} >>\nstream\n");
            output.Write(img.Data);
            Write("\nendstream"); End();

            byte[] command = Encoding.ASCII.GetBytes($"q {N(pw)} 0 0 {N(ph)} 0 0 cm /Im0 Do Q\n");
            Begin(contentObj);
            Write($"<< /Length {command.Length} >>\nstream\n");
            output.Write(command);
            Write("endstream"); End();
        }

        long xref = output.Position;
        Write($"xref\n0 {objectCount + 1}\n0000000000 65535 f \n");
        for (int i = 1; i <= objectCount; i++) Write($"{offsets[i]:D10} 00000 n \n");
        Write($"trailer\n<< /Size {objectCount + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
    }
}
