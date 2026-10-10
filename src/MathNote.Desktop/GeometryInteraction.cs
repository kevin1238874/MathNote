using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using MathNote.Domain;
using ExpressionEvaluator = MathNote.Math.ExpressionEvaluator;

namespace MathNote.Desktop;

/// <summary>Editable, named, linked Euclidean objects and individual embedded function graph cards.</summary>
public partial class MainWindow
{
    private readonly List<Guid> _pendingPoints = new();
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
    private bool _dragChanged;

    private static SolidColorBrush BrushOf(string hex) =>
        new((Color)ColorConverter.ConvertFromString(hex));

    private static double PageTop(int page) => page * (PageHeight + PageGap);

    private void RenderNotebook()
    {
        Board.Children.Clear();
        if (_document is null) return;
        Board.Width = PageWidth;
        Board.Height = _document.PageCount * PageHeight + (_document.PageCount - 1) * PageGap;

        for (int page = 0; page < _document.PageCount; page++)
        {
            double top = PageTop(page);
            AddCanvasChild(new Rectangle
            {
                Width = PageWidth, Height = PageHeight, Fill = Brushes.White,
                Stroke = BrushOf("#CBD5E1"), StrokeThickness = 1,
                IsHitTestVisible = false
            }, 0, top);
            if (_document.ShowGrid)
            {
                for (int x = 30; x < PageWidth; x += 35)
                    AddLine(x, top, x, top + PageHeight, BrushOf("#EFF2F6"), 0.6);
                for (double y = top + 30; y < top + PageHeight; y += 35)
                    AddLine(0, y, PageWidth, y, BrushOf("#EFF2F6"), 0.6);
            }
            AddCanvasChild(new TextBlock
            {
                Text = $"Page {page + 1}", FontSize = 11,
                Foreground = BrushOf("#94A3B8"), IsHitTestVisible = false
            }, PageWidth - 65, top + 15);
        }

        foreach (var item in _document.Geometry)
            RenderFigure(item);

        foreach (var point in _document.Points)
        {
            Point pos = PositionOf(point);
            bool selected = _selectedPointId == point.Id || _pendingPoints.Contains(point.Id);
            AddCanvasChild(new Ellipse
            {
                Width = selected ? 12 : 9, Height = selected ? 12 : 9,
                Fill = selected ? BrushOf("#EF4444") : BrushOf("#2563EB"),
                Stroke = Brushes.White, StrokeThickness = 1,
                IsHitTestVisible = false
            }, pos.X - (selected ? 6 : 4.5), pos.Y - (selected ? 6 : 4.5));
            AddCanvasChild(new TextBlock
            {
                Text = point.Label,
                FontWeight = FontWeights.SemiBold,
                FontSize = 15, Foreground = BrushOf("#1E293B"),
                Background = Brushes.White,
                IsHitTestVisible = false
            }, pos.X + 8, pos.Y - 23);
        }
    }

