using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using MathNote.Domain;
using ExpressionEvaluator = MathNote.Math.ExpressionEvaluator;

namespace MathNote.Desktop;

/// <summary>Editable, named, linked Euclidean objects and individual embedded function graph cards.</summary>
public partial class MainWindow
{
    private const string DefaultGeometryColor = "#4F46E5";
    private readonly List<Guid> _pendingPoints = new();
    private readonly List<Guid> _pendingItems = new();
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
    private bool _selectionClickPending;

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
            if (_document.PaperStyle == PaperStyle.Ruled)
            {
                for (double y = top + 54; y < top + PageHeight; y += 42)
                    AddLine(0, y, PageWidth, y, BrushOf("#D7EAF8"), 1);
                AddLine(76, top, 76, top + PageHeight, BrushOf("#F3C3C8"), 1.2);
            }
            else if (_document.PaperStyle == PaperStyle.Grid)
            {
                for (double x = 30; x < PageWidth; x += 35)
                    AddLine(x, top, x, top + PageHeight, BrushOf("#DCEAF5"), 0.8);
                for (double y = top + 30; y < top + PageHeight; y += 35)
                    AddLine(0, y, PageWidth, y, BrushOf("#DCEAF5"), 0.8);
            }
            AddCanvasChild(new TextBlock
            {
                Text = $"Page {page + 1}", FontSize = 11,
                Foreground = BrushOf("#94A3B8"), IsHitTestVisible = false
            }, PageWidth - 65, top + 15);
        }

        foreach (var item in _document.Geometry)
            RenderFigure(item);

        if (_tool == ToolMode.Polygon && _pendingPoints.Count >= 2)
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

        foreach (var point in _document.Points)
        {
            Point pos = PositionOf(point);
            bool selected = _selectedPointId == point.Id || _pendingPoints.Contains(point.Id);
            double size = selected ? point.Size + 4 : point.Size;
            AddCanvasChild(new Ellipse
            {
                Width = size, Height = size,
                Fill = selected ? BrushOf("#F59E0B") : BrushOf(point.Color, point.Opacity),
                Stroke = selected ? BrushOf("#92400E") : BrushOf("#1E3A8A", point.Opacity),
                StrokeThickness = 1.4,
                IsHitTestVisible = false
            }, pos.X - size / 2, pos.Y - size / 2);
            if (point.ShowLabel) AddCanvasChild(new TextBlock
            {
                Text = point.Label,
                FontWeight = FontWeights.SemiBold,
                FontSize = 14, Foreground = BrushOf(point.Color, point.Opacity),
                Background = BrushOf("#FFFFFF", 0.82),
                Padding = new Thickness(2, 0, 2, 0),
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
        bool selected = _selectedItemId == item.Id;
        var lineBrush = selected ? BrushOf("#F59E0B", item.Opacity) : BrushOf(item.Color, item.Opacity);
        double strokeWidth = selected ? item.Thickness + 1.5 : item.Thickness;
        var vertices = ItemPoints(item);
        if (item.Kind == GeometryKind.Function)
        {
            // Graph authoring/rendering is paused in this UI iteration. Keep the
            // persisted item intact so older notebooks do not lose user data.
            return;
        }
        if (item.Kind == GeometryKind.Segment && vertices.Count == 2)
        {
            AddLine(vertices[0].X, vertices[0].Y, vertices[1].X, vertices[1].Y,
                lineBrush, strokeWidth);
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
                Stroke = lineBrush, StrokeThickness = strokeWidth,
                Fill = BrushOf(item.FillColor, item.Opacity * 0.14), IsHitTestVisible = false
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
            shape.Fill = BrushOf(item.FillColor, item.Opacity * 0.08);
            AddCanvasChild(shape, left, top);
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
                Fill = BrushOf(item.FillColor, item.Opacity * 0.06), IsHitTestVisible = false
            }, vertices[0].X - radius, vertices[0].Y - radius);
            RenderFigureName(item, vertices.Take(2).ToList());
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
            shape.Fill = BrushOf(item.FillColor, item.Opacity * 0.08);
            AddCanvasChild(shape, left, top);
            RenderFigureName(item, new List<Point> { new(item.X1, item.Y1), new(item.X2, item.Y2) });
        }
    }

    private void RenderFigureName(GeometryItem item, IReadOnlyList<Point> points)
    {
        if (!item.ShowLabel || string.IsNullOrWhiteSpace(item.Name) || points.Count == 0) return;
        double x = points.Average(p => p.X);
        double y = points.Average(p => p.Y);
        AddCanvasChild(new TextBlock
        {
            Text = item.Name,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = BrushOf(item.Color, item.Opacity),
            Background = BrushOf("#FFFFFF", 0.88),
            Padding = new Thickness(3, 1, 3, 1)
        }, x + 8, y + 8);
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

    private static (Point Start, Point End)? ExtendedLineEndpoints(Point a, Point b, bool ray)
    {
        Vector direction = b - a;
        if (direction.LengthSquared < 0.001) return null;

        int page = System.Math.Max(0, (int)(a.Y / (PageHeight + PageGap)));
        double top = PageTop(page), bottom = top + PageHeight;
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
        _document?.Points.Where(p => (PositionOf(p) - position).Length < 17)
            .OrderBy(p => (PositionOf(p) - position).Length).FirstOrDefault();

    private GeometryItem? HitItem(Point position)
    {
        if (_document is null) return null;
        foreach (var item in _document.Geometry.AsEnumerable().Reverse())
        {
            if (item.Kind == GeometryKind.Function)
            {
                continue;
            }
            var pts = ItemPoints(item);
            if (item.Kind == GeometryKind.Segment && pts.Count == 2 &&
                SegmentDistance(position, pts[0], pts[1]) < 12) return item;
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
                if (nearEdge || IsInsidePolygon(position, pts)) return item;
            }
            if (item.Kind == GeometryKind.Circle && pts.Count >= 2 &&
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

    private static bool IsLineLike(GeometryItem item) =>
        item.Kind is GeometryKind.Segment or GeometryKind.Line or GeometryKind.Ray &&
        item.PointIds.Count >= 2;

    private GeometryItem? HitLineLike(Point position)
    {
        if (_document is null) return null;
        foreach (var item in _document.Geometry.AsEnumerable().Reverse().Where(IsLineLike))
        {
            var points = ItemPoints(item);
            if (points.Count < 2) continue;
            if (item.Kind == GeometryKind.Segment && SegmentDistance(position, points[0], points[1]) < 12)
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
        return p.Y % (PageHeight + PageGap) <= PageHeight;
    }

    private double ClampToPaper(double y)
    {
        y = System.Math.Clamp(y, 0, Board.Height);
        double span = PageHeight + PageGap;
        int page = System.Math.Min((_document?.PageCount ?? 1) - 1, (int)(y / span));
        double local = y - PageTop(page);
        if (local <= PageHeight) return y;
        bool nearerNextPage = local - PageHeight > PageGap / 2 &&
            _document is not null && page + 1 < _document.PageCount;
        return nearerNextPage ? PageTop(page + 1) : PageTop(page) + PageHeight;
    }

    private string NextPointLabel() => GeometryEngine.NextLabel(_document!);

    private string NextObjectName(GeometryKind kind)
    {
        string prefix = kind switch
        {
            GeometryKind.Polygon or GeometryKind.Triangle => "Polygon",
            GeometryKind.Circle => "Circle",
            GeometryKind.Line => "Line",
            GeometryKind.Ray => "Ray",
            GeometryKind.Segment => "Segment",
            GeometryKind.Ellipse => "Ellipse",
            _ => "Object"
        };
        var used = _document!.Geometry.Select(g => g.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int i = 1; i < 10000; i++)
            if (!used.Contains($"{prefix} {i}")) return $"{prefix} {i}";
        return $"{prefix} {Guid.NewGuid():N}";
    }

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

        if (_tool == ToolMode.Polygon)
        {
            var hit = HitPoint(position);
            if (_pendingPoints.Count >= 3 && hit?.Id == _pendingPoints[0])
            {
                var polygon = new GeometryItem
                {
                    Kind = GeometryKind.Polygon,
                    PointIds = _pendingPoints.ToList(),
                    Name = NextObjectName(GeometryKind.Polygon),
                    Color = DefaultGeometryColor,
                    FillColor = DefaultGeometryColor
                };
                _document.Geometry.Add(polygon);
                _selectedItemId = polygon.Id;
                _selectedPointId = null;
                _pendingPoints.Clear();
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
        int needed = _tool is ToolMode.Triangle or ToolMode.CircleThreePoints ? 3 : 2;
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
        else if (_tool == ToolMode.CircleThreePoints)
        {
            var center = new GeometryPoint
            {
                Label = NextPointLabel(),
                Kind = GeometryPointKind.Circumcenter,
                Parents = _pendingPoints.ToList()
            };
            _document.Points.Add(center);
            try
            {
                var resolved = GeometryEngine.Resolve(_document, center.Id);
                center.X = resolved.X;
                center.Y = resolved.Y;
            }
            catch (InvalidDataException ex)
            {
                _document.Points.Remove(center);
                _pendingPoints.Clear();
                _viewModel.StatusText = ex.Message;
                MessageBox.Show(this, ex.Message, "Circle through three points");
                RenderNotebook();
                return;
            }
            var circle = new GeometryItem
            {
                Kind = GeometryKind.Circle,
                PointIds = new()
                {
                    center.Id, _pendingPoints[0], _pendingPoints[1], _pendingPoints[2]
                },
                Name = NextObjectName(GeometryKind.Circle),
                Color = DefaultGeometryColor,
                FillColor = DefaultGeometryColor
            };
            _document.Geometry.Add(circle);
            _selectedItemId = circle.Id;
            _selectedPointId = null;
        }
        else
        {
            GeometryKind kind = _tool switch
            {
                ToolMode.Triangle => GeometryKind.Triangle,
                ToolMode.Circle => GeometryKind.Circle,
                ToolMode.Rectangle => GeometryKind.Rectangle,
                ToolMode.Ellipse => GeometryKind.Ellipse,
                ToolMode.Line => GeometryKind.Line,
                ToolMode.Ray => GeometryKind.Ray,
                _ => GeometryKind.Segment
            };
            var item = new GeometryItem
            {
                Kind = kind,
                PointIds = _pendingPoints.ToList(),
                Name = NextObjectName(kind),
                Color = DefaultGeometryColor,
                FillColor = DefaultGeometryColor
            };
            _document.Geometry.Add(item);
            _selectedItemId = item.Id;
            _selectedPointId = null;
        }
        _pendingPoints.Clear();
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

        var point = new GeometryPoint
        {
            Label = NextPointLabel(),
            Kind = kind,
            Parents = parents
        };
        var positions = parents.Select(id => PositionOf(id)!.Value).ToList();
        point.X = positions.Average(p => p.X);
        point.Y = positions.Average(p => p.Y);
        _document.Points.Add(point);
        _selectedPointId = point.Id;
        _selectedItemId = null;
        RecordChange();
        RenderNotebook();
        _viewModel.StatusText = kind == GeometryPointKind.Centroid
            ? "Polygon centroid created" : "Segment midpoint created";
        return true;
    }

    private bool ConstructLineRelationAt(Point location)
    {
        if (_document is null) return false;
        if (_tool == ToolMode.Intersect)
        {
            var line = HitLineLike(location);
            if (line is null)
            {
                _viewModel.StatusText = "Select a line, ray or segment";
                return true;
            }
            if (_pendingItems.Contains(line.Id))
            {
                _viewModel.StatusText = "Select a different line";
                return true;
            }
            _pendingItems.Add(line.Id);
            _selectedItemId = line.Id;
            if (_pendingItems.Count < 2)
            {
                _viewModel.StatusText = "Intersection: select the second line";
                RenderNotebook();
                return true;
            }
            var first = _document.Geometry.First(g => g.Id == _pendingItems[0]);
            var second = _document.Geometry.First(g => g.Id == _pendingItems[1]);
            var intersection = new GeometryPoint
            {
                Label = NextPointLabel(), Kind = GeometryPointKind.Intersection,
                Parents = new()
                {
                    first.PointIds[0], first.PointIds[1],
                    second.PointIds[0], second.PointIds[1]
                }
            };
            _document.Points.Add(intersection);
            try
            {
                var resolved = GeometryEngine.Resolve(_document, intersection.Id);
                intersection.X = resolved.X; intersection.Y = resolved.Y;
            }
            catch (InvalidDataException ex)
            {
                _document.Points.Remove(intersection);
                _pendingItems.Clear();
                _viewModel.StatusText = ex.Message;
                RenderNotebook();
                return true;
            }
            _selectedPointId = intersection.Id;
            _selectedItemId = null;
            _pendingItems.Clear();
            RecordChange();
            RenderNotebook();
            return true;
        }

        if (_tool is not (ToolMode.Parallel or ToolMode.Perpendicular)) return false;
        if (_pendingItems.Count == 0)
        {
            var line = HitLineLike(location);
            if (line is null)
            {
                _viewModel.StatusText = "Select the reference line first";
                return true;
            }
            _pendingItems.Add(line.Id);
            _selectedItemId = line.Id;
            _viewModel.StatusText = $"{_tool}: now select or create a point";
            RenderNotebook();
            return true;
        }

        var basis = _document.Geometry.FirstOrDefault(g => g.Id == _pendingItems[0]);
        if (basis is null || basis.PointIds.Count < 2) { _pendingItems.Clear(); return true; }
        Guid through = SnapOrCreatePoint(location);
        var helper = new GeometryPoint
        {
            Label = NextPointLabel(),
            Kind = _tool == ToolMode.Parallel
                ? GeometryPointKind.ParallelHelper : GeometryPointKind.PerpendicularHelper,
            Parents = new() { through, basis.PointIds[0], basis.PointIds[1] },
            ShowLabel = false
        };
        _document.Points.Add(helper);
        var resolvedHelper = GeometryEngine.Resolve(_document, helper.Id);
        helper.X = resolvedHelper.X; helper.Y = resolvedHelper.Y;
        var result = new GeometryItem
        {
            Kind = GeometryKind.Line,
            PointIds = new() { through, helper.Id },
            Name = NextObjectName(GeometryKind.Line),
            Color = DefaultGeometryColor, FillColor = DefaultGeometryColor
        };
        _document.Geometry.Add(result);
        _selectedItemId = result.Id;
        _selectedPointId = null;
        _pendingItems.Clear();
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
            .Select(p => System.Math.Max(0, (int)(p.Y / (PageHeight + PageGap))))
            .Distinct().ToList();
        if (pages.Count == 1)
        {
            double top = PageTop(pages[0]);
            double bottom = top + PageHeight;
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
        if (_tool == ToolMode.Midpoint)
        {
            var figure = HitItem(location);
            if (figure is not null && CreateCenterFromItem(figure))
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
        if (_tool == ToolMode.Move)
        {
            _selectedItemId = null;
            _selectedPointId = null;
            _dragItemId = null;
            _dragPointId = null;
            _dragChanged = false;
            _selectionClickPending = false;
            _dragVertexPositions.Clear();
            var point = HitPoint(location);
            if (point is not null)
            {
                _selectedPointId = point.Id;
                _selectionClickPending = true;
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
                    _selectionClickPending = true;
                    _dragItemId = figure.Id;
                    _dragX = figure.X1; _dragY = figure.Y1;
                    _dragX2 = figure.X2; _dragY2 = figure.Y2;
                    IEnumerable<Guid> movableIds = figure.PointIds;
                    if (figure.Kind == GeometryKind.Line && figure.PointIds.Count >= 2)
                    {
                        var directionPoint = _document.Points.FirstOrDefault(p => p.Id == figure.PointIds[1]);
                        if (directionPoint?.Kind is GeometryPointKind.ParallelHelper or
                            GeometryPointKind.PerpendicularHelper)
                            movableIds = new[] { figure.PointIds[0] };
                    }
                    foreach (var movable in GeometryEngine.FreeAncestors(_document, movableIds))
                        _dragVertexPositions[movable.Id] = new Point(movable.X, movable.Y);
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
                point.Y = ClampToPaper(_dragY + delta.Y);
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
        if (!_selectionClickPending && _dragItemId is null && _dragPointId is null) return;
        if (Board.IsMouseCaptured) Board.ReleaseMouseCapture();
        bool moved = _dragChanged;
        _dragPointId = null;
        _dragItemId = null;
        _dragVertexPositions.Clear();
        if (moved) RecordChange();
        else ShowSelectionContextMenu();
        _dragChanged = false;
        _selectionClickPending = false;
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

    private static MenuItem MenuAction(string header, Action action)
    {
        var menuItem = new MenuItem { Header = header };
        menuItem.Click += (_, _) => action();
        return menuItem;
    }

    private void ShowSelectionContextMenu()
    {
        if (_document is null) return;
        var point = _selectedPointId is Guid pointId
            ? _document.Points.FirstOrDefault(p => p.Id == pointId) : null;
        var item = _selectedItemId is Guid itemId
            ? _document.Geometry.FirstOrDefault(g => g.Id == itemId) : null;
        if (point is null && item is null) return;

        string name = point?.Label ?? item!.Name;
        bool showLabel = point?.ShowLabel ?? item!.ShowLabel;
        var menu = new ContextMenu
        {
            Placement = PlacementMode.MousePoint,
            PlacementTarget = Board
        };
        menu.Items.Add(new MenuItem
        {
            Header = $"{(point is not null ? "Point" : item!.Kind.ToString())}: {name}",
            IsEnabled = false
        });
        menu.Items.Add(MenuAction(showLabel ? "✓  Hide label" : "○  Show label", ToggleSelectedLabel));
        menu.Items.Add(MenuAction("✎  Rename…", RenameSelected));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuAction("●  Blue", () => SetSelectedColor("#4F46E5")));
        menu.Items.Add(MenuAction("●  Green", () => SetSelectedColor("#059669")));
        menu.Items.Add(MenuAction("●  Red", () => SetSelectedColor("#DC2626")));
        menu.Items.Add(MenuAction("●  Black", () => SetSelectedColor("#1F2937")));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuAction("Opacity 100%", () => SetSelectedOpacity(1)));
        menu.Items.Add(MenuAction("Opacity 70%", () => SetSelectedOpacity(0.7)));
        menu.Items.Add(MenuAction("Opacity 40%", () => SetSelectedOpacity(0.4)));
        if (point is not null)
        {
            menu.Items.Add(MenuAction("Point size: small", () => SetSelectedSize(7)));
            menu.Items.Add(MenuAction("Point size: medium", () => SetSelectedSize(10)));
            menu.Items.Add(MenuAction("Point size: large", () => SetSelectedSize(15)));
        }
        else
        {
            menu.Items.Add(MenuAction("Line width: thin", () => SetSelectedSize(1.5)));
            menu.Items.Add(MenuAction("Line width: medium", () => SetSelectedSize(2.5)));
            menu.Items.Add(MenuAction("Line width: bold", () => SetSelectedSize(4.5)));
        }
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuAction("×  Delete", DeleteSelectedFigure));
        menu.IsOpen = true;
    }

    private void ToggleSelectedLabel()
    {
        if (_document is null) return;
        if (_selectedPointId is Guid pointId)
        {
            var point = _document.Points.FirstOrDefault(p => p.Id == pointId);
            if (point is null) return;
            point.ShowLabel = !point.ShowLabel;
        }
        else if (_selectedItemId is Guid itemId)
        {
            var item = _document.Geometry.FirstOrDefault(g => g.Id == itemId);
            if (item is null) return;
            item.ShowLabel = !item.ShowLabel;
        }
        else return;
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
            if (_document.Points.Any(p => p.Id != selectedPointId &&
                string.Equals(p.Label, name, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(this, "Point names must be unique.", "Rename point");
                return;
            }
            point.Label = name;
        }
        else if (_selectedItemId is Guid selectedItemId)
        {
            var item = _document.Geometry.FirstOrDefault(g => g.Id == selectedItemId);
            if (item is null) return;
            if (_document.Geometry.Any(g => g.Id != selectedItemId &&
                string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(this, "Object names must be unique.", "Rename object");
                return;
            }
            item.Name = name;
        }
        else return;
        RecordChange();
        RenderNotebook();
    }

    private string? PromptForName(string current)
    {
        var input = new TextBox { Text = current, Margin = new Thickness(0, 0, 0, 12) };
        var ok = new Button { Content = "Apply", Width = 82, Height = 32, IsDefault = true };
        var cancel = new Button { Content = "Cancel", Width = 82, Height = 32, IsCancel = true };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel); buttons.Children.Add(ok);
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock { Text = "Object name", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 7) });
        panel.Children.Add(input); panel.Children.Add(buttons);
        var dialog = new Window
        {
            Owner = this, Title = "Rename", Content = panel,
            Width = 330, Height = 155, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false
        };
        ok.Click += (_, _) => dialog.DialogResult = true;
        input.SelectAll();
        bool accepted = dialog.ShowDialog() == true;
        string value = input.Text.Trim();
        return accepted && value.Length is > 0 and <= 32 ? value : null;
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
