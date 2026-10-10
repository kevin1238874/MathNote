using System.IO;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using MathNote.Application;
using MathNote.Domain;
using MathNote.Infrastructure;
using MathNote.Ink;
using MathNote.Pdf;
using Microsoft.Win32;
using ExpressionEvaluator = MathNote.Math.ExpressionEvaluator;

namespace MathNote.Desktop;

public partial class MainWindow : Window
{
    private enum ToolMode { Pen, Highlighter, Eraser, Select, Segment, Rectangle, Ellipse }

    private readonly NoteService _notes = new(new LocalNoteStore());
    private readonly MainViewModel _viewModel = new();
    private readonly DispatcherTimer _autosave = new() { Interval = TimeSpan.FromSeconds(20) };
    private readonly ScaleTransform _scale = new(1, 1);
    private readonly Stack<CanvasSnapshot> _undo = new();
    private readonly Stack<CanvasSnapshot> _redo = new();
    private NoteDocument? _document;
    private CanvasSnapshot? _lastSnapshot;
    private ToolMode _tool = ToolMode.Pen;
    private Color _penColor = Color.FromRgb(31, 41, 55);
    private bool _restoring;
    private bool _suppressList;
    private bool _dirty;
    private bool _saving;
    private bool _closing;
    private int _revision;
    private bool _drawingShape;
    private Point _shapeStart;
    private Shape? _preview;

