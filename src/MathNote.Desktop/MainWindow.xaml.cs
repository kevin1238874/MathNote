using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MathNote.Application;
using MathNote.Domain;
using MathNote.Infrastructure;
using MathNote.Ink;
using MathNote.Pdf;
using Microsoft.Win32;

namespace MathNote.Desktop;

/// <summary>
/// Continuous, offline, paginated ink notebook. Geometry interactions live in GeometryInteraction.cs.
/// One coordinate space spans all physical pages; existing ink.isf remains compatible.
/// </summary>
public partial class MainWindow : Window
{
    private enum ToolMode
    {
        Pen, Highlighter, Eraser, InkSelect, Move, Delete,
        Point, Segment, Line, Ray, Parallel, Perpendicular, Intersect,
        Polygon, Triangle, Circle, CircleThreePoints,
        Midpoint, Rectangle, Ellipse
    }

    private const double PageWidth = 920;
    private const double PageHeight = 1300;
    private const double PageGap = 24;
    private const int MaximumPages = 80;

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

    private sealed record CanvasSnapshot(
        byte[] Ink, List<GeometryPoint> Points, List<GeometryItem> Geometry,
        int PageCount, PaperStyle PaperStyle);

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
            if (_dirty && !_saving) await Safely(SaveCurrentAsync);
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
            if (package is null) throw new InvalidOperationException("Cannot open notebook.");
            LoadPackage(package);
            await RefreshListAsync();
        });

    private void LoadPackage(NotePackage package)
    {
        _restoring = true;
        try
        {
            _document = package.Document;
            _document.Points ??= new List<GeometryPoint>();
            _document.Geometry ??= new List<GeometryItem>();
            _document.PageCount = System.Math.Clamp(_document.PageCount, 1, MaximumPages);
            foreach (var item in _document.Geometry)
            {
                item.PointIds ??= new List<Guid>();
                item.Name ??= "";
                item.Color = string.IsNullOrWhiteSpace(item.Color) ? "#2563EB" : item.Color;
                item.FillColor = string.IsNullOrWhiteSpace(item.FillColor) ? item.Color : item.FillColor;
                item.Opacity = System.Math.Clamp(item.Opacity <= 0 ? 1 : item.Opacity, 0.1, 1);
                item.Thickness = System.Math.Clamp(item.Thickness <= 0 ? 2.5 : item.Thickness, 1, 8);
            }
            foreach (var point in _document.Points)
            {
                point.Parents ??= new List<Guid>();
                point.Color = string.IsNullOrWhiteSpace(point.Color) ? "#2563EB" : point.Color;
                point.Opacity = System.Math.Clamp(point.Opacity <= 0 ? 1 : point.Opacity, 0.1, 1);
                point.Size = System.Math.Clamp(point.Size <= 0 ? 10 : point.Size, 6, 18);
            }
            TitleBox.Text = _document.Title;
            var strokes = InkBinarySerializer.Deserialize(package.InkData);
            bool migrated = _document.LayoutVersion == 0;
            bool paperMigrated = _document.PaperStyleVersion < 2;
            if (paperMigrated)
            {
                _document.PaperStyleVersion = 2;
                _document.PaperStyle = PaperStyle.Ruled;
                _document.ShowGrid = true;
            }
            if (migrated)
            {
                // v0.1 used a 1600x1000 free canvas; scale its ink and geometry
                // into the first 920px-wide paper sheet. Preserve stroke metadata.
                var transform = new Matrix(0.55, 0, 0, 0.55, 16, 36);
                strokes.Transform(transform, true);
                foreach (var figure in _document.Geometry)
                {
                    if (figure.Kind == GeometryKind.Function)
                    {
                        // Old graphs were drawn across the entire viewport;
                        // convert each into an independent, editable graph card.
                        figure.X1 = 170;
                        figure.Y1 = 140;
                        figure.X2 = 520;
                        figure.Y2 = 350;
                    }
                    else
                    {
                        figure.X1 = figure.X1 * 0.55 + 16;
                        figure.Y1 = figure.Y1 * 0.55 + 36;
                        figure.X2 = figure.X2 * 0.55 + 16;
                        figure.Y2 = figure.Y2 * 0.55 + 36;
                    }
                }
                _document.LayoutVersion = 2;
                _document.PaperStyleVersion = 2;
                _document.PaperStyle = PaperStyle.Ruled;
                _document.ShowGrid = true;
                _document.PageCount = 1;
            }
            SetStrokes(strokes);
            _selectedPointId = null;
            _selectedItemId = null;
            _pendingPoints.Clear();
            _pendingItems.Clear();
            RenderNotebook();
            _undo.Clear();
            _redo.Clear();
            _lastSnapshot = Capture();
            _dirty = migrated || paperMigrated;
            if (_dirty) _revision++;
            SetTool(ToolMode.Pen);
            BoardScroller.ScrollToVerticalOffset(0);
            _viewModel.StatusText = migrated
                ? "Legacy v0.1 notebook migrated to page 1 • save is pending"
                : "Page 1 • scroll down for the next page • offline autosave";
        }
        finally { _restoring = false; }
    }

    private void SetStrokes(StrokeCollection collection)
    {
        Board.Strokes.StrokesChanged -= OnStrokesChanged;
        Board.Strokes = collection;
        Board.Strokes.StrokesChanged += OnStrokesChanged;
    }

    private CanvasSnapshot Capture() => new(
        InkBinarySerializer.Serialize(Board.Strokes),
        _document?.Points.Select(x => x.Copy()).ToList() ?? new(),
        _document?.Geometry.Select(x => x.Copy()).ToList() ?? new(),
        _document?.PageCount ?? 1,
        _document?.PaperStyle ?? PaperStyle.Plain);

    private void Apply(CanvasSnapshot snapshot)
    {
        if (_document is null) return;
        _restoring = true;
        try
        {
            SetStrokes(InkBinarySerializer.Deserialize(snapshot.Ink));
            _document.Points = snapshot.Points.Select(p => p.Copy()).ToList();
            _document.Geometry = snapshot.Geometry.Select(g => g.Copy()).ToList();
            _document.PageCount = snapshot.PageCount;
            _document.PaperStyle = snapshot.PaperStyle;
            _document.ShowGrid = snapshot.PaperStyle != PaperStyle.Plain;
            _pendingPoints.Clear();
            _pendingItems.Clear();
            _selectedItemId = null;
            _selectedPointId = null;
            RenderNotebook();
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
                var snapshots = _undo.ToArray();
                _undo.Clear();
                for (int i = 59; i >= 0; i--) _undo.Push(snapshots[i]);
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
        _viewModel.StatusText = "Changes pending • autosave every 20 seconds";
    }

    private async Task SaveCurrentAsync()
    {
        if (_document is null || !_dirty || _saving) return;
        _saving = true;
        int version = _revision;
        try
        {
            _document.Title = string.IsNullOrWhiteSpace(TitleBox.Text)
                ? "Untitled notebook" : TitleBox.Text.Trim();
            _document.UpdatedUtc = DateTimeOffset.UtcNow;
            await _notes.SaveAsync(new NotePackage(
                _document, InkBinarySerializer.Serialize(Board.Strokes)));
            _dirty = _revision != version;
            _viewModel.StatusText = _dirty ? "More changes to save" : "Saved locally";
        }
        finally { _saving = false; }
    }

    private async Task RefreshListAsync()
    {
        var selected = _document?.Id;
        var notes = await _notes.ListAsync();
        _suppressList = true;
        try
        {
            _viewModel.Notes.Clear();
            foreach (var note in notes) _viewModel.Notes.Add(note);
            NoteList.SelectedItem = _viewModel.Notes.FirstOrDefault(x => x.Id == selected);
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
            var opened = await _notes.OpenAsync(summary.Id);
            if (opened is null) throw new FileNotFoundException("Notebook missing.");
            LoadPackage(opened);
        });
    }

    private void TitleBox_TextChanged(object sender, TextChangedEventArgs e) => MarkDirty();

    private async void New_Click(object sender, RoutedEventArgs e) =>
        await Safely(async () =>
        {
            await SaveCurrentAsync();
            LoadPackage(await _notes.CreateAsync());
            await RefreshListAsync();
        });

    private async void Save_Click(object sender, RoutedEventArgs e) =>
        await Safely(async () => { await SaveCurrentAsync(); await RefreshListAsync(); });

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        if (MessageBox.Show(this, $"Delete '{_document.Title}' and its local backups?",
                "Delete notebook", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        await Safely(async () =>
        {
            await _notes.DeleteAsync(_document.Id);
            var existing = await _notes.ListAsync();
            var opened = existing.Count > 0
                ? await _notes.OpenAsync(existing[0].Id)
                : await _notes.CreateAsync();
            if (opened is null) throw new FileNotFoundException("Cannot load notebook.");
            LoadPackage(opened);
            await RefreshListAsync();
        });
    }

    private async void Import_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "MathNote notebook (*.mathnote)|*.mathnote",
            Title = "Import notebook"
        };
        if (dialog.ShowDialog(this) != true) return;
        await Safely(async () =>
        {
            await SaveCurrentAsync();
            LoadPackage(await _notes.ImportAsync(dialog.FileName));
            await RefreshListAsync();
        });
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        var dialog = new SaveFileDialog
        {
            Filter = "MathNote notebook (*.mathnote)|*.mathnote",
            FileName = SafeFileName(_document.Title) + ".mathnote"
        };
        if (dialog.ShowDialog(this) != true) return;
        await Safely(async () =>
        {
            await SaveCurrentAsync();
            await _notes.ExportAsync(_document.Id, dialog.FileName);
            _viewModel.StatusText = "Editable notebook exported";
        });
    }

    private async void Pdf_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        var dialog = new SaveFileDialog
        {
            Filter = "PDF document (*.pdf)|*.pdf",
            FileName = SafeFileName(_document.Title) + ".pdf"
        };
        if (dialog.ShowDialog(this) != true) return;
        await Safely(async () =>
        {
            await SaveCurrentAsync();
            Board.UpdateLayout();
            var pages = new List<BitmapSource>();
            for (int p = 0; p < _document.PageCount; p++)
            {
                // Draw only this physical page, not the gaps between note pages.
                double top = p * (PageHeight + PageGap);
                var visual = new DrawingVisual();
                using (var context = visual.RenderOpen())
                {
                    var brush = new VisualBrush(Board)
                    {
                        ViewboxUnits = BrushMappingMode.Absolute,
                        Viewbox = new Rect(0, top, PageWidth, PageHeight),
                        ViewportUnits = BrushMappingMode.Absolute,
                        Viewport = new Rect(0, 0, PageWidth, PageHeight),
                        Stretch = Stretch.Fill
                    };
                    context.DrawRectangle(brush, null, new Rect(0, 0, PageWidth, PageHeight));
                }
                var image = new RenderTargetBitmap((int)PageWidth, (int)PageHeight,
                    96, 96, PixelFormats.Pbgra32);
                image.Render(visual);
                pages.Add(image);
            }
            PdfPageExporter.ExportPages(pages, dialog.FileName);
            _viewModel.StatusText = $"Exported {_document.PageCount} PDF page(s)";
        });
    }

    private static string SafeFileName(string title)
    {
        string value = string.Join("_", title.Split(Path.GetInvalidFileNameChars()));
        return string.IsNullOrWhiteSpace(value) ? "Notebook" : value;
    }

    private void Tool_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string name } && Enum.TryParse<ToolMode>(name, out var tool))
            SetTool(tool);
    }

    private void ToolGroup_MouseEnter(object sender, MouseEventArgs e) => OpenGroupMenu(sender);

    private void ToolGroup_Click(object sender, RoutedEventArgs e) => OpenGroupMenu(sender);

    private static void OpenGroupMenu(object sender)
    {
        if (sender is not Button { ContextMenu: { } menu } button) return;
        if (menu.IsOpen) return;
        button.Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (menu.IsOpen) return;
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        });
    }

    private bool _sidebarVisible = true;

    private void SidebarToggle_Click(object sender, RoutedEventArgs e)
    {
        _sidebarVisible = !_sidebarVisible;
        SidebarColumn.Width = _sidebarVisible ? new GridLength(228) : new GridLength(0);
    }

    private void SetTool(ToolMode tool)
    {
        _tool = tool;
        _pendingPoints.Clear();
        _pendingItems.Clear();
        Board.EditingMode = tool switch
        {
            ToolMode.Pen or ToolMode.Highlighter => InkCanvasEditingMode.Ink,
            ToolMode.Eraser => InkCanvasEditingMode.EraseByPoint,
            ToolMode.InkSelect => InkCanvasEditingMode.Select,
            _ => InkCanvasEditingMode.None
        };
        Board.Cursor = tool is ToolMode.Pen or ToolMode.Highlighter ? Cursors.Pen :
                       tool is ToolMode.Eraser ? Cursors.Cross : Cursors.Arrow;
        ApplyInkStyle();
        UpdateToolGroupState();
        if (_document is not null)
            _viewModel.StatusText = tool switch
            {
                ToolMode.Move => "Move: drag a named point or figure; click to select",
                ToolMode.Delete => "Delete: click a point or figure (linked geometry is also removed)",
                ToolMode.Triangle => "Triangle: click three vertices (existing points snap)",
                ToolMode.Polygon => "Polygon: click vertices, then click the first point again to close",
                ToolMode.Circle => "Circle: select center, then a point on the circumference",
                ToolMode.CircleThreePoints => "Circle through 3 points: select three non-collinear points",
                ToolMode.Midpoint => "Center: click two points, a polygon, or a circle",
                ToolMode.Line => "Line: select two points; the line extends across the page",
                ToolMode.Ray => "Ray: select its endpoint, then a point that sets the direction",
                ToolMode.Intersect => "Intersection: select two lines, rays or segments",
                ToolMode.Parallel => "Parallel: select a line, then a point",
                ToolMode.Perpendicular => "Perpendicular: select a line, then a point",
                _ => $"Tool: {tool}"
            };
    }

    private void UpdateToolGroupState()
    {
        var active = (Brush)new SolidColorBrush(Color.FromRgb(219, 234, 254));
        var idle = Brushes.White;
        SelectGroupButton.Background = _tool is ToolMode.Move or ToolMode.Delete ? active : idle;
        InkGroupButton.Background = _tool is ToolMode.Pen or ToolMode.Highlighter or
            ToolMode.Eraser or ToolMode.InkSelect ? active : idle;
        PointGroupButton.Background = _tool is ToolMode.Point or ToolMode.Midpoint or ToolMode.Intersect ? active : idle;
        LineGroupButton.Background = _tool is ToolMode.Segment or ToolMode.Line or ToolMode.Ray or
            ToolMode.Parallel or ToolMode.Perpendicular ? active : idle;
        ShapeGroupButton.Background = _tool is ToolMode.Polygon or ToolMode.Triangle or
            ToolMode.Circle or ToolMode.CircleThreePoints or ToolMode.Rectangle or
            ToolMode.Ellipse ? active : idle;
    }

    private void ApplyInkStyle()
    {
        var attrs = Board.DefaultDrawingAttributes.Clone();
        bool highlighter = _tool == ToolMode.Highlighter;
        attrs.Color = highlighter ? Colors.Yellow : _penColor;
        attrs.IsHighlighter = highlighter;
        attrs.Width = highlighter ? 16 : 2.8;
        attrs.Height = highlighter ? 16 : 2.8;
        attrs.FitToCurve = true;
        Board.DefaultDrawingAttributes = attrs;
    }

    private void PaperStyle_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || sender is not FrameworkElement { Tag: string name } ||
            !Enum.TryParse<PaperStyle>(name, out var style)) return;
        _document.PaperStyle = style;
        _document.PaperStyleVersion = 2;
        _document.ShowGrid = style != PaperStyle.Plain;
        RenderNotebook();
        RecordChange();
        _viewModel.StatusText = $"Paper: {style}";
    }

    private void Color_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string value })
        {
            _penColor = (Color)ColorConverter.ConvertFromString(value);
            ApplyInkStyle();
        }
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

    private void SetZoom(double value)
    {
        value = System.Math.Clamp(value, 0.5, 2.5);
        _scale.ScaleX = value;
        _scale.ScaleY = value;
        _viewModel.ZoomText = $"{value:P0}";
    }

    private void BoardScroller_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control) return;
        SetZoom(_scale.ScaleX + (e.Delta > 0 ? 0.1 : -0.1));
        e.Handled = true;
    }

    private void BoardScroller_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_restoring || _document is null || e.ViewportHeight <= 0) return;
        if (e.VerticalOffset + e.ViewportHeight < e.ExtentHeight - 90) return;
        if (_document.PageCount >= MaximumPages) return;
        _document.PageCount++;
        RenderNotebook();
        RecordChange();
        _viewModel.StatusText = $"Page {_document.PageCount} created automatically";
    }

    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            _pendingPoints.Clear();
            _pendingItems.Clear();
            _selectedItemId = null;
            _selectedPointId = null;
            RenderNotebook();
            return;
        }
        if (e.Key == Key.Delete && Keyboard.FocusedElement is not TextBoxBase)
        {
            DeleteSelectedFigure();
            return;
        }
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control) return;
        if (e.Key == Key.S)
        {
            e.Handled = true;
            await Safely(async () => { await SaveCurrentAsync(); await RefreshListAsync(); });
        }
        else if (Keyboard.FocusedElement is not TextBoxBase)
        {
            if (e.Key == Key.Z) { Undo(); e.Handled = true; }
            if (e.Key == Key.Y) { Redo(); e.Handled = true; }
        }
    }

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_closing || !_dirty) return;
        e.Cancel = true;
        await Safely(SaveCurrentAsync);
        if (_dirty) return;
        _closing = true;
        Close();
    }

    private async Task Safely(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex)
        {
            _viewModel.StatusText = "Error: " + ex.Message;
            MessageBox.Show(this, ex.Message, "MathNote", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
