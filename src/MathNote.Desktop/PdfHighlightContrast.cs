using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows;

namespace MathNote.Desktop;

/// <summary>
/// Restores dark foreground pixels above translucent highlighter ink without
/// hiding the colour on white backgrounds. Works with PDF pages and any visual
/// below the ink layer, including graphs and geometry.
/// </summary>
internal static class PdfHighlightContrast
{
    internal static BitmapSource CreateFromVisual(Visual source, Rect region)
    {
        int width = System.Math.Max(1, (int)System.Math.Ceiling(region.Width));
        int height = System.Math.Max(1, (int)System.Math.Ceiling(region.Height));
        var visual = new DrawingVisual();
        using (DrawingContext context = visual.RenderOpen())
        {
            var brush = new VisualBrush(source)
            {
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = region,
                ViewportUnits = BrushMappingMode.Absolute,
                Viewport = new Rect(0, 0, width, height),
                Stretch = Stretch.Fill
            };
            context.DrawRectangle(brush, null, new Rect(0, 0, width, height));
        }
        var rendered = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rendered.Render(visual);
        rendered.Freeze();
        return Create(rendered);
    }

    internal static BitmapSource Create(BitmapSource source)
    {
        var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int stride = checked(converted.PixelWidth * 4);
        byte[] pixels = new byte[checked(stride * converted.PixelHeight)];
        converted.CopyPixels(pixels, stride, 0);

        for (int offset = 0; offset < pixels.Length; offset += 4)
        {
            double luminance = 0.2126 * pixels[offset + 2] +
                               0.7152 * pixels[offset + 1] +
                               0.0722 * pixels[offset];
            int contrastAlpha = luminance <= 180 ? 255 :
                luminance >= 245 ? 0 :
                (int)System.Math.Round((245 - luminance) * 255 / 65);
            pixels[offset + 3] = (byte)(pixels[offset + 3] * contrastAlpha / 255);
        }

        var result = BitmapSource.Create(
            converted.PixelWidth, converted.PixelHeight,
            converted.DpiX, converted.DpiY,
            PixelFormats.Bgra32, null, pixels, stride);
        result.Freeze();
        return result;
    }
}