    private sealed record CanvasSnapshot(byte[] Ink, List<GeometryItem> Geometry, bool ShowGrid);

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
        Board.LayoutTransform = _scale;
        Board.Strokes.StrokesChanged += OnStrokesChanged;
        Board.SelectionMoved += (_, _) => RecordChange();
        Board.SelectionResized += (_, _) => RecordChange();
        _autosave.Tick += async (_, _) =>
        {
            if (_dirty && !_saving)
                await Safely(SaveCurrentAsync);
        };
        SetTool(ToolMode.Pen);
        _autosave.Start();
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e) =>
        await Safely(async () =>
        {
            var existing = await _notes.ListAsync();
            var package = existing.Count > 0
                ? await _notes.OpenAsync(existing[0].Id)
                : await _notes.CreateAsync();
            if (package is null) throw new InvalidOperationException("Cannot open note.");
            LoadPackage(package);
            await RefreshListAsync();
        });

    private void LoadPackage(NotePackage package)
    {
        _restoring = true;
        try
        {
            _document = package.Document;
            TitleBox.Text = package.Document.Title;
            SetStrokes(InkBinarySerializer.Deserialize(package.InkData));
            RedrawGeometry();
            _undo.Clear();
            _redo.Clear();
            _lastSnapshot = Capture();
            _dirty = false;
            _viewModel.StatusText = "Loaded locally • autosave enabled";
            SetTool(ToolMode.Pen);
        }
        finally { _restoring = false; }
    }

    private void SetStrokes(StrokeCollection strokes)
    {
        Board.Strokes.StrokesChanged -= OnStrokesChanged;
        Board.Strokes = strokes;
        Board.Strokes.StrokesChanged += OnStrokesChanged;
    }

    private CanvasSnapshot Capture() => new(
        InkBinarySerializer.Serialize(Board.Strokes),
        _document?.Geometry.Select(g => g.Copy()).ToList() ?? new List<GeometryItem>(),
        _document?.ShowGrid ?? true);

    private void Apply(CanvasSnapshot snapshot)
    {
        if (_document is null) return;
        _restoring = true;
        try
        {
            SetStrokes(InkBinarySerializer.Deserialize(snapshot.Ink));
            _document.Geometry = snapshot.Geometry.Select(g => g.Copy()).ToList();
            _document.ShowGrid = snapshot.ShowGrid;
            RedrawGeometry();
        }
        finally { _restoring = false; }
        _lastSnapshot = Capture();
        MarkDirty();
    }

    private void OnStrokesChanged(object? sender, StrokeCollectionChangedEventArgs e) => RecordChange();

    private void RecordChange()
    {
        if (_restoring || _document is null) return;
        if (_lastSnapshot is not null)
        {
            _undo.Push(_lastSnapshot);
            if (_undo.Count > 60)
            {
                var newestFirst = _undo.ToArray();
                _undo.Clear();
                for (int i = 59; i >= 0; i--) _undo.Push(newestFirst[i]);
            }
        }
        _redo.Clear();
        _lastSnapshot = Capture();
        MarkDirty();
    }

    private void MarkDirty()
    {
        if (_restoring || _document is null) return;
        _revision++;
        _dirty = true;
        _viewModel.StatusText = "Unsaved changes • autosave every 20 s";
    }

    private async Task SaveCurrentAsync()
    {
        if (_document is null || !_dirty || _saving) return;
        _saving = true;
        int revision = _revision;
        try
        {
            _document.Title = string.IsNullOrWhiteSpace(TitleBox.Text)
                ? "Untitled note" : TitleBox.Text.Trim();
            _document.UpdatedUtc = DateTimeOffset.UtcNow;
            var package = new NotePackage(_document, InkBinarySerializer.Serialize(Board.Strokes));
            await _notes.SaveAsync(package);
            _dirty = _revision != revision;
            _viewModel.StatusText = _dirty ? "Changes pending next autosave" : "Saved on this PC";
        }
        finally { _saving = false; }
    }

    private async Task RefreshListAsync()
    {
        var selectedId = _document?.Id;
        var notes = await _notes.ListAsync();
        _suppressList = true;
        try
        {
            _viewModel.Notes.Clear();
            foreach (var note in notes) _viewModel.Notes.Add(note);
            NoteList.SelectedItem = _viewModel.Notes.FirstOrDefault(n => n.Id == selectedId);
        }
        finally { _suppressList = false; }
    }

    private async void NoteList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressList || NoteList.SelectedItem is not NoteSummary summary
            || summary.Id == _document?.Id) return;
        await Safely(async () =>
        {
            await SaveCurrentAsync();
            var package = await _notes.OpenAsync(summary.Id);
            if (package is null) throw new FileNotFoundException("Note no longer exists.");
            LoadPackage(package);
        });
    }

    private void TitleBox_TextChanged(object sender, TextChangedEventArgs e) => MarkDirty();

    private async void New_Click(object sender, RoutedEventArgs e) =>
        await Safely(async () =>
        {
            await SaveCurrentAsync();
            var note = await _notes.CreateAsync();
            LoadPackage(note);
            await RefreshListAsync();
        });

    private async void Save_Click(object sender, RoutedEventArgs e) =>
        await Safely(async () =>
        {
            await SaveCurrentAsync();
            await RefreshListAsync();
        });

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        if (MessageBox.Show(this, $"Delete '{_document.Title}' and its local backups?",
                "Delete note", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        await Safely(async () =>
        {
            await _notes.DeleteAsync(_document.Id);
            var remaining = await _notes.ListAsync();
            var package = remaining.Count > 0
                ? await _notes.OpenAsync(remaining[0].Id)
                : await _notes.CreateAsync();
            if (package is null) throw new InvalidOperationException("Cannot load next note.");
            LoadPackage(package);
            await RefreshListAsync();
        });
    }

    private async void Import_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "MathNote notebook (*.mathnote)|*.mathnote",
            Title = "Import an editable notebook"
        };
        if (dialog.ShowDialog(this) != true) return;
        await Safely(async () =>
        {
            await SaveCurrentAsync();
            var package = await _notes.ImportAsync(dialog.FileName);
            LoadPackage(package);
            await RefreshListAsync();
        });
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        var dialog = new SaveFileDialog
        {
            Filter = "MathNote notebook (*.mathnote)|*.mathnote",
            FileName = SafeFileName(_document.Title) + ".mathnote",
            Title = "Export an editable notebook"
        };
        if (dialog.ShowDialog(this) != true) return;
        await Safely(async () =>
        {
            await SaveCurrentAsync();
            await _notes.ExportAsync(_document.Id, dialog.FileName);
            _viewModel.StatusText = "Editable .mathnote file exported";
        });
    }

    private async void Pdf_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        var dialog = new SaveFileDialog
        {
            Filter = "PDF document (*.pdf)|*.pdf",
            FileName = SafeFileName(_document.Title) + ".pdf",
            Title = "Export canvas to PDF"
        };
        if (dialog.ShowDialog(this) != true) return;
        await Safely(async () =>
        {
            await SaveCurrentAsync();
            var bitmap = new RenderTargetBitmap((int)Board.Width, (int)Board.Height,
                96, 96, PixelFormats.Pbgra32);
            bitmap.Render(Board);
            PdfPageExporter.Export(bitmap, dialog.FileName);
            _viewModel.StatusText = "PDF exported • A4 landscape, one page";
        });
    }

    private static string SafeFileName(string text)
    {
        string value = string.Join("_", text.Split(System.IO.Path.GetInvalidFileNameChars()));
        return string.IsNullOrWhiteSpace(value) ? "MathNote" : value;
    }

    private void Tool_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string name } &&
            Enum.TryParse<ToolMode>(name, out var tool)) SetTool(tool);
    }

    private void SetTool(ToolMode tool)
    {
        _tool = tool;
        Board.EditingMode = tool switch
        {
            ToolMode.Pen or ToolMode.Highlighter => InkCanvasEditingMode.Ink,
            ToolMode.Eraser => InkCanvasEditingMode.EraseByPoint,
            ToolMode.Select => InkCanvasEditingMode.Select,
            _ => InkCanvasEditingMode.None
        };
        Board.Cursor = tool is ToolMode.Segment or ToolMode.Rectangle or ToolMode.Ellipse
            ? Cursors.Cross : Cursors.Pen;
        ApplyInkStyle();
        if (_document is not null)
            _viewModel.StatusText = $"Tool: {tool} • all work saved locally";
    }

    private void ApplyInkStyle()
    {
        var style = Board.DefaultDrawingAttributes.Clone();
        bool highlighter = _tool == ToolMode.Highlighter;
        style.Color = highlighter ? Colors.Yellow : _penColor;
        style.IsHighlighter = highlighter;
        style.Width = highlighter ? 16 : 2.7;
        style.Height = highlighter ? 16 : 2.7;
        style.FitToCurve = true;
        Board.DefaultDrawingAttributes = style;
    }

    private void Color_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string code })
        {
            _penColor = (Color)ColorConverter.ConvertFromString(code);
            ApplyInkStyle();
        }
    }

    private void Board_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_document is null || _tool is not (ToolMode.Segment or ToolMode.Rectangle or ToolMode.Ellipse))
            return;
        _shapeStart = e.GetPosition(Board);
        _drawingShape = true;
        _preview = CreateShape(new GeometryItem
        {
            Kind = SelectedGeometryKind(),
            X1 = _shapeStart.X, Y1 = _shapeStart.Y,
            X2 = _shapeStart.X, Y2 = _shapeStart.Y,
            Color = _penColor.ToString()
        });
        Board.Children.Add(_preview);
        Board.CaptureMouse();
        e.Handled = true;
    }

    private void Board_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_drawingShape || _preview is null) return;
        Board.Children.Remove(_preview);
        var end = e.GetPosition(Board);
        _preview = CreateShape(new GeometryItem
        {
            Kind = SelectedGeometryKind(),
            X1 = _shapeStart.X, Y1 = _shapeStart.Y,
            X2 = end.X, Y2 = end.Y,
            Color = _penColor.ToString()
        });
        Board.Children.Add(_preview);
    }

    private void Board_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_drawingShape || _document is null) return;
        var end = e.GetPosition(Board);
        _drawingShape = false;
        Board.ReleaseMouseCapture();
        if (_preview is not null) Board.Children.Remove(_preview);
        _preview = null;
        if ((end - _shapeStart).Length >= 3)
        {
            _document.Geometry.Add(new GeometryItem
            {
                Kind = SelectedGeometryKind(),
                X1 = _shapeStart.X, Y1 = _shapeStart.Y,
                X2 = end.X, Y2 = end.Y,
                Color = _penColor.ToString()
            });
            RedrawGeometry();
            RecordChange();
        }
        e.Handled = true;
    }

    private GeometryKind SelectedGeometryKind() => _tool switch
    {
        ToolMode.Rectangle => GeometryKind.Rectangle,
        ToolMode.Ellipse => GeometryKind.Ellipse,
        _ => GeometryKind.Segment
    };

    private static Shape CreateShape(GeometryItem item)
    {
        var brush = (Brush)new BrushConverter().ConvertFromString(item.Color)!;
        double left = System.Math.Min(item.X1, item.X2);
        double top = System.Math.Min(item.Y1, item.Y2);
        double width = System.Math.Max(1, System.Math.Abs(item.X2 - item.X1));
        double height = System.Math.Max(1, System.Math.Abs(item.Y2 - item.Y1));
        Shape result = item.Kind switch
        {
            GeometryKind.Segment => new Line
            {
                X1 = item.X1, Y1 = item.Y1, X2 = item.X2, Y2 = item.Y2
            },
            GeometryKind.Rectangle => new Rectangle { Width = width, Height = height },
            GeometryKind.Ellipse => new Ellipse { Width = width, Height = height },
            _ => throw new ArgumentOutOfRangeException(nameof(item.Kind))
        };
        result.Stroke = brush;
        result.StrokeThickness = item.Thickness;
        result.IsHitTestVisible = false;
        InkCanvas.SetLeft(result, item.Kind == GeometryKind.Segment ? 0 : left);
        InkCanvas.SetTop(result, item.Kind == GeometryKind.Segment ? 0 : top);
        return result;
    }

    private void Grid_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        _document.ShowGrid = !_document.ShowGrid;
        RedrawGeometry();
        RecordChange();
    }

    private void RedrawGeometry()
    {
        Board.Children.Clear();
        if (_document is null) return;
        if (_document.ShowGrid) DrawGrid();
        foreach (var item in _document.Geometry)
        {
            if (item.Kind == GeometryKind.Function) DrawPlot(item);
            else Board.Children.Add(CreateShape(item));
        }
    }

    private void DrawGrid()
    {
        const int step = 40;
        var thin = new SolidColorBrush(Color.FromRgb(236, 240, 247));
        var axis = new SolidColorBrush(Color.FromRgb(148, 163, 184));
        for (int x = 0; x <= Board.Width; x += step)
            AddLine(x, 0, x, Board.Height, thin, 0.9);
        for (int y = 0; y <= Board.Height; y += step)
            AddLine(0, y, Board.Width, y, thin, 0.9);
        AddLine(Board.Width / 2, 0, Board.Width / 2, Board.Height, axis, 1.8);
        AddLine(0, Board.Height / 2, Board.Width, Board.Height / 2, axis, 1.8);
    }

    private void AddLine(double x1, double y1, double x2, double y2, Brush brush, double thickness)
    {
        var line = new Line
        {
            X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
            Stroke = brush, StrokeThickness = thickness, IsHitTestVisible = false
        };
        InkCanvas.SetLeft(line, 0);
        InkCanvas.SetTop(line, 0);
        Board.Children.Add(line);
    }

    private void DrawPlot(GeometryItem item)
    {
        Func<double, double> function;
        try { function = ExpressionEvaluator.Compile(item.Expression); }
        catch (FormatException) { return; }

        var brush = (Brush)new BrushConverter().ConvertFromString(item.Color)!;
        const double units = 40;
        double ox = Board.Width / 2, oy = Board.Height / 2;
        var points = new PointCollection();
        void Flush()
        {
            if (points.Count > 1)
            {
                var plot = new Polyline
                {
                    Points = points,
                    Stroke = brush,
                    StrokeThickness = item.Thickness,
                    IsHitTestVisible = false
                };
                InkCanvas.SetLeft(plot, 0);
                InkCanvas.SetTop(plot, 0);
                Board.Children.Add(plot);
            }
            points = new PointCollection();
        }

        for (double pixelX = 0; pixelX <= Board.Width; pixelX += 3)
        {
            double x = (pixelX - ox) / units;
            double y;
            try { y = function(x); }
            catch (ArithmeticException) { Flush(); continue; }
            double pixelY = oy - y * units;
            if (!double.IsFinite(pixelY) || pixelY < -1000 || pixelY > Board.Height + 1000)
            {
                Flush();
                continue;
            }
            if (points.Count > 0 && System.Math.Abs(pixelY - points[^1].Y) > Board.Height / 2)
                Flush(); // Do not join asymptotes across a vertical jump.
            points.Add(new Point(pixelX, pixelY));
        }
        Flush();
    }

    private void Plot_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        string expression = FunctionBox.Text.Trim();
        try { _ = ExpressionEvaluator.Compile(expression); }
        catch (FormatException exception)
        {
            MessageBox.Show(this, exception.Message, "Invalid function",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        _document.Geometry.Add(new GeometryItem
        {
            Kind = GeometryKind.Function, Expression = expression,
            Color = "#2563EB", Thickness = 2.8
        });
        RedrawGeometry();
        RecordChange();
    }

    private void ClearPlots_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        if (_document.Geometry.RemoveAll(g => g.Kind == GeometryKind.Function) == 0) return;
        RedrawGeometry();
        RecordChange();
    }

    private void Undo_Click(object sender, RoutedEventArgs e) => Undo();
    private void Redo_Click(object sender, RoutedEventArgs e) => Redo();

    private void Undo()
    {
        if (_undo.Count == 0) return;
        _redo.Push(Capture());
        Apply(_undo.Pop());
    }

    private void Redo()
    {
        if (_redo.Count == 0) return;
        _undo.Push(Capture());
        Apply(_redo.Pop());
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => SetZoom(_scale.ScaleX + 0.15);
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => SetZoom(_scale.ScaleX - 0.15);

    private void SetZoom(double factor)
    {
        factor = System.Math.Clamp(factor, 0.5, 2.5);
        _scale.ScaleX = factor;
        _scale.ScaleY = factor;
        _viewModel.ZoomText = $"{factor:P0}";
    }

    private void BoardScroller_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control) return;
        SetZoom(_scale.ScaleX + (e.Delta > 0 ? 0.1 : -0.1));
        e.Handled = true;
    }

    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control) return;
        switch (e.Key)
        {
            case Key.S:
                e.Handled = true;
                await Safely(async () => { await SaveCurrentAsync(); await RefreshListAsync(); });
                break;
            case Key.Z: e.Handled = true; Undo(); break;
            case Key.Y: e.Handled = true; Redo(); break;
        }
    }

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_closing || !_dirty) return;
        e.Cancel = true;
        await Safely(SaveCurrentAsync);
        if (_dirty) return; // Keep the window open if disk writing failed.
        _closing = true;
        Close();
    }

    private async Task Safely(Func<Task> action)
    {
        try { await action(); }
        catch (Exception exception)
        {
            _viewModel.StatusText = "Error: " + exception.Message;
            MessageBox.Show(this, exception.Message, "MathNote",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
