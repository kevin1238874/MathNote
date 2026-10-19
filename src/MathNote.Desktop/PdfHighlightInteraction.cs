using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MathNote.Desktop;

public partial class MainWindow
{
    private readonly ConditionalWeakTable<BitmapSource, BitmapSource> _pdfContrastCache = new();
    private bool _pdfContrastRefreshQueued;

    private void AddPdfContrastImage(BitmapSource background, double top, double pageHeight)
    {
        BitmapSource contrast = _pdfContrastCache.GetValue(
            background, PdfHighlightContrast.Create);
        AddContrastImage(contrast, top, pageHeight);
    }

    private void AddObjectContrastImages()
    {
        if (ObjectLayer.Children.Count == 0 || _document is null) return;
        var pages = new HashSet<int>();
        if (_tool == ToolMode.Highlighter) pages.Add(CurrentPageIndex());
        foreach (Stroke stroke in Board.Strokes)
        {
            if (!stroke.DrawingAttributes.IsHighlighter) continue;
            Rect bounds = stroke.GetBounds();
            for (int page = 0; page < _document.PageCount; page++)
            {
                if (bounds.IntersectsWith(new Rect(0, PageTop(page),
                        PageWidth, PageHeightAt(page))))
                    pages.Add(page);
            }
        }
        if (pages.Count == 0) return;

        // The source has a transparent background. White graph surfaces become
        // transparent in the contrast bitmap, while labels and lines survive.
        ObjectLayer.UpdateLayout();
        foreach (int page in pages)
        {
            double top = PageTop(page);
            double height = PageHeightAt(page);
            if (!IsMaterialized(top, height)) continue;
            BitmapSource contrast = PdfHighlightContrast.CreateFromVisual(
                ObjectLayer, new Rect(0, top, PageWidth, height));
            AddContrastImage(contrast, top, height);
        }
    }

    private void AddContrastImage(BitmapSource contrast, double top, double pageHeight)
    {
        var image = new Image
        {
            Source = contrast,
            Width = PageWidth,
            Height = pageHeight,
            Stretch = Stretch.Fill,
            IsHitTestVisible = false,
            SnapsToDevicePixels = true
        };
        Canvas.SetTop(image, top);
        SetMaterializedPage(image, top);
        PdfContrastLayer.Children.Add(image);
    }

    private void QueuePdfContrastRefresh()
    {
        if (_tool != ToolMode.Highlighter || PdfContrastLayer.Children.Count == 0 ||
            _pdfContrastRefreshQueued)
            return;
        _pdfContrastRefreshQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() =>
        {
            _pdfContrastRefreshQueued = false;
            RefreshPdfContrastInk();
        }));
    }

    private void RefreshPdfContrastInk()
    {
        if (PdfContrastLayer.Children.Count == 0)
        {
            PdfContrastLayer.Clip = Geometry.Empty;
            return;
        }

        var highlightGeometry = new GeometryGroup();
        foreach (Stroke stroke in Board.Strokes)
        {
            if (!stroke.DrawingAttributes.IsHighlighter) continue;
            highlightGeometry.Children.Add(stroke.GetGeometry());
        }

        if (highlightGeometry.Children.Count == 0)
        {
            PdfContrastLayer.Clip = Geometry.Empty;
            return;
        }

        var penGeometry = new GeometryGroup();
        Rect highlightedArea = highlightGeometry.Bounds;
        foreach (Stroke stroke in Board.Strokes)
        {
            if (stroke.DrawingAttributes.IsHighlighter ||
                !stroke.GetBounds().IntersectsWith(highlightedArea))
                continue;
            penGeometry.Children.Add(stroke.GetGeometry());
        }

        PdfContrastLayer.Clip = penGeometry.Children.Count == 0
            ? highlightGeometry
            : new CombinedGeometry(GeometryCombineMode.Exclude,
                highlightGeometry, penGeometry);
    }
}
