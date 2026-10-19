using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using MathNote.Application;
using MathNote.Desktop.Services;
using MathNote.Domain;
using MathNote.Ink;
using ExpressionEvaluator = MathNote.Math.ExpressionEvaluator;

namespace MathNote.Desktop;

/// <summary>Editable, named, linked Euclidean objects and individual embedded function graph cards.</summary>
public partial class MainWindow
{
    private static readonly DependencyProperty MaterializedPageIndexProperty =
        DependencyProperty.RegisterAttached("MaterializedPageIndex", typeof(int), typeof(MainWindow),
            new PropertyMetadata(-1));
    private const string DefaultGeometryColor = GeometryConstructionService.DefaultLineColor;
    private const double RuledPaperFirstLineOffset = 43.2;
    private const double RuledPaperLineSpacing = 33.6;
    private const double RuledPaperMarginX = 64;
    private readonly List<Guid> _pendingPoints = new();
    private readonly List<Guid> _pendingItems = new();
    private readonly HashSet<Guid> _selectedPointIds = new();
    private readonly HashSet<Guid> _selectedItemIds = new();
    private Guid? _selectedPointId;
    private Guid? _selectedItemId;
    private Guid? _dragPointId;
    private Guid? _dragItemId;
    private Point _dragStart;
    private double _dragX;
    private double _dragY;
    private double _dragX2;
    private double _dragY2;
    private Dictionary<Guid, Point> _dragVertexPositions = new();
    private bool _dragSelection;
    private bool _dragChanged;
    private bool _selectionClickPending;
    private bool _updatingProperties;
    private bool _stylusEraseButtonDown;
    private bool _mouseRightInkErase;
    private Guid? _transformSourcePointId;
    private Guid? _transformSourceItemId;
    private Guid? _visualStyleSourcePointId;
    private Guid? _visualStyleSourceItemId;
    private bool _marqueeSelecting;
    private bool _marqueeAdditive;
    private Point _marqueeStart;
    private Rectangle? _marqueeVisual;
    private bool _isPanning;
    private Point _panStart;
    private double _panHorizontalOffset;
    private double _panVerticalOffset;

