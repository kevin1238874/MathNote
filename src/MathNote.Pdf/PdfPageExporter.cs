using System.IO;
using System.Globalization;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MathNote.Pdf;

/// <summary>Writes an offline one-page PDF with a JPEG snapshot of the entire note canvas.</summary>
public static class PdfPageExporter
{
    public static void Export(BitmapSource bitmap, string filePath)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var source = new FormatConvertedBitmap(bitmap, PixelFormats.Bgr24, null, 0);
        var jpeg = new JpegBitmapEncoder { QualityLevel = 90 };
        jpeg.Frames.Add(BitmapFrame.Create(source));
        using var imageBuffer = new MemoryStream();
        jpeg.Save(imageBuffer);
        byte[] imageBytes = imageBuffer.ToArray();

        const double pageWidth = 842; // A4 landscape in points
        const double pageHeight = 595;
        const double margin = 24;
        double factor = System.Math.Min((pageWidth - 2 * margin) / bitmap.PixelWidth,
            (pageHeight - 2 * margin) / bitmap.PixelHeight);
        double width = bitmap.PixelWidth * factor;
        double height = bitmap.PixelHeight * factor;
        double left = (pageWidth - width) / 2;
        double bottom = (pageHeight - height) / 2;
        string N(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
        byte[] commands = Encoding.ASCII.GetBytes(
            $"q {N(width)} 0 0 {N(height)} {N(left)} {N(bottom)} cm /Im0 Do Q\n");

        using var output = new FileStream(filePath, FileMode.Create, FileAccess.Write);
        long[] offsets = new long[6];
        void Write(string value)
        {
            var bytes = Encoding.ASCII.GetBytes(value);
            output.Write(bytes);
        }
        void Begin(int number)
        {
            offsets[number] = output.Position;
            Write($"{number} 0 obj\n");
        }
        void End() => Write("\nendobj\n");

        Write("%PDF-1.4\n");
        Begin(1); Write("<< /Type /Catalog /Pages 2 0 R >>"); End();
        Begin(2); Write("<< /Type /Pages /Kids [3 0 R] /Count 1 >>"); End();
        Begin(3);
        Write($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(pageWidth)} {N(pageHeight)}] ");
        Write("/Resources << /XObject << /Im0 4 0 R >> >> /Contents 5 0 R >>");
        End();
        Begin(4);
        Write($"<< /Type /XObject /Subtype /Image /Width {bitmap.PixelWidth} ");
        Write($"/Height {bitmap.PixelHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 ");
        Write($"/Filter /DCTDecode /Length {imageBytes.Length} >>\nstream\n");
        output.Write(imageBytes);
        Write("\nendstream");
        End();
        Begin(5);
        Write($"<< /Length {commands.Length} >>\nstream\n");
        output.Write(commands);
        Write("endstream");
        End();

        long crossReference = output.Position;
        Write("xref\n0 6\n0000000000 65535 f \n");
        for (int i = 1; i <= 5; i++)
            Write($"{offsets[i]:D10} 00000 n \n");
        Write($"trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n{crossReference}\n%%EOF\n");
    }
}
