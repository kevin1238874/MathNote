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
    private const double PageWidth = 920;
    private const double PageHeight = 1300;
    private const double PageGap = 24;
    private const int MaximumPages = 80;

    private readonly NoteService _notes = new(new LocalNoteStore());
    private readonly MainViewModel _viewModel = new();
    private readonly DispatcherTimer _autosave = new() { Interval = TimeSpan.FromSeconds(20) };
    private readonly DispatcherTimer _groupHoverTimer = new() { Interval = TimeSpan.FromMilliseconds(380) };
    private readonly DispatcherTimer _animationTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly ScaleTransform _scale = new(1, 1);
    private readonly Stack<CanvasSnapshot> _undo = new();
    private readonly Stack<CanvasSnapshot> _redo = new();

    private NoteDocument? _document;
    private CanvasSnapshot? _lastSnapshot;
    private ToolMode _tool = ToolMode.Move;
    private ToolMode _moveGroupTool = ToolMode.Move;
    private ToolMode _pointGroupTool = ToolMode.Point;
    private ToolMode _lineGroupTool = ToolMode.Line;
    private ToolMode _relationGroupTool = ToolMode.Perpendicular;
    private ToolMode _polygonGroupTool = ToolMode.Polygon;
    private ToolMode _circleGroupTool = ToolMode.Circle;
    private ToolMode _conicGroupTool = ToolMode.Ellipse;
    private ToolMode _measureGroupTool = ToolMode.Angle;
    private ToolMode _transformGroupTool = ToolMode.ReflectLine;
    private ToolMode _viewGroupTool = ToolMode.Pan;
    private Color _penColor = Color.FromRgb(31, 41, 55);
    private bool _restoring;
    private bool _suppressList;
    private bool _suppressObjectList;
    private bool _dirty;
    private bool _saving;
    private bool _closing;
    private bool _autoPageAppendArmed = true;
    private double _lastBoardVerticalOffset;
    private int _revision;
    private Button? _hoverGroupButton;

    private sealed record CanvasSnapshot(byte[] Ink, GeometryDocumentState Document);

    public MainWindow()
    {
        App.TraceStartup("MainWindow constructor begin");
        InitializeComponent();
        App.TraceStartup("InitializeComponent complete");
        DataContext = _viewModel;
        Board.LayoutTransform = _scale;
        Board.Strokes.StrokesChanged += OnStrokesChanged;
        Board.SelectionMoved += (_, _) => RecordChange();
        Board.SelectionResized += (_, _) => RecordChange();
        _autosave.Tick += async (_, _) =>
        {
            if (_dirty && !_saving) await Safely(SaveCurrentAsync);
        };
        _groupHoverTimer.Tick += (_, _) =>
        {
            _groupHoverTimer.Stop();
            if (_hoverGroupButton?.IsMouseOver == true) OpenGroupMenu(_hoverGroupButton);
        };
        _animationTimer.Tick += (_, _) => AdvanceGeometryAnimation();
        _animationTimer.Start();
        SetTool(ToolMode.Move);
        _autosave.Start();
        App.TraceStartup("MainWindow constructor complete");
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
            _document.Graphs ??= new List<GraphWidget>();
            _document.ThreeDWorkspaces ??= new List<ThreeDWidget>();
            _document.StatisticsWorkspaces ??= new List<StatisticsWidget>();
            _document.CasCells ??= new List<CasCell>();
            _document.Groups ??= new List<MathNote.Domain.GeometryGroup>();
            foreach (var graph in _document.Graphs)
            {
                graph.Expressions ??= new List<GraphExpression>();
                graph.Sliders ??= new List<GraphSlider>();
                graph.Analysis ??= new List<GraphAnalysisObject>();
                graph.Width = System.Math.Clamp(graph.Width <= 0 ? 620 : graph.Width, 320, PageWidth);
                graph.Height = System.Math.Clamp(graph.Height <= 0 ? 420 : graph.Height, 240, 900);
                if (!(graph.XMax > graph.XMin)) { graph.XMin = -10; graph.XMax = 10; }
                if (!(graph.YMax > graph.YMin)) { graph.YMin = -7; graph.YMax = 7; }
            }
            foreach (var widget in _document.ThreeDWorkspaces)
            {
                widget.Objects ??= new List<ThreeDObject>();
                widget.Name = string.IsNullOrWhiteSpace(widget.Name) ? "3D View" : widget.Name;
                widget.Width = System.Math.Clamp(widget.Width <= 0 ? 620 : widget.Width, 320, PageWidth);
                widget.Height = System.Math.Clamp(widget.Height <= 0 ? 430 : widget.Height, 240, 900);
                widget.Zoom = System.Math.Clamp(!double.IsFinite(widget.Zoom) || widget.Zoom <= 0 ? 46 : widget.Zoom, 8, 180);
                widget.Yaw = double.IsFinite(widget.Yaw) ? widget.Yaw : -35;
                widget.Pitch = double.IsFinite(widget.Pitch) ? System.Math.Clamp(widget.Pitch, -89, 89) : 24;
                foreach (var item in widget.Objects)
                {
                    item.Name = string.IsNullOrWhiteSpace(item.Name) ? item.Kind.ToString() : item.Name;
                    item.Color = string.IsNullOrWhiteSpace(item.Color) ? "#4F46E5" : item.Color;
                    item.Expression ??= "sin(x)*cos(y)";
                }
            }
            foreach (var widget in _document.StatisticsWorkspaces)
            {
                widget.Name = string.IsNullOrWhiteSpace(widget.Name) ? "Statistics" : widget.Name;
                widget.Data ??= "1, 2, 2, 3, 4, 5";
                widget.Width = System.Math.Clamp(widget.Width <= 0 ? 600 : widget.Width, 320, PageWidth);
                widget.Height = System.Math.Clamp(widget.Height <= 0 ? 390 : widget.Height, 240, 900);
            }
            foreach (var cell in _document.CasCells)
            {
                cell.Operation ??= "CAS"; cell.Input ??= ""; cell.Output ??= ""; cell.Latex ??= "";
            }
            _document.PageCount = System.Math.Clamp(_document.PageCount, 1, MaximumPages);
            bool pointStylesMigrated = false;
            foreach (var item in _document.Geometry)
            {
                item.PointIds ??= new List<Guid>();
                item.Trace ??= new List<GeometryTracePoint>();
                item.Name ??= "";
                item.Color = string.IsNullOrWhiteSpace(item.Color) ? "#2563EB" : item.Color;
                item.FillColor = string.IsNullOrWhiteSpace(item.FillColor) ? item.Color : item.FillColor;
                item.Opacity = System.Math.Clamp(item.Opacity <= 0 ? 1 : item.Opacity, 0.1, 1);
                item.Thickness = System.Math.Clamp(item.Thickness <= 0 ? 2.5 : item.Thickness, 1, 8);
            }
            foreach (var point in _document.Points)
            {
                point.Parents ??= new List<Guid>();
                point.Trace ??= new List<GeometryTracePoint>();
                point.Color = string.IsNullOrWhiteSpace(point.Color) ? "#2563EB" : point.Color;
                string semanticColor = GeometryConstructionService.DefaultPointColor(point.Kind);
                if (point.Kind != GeometryPointKind.Free &&
                    string.Equals(point.Color, GeometryConstructionService.FreePointColor,
                        StringComparison.OrdinalIgnoreCase))
                {
                    point.Color = semanticColor;
                    pointStylesMigrated = true;
                }
                point.Opacity = System.Math.Clamp(point.Opacity <= 0 ? 1 : point.Opacity, 0.1, 1);
                point.Size = System.Math.Clamp(point.Size <= 0 ? 10 : point.Size, 6, 18);
                if (point.Kind is GeometryPointKind.ParallelHelper or
                    GeometryPointKind.PerpendicularHelper or GeometryPointKind.AngleBisectorHelper)
                    point.IsVisible = false;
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
            bool polygonEdgesMigrated =
                new GeometryConstructionService(_document).EnsurePolygonEdges() > 0;
            SetStrokes(strokes);
            ClearGeometrySelection();
            _selectedThreeDId = null;
            _selectedStatisticsId = null;
            _pendingPoints.Clear();
            _pendingItems.Clear();
            _transformSourcePointId = null;
            _transformSourceItemId = null;
            RenderNotebook();
            RefreshObjectList();
            _undo.Clear();
            _redo.Clear();
            _lastSnapshot = Capture();
            _dirty = migrated || paperMigrated || polygonEdgesMigrated || pointStylesMigrated;
            if (_dirty) _revision++;
            SetTool(ToolMode.Move);
            BoardScroller.ScrollToVerticalOffset(0);
            _lastBoardVerticalOffset = 0;
            _autoPageAppendArmed = true;
            _viewModel.StatusText = migrated
                ? "Legacy v0.1 notebook migrated to page 1 • save is pending"
                : polygonEdgesMigrated
                    ? "Polygon sides upgraded to selectable objects • save is pending"
                    : pointStylesMigrated
                        ? "Point roles upgraded to semantic colors • save is pending"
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
        GeometryDocumentState.Capture(_document ?? throw new InvalidOperationException("No notebook is open.")));

    private void Apply(CanvasSnapshot snapshot)
    {
        if (_document is null) return;
        _restoring = true;
        try
        {
            SetStrokes(InkBinarySerializer.Deserialize(snapshot.Ink));
            snapshot.Document.Restore(_document);
            TitleBox.Text = _document.Title;
            _pendingPoints.Clear();
            _pendingItems.Clear();
            ClearGeometrySelection();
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
        RefreshObjectList();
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

    private void TitleBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_restoring || _document is null) return;
        _document.Title = TitleBox.Text;
        MarkDirty();
    }

    private void TitleBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_restoring || _document is null || _lastSnapshot is null) return;
        if (!string.Equals(_lastSnapshot.Document.Title, _document.Title, StringComparison.Ordinal))
            RecordChange();
    }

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

    private void ExportPagePng_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        int page = CurrentPageIndex();
        var dialog = new SaveFileDialog
        {
            Filter = "PNG image (*.png)|*.png",
            FileName = $"{SafeFileName(_document.Title)}-page-{page + 1}.png"
        };
        if (dialog.ShowDialog(this) != true) return;
        Board.UpdateLayout();
        double top = PageTop(page);
        var visual = new DrawingVisual();
        using (DrawingContext context = visual.RenderOpen())
        {
            var brush = new VisualBrush(Board)
            {
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, top, PageWidth, PageHeight),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewport = new Rect(0, 0, PageWidth, PageHeight), Stretch = Stretch.Fill
            };
            context.DrawRectangle(brush, null, new Rect(0, 0, PageWidth, PageHeight));
        }
        var bitmap = new RenderTargetBitmap((int)PageWidth, (int)PageHeight, 144, 144, PixelFormats.Pbgra32);
        bitmap.Render(visual); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(dialog.FileName); encoder.Save(stream);
        _viewModel.StatusText = $"Page {page + 1} exported as PNG";
    }

    private static string SafeFileName(string title)
    {
        string value = string.Join("_", title.Split(Path.GetInvalidFileNameChars()));
        return string.IsNullOrWhiteSpace(value) ? "Notebook" : value;
    }

    private void Tool_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string name } && Enum.TryParse<ToolMode>(name, out var tool))
        {
            SetTool(tool);
        }
    }

    private void ToolGroup_MouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is not Button button) return;
        _hoverGroupButton = button;
        _groupHoverTimer.Stop();
        _groupHoverTimer.Start();
    }

    private void ToolGroup_Click(object sender, RoutedEventArgs e)
    {
        _groupHoverTimer.Stop();
        ToolMode? tool = sender switch
        {
            // A main toolbar click activates the first item and also exposes the
            // alternatives, matching the compact GeoGebra-style workflow.
            Button button when ReferenceEquals(button, MoveGroupButton) => ToolMode.Move,
            Button button when ReferenceEquals(button, PointGroupButton) => ToolMode.Point,
            Button button when ReferenceEquals(button, LineGroupButton) => ToolMode.Line,
            Button button when ReferenceEquals(button, RelationGroupButton) => ToolMode.Perpendicular,
            Button button when ReferenceEquals(button, PolygonGroupButton) => ToolMode.Polygon,
            Button button when ReferenceEquals(button, CircleGroupButton) => ToolMode.Circle,
            Button button when ReferenceEquals(button, ConicGroupButton) => ToolMode.Ellipse,
            Button button when ReferenceEquals(button, MeasureGroupButton) => ToolMode.Angle,
            Button button when ReferenceEquals(button, TransformGroupButton) => ToolMode.ReflectLine,
            Button button when ReferenceEquals(button, ViewGroupButton) => ToolMode.Pan,
            _ => null
        };
        if (tool is ToolMode selected) SetTool(selected);
        OpenGroupMenu(sender);
    }

    private void RememberGroupTool(ToolMode tool)
    {
        if (tool is ToolMode.Move or ToolMode.Pen or ToolMode.Highlighter or ToolMode.Eraser or
            ToolMode.InkSelect or ToolMode.Delete) _moveGroupTool = tool;
        else if (tool is ToolMode.Point or ToolMode.PointOnObject or ToolMode.AttachDetach or
                 ToolMode.Midpoint or ToolMode.Intersect)
            _pointGroupTool = tool;
        else if (tool is ToolMode.Line or ToolMode.Segment or ToolMode.SegmentLength or
                 ToolMode.Ray or ToolMode.Polyline or ToolMode.Vector or ToolMode.VectorFromPoint)
            _lineGroupTool = tool;
        else if (tool is ToolMode.Perpendicular or ToolMode.Parallel or
                 ToolMode.PerpendicularBisector or ToolMode.AngleBisector or ToolMode.Tangent or
                 ToolMode.Polar or ToolMode.BestFit or ToolMode.Locus)
            _relationGroupTool = tool;
        else if (tool is ToolMode.Polygon or ToolMode.RegularPolygon or ToolMode.RigidPolygon or
                 ToolMode.Triangle or ToolMode.Rectangle or ToolMode.Square)
            _polygonGroupTool = tool;
        else if (tool is ToolMode.Circle or ToolMode.CircleRadius or ToolMode.Compass or ToolMode.CircleThreePoints or
                 ToolMode.Semicircle or ToolMode.CircularArc or ToolMode.CircumcircularArc or
                 ToolMode.CircularSector or ToolMode.CircumcircularSector)
            _circleGroupTool = tool;
        else if (tool is ToolMode.Ellipse or ToolMode.Hyperbola or ToolMode.Parabola or ToolMode.ConicFivePoints)
            _conicGroupTool = tool;
        else if (tool is ToolMode.Angle or ToolMode.AngleGivenSize or ToolMode.Distance or ToolMode.Area or
                 ToolMode.Perimeter or ToolMode.Slope or ToolMode.Radius or ToolMode.Circumference)
            _measureGroupTool = tool;
        else if (tool is ToolMode.ReflectLine or ToolMode.ReflectPoint or ToolMode.ReflectCircle or ToolMode.RotatePoint or
                 ToolMode.TranslateVector or ToolMode.DilatePoint)
            _transformGroupTool = tool;
        else if (tool is ToolMode.Pan or ToolMode.ShowHideObject or ToolMode.ShowHideLabel or
                 ToolMode.CopyVisualStyle or ToolMode.ViewDelete)
            _viewGroupTool = tool;
        UpdateToolGroupCaptions();
    }

    private void UpdateToolGroupCaptions()
    {
        SetGroupIcon(MoveGroupButton, _moveGroupTool);
        SetGroupIcon(PointGroupButton, _pointGroupTool);
        SetGroupIcon(LineGroupButton, _lineGroupTool);
        SetGroupIcon(RelationGroupButton, _relationGroupTool);
        SetGroupIcon(PolygonGroupButton, _polygonGroupTool);
        SetGroupIcon(CircleGroupButton, _circleGroupTool);
        SetGroupIcon(ConicGroupButton, _conicGroupTool);
        SetGroupIcon(MeasureGroupButton, _measureGroupTool);
        SetGroupIcon(TransformGroupButton, _transformGroupTool);
        SetGroupIcon(ViewGroupButton, _viewGroupTool);
    }

    private static void SetGroupIcon(Button button, ToolMode tool)
    {
        button.Content = ToolbarIconCatalog.Create(tool, 28);
        button.ToolTip = tool.ToString().Replace("ThreePoints", " through 3 points");
    }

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
        SidebarColumn.Width = _sidebarVisible ? new GridLength(248) : new GridLength(0);
    }

    private void MinimizeWindow_Click(object sender, RoutedEventArgs e) =>
        SystemCommands.MinimizeWindow(this);

    private void MaximizeRestoreWindow_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
            SystemCommands.RestoreWindow(this);
        else
            SystemCommands.MaximizeWindow(this);
    }

    private void CloseWindow_Click(object sender, RoutedEventArgs e) =>
        SystemCommands.CloseWindow(this);

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (MaximizeRestoreButton is null) return;
        bool maximized = WindowState == WindowState.Maximized;
        MaximizeRestoreButton.Content = ToolbarIconCatalog.Create(maximized ? "restore" : "maximize", 18);
        MaximizeRestoreButton.ToolTip = maximized ? "Restore down" : "Maximize";
    }

    private void SetTool(ToolMode tool)
    {
        if (_graphEditMode) CloseGraphEditor(false);
        _selectedGraphId = null;
        _tool = tool;
        _stylusEraseButtonDown = false;
        ClearGeometrySelection();
        PropertiesPanel.Visibility = Visibility.Collapsed;
        RememberGroupTool(tool);
        _pendingPoints.Clear();
        _pendingItems.Clear();
        _transformSourcePointId = null;
        _transformSourceItemId = null;
        _visualStyleSourcePointId = null;
        _visualStyleSourceItemId = null;
        _marqueeSelecting = false;
        _marqueeVisual = null;
        _isPanning = false;
        Board.EditingMode = tool switch
        {
            ToolMode.Pen or ToolMode.Highlighter => InkCanvasEditingMode.Ink,
            ToolMode.Eraser => InkCanvasEditingMode.EraseByStroke,
            ToolMode.InkSelect => InkCanvasEditingMode.Select,
            _ => InkCanvasEditingMode.None
        };
        Board.Cursor = tool is ToolMode.Pen or ToolMode.Highlighter ? Cursors.Pen :
                       tool is ToolMode.Eraser ? Cursors.Cross :
                       tool is ToolMode.Pan ? Cursors.SizeAll : Cursors.Arrow;
        ApplyInkStyle();
        UpdateToolGroupState();
        UpdateToolHint(tool);
        if (_document is not null)
            _viewModel.StatusText = tool switch
            {
                ToolMode.Move => "Move: drag a named point or figure; right-drag empty paper to box-select",
                ToolMode.Delete => "Delete: click a point or figure (linked geometry is also removed)",
                ToolMode.ViewDelete => "Delete: click a point or figure (linked geometry is also removed)",
                ToolMode.Triangle => "Triangle: click three vertices (existing points snap)",
                ToolMode.Polygon => "Polygon: click vertices, then click the first point again to close",
                ToolMode.Circle => "Circle: select center, then a point on the circumference",
                ToolMode.CircleThreePoints => "Circle through 3 points: select three non-collinear points",
                ToolMode.Compass => "Compass: select a segment, circle, or two points to copy a radius",
                ToolMode.Midpoint => "Center: click two points, a polygon, or a circle",
                ToolMode.PointOnObject => "Point on object: click a line, segment, ray, or circle",
                ToolMode.AttachDetach => "Attach/detach: select a point, then an object",
                ToolMode.Line => "Line: select two points; the line extends across the page",
                ToolMode.Ray => "Ray: select its endpoint, then a point that sets the direction",
                ToolMode.Intersect => "Intersection: click near a crossing, or select two lines/circles",
                ToolMode.Parallel => "Parallel: select a point and a line in either order",
                ToolMode.Perpendicular => "Perpendicular: select a point and a line in either order",
                ToolMode.PerpendicularBisector => "Perpendicular bisector: select two points or a segment",
                ToolMode.AngleBisector => "Angle bisector: select three points; the second is the vertex",
                ToolMode.ReflectLine => "Reflect: select an object, then the mirror line",
                ToolMode.ReflectPoint => "Reflect: select an object, then the centre point",
                ToolMode.RotatePoint => "Rotate: select an object, then the centre point",
                ToolMode.TranslateVector => "Translate: select an object, then a vector",
                ToolMode.DilatePoint => "Dilate: select an object, then the centre point",
                ToolMode.Pan => "Move notebook view: drag the page",
                ToolMode.ShowHideObject => "Show / hide object: click any normal or ghosted object to toggle it",
                ToolMode.ShowHideLabel => "Show / hide label: click an object",
                ToolMode.CopyVisualStyle => "Copy visual style: select a source, then target objects",
                _ => $"Tool: {tool}"
            };
        if (_document is not null) RenderNotebook();
    }

    private void UpdateToolHint(ToolMode tool)
    {
        (string title, string body) = tool switch
        {
            ToolMode.Move => ("Select", "Click or drag an object. Ctrl/Shift-click builds a group; right-drag empty paper to box-select; right-click an object for actions."),
            ToolMode.Delete => ("Delete", "Click a point or object to remove it and dependent objects."),
            ToolMode.ViewDelete => ("Delete", "Click a point or object to remove it and dependent objects."),
            ToolMode.Pen => ("Pen", "Write freely. Flip the pen to its eraser end to erase ink or geometry."),
            ToolMode.Highlighter => ("Highlighter", "Drag across the page to highlight."),
            ToolMode.Eraser => ("Eraser", "Touch a continuous ink stroke to remove the whole stroke, or drag across geometry to delete objects."),
            ToolMode.InkSelect => ("Select ink", "Drag a selection around handwritten strokes."),
            ToolMode.Point => ("Point", "Select a position to create a point."),
            ToolMode.PointOnObject => ("Point on object", "Select a line, segment, ray, or circle."),
            ToolMode.AttachDetach => ("Attach / detach point", "Select a point, then an object. Select an attached point to detach it."),
            ToolMode.Midpoint => ("Midpoint or centre", "Select two points, a segment, a polygon edge, polygon interior, or a circle."),
            ToolMode.Intersect => ("Intersect", "Select two lines, rays, or segments."),
            ToolMode.Segment => ("Segment", "Select two points."),
            ToolMode.SegmentLength => ("Segment with given length", "Select the start point, then enter a length."),
            ToolMode.Line => ("Line", "Select two points."),
            ToolMode.Ray => ("Ray", "Select its endpoint, then a direction point."),
            ToolMode.Polyline => ("Polyline", "Select vertices; double-click to finish."),
            ToolMode.Vector => ("Vector", "Select its start and end points."),
            ToolMode.VectorFromPoint => ("Vector from point", "Select the new start point, then an existing vector."),
            ToolMode.Parallel => ("Parallel line", "Select a point and a line, ray, or segment in either order."),
            ToolMode.Perpendicular => ("Perpendicular line", "Select a point and a line, ray, or segment in either order."),
            ToolMode.PerpendicularBisector => ("Perpendicular bisector", "Select two points or one segment."),
            ToolMode.AngleBisector => ("Angle bisector", "Select three points; the second point is the vertex."),
            ToolMode.Tangent => ("Tangents", "Select a point and a circle in either order."),
            ToolMode.Polar => ("Polar or diameter line", "Select a point and a circle in either order."),
            ToolMode.BestFit => ("Best fit line", "Select at least two points; double-click the last point to finish."),
            ToolMode.Locus => ("Locus / trace", "Select a dependent point or object to toggle its movement trace."),
            ToolMode.Polygon => ("Polygon", "Select vertices, then select the first point again to close."),
            ToolMode.RegularPolygon => ("Regular polygon", "Select two adjacent vertices, then enter the number of sides."),
            ToolMode.RigidPolygon => ("Rigid polygon", "Select vertices, then select the first point again. Its shape stays rigid while moving."),
            ToolMode.Square => ("Square", "Select two adjacent vertices."),
            ToolMode.Circle => ("Circle", "Select the centre, then a point on the circle."),
            ToolMode.CircleThreePoints => ("Circle through 3 points", "Select three non-collinear points."),
            ToolMode.CircleRadius => ("Circle: centre and radius", "Select the centre, then enter a radius."),
            ToolMode.Compass => ("Compass", "Select a segment, circle, or two radius points; then select the new centre."),
            ToolMode.Semicircle => ("Semicircle", "Select the two endpoints of its diameter."),
            ToolMode.CircularArc => ("Circular arc", "Select centre, start point, and end point."),
            ToolMode.CircumcircularArc => ("Circumcircular arc", "Select three points on the arc."),
            ToolMode.CircularSector => ("Circular sector", "Select centre, start point, and end point."),
            ToolMode.CircumcircularSector => ("Circumcircular sector", "Select three points on the arc."),
            ToolMode.Rectangle => ("Rectangle", "Select two opposite corners."),
            ToolMode.Ellipse => ("Ellipse", "Select two foci, then a point on the ellipse."),
            ToolMode.Hyperbola => ("Hyperbola", "Select two foci, then a point on the hyperbola."),
            ToolMode.Parabola => ("Parabola", "Select a focus, then two points defining the directrix."),
            ToolMode.ConicFivePoints => ("Conic through five points", "Select five distinct points."),
            ToolMode.Angle => ("Angle", "Select three points; the second point is the vertex."),
            ToolMode.AngleGivenSize => ("Angle with given size", "Select an arm point and the vertex, then enter an angle."),
            ToolMode.Distance => ("Distance or length", "Select a segment, line, ray, polygon, or circle."),
            ToolMode.Area => ("Area", "Select a polygon or circle."),
            ToolMode.Perimeter => ("Perimeter", "Select a polygon."),
            ToolMode.Slope => ("Slope", "Select a line, ray, or segment."),
            ToolMode.Radius => ("Radius", "Select a circle."),
            ToolMode.Circumference => ("Circumference", "Select a circle."),
            ToolMode.ReflectLine => ("Reflect object in line", "Select an object, then select the mirror line."),
            ToolMode.ReflectPoint => ("Reflect object in point", "Select an object, then select the centre of reflection."),
            ToolMode.ReflectCircle => ("Invert in circle", "Select an object, then select the inversion circle."),
            ToolMode.RotatePoint => ("Rotate around point", "Select an object and centre, then enter the rotation angle."),
            ToolMode.TranslateVector => ("Translate by vector", "Select an object, then select a vector."),
            ToolMode.DilatePoint => ("Enlarge from point", "Select an object and centre, then enter a scale factor."),
            ToolMode.Pan => ("Move notebook view", "Drag the page without changing ink or geometry."),
            ToolMode.ShowHideObject => ("Show / hide object", "Visible objects are normal; hidden objects appear as faint ghosts. Click either state to toggle it."),
            ToolMode.ShowHideLabel => ("Show / hide label", "Click a point or figure to toggle its label."),
            ToolMode.CopyVisualStyle => ("Copy visual style", "Select the source, then click one or more target objects."),
            _ => (tool.ToString(), "")
        };
        ToolHintTitle.Text = title;
        ToolHintBody.Text = body;
        ToolHint.Visibility = Visibility.Visible;
    }

    private void UpdateToolGroupState()
    {
        static void SetState(Button button, bool selected)
        {
            button.Background = BrushOf(selected ? "#E0E7FF" : "#F8FAFC");
            button.BorderBrush = BrushOf(selected ? "#818CF8" : "#E2E8F0");
            button.Foreground = BrushOf(selected ? "#3730A3" : "#111827");
        }

        SetState(MoveGroupButton, _tool is ToolMode.Move or ToolMode.Pen or ToolMode.Highlighter or
            ToolMode.Eraser or ToolMode.InkSelect or ToolMode.Delete);
        SetState(PointGroupButton, _tool is ToolMode.Point or ToolMode.PointOnObject or
            ToolMode.AttachDetach or ToolMode.Midpoint or ToolMode.Intersect);
        SetState(LineGroupButton, _tool is ToolMode.Line or ToolMode.Segment or ToolMode.SegmentLength or
            ToolMode.Ray or ToolMode.Polyline or ToolMode.Vector or ToolMode.VectorFromPoint);
        SetState(RelationGroupButton, _tool is ToolMode.Parallel or ToolMode.Perpendicular or
            ToolMode.PerpendicularBisector or ToolMode.AngleBisector or ToolMode.Tangent or ToolMode.Polar or ToolMode.BestFit or ToolMode.Locus);
        SetState(PolygonGroupButton, _tool is ToolMode.Polygon or ToolMode.RegularPolygon or ToolMode.RigidPolygon or ToolMode.Triangle or ToolMode.Rectangle or ToolMode.Square);
        SetState(CircleGroupButton, _tool is ToolMode.Circle or ToolMode.CircleRadius or ToolMode.Compass or
            ToolMode.CircleThreePoints or ToolMode.Semicircle or ToolMode.CircularArc or ToolMode.CircumcircularArc or ToolMode.CircularSector or ToolMode.CircumcircularSector);
        SetState(ConicGroupButton, _tool is ToolMode.Ellipse or ToolMode.Hyperbola or ToolMode.Parabola or ToolMode.ConicFivePoints);
        SetState(MeasureGroupButton, _tool is ToolMode.Angle or ToolMode.AngleGivenSize or ToolMode.Distance or ToolMode.Area or ToolMode.Perimeter or ToolMode.Slope or ToolMode.Radius or ToolMode.Circumference);
        SetState(TransformGroupButton, _tool is ToolMode.ReflectLine or ToolMode.ReflectPoint or ToolMode.ReflectCircle or
            ToolMode.RotatePoint or ToolMode.TranslateVector or ToolMode.DilatePoint);
        SetState(ViewGroupButton, _tool is ToolMode.Pan or ToolMode.ShowHideObject or
            ToolMode.ShowHideLabel or ToolMode.CopyVisualStyle or ToolMode.ViewDelete);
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

    private sealed record PageContent(
        List<Guid> FreePointIds, List<Guid> LegacyItemIds, List<Guid> GraphIds,
        List<Guid> ThreeDIds, List<Guid> StatisticsIds, List<Stroke> Strokes);

    private int PageIndexForY(double y)
    {
        if (_document is null) return 0;
        double span = PageHeight + PageGap;
        return System.Math.Clamp((int)System.Math.Floor(System.Math.Max(0, y) / span),
            0, _document.PageCount - 1);
    }

    private int CurrentPageIndex()
    {
        if (_document is null) return 0;
        double visualCenter = BoardScroller.VerticalOffset + BoardScroller.ViewportHeight / 2;
        double logicalCenter = System.Math.Max(0, visualCenter / _scale.ScaleY - Board.Margin.Top);
        return PageIndexForY(logicalCenter);
    }

    private PageContent CapturePageContent(Func<int, bool> pagePredicate)
    {
        if (_document is null) return new(new(), new(), new(), new(), new(), new());
        var pointIds = _document.Points
            .Where(point => point.Kind == GeometryPointKind.Free &&
                pagePredicate(PageIndexForY(PositionOf(point).Y)))
            .Select(point => point.Id).ToList();
        var itemIds = _document.Geometry
            .Where(item => item.PointIds.Count == 0 &&
                pagePredicate(PageIndexForY((item.Y1 + item.Y2) / 2)))
            .Select(item => item.Id).ToList();
        var graphIds = _document.Graphs
            .Where(graph => pagePredicate(PageIndexForY(graph.Y + graph.Height / 2)))
            .Select(graph => graph.Id).ToList();
        var threeDIds = _document.ThreeDWorkspaces
            .Where(widget => pagePredicate(PageIndexForY(widget.Y + widget.Height / 2)))
            .Select(widget => widget.Id).ToList();
        var statisticsIds = _document.StatisticsWorkspaces
            .Where(widget => pagePredicate(PageIndexForY(widget.Y + widget.Height / 2)))
            .Select(widget => widget.Id).ToList();
        var strokes = Board.Strokes.Where(stroke =>
        {
            Rect bounds = stroke.GetBounds();
            return pagePredicate(PageIndexForY(bounds.Top + bounds.Height / 2));
        }).ToList();
        return new(pointIds, itemIds, graphIds, threeDIds, statisticsIds, strokes);
    }

    private void TranslatePageContent(PageContent content, double deltaY)
    {
        if (_document is null || System.Math.Abs(deltaY) < 0.001) return;
        foreach (Guid id in content.FreePointIds)
        {
            var point = _document.Points.FirstOrDefault(candidate => candidate.Id == id);
            if (point is not null) point.Y += deltaY;
        }
        foreach (Guid id in content.LegacyItemIds)
        {
            var item = _document.Geometry.FirstOrDefault(candidate => candidate.Id == id);
            if (item is null) continue;
            item.Y1 += deltaY;
            item.Y2 += deltaY;
        }
        foreach (Guid id in content.GraphIds)
        {
            var graph = _document.Graphs.FirstOrDefault(candidate => candidate.Id == id);
            if (graph is not null) graph.Y += deltaY;
        }
        foreach (Guid id in content.ThreeDIds)
        {
            var widget = _document.ThreeDWorkspaces.FirstOrDefault(candidate => candidate.Id == id);
            if (widget is not null) widget.Y += deltaY;
        }
        foreach (Guid id in content.StatisticsIds)
        {
            var widget = _document.StatisticsWorkspaces.FirstOrDefault(candidate => candidate.Id == id);
            if (widget is not null) widget.Y += deltaY;
        }
        Board.Strokes.StrokesChanged -= OnStrokesChanged;
        try
        {
            var transform = new Matrix(1, 0, 0, 1, 0, deltaY);
            foreach (var stroke in content.Strokes) stroke.Transform(transform, true);
        }
        finally { Board.Strokes.StrokesChanged += OnStrokesChanged; }
    }

    private bool HasCrossPageContent(int firstPage, int secondPage)
    {
        if (_document is null) return false;
        var affected = new HashSet<int> { firstPage, secondPage };
        foreach (var item in _document.Geometry.Where(item => item.PointIds.Count > 0))
        {
            var pages = ItemPoints(item).Select(point => PageIndexForY(point.Y)).Distinct().ToList();
            if (pages.Count > 1 && pages.Any(affected.Contains)) return true;
        }
        foreach (var stroke in Board.Strokes)
        {
            Rect bounds = stroke.GetBounds();
            int top = PageIndexForY(bounds.Top + 1);
            int bottom = PageIndexForY(System.Math.Max(bounds.Top + 1, bounds.Bottom - 1));
            if (top != bottom && (affected.Contains(top) || affected.Contains(bottom))) return true;
        }
        foreach (var graph in _document.Graphs)
        {
            int top = PageIndexForY(graph.Y + 1);
            int bottom = PageIndexForY(graph.Y + graph.Height - 1);
            if (top != bottom && (affected.Contains(top) || affected.Contains(bottom))) return true;
        }
        foreach (var widget in _document.ThreeDWorkspaces.Select(value => (value.Y, value.Height))
                     .Concat(_document.StatisticsWorkspaces.Select(value => (value.Y, value.Height))))
        {
            int top = PageIndexForY(widget.Y + 1);
            int bottom = PageIndexForY(widget.Y + widget.Height - 1);
            if (top != bottom && (affected.Contains(top) || affected.Contains(bottom))) return true;
        }
        return false;
    }

    private void ScrollToPage(int page)
    {
        if (_document is null) return;
        page = System.Math.Clamp(page, 0, _document.PageCount - 1);
        Dispatcher.BeginInvoke(() =>
            BoardScroller.ScrollToVerticalOffset((PageTop(page) + Board.Margin.Top) * _scale.ScaleY));
    }

    private void AddPageBelow_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _document.PageCount >= MaximumPages) return;
        int current = CurrentPageIndex();
        int insertAt = current + 1;
        double span = PageHeight + PageGap;
        _autoPageAppendArmed = false;
        var laterContent = CapturePageContent(page => page >= insertAt);
        TranslatePageContent(laterContent, span);
        _document.PageCount++;
        RenderNotebook();
        RecordChange();
        ScrollToPage(insertAt);
        _viewModel.StatusText = $"Inserted page {insertAt + 1}";
    }

    private void DeleteCurrentPage_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        if (_document.PageCount == 1)
        {
            _viewModel.StatusText = "A notebook must keep at least one page";
            return;
        }
        int page = CurrentPageIndex();
        var answer = MessageBox.Show(this,
            $"Delete page {page + 1} and every ink stroke or construction on it?\n\nDependent objects connected to deleted points will also be removed.",
            "Delete page", MessageBoxButton.YesNo, MessageBoxImage.Warning,
            MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;

        _autoPageAppendArmed = false;
        var pageContent = CapturePageContent(candidate => candidate == page);
        Board.Strokes.StrokesChanged -= OnStrokesChanged;
        try
        {
            if (pageContent.Strokes.Count > 0)
                Board.Strokes.Remove(new StrokeCollection(pageContent.Strokes));
        }
        finally { Board.Strokes.StrokesChanged += OnStrokesChanged; }

        var pointIds = _document.Points
            .Where(point => PageIndexForY(PositionOf(point).Y) == page)
            .Select(point => point.Id).ToList();
        foreach (Guid id in pointIds) GeometryEngine.DeletePoint(_document, id);
        _document.Graphs.RemoveAll(graph => PageIndexForY(graph.Y + graph.Height / 2) == page);
        _document.ThreeDWorkspaces.RemoveAll(widget => PageIndexForY(widget.Y + widget.Height / 2) == page);
        _document.StatisticsWorkspaces.RemoveAll(widget => PageIndexForY(widget.Y + widget.Height / 2) == page);
        _document.Geometry.RemoveAll(item => item.PointIds.Count == 0 &&
            PageIndexForY((item.Y1 + item.Y2) / 2) == page);

        var laterContent = CapturePageContent(candidate => candidate > page);
        TranslatePageContent(laterContent, -(PageHeight + PageGap));
        _document.PageCount--;
        ClearGeometrySelection();
        RenderNotebook();
        RecordChange();
        ScrollToPage(System.Math.Min(page, _document.PageCount - 1));
        _viewModel.StatusText = $"Deleted page {page + 1}";
    }

    private void MovePageUp_Click(object sender, RoutedEventArgs e) => MoveCurrentPage(-1);

    private void MovePageDown_Click(object sender, RoutedEventArgs e) => MoveCurrentPage(1);

    private void MoveCurrentPage(int direction)
    {
        if (_document is null) return;
        int current = CurrentPageIndex();
        int target = current + direction;
        if (target < 0 || target >= _document.PageCount)
        {
            _viewModel.StatusText = direction < 0
                ? "This is already the first page" : "This is already the last page";
            return;
        }
        if (HasCrossPageContent(current, target))
        {
            _viewModel.StatusText = "Cannot reorder pages while an object or ink stroke crosses their boundary";
            return;
        }

        var currentContent = CapturePageContent(page => page == current);
        var targetContent = CapturePageContent(page => page == target);
        double delta = direction * (PageHeight + PageGap);
        _autoPageAppendArmed = false;
        TranslatePageContent(currentContent, delta);
        TranslatePageContent(targetContent, -delta);
        ClearGeometrySelection();
        RenderNotebook();
        RecordChange();
        ScrollToPage(target);
        _viewModel.StatusText = $"Moved page {current + 1} to position {target + 1}";
    }

    private void PaperStyle_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || sender is not FrameworkElement { Tag: string name } ||
            !Enum.TryParse<PaperStyle>(name, out var style)) return;
        _document.PaperStyle = style;
        _document.PaperStyleVersion = 3;
        _document.ShowGrid = style != PaperStyle.Plain;
        if (style == PaperStyle.Dark && _penColor == Color.FromRgb(31, 41, 55))
            _penColor = Colors.White;
        else if (style != PaperStyle.Dark && _penColor == Colors.White)
            _penColor = Color.FromRgb(31, 41, 55);
        ApplyInkStyle();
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
        double previousOffset = _lastBoardVerticalOffset;
        _lastBoardVerticalOffset = e.VerticalOffset;
        double distanceFromEnd = e.ExtentHeight - e.ViewportHeight - e.VerticalOffset;
        bool movedDown = e.VerticalOffset > previousOffset + 0.5;

        // Extent changes caused by rendering must not recursively append pages.
        // Rearm only after the reader has moved away from the current page end.
        if (e.VerticalOffset < previousOffset - 0.5 ||
            (movedDown && distanceFromEnd > System.Math.Max(180, e.ViewportHeight * 0.2)))
            _autoPageAppendArmed = true;

        if (!_autoPageAppendArmed || !movedDown || distanceFromEnd >= 90) return;
        if (_document.PageCount >= MaximumPages) return;
        _autoPageAppendArmed = false;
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
            _transformSourcePointId = null;
            _transformSourceItemId = null;
            _visualStyleSourcePointId = null;
            _visualStyleSourceItemId = null;
            _isPanning = false;
            _marqueeSelecting = false;
            _marqueeVisual = null;
            if (Board.IsMouseCaptured) Board.ReleaseMouseCapture();
            ClearGeometrySelection();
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
            if (e.Key == Key.D) { DuplicateSelected(); e.Handled = true; }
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