    private static SolidColorBrush BrushOf(string? hex, double opacity = 1)
    {
        try
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex ?? "#2563EB"))
            {
                Opacity = System.Math.Clamp(opacity, 0, 1)
            };
        }
        catch
        {
            return new SolidColorBrush(Color.FromRgb(37, 99, 235))
            {
                Opacity = System.Math.Clamp(opacity, 0, 1)
            };
        }
    }

    private Brush UiBrush(string key) => (Brush)FindResource(key);

    private IEnumerable<Guid> SelectedPointIds()
    {
        if (_selectedPointId is Guid primary) yield return primary;
        foreach (Guid id in _selectedPointIds)
            if (id != _selectedPointId) yield return id;
    }

    private IEnumerable<Guid> SelectedItemIds()
    {
        if (_selectedItemId is Guid primary) yield return primary;
        foreach (Guid id in _selectedItemIds)
            if (id != _selectedItemId) yield return id;
    }

    private int SelectionCount => SelectedPointIds().Count() + SelectedItemIds().Count();

    private bool IsPointSelected(Guid id) =>
        _selectedPointId == id || _selectedPointIds.Contains(id);

    private bool IsItemSelected(Guid id) =>
        _selectedItemId == id || _selectedItemIds.Contains(id);

    private void ClearGeometrySelection()
    {
        _selectedPointId = null;
        _selectedItemId = null;
        _selectedPointIds.Clear();
        _selectedItemIds.Clear();
        _selectedTextWidgetId = null;
        _selectedImageWidgetId = null;
    }

    private void CompleteGeometryConstruction()
    {
        _pendingPoints.Clear();
        _pendingItems.Clear();
        ClearGeometrySelection();
        PropertiesPanel.Visibility = Visibility.Collapsed;
    }

    private void SelectOnlyPoint(Guid id)
    {
        ClearGeometrySelection();
        _selectedGraphId = null;
        _selectedPointId = id;
        _selectedPointIds.Add(id);
        ExpandSelectionWithGroups(id);
    }

    private void SelectOnlyItem(Guid id)
    {
        ClearGeometrySelection();
        _selectedGraphId = null;
        _selectedItemId = id;
        _selectedItemIds.Add(id);
        ExpandSelectionWithGroups(id);
    }

    private void ExpandSelectionWithGroups(Guid memberId)
    {
        if (_document?.Groups is null) return;
        foreach (var group in _document.Groups.Where(group =>
                     group.PointIds.Contains(memberId) || group.ItemIds.Contains(memberId)))
        {
            foreach (Guid pointId in group.PointIds) _selectedPointIds.Add(pointId);
            foreach (Guid itemId in group.ItemIds) _selectedItemIds.Add(itemId);
        }
    }

    private void TogglePointSelection(Guid id)
    {
        if (IsPointSelected(id))
        {
            _selectedPointIds.Remove(id);
            if (_selectedPointId == id)
            {
                Guid next = _selectedPointIds.LastOrDefault();
                _selectedPointId = next == Guid.Empty ? null : next;
            }
        }
        else
        {
            _selectedPointIds.Add(id);
            _selectedPointId = id;
            _selectedItemId = null;
        }
    }

    private void ToggleItemSelection(Guid id)
    {
        if (IsItemSelected(id))
        {
            _selectedItemIds.Remove(id);
            if (_selectedItemId == id)
            {
                Guid next = _selectedItemIds.LastOrDefault();
                _selectedItemId = next == Guid.Empty ? null : next;
            }
        }
        else
        {
            _selectedItemIds.Add(id);
            _selectedItemId = id;
            _selectedPointId = null;
        }
    }

    private NotebookPage PageAt(int page)
    {
        if (_document is null || _document.Pages.Count == 0)
            return NotebookPage.Create(PaperSizeKind.A4, false, _document?.PaperStyle ?? PaperStyle.Ruled);
        return _document.Pages[System.Math.Clamp(page, 0, _document.Pages.Count - 1)];
    }

    private double PageHeightAt(int page)
    {
        NotebookPage metadata = PageAt(page);
        double minimumWidth = metadata.SizeKind == PaperSizeKind.SourcePdf ? 18 : 72;
        double ratio = metadata.HeightPoints / System.Math.Max(minimumWidth, metadata.WidthPoints);
        return System.Math.Clamp(PageWidth * ratio, 320, 3_200);
    }

    private double PageTop(int page)
    {
        if (_document is null || page <= 0) return 0;
        double top = 0;
        for (int index = 0; index < System.Math.Min(page, _document.PageCount); index++)
            top += PageHeightAt(index) + PageGap;
        return top;
    }

    private double NotebookHeight()
    {
        if (_document is null || _document.PageCount == 0) return PageHeight;
        return Enumerable.Range(0, _document.PageCount).Sum(PageHeightAt) +
               (_document.PageCount - 1) * PageGap;
    }

    private MaterializedPageWindow CalculateMaterializedPageWindow()
    {
        if (_document is null || _document.PageCount == 0) return MaterializedPageWindow.Empty;
        var pages = Enumerable.Range(0, _document.PageCount)
            .Select(index => new PageExtent(index, PageTop(index), PageHeightAt(index))).ToList();
        double scale = System.Math.Max(0.01, _scale.ScaleY);
        double viewportTop = System.Math.Max(0, BoardScroller.VerticalOffset / scale - Board.Margin.Top);
        double viewportHeight = BoardScroller.ViewportHeight > 0
            ? BoardScroller.ViewportHeight / scale
            : PageHeightAt(CurrentPageIndex());
        return PageMaterialization.Calculate(pages, viewportTop, viewportHeight);
    }

    private bool IsMaterialized(double y, double height = 1)
    {
        if (_document is null || _materializedPages.IsEmpty) return true;
        int first = PageIndexForY(y);
        double extent = System.Math.Max(0, height);
        int last = PageIndexForY(y + extent - (extent > 0 ? 0.001 : 0));
        if (first > _materializedPages.Last || last < _materializedPages.First) return false;
        return _incrementalRenderPages is null ||
               Enumerable.Range(first, last - first + 1).Any(_incrementalRenderPages.Contains);
    }

    private bool IsMaterialized(GeometryItem item)
    {
        if (_document is null) return false;
        GeometryPoint? anchor = (item.PointIds ?? [])
            .Select(id => _document.Points.FirstOrDefault(value => value.Id == id))
            .FirstOrDefault(value => value is not null);
        return anchor is not null ? IsMaterialized(anchor.Y) :
            IsMaterialized(System.Math.Min(item.Y1, item.Y2), System.Math.Abs(item.Y2 - item.Y1));
    }

    private BitmapSource? DecodePdfBackground(string key, byte[] bytes)
    {
        if (_pdfBackgroundCache.TryGetValue(key, out BitmapSource? cached))
        {
            _pdfBackgroundLru.Remove(key);
            _pdfBackgroundLru.AddLast(key);
            return cached;
        }
        BitmapSource? decoded = DecodeBitmap(bytes);
        if (decoded is null) return null;
        long pixels = (long)decoded.PixelWidth * decoded.PixelHeight;
        if (pixels > MaximumPdfBackgroundCachePixels) return decoded;
        while (_pdfBackgroundLru.First is { } oldest &&
               _pdfBackgroundCachedPixels + pixels > MaximumPdfBackgroundCachePixels)
        {
            string evicted = oldest.Value;
            _pdfBackgroundLru.RemoveFirst();
            _pdfBackgroundCache.Remove(evicted);
            if (_pdfBackgroundPixels.Remove(evicted, out long removedPixels))
                _pdfBackgroundCachedPixels -= removedPixels;
        }
        _pdfBackgroundCache[key] = decoded;
        _pdfBackgroundPixels[key] = pixels;
        _pdfBackgroundLru.AddLast(key);
        _pdfBackgroundCachedPixels += pixels;
        return decoded;
    }

    private void ClearPdfBackgroundCache()
    {
        _pdfBackgroundCache.Clear();
        _pdfBackgroundPixels.Clear();
        _pdfBackgroundLru.Clear();
        _pdfBackgroundCachedPixels = 0;
    }

    private void RenderNotebook(bool incremental = false, MaterializedPageWindow? targetWindow = null)
    {
        if (!incremental)
        {
            Board.Children.Clear();
            PaperLayer.Children.Clear();
            ObjectLayer.Children.Clear();
            PdfContrastLayer.Children.Clear();
            ContentLayer.Children.Clear();
            ChromeLayer.Children.Clear();
            _incrementalRenderPages = null;
        }
        if (_document is null) return;
        Board.Width = PageWidth;
        Board.Height = NotebookHeight();
        BoardHost.Width = Board.Width;
        BoardHost.Height = Board.Height;
        PaperLayer.Width = Board.Width;
        PaperLayer.Height = Board.Height;
        ObjectLayer.Width = Board.Width;
        ObjectLayer.Height = Board.Height;
        PdfContrastLayer.Width = Board.Width;
        PdfContrastLayer.Height = Board.Height;
        ContentLayer.Width = Board.Width;
        ContentLayer.Height = Board.Height;
        ChromeLayer.Width = Board.Width;
        ChromeLayer.Height = Board.Height;
        InkSelectionOverlay.Width = Board.Width;
        InkSelectionOverlay.Height = Board.Height;
        UpdateBoardScrollExtent();
        _materializedPages = targetWindow ?? CalculateMaterializedPageWindow();
        int pdfCenter = _forcedPdfBackgroundPage ?? CurrentPageIndex();
        _pdfBackgroundWindowCenter = pdfCenter;

        for (int page = 0; page < _document.PageCount; page++)
        {
            double top = PageTop(page);
            double pageHeight = PageHeightAt(page);
            NotebookPage metadata = PageAt(page);
            PaperStyle pageStyle = metadata.PaperStyle;
            bool darkPaper = pageStyle == PaperStyle.Dark;
            bool materialized = IsMaterialized(top, pageHeight);
            if (!materialized) continue;
            _renderingPageIndex = page;
            AddPaperChild(new Rectangle
            {
                Width = PageWidth, Height = pageHeight,
                Fill = PaperBackground(pageStyle),
                Stroke = BrushOf(darkPaper ? "#334155" : "#CBD5E1"), StrokeThickness = 1,
                IsHitTestVisible = false
            }, 0, top);
            if (materialized && metadata.HasPdfBackground &&
                _embeddedAssets.TryGetValue(metadata.BackgroundAssetKey!, out byte[]? backgroundBytes) &&
                DecodePdfBackground(metadata.BackgroundAssetKey!, backgroundBytes) is { } background)
            {
                AddPaperChild(new Image
                {
                    Source = background, Width = PageWidth, Height = pageHeight,
                    Stretch = Stretch.Fill, IsHitTestVisible = false, SnapsToDevicePixels = true
                }, 0, top);
                var pageArea = new Rect(0, top, PageWidth, pageHeight);
                if (_tool == ToolMode.Highlighter || Board.Strokes.Any(stroke =>
                        stroke.DrawingAttributes.IsHighlighter &&
                        stroke.GetBounds().IntersectsWith(pageArea)))
                    AddPdfContrastImage(background, top, pageHeight);
            }
            else if (materialized && pageStyle == PaperStyle.Ruled)
            {
                for (double y = top + RuledPaperFirstLineOffset;
                     y < top + pageHeight;
                     y += RuledPaperLineSpacing)
                    AddPaperLine(0, y, PageWidth, y, BrushOf("#D7EAF8"), 1);
                AddPaperLine(RuledPaperMarginX, top, RuledPaperMarginX, top + pageHeight,
                    BrushOf("#F3C3C8"), 1.2);
            }
            else if (materialized && pageStyle == PaperStyle.Grid)
            {
                for (double x = 30; x < PageWidth; x += 35)
                    AddPaperLine(x, top, x, top + pageHeight, BrushOf("#DCEAF5"), 0.8);
                for (double y = top + 30; y < top + pageHeight; y += 35)
                    AddPaperLine(0, y, PageWidth, y, BrushOf("#DCEAF5"), 0.8);
            }
            if (materialized) AddForegroundChild(new TextBlock
            {
                Text = $"Page {page + 1}", FontSize = 11,
                Foreground = BrushOf(darkPaper ? "#64748B" : "#94A3B8"), IsHitTestVisible = false
            }, PageWidth - 65, top + 15);
            if (materialized && metadata.HasPdfBackground)
            {
                string source = string.IsNullOrWhiteSpace(metadata.BackgroundSourceName)
                    ? "Imported PDF" : metadata.BackgroundSourceName;
                string sourcePage = metadata.BackgroundSourcePage is int number ? $" · source page {number}" : "";
                AddForegroundChild(new Border
                {
                    Background = BrushOf("#FFFFFF", 0.94), BorderBrush = BrushOf("#D9E2EC"),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(9, 4, 9, 4), IsHitTestVisible = false,
                    Child = new TextBlock
                    {
                        Text = $"PDF · {source}{sourcePage}", FontSize = 10,
                        Foreground = BrushOf("#475569")
                    }
                }, 14, top + 13);
            }
        }
        _renderingPageIndex = null;

        bool revealHiddenObjects = _tool == ToolMode.ShowHideObject;
        RenderGraphWidgets();
        RenderAdvancedWorkspaces();
        foreach (var item in _document.Geometry.Where(item => item.ShowTrace && item.Trace.Count > 1 && IsMaterialized(item)))
        {
            _renderingPageIndex = PageIndexForY(ItemPoints(item).FirstOrDefault().Y);
            RenderTrace(item.Trace, item.Color);
        }
        foreach (var point in _document.Points.Where(point => point.ShowTrace && point.Trace.Count > 1 && IsMaterialized(point.Y)))
        {
            _renderingPageIndex = PageIndexForY(point.Y);
            RenderTrace(point.Trace, point.Color);
        }
        foreach (var item in _document.Geometry.Where(item => IsMaterialized(item) &&
                     (item.IsVisible || (revealHiddenObjects && item.Kind != GeometryKind.Function))))
        {
            GeometryPoint? anchor = (item.PointIds ?? []).Select(id =>
                _document.Points.FirstOrDefault(point => point.Id == id)).FirstOrDefault(point => point is not null);
            _renderingPageIndex = PageIndexForY(anchor?.Y ?? System.Math.Min(item.Y1, item.Y2));
            RenderFigure(item, !item.IsVisible);
        }
        _renderingPageIndex = null;

        if (!incremental && _tool is (ToolMode.Polygon or ToolMode.Polyline) && _pendingPoints.Count >= 2)
        {
            var preview = _pendingPoints.Select(PositionOf)
                .Where(p => p is not null).Select(p => p!.Value).ToList();
            AddCanvasChild(new Polyline
            {
                Points = new PointCollection(preview),
                Stroke = BrushOf(DefaultGeometryColor, 0.75),
                StrokeThickness = 2,
                StrokeDashArray = new DoubleCollection { 5, 3 }
            }, 0, 0);
        }

        foreach (var point in _document.Points.Where(point => IsMaterialized(point.Y)))
        {
            bool ghosted = !point.IsVisible;
            if (ghosted && (!revealHiddenObjects || IsInternalHelper(point))) continue;
            Point pos = PositionOf(point);
            bool selected = IsPointSelected(point.Id) || _pendingPoints.Contains(point.Id);
            if (selected)
            {
                double haloSize = point.Size + 9;
                AddCanvasChild(new Ellipse
                {
                    Width = haloSize, Height = haloSize,
                    Fill = Brushes.Transparent,
                    Stroke = BrushOf("#64748B", 0.42),
                    StrokeThickness = 3.5,
                    IsHitTestVisible = false
                }, pos.X - haloSize / 2, pos.Y - haloSize / 2);
            }
            double size = point.Size;
            double visualOpacity = point.Opacity * (ghosted ? 0.24 : 1);
            AddCanvasChild(new Ellipse
            {
                Width = size, Height = size,
                Fill = BrushOf(point.Color, visualOpacity),
                Stroke = BrushOf(ghosted ? "#64748B" : "#1E3A8A", visualOpacity),
                StrokeThickness = 1.4,
                IsHitTestVisible = false
            }, pos.X - size / 2, pos.Y - size / 2);
            if (point.ShowLabel) AddCanvasChild(new TextBlock
            {
                Text = GeometryNameService.ToDisplayName(point.Label),
                FontWeight = FontWeights.SemiBold,
                FontSize = 14, Foreground = BrushOf(point.Color, visualOpacity),
                Background = BrushOf("#FFFFFF", ghosted ? 0.36 : 0.82),
                Padding = new Thickness(2, 0, 2, 0),
                IsHitTestVisible = false
            }, pos.X + point.LabelOffsetX, pos.Y + point.LabelOffsetY);
        }
        RenderNotebookElements();
        AddObjectContrastImages();
        SyncObjectListSelection();
        RefreshPageList();
        UpdateInkSelectionHandles();
        UpdateContextualFloatingBar();
        if (!incremental) RefreshPdfContrastInk();
    }

    private void RenderMaterializedPageDiff(MaterializedPageWindow nextWindow)
    {
        if (_document is null || nextWindow == _materializedPages) return;
        var previousPages = _materializedPages.IsEmpty
            ? new HashSet<int>()
            : Enumerable.Range(_materializedPages.First,
                _materializedPages.Last - _materializedPages.First + 1).ToHashSet();
        var nextPages = nextWindow.IsEmpty
            ? new HashSet<int>()
            : Enumerable.Range(nextWindow.First, nextWindow.Last - nextWindow.First + 1).ToHashSet();
        var removed = previousPages.Except(nextPages).ToHashSet();
        var added = nextPages.Except(previousPages).ToHashSet();

        foreach (Panel layer in new Panel[]
                 { PaperLayer, ObjectLayer, PdfContrastLayer, ContentLayer, ChromeLayer })
        {
            for (int index = layer.Children.Count - 1; index >= 0; index--)
            {
                if (layer.Children[index].ReadLocalValue(MaterializedPageIndexProperty) is int page &&
                    removed.Contains(page))
                    layer.Children.RemoveAt(index);
            }
        }

        _materializedPages = nextWindow;
        if (added.Count == 0) return;
        _incrementalRenderPages = added;
        try { RenderNotebook(incremental: true, targetWindow: nextWindow); }
        finally
        {
            _incrementalRenderPages = null;
            _renderingPageIndex = null;
        }
    }

    private static Brush PaperBackground(PaperStyle style)
    {
        if (style is not (PaperStyle.Dotted or PaperStyle.Dark)) return Brushes.White;
        bool dark = style == PaperStyle.Dark;
        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing(
            BrushOf(dark ? "#0F172A" : "#FFFFFF"), null,
            new RectangleGeometry(new Rect(0, 0, 28, 28))));
        drawing.Children.Add(new GeometryDrawing(
            BrushOf(dark ? "#475569" : "#CBD5E1", dark ? 0.7 : 0.9), null,
            new EllipseGeometry(new Point(14, 14), dark ? 1.15 : 1, dark ? 1.15 : 1)));
        drawing.Freeze();
        var brush = new DrawingBrush(drawing)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 28, 28),
            ViewportUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.None
        };
        brush.Freeze();
        return brush;
    }

    private void AddCanvasChild(UIElement element, double x, double y)
    {
        element.IsHitTestVisible = false; // Mouse always goes to InkCanvas tool dispatcher.
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        SetMaterializedPage(element, y);
        ObjectLayer.Children.Add(element);
    }

    private void AddForegroundChild(UIElement element, double x, double y)
    {
        element.IsHitTestVisible = false;
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        SetMaterializedPage(element, y);
        ContentLayer.Children.Add(element);
    }

    private void AddChromeChild(UIElement element, double x, double y)
    {
        element.IsHitTestVisible = false;
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        SetMaterializedPage(element, y);
        ChromeLayer.Children.Add(element);
    }

    private void AddPaperChild(UIElement element, double x, double y)
    {
        element.IsHitTestVisible = false;
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        SetMaterializedPage(element, y);
        PaperLayer.Children.Add(element);
    }

    private void SetMaterializedPage(UIElement element, double y)
    {
        int page = _renderingPageIndex ?? PageIndexForY(y);
        element.SetValue(MaterializedPageIndexProperty, page);
    }

    private void AddPaperLine(double x1, double y1, double x2, double y2,
        Brush color, double width)
    {
        AddPaperChild(new Line
        {
            X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
            Stroke = color, StrokeThickness = width, IsHitTestVisible = false
        }, 0, 0);
    }

    private void AddLine(double x1, double y1, double x2, double y2,
        Brush color, double width)
    {
        AddCanvasChild(new Line
        {
            X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
            Stroke = color, StrokeThickness = width, IsHitTestVisible = false
        }, 0, 0);
    }

    private void RenderTrace(IReadOnlyList<GeometryTracePoint> samples, string color)
    {
        if (samples.Count < 2) return;
        AddCanvasChild(new Polyline
        {
            Points = new PointCollection(samples.Select(value => new Point(value.X, value.Y))),
            Stroke = BrushOf(color, 0.42), StrokeThickness = 1.6,
            StrokeDashArray = new DoubleCollection { 2, 3 },
            StrokeLineJoin = PenLineJoin.Round
        }, 0, 0);
    }

    private Point PositionOf(GeometryPoint vertex)
    {
        if (_document is null) return new Point(vertex.X, vertex.Y);
        try
        {
            var (x, y) = GeometryEngine.Resolve(_document, vertex.Id);
            return new Point(x, y);
        }
        catch (ArgumentException) { return new Point(vertex.X, vertex.Y); }
        catch (InvalidDataException) { return new Point(vertex.X, vertex.Y); }
    }

    private Point? PositionOf(Guid id)
    {
        var vertex = _document?.Points.FirstOrDefault(p => p.Id == id);
        return vertex is null ? null : PositionOf(vertex);
    }

    private List<Point> ItemPoints(GeometryItem item)
    {
        var list = new List<Point>();
        foreach (Guid id in item.PointIds ?? new List<Guid>())
        {
            var point = PositionOf(id);
            if (point is not null) list.Add(point.Value);
        }
        return list;
    }

    private void RenderFigure(GeometryItem item, bool ghosted = false)
    {
        bool selected = IsItemSelected(item.Id) || _pendingItems.Contains(item.Id);
        double visualOpacity = item.Opacity * (ghosted ? 0.24 : 1);
        var lineBrush = BrushOf(ghosted ? "#64748B" : item.Color, visualOpacity);
        double strokeWidth = item.Thickness;
        var vertices = ItemPoints(item);
        // Legacy function items are retained for package compatibility. New
        // function plots are first-class GraphWidget objects rendered separately.
        if (item.Kind == GeometryKind.Function) return;
        if (selected) RenderSelectionHalo(item, vertices);
        if (item.Kind == GeometryKind.Segment && vertices.Count == 2)
        {
            AddLine(vertices[0].X, vertices[0].Y, vertices[1].X, vertices[1].Y,
                lineBrush, strokeWidth);
            RenderFigureName(item, vertices);
            return;
        }
        if (item.Kind is GeometryKind.Polyline or GeometryKind.Vector && vertices.Count >= 2)
        {
            AddCanvasChild(new Polyline
            {
                Points = new PointCollection(vertices), Stroke = lineBrush,
                StrokeThickness = strokeWidth, StrokeLineJoin = PenLineJoin.Round
            }, 0, 0);
            if (item.Kind == GeometryKind.Vector)
            {
                Point end = vertices[^1];
                Vector direction = end - vertices[^2];
                if (direction.LengthSquared > 0.001)
                {
                    direction.Normalize();
                    Vector normal = new(-direction.Y, direction.X);
                    AddCanvasChild(new Polygon
                    {
                        Points = new PointCollection
                        {
                            end, end - direction * 14 + normal * 6,
                            end - direction * 14 - normal * 6
                        },
                        Fill = lineBrush, Stroke = lineBrush, StrokeThickness = 1
                    }, 0, 0);
                }
            }
            RenderFigureName(item, vertices);
            return;
        }
        if (item.Kind is GeometryKind.Line or GeometryKind.Ray && vertices.Count == 2)
        {
            var endpoints = ExtendedLineEndpoints(vertices[0], vertices[1], item.Kind == GeometryKind.Ray);
            if (endpoints is not null)
                AddLine(endpoints.Value.Start.X, endpoints.Value.Start.Y,
                    endpoints.Value.End.X, endpoints.Value.End.Y, lineBrush, strokeWidth);
            RenderFigureName(item, vertices);
            return;
        }
        if ((item.Kind == GeometryKind.Triangle && vertices.Count == 3) ||
            (item.Kind == GeometryKind.Polygon && vertices.Count >= 3))
        {
            AddCanvasChild(new Polygon
            {
                Points = new PointCollection(vertices),
                // Modern polygons delegate their outline to owned Segment objects.
                // Keeping a second outline here made every side look duplicated and
                // prevented one deleted side from staying visibly deleted.
                Stroke = item.PolygonEdgesInitialized ? Brushes.Transparent : lineBrush,
                StrokeThickness = strokeWidth,
                Fill = BrushOf(item.FillColor, visualOpacity * (ghosted ? 0.08 : 0.14)), IsHitTestVisible = false
            }, 0, 0);
            RenderFigureName(item, vertices);
            return;
        }
        if (item.Kind is GeometryKind.Rectangle or GeometryKind.Ellipse && vertices.Count == 2)
        {
            double left = System.Math.Min(vertices[0].X, vertices[1].X);
            double top = System.Math.Min(vertices[0].Y, vertices[1].Y);
            double width = System.Math.Max(1, System.Math.Abs(vertices[0].X - vertices[1].X));
            double height = System.Math.Max(1, System.Math.Abs(vertices[0].Y - vertices[1].Y));
            Shape shape = item.Kind == GeometryKind.Rectangle ? new Rectangle() : new Ellipse();
            shape.Width = width;
            shape.Height = height;
            shape.Stroke = lineBrush;
            shape.StrokeThickness = strokeWidth;
            shape.Fill = BrushOf(item.FillColor, visualOpacity * (ghosted ? 0.06 : 0.08));
            AddCanvasChild(shape, left, top);
            RenderFigureName(item, vertices);
            return;
        }
        if (item.Kind == GeometryKind.Ellipse && vertices.Count == 3)
        {
            var ellipsePoints = SampleEllipse(vertices[0], vertices[1], vertices[2]);
            if (ellipsePoints.Count > 2)
                AddCanvasChild(new Polyline
                {
                    Points = new PointCollection(ellipsePoints.Append(ellipsePoints[0])),
                    Stroke = lineBrush, StrokeThickness = strokeWidth,
                    Fill = BrushOf(item.FillColor, visualOpacity * (ghosted ? 0.04 : 0.06))
                }, 0, 0);
            RenderFigureName(item, vertices);
            return;
        }
        if (item.Kind == GeometryKind.Hyperbola && vertices.Count == 3)
        {
            foreach (var branch in SampleHyperbola(vertices[0], vertices[1], vertices[2]))
                AddCanvasChild(new Polyline
                {
                    Points = new PointCollection(branch), Stroke = lineBrush,
                    StrokeThickness = strokeWidth, StrokeLineJoin = PenLineJoin.Round
                }, 0, 0);
            RenderFigureName(item, vertices);
            return;
        }
        if (item.Kind == GeometryKind.Parabola && vertices.Count == 3)
        {
            var curve = SampleParabola(vertices[0], vertices[1], vertices[2]);
            if (curve.Count > 1) AddCanvasChild(new Polyline
            {
                Points = new PointCollection(curve), Stroke = lineBrush,
                StrokeThickness = strokeWidth, StrokeLineJoin = PenLineJoin.Round
            }, 0, 0);
            RenderFigureName(item, vertices);
            return;
        }
        if (item.Kind == GeometryKind.Conic && vertices.Count == 5)
        {
            foreach (var branch in SampleConic(vertices))
                AddCanvasChild(new Polyline
                {
                    Points = new PointCollection(branch), Stroke = lineBrush,
                    StrokeThickness = strokeWidth, StrokeLineJoin = PenLineJoin.Round
                }, 0, 0);
            RenderFigureName(item, vertices);
            return;
        }
        if (item.Kind == GeometryKind.Circle && vertices.Count >= 2)
        {
            double radius = (vertices[1] - vertices[0]).Length;
            AddCanvasChild(new Ellipse
            {
                Width = radius * 2, Height = radius * 2,
                Stroke = lineBrush, StrokeThickness = strokeWidth,
                Fill = Brushes.Transparent, IsHitTestVisible = false
            }, vertices[0].X - radius, vertices[0].Y - radius);
            RenderFigureName(item, vertices.Take(2).ToList());
            return;
        }
        if (item.Kind == GeometryKind.Semicircle && vertices.Count == 2)
        {
            Point center = new((vertices[0].X + vertices[1].X) / 2,
                (vertices[0].Y + vertices[1].Y) / 2);
            AddArc(center, vertices[0], vertices[1], lineBrush, strokeWidth, false, false);
            RenderFigureName(item, vertices);
            return;
        }
        if (item.Kind is GeometryKind.CircularArc or GeometryKind.CircularSector && vertices.Count >= 3)
        {
            if (vertices.Count >= 4 && item.Expression == "Circumcircular")
            {
                var arcPoints = SampleCircumArc(vertices[0], vertices[1], vertices[3], vertices[2]);
                if (item.Kind == GeometryKind.CircularSector)
                    arcPoints = [vertices[0], .. arcPoints, vertices[0]];
                AddCanvasChild(new Polyline
                {
                    Points = new PointCollection(arcPoints), Stroke = lineBrush,
                    StrokeThickness = strokeWidth,
                    Fill = item.Kind == GeometryKind.CircularSector
                        ? BrushOf(item.FillColor, visualOpacity * (ghosted ? 0.08 : 0.14))
                        : Brushes.Transparent
                }, 0, 0);
            }
            else AddArc(vertices[0], vertices[1], vertices[2], lineBrush, strokeWidth,
                    item.Kind == GeometryKind.CircularSector, false,
                    BrushOf(item.FillColor, visualOpacity * (ghosted ? 0.08 : 0.14)));
            RenderFigureName(item, vertices);
            return;
        }
        if (item.Kind == GeometryKind.Angle && vertices.Count == 3)
        {
            RenderAngle(item, vertices, lineBrush, strokeWidth);
            return;
        }
        if (item.Kind == GeometryKind.Measurement)
        {
            RenderMeasurement(item, vertices);
            return;
        }
        // Preserve v0.1 documents with unlinked rectangle/ellipse/segment objects.
        if (item.PointIds.Count != 0) return;
        if (item.Kind == GeometryKind.Segment)
        {
            AddLine(item.X1, item.Y1, item.X2, item.Y2, lineBrush, strokeWidth);
            RenderFigureName(item, new List<Point> { new(item.X1, item.Y1), new(item.X2, item.Y2) });
            return;
        }
        if (item.Kind is GeometryKind.Rectangle or GeometryKind.Ellipse)
        {
            double left = System.Math.Min(item.X1, item.X2);
            double top = System.Math.Min(item.Y1, item.Y2);
            double width = System.Math.Max(1, System.Math.Abs(item.X2 - item.X1));
            double height = System.Math.Max(1, System.Math.Abs(item.Y2 - item.Y1));
            Shape shape = item.Kind == GeometryKind.Rectangle
                ? new Rectangle() : new Ellipse();
            shape.Width = width; shape.Height = height;
            shape.Stroke = lineBrush; shape.StrokeThickness = strokeWidth;
            shape.Fill = BrushOf(item.FillColor, visualOpacity * (ghosted ? 0.06 : 0.08));
            AddCanvasChild(shape, left, top);
            RenderFigureName(item, new List<Point> { new(item.X1, item.Y1), new(item.X2, item.Y2) });
        }
    }

    private void RenderSelectionHalo(GeometryItem item, IReadOnlyList<Point> vertices)
    {
        Brush halo = BrushOf("#64748B", 0.32);
        double width = item.Thickness + 7;
        if (item.Kind == GeometryKind.Segment && vertices.Count == 2)
        {
            AddLine(vertices[0].X, vertices[0].Y, vertices[1].X, vertices[1].Y, halo, width);
            return;
        }
        if (item.Kind is GeometryKind.Polyline or GeometryKind.Vector && vertices.Count >= 2)
        {
            AddCanvasChild(new Polyline
            {
                Points = new PointCollection(vertices), Stroke = halo,
                StrokeThickness = width, StrokeLineJoin = PenLineJoin.Round
            }, 0, 0);
            return;
        }
        if (item.Kind is GeometryKind.Line or GeometryKind.Ray && vertices.Count == 2)
        {
            var endpoints = ExtendedLineEndpoints(vertices[0], vertices[1], item.Kind == GeometryKind.Ray);
            if (endpoints is not null)
                AddLine(endpoints.Value.Start.X, endpoints.Value.Start.Y,
                    endpoints.Value.End.X, endpoints.Value.End.Y, halo, width);
            return;
        }
        if (item.Kind is GeometryKind.Triangle or GeometryKind.Polygon && vertices.Count >= 3)
        {
            AddCanvasChild(new Polygon
            {
                Points = new PointCollection(vertices), Stroke = halo,
                StrokeThickness = width, Fill = Brushes.Transparent,
                StrokeLineJoin = PenLineJoin.Round
            }, 0, 0);
            return;
        }
        if (item.Kind is GeometryKind.Rectangle or GeometryKind.Ellipse && vertices.Count == 2)
        {
            double left = System.Math.Min(vertices[0].X, vertices[1].X);
            double top = System.Math.Min(vertices[0].Y, vertices[1].Y);
            Shape shape = item.Kind == GeometryKind.Rectangle ? new Rectangle() : new Ellipse();
            shape.Width = System.Math.Max(1, System.Math.Abs(vertices[0].X - vertices[1].X));
            shape.Height = System.Math.Max(1, System.Math.Abs(vertices[0].Y - vertices[1].Y));
            shape.Stroke = halo; shape.StrokeThickness = width; shape.Fill = Brushes.Transparent;
            AddCanvasChild(shape, left, top);
            return;
        }
        if (item.Kind == GeometryKind.Ellipse && vertices.Count == 3)
        {
            var sampled = SampleEllipse(vertices[0], vertices[1], vertices[2]);
            if (sampled.Count > 2)
                AddCanvasChild(new Polyline
                {
                    Points = new PointCollection(sampled.Append(sampled[0])),
                    Stroke = halo, StrokeThickness = width
                }, 0, 0);
            return;
        }
        if (item.Kind == GeometryKind.Hyperbola && vertices.Count == 3)
        {
            foreach (var branch in SampleHyperbola(vertices[0], vertices[1], vertices[2]))
                AddCanvasChild(new Polyline { Points = new PointCollection(branch), Stroke = halo, StrokeThickness = width }, 0, 0);
            return;
        }
        if (item.Kind == GeometryKind.Parabola && vertices.Count == 3)
        {
            AddCanvasChild(new Polyline { Points = new PointCollection(SampleParabola(vertices[0], vertices[1], vertices[2])), Stroke = halo, StrokeThickness = width }, 0, 0);
            return;
        }
        if (item.Kind == GeometryKind.Conic && vertices.Count == 5)
        {
            foreach (var branch in SampleConic(vertices))
                AddCanvasChild(new Polyline { Points = new PointCollection(branch), Stroke = halo, StrokeThickness = width }, 0, 0);
            return;
        }
        if (item.Kind == GeometryKind.Circle && vertices.Count >= 2)
        {
            double radius = (vertices[1] - vertices[0]).Length;
            AddCanvasChild(new Ellipse
            {
                Width = radius * 2, Height = radius * 2,
                Stroke = halo, StrokeThickness = width, Fill = Brushes.Transparent
            }, vertices[0].X - radius, vertices[0].Y - radius);
            return;
        }
        if (item.Kind == GeometryKind.Semicircle && vertices.Count == 2)
        {
            Point center = new((vertices[0].X + vertices[1].X) / 2,
                (vertices[0].Y + vertices[1].Y) / 2);
            AddArc(center, vertices[0], vertices[1], halo, width, false, false);
            return;
        }
        if (item.Kind is GeometryKind.CircularArc or GeometryKind.CircularSector && vertices.Count >= 3)
        {
            if (vertices.Count >= 4 && item.Expression == "Circumcircular")
                AddCanvasChild(new Polyline
                {
                    Points = new PointCollection(SampleCircumArc(vertices[0], vertices[1], vertices[3], vertices[2])),
                    Stroke = halo, StrokeThickness = width
                }, 0, 0);
            else AddArc(vertices[0], vertices[1], vertices[2], halo, width,
                    item.Kind == GeometryKind.CircularSector, false, Brushes.Transparent);
        }
    }

    private void AddArc(Point center, Point start, Point directionPoint, Brush stroke,
        double thickness, bool sector, bool largeArc, Brush? fill = null)
    {
        double radius = (start - center).Length;
        Vector endDirection = directionPoint - center;
        if (radius < 0.001 || endDirection.LengthSquared < 0.001) return;
        endDirection.Normalize();
        Point end = center + endDirection * radius;
        Vector a = start - center, b = end - center;
        bool clockwise = a.X * b.Y - a.Y * b.X >= 0;
        var figure = new PathFigure
        {
            StartPoint = sector ? center : start,
            IsClosed = sector
        };
        if (sector) figure.Segments.Add(new LineSegment(start, true));
        figure.Segments.Add(new ArcSegment(end, new Size(radius, radius), 0, largeArc,
            clockwise ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true));
        if (sector) figure.Segments.Add(new LineSegment(center, true));
        AddCanvasChild(new System.Windows.Shapes.Path
        {
            Data = new PathGeometry(new[] { figure }), Stroke = stroke,
            StrokeThickness = thickness, Fill = sector ? fill : Brushes.Transparent
        }, 0, 0);
    }

    private void RenderAngle(GeometryItem item, IReadOnlyList<Point> points,
        Brush stroke, double thickness)
    {
        Point a = points[0], vertex = points[1], c = points[2];
        Vector first = a - vertex, second = c - vertex;
        if (first.LengthSquared < 0.001 || second.LengthSquared < 0.001) return;
        first.Normalize(); second.Normalize();
        const double radius = 30;
        Point start = vertex + first * radius;
        Point end = vertex + second * radius;
        double degrees = GeometryMeasurementService.AngleDegrees(_document!, item);
        AddLine(vertex.X, vertex.Y, start.X, start.Y, stroke, System.Math.Max(1, thickness - 1));
        AddLine(vertex.X, vertex.Y, end.X, end.Y, stroke, System.Math.Max(1, thickness - 1));
        AddArc(vertex, start, end, stroke, thickness, false, false);
        Vector middle = first + second;
        if (middle.LengthSquared < 0.001) middle = new Vector(-first.Y, first.X);
        middle.Normalize();
        AddCanvasChild(new TextBlock
        {
            Text = $"{degrees:0.#}°", Foreground = stroke, FontWeight = FontWeights.SemiBold,
            Background = BrushOf("#FFFFFF", 0.86), Padding = new Thickness(3, 1, 3, 1)
        }, vertex.X + middle.X * 48, vertex.Y + middle.Y * 48);
    }

    private void RenderMeasurement(GeometryItem item, IReadOnlyList<Point> points)
    {
        if (points.Count == 0) return;
        double measured = GeometryMeasurementService.Measure(_document!, item);
        string value = item.Expression == "Slope"
            ? double.IsInfinity(measured) ? "m = ∞" : $"m = {measured:0.###}"
            : $"{measured:0.##}";
        Point anchor = new(points.Average(p => p.X), points.Average(p => p.Y));
        AddCanvasChild(new TextBlock
        {
            Text = value,
            Foreground = BrushOf(item.IsVisible ? item.Color : "#64748B",
                item.IsVisible ? item.Opacity : item.Opacity * 0.24),
            FontSize = 14, FontWeight = FontWeights.SemiBold,
            Background = BrushOf("#FFFFFF", item.IsVisible ? 0.9 : 0.36),
            Padding = new Thickness(5, 2, 5, 2)
        }, anchor.X + 9, anchor.Y + 9);
    }

    private static List<Point> SampleEllipse(Point focusA, Point focusB, Point through)
    {
        double major = ((through - focusA).Length + (through - focusB).Length) / 2;
        Point center = new((focusA.X + focusB.X) / 2, (focusA.Y + focusB.Y) / 2);
        double focal = (focusB - focusA).Length / 2;
        double minorSquared = major * major - focal * focal;
        if (major < 0.001 || minorSquared <= 0.001) return new();
        double minor = System.Math.Sqrt(minorSquared);
        double rotation = System.Math.Atan2(focusB.Y - focusA.Y, focusB.X - focusA.X);
        var result = new List<Point>();
        for (int i = 0; i < 96; i++)
        {
            double angle = 2 * System.Math.PI * i / 96;
            double x = major * System.Math.Cos(angle), y = minor * System.Math.Sin(angle);
            result.Add(new Point(center.X + x * System.Math.Cos(rotation) - y * System.Math.Sin(rotation),
                center.Y + x * System.Math.Sin(rotation) + y * System.Math.Cos(rotation)));
        }
        return result;
    }

    private static IReadOnlyList<IReadOnlyList<Point>> SampleHyperbola(Point focusA, Point focusB, Point through)
    {
        Point center = new((focusA.X + focusB.X) / 2, (focusA.Y + focusB.Y) / 2);
        double c = (focusB - focusA).Length / 2;
        double a = System.Math.Abs((through - focusA).Length - (through - focusB).Length) / 2;
        if (c < 0.001 || a < 0.001 || a >= c) return [];
        double b = System.Math.Sqrt(c * c - a * a);
        double rotation = System.Math.Atan2(focusB.Y - focusA.Y, focusB.X - focusA.X);
        Point Rotate(double x, double y) => new(
            center.X + x * System.Math.Cos(rotation) - y * System.Math.Sin(rotation),
            center.Y + x * System.Math.Sin(rotation) + y * System.Math.Cos(rotation));
        var positive = new List<Point>();
        var negative = new List<Point>();
        for (int i = 0; i <= 160; i++)
        {
            double t = -2.8 + 5.6 * i / 160;
            double x = a * System.Math.Cosh(t), y = b * System.Math.Sinh(t);
            positive.Add(Rotate(x, y)); negative.Add(Rotate(-x, y));
        }
        return [positive, negative];
    }

    private static List<Point> SampleParabola(Point focus, Point directrixA, Point directrixB)
    {
        Vector tangent = directrixB - directrixA;
        if (tangent.LengthSquared < 0.001) return [];
        tangent.Normalize();
        Vector normal = new(-tangent.Y, tangent.X);
        double signedDistance = Vector.Multiply(focus - directrixA, normal);
        if (System.Math.Abs(signedDistance) < 0.001) return [];
        if (signedDistance < 0) { normal = -normal; signedDistance = -signedDistance; }
        Point projection = focus - normal * signedDistance;
        double span = System.Math.Min(900, System.Math.Max(260, signedDistance * 5));
        var result = new List<Point>();
        for (int i = 0; i <= 180; i++)
        {
            double t = -span + 2 * span * i / 180;
            double normalOffset = (t * t + signedDistance * signedDistance) / (2 * signedDistance);
            result.Add(projection + tangent * t + normal * normalOffset);
        }
        return result;
    }

    private static List<Point> SampleCircumArc(Point center, Point start, Point through, Point end)
    {
        double startAngle = System.Math.Atan2(start.Y - center.Y, start.X - center.X);
        double throughAngle = System.Math.Atan2(through.Y - center.Y, through.X - center.X);
        double endAngle = System.Math.Atan2(end.Y - center.Y, end.X - center.X);
        static double Positive(double value)
        {
            value %= 2 * System.Math.PI;
            return value < 0 ? value + 2 * System.Math.PI : value;
        }
        double ccwSweep = Positive(endAngle - startAngle);
        bool middleOnCcw = Positive(throughAngle - startAngle) <= ccwSweep + 1e-8;
        double sweep = middleOnCcw ? ccwSweep : ccwSweep - 2 * System.Math.PI;
        double radius = (start - center).Length;
        int segments = System.Math.Max(12, (int)(System.Math.Abs(sweep) * 32));
        var result = new List<Point>();
        for (int i = 0; i <= segments; i++)
        {
            double angle = startAngle + sweep * i / segments;
            result.Add(new Point(center.X + radius * System.Math.Cos(angle),
                center.Y + radius * System.Math.Sin(angle)));
        }
        return result;
    }

    private static IReadOnlyList<IReadOnlyList<Point>> SampleConic(IReadOnlyList<Point> points)
    {
        if (!TryFitConic(points, out double[] coefficients)) return [];
        const int samples = 720;
        var upper = new List<Point>();
        var lower = new List<Point>();
        var result = new List<IReadOnlyList<Point>>();
        void Append(List<Point> branch, Point? value)
        {
            if (value is null || (branch.Count > 0 && (branch[^1] - value.Value).Length > 120))
            {
                if (branch.Count > 1) result.Add(branch.ToList());
                branch.Clear();
            }
            if (value is not null) branch.Add(value.Value);
        }
        for (int i = 0; i <= samples; i++)
        {
            double x = PageWidth * i / samples;
            double a = coefficients[2];
            double b = coefficients[1] * x + coefficients[4];
            double c = coefficients[0] * x * x + coefficients[3] * x + coefficients[5];
            Point? first = null, second = null;
            if (System.Math.Abs(a) < 1e-10)
            {
                if (System.Math.Abs(b) > 1e-10) first = new Point(x, -c / b);
            }
            else
            {
                double discriminant = b * b - 4 * a * c;
                if (discriminant >= 0)
                {
                    double root = System.Math.Sqrt(discriminant);
                    double y1 = (-b - root) / (2 * a), y2 = (-b + root) / (2 * a);
                    first = new Point(x, System.Math.Min(y1, y2));
                    second = new Point(x, System.Math.Max(y1, y2));
                }
            }
            if (first is Point p1 && (!double.IsFinite(p1.Y) || p1.Y < -2000 || p1.Y > 10000)) first = null;
            if (second is Point p2 && (!double.IsFinite(p2.Y) || p2.Y < -2000 || p2.Y > 10000)) second = null;
            Append(upper, first); Append(lower, second);
        }
        Append(upper, null); Append(lower, null);
        return result;
    }

    private static bool TryFitConic(IReadOnlyList<Point> points, out double[] coefficients)
    {
        coefficients = new double[6];
        if (points.Count != 5) return false;
        var matrix = new double[5, 6];
        for (int row = 0; row < 5; row++)
        {
            double x = points[row].X, y = points[row].Y;
            matrix[row, 0] = x * x; matrix[row, 1] = x * y; matrix[row, 2] = y * y;
            matrix[row, 3] = x; matrix[row, 4] = y; matrix[row, 5] = 1;
        }
        var pivots = new List<int>();
        int pivotRow = 0;
        for (int column = 0; column < 6 && pivotRow < 5; column++)
        {
            int best = pivotRow;
            for (int row = pivotRow + 1; row < 5; row++)
                if (System.Math.Abs(matrix[row, column]) > System.Math.Abs(matrix[best, column])) best = row;
            if (System.Math.Abs(matrix[best, column]) < 1e-9) continue;
            for (int c = column; c < 6; c++)
                (matrix[pivotRow, c], matrix[best, c]) = (matrix[best, c], matrix[pivotRow, c]);
            double divisor = matrix[pivotRow, column];
            for (int c = column; c < 6; c++) matrix[pivotRow, c] /= divisor;
            for (int row = 0; row < 5; row++)
            {
                if (row == pivotRow) continue;
                double factor = matrix[row, column];
                for (int c = column; c < 6; c++) matrix[row, c] -= factor * matrix[pivotRow, c];
            }
            pivots.Add(column); pivotRow++;
        }
        if (pivots.Count < 5) return false;
        int free = Enumerable.Range(0, 6).First(column => !pivots.Contains(column));
        coefficients[free] = 1;
        for (int row = pivots.Count - 1; row >= 0; row--)
        {
            int column = pivots[row];
            double value = 0;
            for (int c = column + 1; c < 6; c++) value += matrix[row, c] * coefficients[c];
            coefficients[column] = -value;
        }
        return coefficients.All(double.IsFinite) && coefficients.Any(value => System.Math.Abs(value) > 1e-9);
    }

    private void RenderFigureName(GeometryItem item, IReadOnlyList<Point> points)
    {
        if (!item.ShowLabel || string.IsNullOrWhiteSpace(item.Name) || points.Count == 0) return;
        double x = points.Average(p => p.X);
        double y = points.Average(p => p.Y);
        AddCanvasChild(new TextBlock
        {
            Text = GeometryNameService.ToDisplayName(item.Name),
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = BrushOf(item.IsVisible ? item.Color : "#64748B",
                item.IsVisible ? item.Opacity : item.Opacity * 0.24),
            Background = BrushOf("#FFFFFF", item.IsVisible ? 0.88 : 0.36),
            Padding = new Thickness(3, 1, 3, 1)
        }, x + 8 + item.LabelOffsetX, y + 8 + item.LabelOffsetY);
    }

    private void RenderGraphCard(GeometryItem item)
    {
        double width = item.X2 > 120 ? item.X2 : 520;
        double height = item.Y2 > 120 ? item.Y2 : 350;
        var grid = new Grid { Width = width, Height = height, Background = Brushes.White };
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(37) });
        grid.RowDefinitions.Add(new RowDefinition());
        var header = new TextBlock
        {
            Text = $"  f(x) = {item.Expression}     •  Move tool to reposition",
            FontSize = 15, FontWeight = FontWeights.SemiBold,
            Foreground = BrushOf("#1D4ED8"), VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetRow(header, 0);
        grid.Children.Add(header);

        double plotWidth = width - 16, plotHeight = height - 48;
        var plane = new Canvas
        {
            Width = plotWidth, Height = plotHeight,
            Background = BrushOf("#FAFCFF"), ClipToBounds = true,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top
        };
        Grid.SetRow(plane, 1);
        grid.Children.Add(plane);
        double ox = plotWidth / 2, oy = plotHeight / 2;
        const double step = 35;
        void PlaneLine(double x1, double y1, double x2, double y2, Brush brush, double thickness)
        {
            plane.Children.Add(new Line
            {
                X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
                Stroke = brush, StrokeThickness = thickness
            });
        }
        for (double x = ox % step; x <= plotWidth; x += step)
            PlaneLine(x, 0, x, plotHeight, BrushOf("#E9EEF7"), 0.7);
        for (double y = oy % step; y <= plotHeight; y += step)
            PlaneLine(0, y, plotWidth, y, BrushOf("#E9EEF7"), 0.7);
        PlaneLine(0, oy, plotWidth, oy, BrushOf("#64748B"), 1.4);
        PlaneLine(ox, 0, ox, plotHeight, BrushOf("#64748B"), 1.4);

        try
        {
            var f = ExpressionEvaluator.Compile(item.Expression);
            var points = new PointCollection();
            void Flush()
            {
                if (points.Count > 1)
                    plane.Children.Add(new Polyline
                    {
                        Points = points, Stroke = BrushOf(item.Color),
                        StrokeThickness = 2.6
                    });
                points = new PointCollection();
            }
            for (double px = 0; px <= plotWidth; px += 2)
            {
                double py;
                try { py = oy - step * f((px - ox) / step); }
                catch (ArithmeticException) { Flush(); continue; }
                if (!double.IsFinite(py) || py < -plotHeight || py > plotHeight * 2)
                {
                    Flush();
                    continue;
                }
                if (points.Count > 0 && System.Math.Abs(py - points[^1].Y) > plotHeight * 0.45)
                    Flush();
                points.Add(new Point(px, py));
            }
            Flush();
        }
        catch (FormatException)
        {
            plane.Children.Add(new TextBlock { Text = "Invalid function", Foreground = Brushes.Red });
        }
        var border = new Border
        {
            Width = width, Height = height, Child = grid,
            BorderBrush = _selectedItemId == item.Id ? Brushes.OrangeRed : BrushOf("#93C5FD"),
            BorderThickness = new Thickness(_selectedItemId == item.Id ? 3 : 2),
            Background = Brushes.White, CornerRadius = new CornerRadius(7),
            ClipToBounds = true
        };
        AddCanvasChild(border, item.X1, item.Y1);
    }

    private static double SegmentDistance(Point p, Point a, Point b)
    {
        Vector ab = b - a, ap = p - a;
        double denom = ab.LengthSquared;
        double t = denom < 0.001 ? 0 : System.Math.Clamp(Vector.Multiply(ap, ab) / denom, 0, 1);
        return (p - (a + t * ab)).Length;
    }

    private static bool IsInsidePolygon(Point position, IReadOnlyList<Point> points)
    {
        bool inside = false;
        for (int i = 0, j = points.Count - 1; i < points.Count; j = i++)
        {
            Point a = points[i], b = points[j];
            if ((a.Y > position.Y) != (b.Y > position.Y) &&
                position.X < (b.X - a.X) * (position.Y - a.Y) /
                (b.Y - a.Y + double.Epsilon) + a.X)
                inside = !inside;
        }
        return inside;
    }

    private (Point Start, Point End)? ExtendedLineEndpoints(Point a, Point b, bool ray)
    {
        Vector direction = b - a;
        if (direction.LengthSquared < 0.001) return null;

        int page = PageIndexForY(a.Y);
        double top = PageTop(page), bottom = top + PageHeightAt(page);
        var hits = new List<(double T, Point Point)>();

        void Add(double t)
        {
            if (!double.IsFinite(t) || (ray && t < -0.0001)) return;
            Point p = a + t * direction;
            if (p.X < -0.01 || p.X > PageWidth + 0.01 || p.Y < top - 0.01 || p.Y > bottom + 0.01)
                return;
            if (!hits.Any(h => (h.Point - p).Length < 0.1)) hits.Add((t, p));
        }

        if (System.Math.Abs(direction.X) > 0.0001)
        {
            Add((0 - a.X) / direction.X);
            Add((PageWidth - a.X) / direction.X);
        }
        if (System.Math.Abs(direction.Y) > 0.0001)
        {
            Add((top - a.Y) / direction.Y);
            Add((bottom - a.Y) / direction.Y);
        }

        if (ray)
        {
            var end = hits.OrderByDescending(h => h.T).FirstOrDefault();
            return end.Point == default && hits.Count == 0 ? null : (a, end.Point);
        }
        if (hits.Count < 2) return null;
        var ordered = hits.OrderBy(h => h.T).ToList();
        return (ordered[0].Point, ordered[^1].Point);
    }

    private GeometryPoint? HitPoint(Point position) =>
        _document?.Points.Where(p =>
                (p.IsVisible || (_tool == ToolMode.ShowHideObject && !IsInternalHelper(p))) &&
                (PositionOf(p) - position).Length < 17)
            .OrderBy(p => (PositionOf(p) - position).Length).FirstOrDefault();

    private static bool IsInternalHelper(GeometryPoint point) =>
        (point.Kind is GeometryPointKind.ParallelHelper or GeometryPointKind.PerpendicularHelper or
            GeometryPointKind.AngleBisectorHelper or GeometryPointKind.Circumcenter or
            GeometryPointKind.CopyDistance or GeometryPointKind.PolarFoot or
            GeometryPointKind.BestFitAnchor or GeometryPointKind.BestFitDirection) &&
        !point.IsVisible && !point.ShowLabel;

    private void RefreshObjectList()
    {
        if (_document is null) return;
        _suppressObjectList = true;
        try
        {
            _viewModel.Objects.Clear();
            foreach (var point in _document.Points.Where(point => !IsInternalHelper(point)))
                _viewModel.Objects.Add(new GeometryObjectListEntry(
                    point.Id, true, GeometryNameService.ToDisplayName(point.Label), point.Kind == GeometryPointKind.Free ? "Point" : point.Kind.ToString(),
                    point.IsVisible, point.IsLocked, Color: point.Color));
            foreach (var item in _document.Geometry.Where(item => item.Kind != GeometryKind.Function))
                _viewModel.Objects.Add(new GeometryObjectListEntry(
                    item.Id, false, string.IsNullOrWhiteSpace(item.Name) ? item.Kind.ToString() : GeometryNameService.ToDisplayName(item.Name),
                    item.Kind.ToString(), item.IsVisible, item.IsLocked, Color: item.Color));
            foreach (var text in _document.TextWidgets)
                _viewModel.Objects.Add(new GeometryObjectListEntry(
                    text.Id, false,
                    text.Kind is TextWidgetKind.ValueTable or TextWidgetKind.VariationTable or TextWidgetKind.Equation ? text.Name : text.Text.Replace('\n', ' ').Trim(),
                    text.Kind switch
                    {
                        TextWidgetKind.ValueTable => "Value table",
                        TextWidgetKind.VariationTable => "Variation table",
                        TextWidgetKind.Equation => "Math equation",
                        _ => "Text box"
                    },
                    text.IsVisible, text.IsLocked, "Text"));
            foreach (var image in _document.ImageWidgets)
                _viewModel.Objects.Add(new GeometryObjectListEntry(
                    image.Id, false, image.Name, "Image", image.IsVisible, image.IsLocked, "Image"));
            foreach (var graph in _document.Graphs)
            {
                _viewModel.Objects.Add(new GeometryObjectListEntry(
                    graph.Id, false, graph.Name, "Graph", graph.IsVisible, graph.IsLocked, "Graph"));
                foreach (var expression in graph.Expressions)
                    _viewModel.Objects.Add(new GeometryObjectListEntry(
                        expression.Id, false, $"{GeometryNameService.ToDisplayName(expression.Name)}: y = {DisplayGraphExpression(expression.Expression)}",
                        "Function", expression.IsVisible, false, "GraphExpression", expression.Color));
                foreach (var analysis in graph.Analysis)
                    _viewModel.Objects.Add(new GeometryObjectListEntry(
                        analysis.Id, false, string.IsNullOrWhiteSpace(analysis.Label) ? analysis.Kind.ToString() : analysis.Label,
                        analysis.Kind.ToString(), analysis.IsVisible, false, "GraphAnalysis", analysis.Color));
            }
            SyncObjectListSelection();
        }
        finally { _suppressObjectList = false; }
    }

    private void SyncObjectListSelection()
    {
        if (_suppressObjectList) return;
        var selected = SelectedPointIds().Concat(SelectedItemIds())
            .Concat(_selectedTextWidgetId is Guid textId ? new[] { textId } : Array.Empty<Guid>())
            .Concat(_selectedImageWidgetId is Guid imageId ? new[] { imageId } : Array.Empty<Guid>())
            .Concat(_selectedGraphId is Guid graphId ? new[] { graphId } : Array.Empty<Guid>())
            .Concat(_selectedGraphExpressionId is Guid expressionId ? new[] { expressionId } : Array.Empty<Guid>())
            .Concat(_selectedGraphAnalysisId is Guid analysisId ? new[] { analysisId } : Array.Empty<Guid>())
            .ToHashSet();
        var current = ObjectList.SelectedItems.Cast<GeometryObjectListEntry>()
            .Select(entry => entry.Id).ToHashSet();
        if (current.SetEquals(selected)) return;
        _suppressObjectList = true;
        try
        {
            ObjectList.SelectedItems.Clear();
            foreach (var entry in _viewModel.Objects.Where(entry => selected.Contains(entry.Id)))
                ObjectList.SelectedItems.Add(entry);
        }
        finally { _suppressObjectList = false; }
    }

    private void ObjectList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressObjectList) return;
        ClearGeometrySelection();
        _selectedGraphId = null;
        _selectedGraphExpressionId = null;
        _selectedGraphAnalysisId = null;
        foreach (var entry in ObjectList.SelectedItems.Cast<GeometryObjectListEntry>())
        {
            if (entry.ObjectType == "Text") _selectedTextWidgetId = entry.Id;
            else if (entry.ObjectType == "Image") _selectedImageWidgetId = entry.Id;
            else if (entry.ObjectType == "Graph") _selectedGraphId = entry.Id;
            else if (entry.ObjectType == "GraphExpression")
            {
                _selectedGraphExpressionId = entry.Id;
                _selectedGraphId = _document?.Graphs.FirstOrDefault(graph =>
                    graph.Expressions.Any(expression => expression.Id == entry.Id))?.Id;
            }
            else if (entry.ObjectType == "GraphAnalysis")
            {
                _selectedGraphAnalysisId = entry.Id;
                _selectedGraphId = _document?.Graphs.FirstOrDefault(graph =>
                    graph.Analysis.Any(analysis => analysis.Id == entry.Id))?.Id;
            }
            else if (entry.IsPoint) _selectedPointIds.Add(entry.Id);
            else _selectedItemIds.Add(entry.Id);
        }
        if (ObjectList.SelectedItem is GeometryObjectListEntry primary)
        {
            _selectedPointId = primary.ObjectType == "Geometry" && primary.IsPoint ? primary.Id : null;
            _selectedItemId = primary.ObjectType == "Geometry" && !primary.IsPoint ? primary.Id : null;
        }
        PropertiesPanel.Visibility = Visibility.Collapsed;
        RenderNotebook();
    }

    private void ObjectList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ObjectList.SelectedItem is GeometryObjectListEntry { ObjectType: "Graph" or "GraphExpression" or "GraphAnalysis" } &&
            SelectedGraph is { } graph)
        {
            OpenGraphEditor(graph);
            return;
        }
        if (SelectionCount == 1 && ObjectList.SelectedItem is GeometryObjectListEntry) ShowPropertiesPanel();
    }

    private void ObjectVisibility_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || sender is not Button { Tag: GeometryObjectListEntry entry }) return;
        if (entry.ObjectType == "Text")
        {
            var widget = _document.TextWidgets.FirstOrDefault(candidate => candidate.Id == entry.Id);
            if (widget is null) return;
            widget.IsVisible = !widget.IsVisible;
        }
        else if (entry.ObjectType == "Image")
        {
            var widget = _document.ImageWidgets.FirstOrDefault(candidate => candidate.Id == entry.Id);
            if (widget is null) return;
            widget.IsVisible = !widget.IsVisible;
        }
        else if (entry.ObjectType == "Graph")
        {
            var graph = _document.Graphs.FirstOrDefault(candidate => candidate.Id == entry.Id);
            if (graph is null) return;
            graph.IsVisible = !graph.IsVisible;
        }
        else if (entry.ObjectType == "GraphExpression")
        {
            var expression = _document.Graphs.SelectMany(graph => graph.Expressions)
                .FirstOrDefault(candidate => candidate.Id == entry.Id);
            if (expression is null) return;
            expression.IsVisible = !expression.IsVisible;
        }
        else if (entry.ObjectType == "GraphAnalysis")
        {
            var analysis = _document.Graphs.SelectMany(graph => graph.Analysis)
                .FirstOrDefault(candidate => candidate.Id == entry.Id);
            if (analysis is null) return;
            analysis.IsVisible = !analysis.IsVisible;
        }
        else if (entry.IsPoint)
        {
            var point = _document.Points.FirstOrDefault(candidate => candidate.Id == entry.Id);
            if (point is null) return;
            point.IsVisible = !point.IsVisible;
        }
        else
        {
            var item = _document.Geometry.FirstOrDefault(candidate => candidate.Id == entry.Id);
            if (item is null) return;
            item.IsVisible = !item.IsVisible;
        }
        RecordChange();
        RenderNotebook();
        e.Handled = true;
    }

    private void ObjectLock_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || sender is not Button { Tag: GeometryObjectListEntry entry }) return;
        if (entry.ObjectType == "Text")
        {
            var widget = _document.TextWidgets.FirstOrDefault(candidate => candidate.Id == entry.Id);
            if (widget is null) return;
            widget.IsLocked = !widget.IsLocked;
        }
        else if (entry.ObjectType == "Image")
        {
            var widget = _document.ImageWidgets.FirstOrDefault(candidate => candidate.Id == entry.Id);
            if (widget is null) return;
            widget.IsLocked = !widget.IsLocked;
        }
        else if (entry.ObjectType == "Graph")
        {
            var graph = _document.Graphs.FirstOrDefault(candidate => candidate.Id == entry.Id);
            if (graph is null) return;
            graph.IsLocked = !graph.IsLocked;
        }
        else if (entry.ObjectType is "GraphExpression" or "GraphAnalysis")
        {
            _viewModel.StatusText = "Function and analysis objects follow their graph card";
            return;
        }
        else if (entry.IsPoint)
        {
            var point = _document.Points.FirstOrDefault(candidate => candidate.Id == entry.Id);
            if (point is null) return;
            point.IsLocked = !point.IsLocked;
        }
        else
        {
            var item = _document.Geometry.FirstOrDefault(candidate => candidate.Id == entry.Id);
            if (item is null) return;
            item.IsLocked = !item.IsLocked;
        }
        RecordChange();
        RenderNotebook();
        e.Handled = true;
    }

    private GeometryItem? HitItem(Point position)
    {
        if (_document is null) return null;
        GeometryItem? filledPolygon = null;
        foreach (var item in _document.Geometry.AsEnumerable().Reverse().Where(item =>
                     item.IsVisible || _tool == ToolMode.ShowHideObject).OrderBy(ItemHitPriority))
        {
            if (item.Kind == GeometryKind.Function)
            {
                continue;
            }
            var pts = ItemPoints(item);
            if (item.Kind == GeometryKind.Segment && pts.Count == 2 &&
                SegmentDistance(position, pts[0], pts[1]) < 12) return item;
            if (item.Kind is GeometryKind.Polyline or GeometryKind.Vector && pts.Count >= 2 &&
                Enumerable.Range(0, pts.Count - 1).Any(i =>
                    SegmentDistance(position, pts[i], pts[i + 1]) < 12)) return item;
            if (item.Kind is GeometryKind.Line or GeometryKind.Ray && pts.Count == 2)
            {
                var endpoints = ExtendedLineEndpoints(pts[0], pts[1], item.Kind == GeometryKind.Ray);
                if (endpoints is not null &&
                    SegmentDistance(position, endpoints.Value.Start, endpoints.Value.End) < 12)
                    return item;
            }
            if ((item.Kind == GeometryKind.Triangle && pts.Count == 3) ||
                (item.Kind == GeometryKind.Polygon && pts.Count >= 3))
            {
                bool nearEdge = Enumerable.Range(0, pts.Count).Any(i =>
                    SegmentDistance(position, pts[i], pts[(i + 1) % pts.Count]) < 12);
                if (nearEdge) return item;
                if (filledPolygon is null && IsInsidePolygon(position, pts)) filledPolygon = item;
                continue;
            }
            if (item.Kind == GeometryKind.Circle && pts.Count >= 2 &&
                System.Math.Abs((pts[1] - pts[0]).Length - (position - pts[0]).Length) < 12)
                return item;
            if (item.Kind == GeometryKind.Semicircle && pts.Count == 2)
            {
                Point center = new((pts[0].X + pts[1].X) / 2, (pts[0].Y + pts[1].Y) / 2);
                if (System.Math.Abs((pts[0] - center).Length - (position - center).Length) < 12)
                    return item;
            }
            if (item.Kind is GeometryKind.CircularArc or GeometryKind.CircularSector && pts.Count >= 3 &&
                System.Math.Abs((pts[1] - pts[0]).Length - (position - pts[0]).Length) < 12)
                return item;
            if (item.Kind == GeometryKind.Angle && pts.Count == 3 &&
                ((position - pts[1]).Length < 55 ||
                 SegmentDistance(position, pts[1], pts[0]) < 10 ||
                 SegmentDistance(position, pts[1], pts[2]) < 10)) return item;
            if (item.Kind == GeometryKind.Ellipse && pts.Count == 3)
            {
                var sampled = SampleEllipse(pts[0], pts[1], pts[2]);
                if (sampled.Count > 2 && Enumerable.Range(0, sampled.Count).Any(i =>
                    SegmentDistance(position, sampled[i], sampled[(i + 1) % sampled.Count]) < 12))
                    return item;
            }
            if (item.Kind == GeometryKind.Hyperbola && pts.Count == 3 &&
                SampleHyperbola(pts[0], pts[1], pts[2]).Any(branch => IsNearPath(position, branch, false)))
                return item;
            if (item.Kind == GeometryKind.Parabola && pts.Count == 3 &&
                IsNearPath(position, SampleParabola(pts[0], pts[1], pts[2]), false))
                return item;
            if (item.Kind == GeometryKind.Conic && pts.Count == 5 &&
                SampleConic(pts).Any(branch => IsNearPath(position, branch, false)))
                return item;
            if (item.Kind == GeometryKind.Measurement && pts.Count > 0)
            {
                Point anchor = new(pts.Average(p => p.X), pts.Average(p => p.Y));
                if ((position - anchor).Length < 35) return item;
            }
            if ((pts.Count == 0 || pts.Count == 2) &&
                item.Kind is GeometryKind.Rectangle or GeometryKind.Ellipse or GeometryKind.Segment)
            {
                double x1 = pts.Count == 2 ? pts[0].X : item.X1;
                double y1 = pts.Count == 2 ? pts[0].Y : item.Y1;
                double x2 = pts.Count == 2 ? pts[1].X : item.X2;
                double y2 = pts.Count == 2 ? pts[1].Y : item.Y2;
                double left = System.Math.Min(x1, x2), right = System.Math.Max(x1, x2);
                double top = System.Math.Min(y1, y2), bottom = System.Math.Max(y1, y2);
                if (position.X >= left - 10 && position.X <= right + 10 &&
                    position.Y >= top - 10 && position.Y <= bottom + 10) return item;
            }
        }
        return filledPolygon;
    }

    private static int ItemHitPriority(GeometryItem item) => item.Kind switch
    {
        // A finite object wins over an infinite one on the same path, matching
        // GeoGebra's Segment-first selection behaviour.
        GeometryKind.Segment => 0,
        GeometryKind.Polyline or GeometryKind.Vector => 1,
        GeometryKind.Polygon or GeometryKind.Triangle => 2,
        GeometryKind.Circle or GeometryKind.Semicircle or GeometryKind.CircularArc or
            GeometryKind.CircularSector => 3,
        GeometryKind.Line or GeometryKind.Ray => 4,
        _ => 2
    };

    private static bool IsNearPath(Point position, IReadOnlyList<Point> points, bool closed)
    {
        if (points.Count < 2) return false;
        int segments = closed ? points.Count : points.Count - 1;
        return Enumerable.Range(0, segments).Any(index =>
            SegmentDistance(position, points[index], points[(index + 1) % points.Count]) < 12);
    }

    private GeometryItem? HitSelectableItem(Point position)
    {
        if (_document is null) return null;
        var hit = HitItem(position);
        if (hit?.Kind != GeometryKind.Segment || hit.PointIds.Count != 2) return hit;

        var segmentPoints = ItemPoints(hit);
        if (segmentPoints.Count != 2 ||
            SegmentDistance(position, segmentPoints[0], segmentPoints[1]) <= 5)
            return hit;

        // A polygon side has a generous hit target, but its inner half must not
        // swallow the polygon fill. Within 5 px select the side; farther inside
        // select the owning polygon. Unrelated segments keep normal priority.
        if (hit.OwnerId is Guid ownerId)
        {
            var polygon = _document.Geometry.FirstOrDefault(item => item.Id == ownerId &&
                (item.IsVisible || _tool == ToolMode.ShowHideObject) &&
                item.Kind is GeometryKind.Polygon or GeometryKind.Triangle);
            if (polygon is not null && IsInsidePolygon(position, ItemPoints(polygon))) return polygon;
        }
        return hit;
    }

    private List<GeometryItem> HitAlternativeItems(Point position)
    {
        if (_document is null) return [];
        bool visible(GeometryItem item) => item.IsVisible || _tool == ToolMode.ShowHideObject;
        bool hit(GeometryItem item)
        {
            var points = ItemPoints(item);
            if (item.Kind == GeometryKind.Segment && points.Count == 2)
                return SegmentDistance(position, points[0], points[1]) < 12;
            if (item.Kind is GeometryKind.Line or GeometryKind.Ray && points.Count == 2)
            {
                var ends = ExtendedLineEndpoints(points[0], points[1], item.Kind == GeometryKind.Ray);
                return ends is not null && SegmentDistance(position, ends.Value.Start, ends.Value.End) < 12;
            }
            if (item.Kind is GeometryKind.Polyline or GeometryKind.Vector && points.Count >= 2)
                return Enumerable.Range(0, points.Count - 1).Any(index =>
                    SegmentDistance(position, points[index], points[index + 1]) < 12);
            if (item.Kind is GeometryKind.Polygon or GeometryKind.Triangle && points.Count >= 3)
                return IsInsidePolygon(position, points) || Enumerable.Range(0, points.Count).Any(index =>
                    SegmentDistance(position, points[index], points[(index + 1) % points.Count]) < 12);
            if (item.Kind == GeometryKind.Circle && points.Count >= 2)
                return System.Math.Abs((points[1] - points[0]).Length - (position - points[0]).Length) < 12;
            return false;
        }

        return _document.Geometry.AsEnumerable().Reverse().Where(item => visible(item) && hit(item))
            .OrderBy(ItemHitPriority).ToList();
    }

    private bool IsPointerOverToolInput(Point position)
    {
        if (_document is null || _tool is ToolMode.Pen or ToolMode.Highlighter or
            ToolMode.Eraser or ToolMode.RegionEraser or ToolMode.InkSelect or ToolMode.Pan)
            return false;

        var point = HitPoint(position);
        var item = point is null ? HitSelectableItem(position) : null;
        bool anyObject = point is not null || item is not null;

        return _tool switch
        {
            ToolMode.Point => point is not null || item?.Kind is GeometryKind.Segment or
                GeometryKind.Line or GeometryKind.Ray or GeometryKind.Vector or GeometryKind.Circle,
            ToolMode.PointOnObject => item?.Kind is GeometryKind.Segment or GeometryKind.Line or
                GeometryKind.Ray or GeometryKind.Vector or GeometryKind.Circle,
            ToolMode.AttachDetach => point is not null || item?.Kind is GeometryKind.Segment or
                GeometryKind.Line or GeometryKind.Ray or GeometryKind.Vector or GeometryKind.Circle,
            ToolMode.Midpoint => point is not null || item?.Kind is GeometryKind.Segment or
                GeometryKind.Polygon or GeometryKind.Triangle or GeometryKind.Circle,
            ToolMode.Intersect => item?.Kind is GeometryKind.Segment or GeometryKind.Line or
                GeometryKind.Ray or GeometryKind.Vector or GeometryKind.Circle,
            ToolMode.Parallel or ToolMode.Perpendicular => point is not null ||
                item?.Kind is GeometryKind.Segment or GeometryKind.Line or GeometryKind.Ray or GeometryKind.Vector,
            ToolMode.PerpendicularBisector => point is not null || item?.Kind == GeometryKind.Segment,
            ToolMode.Distance => item?.Kind is GeometryKind.Segment or GeometryKind.Line or
                GeometryKind.Ray or GeometryKind.Vector or GeometryKind.Polygon or
                GeometryKind.Triangle or GeometryKind.Circle,
            ToolMode.Area or ToolMode.Perimeter => item?.Kind is GeometryKind.Polygon or GeometryKind.Triangle or GeometryKind.Circle,
            ToolMode.Radius or ToolMode.Circumference => item?.Kind == GeometryKind.Circle,
            ToolMode.Slope => item?.Kind is GeometryKind.Segment or GeometryKind.Line or
                GeometryKind.Ray or GeometryKind.Vector,
            ToolMode.VectorFromPoint => _pendingPoints.Count == 0 ? point is not null : item?.Kind == GeometryKind.Vector,
            ToolMode.Tangent or ToolMode.Polar => point is not null || item?.Kind == GeometryKind.Circle,
            ToolMode.Segment or ToolMode.SegmentLength or ToolMode.Line or ToolMode.Ray or
                ToolMode.Polyline or ToolMode.Vector or ToolMode.BestFit or ToolMode.AngleBisector or
                ToolMode.Polygon or ToolMode.RigidPolygon or ToolMode.RegularPolygon or ToolMode.Square or ToolMode.Triangle or
                ToolMode.Circle or ToolMode.CircleRadius or ToolMode.CircleThreePoints or
                ToolMode.Semicircle or ToolMode.CircularArc or ToolMode.CircumcircularArc or
                ToolMode.CircularSector or ToolMode.CircumcircularSector or
                ToolMode.Rectangle or ToolMode.Ellipse or ToolMode.Hyperbola or ToolMode.Parabola or
                ToolMode.ConicFivePoints or ToolMode.Angle or ToolMode.AngleGivenSize => point is not null,
            _ => anyObject
        };
    }

    private static bool IsLineLike(GeometryItem item) =>
        item.Kind is GeometryKind.Segment or GeometryKind.Line or GeometryKind.Ray or GeometryKind.Vector &&
        item.PointIds.Count >= 2;

    private GeometryItem? HitLineLike(Point position)
    {
        if (_document is null) return null;
        foreach (var item in _document.Geometry.AsEnumerable().Reverse()
                     .Where(item => item.IsVisible).Where(IsLineLike))
        {
            var points = ItemPoints(item);
            if (points.Count < 2) continue;
            if (item.Kind is GeometryKind.Segment or GeometryKind.Vector &&
                SegmentDistance(position, points[0], points[1]) < 12)
                return item;
            var endpoints = ExtendedLineEndpoints(points[0], points[1], item.Kind == GeometryKind.Ray);
            if (endpoints is not null &&
                SegmentDistance(position, endpoints.Value.Start, endpoints.Value.End) < 12)
                return item;
        }
        return null;
    }

    private bool IsInsidePage(Point p)
    {
        if (_document is null || p.X < 0 || p.X > PageWidth || p.Y < 0 || p.Y >= Board.Height)
            return false;
        int page = PageIndexForY(p.Y);
        return p.Y >= PageTop(page) && p.Y <= PageTop(page) + PageHeightAt(page);
    }

    private double ClampToPaper(double y)
    {
        y = System.Math.Clamp(y, 0, Board.Height);
        int page = PageIndexForY(y);
        double local = y - PageTop(page);
        double pageHeight = PageHeightAt(page);
        if (local <= pageHeight) return y;
        bool nearerNextPage = local - pageHeight > PageGap / 2 &&
            _document is not null && page + 1 < _document.PageCount;
        return nearerNextPage ? PageTop(page + 1) : PageTop(page) + pageHeight;
    }

    private string NextPointLabel() => GeometryEngine.NextLabel(_document!);

    private string NextObjectName(GeometryKind kind) =>
        new GeometryConstructionService(_document!).NextObjectName(kind);

    private Guid SnapOrCreatePoint(Point at)
    {
        var hit = HitPoint(at);
        if (hit is not null) return hit.Id;
        var point = new GeometryConstructionService(_document!).AddFreePoint(at.X, at.Y);
        _selectedPointId = point.Id;
        RecordChange();
        RenderNotebook();
        return point.Id;
    }

    private bool ConfigurePointOnObject(GeometryPoint point, GeometryItem item, Point at)
    {
        var positions = ItemPoints(item);
        if (IsLineLike(item) && positions.Count >= 2)
        {
            Vector direction = positions[1] - positions[0];
            if (direction.LengthSquared < 0.001) return false;
            double t = Vector.Multiply(at - positions[0], direction) / direction.LengthSquared;
            if (item.Kind is GeometryKind.Segment or GeometryKind.Vector) t = System.Math.Clamp(t, 0, 1);
            else if (item.Kind == GeometryKind.Ray) t = System.Math.Max(0, t);
            point.Kind = GeometryPointKind.PointOnLine;
            point.Color = GeometryConstructionService.ConstrainedPointColor;
            point.Parents = item.PointIds.Take(2).ToList();
            point.ConstraintItemId = item.Id;
            point.Parameter1 = t;
            var resolved = GeometryEngine.Resolve(_document!, point.Id);
            point.X = resolved.X; point.Y = resolved.Y;
            return true;
        }
        if (item.Kind == GeometryKind.Circle && positions.Count >= 2)
        {
            point.Kind = GeometryPointKind.PointOnCircle;
            point.Color = GeometryConstructionService.ConstrainedPointColor;
            point.Parents = item.PointIds.Take(2).ToList();
            point.ConstraintItemId = item.Id;
            point.Parameter1 = System.Math.Atan2(at.Y - positions[0].Y, at.X - positions[0].X);
            var resolved = GeometryEngine.Resolve(_document!, point.Id);
            point.X = resolved.X; point.Y = resolved.Y;
            return true;
        }
        return false;
    }

    private GeometryItem? ConstraintItemFor(GeometryPoint point)
    {
        if (_document is null) return null;
        if (point.ConstraintItemId is Guid itemId)
        {
            var exact = _document.Geometry.FirstOrDefault(item => item.Id == itemId);
            if (exact is not null) return exact;
        }
        return _document.Geometry.LastOrDefault(item =>
            (IsLineLike(item) || item.Kind == GeometryKind.Circle) &&
            item.PointIds.Count >= 2 && point.Parents.Count >= 2 &&
            item.PointIds[0] == point.Parents[0] && item.PointIds[1] == point.Parents[1]);
    }

    private bool MoveConstrainedPoint(GeometryPoint point, Point location)
    {
        GeometryItem? item = ConstraintItemFor(point);
        return item is not null && ConfigurePointOnObject(point, item, location);
    }

    private void CreateSmartPointAt(Point location)
    {
        if (_document is null) return;
        var existing = HitPoint(location);
        if (existing is not null)
        {
            SelectOnlyPoint(existing.Id);
            RenderNotebook();
            return;
        }

        // Point also acts as the intersection tool when the pointer is close to
        // a crossing. This check must run before the single-object hit test.
        if (TryCreateNearestIntersectionAt(location, 18)) return;

        GeometryItem? hit = HitLineLike(location);
        if (hit is null)
        {
            GeometryItem? candidate = HitItem(location);
            if (candidate?.Kind == GeometryKind.Circle) hit = candidate;
        }

        if (hit is null)
        {
            var freePoint = new GeometryConstructionService(_document).AddFreePoint(location.X, location.Y);
            _viewModel.StatusText = $"Created free point {GeometryNameService.ToDisplayName(freePoint.Label)}";
        }
        else
        {
            var constrained = new GeometryPoint
            {
                Label = NextPointLabel(), X = location.X, Y = location.Y
            };
            _document.Points.Add(constrained);
            if (!ConfigurePointOnObject(constrained, hit, location))
            {
                _document.Points.Remove(constrained);
                return;
            }
            _viewModel.StatusText =
                $"Created constrained point {GeometryNameService.ToDisplayName(constrained.Label)} on {GeometryNameService.ToDisplayName(hit.Name)}";
        }
        CompleteGeometryConstruction();
        RecordChange();
        RenderNotebook();
    }

    private bool AttachOrDetachAt(Point location)
    {
        if (_document is null) return false;
        if (_pendingPoints.Count == 0)
        {
            var point = HitPoint(location);
            if (point is null)
            {
                _viewModel.StatusText = "Select a point first";
                return true;
            }
            if (point.Kind is GeometryPointKind.PointOnLine or GeometryPointKind.PointOnCircle)
            {
                Point resolved = PositionOf(point);
                point.Kind = GeometryPointKind.Free;
                point.Color = GeometryConstructionService.FreePointColor;
                point.Parents.Clear();
                point.ConstraintItemId = null;
                point.Parameter1 = point.Parameter2 = 0;
                point.X = resolved.X; point.Y = resolved.Y;
                _selectedPointId = point.Id;
                RecordChange();
                RenderNotebook();
                _viewModel.StatusText = $"Point {GeometryNameService.ToDisplayName(point.Label)} detached";
                return true;
            }
            if (point.Kind != GeometryPointKind.Free)
            {
                _viewModel.StatusText = "Only free or attached points can be changed";
                return true;
            }
            _pendingPoints.Add(point.Id);
            _selectedPointId = point.Id;
            _viewModel.StatusText = "Now select a line, segment, ray, or circle";
            RenderNotebook();
            return true;
        }

        var target = HitLineLike(location) ?? HitItem(location);
        var selected = _document.Points.FirstOrDefault(p => p.Id == _pendingPoints[0]);
        if (selected is null || target is null || !ConfigurePointOnObject(selected, target, location))
        {
            _viewModel.StatusText = "Select a line, segment, ray, or circle";
            return true;
        }
        _pendingPoints.Clear();
        RecordChange();
        RenderNotebook();
        _viewModel.StatusText = $"Point {GeometryNameService.ToDisplayName(selected.Label)} attached";
        return true;
    }

    private bool CreateFixedSizeObjectAt(Point location, bool circle)
    {
        if (_document is null) return false;
        Guid start = SnapOrCreatePoint(location);
        double? length = PromptForNumber(circle ? "Radius" : "Length", 100, 0.1, 2000);
        if (length is null) return true;
        var endpoint = new GeometryPoint
        {
            Label = NextPointLabel(), Kind = GeometryPointKind.FixedOffset,
            Parents = new() { start }, Parameter1 = length.Value, Parameter2 = 0,
            Color = GeometryConstructionService.DependentPointColor
        };
        _document.Points.Add(endpoint);
        var item = new GeometryItem
        {
            Kind = circle ? GeometryKind.Circle : GeometryKind.Segment,
            PointIds = new() { start, endpoint.Id },
            Name = NextObjectName(circle ? GeometryKind.Circle : GeometryKind.Segment),
            Color = GeometryConstructionService.DefaultFigureColor(
                circle ? GeometryKind.Circle : GeometryKind.Segment),
            FillColor = GeometryConstructionService.DefaultFigureFillColor(
                circle ? GeometryKind.Circle : GeometryKind.Segment)
        };
        _document.Geometry.Add(item);
        CompleteGeometryConstruction();
        RecordChange();
        RenderNotebook();
        return true;
    }

    private bool CreateCompassCircleAt(Point location)
    {
        if (_document is null || _tool != ToolMode.Compass) return false;

        if (_pendingPoints.Count < 2)
        {
            var point = HitPoint(location);
            if (point is null && _pendingPoints.Count == 0)
            {
                var source = HitItem(location);
                if (source is not null &&
                    (source.Kind is GeometryKind.Segment or GeometryKind.Circle) &&
                    source.PointIds.Count >= 2)
                {
                    _pendingPoints.AddRange(source.PointIds.Take(2));
                    _pendingItems.Clear();
                    _pendingItems.Add(source.Id);
                    _selectedItemId = source.Id;
                    _selectedPointId = null;
                    _viewModel.StatusText = "Compass: radius copied • select the new centre";
                    RenderNotebook();
                    return true;
                }
            }

            Guid radiusPoint = point?.Id ?? SnapOrCreatePoint(location);
            if (_pendingPoints.Contains(radiusPoint))
            {
                _viewModel.StatusText = "Compass: select a different second radius point";
                return true;
            }
            _pendingPoints.Add(radiusPoint);
            _selectedPointId = radiusPoint;
            _selectedItemId = null;
            _viewModel.StatusText = _pendingPoints.Count == 1
                ? "Compass: select the second radius point"
                : "Compass: radius defined • select the new centre";
            RenderNotebook();
            return true;
        }

        Guid center = SnapOrCreatePoint(location);
        try
        {
            _ = new GeometryConstructionService(_document).AddCompassCircle(
                center, _pendingPoints[0], _pendingPoints[1]);
            CompleteGeometryConstruction();
            RecordChange();
            RenderNotebook();
            _viewModel.StatusText = "Compass circle created";
        }
        catch (InvalidDataException ex)
        {
            _pendingPoints.Clear();
            _pendingItems.Clear();
            _viewModel.StatusText = ex.Message;
            RenderNotebook();
        }
        return true;
    }

    private bool CreateMeasurementAt(Point location)
    {
        if (_document is null || _tool is not (ToolMode.Distance or ToolMode.Area or ToolMode.Perimeter or
            ToolMode.Slope or ToolMode.Radius or ToolMode.Circumference))
            return false;
        var item = HitItem(location);
        if (item is null) { _viewModel.StatusText = "Select a supported geometric object"; return true; }
        string? expression = _tool switch
        {
            ToolMode.Distance when item.Kind == GeometryKind.Circle => "DistanceCircle",
            ToolMode.Distance when item.Kind is GeometryKind.Polygon or GeometryKind.Triangle => "DistanceClosed",
            ToolMode.Distance when item.Kind is GeometryKind.Segment or GeometryKind.Polyline => "Distance",
            ToolMode.Area when item.Kind == GeometryKind.Circle => "AreaCircle",
            ToolMode.Area when item.Kind is GeometryKind.Polygon or GeometryKind.Triangle => "Area",
            ToolMode.Perimeter when item.Kind is GeometryKind.Polygon or GeometryKind.Triangle => "DistanceClosed",
            ToolMode.Slope when IsLineLike(item) => "Slope",
            ToolMode.Radius when item.Kind == GeometryKind.Circle => "Radius",
            ToolMode.Circumference when item.Kind == GeometryKind.Circle => "DistanceCircle",
            _ => null
        };
        if (expression is null)
        {
            _viewModel.StatusText = $"{_tool} is not defined for {item.Kind}";
            return true;
        }
        var measurement = new GeometryItem
        {
            Kind = GeometryKind.Measurement, PointIds = item.PointIds.ToList(),
            Expression = expression, Name = NextObjectName(GeometryKind.Measurement),
            Color = DefaultGeometryColor, FillColor = DefaultGeometryColor
        };
        _document.Geometry.Add(measurement);
        CompleteGeometryConstruction();
        RecordChange();
        RenderNotebook();
        return true;
    }

    private bool HandleTraceTool(Point location)
    {
        if (_document is null || _tool != ToolMode.Locus) return false;
        var point = HitPoint(location);
        var item = point is null ? HitSelectableItem(location) : null;
        if (point is null && item is null)
        {
            _viewModel.StatusText = "Select a point or object to toggle its trace";
            return true;
        }
        if (point is not null)
        {
            point.ShowTrace = !point.ShowTrace;
            if (!point.ShowTrace) point.Trace.Clear();
            _selectedPointId = point.Id; _selectedItemId = null;
            _viewModel.StatusText = point.ShowTrace
                ? $"Trace enabled for {GeometryNameService.ToDisplayName(point.Label)}"
                : $"Trace cleared for {GeometryNameService.ToDisplayName(point.Label)}";
        }
        else
        {
            item!.ShowTrace = !item.ShowTrace;
            if (!item.ShowTrace) item.Trace.Clear();
            _selectedItemId = item.Id; _selectedPointId = null;
            _viewModel.StatusText = item.ShowTrace
                ? $"Trace enabled for {GeometryNameService.ToDisplayName(item.Name)}"
                : $"Trace cleared for {GeometryNameService.ToDisplayName(item.Name)}";
        }
        RecordChange();
        RenderNotebook();
        return true;
    }

    private bool CreateVectorFromPointAt(Point location)
    {
        if (_document is null || _tool != ToolMode.VectorFromPoint) return false;
        if (_pendingPoints.Count == 0)
        {
            var start = HitPoint(location);
            if (start is null) { _viewModel.StatusText = "Select the new vector start point"; return true; }
            _pendingPoints.Add(start.Id);
            _selectedPointId = start.Id; _selectedItemId = null;
            _viewModel.StatusText = "Now select an existing vector";
            RenderNotebook();
            return true;
        }
        var vector = HitLineLike(location);
        if (vector?.Kind != GeometryKind.Vector || vector.PointIds.Count < 2)
        {
            _viewModel.StatusText = "Select an existing vector";
            return true;
        }
        Guid startId = _pendingPoints[0];
        var end = new GeometryPoint
        {
            Label = NextPointLabel(), Kind = GeometryPointKind.TranslateByVector,
            Parents = [startId, vector.PointIds[0], vector.PointIds[1]],
            Color = GeometryConstructionService.DependentPointColor
        };
        _document.Points.Add(end);
        var result = new GeometryItem
        {
            Kind = GeometryKind.Vector, PointIds = [startId, end.Id],
            Name = NextObjectName(GeometryKind.Vector), Color = DefaultGeometryColor,
            FillColor = DefaultGeometryColor
        };
        _document.Geometry.Add(result);
        CompleteGeometryConstruction();
        RecordChange(); RenderNotebook();
        return true;
    }

    private bool ConstructAdvancedRelationAt(Point location)
    {
        if (_document is null || _tool is not (ToolMode.Tangent or ToolMode.Polar)) return false;
        var point = HitPoint(location);
        GeometryItem? circle = HitItem(location);
        if (circle?.Kind != GeometryKind.Circle) circle = null;
        if (point is not null && !_pendingPoints.Contains(point.Id)) _pendingPoints.Add(point.Id);
        else if (circle is not null && !_pendingItems.Contains(circle.Id)) _pendingItems.Add(circle.Id);
        else
        {
            _viewModel.StatusText = "Select one point and one circle, in either order";
            return true;
        }
        if (_pendingPoints.Count == 0 || _pendingItems.Count == 0)
        {
            _viewModel.StatusText = _pendingPoints.Count == 0 ? "Now select a point" : "Now select a circle";
            RenderNotebook();
            return true;
        }
        var selectedCircle = _document.Geometry.First(value => value.Id == _pendingItems[0]);
        Guid sourceId = _pendingPoints[0];
        Guid centerId = selectedCircle.PointIds[0], radiusId = selectedCircle.PointIds[1];
        try
        {
            if (_tool == ToolMode.Tangent)
            {
                Point source = PositionOf(sourceId)!.Value;
                Point center = PositionOf(centerId)!.Value;
                Point radius = PositionOf(radiusId)!.Value;
                double distance = (source - center).Length;
                double circleRadius = (radius - center).Length;
                if (distance + 0.0001 < circleRadius)
                    throw new InvalidDataException("A point inside the circle has no real tangent.");
                if (System.Math.Abs(distance - circleRadius) < 0.001)
                {
                    // When the selected point is already on the circle, the tangent
                    // point is the source itself. Use a hidden perpendicular helper
                    // so the resulting line has the tangent direction instead of two
                    // coincident endpoints.
                    var helper = new GeometryPoint
                    {
                        Label = NextPointLabel(), Kind = GeometryPointKind.PerpendicularHelper,
                        Parents = [sourceId, centerId, sourceId],
                        IsVisible = false, ShowLabel = false,
                        Color = GeometryConstructionService.DependentPointColor
                    };
                    _document.Points.Add(helper);
                    var tangentLine = new GeometryItem
                    {
                        Kind = GeometryKind.Line, PointIds = [sourceId, helper.Id],
                        Name = NextObjectName(GeometryKind.Line), Color = DefaultGeometryColor,
                        FillColor = DefaultGeometryColor
                    };
                    _document.Geometry.Add(tangentLine);
                }
                else
                {
                    for (int branch = 0; branch < 2; branch++)
                    {
                        var tangent = new GeometryPoint
                        {
                            Label = NextPointLabel(), Kind = GeometryPointKind.TangentPoint,
                            Parents = [sourceId, centerId, radiusId], Parameter1 = branch,
                            IsVisible = false, ShowLabel = false,
                            Color = GeometryConstructionService.DependentPointColor
                        };
                        _document.Points.Add(tangent);
                        var tangentLine = new GeometryItem
                        {
                            Kind = GeometryKind.Line, PointIds = [sourceId, tangent.Id],
                            Name = NextObjectName(GeometryKind.Line), Color = DefaultGeometryColor,
                            FillColor = DefaultGeometryColor
                        };
                        _document.Geometry.Add(tangentLine);
                    }
                }
            }
            else
            {
                if (sourceId == centerId)
                {
                    var diameter = new GeometryItem
                    {
                        Kind = GeometryKind.Line, PointIds = [centerId, radiusId],
                        Name = NextObjectName(GeometryKind.Line), Color = DefaultGeometryColor,
                        FillColor = DefaultGeometryColor
                    };
                    _document.Geometry.Add(diameter);
                }
                else
                {
                    var foot = new GeometryPoint
                    {
                        Label = NextPointLabel(), Kind = GeometryPointKind.PolarFoot,
                        Parents = [sourceId, centerId, radiusId], IsVisible = false, ShowLabel = false,
                        Color = GeometryConstructionService.DependentPointColor
                    };
                    _document.Points.Add(foot);
                    var helper = new GeometryPoint
                    {
                        Label = NextPointLabel(), Kind = GeometryPointKind.PerpendicularHelper,
                        Parents = [foot.Id, centerId, sourceId], IsVisible = false, ShowLabel = false,
                        Color = GeometryConstructionService.DependentPointColor
                    };
                    _document.Points.Add(helper);
                    var polar = new GeometryItem
                    {
                        Kind = GeometryKind.Line, PointIds = [foot.Id, helper.Id],
                        Name = NextObjectName(GeometryKind.Line), Color = DefaultGeometryColor,
                        FillColor = DefaultGeometryColor
                    };
                    _document.Geometry.Add(polar);
                }
            }
            RecordChange();
        }
        catch (InvalidDataException ex) { _viewModel.StatusText = ex.Message; }
        CompleteGeometryConstruction();
        RenderNotebook();
        return true;
    }

    private bool FinishBestFitLine()
    {
        if (_document is null || _pendingPoints.Count < 2) return false;
        var anchor = new GeometryPoint
        {
            Label = NextPointLabel(), Kind = GeometryPointKind.BestFitAnchor,
            Parents = _pendingPoints.ToList(), IsVisible = false, ShowLabel = false,
            Color = GeometryConstructionService.DependentPointColor
        };
        _document.Points.Add(anchor);
        var direction = new GeometryPoint
        {
            Label = NextPointLabel(), Kind = GeometryPointKind.BestFitDirection,
            Parents = _pendingPoints.ToList(), IsVisible = false, ShowLabel = false,
            Color = GeometryConstructionService.DependentPointColor
        };
        _document.Points.Add(direction);
        var line = new GeometryItem
        {
            Kind = GeometryKind.Line, PointIds = [anchor.Id, direction.Id],
            Name = NextObjectName(GeometryKind.Line), Expression = "BestFit",
            Color = DefaultGeometryColor, FillColor = DefaultGeometryColor
        };
        _document.Geometry.Add(line);
        CompleteGeometryConstruction();
        RecordChange(); RenderNotebook();
        return true;
    }

    private void CreatePerpendicularBisector(Guid first, Guid second)
    {
        if (_document is null) return;
        var midpoint = new GeometryPoint
        {
            Label = NextPointLabel(), Kind = GeometryPointKind.Midpoint,
            Parents = new() { first, second }, IsVisible = false, ShowLabel = false,
            Color = GeometryConstructionService.DependentPointColor
        };
        _document.Points.Add(midpoint);
        var helper = new GeometryPoint
        {
            Label = NextPointLabel(), Kind = GeometryPointKind.PerpendicularHelper,
            Parents = new() { midpoint.Id, first, second }, IsVisible = false, ShowLabel = false,
            Color = GeometryConstructionService.DependentPointColor
        };
        _document.Points.Add(helper);
        var line = new GeometryItem
        {
            Kind = GeometryKind.Line, PointIds = new() { midpoint.Id, helper.Id },
            Name = NextObjectName(GeometryKind.Line), Color = DefaultGeometryColor,
            FillColor = DefaultGeometryColor
        };
        _document.Geometry.Add(line);
        _selectedItemId = line.Id; _selectedPointId = null;
    }

    private void CreateAngleBisector(Guid first, Guid vertex, Guid third)
    {
        if (_document is null) return;
        var helper = new GeometryPoint
        {
            Label = NextPointLabel(), Kind = GeometryPointKind.AngleBisectorHelper,
            Parents = new() { first, vertex, third }, IsVisible = false, ShowLabel = false,
            Color = GeometryConstructionService.DependentPointColor
        };
        _document.Points.Add(helper);
        var line = new GeometryItem
        {
            Kind = GeometryKind.Line, PointIds = new() { vertex, helper.Id },
            Name = NextObjectName(GeometryKind.Line), Color = DefaultGeometryColor,
            FillColor = DefaultGeometryColor
        };
        _document.Geometry.Add(line);
        _selectedItemId = line.Id; _selectedPointId = null;
    }

    private bool FinishPolyline()
    {
        if (_document is null || _pendingPoints.Count < 2) return false;
        var item = new GeometryItem
        {
            Kind = GeometryKind.Polyline, PointIds = _pendingPoints.ToList(),
            Name = NextObjectName(GeometryKind.Polyline), Color = DefaultGeometryColor,
            FillColor = DefaultGeometryColor
        };
        _document.Geometry.Add(item);
        CompleteGeometryConstruction();
        RecordChange();
        RenderNotebook();
        return true;
    }

    private bool ConstructTransformationAt(Point location)
    {
        if (_document is null || _tool is not (ToolMode.ReflectLine or ToolMode.ReflectPoint or ToolMode.ReflectCircle or
            ToolMode.RotatePoint or ToolMode.TranslateVector or ToolMode.DilatePoint)) return false;

        string action = _tool switch
        {
            ToolMode.ReflectLine or ToolMode.ReflectPoint or ToolMode.ReflectCircle => "reflect",
            ToolMode.RotatePoint => "rotate",
            ToolMode.TranslateVector => "translate",
            _ => "dilate"
        };
        if (_transformSourcePointId is null && _transformSourceItemId is null)
        {
            var point = HitPoint(location);
            var item = point is null ? HitSelectableItem(location) : null;
            if (point is null && item is null)
            {
                _viewModel.StatusText = $"Select the point or object to {action}";
                return true;
            }
            if (item?.Kind == GeometryKind.Function)
            {
                _viewModel.StatusText = "Graph cards cannot be transformed with a geometry tool";
                return true;
            }
            _transformSourcePointId = point?.Id;
            _transformSourceItemId = item?.Id;
            _selectedPointId = point?.Id;
            _selectedItemId = item?.Id;
            _viewModel.StatusText = _tool switch
            {
                ToolMode.ReflectLine => "Now select the mirror line",
                ToolMode.ReflectCircle => "Now select the inversion circle",
                ToolMode.TranslateVector => "Now select the translation vector",
                _ => "Now select the centre point"
            };
            RenderNotebook();
            return true;
        }

        var construction = new GeometryConstructionService(_document);
        Func<Guid, GeometryPoint> transform;
        if (_tool == ToolMode.ReflectLine)
        {
            var mirror = HitLineLike(location);
            if (mirror is null || mirror.PointIds.Count < 2)
            {
                _viewModel.StatusText = "Select a line, ray, segment, or vector as the mirror";
                return true;
            }
            transform = sourceId => construction.AddReflectionInLine(
                sourceId, mirror.PointIds[0], mirror.PointIds[1]);
        }
        else if (_tool == ToolMode.ReflectCircle)
        {
            var circle = HitItem(location);
            if (circle?.Kind != GeometryKind.Circle || circle.PointIds.Count < 2)
            {
                _viewModel.StatusText = "Select a circle for inversion";
                return true;
            }
            transform = sourceId => construction.AddInversion(
                sourceId, circle.PointIds[0], circle.PointIds[1]);
        }
        else if (_tool == ToolMode.TranslateVector)
        {
            var vector = HitLineLike(location);
            if (vector?.Kind != GeometryKind.Vector || vector.PointIds.Count < 2)
            {
                _viewModel.StatusText = "Select a vector to set the translation direction and distance";
                return true;
            }
            transform = sourceId => construction.AddTranslation(
                sourceId, vector.PointIds[0], vector.PointIds[1]);
        }
        else
        {
            var center = HitPoint(location);
            if (center is null)
            {
                _viewModel.StatusText = "Select the centre point";
                return true;
            }
            if (_tool == ToolMode.ReflectPoint)
                transform = sourceId => construction.AddReflectionInPoint(sourceId, center.Id);
            else if (_tool == ToolMode.RotatePoint)
            {
                double? degrees = PromptForNumber("Rotation angle (degrees)", 90, -3600, 3600);
                if (degrees is null)
                {
                    _transformSourcePointId = null;
                    _transformSourceItemId = null;
                    RenderNotebook();
                    return true;
                }
                double radians = degrees.Value * System.Math.PI / 180;
                transform = sourceId => construction.AddRotation(sourceId, center.Id, radians);
            }
            else
            {
                double? factor = PromptForNumber("Scale factor", 2, -100, 100);
                if (factor is null)
                {
                    _transformSourcePointId = null;
                    _transformSourceItemId = null;
                    RenderNotebook();
                    return true;
                }
                transform = sourceId => construction.AddDilation(sourceId, center.Id, factor.Value);
            }
        }

        var beforeTransform = GeometryDocumentState.Capture(_document);
        try
        {
            if (_transformSourcePointId is Guid sourcePointId)
            {
                var result = transform(sourcePointId);
                _selectedPointId = result.Id;
                _selectedItemId = null;
            }
            else if (_transformSourceItemId is Guid sourceItemId)
            {
                var source = _document.Geometry.First(g => g.Id == sourceItemId);
                var transformedIds = source.PointIds.Select(id => transform(id).Id).ToList();
                GeometryItem transformedItem = source.Kind switch
                {
                    GeometryKind.Triangle => construction.AddTriangle(transformedIds),
                    GeometryKind.Polygon => construction.AddPolygon(transformedIds),
                    _ => construction.AddFigure(source.Kind, transformedIds)
                };
                transformedItem.Expression = source.Expression;
                transformedItem.Color = source.Color;
                transformedItem.FillColor = source.FillColor;
                transformedItem.Opacity = source.Opacity;
                transformedItem.ShowLabel = source.ShowLabel;
                transformedItem.Thickness = source.Thickness;
                _selectedItemId = transformedItem.Id;
                _selectedPointId = null;
            }
            RecordChange();
            _viewModel.StatusText = $"Created dynamic {action} result";
        }
        catch (InvalidDataException ex)
        {
            beforeTransform.Restore(_document);
            _viewModel.StatusText = ex.Message;
        }
        finally
        {
            _transformSourcePointId = null;
            _transformSourceItemId = null;
            CompleteGeometryConstruction();
            RenderNotebook();
        }
        return true;
    }

    private void ConstructAt(Point position)
    {
        if (_document is null || !IsInsidePage(position)) return;

        if (_tool == ToolMode.Point)
        {
            CreateSmartPointAt(position);
            return;
        }

        if (_tool is ToolMode.Polygon or ToolMode.RigidPolygon)
        {
            var hit = HitPoint(position);
            if (_pendingPoints.Count >= 3 && hit?.Id == _pendingPoints[0])
            {
                IReadOnlyList<Guid> vertices = _pendingPoints;
                if (_tool == ToolMode.RigidPolygon)
                {
                    Guid anchorId = _pendingPoints[0];
                    Point anchor = PositionOf(anchorId)!.Value;
                    var rigid = new List<Guid> { anchorId };
                    foreach (Guid sourceId in _pendingPoints.Skip(1))
                    {
                        Point source = PositionOf(sourceId)!.Value;
                        var fixedVertex = new GeometryPoint
                        {
                            Label = NextPointLabel(), Kind = GeometryPointKind.FixedOffset,
                            Parents = [anchorId], Parameter1 = source.X - anchor.X,
                            Parameter2 = source.Y - anchor.Y,
                            Color = GeometryConstructionService.DependentPointColor
                        };
                        _document.Points.Add(fixedVertex); rigid.Add(fixedVertex.Id);
                    }
                    vertices = rigid;
                }
                var polygon = new GeometryConstructionService(_document).AddPolygon(vertices);
                if (_tool == ToolMode.RigidPolygon) polygon.Expression = "Rigid";
                CompleteGeometryConstruction();
                RecordChange();
                RenderNotebook();
                _viewModel.StatusText = $"Created {polygon.Name}";
                return;
            }

            Guid polygonVertex = hit?.Id ?? SnapOrCreatePoint(position);
            if (_pendingPoints.Contains(polygonVertex))
            {
                _viewModel.StatusText = _pendingPoints.Count < 3
                    ? "A polygon needs at least three distinct points"
                    : "Click the first point to close the polygon";
                return;
            }
            _pendingPoints.Add(polygonVertex);
            _viewModel.StatusText = _pendingPoints.Count < 3
                ? $"Polygon: {_pendingPoints.Count} point(s) • add another point"
                : "Polygon: click more vertices or click the first point to close";
            RenderNotebook();
            return;
        }

        if (_tool is ToolMode.Polyline or ToolMode.BestFit)
        {
            Guid polylineVertex = SnapOrCreatePoint(position);
            if (_pendingPoints.LastOrDefault() != polylineVertex)
                _pendingPoints.Add(polylineVertex);
            _viewModel.StatusText = $"{(_tool == ToolMode.BestFit ? "Best fit" : "Polyline")}: {_pendingPoints.Count} point(s) • double-click to finish";
            RenderNotebook();
            return;
        }

        Guid vertex = SnapOrCreatePoint(position);
        if (_pendingPoints.Contains(vertex))
        {
            _viewModel.StatusText = "Select a different point (Esc cancels)";
            return;
        }
        _pendingPoints.Add(vertex);
        int needed = _tool switch
        {
            ToolMode.ConicFivePoints => 5,
            ToolMode.Triangle or ToolMode.CircleThreePoints or ToolMode.Ellipse or ToolMode.Hyperbola or
                ToolMode.Parabola or ToolMode.CircularArc or ToolMode.CircumcircularArc or
                ToolMode.CircularSector or ToolMode.CircumcircularSector or ToolMode.Angle or
                ToolMode.AngleBisector => 3,
            _ => 2
        };
        if (_pendingPoints.Count < needed)
        {
            _viewModel.StatusText = $"Selected {_pendingPoints.Count}/{needed} points • Esc to cancel";
            RenderNotebook();
            return;
        }

        if (_tool == ToolMode.Midpoint)
        {
            var midpoint = new GeometryConstructionService(_document)
                .AddMidpoint(_pendingPoints[0], _pendingPoints[1]);
            _selectedPointId = midpoint.Id;
            _selectedItemId = null;
        }
        else if (_tool == ToolMode.CircleThreePoints)
        {
            try
            {
                var (_, circle) = new GeometryConstructionService(_document)
                    .AddCircleThroughThreePoints(
                        _pendingPoints[0], _pendingPoints[1], _pendingPoints[2]);
                _selectedItemId = circle.Id;
                _selectedPointId = null;
            }
            catch (InvalidDataException ex)
            {
                _pendingPoints.Clear();
                _viewModel.StatusText = ex.Message;
                MessageBox.Show(this, ex.Message, "Circle through three points");
                RenderNotebook();
                return;
            }
        }
        else if (_tool is ToolMode.RegularPolygon or ToolMode.Square)
        {
            int? sides = _tool == ToolMode.Square ? 4 : PromptForInteger("Number of sides", 5, 3, 40);
            if (sides is null)
            {
                _pendingPoints.Clear();
                RenderNotebook();
                return;
            }
            var vertices = _pendingPoints.ToList();
            for (int i = 2; i < sides.Value; i++)
            {
                var dependent = new GeometryPoint
                {
                    Label = NextPointLabel(), Kind = GeometryPointKind.RegularPolygonVertex,
                    Parents = _pendingPoints.Take(2).ToList(), Parameter1 = i,
                    Parameter2 = sides.Value,
                    Color = GeometryConstructionService.DependentPointColor
                };
                _document.Points.Add(dependent);
                vertices.Add(dependent.Id);
            }
            var polygon = new GeometryConstructionService(_document).AddPolygon(vertices);
            _selectedItemId = polygon.Id; _selectedPointId = null;
        }
        else if (_tool == ToolMode.Triangle)
        {
            var triangle = new GeometryConstructionService(_document).AddTriangle(_pendingPoints);
            _selectedItemId = triangle.Id;
            _selectedPointId = null;
        }
        else if (_tool == ToolMode.PerpendicularBisector)
        {
            CreatePerpendicularBisector(_pendingPoints[0], _pendingPoints[1]);
        }
        else if (_tool == ToolMode.AngleBisector)
        {
            CreateAngleBisector(_pendingPoints[0], _pendingPoints[1], _pendingPoints[2]);
        }
        else if (_tool == ToolMode.AngleGivenSize)
        {
            double? degrees = PromptForNumber("Angle (degrees)", 60, -3600, 3600);
            if (degrees is null) { _pendingPoints.Clear(); RenderNotebook(); return; }
            var endpoint = new GeometryPoint
            {
                Label = NextPointLabel(), Kind = GeometryPointKind.RotateAroundPoint,
                Parents = [_pendingPoints[0], _pendingPoints[1]],
                Parameter1 = degrees.Value * System.Math.PI / 180,
                Color = GeometryConstructionService.DependentPointColor
            };
            _document.Points.Add(endpoint);
            var angle = new GeometryItem
            {
                Kind = GeometryKind.Angle,
                PointIds = [_pendingPoints[0], _pendingPoints[1], endpoint.Id],
                Name = NextObjectName(GeometryKind.Angle), Expression = $"{degrees.Value:G}°",
                Color = DefaultGeometryColor, FillColor = DefaultGeometryColor
            };
            _document.Geometry.Add(angle); _selectedItemId = angle.Id; _selectedPointId = null;
        }
        else if (_tool == ToolMode.Rectangle)
        {
            var cornerA = new GeometryPoint
            {
                Label = NextPointLabel(), Kind = GeometryPointKind.RectangleCorner,
                Parents = _pendingPoints.Take(2).ToList(), Parameter1 = 0,
                Color = GeometryConstructionService.DependentPointColor
            };
            _document.Points.Add(cornerA);
            var cornerB = new GeometryPoint
            {
                Label = NextPointLabel(), Kind = GeometryPointKind.RectangleCorner,
                Parents = _pendingPoints.Take(2).ToList(), Parameter1 = 1,
                Color = GeometryConstructionService.DependentPointColor
            };
            _document.Points.Add(cornerB);
            var rectangle = new GeometryConstructionService(_document)
                .AddPolygon([_pendingPoints[0], cornerA.Id, _pendingPoints[1], cornerB.Id]);
            rectangle.Name = NextObjectName(GeometryKind.Rectangle);
            rectangle.Expression = "Rectangle";
            _selectedItemId = rectangle.Id; _selectedPointId = null;
        }
        else if (_tool is ToolMode.CircumcircularArc or ToolMode.CircumcircularSector)
        {
            try
            {
                var center = new GeometryPoint
                {
                    Label = NextPointLabel(), Kind = GeometryPointKind.Circumcenter,
                    Parents = _pendingPoints.ToList(), IsVisible = false, ShowLabel = false,
                    Color = GeometryConstructionService.DependentPointColor
                };
                _document.Points.Add(center);
                _ = GeometryEngine.Resolve(_document, center.Id);
                var arc = new GeometryItem
                {
                    Kind = _tool == ToolMode.CircumcircularSector ? GeometryKind.CircularSector : GeometryKind.CircularArc,
                    PointIds = [center.Id, _pendingPoints[0], _pendingPoints[2], _pendingPoints[1]],
                    Name = NextObjectName(_tool == ToolMode.CircumcircularSector ? GeometryKind.CircularSector : GeometryKind.CircularArc),
                    Expression = "Circumcircular", Color = DefaultGeometryColor, FillColor = DefaultGeometryColor
                };
                _document.Geometry.Add(arc); _selectedItemId = arc.Id; _selectedPointId = null;
            }
            catch (InvalidDataException ex)
            {
                _pendingPoints.Clear(); _viewModel.StatusText = ex.Message; RenderNotebook(); return;
            }
        }
        else
        {
            if (_tool == ToolMode.Ellipse)
            {
                var ellipseInput = _pendingPoints.Select(id => PositionOf(id)!.Value).ToList();
                if (SampleEllipse(ellipseInput[0], ellipseInput[1], ellipseInput[2]).Count == 0)
                {
                    _pendingPoints.Clear();
                    _viewModel.StatusText = "The ellipse needs two distinct foci and a point off their segment";
                    RenderNotebook();
                    return;
                }
            }
            GeometryKind kind = _tool switch
            {
                ToolMode.Circle => GeometryKind.Circle,
                ToolMode.Rectangle => GeometryKind.Rectangle,
                ToolMode.Ellipse => GeometryKind.Ellipse,
                ToolMode.Hyperbola => GeometryKind.Hyperbola,
                ToolMode.Parabola => GeometryKind.Parabola,
                ToolMode.ConicFivePoints => GeometryKind.Conic,
                ToolMode.Line => GeometryKind.Line,
                ToolMode.Ray => GeometryKind.Ray,
                ToolMode.Vector => GeometryKind.Vector,
                ToolMode.Semicircle => GeometryKind.Semicircle,
                ToolMode.CircularArc => GeometryKind.CircularArc,
                ToolMode.CircularSector => GeometryKind.CircularSector,
                ToolMode.Angle => GeometryKind.Angle,
                _ => GeometryKind.Segment
            };
            var item = new GeometryItem
            {
                Kind = kind,
                PointIds = _pendingPoints.ToList(),
                Name = NextObjectName(kind),
                Color = GeometryConstructionService.DefaultFigureColor(kind),
                FillColor = GeometryConstructionService.DefaultFigureFillColor(kind)
            };
            _document.Geometry.Add(item);
            _selectedItemId = item.Id;
            _selectedPointId = null;
        }
        CompleteGeometryConstruction();
        RecordChange();
        RenderNotebook();
    }

    private bool CreateCenterFromItem(GeometryItem item)
    {
        if (_document is null) return false;
        List<Guid>? parents = null;
        GeometryPointKind kind = GeometryPointKind.Midpoint;

        if (item.Kind == GeometryKind.Circle && item.PointIds.Count >= 1)
        {
            _selectedPointId = item.PointIds[0];
            _selectedItemId = null;
            RenderNotebook();
            _viewModel.StatusText = "Circle center selected";
            return true;
        }
        if (item.Kind == GeometryKind.Segment && item.PointIds.Count == 2)
            parents = item.PointIds.ToList();
        else if ((item.Kind == GeometryKind.Triangle && item.PointIds.Count == 3) ||
                 (item.Kind == GeometryKind.Polygon && item.PointIds.Count >= 3))
        {
            parents = item.PointIds.ToList();
            kind = GeometryPointKind.Centroid;
        }
        if (parents is null) return false;

        var existing = _document.Points.FirstOrDefault(p => p.Kind == kind &&
            p.Parents.Count == parents.Count && p.Parents.SequenceEqual(parents));
        if (existing is not null)
        {
            _selectedPointId = existing.Id;
            _selectedItemId = null;
            RenderNotebook();
            return true;
        }

        int previousCount = _document.Points.Count;
        var construction = new GeometryConstructionService(_document);
        _ = kind == GeometryPointKind.Centroid
            ? construction.AddCentroid(parents)
            : construction.AddMidpoint(parents[0], parents[1]);
        CompleteGeometryConstruction();
        if (_document.Points.Count != previousCount) RecordChange();
        RenderNotebook();
        _viewModel.StatusText = kind == GeometryPointKind.Centroid
            ? "Polygon centroid created" : "Segment midpoint created";
        return true;
    }

    private bool TryCreateMidpointOrCenterAt(Point position)
    {
        if (_document is null || HitPoint(position) is not null) return false;

        const double edgeTolerance = 7;
        var edgeCandidates = new List<(double Distance, Guid First, Guid Second)>();
        foreach (var item in _document.Geometry.Where(item => item.IsVisible))
        {
            if (item.Kind == GeometryKind.Segment && item.PointIds.Count == 2)
            {
                var points = ItemPoints(item);
                if (points.Count == 2)
                {
                    double distance = SegmentDistance(position, points[0], points[1]);
                    if (distance <= edgeTolerance)
                        edgeCandidates.Add((distance, item.PointIds[0], item.PointIds[1]));
                }
                continue;
            }

            if (item.Kind is not (GeometryKind.Polygon or GeometryKind.Triangle) || item.PointIds.Count < 3)
                continue;
            var vertices = ItemPoints(item);
            if (vertices.Count != item.PointIds.Count) continue;
            for (int index = 0; index < vertices.Count; index++)
            {
                int next = (index + 1) % vertices.Count;
                double distance = SegmentDistance(position, vertices[index], vertices[next]);
                if (distance <= edgeTolerance)
                    edgeCandidates.Add((distance, item.PointIds[index], item.PointIds[next]));
            }
        }

        var nearestEdge = edgeCandidates.OrderBy(candidate => candidate.Distance).FirstOrDefault();
        if (nearestEdge.First != Guid.Empty && nearestEdge.Second != Guid.Empty)
        {
            int previousCount = _document.Points.Count;
            _ = new GeometryConstructionService(_document)
                .AddMidpoint(nearestEdge.First, nearestEdge.Second);
            CompleteGeometryConstruction();
            if (_document.Points.Count != previousCount) RecordChange();
            RenderNotebook();
            _viewModel.StatusText = "Segment midpoint created";
            return true;
        }

        GeometryItem? circle = _document.Geometry.AsEnumerable().Reverse()
            .Where(item => item.IsVisible && item.Kind == GeometryKind.Circle && item.PointIds.Count >= 2)
            .Select(item => (Item: item, Points: ItemPoints(item)))
            .Where(candidate => candidate.Points.Count >= 2)
            .Select(candidate => (candidate.Item, Distance: System.Math.Abs(
                (candidate.Points[1] - candidate.Points[0]).Length -
                (position - candidate.Points[0]).Length)))
            .Where(candidate => candidate.Distance <= edgeTolerance)
            .OrderBy(candidate => candidate.Distance)
            .Select(candidate => candidate.Item)
            .FirstOrDefault();
        if (circle is not null) return CreateCenterFromItem(circle);

        GeometryItem? containingPolygon = _document.Geometry.AsEnumerable().Reverse()
            .Where(item => item.IsVisible &&
                item.Kind is GeometryKind.Polygon or GeometryKind.Triangle)
            .Select(item => (Item: item, Points: ItemPoints(item)))
            .Where(candidate => candidate.Points.Count >= 3 &&
                IsInsidePolygon(position, candidate.Points))
            // Nested polygons behave naturally: the smallest filled region under
            // the pointer is the intended target.
            .OrderBy(candidate => PolygonArea(candidate.Points))
            .Select(candidate => candidate.Item)
            .FirstOrDefault();
        return containingPolygon is not null && CreateCenterFromItem(containingPolygon);
    }

    private static double PolygonArea(IReadOnlyList<Point> points)
    {
        double twiceArea = 0;
        for (int index = 0; index < points.Count; index++)
        {
            Point current = points[index];
            Point next = points[(index + 1) % points.Count];
            twiceArea += current.X * next.Y - next.X * current.Y;
        }
        return System.Math.Abs(twiceArea) / 2;
    }

    private static bool IsIntersectionObject(GeometryItem item) =>
        GeometryIntersectionService.Supports(item);

    private GeometryItem? HitIntersectionObject(Point position)
    {
        var line = HitLineLike(position);
        if (line is not null) return line;
        if (_document is null) return null;
        return _document.Geometry.AsEnumerable().Reverse()
            .Where(i => i.IsVisible && i.Kind == GeometryKind.Circle && i.PointIds.Count >= 2)
            .FirstOrDefault(i =>
            {
                var points = ItemPoints(i);
                return points.Count >= 2 && System.Math.Abs(
                    (points[1] - points[0]).Length - (position - points[0]).Length) < 14;
            });
    }

    private List<(Point Position, int Branch)> ComputeIntersections(
        GeometryItem first, GeometryItem second) =>
        GeometryIntersectionService.Find(_document!, first, second)
            .Select(candidate => (new Point(candidate.X, candidate.Y), candidate.Branch))
            .ToList();

    private bool TryCreateNearestIntersectionAt(Point location, double hitRadius)
    {
        if (_document is null) return false;
        var supported = _document.Geometry.Where(item => item.IsVisible)
            .Where(IsIntersectionObject).ToList();
        (GeometryItem First, GeometryItem Second, Point Position, int Branch)? nearest = null;
        double nearestDistance = hitRadius;
        for (int firstIndex = 0; firstIndex < supported.Count; firstIndex++)
        for (int secondIndex = firstIndex + 1; secondIndex < supported.Count; secondIndex++)
        {
            foreach (var candidate in ComputeIntersections(
                         supported[firstIndex], supported[secondIndex]))
            {
                double distance = (candidate.Position - location).Length;
                if (distance >= nearestDistance) continue;
                nearestDistance = distance;
                nearest = (supported[firstIndex], supported[secondIndex],
                    candidate.Position, candidate.Branch);
            }
        }
        if (nearest is not { } inferred) return false;
        CreateIntersectionPoint(inferred.First, inferred.Second,
            inferred.Position, inferred.Branch);
        return true;
    }

    private void CreateIntersectionPoint(GeometryItem first, GeometryItem second,
        Point position, int branch, bool recordAndRender = true)
    {
        if (_document is null) return;
        GeometryItem line = IsLineLike(first) ? first : second;
        GeometryItem circle = first.Kind == GeometryKind.Circle ? first : second;
        GeometryPointKind kind;
        List<Guid> parents;
        if (IsLineLike(first) && IsLineLike(second))
        {
            kind = GeometryPointKind.Intersection;
            parents = new() { first.PointIds[0], first.PointIds[1], second.PointIds[0], second.PointIds[1] };
        }
        else if (first.Kind == GeometryKind.Circle && second.Kind == GeometryKind.Circle)
        {
            kind = GeometryPointKind.CircleCircleIntersection;
            parents = new() { first.PointIds[0], first.PointIds[1], second.PointIds[0], second.PointIds[1] };
        }
        else
        {
            kind = GeometryPointKind.LineCircleIntersection;
            parents = new() { line.PointIds[0], line.PointIds[1], circle.PointIds[0], circle.PointIds[1] };
        }
        var existing = _document.Points.FirstOrDefault(p =>
            p.Kind == kind && p.Parents.SequenceEqual(parents) &&
            System.Math.Abs(p.Parameter1 - branch) < 0.001);
        if (existing is not null)
        {
            CompleteGeometryConstruction();
            if (recordAndRender) RenderNotebook();
            _viewModel.StatusText = "Intersection already exists";
            return;
        }
        var intersection = new GeometryPoint
        {
            Label = NextPointLabel(), Kind = kind, Parents = parents,
            Parameter1 = branch, X = position.X, Y = position.Y,
            Color = GeometryConstructionService.DependentPointColor
        };
        _document.Points.Add(intersection);
        CompleteGeometryConstruction();
        if (recordAndRender)
        {
            RecordChange();
            RenderNotebook();
            _viewModel.StatusText = "Intersection created";
        }
    }

    private bool ConstructLineRelationAt(Point location)
    {
        if (_document is null) return false;
        if (_tool == ToolMode.Intersect)
        {
            // GeoGebra-like shortcut: clicking close to a visible crossing is
            // enough; the two source objects are inferred automatically.
            if (TryCreateNearestIntersectionAt(location, 24)) return true;

            var source = HitIntersectionObject(location);
            if (source is null)
            {
                _viewModel.StatusText = "Click near a crossing, or select a line or circle";
                return true;
            }
            if (_pendingItems.Contains(source.Id))
            {
                _viewModel.StatusText = "Select a different object";
                return true;
            }
            _pendingItems.Add(source.Id);
            _selectedItemId = source.Id;
            if (_pendingItems.Count < 2)
            {
                _viewModel.StatusText = "Intersection: select the second line or circle";
                RenderNotebook();
                return true;
            }
            var first = _document.Geometry.First(g => g.Id == _pendingItems[0]);
            var second = _document.Geometry.First(g => g.Id == _pendingItems[1]);
            var intersections = ComputeIntersections(first, second);
            if (intersections.Count == 0)
            {
                CompleteGeometryConstruction();
                _viewModel.StatusText = "These objects do not have a visible intersection";
                RenderNotebook();
                return true;
            }
            foreach (var candidate in intersections)
                CreateIntersectionPoint(first, second, candidate.Position, candidate.Branch, false);
            CompleteGeometryConstruction();
            RecordChange();
            RenderNotebook();
            _viewModel.StatusText = intersections.Count == 1
                ? "Intersection created" : $"{intersections.Count} intersections created";
            return true;
        }

        if (_tool is not (ToolMode.Parallel or ToolMode.Perpendicular)) return false;

        // GeoGebra-style input: point then line, or line then point.
        if (_pendingItems.Count == 0 && _pendingPoints.Count == 0)
        {
            var point = HitPoint(location);
            if (point is not null)
            {
                _pendingPoints.Add(point.Id);
                _selectedPointId = point.Id;
                _selectedItemId = null;
                _viewModel.StatusText = $"{_tool}: now select a line, ray or segment";
            }
            else
            {
                var line = HitLineLike(location);
                if (line is null)
                {
                    _viewModel.StatusText = "Select a point or a line, ray, or segment";
                    return true;
                }
                _pendingItems.Add(line.Id);
                _selectedItemId = line.Id;
                _selectedPointId = null;
                _viewModel.StatusText = $"{_tool}: now select or create a point";
            }
            RenderNotebook();
            return true;
        }

        GeometryItem? basis;
        Guid through;
        if (_pendingItems.Count > 0)
        {
            basis = _document.Geometry.FirstOrDefault(g => g.Id == _pendingItems[0]);
            through = SnapOrCreatePoint(location);
        }
        else
        {
            basis = HitLineLike(location);
            if (basis is null)
            {
                _viewModel.StatusText = "Select a line, ray, or segment";
                return true;
            }
            through = _pendingPoints[0];
        }
        if (basis is null || basis.PointIds.Count < 2)
        {
            _pendingItems.Clear();
            _pendingPoints.Clear();
            return true;
        }
        var relation = _tool == ToolMode.Parallel
            ? LineRelationKind.Parallel : LineRelationKind.Perpendicular;
        var (_, result) = new GeometryConstructionService(_document).AddRelatedLine(
            relation, through, basis.PointIds[0], basis.PointIds[1]);
        CompleteGeometryConstruction();
        RecordChange();
        RenderNotebook();
        return true;
    }

    private Vector ConstrainRigidDelta(Vector desired)
    {
        if (_dragVertexPositions.Count == 0) return desired;
        double minX = _dragVertexPositions.Values.Min(p => p.X);
        double maxX = _dragVertexPositions.Values.Max(p => p.X);
        desired.X = System.Math.Clamp(desired.X, -minX, PageWidth - maxX);

        var pages = _dragVertexPositions.Values
            .Select(p => PageIndexForY(p.Y))
            .Distinct().ToList();
        if (pages.Count == 1)
        {
            double top = PageTop(pages[0]);
            double bottom = top + PageHeightAt(pages[0]);
            double minY = _dragVertexPositions.Values.Min(p => p.Y);
            double maxY = _dragVertexPositions.Values.Max(p => p.Y);
            desired.Y = System.Math.Clamp(desired.Y, top - minY, bottom - maxY);
        }
        else
        {
            double minY = _dragVertexPositions.Values.Min(p => p.Y);
            double maxY = _dragVertexPositions.Values.Max(p => p.Y);
            desired.Y = System.Math.Clamp(desired.Y, -minY, Board.Height - maxY);
        }
        return desired;
    }

    private IEnumerable<Guid> MovableIdsForItem(GeometryItem item)
    {
        if (_document is null) return [];
        if (item.Kind == GeometryKind.Line && item.PointIds.Count >= 2)
        {
            var directionPoint = _document.Points.FirstOrDefault(point => point.Id == item.PointIds[1]);
            if (directionPoint?.Kind is GeometryPointKind.ParallelHelper or
                GeometryPointKind.PerpendicularHelper)
                return [item.PointIds[0]];
        }
        return item.PointIds;
    }

    private bool PrepareSelectionDrag()
    {
        if (_document is null) return false;
        _dragVertexPositions.Clear();

        foreach (Guid id in SelectedPointIds())
        {
            var point = _document.Points.FirstOrDefault(candidate => candidate.Id == id);
            if (point?.IsLocked == true) return SelectionIsLocked();
            if (point?.Kind == GeometryPointKind.Free)
                _dragVertexPositions[point.Id] = new Point(point.X, point.Y);
        }

        foreach (Guid id in SelectedItemIds())
        {
            var item = _document.Geometry.FirstOrDefault(candidate => candidate.Id == id);
            if (item is null) continue;
            if (item.IsLocked) return SelectionIsLocked();
            var movable = GeometryEngine.FreeAncestors(_document, MovableIdsForItem(item));
            if (movable.Any(point => point.IsLocked)) return SelectionIsLocked();
            foreach (var point in movable)
                _dragVertexPositions[point.Id] = new Point(point.X, point.Y);
        }
        return _dragVertexPositions.Count > 0;
    }

    private bool SelectionIsLocked()
    {
        _dragVertexPositions.Clear();
        _viewModel.StatusText = "Unlock every selected object before moving the selection";
        return false;
    }

    private static Rect SelectionRect(Point first, Point second) => new(
        new Point(System.Math.Min(first.X, second.X), System.Math.Min(first.Y, second.Y)),
        new Point(System.Math.Max(first.X, second.X), System.Math.Max(first.Y, second.Y)));

    private void BeginMarqueeSelection(Point location, bool additive)
    {
        _marqueeSelecting = true;
        _marqueeAdditive = additive;
        _marqueeStart = location;
        _marqueeVisual = new Rectangle
        {
            Width = 0,
            Height = 0,
            Fill = BrushOf("#6366F1", 0.08),
            Stroke = BrushOf("#6366F1", 0.55),
            StrokeThickness = 1.5,
            StrokeDashArray = new DoubleCollection { 5, 3 },
            IsHitTestVisible = false
        };
        Canvas.SetLeft(_marqueeVisual, location.X);
        Canvas.SetTop(_marqueeVisual, location.Y);
        ChromeLayer.Children.Add(_marqueeVisual);
        Board.CaptureMouse();
    }

    private void UpdateMarqueeSelection(Point location)
    {
        if (_marqueeVisual is null) return;
        Rect area = SelectionRect(_marqueeStart, location);
        Canvas.SetLeft(_marqueeVisual, area.Left);
        Canvas.SetTop(_marqueeVisual, area.Top);
        _marqueeVisual.Width = area.Width;
        _marqueeVisual.Height = area.Height;
    }

    private Rect? SelectionBounds(GeometryItem item)
    {
        var points = ItemPoints(item);
        if ((item.Kind is GeometryKind.Line or GeometryKind.Ray) && points.Count == 2)
        {
            var extended = ExtendedLineEndpoints(points[0], points[1], item.Kind == GeometryKind.Ray);
            if (extended is not null) points = [extended.Value.Start, extended.Value.End];
        }
        if (item.Kind == GeometryKind.Circle && points.Count >= 2)
        {
            double radius = (points[1] - points[0]).Length;
            return new Rect(points[0].X - radius, points[0].Y - radius, radius * 2, radius * 2);
        }
        if (points.Count == 0) return null;
        double minX = points.Min(point => point.X), maxX = points.Max(point => point.X);
        double minY = points.Min(point => point.Y), maxY = points.Max(point => point.Y);
        return new Rect(minX, minY, System.Math.Max(1, maxX - minX), System.Math.Max(1, maxY - minY));
    }

    private void FinishMarqueeSelection(Point location)
    {
        if (_document is null) return;
        Rect area = SelectionRect(_marqueeStart, location);
        _marqueeSelecting = false;
        _marqueeVisual = null;
        if (!_marqueeAdditive) ClearGeometrySelection();

        if (area.Width >= 3 && area.Height >= 3)
        {
            foreach (var point in _document.Points.Where(point => point.IsVisible))
                if (area.Contains(PositionOf(point))) _selectedPointIds.Add(point.Id);
            foreach (var item in _document.Geometry.Where(item => item.IsVisible))
                if (SelectionBounds(item) is Rect bounds && area.IntersectsWith(bounds))
                    _selectedItemIds.Add(item.Id);

            // Image widgets participate in Move's box selection as first-class
            // notebook objects. The image collection is rendered in list order,
            // so choose the last intersecting image (the visually topmost one)
            // when several images overlap the same marquee.
            var selectedImage = _document.ImageWidgets
                .Where(image => image.IsVisible && area.IntersectsWith(
                    new Rect(image.X, image.Y, image.Width, image.Height)))
                .LastOrDefault();
            if (selectedImage is not null)
            {
                _selectedImageWidgetId = selectedImage.Id;
                _selectedTextWidgetId = null;
            }
        }

        Guid lastPoint = _selectedPointIds.LastOrDefault();
        Guid lastItem = _selectedItemIds.LastOrDefault();
        _selectedItemId = lastItem == Guid.Empty ? null : lastItem;
        _selectedPointId = lastItem == Guid.Empty && lastPoint != Guid.Empty ? lastPoint : null;
        PropertiesPanel.Visibility = Visibility.Collapsed;
        int selectedObjectCount = SelectionCount + (_selectedImageWidgetId is null ? 0 : 1);
        _viewModel.StatusText = selectedObjectCount == 0
            ? "Selection cleared"
            : $"{selectedObjectCount} object(s) selected";
        RenderNotebook();
    }

    private bool HandleObjectActionTool(Point location)
    {
        if (_document is null || _tool is not (ToolMode.ShowHideObject or
            ToolMode.ShowHideLabel or ToolMode.CopyVisualStyle)) return false;
        var point = HitPoint(location);
        var item = point is null ? HitSelectableItem(location) : null;
        if (point is null && item is null)
        {
            _viewModel.StatusText = "Select a point or geometry object";
            return true;
        }

        if (_tool == ToolMode.ShowHideObject)
        {
            bool nowVisible;
            if (point is not null)
            {
                point.IsVisible = !point.IsVisible;
                nowVisible = point.IsVisible;
            }
            else
            {
                item!.IsVisible = !item.IsVisible;
                nowVisible = item.IsVisible;
            }
            ClearGeometrySelection();
            RecordChange();
            RenderNotebook();
            _viewModel.StatusText = nowVisible
                ? "Object shown • click it again to hide"
                : "Object hidden • its ghost remains clickable in this tool";
            return true;
        }
        if (_tool == ToolMode.ShowHideLabel)
        {
            if (point is not null) point.ShowLabel = !point.ShowLabel;
            else item!.ShowLabel = !item.ShowLabel;
            RecordChange();
            RenderNotebook();
            _viewModel.StatusText = "Label visibility changed";
            return true;
        }

        if (_visualStyleSourcePointId is null && _visualStyleSourceItemId is null)
        {
            _visualStyleSourcePointId = point?.Id;
            _visualStyleSourceItemId = item?.Id;
            if (point is not null) SelectOnlyPoint(point.Id);
            else SelectOnlyItem(item!.Id);
            RenderNotebook();
            _viewModel.StatusText = "Visual style copied • select one or more target objects";
            return true;
        }

        var sourcePoint = _visualStyleSourcePointId is Guid sourcePointId
            ? _document.Points.FirstOrDefault(candidate => candidate.Id == sourcePointId) : null;
        var sourceItem = _visualStyleSourceItemId is Guid sourceItemId
            ? _document.Geometry.FirstOrDefault(candidate => candidate.Id == sourceItemId) : null;
        string color = sourcePoint?.Color ?? sourceItem?.Color ?? DefaultGeometryColor;
        double opacity = sourcePoint?.Opacity ?? sourceItem?.Opacity ?? 1;
        bool showLabel = sourcePoint?.ShowLabel ?? sourceItem?.ShowLabel ?? false;
        if (point is not null)
        {
            point.Color = color;
            point.Opacity = opacity;
            point.ShowLabel = showLabel;
            if (sourcePoint is not null) point.Size = sourcePoint.Size;
            SelectOnlyPoint(point.Id);
        }
        else
        {
            item!.Color = color;
            item.FillColor = sourceItem?.FillColor ?? color;
            item.Opacity = opacity;
            item.ShowLabel = showLabel;
            if (sourceItem is not null) item.Thickness = sourceItem.Thickness;
            SelectOnlyItem(item.Id);
        }
        RecordChange();
        RenderNotebook();
        _viewModel.StatusText = "Visual style applied • select another target or press Esc";
        return true;
    }

    private void Board_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_document is null) return;
        var location = e.GetPosition(Board);
        if (_tool == ToolMode.Eraser)
        {
            EraseGeometryAt(location);
            return;
        }
        if (_tool == ToolMode.RegionEraser)
        {
            _regionEraseGesture = true;
            _regionEraseChanged = false;
            _pendingInkAdded.Clear();
            _pendingInkRemoved.Clear();
            return;
        }
        if (_tool is ToolMode.Pen or ToolMode.Highlighter)
            return;
        if (_tool == ToolMode.InkSelect)
        {
            Board.Focus();
            var selectedInk = Board.GetSelectedStrokes();
            if (selectedInk.Count > 0)
            {
                Rect selectionBounds = Board.GetSelectionBounds();
                selectionBounds.Inflate(InkSelectionChromePadding, InkSelectionChromePadding);
                if (!selectionBounds.Contains(location))
                {
                    // Consume the empty-paper click ourselves. WPF normally clears
                    // the selection after PreviewMouseUp, which leaves its internal
                    // selection behavior stale until a later input cycle. Clearing
                    // and rearming here makes the very next drag a fresh lasso.
                    DismissInkSelection(rearm: true);
                    e.Handled = true;
                    return;
                }
            }
            if (_inkSelectionNeedsRearm)
                RearmInkSelectionMode();
            else if (Board.EditingMode != InkCanvasEditingMode.Select)
                Board.EditingMode = InkCanvasEditingMode.Select;
            return;
        }
        if (_tool == ToolMode.Text)
        {
            CreateTextWidgetAt(location);
            e.Handled = true;
            return;
        }
        if (_tool == ToolMode.Pan)
        {
            _isPanning = true;
            _panStart = e.GetPosition(BoardScroller);
            _panHorizontalOffset = BoardScroller.HorizontalOffset;
            _panVerticalOffset = BoardScroller.VerticalOffset;
            Board.Cursor = Cursors.SizeAll;
            Board.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (HandleNotebookElementActionTool(location) || HandleObjectActionTool(location))
        {
            e.Handled = true;
            return;
        }
        if (_tool is ToolMode.Delete or ToolMode.ViewDelete)
        {
            if (!EraseNotebookElementAt(location))
            {
                var point = HitPoint(location);
                if (point is not null) RemovePointWithDependents(point.Id);
                else
                {
                    var figure = HitItem(location);
                    if (figure is not null) RemoveItem(figure.Id);
                }
            }
            e.Handled = true;
            return;
        }
        if (_tool == ToolMode.PointOnObject)
        {
            CreateSmartPointAt(location);
            e.Handled = true;
            return;
        }
        if (_tool == ToolMode.AttachDetach)
        {
            AttachOrDetachAt(location);
            e.Handled = true;
            return;
        }
        if (_tool is ToolMode.SegmentLength or ToolMode.CircleRadius)
        {
            CreateFixedSizeObjectAt(location, _tool == ToolMode.CircleRadius);
            e.Handled = true;
            return;
        }
        if (CreateCompassCircleAt(location))
        {
            e.Handled = true;
            return;
        }
        if (HandleTraceTool(location) || ConstructAdvancedRelationAt(location) ||
            CreateVectorFromPointAt(location))
        {
            e.Handled = true;
            return;
        }
        if (CreateMeasurementAt(location))
        {
            e.Handled = true;
            return;
        }
        if (_tool == ToolMode.PerpendicularBisector && HitPoint(location) is null)
        {
            var segment = HitLineLike(location);
            if (segment?.Kind == GeometryKind.Segment && segment.PointIds.Count >= 2)
            {
                CreatePerpendicularBisector(segment.PointIds[0], segment.PointIds[1]);
                RecordChange();
                RenderNotebook();
                e.Handled = true;
                return;
            }
        }
        if (_tool == ToolMode.Midpoint)
        {
            // Resolve each finite edge by its actual pointer distance. This avoids
            // an adjacent triangle side or the filled polygon winning merely due
            // to draw order. Only a click away from every edge may create a centroid.
            if (TryCreateMidpointOrCenterAt(location))
            {
                e.Handled = true;
                return;
            }
        }
        if (ConstructLineRelationAt(location))
        {
            e.Handled = true;
            return;
        }
        if (ConstructTransformationAt(location))
        {
            e.Handled = true;
            return;
        }
        if (_tool == ToolMode.Polyline && e.ClickCount >= 2 && FinishPolyline())
        {
            e.Handled = true;
            return;
        }
        if (_tool == ToolMode.BestFit && e.ClickCount >= 2 && FinishBestFitLine())
        {
            e.Handled = true;
            return;
        }
        if (_tool == ToolMode.Move)
        {
            if (TryBeginNotebookElementInteraction(location, e.ClickCount))
            {
                e.Handled = true;
                return;
            }
            if (TryBeginAdvancedWorkspaceInteraction(location))
            {
                e.Handled = true;
                return;
            }
            if (TryBeginGraphInteraction(location, e.ClickCount))
            {
                e.Handled = true;
                return;
            }
            _dragItemId = null;
            _dragPointId = null;
            _dragSelection = false;
            _dragChanged = false;
            _selectionClickPending = false;
            _dragVertexPositions.Clear();
            bool additive = (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0;
            var point = HitPoint(location);
            var figure = point is null ? HitSelectableItem(location) : null;

            if (additive && (point is not null || figure is not null))
            {
                if (point is not null) TogglePointSelection(point.Id);
                else if (figure is not null) ToggleItemSelection(figure.Id);
                PropertiesPanel.Visibility = Visibility.Collapsed;
                RenderNotebook();
                e.Handled = true;
                return;
            }

            if (point is null && figure is null)
            {
                if (!additive) ClearGeometrySelection();
                _selectedGraphId = null;
                _selectedThreeDId = null;
                _selectedStatisticsId = null;
                PropertiesPanel.Visibility = Visibility.Collapsed;
                RenderNotebook();
                e.Handled = true;
                return;
            }

            if (point is not null)
            {
                _selectedThreeDId = null; _selectedStatisticsId = null;
                if (!IsPointSelected(point.Id)) SelectOnlyPoint(point.Id);
                else
                {
                    _selectedPointIds.Add(point.Id);
                    _selectedPointId = point.Id;
                    _selectedItemId = null;
                }
                _selectionClickPending = true;
                if (!point.IsLocked && point.Kind is GeometryPointKind.PointOnLine or GeometryPointKind.PointOnCircle)
                    _dragPointId = point.Id;
                _viewModel.StatusText = $"Point {GeometryNameService.ToDisplayName(point.Label)} selected";
            }
            else if (figure is not null)
            {
                _selectedThreeDId = null; _selectedStatisticsId = null;
                if (!IsItemSelected(figure.Id)) SelectOnlyItem(figure.Id);
                else
                {
                    _selectedItemIds.Add(figure.Id);
                    _selectedItemId = figure.Id;
                    _selectedPointId = null;
                }
                _selectionClickPending = true;
                _dragX = figure.X1; _dragY = figure.Y1;
                _dragX2 = figure.X2; _dragY2 = figure.Y2;
                if (figure.PointIds.Count == 0) _dragItemId = figure.Id;
                if (figure.Kind == GeometryKind.Function) FunctionBox.Text = figure.Expression;
                _viewModel.StatusText = $"{figure.Kind}: {figure.Name} selected";
            }
            if (SelectionCount == 0)
            {
                PropertiesPanel.Visibility = Visibility.Collapsed;
                Board.Cursor = Cursors.Arrow;
            }
            else if (_dragItemId is null && _dragPointId is null)
            {
                _dragSelection = PrepareSelectionDrag();
            }
            _dragStart = location;
            if (_dragSelection || _dragPointId is not null || _dragItemId is not null)
                Board.CaptureMouse();
            RenderNotebook();
            e.Handled = true;
            return;
        }
        ConstructAt(location);
        e.Handled = true;
    }

    private void Board_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_document is null) return;
        if (_mouseRightInkErase)
        {
            if (e.RightButton == MouseButtonState.Pressed)
            {
                EraseInkAndGeometryAt(e.GetPosition(Board));
                e.Handled = true;
            }
            return;
        }
        if (e.LeftButton == MouseButtonState.Pressed && HandleNotebookElementMouseMove(e))
        {
            e.Handled = true;
            return;
        }
        if (e.LeftButton == MouseButtonState.Pressed && HandleAdvancedMouseMove(e))
        {
            e.Handled = true;
            return;
        }
        if (e.LeftButton == MouseButtonState.Pressed && HandleGraphMouseMove(e))
        {
            e.Handled = true;
            return;
        }
        if (_marqueeSelecting)
        {
            if (e.RightButton == MouseButtonState.Pressed)
            {
                UpdateMarqueeSelection(e.GetPosition(Board));
                e.Handled = true;
            }
            return;
        }
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            Point hover = e.GetPosition(Board);
            if (UpdateNotebookElementPointer(hover)) return;
            bool overGraph = UpdateGraphPointerStatus(hover);
            bool overAdvanced = _document.ThreeDWorkspaces.Any(value => Contains(value.X, value.Y, value.Width, value.Height, hover)) ||
                _document.StatisticsWorkspaces.Any(value => Contains(value.X, value.Y, value.Width, value.Height, hover));
            Board.Cursor = overAdvanced ? Cursors.Hand : overGraph
                ? _graphHoverCursor
                : IsPointerOverToolInput(hover)
                ? Cursors.Hand
                : _tool is ToolMode.Pen or ToolMode.Highlighter ? Cursors.Pen
                : _tool is ToolMode.Eraser or ToolMode.RegionEraser ? Cursors.Cross
                : _tool == ToolMode.Pan ? Cursors.SizeAll
                : Cursors.Arrow;
            return;
        }
        if (_isPanning)
        {
            Vector panDelta = e.GetPosition(BoardScroller) - _panStart;
            BoardScroller.ScrollToHorizontalOffset(_panHorizontalOffset - panDelta.X);
            BoardScroller.ScrollToVerticalOffset(_panVerticalOffset - panDelta.Y);
            e.Handled = true;
            return;
        }
        if (_tool == ToolMode.Eraser)
        {
            EraseGeometryAt(e.GetPosition(Board));
            return;
        }
        if (!_dragSelection && _dragPointId is null && _dragItemId is null) return;
        Point location = e.GetPosition(Board);
        Vector delta = location - _dragStart;
        if (delta.Length < 0.5 && !_dragChanged) return;
        var movedSourceIds = new HashSet<Guid>();

        if (_dragSelection && _dragVertexPositions.Count > 0)
        {
            Vector rigidDelta = ConstrainRigidDelta(delta);
            foreach (var (id, start) in _dragVertexPositions)
            {
                var point = _document.Points.FirstOrDefault(candidate => candidate.Id == id);
                if (point is null) continue;
                point.X = start.X + rigidDelta.X;
                point.Y = start.Y + rigidDelta.Y;
                movedSourceIds.Add(point.Id);
            }
        }
        else if (_dragPointId is Guid vertexId)
        {
            var point = _document.Points.FirstOrDefault(p => p.Id == vertexId);
            if (point is not null)
            {
                if (point.Kind is GeometryPointKind.PointOnLine or GeometryPointKind.PointOnCircle)
                    MoveConstrainedPoint(point, location);
                else
                {
                    point.X = System.Math.Clamp(_dragX + delta.X, 0, PageWidth);
                    point.Y = ClampToPaper(_dragY + delta.Y);
                }
                movedSourceIds.Add(point.Id);
            }
        }
        else if (_dragItemId is Guid figureId)
        {
            var figure = _document.Geometry.FirstOrDefault(g => g.Id == figureId);
            if (figure is not null)
            {
                if (figure.Kind == GeometryKind.Function)
                {
                    figure.X1 = System.Math.Clamp(_dragX + delta.X, 0, PageWidth - 130);
                    figure.Y1 = System.Math.Clamp(_dragY + delta.Y, 0, Board.Height - 100);
                }
                else if (_dragVertexPositions.Count > 0)
                {
                    Vector rigidDelta = ConstrainRigidDelta(delta);
                    foreach (var (id, start) in _dragVertexPositions)
                    {
                        var v = _document.Points.FirstOrDefault(p => p.Id == id);
                        if (v is null) continue;
                        v.X = start.X + rigidDelta.X;
                        v.Y = start.Y + rigidDelta.Y;
                        movedSourceIds.Add(v.Id);
                    }
                }
                else if (figure.PointIds.Count == 0)
                {
                    // Legacy v0.1 independent shapes have two absolute endpoints.
                    figure.X1 = _dragX + delta.X;
                    figure.Y1 = _dragY + delta.Y;
                    figure.X2 = _dragX2 + delta.X;
                    figure.Y2 = _dragY2 + delta.Y;
                }
            }
        }
        if (movedSourceIds.Count > 0)
        {
            try { GeometryEngine.RecomputeAffected(_document, movedSourceIds); }
            catch (InvalidDataException exception)
            {
                _viewModel.StatusText = exception.Message;
            }
        }
        _dragChanged = true;
        CaptureTraceSamples();
        RenderNotebook();
        e.Handled = true;
    }

    private void CaptureTraceSamples()
    {
        if (_document is null) return;
        foreach (var point in _document.Points.Where(value => value.ShowTrace))
        {
            Point location = PositionOf(point);
            AddTraceSample(point.Trace, location);
        }
        foreach (var item in _document.Geometry.Where(value => value.ShowTrace))
        {
            var positions = ItemPoints(item);
            if (positions.Count == 0) continue;
            AddTraceSample(item.Trace, new Point(positions.Average(value => value.X),
                positions.Average(value => value.Y)));
        }
    }

    private static void AddTraceSample(List<GeometryTracePoint> trace, Point location)
    {
        if (!double.IsFinite(location.X) || !double.IsFinite(location.Y)) return;
        if (trace.Count > 0)
        {
            double dx = trace[^1].X - location.X, dy = trace[^1].Y - location.Y;
            if (dx * dx + dy * dy < 4) return;
        }
        trace.Add(new GeometryTracePoint { X = location.X, Y = location.Y });
        if (trace.Count > 4000) trace.RemoveRange(0, trace.Count - 4000);
    }

    private void Board_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_regionEraseGesture)
        {
            _regionEraseGesture = false;
            FinishRegionEraseHistory();
            return;
        }
        if (_tool == ToolMode.InkSelect)
        {
            ScheduleInkSelectionRearm();
            return;
        }
        if (FinishNotebookElementInteraction()) { e.Handled = true; return; }
        if (FinishAdvancedWorkspaceInteraction()) { e.Handled = true; return; }
        if (FinishGraphInteraction()) { e.Handled = true; return; }
        if (_isPanning)
        {
            _isPanning = false;
            if (Board.IsMouseCaptured) Board.ReleaseMouseCapture();
            Board.Cursor = Cursors.SizeAll;
            e.Handled = true;
            return;
        }
        if (!_selectionClickPending && !_dragSelection && _dragItemId is null && _dragPointId is null) return;
        if (Board.IsMouseCaptured) Board.ReleaseMouseCapture();
        bool moved = _dragChanged;
        _dragPointId = null;
        _dragItemId = null;
        _dragSelection = false;
        _dragVertexPositions.Clear();
        if (moved) RecordChange();
        else RefreshPropertiesPanelIfOpen();
        _dragChanged = false;
        _selectionClickPending = false;
        e.Handled = true;
    }

    private void Board_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_document is null) return;
        Point location = e.GetPosition(Board);
        if (_tool == ToolMode.InkSelect)
        {
            if (TryShowInkSelectionContextMenu(location))
            {
                e.Handled = true;
                return;
            }
        }

        // Object inspection is global. A user should not have to switch back to
        // Move just to edit an existing object while drawing or constructing.
        if (TryShowNotebookElementContextMenu(location)) { e.Handled = true; return; }
        if (TryShowAdvancedContextMenu(location)) { e.Handled = true; return; }
        var graph = HitGraph(location);
        if (graph is not null)
        {
            ClearGeometrySelection();
            _selectedGraphId = graph.Id;
            RenderNotebook(); ShowGraphContextMenu(graph); e.Handled = true; return;
        }
        var point = HitPoint(location);
        var item = point is null ? HitSelectableItem(location) : null;
        if (point is not null || item is not null)
        {
            if (point is not null)
            {
                if (!IsPointSelected(point.Id)) SelectOnlyPoint(point.Id);
                else { _selectedPointId = point.Id; _selectedItemId = null; }
            }
            else if (item is not null)
            {
                if (!IsItemSelected(item.Id)) SelectOnlyItem(item.Id);
                else { _selectedItemId = item.Id; _selectedPointId = null; }
            }
            RenderNotebook();
            ShowSelectionContextMenu(location);
            e.Handled = true;
            return;
        }

        // Preserve the fast right-button stroke eraser on empty paper and ink.
        // Existing notebook/geometry objects above always receive their menu first.
        if (_tool is ToolMode.Pen or ToolMode.Highlighter)
        {
            _mouseRightInkErase = true;
            Board.EditingMode = InkCanvasEditingMode.EraseByStroke;
            Board.Cursor = Cursors.Cross;
            Board.CaptureMouse();
            EraseInkAndGeometryAt(location);
            e.Handled = true;
            return;
        }

        if (_tool != ToolMode.Move) return;
        bool additive = (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0;
        if (!additive) ClearGeometrySelection();
        PropertiesPanel.Visibility = Visibility.Collapsed;
        RenderNotebook();
        BeginMarqueeSelection(location, additive);
        e.Handled = true;
    }

    private void Board_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_mouseRightInkErase)
        {
            _mouseRightInkErase = false;
            if (Board.IsMouseCaptured) Board.ReleaseMouseCapture();
            RestoreInkEditingMode();
            ApplyInkStyle();
            e.Handled = true;
            return;
        }
        if (!_marqueeSelecting) return;
        if (Board.IsMouseCaptured) Board.ReleaseMouseCapture();
        FinishMarqueeSelection(e.GetPosition(Board));
        Board.Cursor = Cursors.Arrow;
        e.Handled = true;
    }

    private void Board_PreviewStylusDown(object sender, StylusDownEventArgs e)
    {
        if (_tool == ToolMode.RegionEraser)
        {
            _regionEraseGesture = true;
            _regionEraseChanged = false;
            _pendingInkAdded.Clear();
            _pendingInkRemoved.Clear();
        }
        if (e.StylusDevice.Inverted || _stylusEraseButtonDown)
            EraseGeometryAt(e.GetPosition(Board));
    }

    private void Board_PreviewStylusUp(object sender, StylusEventArgs e)
    {
        if (_regionEraseGesture)
        {
            _regionEraseGesture = false;
            FinishRegionEraseHistory();
        }
    }

    private void Board_PreviewStylusMove(object sender, StylusEventArgs e)
    {
        if (e.StylusDevice.Inverted || _stylusEraseButtonDown)
            EraseGeometryAt(e.GetPosition(Board));
    }

    private void Board_PreviewStylusButtonDown(object sender, StylusButtonEventArgs e)
    {
        if (_tool is not (ToolMode.Pen or ToolMode.Highlighter) || !IsEraserStylusButton(e)) return;
        _stylusEraseButtonDown = true;
        Board.EditingMode = InkCanvasEditingMode.EraseByStroke;
        EraseGeometryAt(e.GetPosition(Board));
    }

    private void Board_PreviewStylusButtonUp(object sender, StylusButtonEventArgs e)
    {
        if (!_stylusEraseButtonDown || !IsEraserStylusButton(e)) return;
        _stylusEraseButtonDown = false;
        Board.EditingMode = _tool switch
        {
            ToolMode.Pen or ToolMode.Highlighter => InkCanvasEditingMode.Ink,
            ToolMode.Eraser => InkCanvasEditingMode.EraseByStroke,
            ToolMode.RegionEraser => InkCanvasEditingMode.EraseByPoint,
            ToolMode.InkSelect => InkCanvasEditingMode.Select,
            _ => InkCanvasEditingMode.None
        };
    }

    private static bool IsEraserStylusButton(StylusButtonEventArgs e)
    {
        // Keep the v0.6.1 name-based path. Some tablet drivers report their
        // erase switch with the tip GUID, so rejecting TipButton by GUID breaks it.
        string name = e.StylusButton.Name ?? string.Empty;
        return name.Contains("barrel", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("secondary", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("eraser", StringComparison.OrdinalIgnoreCase);
    }

    private void RestoreInkEditingMode()
    {
        Board.EditingMode = _tool switch
        {
            ToolMode.Pen or ToolMode.Highlighter => InkCanvasEditingMode.Ink,
            ToolMode.Eraser => InkCanvasEditingMode.EraseByStroke,
            ToolMode.RegionEraser => InkCanvasEditingMode.EraseByPoint,
            ToolMode.InkSelect => InkCanvasEditingMode.Select,
            _ => InkCanvasEditingMode.None
        };
        Board.Cursor = _tool is ToolMode.Pen or ToolMode.Highlighter ? Cursors.Pen :
            _tool is ToolMode.Eraser or ToolMode.RegionEraser ? Cursors.Cross : Cursors.Arrow;
    }

    private void EraseGeometryAt(Point location)
    {
        if (_document is null) return;
        if (EraseNotebookElementAt(location)) return;
        var point = HitPoint(location);
        if (point is not null)
        {
            RemovePointWithDependents(point.Id);
            return;
        }
        var item = HitItem(location);
        if (item is not null) RemoveItem(item.Id);
    }

    private void EraseInkAndGeometryAt(Point location)
    {
        var strokes = Board.Strokes.HitTest(location, 12);
        if (strokes.Count > 0)
        {
            Board.Strokes.Remove(strokes);
            return;
        }
        EraseGeometryAt(location);
    }

    private void RemoveItem(Guid id)
    {
        if (_document is null) return;
        var removed = _document.Geometry.FirstOrDefault(x => x.Id == id);
        if (removed is null) return;
        if (removed.IsLocked)
        {
            _viewModel.StatusText = "Unlock the object before deleting it";
            return;
        }
        var construction = new GeometryConstructionService(_document);
        var removedIds = construction.ExpandOwnedFigureIds([id]);
        construction.DeleteFigures([id]);
        foreach (var group in _document.Groups) group.ItemIds.RemoveAll(removedIds.Contains);
        _document.Groups.RemoveAll(group => group.PointIds.Count + group.ItemIds.Count < 2);
        ClearGeometrySelection();
        PropertiesPanel.Visibility = Visibility.Collapsed;
        RecordChange();
        RenderNotebook();
    }

    private void RemovePointWithDependents(Guid id)
    {
        if (_document is null) return;
        var point = _document.Points.FirstOrDefault(candidate => candidate.Id == id);
        if (point?.IsLocked == true)
        {
            _viewModel.StatusText = "Unlock the point before deleting it";
            return;
        }
        if (!GeometryEngine.DeletePoint(_document, id)) return;
        _document.Groups.RemoveAll(group =>
        {
            group.PointIds.RemoveAll(pointId => !_document.Points.Any(point => point.Id == pointId));
            group.ItemIds.RemoveAll(itemId => !_document.Geometry.Any(item => item.Id == itemId));
            return group.PointIds.Count + group.ItemIds.Count < 2;
        });
        ClearGeometrySelection();
        PropertiesPanel.Visibility = Visibility.Collapsed;
        _pendingPoints.Clear();
        RecordChange();
        RenderNotebook();
    }

    private void DeleteSelectedFigure()
    {
        var selectedInk = Board.GetSelectedStrokes();
        if (selectedInk.Count > 0)
        {
            int inkCount = selectedInk.Count;
            Board.Strokes.Remove(selectedInk);
            DismissInkSelection(rearm: true);
            _viewModel.StatusText = inkCount == 1 ? "Ink stroke deleted" : $"{inkCount} ink strokes deleted";
            return;
        }
        if (_document is null) return;
        if (DeleteSelectedNotebookElement()) return;
        if (_selectedThreeDId is not null && SelectionCount == 0)
        {
            DeleteThreeD_Click(this, new RoutedEventArgs());
            return;
        }
        if (_selectedStatisticsId is not null && SelectionCount == 0)
        {
            DeleteStatistics_Click(this, new RoutedEventArgs());
            return;
        }
        if (_selectedGraphExpressionId is Guid expressionId && _selectedGraphId is Guid parentGraphId &&
            _document.Graphs.FirstOrDefault(graph => graph.Id == parentGraphId) is { } expressionGraph)
        {
            expressionGraph.Expressions.RemoveAll(expression => expression.Id == expressionId);
            expressionGraph.Analysis.RemoveAll(value => value.FirstExpressionId == expressionId || value.SecondExpressionId == expressionId);
            _selectedGraphExpressionId = null;
            RecordChange(); RefreshGraphEditor(); RenderNotebook();
            _viewModel.StatusText = "Function deleted";
            return;
        }
        if (_selectedGraphAnalysisId is Guid analysisId && _selectedGraphId is Guid analysisGraphId &&
            _document.Graphs.FirstOrDefault(graph => graph.Id == analysisGraphId) is { } analysisGraph)
        {
            analysisGraph.Analysis.RemoveAll(value => value.Id == analysisId);
            _selectedGraphAnalysisId = null;
            RecordChange(); RefreshGraphEditor(); RenderNotebook();
            _viewModel.StatusText = "Analysis object deleted";
            return;
        }
        if (_selectedGraphId is not null && SelectionCount == 0)
        {
            DeleteSelectedGraph();
            return;
        }
        var pointIds = SelectedPointIds().ToList();
        var itemIds = SelectedItemIds().ToHashSet();
        if (pointIds.Count == 0 && itemIds.Count == 0) return;
        bool locked = pointIds.Any(id => _document.Points.FirstOrDefault(point => point.Id == id)?.IsLocked == true) ||
                      itemIds.Any(id => _document.Geometry.FirstOrDefault(item => item.Id == id)?.IsLocked == true);
        if (locked)
        {
            _viewModel.StatusText = "Unlock every selected object before deleting the selection";
            return;
        }

        var construction = new GeometryConstructionService(_document);
        var removedItemIds = construction.ExpandOwnedFigureIds(itemIds);
        construction.DeleteFigures(itemIds);
        foreach (Guid id in pointIds) GeometryEngine.DeletePoint(_document, id);
        _document.Groups.RemoveAll(group =>
        {
            group.PointIds.RemoveAll(pointId => !_document.Points.Any(point => point.Id == pointId));
            group.ItemIds.RemoveAll(itemId => !_document.Geometry.Any(item => item.Id == itemId));
            return group.PointIds.Count + group.ItemIds.Count < 2;
        });
        int count = pointIds.Count + removedItemIds.Count;
        ClearGeometrySelection();
        PropertiesPanel.Visibility = Visibility.Collapsed;
        _pendingPoints.Clear();
        RecordChange();
        RenderNotebook();
        _viewModel.StatusText = count == 1 ? "Object deleted" : $"{count} objects deleted";
    }

    private bool TryShowInkSelectionContextMenu(Point location)
    {
        var selected = Board.GetSelectedStrokes();
        if (selected.Count == 0) return false;
        Rect bounds = Board.GetSelectionBounds();
        bounds.Inflate(8, 8);
        if (!bounds.Contains(location)) return false;

        var menu = new ContextMenu
        {
            Placement = PlacementMode.MousePoint,
            PlacementTarget = Board
        };
        menu.Items.Add(new MenuItem
        {
            Header = selected.Count == 1 ? "1 ink stroke" : $"{selected.Count} ink strokes",
            IsEnabled = false
        });
        menu.Items.Add(new Separator());

        RecognizedInkShape? recognized = InkShapeRecognizer.Recognize(selected);
        var recognize = MenuAction(recognized is null
            ? "Recognize shape · no confident match"
            : $"Convert to {RecognizedShapeName(recognized.Kind)}…",
            () => { if (recognized is not null) ConfirmAndConvertSelectedInk(recognized); });
        recognize.IsEnabled = recognized is not null;
        menu.Items.Add(recognize);
        menu.Items.Add(new Separator());

        var colour = new MenuItem { Header = "Change ink colour" };
        string[] colors =
        [
            "#111827", "#475569", "#DC2626", "#F97316", "#FACC15", "#16A34A",
            "#0D9488", "#06B6D4", "#2563EB", "#4F46E5", "#7C3AED", "#DB2777"
        ];
        foreach (string hex in colors)
        {
            var swatch = new MenuItem
            {
                Header = hex,
                Icon = new Ellipse
                {
                    Width = 18, Height = 18, Fill = BrushOf(hex),
                    Stroke = BrushOf(hex == "#FFFFFF" ? "#CBD5E1" : hex), StrokeThickness = 1
                }
            };
            swatch.Click += (_, _) => UpdateSelectedInk(attributes =>
                attributes.Color = (Color)ColorConverter.ConvertFromString(hex), "Ink colour updated");
            colour.Items.Add(swatch);
        }
        menu.Items.Add(colour);

        var removeHighlight = MenuAction("Remove highlight", RemoveSelectedHighlights);
        removeHighlight.IsEnabled = selected.Any(stroke => stroke.DrawingAttributes.IsHighlighter);
        menu.Items.Add(removeHighlight);
        menu.Items.Add(MenuAction("Duplicate", DuplicateSelectedInk));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuAction("Delete", DeleteSelectedFigure));
        menu.Closed += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (_tool != ToolMode.InkSelect) return;
            Board.EditingMode = InkCanvasEditingMode.Select;
            Board.Focus();
        });
        menu.IsOpen = true;
        return true;
    }

    private static string RecognizedShapeName(RecognizedInkShapeKind kind) => kind switch
    {
        RecognizedInkShapeKind.Line => "line segment",
        RecognizedInkShapeKind.Circle => "circle",
        RecognizedInkShapeKind.Triangle => "triangle",
        RecognizedInkShapeKind.Rectangle => "rectangle",
        _ => "shape"
    };

    private void ConfirmAndConvertSelectedInk(RecognizedInkShape recognized)
    {
        if (_document is null) return;
        StrokeCollection selected = Board.GetSelectedStrokes();
        if (selected.Count == 0) return;
        string shape = RecognizedShapeName(recognized.Kind);
        var keep = new Button { Content = "Keep ink", Width = 92, Height = 38, IsCancel = true };
        var convert = new Button
        {
            Content = $"Create {shape}", MinWidth = 132, Height = 38, IsDefault = true,
            Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(14, 0, 14, 0),
            Background = BrushOf("#4F46E5"), Foreground = Brushes.White
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(keep); buttons.Children.Add(convert);
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock { Text = "Recognize handwritten shape", FontSize = 21, FontWeight = FontWeights.SemiBold });
        root.Children.Add(new TextBlock
        {
            Text = $"MathNote found a {shape} with {recognized.Confidence:P0} confidence.",
            FontSize = 15, Margin = new Thickness(0, 8, 0, 5), Foreground = UiBrush("TextPrimaryBrush")
        });
        root.Children.Add(new TextBlock
        {
            Text = "The selected pen stroke will be replaced by editable geometry. Its vertices can be moved and used by the geometry tools.",
            TextWrapping = TextWrapping.Wrap, Foreground = UiBrush("TextSecondaryBrush"), Margin = new Thickness(0, 0, 0, 18)
        });
        root.Children.Add(InfoCard("Nothing changes until you confirm. Undo restores the original ink."));
        root.Children.Add(new Border { Child = buttons, Margin = new Thickness(0, 22, 0, 0) });
        var dialog = new Window
        {
            Owner = this, Title = "Recognize shape", Width = 500, Height = 330,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            Background = UiBrush("AppBackgroundBrush"), Content = root
        };
        convert.Click += (_, _) => dialog.DialogResult = true;
        if (dialog.ShowDialog() != true) return;

        var construction = new GeometryConstructionService(_document);
        try
        {
            InkStrokeDelta inkDelta = InkStrokeDelta.Create(null, selected);
            switch (recognized.Kind)
            {
                case RecognizedInkShapeKind.Line:
                {
                    List<Guid> points = recognized.Vertices.Take(2)
                        .Select(point => construction.AddFreePoint(point.X, point.Y).Id).ToList();
                    construction.AddFigure(GeometryKind.Segment, points);
                    break;
                }
                case RecognizedInkShapeKind.Circle:
                {
                    GeometryPoint center = construction.AddFreePoint(recognized.Center.X, recognized.Center.Y);
                    GeometryPoint radius = construction.AddFreePoint(
                        recognized.Center.X + recognized.Radius, recognized.Center.Y);
                    construction.AddFigure(GeometryKind.Circle, [center.Id, radius.Id]);
                    break;
                }
                case RecognizedInkShapeKind.Triangle:
                {
                    List<Guid> points = recognized.Vertices.Select(point =>
                        construction.AddFreePoint(point.X, point.Y).Id).ToList();
                    construction.AddTriangle(points);
                    break;
                }
                case RecognizedInkShapeKind.Rectangle:
                {
                    List<Guid> points = recognized.Vertices.Select(point =>
                        construction.AddFreePoint(point.X, point.Y).Id).ToList();
                    construction.AddPolygon(points, "Rectangle");
                    break;
                }
            }
            Board.Strokes.StrokesChanged -= OnStrokesChanged;
            try { Board.Select(new StrokeCollection()); Board.Strokes.Remove(selected); }
            finally { Board.Strokes.StrokesChanged += OnStrokesChanged; }
            ClearGeometrySelection(); RenderNotebook(); RecordChange(inkDelta);
            _viewModel.StatusText = $"Ink converted to editable {shape}";
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Recognize shape", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void UpdateSelectedInk(Action<System.Windows.Ink.DrawingAttributes> update, string status)
    {
        var selected = Board.GetSelectedStrokes();
        if (selected.Count == 0) return;
        var before = selected.Select(stroke => stroke.Clone()).ToList();
        foreach (var stroke in selected)
        {
            var attributes = stroke.DrawingAttributes.Clone();
            update(attributes);
            stroke.DrawingAttributes = attributes;
        }
        Board.Select(selected);
        Board.InvalidateVisual();
        RefreshPdfContrastInk();
        RecordChange(InkStrokeDelta.Replacement(before, selected));
        _viewModel.StatusText = status;
    }

    private void RemoveSelectedHighlights()
    {
        var selected = Board.GetSelectedStrokes();
        var highlights = new System.Windows.Ink.StrokeCollection(
            selected.Where(stroke => stroke.DrawingAttributes.IsHighlighter));
        if (highlights.Count == 0) return;
        var remaining = new System.Windows.Ink.StrokeCollection(
            selected.Where(stroke => !stroke.DrawingAttributes.IsHighlighter));
        Board.Strokes.Remove(highlights);
        Board.Select(remaining);
        _viewModel.StatusText = highlights.Count == 1
            ? "Highlight removed" : $"{highlights.Count} highlights removed";
    }

    private static MenuItem MenuAction(string header, Action action)
    {
        var menuItem = new MenuItem { Header = header };
        menuItem.Click += (_, _) => action();
        return menuItem;
    }

    private static MenuItem MenuToggle(string header, bool isChecked, Action action)
    {
        var menuItem = MenuAction(header, action);
        menuItem.IsCheckable = true;
        menuItem.IsChecked = isChecked;
        return menuItem;
    }

    private static MenuItem MenuHeader(string header) => new()
    {
        Header = header,
        FontWeight = FontWeights.SemiBold,
        Focusable = false,
        IsHitTestVisible = false,
        Cursor = Cursors.Arrow
    };

    private static string FriendlyGeometryKind(GeometryItem item) => item.Kind switch
    {
        GeometryKind.Segment => "Segment",
        GeometryKind.Line => "Line",
        GeometryKind.Ray => "Ray",
        GeometryKind.Vector => "Vector",
        GeometryKind.Circle => "Circle",
        GeometryKind.Ellipse => "Ellipse",
        GeometryKind.Parabola => "Parabola",
        GeometryKind.Hyperbola => "Hyperbola",
        GeometryKind.Triangle => "Triangle",
        GeometryKind.Polygon => "Polygon",
        GeometryKind.Rectangle => "Rectangle",
        GeometryKind.Function => "Function",
        GeometryKind.Measurement => "Measurement",
        _ => "Geometry object"
    };

    private void ConstructionSteps_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        var entries = new List<string>();
        entries.AddRange(_document.Points.Where(point => !IsInternalHelper(point)).Select((point, index) =>
            $"{index + 1}. {GeometryNameService.ToDisplayName(point.Label)} — {point.Kind}"));
        int offset = entries.Count;
        entries.AddRange(_document.Geometry.Select((item, index) =>
            $"{offset + index + 1}. {GeometryNameService.ToDisplayName(item.Name)} — {item.Kind}"));
        var list = new ListBox
        {
            ItemsSource = entries, Margin = new Thickness(14), FontSize = 13,
            BorderThickness = new Thickness(0)
        };
        new Window
        {
            Owner = this, Title = "Construction steps", Content = list,
            Width = 430, Height = 560, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false
        }.ShowDialog();
    }

    private void ShowSelectionContextMenu(Point? hitLocation = null)
    {
        if (_document is null) return;
        var point = _selectedPointId is Guid pointId
            ? _document.Points.FirstOrDefault(p => p.Id == pointId) : null;
        var item = _selectedItemId is Guid itemId
            ? _document.Geometry.FirstOrDefault(g => g.Id == itemId) : null;
        if (point is null && item is null) return;

        int count = SelectionCount;
        var points = SelectedPointIds()
            .Select(id => _document.Points.FirstOrDefault(candidate => candidate.Id == id))
            .Where(candidate => candidate is not null).Cast<GeometryPoint>().ToList();
        var items = SelectedItemIds()
            .Select(id => _document.Geometry.FirstOrDefault(candidate => candidate.Id == id))
            .Where(candidate => candidate is not null).Cast<GeometryItem>().ToList();
        string name = count > 1 ? $"{count} selected objects" :
            GeometryNameService.ToDisplayName(point?.Label ?? item!.Name);
        string objectType = point is not null ? "Point" : item is not null ? FriendlyGeometryKind(item) : "Object";
        string targetDescription = count > 1 ? name : $"{objectType.ToLowerInvariant()} {name}";
        bool showLabel = points.All(candidate => candidate.ShowLabel) && items.All(candidate => candidate.ShowLabel);
        bool visible = points.All(candidate => candidate.IsVisible) && items.All(candidate => candidate.IsVisible);
        bool locked = points.Any(candidate => candidate.IsLocked) || items.Any(candidate => candidate.IsLocked);
        bool showTrace = points.Count + items.Count > 0 &&
                         points.All(candidate => candidate.ShowTrace) && items.All(candidate => candidate.ShowTrace);
        var menu = new ContextMenu
        {
            Placement = PlacementMode.MousePoint,
            PlacementTarget = Board
        };
        menu.Items.Add(MenuHeader(count > 1 ? name : $"{objectType} {name}"));
        if (count == 1 && item is not null && hitLocation is Point location)
        {
            var alternatives = HitAlternativeItems(location)
                .Where(candidate => candidate.Id != item.Id).ToList();
            if (alternatives.Count > 0)
            {
                var selectAnother = new MenuItem { Header = "Select another", Icon = "↪" };
                foreach (var alternative in alternatives)
                {
                    GeometryItem target = alternative;
                    selectAnother.Items.Add(MenuAction($"{target.Kind}: {GeometryNameService.ToDisplayName(target.Name)}", () =>
                    {
                        SelectOnlyItem(target.Id);
                        RenderNotebook();
                    }));
                }
                menu.Items.Add(selectAnother);
                menu.Items.Add(new Separator());
            }
        }
        menu.Items.Add(MenuToggle("Show Label", showLabel, ToggleSelectedLabel));
        if (count == 1)
        {
            var labelPosition = new MenuItem { Header = "Aᴬ  Label position" };
            labelPosition.Items.Add(MenuAction("Above right", () => SetSelectedLabelOffset(9, -20)));
            labelPosition.Items.Add(MenuAction("Below right", () => SetSelectedLabelOffset(9, 9)));
            labelPosition.Items.Add(MenuAction("Above left", () => SetSelectedLabelOffset(-32, -20)));
            labelPosition.Items.Add(MenuAction("Below left", () => SetSelectedLabelOffset(-32, 9)));
            menu.Items.Add(labelPosition);
        }
        menu.Items.Add(MenuToggle("Show Object", visible, ToggleSelectedVisibility));
        menu.Items.Add(MenuToggle("Show Trace", showTrace, ToggleSelectedTrace));
        menu.Items.Add(MenuToggle("Lock Object", locked, ToggleSelectedLock));
        if (count == 1 && point is not null && point.Kind is GeometryPointKind.PointOnCircle or
            GeometryPointKind.PointOnLine or GeometryPointKind.RotateAroundPoint)
            menu.Items.Add(MenuAction(point.IsAnimating ? "Ⅱ  Stop animation" : "▶  Animate point", ToggleSelectedAnimation));
        var rename = MenuAction($"Rename {targetDescription}…", RenameSelected);
        rename.IsEnabled = count == 1;
        menu.Items.Add(rename);
        menu.Items.Add(MenuAction($"Duplicate {targetDescription}", DuplicateSelected));
        if (count > 1) menu.Items.Add(MenuAction("⌘  Group", GroupSelected));
        bool belongsToGroup = _document.Groups.Any(group =>
            group.PointIds.Any(id => SelectedPointIds().Contains(id)) ||
            group.ItemIds.Any(id => SelectedItemIds().Contains(id)));
        if (belongsToGroup) menu.Items.Add(MenuAction("⌘  Ungroup", UngroupSelected));
        if (items.Count > 0)
        {
            menu.Items.Add(MenuAction("↑  Bring to front", () => MoveSelectedLayer(toFront: true)));
            menu.Items.Add(MenuAction("↓  Send to back", () => MoveSelectedLayer(toFront: false)));
        }
        menu.Items.Add(new Separator());
        var delete = MenuAction($"Delete {targetDescription}", DeleteSelectedFigure);
        delete.IsEnabled = !locked;
        menu.Items.Add(delete);
        menu.Items.Add(new Separator());
        var settings = MenuAction($"Properties for {targetDescription}", ShowPropertiesPanel);
        settings.IsEnabled = count == 1;
        menu.Items.Add(settings);
        menu.IsOpen = true;
    }

    private void ToggleSelectedAnimation()
    {
        if (_document is null || _selectedPointId is not Guid id) return;
        var point = _document.Points.FirstOrDefault(value => value.Id == id);
        if (point is null) return;
        point.IsAnimating = !point.IsAnimating;
        if (point.Kind == GeometryPointKind.PointOnLine && System.Math.Abs(point.Parameter2) < 0.1)
            point.Parameter2 = 1;
        RecordChange(); RenderNotebook();
    }

    private void AdvanceGeometryAnimation()
    {
        if (_document is null) return;
        bool changed = false;
        foreach (var point in _document.Points.Where(value => value.IsAnimating && !value.IsLocked))
        {
            if (point.Kind is GeometryPointKind.PointOnCircle or GeometryPointKind.RotateAroundPoint)
            {
                point.Parameter1 += 0.025; changed = true;
            }
            else if (point.Kind == GeometryPointKind.PointOnLine)
            {
                double direction = System.Math.Abs(point.Parameter2) < 0.1 ? 1 : System.Math.Sign(point.Parameter2);
                point.Parameter1 += 0.006 * direction;
                if (point.Parameter1 is >= 1 or <= 0)
                {
                    point.Parameter1 = System.Math.Clamp(point.Parameter1, 0, 1);
                    point.Parameter2 = -direction;
                }
                changed = true;
            }
        }
        if (!changed) return;
        CaptureTraceSamples();
        _dirty = true;
        RenderNotebook();
    }

    private void SetSelectedLabelOffset(double x, double y)
    {
        if (_document is null) return;
        if (_selectedPointId is Guid pointId)
        {
            var point = _document.Points.FirstOrDefault(value => value.Id == pointId);
            if (point is null) return;
            point.LabelOffsetX = x; point.LabelOffsetY = y;
        }
        else if (_selectedItemId is Guid itemId)
        {
            var item = _document.Geometry.FirstOrDefault(value => value.Id == itemId);
            if (item is null) return;
            item.LabelOffsetX = x; item.LabelOffsetY = y;
        }
        else return;
        RecordChange(); RenderNotebook();
    }

    private void GroupSelected()
    {
        if (_document is null || SelectionCount < 2) return;
        var pointIds = SelectedPointIds().Distinct().ToList();
        var itemIds = SelectedItemIds().Distinct().ToList();
        _document.Groups.RemoveAll(group => group.PointIds.Any(pointIds.Contains) || group.ItemIds.Any(itemIds.Contains));
        _document.Groups.Add(new MathNote.Domain.GeometryGroup
        {
            Name = $"Group {_document.Groups.Count + 1}", PointIds = pointIds, ItemIds = itemIds
        });
        RecordChange(); RenderNotebook();
        _viewModel.StatusText = $"Grouped {pointIds.Count + itemIds.Count} objects";
    }

    private void UngroupSelected()
    {
        if (_document is null) return;
        var pointIds = SelectedPointIds().ToHashSet();
        var itemIds = SelectedItemIds().ToHashSet();
        int removed = _document.Groups.RemoveAll(group =>
            group.PointIds.Any(pointIds.Contains) || group.ItemIds.Any(itemIds.Contains));
        if (removed == 0) return;
        RecordChange(); RenderNotebook();
        _viewModel.StatusText = removed == 1 ? "Group removed" : $"Removed {removed} groups";
    }

    private void ToggleSelectedLabel()
    {
        if (_document is null) return;
        var pointIds = SelectedPointIds().ToHashSet();
        var itemIds = SelectedItemIds().ToHashSet();
        var points = _document.Points.Where(point => pointIds.Contains(point.Id)).ToList();
        var items = _document.Geometry.Where(item => itemIds.Contains(item.Id)).ToList();
        if (points.Count == 0 && items.Count == 0) return;
        bool show = !(points.All(point => point.ShowLabel) && items.All(item => item.ShowLabel));
        points.ForEach(point => point.ShowLabel = show);
        items.ForEach(item => item.ShowLabel = show);
        RecordChange();
        RenderNotebook();
        RefreshPropertiesPanelIfOpen();
    }

    private void ToggleSelectedVisibility()
    {
        if (_document is null) return;
        var pointIds = SelectedPointIds().ToHashSet();
        var itemIds = SelectedItemIds().ToHashSet();
        var points = _document.Points.Where(point => pointIds.Contains(point.Id)).ToList();
        var items = _document.Geometry.Where(item => itemIds.Contains(item.Id)).ToList();
        if (points.Count == 0 && items.Count == 0) return;
        bool show = !(points.All(point => point.IsVisible) && items.All(item => item.IsVisible));
        points.ForEach(point => point.IsVisible = show);
        items.ForEach(item => item.IsVisible = show);
        RecordChange();
        RenderNotebook();
        RefreshPropertiesPanelIfOpen();
    }

    private void ToggleSelectedTrace()
    {
        if (_document is null) return;
        var pointIds = SelectedPointIds().ToHashSet();
        var itemIds = SelectedItemIds().ToHashSet();
        var points = _document.Points.Where(point => pointIds.Contains(point.Id)).ToList();
        var items = _document.Geometry.Where(item => itemIds.Contains(item.Id)).ToList();
        if (points.Count == 0 && items.Count == 0) return;
        bool show = !(points.All(point => point.ShowTrace) && items.All(item => item.ShowTrace));
        foreach (GeometryPoint point in points)
        {
            point.ShowTrace = show;
            if (!show) point.Trace.Clear();
        }
        foreach (GeometryItem item in items)
        {
            item.ShowTrace = show;
            if (!show) item.Trace.Clear();
        }
        RecordChange();
        RenderNotebook();
        RefreshPropertiesPanelIfOpen();
    }

    private void ToggleSelectedLock()
    {
        if (_document is null) return;
        var pointIds = SelectedPointIds().ToHashSet();
        var itemIds = SelectedItemIds().ToHashSet();
        var points = _document.Points.Where(point => pointIds.Contains(point.Id)).ToList();
        var items = _document.Geometry.Where(item => itemIds.Contains(item.Id)).ToList();
        if (points.Count == 0 && items.Count == 0) return;
        bool lockObjects = !(points.All(point => point.IsLocked) && items.All(item => item.IsLocked));
        points.ForEach(point => point.IsLocked = lockObjects);
        items.ForEach(item => item.IsLocked = lockObjects);
        RecordChange();
        RenderNotebook();
        RefreshPropertiesPanelIfOpen();
    }

    private void DuplicateSelected()
    {
        if (_document is null) return;
        if (Board.GetSelectedStrokes().Count > 0)
        {
            DuplicateSelectedInk();
            return;
        }
        var pointIds = SelectedPointIds().ToList();
        var itemIds = SelectedItemIds().ToList();
        if (pointIds.Count == 0 && itemIds.Count == 0) return;
        var construction = new GeometryConstructionService(_document);
        var duplicatedPoints = new List<Guid>();
        var duplicatedItems = new List<Guid>();
        foreach (Guid pointId in pointIds)
        {
            var duplicate = construction.DuplicatePoint(pointId);
            duplicatedPoints.Add(duplicate.Id);
        }
        foreach (Guid itemId in itemIds)
        {
            var duplicate = construction.DuplicateFigure(itemId);
            duplicatedItems.Add(duplicate.Id);
        }
        ClearGeometrySelection();
        foreach (Guid id in duplicatedPoints) _selectedPointIds.Add(id);
        foreach (Guid id in duplicatedItems) _selectedItemIds.Add(id);
        Guid lastPoint = duplicatedPoints.LastOrDefault();
        Guid lastItem = duplicatedItems.LastOrDefault();
        _selectedPointId = lastItem == Guid.Empty && lastPoint != Guid.Empty ? lastPoint : null;
        _selectedItemId = lastItem == Guid.Empty ? null : lastItem;
        RecordChange();
        RenderNotebook();
        int count = duplicatedPoints.Count + duplicatedItems.Count;
        _viewModel.StatusText = count == 1 ? "Object duplicated" : $"{count} objects duplicated";
    }

    private void DuplicateSelectedInk()
    {
        StrokeCollection selected = Board.GetSelectedStrokes();
        if (selected.Count == 0) return;
        var copies = new StrokeCollection();
        var offset = new Matrix(1, 0, 0, 1, 20, 20);
        foreach (Stroke stroke in selected)
        {
            Stroke copy = stroke.Clone();
            InkStrokeDelta.AssignNewStableId(copy);
            copy.Transform(offset, true);
            copies.Add(copy);
        }
        Board.Strokes.StrokesChanged -= OnStrokesChanged;
        try { Board.Strokes.Add(copies); Board.Select(copies); }
        finally { Board.Strokes.StrokesChanged += OnStrokesChanged; }
        UpdateInkSelectionHandles();
        RecordChange(InkStrokeDelta.Create(copies, null));
        _viewModel.StatusText = copies.Count == 1 ? "Ink stroke duplicated" : $"{copies.Count} ink strokes duplicated";
    }

    private void MoveSelectedLayer(bool toFront)
    {
        if (_document is null) return;
        var ids = SelectedItemIds().ToHashSet();
        var items = _document.Geometry.Where(item => ids.Contains(item.Id)).ToList();
        if (items.Count == 0) return;
        _document.Geometry.RemoveAll(item => ids.Contains(item.Id));
        if (toFront) _document.Geometry.AddRange(items);
        else _document.Geometry.InsertRange(0, items);
        RecordChange();
        RenderNotebook();
    }

    private void RenameSelected()
    {
        if (_document is null) return;
        string current = _selectedPointId is Guid pointId
            ? _document.Points.FirstOrDefault(p => p.Id == pointId)?.Label ?? ""
            : _selectedItemId is Guid itemId
                ? _document.Geometry.FirstOrDefault(g => g.Id == itemId)?.Name ?? "" : "";
        string? name = PromptForName(current);
        if (name is null) return;

        if (_selectedPointId is Guid selectedPointId)
        {
            var point = _document.Points.FirstOrDefault(p => p.Id == selectedPointId);
            if (point is null) return;
            ClaimPointName(point, name);
        }
        else if (_selectedItemId is Guid selectedItemId)
        {
            var item = _document.Geometry.FirstOrDefault(g => g.Id == selectedItemId);
            if (item is null) return;
            ClaimItemName(item, name);
        }
        else return;
        RecordChange();
        RenderNotebook();
        RefreshPropertiesPanelIfOpen();
    }

    private void ClaimPointName(GeometryPoint target, string requestedName)
    {
        if (_document is null) return;
        string name = GeometryNameService.Normalize(requestedName);
        GeometryPoint? collision = _document.Points.FirstOrDefault(point =>
            point.Id != target.Id && string.Equals(point.Label, name, StringComparison.OrdinalIgnoreCase));
        if (collision is not null)
        {
            IEnumerable<string> occupied = _document.Points
                .Where(point => point.Id != target.Id && point.Id != collision.Id)
                .Select(point => point.Label)
                .Concat(_document.Geometry.Select(item => item.Name))
                .Append(name);
            collision.Label = GeometryNameService.NextAvailableIndexedName(collision.Label, occupied);
        }
        else
        {
            GeometryItem? itemCollision = _document.Geometry.FirstOrDefault(item =>
                string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));
            if (itemCollision is not null)
            {
                IEnumerable<string> occupied = _document.Points
                    .Where(point => point.Id != target.Id)
                    .Select(point => point.Label)
                    .Concat(_document.Geometry
                        .Where(item => item.Id != itemCollision.Id)
                        .Select(item => item.Name))
                    .Append(name);
                itemCollision.Name = GeometryNameService.NextAvailableIndexedName(itemCollision.Name, occupied);
            }
        }
        target.Label = name;
    }

    private void ClaimItemName(GeometryItem target, string requestedName)
    {
        if (_document is null) return;
        string name = GeometryNameService.Normalize(requestedName);
        GeometryItem? collision = _document.Geometry.FirstOrDefault(item =>
            item.Id != target.Id && string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));
        if (collision is not null)
        {
            IEnumerable<string> occupied = _document.Geometry
                .Where(item => item.Id != target.Id && item.Id != collision.Id)
                .Select(item => item.Name)
                .Concat(_document.Points.Select(point => point.Label))
                .Append(name);
            collision.Name = GeometryNameService.NextAvailableIndexedName(collision.Name, occupied);
        }
        else
        {
            GeometryPoint? pointCollision = _document.Points.FirstOrDefault(point =>
                string.Equals(point.Label, name, StringComparison.OrdinalIgnoreCase));
            if (pointCollision is not null)
            {
                IEnumerable<string> occupied = _document.Geometry
                    .Where(item => item.Id != target.Id)
                    .Select(item => item.Name)
                    .Concat(_document.Points
                        .Where(point => point.Id != pointCollision.Id)
                        .Select(point => point.Label))
                    .Append(name);
                pointCollision.Label = GeometryNameService.NextAvailableIndexedName(pointCollision.Label, occupied);
            }
        }
        target.Name = name;
    }

    private string? PromptForName(string current)
    {
        var input = new TextBox
        {
            Text = current, Height = 40, FontSize = 15,
            Margin = new Thickness(0, 8, 0, 0)
        };
        var preview = new TextBlock
        {
            Text = $"Displayed as  {GeometryNameService.ToDisplayName(current)}",
            Foreground = BrushOf("#64748B"), FontSize = 12,
            Margin = new Thickness(2, 7, 0, 0)
        };
        var error = new TextBlock
        {
            Foreground = UiBrush("DangerBrush"), FontSize = 12,
            Margin = new Thickness(2, 5, 0, 0)
        };
        var ok = new Button
        {
            Content = "Rename", IsDefault = true,
            Style = (Style)FindResource("DialogPrimaryButtonStyle")
        };
        var cancel = new Button
        {
            Content = "Cancel", IsCancel = true,
            Style = (Style)FindResource("DialogSecondaryButtonStyle")
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel); buttons.Children.Add(ok);
        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock
        {
            Text = "Rename object", FontSize = 21, FontWeight = FontWeights.SemiBold,
            Foreground = UiBrush("TextPrimaryBrush")
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Use an underscore for a subscript, for example A_1. If the name is already used, the previous object moves to the next free index.",
            Foreground = UiBrush("TextSecondaryBrush"), TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 12)
        });
        panel.Children.Add(new TextBlock { Text = "Name", FontWeight = FontWeights.SemiBold });
        panel.Children.Add(input); panel.Children.Add(preview); panel.Children.Add(error);
        panel.Children.Add(new Border { Height = 1, Background = UiBrush("SurfaceBorderBrush"), Margin = new Thickness(0, 16, 0, 14) });
        panel.Children.Add(buttons);
        var dialog = new Window
        {
            Owner = this, Title = "Rename object",
            Width = 470, Height = 300, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false, WindowStyle = WindowStyle.None,
            AllowsTransparency = true, Background = Brushes.Transparent,
            Content = new Border
            {
                Background = UiBrush("SurfaceElevatedBrush"), BorderBrush = UiBrush("SurfaceBorderBrush"),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16),
                Child = panel, Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(15, 23, 42), BlurRadius = 26,
                    ShadowDepth = 7, Opacity = 0.2
                }
            }
        };
        input.TextChanged += (_, _) =>
        {
            preview.Text = $"Displayed as  {GeometryNameService.ToDisplayName(input.Text)}";
            error.Text = "";
        };
        ok.Click += (_, _) =>
        {
            string candidate = GeometryNameService.Normalize(input.Text);
            if (candidate.Length is 0 or > 32)
            {
                error.Text = "Enter a name from 1 to 32 characters.";
                return;
            }
            dialog.DialogResult = true;
        };
        dialog.Loaded += (_, _) => { input.Focus(); input.SelectAll(); };
        bool accepted = dialog.ShowDialog() == true;
        string value = GeometryNameService.Normalize(input.Text);
        return accepted && value.Length is > 0 and <= 32 ? value : null;
    }

    private double? PromptForNumber(string title, double initial, double minimum, double maximum)
    {
        var input = new TextBox
        {
            Text = initial.ToString("0.##", CultureInfo.CurrentCulture),
            Height = 40, FontSize = 15, Margin = new Thickness(0, 8, 0, 0)
        };
        var error = new TextBlock { Foreground = UiBrush("DangerBrush"), FontSize = 12, Margin = new Thickness(2, 6, 0, 0) };
        var ok = new Button { Content = "Create", IsDefault = true, Style = (Style)FindResource("DialogPrimaryButtonStyle") };
        var cancel = new Button { Content = "Cancel", IsCancel = true, Style = (Style)FindResource("DialogSecondaryButtonStyle") };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel); buttons.Children.Add(ok);
        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock
        {
            Text = title, FontSize = 21, FontWeight = FontWeights.SemiBold,
            Foreground = UiBrush("TextPrimaryBrush")
        });
        panel.Children.Add(new TextBlock
        {
            Text = $"Enter a value from {minimum:0.##} to {maximum:0.##}.",
            Foreground = UiBrush("TextSecondaryBrush"), Margin = new Thickness(0, 4, 0, 12)
        });
        panel.Children.Add(new TextBlock { Text = "Value", FontWeight = FontWeights.SemiBold });
        panel.Children.Add(input); panel.Children.Add(error);
        panel.Children.Add(new Border { Height = 1, Background = UiBrush("SurfaceBorderBrush"), Margin = new Thickness(0, 16, 0, 14) });
        panel.Children.Add(buttons);
        var dialog = new Window
        {
            Owner = this, Title = title,
            Width = 440, Height = 270, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            Content = new Border
            {
                Background = UiBrush("SurfaceElevatedBrush"), BorderBrush = UiBrush("SurfaceBorderBrush"),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16),
                Child = panel, Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(15, 23, 42), BlurRadius = 26,
                    ShadowDepth = 7, Opacity = 0.2
                }
            }
        };
        double result = 0;
        ok.Click += (_, _) =>
        {
            if ((!double.TryParse(input.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out result) &&
                 !double.TryParse(input.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out result)) ||
                !double.IsFinite(result) || result < minimum || result > maximum)
            {
                error.Text = "Enter a valid value in the allowed range.";
                return;
            }
            dialog.DialogResult = true;
        };
        input.TextChanged += (_, _) => error.Text = "";
        dialog.Loaded += (_, _) => { input.Focus(); input.SelectAll(); };
        return dialog.ShowDialog() == true ? result : null;
    }

    private int? PromptForInteger(string title, int initial, int minimum, int maximum)
    {
        double? value = PromptForNumber(title, initial, minimum, maximum);
        if (value is null) return null;
        int rounded = (int)System.Math.Round(value.Value);
        if (System.Math.Abs(value.Value - rounded) > 0.000001)
        {
            MessageBox.Show(this, "Please enter a whole number.", title);
            return null;
        }
        return rounded;
    }

    private void SetSelectedColor(string color)
    {
        if (_document is null) return;
        if (_selectedPointId is Guid pointId)
        {
            var point = _document.Points.FirstOrDefault(p => p.Id == pointId);
            if (point is null) return;
            point.Color = color;
        }
        else if (_selectedItemId is Guid itemId)
        {
            var item = _document.Geometry.FirstOrDefault(g => g.Id == itemId);
            if (item is null) return;
            item.Color = color;
            item.FillColor = color;
        }
        else return;
        RecordChange();
        RenderNotebook();
    }

    private void SetSelectedOpacity(double opacity)
    {
        if (_document is null) return;
        if (_selectedPointId is Guid pointId)
        {
            var point = _document.Points.FirstOrDefault(p => p.Id == pointId);
            if (point is null) return;
            point.Opacity = opacity;
        }
        else if (_selectedItemId is Guid itemId)
        {
            var item = _document.Geometry.FirstOrDefault(g => g.Id == itemId);
            if (item is null) return;
            item.Opacity = opacity;
        }
        else return;
        RecordChange();
        RenderNotebook();
    }

    private void SetSelectedSize(double size)
    {
        if (_document is null) return;
        if (_selectedPointId is Guid pointId)
        {
            var point = _document.Points.FirstOrDefault(p => p.Id == pointId);
            if (point is null) return;
            point.Size = size;
        }
        else if (_selectedItemId is Guid itemId)
        {
            var item = _document.Geometry.FirstOrDefault(g => g.Id == itemId);
            if (item is null) return;
            item.Thickness = size;
        }
        else return;
        RecordChange();
        RenderNotebook();
    }

    private void ShowPropertiesPanel()
    {
        if (_document is null || SelectionCount != 1) return;
        PropertiesPanel.Visibility = Visibility.Visible;
        ShowBasicProperties();
        RefreshPropertiesPanel();
    }

    private void RefreshPropertiesPanelIfOpen()
    {
        if (PropertiesPanel.Visibility == Visibility.Visible) RefreshPropertiesPanel();
    }

    private void RefreshPropertiesPanel()
    {
        if (_document is null) return;
        var point = _selectedPointId is Guid pointId
            ? _document.Points.FirstOrDefault(p => p.Id == pointId) : null;
        var item = _selectedItemId is Guid itemId
            ? _document.Geometry.FirstOrDefault(g => g.Id == itemId) : null;
        if (point is null && item is null)
        {
            PropertiesPanel.Visibility = Visibility.Collapsed;
            return;
        }

        _updatingProperties = true;
        try
        {
            PropertyTitle.Text = point is not null
                ? $"Point {GeometryNameService.ToDisplayName(point.Label)}"
                : item!.Kind.ToString();
            PropertyNameBox.Text = point?.Label ?? item!.Name;
            PropertyShowLabel.IsChecked = point?.ShowLabel ?? item!.ShowLabel;
            PropertyShowObject.IsChecked = point?.IsVisible ?? item!.IsVisible;
            PropertyLockObject.IsChecked = point?.IsLocked ?? item!.IsLocked;
            if (point is not null)
            {
                PropertyDefinition.Text = point.Kind == GeometryPointKind.Free
                    ? $"Point({point.X:0.##}, {point.Y:0.##})"
                    : $"{point.Kind}({ParentLabels(point.Parents)})";
                PropertySizeLabel.Text = "Point size";
                PropertySizeSlider.Minimum = 6;
                PropertySizeSlider.Maximum = 18;
                PropertySizeSlider.Value = point.Size;
                PropertyOpacitySlider.Value = point.Opacity * 100;
            }
            else
            {
                PropertyDefinition.Text = $"{item!.Kind}({ParentLabels(item.PointIds)})";
                PropertySizeLabel.Text = "Line thickness";
                PropertySizeSlider.Minimum = 1;
                PropertySizeSlider.Maximum = 8;
                PropertySizeSlider.Value = item.Thickness;
                PropertyOpacitySlider.Value = item.Opacity * 100;
            }
            PropertyOpacityText.Text = $"{PropertyOpacitySlider.Value:0}%";
        }
        finally { _updatingProperties = false; }
    }

    private string ParentLabels(IEnumerable<Guid> ids)
    {
        if (_document is null) return "";
        return string.Join(", ", ids.Select(id =>
            GeometryNameService.ToDisplayName(
                _document.Points.FirstOrDefault(p => p.Id == id)?.Label ?? "?")));
    }

    private void CloseProperties_Click(object sender, RoutedEventArgs e) =>
        PropertiesPanel.Visibility = Visibility.Collapsed;

    private void BasicTab_Click(object sender, RoutedEventArgs e) => ShowBasicProperties();

    private void StyleTab_Click(object sender, RoutedEventArgs e)
    {
        BasicPropertiesPanel.Visibility = Visibility.Collapsed;
        StylePropertiesPanel.Visibility = Visibility.Visible;
        BasicTabButton.SetResourceReference(Control.BackgroundProperty, "SurfaceElevatedBrush");
        StyleTabButton.SetResourceReference(Control.BackgroundProperty, "AccentSoftBrush");
    }

    private void ShowBasicProperties()
    {
        BasicPropertiesPanel.Visibility = Visibility.Visible;
        StylePropertiesPanel.Visibility = Visibility.Collapsed;
        BasicTabButton.SetResourceReference(Control.BackgroundProperty, "AccentSoftBrush");
        StyleTabButton.SetResourceReference(Control.BackgroundProperty, "SurfaceElevatedBrush");
    }

    private void PropertyNameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        ApplyPropertyName();
        Board.Focus();
        e.Handled = true;
    }

    private void PropertyNameBox_LostFocus(object sender, RoutedEventArgs e) => ApplyPropertyName();

    private void ApplyPropertyName()
    {
        if (_updatingProperties || _document is null) return;
        string name = GeometryNameService.Normalize(PropertyNameBox.Text);
        if (name.Length is 0 or > 32) { RefreshPropertiesPanel(); return; }

        if (_selectedPointId is Guid pointId)
        {
            var point = _document.Points.FirstOrDefault(p => p.Id == pointId);
            if (point is null || string.Equals(point.Label, GeometryNameService.Normalize(name), StringComparison.Ordinal)) return;
            ClaimPointName(point, name);
        }
        else if (_selectedItemId is Guid itemId)
        {
            var item = _document.Geometry.FirstOrDefault(g => g.Id == itemId);
            if (item is null || string.Equals(item.Name, GeometryNameService.Normalize(name), StringComparison.Ordinal)) return;
            ClaimItemName(item, name);
        }
        else return;
        RecordChange();
        RenderNotebook();
        RefreshPropertiesPanel();
    }

    private void PropertyShowLabel_Click(object sender, RoutedEventArgs e)
    {
        if (_updatingProperties || _document is null) return;
        bool value = PropertyShowLabel.IsChecked == true;
        if (_selectedPointId is Guid pointId)
        {
            var point = _document.Points.FirstOrDefault(p => p.Id == pointId);
            if (point is null) return;
            point.ShowLabel = value;
        }
        else if (_selectedItemId is Guid itemId)
        {
            var item = _document.Geometry.FirstOrDefault(g => g.Id == itemId);
            if (item is null) return;
            item.ShowLabel = value;
        }
        else return;
        RecordChange();
        RenderNotebook();
    }

    private void PropertyShowObject_Click(object sender, RoutedEventArgs e)
    {
        if (_updatingProperties || _document is null) return;
        bool value = PropertyShowObject.IsChecked == true;
        if (_selectedPointId is Guid pointId)
        {
            var point = _document.Points.FirstOrDefault(candidate => candidate.Id == pointId);
            if (point is null) return;
            point.IsVisible = value;
        }
        else if (_selectedItemId is Guid itemId)
        {
            var item = _document.Geometry.FirstOrDefault(candidate => candidate.Id == itemId);
            if (item is null) return;
            item.IsVisible = value;
        }
        else return;
        RecordChange();
        RenderNotebook();
    }

    private void PropertyLockObject_Click(object sender, RoutedEventArgs e)
    {
        if (_updatingProperties || _document is null) return;
        bool value = PropertyLockObject.IsChecked == true;
        if (_selectedPointId is Guid pointId)
        {
            var point = _document.Points.FirstOrDefault(candidate => candidate.Id == pointId);
            if (point is null) return;
            point.IsLocked = value;
        }
        else if (_selectedItemId is Guid itemId)
        {
            var item = _document.Geometry.FirstOrDefault(candidate => candidate.Id == itemId);
            if (item is null) return;
            item.IsLocked = value;
        }
        else return;
        RecordChange();
        RenderNotebook();
    }

    private void PropertyColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string color }) SetSelectedColor(color);
    }

    private void PropertySizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_updatingProperties && IsLoaded) SetSelectedSize(e.NewValue);
    }

    private void PropertyOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updatingProperties || !IsLoaded) return;
        PropertyOpacityText.Text = $"{e.NewValue:0}%";
        SetSelectedOpacity(e.NewValue / 100);
    }

    private void Plot_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        string expression = FunctionBox.Text.Trim();
        try { _ = ExpressionEvaluator.Compile(expression); }
        catch (FormatException ex)
        {
            MessageBox.Show(this, ex.Message, "Invalid function");
            return;
        }
        double top = BoardScroller.VerticalOffset / _scale.ScaleY + 100;
        int page = PageIndexForY(top);
        top = System.Math.Max(PageTop(page) + 60, top);
        if (top + 355 > PageTop(page) + PageHeightAt(page))
            top = PageTop(page) + 100;
        _document.Geometry.Add(new GeometryItem
        {
            Kind = GeometryKind.Function, X1 = 170, Y1 = top, X2 = 520, Y2 = 350,
            Expression = expression, Color = "#2563EB"
        });
        _selectedItemId = _document.Geometry[^1].Id;
        _selectedPointId = null;
        RecordChange();
        RenderNotebook();
        SetTool(ToolMode.Move);
        _selectedItemId = _document.Geometry[^1].Id;
        RenderNotebook();
    }

    private void UpdateGraph_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _selectedItemId is not Guid id) return;
        var graph = _document.Geometry.FirstOrDefault(g =>
            g.Id == id && g.Kind == GeometryKind.Function);
        if (graph is null) return;
        try { _ = ExpressionEvaluator.Compile(FunctionBox.Text.Trim()); }
        catch (FormatException ex)
        {
            MessageBox.Show(this, ex.Message, "Invalid function"); return;
        }
        graph.Expression = FunctionBox.Text.Trim();
        RecordChange();
        RenderNotebook();
    }
}