    private void AddCanvasChild(UIElement element, double x, double y)
    {
        element.IsHitTestVisible = false; // Mouse always goes to InkCanvas tool dispatcher.
        InkCanvas.SetLeft(element, x);
        InkCanvas.SetTop(element, y);
        Board.Children.Add(element);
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

    private void RenderFigure(GeometryItem item)
    {
        var lineBrush = BrushOf(item.Color);
        double strokeWidth = _selectedItemId == item.Id ? item.Thickness + 2 : item.Thickness;
        var vertices = ItemPoints(item);
        if (item.Kind == GeometryKind.Function)
        {
            RenderGraphCard(item);
            return;
        }
        if (item.Kind == GeometryKind.Segment && vertices.Count == 2)
        {
            AddLine(vertices[0].X, vertices[0].Y, vertices[1].X, vertices[1].Y,
                lineBrush, strokeWidth);
            return;
        }
        if (item.Kind == GeometryKind.Triangle && vertices.Count == 3)
        {
            AddCanvasChild(new Polygon
            {
                Points = new PointCollection(vertices),
                Stroke = lineBrush, StrokeThickness = strokeWidth,
                Fill = BrushOf("#102563EB"), IsHitTestVisible = false
            }, 0, 0);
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
            shape.Fill = Brushes.Transparent;
            AddCanvasChild(shape, left, top);
            return;
        }
        if (item.Kind == GeometryKind.Circle && vertices.Count == 2)
        {
            double radius = (vertices[1] - vertices[0]).Length;
            AddCanvasChild(new Ellipse
            {
                Width = radius * 2, Height = radius * 2,
                Stroke = lineBrush, StrokeThickness = strokeWidth,
                Fill = Brushes.Transparent, IsHitTestVisible = false
            }, vertices[0].X - radius, vertices[0].Y - radius);
            return;
        }
        // Preserve v0.1 documents with unlinked rectangle/ellipse/segment objects.
        if (item.PointIds.Count != 0) return;
        if (item.Kind == GeometryKind.Segment)
        {
            AddLine(item.X1, item.Y1, item.X2, item.Y2, lineBrush, strokeWidth);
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
            shape.Fill = Brushes.Transparent;
            AddCanvasChild(shape, left, top);
        }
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

    private GeometryPoint? HitPoint(Point position) =>
        _document?.Points.Where(p => (PositionOf(p) - position).Length < 17)
            .OrderBy(p => (PositionOf(p) - position).Length).FirstOrDefault();

    private GeometryItem? HitItem(Point position)
    {
        if (_document is null) return null;
        foreach (var item in _document.Geometry.AsEnumerable().Reverse())
        {
            if (item.Kind == GeometryKind.Function)
            {
                double width = item.X2 > 120 ? item.X2 : 520;
                double height = item.Y2 > 120 ? item.Y2 : 350;
                if (position.X >= item.X1 && position.Y >= item.Y1
                    && position.X <= item.X1 + width && position.Y <= item.Y1 + height)
                    return item;
                continue;
            }
            var pts = ItemPoints(item);
            if (item.Kind == GeometryKind.Segment && pts.Count == 2 &&
                SegmentDistance(position, pts[0], pts[1]) < 12) return item;
            if (item.Kind == GeometryKind.Triangle && pts.Count == 3 &&
                (SegmentDistance(position, pts[0], pts[1]) < 12 ||
                 SegmentDistance(position, pts[1], pts[2]) < 12 ||
                 SegmentDistance(position, pts[2], pts[0]) < 12)) return item;
            if (item.Kind == GeometryKind.Circle && pts.Count == 2 &&
                System.Math.Abs((pts[1] - pts[0]).Length - (position - pts[0]).Length) < 12)
                return item;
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
        return null;
    }

    private bool IsInsidePage(Point p)
    {
        if (_document is null || p.X < 0 || p.X > PageWidth || p.Y < 0 || p.Y >= Board.Height)
            return false;
        return p.Y % (PageHeight + PageGap) <= PageHeight;
    }

    private string NextPointLabel() => GeometryEngine.NextLabel(_document!);

    private Guid SnapOrCreatePoint(Point at)
    {
        var hit = HitPoint(at);
        if (hit is not null) return hit.Id;
        var point = new GeometryPoint { X = at.X, Y = at.Y, Label = NextPointLabel() };
        _document!.Points.Add(point);
        _selectedPointId = point.Id;
        RecordChange();
        RenderNotebook();
        return point.Id;
    }

    private void ConstructAt(Point position)
    {
        if (_document is null || !IsInsidePage(position)) return;
        Guid vertex = SnapOrCreatePoint(position);
        if (_tool == ToolMode.Point)
        {
            _selectedPointId = vertex;
            RenderNotebook();
            return;
        }
        if (_pendingPoints.Contains(vertex))
        {
            _viewModel.StatusText = "Select a different point (Esc cancels)";
            return;
        }
        _pendingPoints.Add(vertex);
        int needed = _tool == ToolMode.Triangle ? 3 : 2;
        if (_pendingPoints.Count < needed)
        {
            _viewModel.StatusText = $"Selected {_pendingPoints.Count}/{needed} points • Esc to cancel";
            RenderNotebook();
            return;
        }

        if (_tool == ToolMode.Midpoint)
        {
            Point a = PositionOf(_pendingPoints[0])!.Value;
            Point b = PositionOf(_pendingPoints[1])!.Value;
            _document.Points.Add(new GeometryPoint
            {
                Label = NextPointLabel(), Kind = GeometryPointKind.Midpoint,
                X = (a.X + b.X) / 2, Y = (a.Y + b.Y) / 2,
                Parents = _pendingPoints.ToList()
            });
        }
        else
        {
            var item = new GeometryItem
            {
                Kind = _tool switch
                {
                    ToolMode.Triangle => GeometryKind.Triangle,
                    ToolMode.Circle => GeometryKind.Circle,
                    ToolMode.Rectangle => GeometryKind.Rectangle,
                    ToolMode.Ellipse => GeometryKind.Ellipse,
                    _ => GeometryKind.Segment
                },
                PointIds = _pendingPoints.ToList(),
                Color = _penColor.ToString()
            };
            _document.Geometry.Add(item);
            _selectedItemId = item.Id;
        }
        _pendingPoints.Clear();
        RecordChange();
        RenderNotebook();
    }

    private void Board_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_document is null) return;
        if (_tool is ToolMode.Pen or ToolMode.Highlighter or ToolMode.Eraser or ToolMode.InkSelect)
            return;
        var location = e.GetPosition(Board);
        if (_tool == ToolMode.Delete)
        {
            var point = HitPoint(location);
            if (point is not null) RemovePointWithDependents(point.Id);
            else
            {
                var figure = HitItem(location);
                if (figure is not null) RemoveItem(figure.Id);
            }
            e.Handled = true;
            return;
        }
        if (_tool == ToolMode.Move)
        {
            _selectedItemId = null;
            _selectedPointId = null;
            _dragItemId = null;
            _dragPointId = null;
            _dragChanged = false;
            _dragVertexPositions.Clear();
            var point = HitPoint(location);
            if (point is not null)
            {
                _selectedPointId = point.Id;
                PointNameBox.Text = point.Label;
                if (point.Kind == GeometryPointKind.Free)
                {
                    _dragPointId = point.Id;
                    _dragX = point.X;
                    _dragY = point.Y;
                }
            }
            else
            {
                var figure = HitItem(location);
                if (figure is not null)
                {
                    _selectedItemId = figure.Id;
                    _dragItemId = figure.Id;
                    _dragX = figure.X1; _dragY = figure.Y1;
                    _dragX2 = figure.X2; _dragY2 = figure.Y2;
                    foreach (Guid id in figure.PointIds)
                    {
                        var v = _document.Points.FirstOrDefault(p => p.Id == id);
                        if (v is { Kind: GeometryPointKind.Free })
                            _dragVertexPositions[id] = new Point(v.X, v.Y);
                    }
                    if (figure.Kind == GeometryKind.Function)
                        FunctionBox.Text = figure.Expression;
                }
            }
            _dragStart = location;
            if (_dragPointId is not null || _dragItemId is not null)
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
        if (_document is null || e.LeftButton != MouseButtonState.Pressed) return;
        if (_dragPointId is null && _dragItemId is null) return;
        Point location = e.GetPosition(Board);
        Vector delta = location - _dragStart;
        if (delta.Length < 0.5 && !_dragChanged) return;

        if (_dragPointId is Guid vertexId)
        {
            var point = _document.Points.FirstOrDefault(p => p.Id == vertexId);
            if (point is not null)
            {
                point.X = System.Math.Clamp(_dragX + delta.X, 0, PageWidth);
                point.Y = System.Math.Clamp(_dragY + delta.Y, 0, Board.Height);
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
                    foreach (var (id, start) in _dragVertexPositions)
                    {
                        var v = _document.Points.FirstOrDefault(p => p.Id == id);
                        if (v is null) continue;
                        v.X = System.Math.Clamp(start.X + delta.X, 0, PageWidth);
                        v.Y = System.Math.Clamp(start.Y + delta.Y, 0, Board.Height);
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
        _dragChanged = true;
        RenderNotebook();
        e.Handled = true;
    }

    private void Board_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragItemId is null && _dragPointId is null) return;
        if (Board.IsMouseCaptured) Board.ReleaseMouseCapture();
        _dragPointId = null;
        _dragItemId = null;
        _dragVertexPositions.Clear();
        if (_dragChanged) RecordChange();
        _dragChanged = false;
        e.Handled = true;
    }

    private void RemoveItem(Guid id)
    {
        if (_document is null || _document.Geometry.RemoveAll(x => x.Id == id) == 0) return;
        _selectedItemId = null;
        RecordChange();
        RenderNotebook();
    }

    private void RemovePointWithDependents(Guid id)
    {
        if (_document is null || !GeometryEngine.DeletePoint(_document, id)) return;
        _selectedPointId = null;
        _selectedItemId = null;
        _pendingPoints.Clear();
        RecordChange();
        RenderNotebook();
    }

    private void DeleteSelectedFigure()
    {
        if (_selectedPointId is Guid p) RemovePointWithDependents(p);
        else if (_selectedItemId is Guid i) RemoveItem(i);
    }

    private void RenamePoint_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _selectedPointId is not Guid id) return;
        var point = _document.Points.FirstOrDefault(p => p.Id == id);
        string label = PointNameBox.Text.Trim();
        if (point is null || label.Length == 0 || label.Length > 12) return;
        if (_document.Points.Any(p => p.Id != id &&
            string.Equals(p.Label, label, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, "Point names must be unique.", "Rename point");
            return;
        }
        point.Label = label;
        RecordChange();
        RenderNotebook();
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
        int page = System.Math.Max(0, (int)(top / (PageHeight + PageGap)));
        top = System.Math.Max(PageTop(page) + 60, top);
        if (top + 355 > PageTop(page) + PageHeight)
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
