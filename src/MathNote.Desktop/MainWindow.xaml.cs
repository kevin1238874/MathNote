using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MathNote.Application;
using MathNote.Application.Commands;
using MathNote.Desktop.Services;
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
    private const double PageGap = 0;
    private const int MaximumPages = 500;
    private const int WmMouseHWheel = 0x020E;
    private const int WmGetMinMaxInfo = 0x0024;
    private const uint MonitorDefaultToNearest = 0x00000002;
    private static readonly Guid StrokePageIdProperty = new("7B34D019-8BA9-44A9-8F55-8C32D10D91E8");
    private static readonly string[] PenPaletteColors =
    [
        "#111827", "#475569", "#94A3B8", "#FFFFFF", "#DC2626", "#F97316",
        "#FACC15", "#84CC16", "#16A34A", "#0D9488", "#06B6D4", "#2563EB",
        "#4F46E5", "#7C3AED", "#C026D3", "#DB2777", "#FDA4AF", "#FDBA74",
        "#FEF08A", "#86EFAC", "#67E8F9", "#93C5FD", "#C4B5FD", "#F0ABFC"
    ];
    private static readonly string[] HighlighterPaletteColors =
    [
        "#94A3B8", "#CBD5E1", "#E2E8F0", "#FDE047", "#F87171", "#FB923C",
        "#FACC15", "#A3E635", "#4ADE80", "#2DD4BF", "#22D3EE", "#60A5FA",
        "#818CF8", "#A78BFA", "#E879F9", "#F472B6", "#FB7185", "#FDBA74",
        "#FDE047", "#6EE7B7", "#67E8F9", "#7DD3FC", "#A5B4FC", "#F0ABFC"
    ];
    private static readonly string[] LegacyPastelHighlighterColors =
    [
        "#CBD5E1", "#E2E8F0", "#F1F5F9", "#FEFCE8", "#FECACA", "#FED7AA",
        "#FDE68A", "#D9F99D", "#BBF7D0", "#99F6E4", "#A5F3FC", "#BFDBFE",
        "#C7D2FE", "#DDD6FE", "#F5D0FE", "#FBCFE8", "#FECDD3", "#FFEDD5",
        "#FEF9C3", "#D1FAE5", "#CFFAFE", "#DBEAFE", "#EDE9FE", "#FAE8FF"
    ];

    private readonly LocalNoteStore _noteStore;
    private readonly NoteService _notes;
    private readonly MainViewModel _viewModel = new();
    private readonly DispatcherTimer _autosave = new() { Interval = TimeSpan.FromSeconds(20) };
    private readonly DispatcherTimer _groupHoverTimer = new() { Interval = TimeSpan.FromMilliseconds(380) };
    private readonly DispatcherTimer _animationTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly DispatcherTimer _zoomIdleTimer = new() { Interval = TimeSpan.FromMilliseconds(140) };
    private readonly DispatcherTimer _zoomAnimationTimer = new(DispatcherPriority.Render)
        { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly DispatcherTimer _scrollAnimationTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly DispatcherTimer _toolHintTimer = new() { Interval = TimeSpan.FromSeconds(6) };
    private readonly ScaleTransform _scale = new(1, 1);
    private const int MaximumUndoSteps = 100;
    private const long MaximumUndoBytes = 30 * 1024 * 1024;
    private readonly DocumentCommandExecutor _commandExecutor =
        new(MaximumUndoSteps, MaximumUndoBytes);
    private Dictionary<string, byte[]> _embeddedAssets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, BitmapSource> _pdfBackgroundCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _pdfBackgroundPixels = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<string> _pdfBackgroundLru = new();
    private long _pdfBackgroundCachedPixels;
    private const long MaximumPdfBackgroundCachePixels = 32_000_000;
    private int _pdfBackgroundWindowCenter = -1;
    private int? _forcedPdfBackgroundPage;
    private bool _pdfViewportRefreshPending;
    private MaterializedPageWindow _materializedPages = MaterializedPageWindow.Empty;
    private HashSet<int>? _incrementalRenderPages;
    private int? _renderingPageIndex;
    private bool _regionEraseGesture;
    private bool _regionEraseChanged;
    private readonly List<Stroke> _pendingInkAdded = new();
    private readonly List<Stroke> _pendingInkRemoved = new();
    private readonly List<Stroke> _queuedInkAdded = new();
    private readonly List<Stroke> _queuedInkRemoved = new();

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
    private ToolMode _insertGroupTool = ToolMode.Text;
    private Color _penColor = Color.FromRgb(31, 41, 55);
    private double _penWidth = 2.8;
    private bool _penPressureEnabled = true;
    private InkPressureProfile _penPressureProfile = InkPressureProfile.Balanced;
    private Color _highlighterColor = Color.FromRgb(250, 204, 21);
    private double _highlighterWidth = 16;
    private bool _restoring;
    private bool _suppressList;
    private bool _suppressObjectList;
    private bool _suppressPageList;
    private bool _dirty;
    private bool _saving;
    private bool _closing;
    private bool _autoPageAppendArmed = true;
    private double _lastBoardVerticalOffset;
    private long _revision;
    private double _zoomTarget = 1;
    private Point _zoomBoardAnchor;
    private Point _zoomViewportAnchor;
    private bool _zoomGestureActive;
    private bool _smoothScrollActive;
    private bool _initialEditorViewPending = true;
    private double _smoothHorizontalTarget;
    private double _smoothVerticalTarget;
    private long _lastVerticalWheelAt;
    private long _lastHorizontalWheelAt;
    private HwndSource? _windowSource;
    private Button? _hoverGroupButton;
    private ButtonBase? _toolbarStylusButton;
    private enum InkResizeHandle
    {
        TopLeft,
        Top,
        TopRight,
        Right,
        BottomRight,
        Bottom,
        BottomLeft,
        Left
    }

    // WPF's internal InkCanvasSelectionAdorner inflates the selected stroke
    // bounds by exactly eight device-independent pixels. Keep our replacement
    // chrome on that same frame so there is only one visual boundary.
    private const double InkSelectionChromePadding = 8;
    private readonly List<FrameworkElement> _inkResizeHandles = new();
    private System.Windows.Shapes.Rectangle? _inkSelectionBorder;
    private UIElement? _nativeInkSelectionAdorner;
    private bool _inkHandleResizing;
    private bool _inkSelectionNeedsRearm;
    private bool _rearmingInkSelection;
    private InkResizeHandle _activeInkResizeHandle;
    private Rect _inkResizeStartBounds;
    private Point _inkResizeStartPointer;
    private Point _inkResizeAnchor;
    private Vector _inkResizeStartVector;
    private double _inkResizeLastScaleX = 1;
    private double _inkResizeLastScaleY = 1;
    private StrokeCollection? _inkResizeStrokes;
    private System.Windows.Shapes.Line? _inkRotationStem;
    private FrameworkElement? _inkRotationHandle;
    private bool _inkRotating;
    private Point _inkRotationCenter;
    private double _inkRotationLastAngle;
    private StrokeCollection? _inkRotationStrokes;
    private IReadOnlyList<Stroke>? _inkSelectionBeforeEdit;

    private sealed record CanvasSnapshot(
        GeometryDocumentState Document,
        IReadOnlyDictionary<string, byte[]> Assets);

    private sealed class EditorDelta : IDocumentCommand
    {
        private sealed record AssetChange(byte[]? Before, byte[]? After);
        private readonly MainWindow _owner;
        private readonly Dictionary<string, AssetChange> _assets;

        private EditorDelta(MainWindow owner, DocumentStateDelta document, InkStrokeDelta ink,
            Dictionary<string, AssetChange> assets)
        {
            _owner = owner;
            Document = document;
            Ink = ink;
            _assets = assets;
            EstimatedBytes = document.EstimatedBytes + ink.EstimatedBytes + assets.Sum(value =>
                    value.Key.Length * 2L + (value.Value.Before?.LongLength ?? 0) +
                    (value.Value.After?.LongLength ?? 0));
        }

        public Guid CommandId { get; } = Guid.NewGuid();
        public string Name => "Editor change";
        public long ExpectedRevision => -1;
        public DocumentStateDelta Document { get; }
        public InkStrokeDelta Ink { get; }
        public IReadOnlyList<Stroke> AddedStrokes => Ink.AddedStrokes;
        public IReadOnlyList<Stroke> RemovedStrokes => Ink.RemovedStrokes;
        public long EstimatedBytes { get; }
        public bool IsEmpty => Document.IsEmpty && Ink.IsEmpty && _assets.Count == 0;

        public static EditorDelta Create(
            MainWindow owner, CanvasSnapshot before, CanvasSnapshot after, InkStrokeDelta? ink)
        {
            var assets = new Dictionary<string, AssetChange>(StringComparer.OrdinalIgnoreCase);
            foreach (string key in before.Assets.Keys.Union(after.Assets.Keys, StringComparer.OrdinalIgnoreCase))
            {
                before.Assets.TryGetValue(key, out byte[]? oldValue);
                after.Assets.TryGetValue(key, out byte[]? newValue);
                if (oldValue is not null && newValue is not null && oldValue.AsSpan().SequenceEqual(newValue))
                    continue;
                assets[key] = new AssetChange(oldValue?.ToArray(), newValue?.ToArray());
            }
            return new EditorDelta(owner, DocumentStateDelta.Create(before.Document, after.Document),
                ink ?? InkStrokeDelta.Empty, assets);
        }

        public void Apply(NoteDocument document) => ApplyCore(document, forward: true);
        public void Revert(NoteDocument document) => ApplyCore(document, forward: false);

        private void ApplyCore(NoteDocument document, bool forward)
        {
            if (forward) Document.Apply(document); else Document.Revert(document);
            if (forward) Ink.Apply(_owner.Board.Strokes); else Ink.Revert(_owner.Board.Strokes);
            foreach (var pair in _assets)
            {
                byte[]? value = forward ? pair.Value.After : pair.Value.Before;
                if (value is null) _owner._embeddedAssets.Remove(pair.Key);
                else _owner._embeddedAssets[pair.Key] = value.ToArray();
            }
        }
    }

    public MainWindow()
    {
        App.TraceStartup("MainWindow constructor begin");
        _noteStore = new LocalNoteStore();
        _notes = new NoteService(_noteStore);
        _noteStore.NoteRecovered += (_, notice) => Dispatcher.BeginInvoke(() =>
        {
            _viewModel.StatusText = "Recovered the notebook from its last known-good backup";
            MessageBox.Show(this,
                "MathNote found damage in this notebook and restored the newest valid backup. " +
                "The damaged package was kept separately for diagnosis; no other notebook was changed.",
                "Notebook recovered", MessageBoxButton.OK, MessageBoxImage.Information);
        });
        InitializeComponent();
        App.TraceStartup("InitializeComponent complete");
        InitializePhase9Experience();
        DataContext = _viewModel;
        BoardHost.RenderTransform = _scale;
        Board.Strokes.StrokesChanged += OnStrokesChanged;
        Board.StrokeCollected += (_, args) =>
        {
            AssignStrokePage(args.Stroke);
            RefreshPdfContrastInk();
        };
        Board.NativePressureChanged += (_, _) => QueuePdfContrastRefresh();
        Board.PreviewMouseMove += (_, _) => QueuePdfContrastRefresh();
        Board.PreviewStylusMove += (_, _) => QueuePdfContrastRefresh();
        Board.NativeEraserInput += (_, args) =>
        {
            if (!args.InkWasErased) EraseGeometryAt(args.Position);
        };
        Board.SelectionMoving += (_, _) => CaptureInkSelectionBeforeEdit();
        Board.SelectionMoved += (_, _) => FinishInkSelectionEdit();
        Board.SelectionResized += (_, _) => FinishInkSelectionEdit();
        Board.SelectionResizing += Board_SelectionResizing;
        Board.SelectionChanged += Board_SelectionChanged;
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
        _zoomAnimationTimer.Tick += ZoomAnimation_Tick;
        _scrollAnimationTimer.Tick += SmoothScroll_Tick;
        _toolHintTimer.Tick += (_, _) =>
        {
            _toolHintTimer.Stop();
            ToolHint.Visibility = Visibility.Collapsed;
        };
        _zoomIdleTimer.Tick += (_, _) =>
        {
            _zoomIdleTimer.Stop();
            _zoomGestureActive = false;
            RenderOptions.SetBitmapScalingMode(BoardHost, BitmapScalingMode.HighQuality);
            RefreshPageList(CurrentPageIndex());
            UpdateContextualFloatingBar();
        };
        LoadInkPreferences();
        ApplyDefaultToolbarWorkspace();
        _autosave.Start();
        App.TraceStartup("MainWindow constructor complete");
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _windowSource = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        _windowSource?.AddHook(WindowMessageHook);
    }

    protected override void OnClosed(EventArgs e)
    {
        _autosave.Stop();
        _groupHoverTimer.Stop();
        _animationTimer.Stop();
        _zoomAnimationTimer.Stop();
        _zoomIdleTimer.Stop();
        _scrollAnimationTimer.Stop();
        _toolHintTimer.Stop();
        ClearPdfBackgroundCache();
        _embeddedAssets.Clear();
        _windowSource?.RemoveHook(WindowMessageHook);
        _windowSource = null;
        ThemeService.ThemeChanged -= ThemeService_ThemeChanged;
        base.OnClosed(e);
    }

    private IntPtr WindowMessageHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmGetMinMaxInfo)
        {
            ConstrainMaximizedWindowToWorkArea(hwnd, lParam);
            handled = true;
            return IntPtr.Zero;
        }
        if (message != WmMouseHWheel) return IntPtr.Zero;

        short delta = unchecked((short)(wParam.ToInt64() >> 16));
        ScrollViewer? target = ToolBarScroller.IsMouseOver && ToolBarScroller.ScrollableWidth > 0
            ? ToolBarScroller
            : BoardScroller.IsMouseOver && BoardScroller.ScrollableWidth > 0
                ? BoardScroller
                : null;
        if (target is null) return IntPtr.Zero;

        if (ReferenceEquals(target, BoardScroller))
            QueueBoardSmoothScroll(CalibratedScrollDistance(delta, ref _lastHorizontalWheelAt), 0);
        else
            target.ScrollToHorizontalOffset(System.Math.Clamp(
                target.HorizontalOffset + delta, 0, target.ScrollableWidth));
        handled = true;
        return IntPtr.Zero;
    }

    // WindowStyle=None normally maximizes to the monitor bounds and can cover
    // the Windows taskbar. Keep the custom title bar while respecting the work
    // area of whichever monitor currently contains the window.
    private static void ConstrainMaximizedWindowToWorkArea(IntPtr hwnd, IntPtr lParam)
    {
        IntPtr monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero) return;

        var monitorInfo = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref monitorInfo)) return;

        MinMaxInfo minMax = Marshal.PtrToStructure<MinMaxInfo>(lParam);
        RectInt work = monitorInfo.WorkArea;
        RectInt bounds = monitorInfo.MonitorArea;
        minMax.MaxPosition.X = work.Left - bounds.Left;
        minMax.MaxPosition.Y = work.Top - bounds.Top;
        minMax.MaxSize.X = work.Right - work.Left;
        minMax.MaxSize.Y = work.Bottom - work.Top;
        minMax.MaxTrackSize = minMax.MaxSize;
        Marshal.StructureToPtr(minMax, lParam, false);
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo monitorInfo);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct PointInt
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RectInt
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public PointInt Reserved;
        public PointInt MaxSize;
        public PointInt MaxPosition;
        public PointInt MinTrackSize;
        public PointInt MaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint Size;
        public RectInt MonitorArea;
        public RectInt WorkArea;
        public uint Flags;
    }

    private double CalibratedScrollDistance(int delta, ref long previousEventAt)
    {
        long now = Environment.TickCount64;
        long elapsed = previousEventAt == 0 ? long.MaxValue : now - previousEventAt;
        previousEventAt = now;
        int magnitude = System.Math.Abs(delta);

        // A physical wheel normally reports isolated 120-unit notches. Precision
        // touchpads report smaller deltas or a dense burst of wheel messages.
        // Give the wheel a useful page-reading step while damping touchpad bursts.
        bool precisionGesture = magnitude < 120 || magnitude % 120 != 0 || elapsed < 55;
        double distance = precisionGesture
            ? delta * 0.24 * _uiPreferences.PrecisionTouchpadSpeed
            : System.Math.Sign(delta) * 150 * System.Math.Max(1, magnitude / 120d) * _uiPreferences.MouseWheelSpeed;
        return distance;
    }

    private void QueueBoardSmoothScroll(double horizontalDelta, double verticalDelta)
    {
        if (!_uiPreferences.SmoothScrolling)
        {
            BoardScroller.ScrollToHorizontalOffset(System.Math.Clamp(
                BoardScroller.HorizontalOffset + horizontalDelta, 0, BoardScroller.ScrollableWidth));
            BoardScroller.ScrollToVerticalOffset(System.Math.Clamp(
                BoardScroller.VerticalOffset + verticalDelta, 0, BoardScroller.ScrollableHeight));
            return;
        }
        if (!_smoothScrollActive)
        {
            _smoothHorizontalTarget = BoardScroller.HorizontalOffset;
            _smoothVerticalTarget = BoardScroller.VerticalOffset;
            _smoothScrollActive = true;
        }

        // Keep a precision-touchpad burst responsive without allowing a large
        // event backlog to continue scrolling after the fingers have stopped.
        double horizontalLead = System.Math.Clamp(
            _smoothHorizontalTarget + horizontalDelta - BoardScroller.HorizontalOffset, -420, 420);
        double verticalLead = System.Math.Clamp(
            _smoothVerticalTarget + verticalDelta - BoardScroller.VerticalOffset, -520, 520);
        _smoothHorizontalTarget = System.Math.Clamp(
            BoardScroller.HorizontalOffset + horizontalLead, 0, BoardScroller.ScrollableWidth);
        _smoothVerticalTarget = System.Math.Clamp(
            BoardScroller.VerticalOffset + verticalLead, 0, BoardScroller.ScrollableHeight);
        _scrollAnimationTimer.Start();
    }

    private void SmoothScroll_Tick(object? sender, EventArgs e)
    {
        double response = _uiPreferences.ScrollSmoothing;
        double horizontal = BoardScroller.HorizontalOffset;
        double vertical = BoardScroller.VerticalOffset;
        double horizontalRemaining = _smoothHorizontalTarget - horizontal;
        double verticalRemaining = _smoothVerticalTarget - vertical;
        double nextHorizontal = System.Math.Abs(horizontalRemaining) < 0.4
            ? _smoothHorizontalTarget : horizontal + horizontalRemaining * response;
        double nextVertical = System.Math.Abs(verticalRemaining) < 0.4
            ? _smoothVerticalTarget : vertical + verticalRemaining * response;
        BoardScroller.ScrollToHorizontalOffset(nextHorizontal);
        BoardScroller.ScrollToVerticalOffset(nextVertical);

        if (System.Math.Abs(_smoothHorizontalTarget - nextHorizontal) >= 0.4 ||
            System.Math.Abs(_smoothVerticalTarget - nextVertical) >= 0.4)
            return;
        _scrollAnimationTimer.Stop();
        _smoothScrollActive = false;
        if (_document is not null) RefreshPageList(CurrentPageIndex());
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
            _revision = System.Math.Max(0, _document.Revision);
            _document.Points ??= new List<GeometryPoint>();
            _document.Geometry ??= new List<GeometryItem>();
            _document.Graphs ??= new List<GraphWidget>();
            _document.ThreeDWorkspaces ??= new List<ThreeDWidget>();
            _document.StatisticsWorkspaces ??= new List<StatisticsWidget>();
            _document.CasCells ??= new List<CasCell>();
            _document.Groups ??= new List<MathNote.Domain.GeometryGroup>();
            _document.TextWidgets ??= new List<TextWidget>();
            _document.ImageWidgets ??= new List<ImageWidget>();
            _document.Pages ??= new List<NotebookPage>();
            _embeddedAssets = (package.Assets ?? new Dictionary<string, byte[]>())
                .ToDictionary(pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
            ClearPdfBackgroundCache();
            foreach (var text in _document.TextWidgets)
            {
                text.Name = string.IsNullOrWhiteSpace(text.Name)
                    ? text.Kind switch
                    {
                        TextWidgetKind.ValueTable => "Value table",
                        TextWidgetKind.VariationTable => "Variation table",
                        TextWidgetKind.Equation => "Equation",
                        _ => "Text"
                    }
                    : text.Name;
                text.Text = string.IsNullOrWhiteSpace(text.Text) ? "Text" : text.Text;
                text.FontFamily = string.IsNullOrWhiteSpace(text.FontFamily) ? "Segoe UI" : text.FontFamily;
                text.Color = string.IsNullOrWhiteSpace(text.Color) ? "#111827" : text.Color;
                text.BackgroundColor = string.IsNullOrWhiteSpace(text.BackgroundColor) ? "#00FFFFFF" : text.BackgroundColor;
                text.Width = System.Math.Clamp(text.Width, 80, PageWidth);
                text.Height = System.Math.Clamp(text.Height, 44, 700);
                text.FontSize = System.Math.Clamp(text.FontSize, 8, 96);
                text.Opacity = System.Math.Clamp(text.Opacity, 0.1, 1);
            }
            foreach (var image in _document.ImageWidgets)
            {
                image.Name = string.IsNullOrWhiteSpace(image.Name) ? "Image" : image.Name;
                image.Width = System.Math.Clamp(image.Width, 40, PageWidth);
                image.Height = System.Math.Clamp(image.Height, 40, 1000);
                image.Opacity = System.Math.Clamp(image.Opacity, 0.1, 1);
                image.RotationDegrees = double.IsFinite(image.RotationDegrees)
                    ? ((image.RotationDegrees % 360) + 360) % 360 : 0;
                image.CropLeft = double.IsFinite(image.CropLeft) ? System.Math.Clamp(image.CropLeft, 0, 0.98) : 0;
                image.CropTop = double.IsFinite(image.CropTop) ? System.Math.Clamp(image.CropTop, 0, 0.98) : 0;
                image.CropRight = double.IsFinite(image.CropRight) ? System.Math.Clamp(image.CropRight, 0, 0.98) : 0;
                image.CropBottom = double.IsFinite(image.CropBottom) ? System.Math.Clamp(image.CropBottom, 0, 0.98) : 0;
                if (image.CropLeft + image.CropRight >= 0.99)
                    image.CropLeft = image.CropRight = 0;
                if (image.CropTop + image.CropBottom >= 0.99)
                    image.CropTop = image.CropBottom = 0;
            }
            foreach (var graph in _document.Graphs)
            {
                graph.Expressions ??= new List<GraphExpression>();
                graph.Sliders ??= new List<GraphSlider>();
                graph.Analysis ??= new List<GraphAnalysisObject>();
                graph.Width = System.Math.Clamp(graph.Width <= 0 ? 620 : graph.Width, 320, PageWidth);
                graph.Height = System.Math.Clamp(graph.Height <= 0 ? 420 : graph.Height, 240, 900);
                if (!(graph.XMax > graph.XMin)) { graph.XMin = -10; graph.XMax = 10; }
                if (!(graph.YMax > graph.YMin)) { graph.YMin = -7; graph.YMax = 7; }
                for (int index = 0; index < graph.Expressions.Count; index++)
                {
                    var expression = graph.Expressions[index];
                    expression.Name = string.IsNullOrWhiteSpace(expression.Name)
                        ? NextGraphExpressionName(graph, index)
                        : expression.Name;
                    expression.Color = string.IsNullOrWhiteSpace(expression.Color)
                        ? GraphPalette[index % GraphPalette.Length]
                        : expression.Color;
                    if (!Enum.IsDefined(expression.TransformKind)) expression.TransformKind = GraphTransformKind.None;
                    if (!double.IsFinite(expression.HorizontalShift)) expression.HorizontalShift = 0;
                    if (!double.IsFinite(expression.VerticalShift)) expression.VerticalShift = 0;
                    if (!double.IsFinite(expression.HorizontalScale) || expression.HorizontalScale == 0) expression.HorizontalScale = 1;
                    if (!double.IsFinite(expression.VerticalScale)) expression.VerticalScale = 1;
                    if (expression.TransformKind != GraphTransformKind.None &&
                        !graph.Expressions.Any(value => value.Id == expression.SourceExpressionId))
                        expression.TransformKind = GraphTransformKind.None;
                    if (expression.TransformKind == GraphTransformKind.Composition &&
                        !graph.Expressions.Any(value => value.Id == expression.InnerExpressionId))
                        expression.TransformKind = GraphTransformKind.None;
                }
                EnsureGraphExpressionNames(graph);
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
                if (!Enum.IsDefined(widget.ChartKind)) widget.ChartKind = StatisticsChartKind.Table;
                if (!Enum.IsDefined(widget.DataKind)) widget.DataKind = StatisticsDataKind.Continuous;
                if (!Enum.IsDefined(widget.InputMode)) widget.InputMode = StatisticsInputMode.Raw;
                widget.Width = System.Math.Clamp(widget.Width <= 0 ? 600 : widget.Width, 320, PageWidth);
                widget.Height = System.Math.Clamp(widget.Height <= 0 ? 390 : widget.Height, 240, 900);
            }
            foreach (var cell in _document.CasCells)
            {
                cell.Operation ??= "CAS"; cell.Input ??= ""; cell.Output ??= ""; cell.Latex ??= "";
            }
            _document.PageCount = System.Math.Clamp(_document.PageCount, 1, MaximumPages);
            bool pageLayoutMigrated = _document.PageLayoutVersion < 1 ||
                                      _document.Pages.Count != _document.PageCount;
            while (_document.Pages.Count < _document.PageCount)
                _document.Pages.Add(NotebookPage.Create(PaperSizeKind.A4, false, _document.PaperStyle));
            if (_document.Pages.Count > _document.PageCount)
                _document.Pages.RemoveRange(_document.PageCount, _document.Pages.Count - _document.PageCount);
            foreach (NotebookPage page in _document.Pages)
            {
                if (page.Id == Guid.Empty) { page.Id = Guid.NewGuid(); pageLayoutMigrated = true; }
                double minimumPoints = page.SizeKind == PaperSizeKind.SourcePdf ? 18 : 72;
                double maximumPoints = page.SizeKind == PaperSizeKind.SourcePdf ? 14400 : 2880;
                if (!double.IsFinite(page.WidthPoints) || page.WidthPoints < minimumPoints || page.WidthPoints > maximumPoints)
                { page.WidthPoints = 595.28; pageLayoutMigrated = true; }
                if (!double.IsFinite(page.HeightPoints) || page.HeightPoints < minimumPoints || page.HeightPoints > maximumPoints)
                { page.HeightPoints = 841.89; pageLayoutMigrated = true; }
                if (page.HeightPoints / System.Math.Max(page.WidthPoints, 0.001) is < 0.35 or > 3.45)
                {
                    page.WidthPoints = 595.28; page.HeightPoints = 841.89;
                    page.SizeKind = PaperSizeKind.Custom; pageLayoutMigrated = true;
                }
                if (!Enum.IsDefined(page.SizeKind)) { page.SizeKind = PaperSizeKind.Custom; pageLayoutMigrated = true; }
                if (!Enum.IsDefined(page.PaperStyle)) { page.PaperStyle = _document.PaperStyle; pageLayoutMigrated = true; }
            }
            _document.PageLayoutVersion = 1;
            bool pointStylesMigrated = false;
            foreach (var item in _document.Geometry)
            {
                item.PointIds ??= new List<Guid>();
                item.Trace ??= new List<GeometryTracePoint>();
                item.Name ??= "";
                item.Color = string.IsNullOrWhiteSpace(item.Color)
                    ? GeometryConstructionService.DefaultFigureColor(item.Kind) : item.Color;
                item.FillColor = string.IsNullOrWhiteSpace(item.FillColor)
                    ? GeometryConstructionService.DefaultFigureFillColor(item.Kind) : item.FillColor;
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
                if (pageLayoutMigrated)
                    foreach (NotebookPage page in _document.Pages) page.PaperStyle = PaperStyle.Ruled;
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
                _document.Pages = new List<NotebookPage>
                {
                    NotebookPage.Create(PaperSizeKind.A4, false, PaperStyle.Ruled)
                };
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
            _commandExecutor.Clear();
            _lastSnapshot = Capture();
            _dirty = migrated || paperMigrated || pageLayoutMigrated || polygonEdgesMigrated || pointStylesMigrated;
            if (_dirty)
            {
                _revision++;
                _document.Revision = _revision;
            }
            ApplyDefaultToolbarWorkspace();
            BoardScroller.ScrollToVerticalOffset(0);
            _lastBoardVerticalOffset = 0;
            if (_initialEditorViewPending)
            {
                _initialEditorViewPending = false;
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, ApplyInitialEditorView);
            }
            _autoPageAppendArmed = true;
            _viewModel.StatusText = migrated
                ? "Legacy v0.1 notebook migrated to page 1 • save is pending"
                : pageLayoutMigrated
                    ? "Page metadata upgraded for PDF and custom paper · save is pending"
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
        foreach (Stroke stroke in Board.Strokes)
        {
            AssignStrokePage(stroke);
            InkStrokeDelta.EnsureStableId(stroke);
        }
        Board.Strokes.StrokesChanged += OnStrokesChanged;
        RefreshPdfContrastInk();
    }

    private void AssignStrokePage(Stroke stroke, int? requestedPage = null)
    {
        if (_document is null || _document.PageCount == 0 || stroke.ContainsPropertyData(StrokePageIdProperty)) return;
        Rect bounds = stroke.GetBounds();
        int page = requestedPage ?? PageIndexForY(bounds.Top + bounds.Height / 2);
        page = System.Math.Clamp(page, 0, _document.PageCount - 1);
        try { stroke.AddPropertyData(StrokePageIdProperty, PageAt(page).Id.ToString("D")); }
        catch (ArgumentException) { /* Some third-party ISF metadata implementations reject custom properties. */ }
    }

    private int StrokePageIndex(Stroke stroke)
    {
        if (_document is null) return 0;
        try
        {
            if (stroke.ContainsPropertyData(StrokePageIdProperty) &&
                stroke.GetPropertyData(StrokePageIdProperty) is string raw && Guid.TryParse(raw, out Guid pageId))
            {
                int index = _document.Pages.FindIndex(page => page.Id == pageId);
                if (index >= 0) return index;
            }
        }
        catch (ArgumentException) { }
        Rect bounds = stroke.GetBounds();
        return PageIndexForY(bounds.Top + bounds.Height / 2);
    }

    private CanvasSnapshot Capture() => new(
        GeometryDocumentState.Capture(_document ?? throw new InvalidOperationException("No notebook is open.")),
        _embeddedAssets.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.OrdinalIgnoreCase));

    private void FinishHistoryApply()
    {
        if (_document is null) return;
        foreach (Stroke stroke in Board.Strokes) AssignStrokePage(stroke);
        ClearPdfBackgroundCache();
        TitleBox.Text = _document.Title;
        _pendingPoints.Clear();
        _pendingItems.Clear();
        ClearGeometrySelection();
        RenderNotebook();
        _lastSnapshot = Capture();
        _revision = _document.Revision;
        _dirty = true;
        _viewModel.StatusText = "Changes pending â€¢ autosave every 20 seconds";
    }

    private void OnStrokesChanged(object? sender, StrokeCollectionChangedEventArgs e)
    {
        foreach (Stroke stroke in e.Added)
        {
            AssignStrokePage(stroke);
            if (e.Removed.Count > 0) InkStrokeDelta.AssignNewStableId(stroke);
            else InkStrokeDelta.EnsureStableId(stroke);
        }
        RefreshPdfContrastInk();
        if (_restoring) return;
        if (_regionEraseGesture)
        {
            _regionEraseChanged = true;
            _pendingInkAdded.AddRange(e.Added.Select(stroke => stroke.Clone()));
            _pendingInkRemoved.AddRange(e.Removed.Select(stroke => stroke.Clone()));
            return;
        }
        RecordChange(InkStrokeDelta.Create(e.Added, e.Removed));
    }

    private void RecordChange(InkStrokeDelta? inkDelta = null)
    {
        if (_restoring || _document is null) return;
        if (_queuedInkAdded.Count > 0 || _queuedInkRemoved.Count > 0)
        {
            IEnumerable<Stroke> added = _queuedInkAdded;
            IEnumerable<Stroke> removed = _queuedInkRemoved;
            if (inkDelta is not null)
            {
                added = added.Concat(inkDelta.AddedStrokes);
                removed = removed.Concat(inkDelta.RemovedStrokes);
            }
            inkDelta = InkStrokeDelta.Create(added, removed);
            _queuedInkAdded.Clear();
            _queuedInkRemoved.Clear();
        }
        CanvasSnapshot current = Capture();
        bool changed = false;
        if (_lastSnapshot is not null)
        {
            EditorDelta delta = EditorDelta.Create(this, _lastSnapshot, current, inkDelta);
            if (!delta.IsEmpty)
            {
                try { GeometryDocumentIntegrity.ValidateOrThrow(_document); }
                catch (InvalidDataException exception)
                {
                    _restoring = true;
                    try { delta.Revert(_document); }
                    finally { _restoring = false; }
                    _lastSnapshot = Capture();
                    RenderNotebook();
                    _viewModel.StatusText = $"Edit cancelled: {exception.Message}";
                    return;
                }
                changed = true;
                _commandExecutor.RecordApplied(delta);
            }
        }
        _lastSnapshot = current;
        if (!changed) return;
        RefreshObjectList();
        MarkDirty();
    }

    private void QueueInkReplacement(IEnumerable<Stroke> before, IEnumerable<Stroke> after)
    {
        _queuedInkRemoved.AddRange(before.Select(stroke => stroke.Clone()));
        _queuedInkAdded.AddRange(after.Select(stroke => stroke.Clone()));
    }

    private void QueueInkRemoval(IEnumerable<Stroke> removed) =>
        _queuedInkRemoved.AddRange(removed.Select(stroke => stroke.Clone()));

    private void CaptureInkSelectionBeforeEdit()
    {
        if (_restoring || _inkSelectionBeforeEdit is not null) return;
        StrokeCollection selected = Board.GetSelectedStrokes();
        if (selected.Count > 0)
            _inkSelectionBeforeEdit = selected.Select(stroke => stroke.Clone()).ToList();
    }

    private void FinishInkSelectionEdit()
    {
        UpdateInkSelectionHandles();
        UpdateContextualFloatingBar();
        if (_inkSelectionBeforeEdit is null) return;
        InkStrokeDelta delta = InkStrokeDelta.Replacement(
            _inkSelectionBeforeEdit, Board.GetSelectedStrokes());
        _inkSelectionBeforeEdit = null;
        RecordChange(delta);
    }

    private void FinishRegionEraseHistory()
    {
        if (_regionEraseChanged)
            RecordChange(InkStrokeDelta.Create(_pendingInkAdded, _pendingInkRemoved));
        _pendingInkAdded.Clear();
        _pendingInkRemoved.Clear();
        _regionEraseChanged = false;
    }

    private void MarkDirty()
    {
        if (_restoring || _document is null) return;
        _revision++;
        _document.Revision = _revision;
        _dirty = true;
        _viewModel.StatusText = "Changes pending • autosave every 20 seconds";
    }

    private async Task SaveCurrentAsync()
    {
        if (_document is null || !_dirty || _saving) return;
        _saving = true;
        long version = _revision;
        try
        {
            _document.Title = string.IsNullOrWhiteSpace(TitleBox.Text)
                ? "Untitled notebook" : TitleBox.Text.Trim();
            _document.Revision = version;
            var frozenDocument = _document.Copy();
            frozenDocument.UpdatedUtc = DateTimeOffset.UtcNow;
            byte[] frozenInk = InkBinarySerializer.Serialize(Board.Strokes);
            var frozenAssets = _embeddedAssets.ToDictionary(
                pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
            _viewModel.StatusText = "Saving locally…";
            await Task.Run(() => _notes.SaveAsync(
                new NotePackage(frozenDocument, frozenInk, frozenAssets)));
            if (_revision == version) _document.UpdatedUtc = frozenDocument.UpdatedUtc;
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
            RefreshNotebookSearch();
            NoteList.SelectedItem = _viewModel.Notes.FirstOrDefault(x => x.Id == selected);
        }
        finally { _suppressList = false; }
    }

    private void NoteSearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        RefreshNotebookSearch();

    private void RefreshNotebookSearch()
    {
        if (NoteList is null || NoteSearchBox is null) return;
        string query = NoteSearchBox.Text.Trim();
        ICollectionView view = CollectionViewSource.GetDefaultView(NoteList.ItemsSource);
        view.Filter = item => item is NoteSummary note &&
            (query.Length == 0 ||
             note.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
             note.UpdatedHanoiText.Contains(query, StringComparison.CurrentCultureIgnoreCase));
        view.Refresh();
    }

    private void ToolBarScroller_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not ScrollViewer scroller || Keyboard.Modifiers != ModifierKeys.Shift) return;
        scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset - e.Delta);
        e.Handled = true;
    }

    private async void NoteList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressList || NoteList.SelectedItem is not NoteSummary summary
            || summary.Id == _document?.Id) return;
        await Safely(() => OpenNotebookAsync(summary.Id));
    }

    private async Task OpenNotebookAsync(Guid id)
    {
        if (_document?.Id == id) return;
        await SaveCurrentAsync();
        var opened = await _notes.OpenAsync(id);
        if (opened is null) throw new FileNotFoundException("Notebook missing.");
        LoadPackage(opened);
        await RefreshListAsync();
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

    private void TitleBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        Keyboard.ClearFocus();
        Board.Focus();
        e.Handled = true;
    }

    private void NoteMore_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: NoteSummary summary } button) return;
        e.Handled = true;
        var menu = new ContextMenu
        {
            PlacementTarget = button,
            Placement = PlacementMode.Bottom,
            HorizontalOffset = -228
        };

        MenuItem action(string header, string icon, Func<Task> command)
        {
            var item = new MenuItem { Header = header, Icon = icon };
            item.Click += async (_, _) => await Safely(command);
            return item;
        }

        menu.Items.Add(action("Open notebook", "↗", () => OpenNotebookAsync(summary.Id)));
        menu.Items.Add(action("Rename…", "✎", () => RenameNotebookAsync(summary)));
        menu.Items.Add(new Separator());
        menu.Items.Add(action("Export PDF…", "PDF", async () =>
        {
            await OpenNotebookAsync(summary.Id);
            Pdf_Click(this, new RoutedEventArgs());
        }));
        menu.Items.Add(action("Export editable note…", "⇧", () => ExportNotebookAsync(summary)));
        menu.Items.Add(new Separator());
        menu.Items.Add(action("Delete notebook…", "×", () => DeleteNotebookAsync(summary)));
        button.ContextMenu = menu;
        menu.IsOpen = true;
    }

    private async Task RenameNotebookAsync(NoteSummary summary)
    {
        string? title = PromptForNotebookTitle(summary.Title);
        if (title is null) return;
        if (_document?.Id == summary.Id)
        {
            _document.Title = title;
            _restoring = true;
            try { TitleBox.Text = title; }
            finally { _restoring = false; }
            RecordChange();
            await SaveCurrentAsync();
        }
        else
        {
            var package = await _notes.OpenAsync(summary.Id);
            if (package is null) throw new FileNotFoundException("Notebook missing.");
            package.Document.Title = title;
            package.Document.UpdatedUtc = DateTimeOffset.UtcNow;
            await _notes.SaveAsync(package);
        }
        await RefreshListAsync();
        _viewModel.StatusText = $"Renamed notebook to '{title}'";
    }

    private string? PromptForNotebookTitle(string current)
    {
        var input = new TextBox
        {
            Text = current, MaxLength = 120, FontSize = 14,
            Margin = new Thickness(0, 0, 0, 14)
        };
        var ok = new Button { Content = "Rename", Width = 90, Height = 34, IsDefault = true };
        var cancel = new Button { Content = "Cancel", Width = 86, Height = 34, IsCancel = true };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        buttons.Children.Add(cancel); buttons.Children.Add(ok);
        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock
        {
            Text = "Notebook name", FontSize = 17, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 10)
        });
        panel.Children.Add(input); panel.Children.Add(buttons);
        var dialog = new Window
        {
            Owner = this, Title = "Rename notebook", Content = panel,
            Width = 390, Height = 170, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false, Background = UiBrush("AppBackgroundBrush")
        };
        ok.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(input.Text)) dialog.DialogResult = true;
        };
        input.Loaded += (_, _) => { input.Focus(); input.SelectAll(); };
        return dialog.ShowDialog() == true ? input.Text.Trim() : null;
    }

    private async void New_Click(object sender, RoutedEventArgs e) =>
        await Safely(async () =>
        {
            await SaveCurrentAsync();
            LoadPackage(await _notes.CreateAsync());
            await RefreshListAsync();
        });

    private void NewNotebookMenu_Click(object sender, RoutedEventArgs e) =>
        OpenGroupMenu(sender);

    private async void Save_Click(object sender, RoutedEventArgs e) =>
        await Safely(async () => { await SaveCurrentAsync(); await RefreshListAsync(); });

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        await Safely(() => DeleteNotebookAsync(
            new NoteSummary(_document.Id, _document.Title, _document.UpdatedUtc)));
    }

    private async Task DeleteNotebookAsync(NoteSummary summary)
    {
        if (MessageBox.Show(this, $"Delete '{summary.Title}' and its local backups?",
                "Delete notebook", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                MessageBoxResult.No) != MessageBoxResult.Yes) return;
        bool deletingCurrent = _document?.Id == summary.Id;
        await _notes.DeleteAsync(summary.Id);
        if (deletingCurrent)
        {
            var existing = await _notes.ListAsync();
            var opened = existing.Count > 0
                ? await _notes.OpenAsync(existing[0].Id)
                : await _notes.CreateAsync();
            if (opened is null) throw new FileNotFoundException("Cannot load notebook.");
            LoadPackage(opened);
        }
        await RefreshListAsync();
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

    private async Task ExportNotebookAsync(NoteSummary summary)
    {
        if (_document?.Id == summary.Id) await SaveCurrentAsync();
        var dialog = new SaveFileDialog
        {
            Filter = "MathNote notebook (*.mathnote)|*.mathnote",
            FileName = SafeFileName(summary.Title) + ".mathnote"
        };
        if (dialog.ShowDialog(this) != true) return;
        await _notes.ExportAsync(summary.Id, dialog.FileName);
        _viewModel.StatusText = "Editable notebook exported";
    }

    private async void Pdf_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        IReadOnlyList<int>? selectedPages = PromptForPdfPages(_document.PageCount);
        if (selectedPages is null) return;
        var dialog = new SaveFileDialog
        {
            Filter = "PDF document (*.pdf)|*.pdf",
            FileName = SafeFileName(_document.Title) + ".pdf"
        };
        if (dialog.ShowDialog(this) != true) return;
        await Safely(async () =>
        {
            await SaveCurrentAsync();
            BoardHost.UpdateLayout();
            var pages = new List<PdfPageExporter.ExportPage>();
            try
            {
                foreach (int p in selectedPages)
                {
                    _forcedPdfBackgroundPage = p;
                    RenderNotebook();
                    BoardHost.UpdateLayout();
                    // Draw only this physical page, not the gaps between note pages.
                    double top = PageTop(p);
                    double pageHeight = PageHeightAt(p);
                    NotebookPage metadata = PageAt(p);
                    BitmapSource image = RenderPageForExport(p, metadata, 240);
                    pages.Add(new PdfPageExporter.ExportPage(image, metadata.WidthPoints, metadata.HeightPoints));
                }
            }
            finally { _forcedPdfBackgroundPage = null; RenderNotebook(); }
            PdfPageExporter.ExportPages(pages, dialog.FileName);
            _viewModel.StatusText = $"Exported {selectedPages.Count} PDF page(s)";
        });
    }

    private BitmapSource RenderPageForExport(int page, NotebookPage metadata, double targetDpi)
    {
        double top = PageTop(page);
        double pageHeight = PageHeightAt(page);

        // Size the bitmap from the physical PDF page, not from the 920-DIP editor canvas.
        // Merely changing RenderTargetBitmap's DPI metadata leaves the same number of pixels
        // and was the reason previous exports looked soft. The target rectangle below really
        // re-renders WPF text, ink and geometry at print resolution.
        double idealWidth = metadata.WidthPoints / 72d * targetDpi;
        double idealHeight = metadata.HeightPoints / 72d * targetDpi;
        const double maximumSide = 7_200;
        const double maximumPixels = 28_000_000;
        double safetyScale = System.Math.Min(1,
            System.Math.Min(maximumSide / System.Math.Max(1, idealWidth),
                maximumSide / System.Math.Max(1, idealHeight)));
        safetyScale = System.Math.Min(safetyScale,
            System.Math.Sqrt(maximumPixels / System.Math.Max(1, idealWidth * idealHeight)));
        int pixelWidth = System.Math.Max(1, (int)System.Math.Round(idealWidth * safetyScale));
        int pixelHeight = System.Math.Max(1, (int)System.Math.Round(idealHeight * safetyScale));

        var visual = new DrawingVisual();
        using (DrawingContext context = visual.RenderOpen())
        {
            DrawPageLayers(context, top, pageHeight,
                new Rect(0, 0, pixelWidth, pixelHeight));
        }

        var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private void DrawPageLayers(
        DrawingContext context, double top, double pageHeight, Rect target)
    {
        foreach (Visual layer in new Visual[]
                 { PaperLayer, ObjectLayer, Board, PdfContrastLayer, ContentLayer })
        {
            var brush = new VisualBrush(layer)
            {
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, top, PageWidth, pageHeight),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewport = target,
                Stretch = Stretch.Fill
            };
            context.DrawRectangle(brush, null, target);
        }
    }

    private IReadOnlyList<int>? PromptForPdfPages(int pageCount)
    {
        var all = new RadioButton
        {
            Content = $"All pages (1–{pageCount})", IsChecked = true,
            FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10)
        };
        var selected = new RadioButton
        {
            Content = "Selected pages", Margin = new Thickness(0, 0, 0, 7)
        };
        var input = new TextBox
        {
            Text = "1", IsEnabled = false, FontSize = 14,
            ToolTip = "Use commas for separate pages and a hyphen for a range."
        };
        var error = new TextBlock
        {
            Foreground = UiBrush("DangerBrush"), Margin = new Thickness(0, 7, 0, 0),
            TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed
        };
        selected.Checked += (_, _) => { input.IsEnabled = true; input.Focus(); input.SelectAll(); };
        all.Checked += (_, _) => input.IsEnabled = false;

        var ok = new Button
        {
            Content = "Continue", Width = 96, IsDefault = true,
            Margin = new Thickness(8, 0, 0, 0)
        };
        var cancel = new Button { Content = "Cancel", Width = 88, IsCancel = true };
        var dialog = new Window
        {
            Owner = this, Title = "Export PDF pages", Width = 440, Height = 315,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize, Background = UiBrush("AppBackgroundBrush")
        };
        IReadOnlyList<int>? result = null;
        ok.Click += (_, _) =>
        {
            try
            {
                result = PageRangeParser.Parse(all.IsChecked == true ? "all" : input.Text, pageCount);
                dialog.DialogResult = true;
            }
            catch (FormatException ex)
            {
                error.Text = ex.Message;
                error.Visibility = Visibility.Visible;
                input.Focus(); input.SelectAll();
            }
        };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 18, 0, 0)
        };
        buttons.Children.Add(cancel); buttons.Children.Add(ok);
        var root = new StackPanel { Margin = new Thickness(22) };
        root.Children.Add(new TextBlock
        {
            Text = "Choose pages to export", FontSize = 19, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 16)
        });
        root.Children.Add(all); root.Children.Add(selected); root.Children.Add(input);
        root.Children.Add(new TextBlock
        {
            Text = "How to enter pages: 1,3-5 exports pages 1, 3, 4 and 5.\nYou can also enter a single page, for example 2.",
            Foreground = UiBrush("TextSecondaryBrush"), FontSize = 12, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0)
        });
        root.Children.Add(error); root.Children.Add(buttons); dialog.Content = root;
        return dialog.ShowDialog() == true ? result : null;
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
        _forcedPdfBackgroundPage = page;
        try
        {
            RenderNotebook();
            BoardHost.UpdateLayout();
            double top = PageTop(page);
            double pageHeight = PageHeightAt(page);
            var visual = new DrawingVisual();
            using (DrawingContext context = visual.RenderOpen())
            {
                DrawPageLayers(context, top, pageHeight,
                    new Rect(0, 0, PageWidth, pageHeight));
            }
            var bitmap = new RenderTargetBitmap((int)PageWidth, (int)System.Math.Round(pageHeight), 144, 144, PixelFormats.Pbgra32);
            bitmap.Render(visual); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(dialog.FileName); encoder.Save(stream);
        }
        finally { _forcedPdfBackgroundPage = null; RenderNotebook(); }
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

    private void Toolbar_PreviewStylusDown(object sender, StylusDownEventArgs e)
    {
        ButtonBase? button = FindAncestor<ButtonBase>(e.OriginalSource as DependencyObject);
        if (button is not { IsEnabled: true, IsVisible: true }) return;

        // A group menu opened on pen-down is commonly dismissed again by the
        // matching pen-up packet. Mirror normal mouse semantics: arm on down and
        // activate on up, without changing the canvas pressure pipeline.
        _toolbarStylusButton = button;
        button.Focus();
        button.CaptureStylus();
        e.Handled = true;
    }

    private void Toolbar_PreviewStylusUp(object sender, StylusEventArgs e)
    {
        ButtonBase? armed = _toolbarStylusButton;
        _toolbarStylusButton = null;
        if (armed is null) return;
        Point release = e.GetPosition(armed);
        bool releasedInside = release.X >= 0 && release.Y >= 0 &&
            release.X <= armed.ActualWidth && release.Y <= armed.ActualHeight;
        armed.ReleaseStylusCapture();
        if (releasedInside && armed.IsEnabled && armed.IsVisible)
            armed.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, armed));
        e.Handled = true;
    }

    private void ToolbarMenuItem_PreviewStylusUp(object sender, StylusEventArgs e)
    {
        if (sender is not MenuItem { IsEnabled: true } item || item.HasItems) return;
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, item));

        ItemsControl? owner = ItemsControl.ItemsControlFromItemContainer(item);
        while (owner is MenuItem parent)
            owner = ItemsControl.ItemsControlFromItemContainer(parent);
        if (owner is ContextMenu menu) menu.IsOpen = false;
        e.Handled = true;
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current is not null && current is not T)
            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        return current as T;
    }

    private void QuickInkColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string hex }) return;
        Color color;
        try { color = (Color)ColorConverter.ConvertFromString(hex); }
        catch (FormatException) { return; }

        bool highlighter = _tool == ToolMode.Highlighter;
        if (highlighter) _highlighterColor = color;
        else _penColor = color;
        if (_tool is ToolMode.Pen or ToolMode.Highlighter) ApplyInkStyle();
        else UpdateInkToolVisuals();
        SaveInkPreferences();
        _viewModel.StatusText = highlighter
            ? $"Highlighter colour: {hex}"
            : $"Pen colour: {hex}";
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
            Button button when ReferenceEquals(button, InkGroupButton) => ToolMode.Pen,
            Button button when ReferenceEquals(button, PointGroupButton) => ToolMode.Point,
            Button button when ReferenceEquals(button, LineGroupButton) => ToolMode.Line,
            Button button when ReferenceEquals(button, RelationGroupButton) => ToolMode.Perpendicular,
            Button button when ReferenceEquals(button, PolygonGroupButton) => ToolMode.Polygon,
            Button button when ReferenceEquals(button, CircleGroupButton) => ToolMode.Circle,
            Button button when ReferenceEquals(button, ConicGroupButton) => ToolMode.Ellipse,
            Button button when ReferenceEquals(button, MeasureGroupButton) => ToolMode.Angle,
            Button button when ReferenceEquals(button, TransformGroupButton) => ToolMode.ReflectLine,
            Button button when ReferenceEquals(button, ViewGroupButton) => ToolMode.Pan,
            Button button when ReferenceEquals(button, InsertGroupButton) => ToolMode.Text,
            _ => null
        };
        if (tool is ToolMode selected) SetTool(selected);
        OpenGroupMenu(sender);
    }

    private void RememberGroupTool(ToolMode tool)
    {
        if (tool is ToolMode.Move or ToolMode.Delete) _moveGroupTool = tool;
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
        else if (tool == ToolMode.Text) _insertGroupTool = tool;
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
        SetGroupIcon(InsertGroupButton, _insertGroupTool);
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

    private bool _sidebarVisible;

    private void SidebarToggle_Click(object sender, RoutedEventArgs e)
    {
        ToggleSidebar();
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
        FinishRegionEraseHistory();
        _regionEraseGesture = false;
        if (_graphEditMode) CloseGraphEditor(false);
        _selectedGraphId = null;
        _tool = tool;
        _stylusEraseButtonDown = false;
        _mouseRightInkErase = false;
        if (tool != ToolMode.InkSelect && Board.GetSelectedStrokes().Count > 0)
            Board.Select(new StrokeCollection());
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
        if (tool == ToolMode.InkSelect)
            Board.EditingMode = InkCanvasEditingMode.None;
        Board.EditingMode = tool switch
        {
            ToolMode.Pen or ToolMode.Highlighter => InkCanvasEditingMode.Ink,
            ToolMode.Eraser => InkCanvasEditingMode.EraseByStroke,
            ToolMode.RegionEraser => InkCanvasEditingMode.EraseByPoint,
            ToolMode.InkSelect => InkCanvasEditingMode.Select,
            _ => InkCanvasEditingMode.None
        };
        _inkSelectionNeedsRearm = false;
        if (tool == ToolMode.RegionEraser)
            Board.EraserShape = new EllipseStylusShape(22, 22);
        Board.Cursor = tool is ToolMode.Pen or ToolMode.Highlighter ? Cursors.Pen :
                       tool is ToolMode.Eraser or ToolMode.RegionEraser ? Cursors.Cross :
                       tool is ToolMode.Pan ? Cursors.SizeAll : Cursors.Arrow;
        ApplyInkStyle();
        UpdateToolGroupState();
        UpdateToolHint(tool);
        if (_document is not null)
            _viewModel.StatusText = tool switch
            {
                ToolMode.Move => "Move: drag a named point or figure; right-drag empty paper to box-select",
                ToolMode.Pen => "Pen: write normally; hold the pen side button or use the eraser tip to erase",
                ToolMode.Highlighter => "Highlighter: mark normally; hold the pen side button or use the eraser tip to erase",
                ToolMode.RegionEraser => "Region eraser: drag across ink to erase only the touched area",
                ToolMode.Delete => "Delete: click a point or figure (linked geometry is also removed)",
                ToolMode.ViewDelete => "Delete: click a point or figure (linked geometry is also removed)",
                ToolMode.Triangle => "Triangle: click three vertices (existing points snap)",
                ToolMode.Polygon => "Polygon: click vertices, then click the first point again to close",
                ToolMode.Circle => "Circle: select center, then a point on the circumference",
                ToolMode.CircleThreePoints => "Circle through 3 points: select three non-collinear points",
                ToolMode.Compass => "Compass: select a segment, circle, or two points to copy a radius",
                ToolMode.Midpoint => "Center: click two points, a polygon, or a circle",
                ToolMode.Point => "Point: click empty paper, an object, or a crossing to create the appropriate point",
                ToolMode.PointOnObject => "Point: click empty paper for a free point, or click a line or circle for a constrained point",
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
                ToolMode.Text => "Text box: click the page, then enter text",
                _ => $"Tool: {tool}"
            };
        if (_document is not null) RenderNotebook();
    }

    private void UpdateToolHint(ToolMode tool)
    {
        if (!_uiPreferences.ShowContextualGuidance)
        {
            _toolHintTimer.Stop();
            ToolHint.Visibility = Visibility.Collapsed;
            return;
        }
        (string title, string body) = tool switch
        {
            ToolMode.Move => ("Select", "Click or drag an object. Ctrl/Shift-click builds a group; right-drag empty paper to box-select; right-click an object for actions."),
            ToolMode.Delete => ("Delete", "Click a point or object to remove it and dependent objects."),
            ToolMode.ViewDelete => ("Delete", "Click a point or object to remove it and dependent objects."),
            ToolMode.Pen => ("Pen", "Left-drag to write. Hold the right mouse button to erase complete strokes or geometry."),
            ToolMode.Highlighter => ("Highlighter", "Left-drag to highlight. Hold the right mouse button to erase."),
            ToolMode.Eraser => ("Eraser", "Touch a continuous ink stroke to remove the whole stroke, or drag across geometry to delete objects."),
            ToolMode.RegionEraser => ("Region eraser", "Drag across handwriting to remove only the touched area. Geometry stays unchanged."),
            ToolMode.InkSelect => ("Select ink", "Drag a selection around handwritten strokes."),
            ToolMode.Point => ("Point", "Click empty paper for a free point, an object for a constrained point, or a crossing for an intersection."),
            ToolMode.PointOnObject => ("Point", "Click empty paper for a free point, or click a line, segment, ray, or circle for a point that moves along it."),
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
            ToolMode.Text => ("Text box", "Click anywhere on a page to insert an editable text box."),
            _ => (tool.ToString(), "")
        };
        ToolHintTitle.Text = title;
        ToolHintBody.Text = body;
        ToolHint.Visibility = Visibility.Visible;
        _toolHintTimer.Stop();
        _toolHintTimer.Start();
    }

    private void ApplyInitialEditorView()
    {
        if (_document is null) return;

        // Start in a distraction-free, width-fitted reading view. This is only
        // applied once per app session so switching notebooks does not discard
        // a zoom level or sidebar state deliberately chosen by the user.
        _sidebarVisible = _uiPreferences.SidebarVisible;
        _sidebarHiddenByResponsiveLayout = false;
        ApplySidebarLayout();
        UpdateLayout();
        double viewportWidth = BoardScroller.ViewportWidth > 0
            ? BoardScroller.ViewportWidth
            : System.Math.Max(PageWidth, ActualWidth);
        SetZoom((viewportWidth - 84) / PageWidth);
        BoardScroller.UpdateLayout();
        BoardScroller.ScrollToHorizontalOffset(0);
        BoardScroller.ScrollToVerticalOffset(0);
        _lastBoardVerticalOffset = 0;
    }

    private void UpdateToolGroupState()
    {
        static void SetState(Button button, bool selected)
        {
            button.SetResourceReference(
                Control.BackgroundProperty,
                selected ? "AccentSoftBrush" : "SurfaceSubtleBrush");
            button.SetResourceReference(
                Control.BorderBrushProperty,
                selected ? "AccentPrimaryBrush" : "SurfaceBorderBrush");
            button.SetResourceReference(
                Control.ForegroundProperty,
                selected ? "AccentPrimaryBrush" : "TextPrimaryBrush");
        }

        SetState(MoveGroupButton, _tool is ToolMode.Move or ToolMode.Delete);
        SetState(NotePenButton, _tool == ToolMode.Pen);
        SetState(NoteHighlighterButton, _tool == ToolMode.Highlighter);
        SetState(NoteEraserButton, _tool == ToolMode.Eraser);
        SetState(NoteRegionEraserButton, _tool == ToolMode.RegionEraser);
        SetState(NoteInkSelectButton, _tool == ToolMode.InkSelect);
        SetState(InkGroupButton, _tool is ToolMode.Pen or ToolMode.Highlighter or ToolMode.Eraser or ToolMode.RegionEraser or ToolMode.InkSelect);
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
        SetState(InsertGroupButton, _tool == ToolMode.Text);
        UpdateInkToolVisuals();
    }

    private void ApplyInkStyle()
    {
        var attrs = Board.DefaultDrawingAttributes.Clone();
        bool pen = _tool == ToolMode.Pen;
        bool highlighter = _tool == ToolMode.Highlighter;
        attrs.Color = highlighter ? _highlighterColor : _penColor;
        attrs.IsHighlighter = highlighter;
        attrs.Width = highlighter ? _highlighterWidth : _penWidth;
        attrs.Height = highlighter ? _highlighterWidth : _penWidth;
        attrs.FitToCurve = true;
        attrs.IgnorePressure = !pen || !_penPressureEnabled;
        Board.ConfigurePressure(pen && _penPressureEnabled, _penPressureProfile);
        Board.DefaultDrawingAttributes = attrs;
        UpdateInkToolVisuals();
    }

    private void Board_SelectionChanged(object? sender, EventArgs e)
    {
        UpdateInkSelectionHandles();
        UpdateContextualFloatingBar();
        if (_tool != ToolMode.InkSelect) return;
        int count = Board.GetSelectedStrokes().Count;
        if (!_rearmingInkSelection)
            _inkSelectionNeedsRearm = count == 0;
        _viewModel.StatusText = count == 0
            ? "Select ink: drag around one or more strokes"
            : count == 1 ? "1 ink stroke selected" : $"{count} ink strokes selected";
    }

    private void RearmInkSelectionMode()
    {
        if (_tool != ToolMode.InkSelect || !_inkSelectionNeedsRearm) return;
        _rearmingInkSelection = true;
        try
        {
            // Reassigning Select to itself does not reset WPF's internal
            // SelectionEditingBehavior. Cycling through None creates a fresh
            // lasso behavior after an empty-paper click clears the selection.
            if (Board.IsMouseCaptured) Board.ReleaseMouseCapture();
            Board.EditingMode = InkCanvasEditingMode.None;
            _nativeInkSelectionAdorner = null;
            Board.EditingMode = InkCanvasEditingMode.Select;
            Board.Focus();
            _inkSelectionNeedsRearm = false;
        }
        finally { _rearmingInkSelection = false; }
    }

    private void DismissInkSelection(bool rearm)
    {
        _inkSelectionBeforeEdit = null;
        if (Board.GetSelectedStrokes().Count > 0)
            Board.Select(new StrokeCollection());
        InkSelectionOverlay.Children.Clear();
        _inkResizeHandles.Clear();
        _inkSelectionBorder = null;
        _inkRotationStem = null;
        _inkRotationHandle = null;
        _contextualFloatingBar = null;
        SetNativeInkSelectionChromeHidden(false);
        _inkSelectionNeedsRearm = rearm && _tool == ToolMode.InkSelect;
        if (_inkSelectionNeedsRearm) ScheduleInkSelectionRearm();
    }

    private void ScheduleInkSelectionRearm()
    {
        if (_tool != ToolMode.InkSelect || !_inkSelectionNeedsRearm) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (_tool == ToolMode.InkSelect && Board.GetSelectedStrokes().Count == 0)
                RearmInkSelectionMode();
        });
    }

    private void Board_SelectionResizing(object? sender, InkCanvasSelectionEditingEventArgs e)
    {
        CaptureInkSelectionBeforeEdit();
        Rect oldBounds = e.OldRectangle;
        Rect proposed = e.NewRectangle;
        if (oldBounds.Width < 0.5 || oldBounds.Height < 0.5) return;

        double widthChange = System.Math.Abs(proposed.Width - oldBounds.Width);
        double heightChange = System.Math.Abs(proposed.Height - oldBounds.Height);
        // A corner grip changes both dimensions. Side grips deliberately remain
        // free so the user can stretch one axis, matching familiar ink editors.
        if (widthChange < 0.25 || heightChange < 0.25) return;

        double scaleX = proposed.Width / oldBounds.Width;
        double scaleY = proposed.Height / oldBounds.Height;
        double scale = System.Math.Abs(scaleX - 1) >= System.Math.Abs(scaleY - 1) ? scaleX : scaleY;
        scale = System.Math.Max(0.05, scale);
        double width = oldBounds.Width * scale;
        double height = oldBounds.Height * scale;

        bool leftGrip = System.Math.Abs(proposed.Left - oldBounds.Left) >
                        System.Math.Abs(proposed.Right - oldBounds.Right);
        bool topGrip = System.Math.Abs(proposed.Top - oldBounds.Top) >
                       System.Math.Abs(proposed.Bottom - oldBounds.Bottom);
        double x = leftGrip ? oldBounds.Right - width : oldBounds.Left;
        double y = topGrip ? oldBounds.Bottom - height : oldBounds.Top;
        e.NewRectangle = new Rect(x, y, width, height);
    }

    private void UpdateInkSelectionHandles()
    {
        if (InkSelectionOverlay is null) return;
        if (_inkHandleResizing || _inkRotating)
        {
            PositionInkResizeHandles();
            return;
        }

        InkSelectionOverlay.Children.Clear();
        _inkResizeHandles.Clear();
        _inkSelectionBorder = null;
        _inkRotationStem = null;
        _inkRotationHandle = null;
        if (_tool != ToolMode.InkSelect || Board.GetSelectedStrokes().Count == 0)
        {
            SetNativeInkSelectionChromeHidden(false);
            return;
        }

        SetNativeInkSelectionChromeHidden(true);
        Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
        {
            if (_tool == ToolMode.InkSelect && Board.GetSelectedStrokes().Count > 0)
                SetNativeInkSelectionChromeHidden(true);
        });

        _inkSelectionBorder = new System.Windows.Shapes.Rectangle
        {
            Fill = Brushes.Transparent,
            Stroke = Brushes.Black,
            StrokeThickness = 1,
            StrokeDashArray = new DoubleCollection { 4.5, 4.5 },
            StrokeDashOffset = 2.25,
            IsHitTestVisible = false
        };
        Panel.SetZIndex(_inkSelectionBorder, 999);
        InkSelectionOverlay.Children.Add(_inkSelectionBorder);

        _inkRotationStem = new System.Windows.Shapes.Line
        {
            Stroke = BrushOf("#4F46E5"), StrokeThickness = 1.5,
            IsHitTestVisible = false
        };
        Panel.SetZIndex(_inkRotationStem, 999);
        InkSelectionOverlay.Children.Add(_inkRotationStem);
        _inkRotationHandle = new System.Windows.Shapes.Ellipse
        {
            Width = 18, Height = 18, Fill = Brushes.White,
            Stroke = BrushOf("#4F46E5"), StrokeThickness = 2.5,
            Cursor = Cursors.Hand, ToolTip = "Rotate selection"
        };
        _inkRotationHandle.PreviewMouseLeftButtonDown += BeginInkRotation;
        _inkRotationHandle.PreviewMouseMove += InkRotationHandle_MouseMove;
        _inkRotationHandle.PreviewMouseLeftButtonUp += InkRotationHandle_MouseLeftButtonUp;
        Panel.SetZIndex(_inkRotationHandle, 1001);
        InkSelectionOverlay.Children.Add(_inkRotationHandle);

        foreach (InkResizeHandle handleKind in Enum.GetValues<InkResizeHandle>())
        {
            bool corner = handleKind is InkResizeHandle.TopLeft or InkResizeHandle.TopRight or
                InkResizeHandle.BottomRight or InkResizeHandle.BottomLeft;
            FrameworkElement handle = corner
                ? new System.Windows.Shapes.Ellipse()
                : new System.Windows.Shapes.Rectangle { RadiusX = 1.5, RadiusY = 1.5 };
            handle.Width = corner ? 18 : 10;
            handle.Height = corner ? 18 : 10;
            if (handle is System.Windows.Shapes.Shape shape)
            {
                shape.Fill = Brushes.White;
                shape.Stroke = BrushOf("#4F46E5");
                shape.StrokeThickness = corner ? 2.5 : 1.5;
            }
            handle.Cursor = handleKind switch
            {
                InkResizeHandle.TopLeft or InkResizeHandle.BottomRight => Cursors.SizeNWSE,
                InkResizeHandle.TopRight or InkResizeHandle.BottomLeft => Cursors.SizeNESW,
                InkResizeHandle.Top or InkResizeHandle.Bottom => Cursors.SizeNS,
                _ => Cursors.SizeWE
            };
            handle.ToolTip = corner
                ? "Resize proportionally"
                : handleKind is InkResizeHandle.Top or InkResizeHandle.Bottom
                    ? "Resize height"
                    : "Resize width";
            handle.Tag = handleKind;
            handle.PreviewMouseLeftButtonDown += BeginInkResize;
            handle.PreviewMouseMove += InkResizeHandle_MouseMove;
            handle.PreviewMouseLeftButtonUp += InkResizeHandle_MouseLeftButtonUp;
            Panel.SetZIndex(handle, 1000);
            _inkResizeHandles.Add(handle);
            InkSelectionOverlay.Children.Add(handle);
        }
        PositionInkResizeHandles();
    }

    private void PositionInkResizeHandles()
    {
        if (_inkResizeHandles.Count != 8 || Board.GetSelectedStrokes().Count == 0) return;
        Rect bounds = Board.GetSelectionBounds();
        bounds.Inflate(InkSelectionChromePadding, InkSelectionChromePadding);
        if (_inkSelectionBorder is not null)
        {
            Canvas.SetLeft(_inkSelectionBorder, bounds.Left);
            Canvas.SetTop(_inkSelectionBorder, bounds.Top);
            _inkSelectionBorder.Width = bounds.Width;
            _inkSelectionBorder.Height = bounds.Height;
        }
        Point[] positions =
        [
            bounds.TopLeft,
            new(bounds.Left + bounds.Width / 2, bounds.Top),
            bounds.TopRight,
            new(bounds.Right, bounds.Top + bounds.Height / 2),
            bounds.BottomRight,
            new(bounds.Left + bounds.Width / 2, bounds.Bottom),
            bounds.BottomLeft,
            new(bounds.Left, bounds.Top + bounds.Height / 2)
        ];
        for (int index = 0; index < _inkResizeHandles.Count; index++)
        {
            FrameworkElement handle = _inkResizeHandles[index];
            Canvas.SetLeft(handle, positions[index].X - handle.Width / 2);
            Canvas.SetTop(handle, positions[index].Y - handle.Height / 2);
        }
        double rotationY = System.Math.Max(10, bounds.Top - 34);
        if (_inkRotationStem is not null)
        {
            _inkRotationStem.X1 = bounds.Left + bounds.Width / 2;
            _inkRotationStem.Y1 = bounds.Top;
            _inkRotationStem.X2 = bounds.Left + bounds.Width / 2;
            _inkRotationStem.Y2 = rotationY + 9;
        }
        if (_inkRotationHandle is not null)
        {
            Canvas.SetLeft(_inkRotationHandle, bounds.Left + bounds.Width / 2 - _inkRotationHandle.Width / 2);
            Canvas.SetTop(_inkRotationHandle, rotationY);
        }
    }

    private void BeginInkRotation(object sender, MouseButtonEventArgs e)
    {
        StrokeCollection selected = Board.GetSelectedStrokes();
        if (_tool != ToolMode.InkSelect || selected.Count == 0 || sender is not FrameworkElement handle) return;
        Rect bounds = Board.GetSelectionBounds();
        _inkRotationCenter = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
        Point pointer = e.GetPosition(Board);
        _inkRotationLastAngle = System.Math.Atan2(pointer.Y - _inkRotationCenter.Y, pointer.X - _inkRotationCenter.X);
        _inkRotationStrokes = selected;
        CaptureInkSelectionBeforeEdit();
        _inkRotating = true;
        handle.CaptureMouse();
        e.Handled = true;
    }

    private void InkRotationHandle_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_inkRotating || _inkRotationStrokes is null || e.LeftButton != MouseButtonState.Pressed) return;
        Point pointer = e.GetPosition(Board);
        double angle = System.Math.Atan2(pointer.Y - _inkRotationCenter.Y, pointer.X - _inkRotationCenter.X);
        double delta = angle - _inkRotationLastAngle;
        while (delta > System.Math.PI) delta -= 2 * System.Math.PI;
        while (delta < -System.Math.PI) delta += 2 * System.Math.PI;
        if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
        {
            double snapped = System.Math.Round(angle / (System.Math.PI / 12)) * (System.Math.PI / 12);
            delta = snapped - _inkRotationLastAngle;
            angle = snapped;
        }
        if (System.Math.Abs(delta) < 0.0002) return;
        var transform = Matrix.Identity;
        transform.RotateAt(delta * 180 / System.Math.PI, _inkRotationCenter.X, _inkRotationCenter.Y);
        foreach (Stroke stroke in _inkRotationStrokes) stroke.Transform(transform, true);
        _inkRotationLastAngle = angle;
        Board.Select(_inkRotationStrokes);
        PositionInkResizeHandles();
        e.Handled = true;
    }

    private void InkRotationHandle_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_inkRotating) return;
        if (sender is UIElement element && element.IsMouseCaptured) element.ReleaseMouseCapture();
        _inkRotating = false;
        _inkRotationStrokes = null;
        FinishInkSelectionEdit();
        e.Handled = true;
    }

    private void SetNativeInkSelectionChromeHidden(bool hidden)
    {
        _nativeInkSelectionAdorner ??= FindNativeInkSelectionAdorner(Board);
        if (_nativeInkSelectionAdorner is not null)
            _nativeInkSelectionAdorner.Opacity = hidden ? 0 : 1;
    }

    private static UIElement? FindNativeInkSelectionAdorner(DependencyObject root)
    {
        int children = VisualTreeHelper.GetChildrenCount(root);
        for (int index = 0; index < children; index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, index);
            if (child is UIElement element &&
                string.Equals(element.GetType().FullName,
                    "MS.Internal.Controls.InkCanvasSelectionAdorner",
                    StringComparison.Ordinal))
                return element;
            UIElement? nested = FindNativeInkSelectionAdorner(child);
            if (nested is not null) return nested;
        }
        return null;
    }

    private void BeginInkResize(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement handle || handle.Tag is not InkResizeHandle handleKind) return;
        var selected = Board.GetSelectedStrokes();
        if (_tool != ToolMode.InkSelect || selected.Count == 0) return;
        _activeInkResizeHandle = handleKind;
        _inkResizeStartBounds = Board.GetSelectionBounds();
        _inkResizeStartPointer = e.GetPosition(Board);
        Point draggedPoint = handleKind switch
        {
            InkResizeHandle.TopLeft => _inkResizeStartBounds.TopLeft,
            InkResizeHandle.TopRight => _inkResizeStartBounds.TopRight,
            InkResizeHandle.BottomRight => _inkResizeStartBounds.BottomRight,
            InkResizeHandle.BottomLeft => _inkResizeStartBounds.BottomLeft,
            InkResizeHandle.Top => new(_inkResizeStartBounds.Left + _inkResizeStartBounds.Width / 2, _inkResizeStartBounds.Top),
            InkResizeHandle.Right => new(_inkResizeStartBounds.Right, _inkResizeStartBounds.Top + _inkResizeStartBounds.Height / 2),
            InkResizeHandle.Bottom => new(_inkResizeStartBounds.Left + _inkResizeStartBounds.Width / 2, _inkResizeStartBounds.Bottom),
            _ => new(_inkResizeStartBounds.Left, _inkResizeStartBounds.Top + _inkResizeStartBounds.Height / 2)
        };
        _inkResizeAnchor = handleKind switch
        {
            InkResizeHandle.TopLeft => _inkResizeStartBounds.BottomRight,
            InkResizeHandle.TopRight => _inkResizeStartBounds.BottomLeft,
            InkResizeHandle.BottomRight => _inkResizeStartBounds.TopLeft,
            InkResizeHandle.BottomLeft => _inkResizeStartBounds.TopRight,
            InkResizeHandle.Top => new(_inkResizeStartBounds.Left + _inkResizeStartBounds.Width / 2, _inkResizeStartBounds.Bottom),
            InkResizeHandle.Right => new(_inkResizeStartBounds.Left, _inkResizeStartBounds.Top + _inkResizeStartBounds.Height / 2),
            InkResizeHandle.Bottom => new(_inkResizeStartBounds.Left + _inkResizeStartBounds.Width / 2, _inkResizeStartBounds.Top),
            _ => new(_inkResizeStartBounds.Right, _inkResizeStartBounds.Top + _inkResizeStartBounds.Height / 2)
        };
        _inkResizeStartVector = draggedPoint - _inkResizeAnchor;
        _inkResizeLastScaleX = 1;
        _inkResizeLastScaleY = 1;
        _inkResizeStrokes = selected;
        CaptureInkSelectionBeforeEdit();
        _inkHandleResizing = true;
        handle.CaptureMouse();
        e.Handled = true;
    }

    private void InkResizeHandle_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_inkHandleResizing || _inkResizeStrokes is null || e.LeftButton != MouseButtonState.Pressed) return;
        Vector delta = e.GetPosition(Board) - _inkResizeStartPointer;
        double scaleX = 1;
        double scaleY = 1;
        bool corner = _activeInkResizeHandle is InkResizeHandle.TopLeft or InkResizeHandle.TopRight or
            InkResizeHandle.BottomRight or InkResizeHandle.BottomLeft;
        if (corner)
        {
            Vector current = _inkResizeStartVector + delta;
            double denominator = _inkResizeStartVector.LengthSquared;
            if (denominator < 0.5) return;
            double factor = System.Math.Max(0.05,
                Vector.Multiply(current, _inkResizeStartVector) / denominator);
            scaleX = factor;
            scaleY = factor;
        }
        else if (_activeInkResizeHandle is InkResizeHandle.Left or InkResizeHandle.Right)
        {
            double direction = _activeInkResizeHandle == InkResizeHandle.Left ? -1 : 1;
            scaleX = System.Math.Max(0.05,
                (_inkResizeStartBounds.Width + direction * delta.X) / _inkResizeStartBounds.Width);
        }
        else
        {
            double direction = _activeInkResizeHandle == InkResizeHandle.Top ? -1 : 1;
            scaleY = System.Math.Max(0.05,
                (_inkResizeStartBounds.Height + direction * delta.Y) / _inkResizeStartBounds.Height);
        }

        double incrementalX = scaleX / _inkResizeLastScaleX;
        double incrementalY = scaleY / _inkResizeLastScaleY;
        if (!double.IsFinite(incrementalX) || !double.IsFinite(incrementalY) ||
            incrementalX <= 0 || incrementalY <= 0) return;

        var transform = Matrix.Identity;
        transform.ScaleAt(incrementalX, incrementalY, _inkResizeAnchor.X, _inkResizeAnchor.Y);
        foreach (Stroke stroke in _inkResizeStrokes)
            stroke.Transform(transform, true);
        _inkResizeLastScaleX = scaleX;
        _inkResizeLastScaleY = scaleY;
        Board.Select(_inkResizeStrokes);
        PositionInkResizeHandles();
        e.Handled = true;
    }

    private void InkResizeHandle_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_inkHandleResizing) return;
        if (sender is UIElement element && element.IsMouseCaptured) element.ReleaseMouseCapture();
        bool changed = System.Math.Abs(_inkResizeLastScaleX - 1) > 0.0001 ||
                       System.Math.Abs(_inkResizeLastScaleY - 1) > 0.0001;
        _inkHandleResizing = false;
        _inkResizeStrokes = null;
        _inkResizeLastScaleX = 1;
        _inkResizeLastScaleY = 1;
        if (changed) FinishInkSelectionEdit();
        else
        {
            _inkSelectionBeforeEdit = null;
            UpdateInkSelectionHandles();
        }
        e.Handled = true;
    }

    private void UpdateInkToolVisuals()
    {
        if (PenColorIndicator is null) return;
        PenColorIndicator.Background = new SolidColorBrush(_penColor);
        HighlighterColorIndicator.Background = new SolidColorBrush(_highlighterColor);
        Color active = _tool == ToolMode.Highlighter ? _highlighterColor : _penColor;
        InkSettingsColorIndicator.Fill = new SolidColorBrush(active);
        InkGroupColorIndicator.Background = new SolidColorBrush(active);
        InkGroupIcon.Content = ToolbarIconCatalog.Create(_tool switch
        {
            ToolMode.Highlighter => ToolMode.Highlighter,
            ToolMode.Eraser => ToolMode.Eraser,
            ToolMode.RegionEraser => ToolMode.RegionEraser,
            ToolMode.InkSelect => ToolMode.InkSelect,
            _ => ToolMode.Pen
        }, 27);
        if (QuickInkPalette is not null)
        {
            string activeHex = $"#{active.R:X2}{active.G:X2}{active.B:X2}";
            foreach (Button button in QuickInkPalette.Children.OfType<Button>())
            {
                bool selected = string.Equals(button.Tag as string, activeHex,
                    StringComparison.OrdinalIgnoreCase);
                button.SetResourceReference(
                    Control.BorderBrushProperty,
                    selected ? "AccentPrimaryBrush" : "SurfaceBorderBrush");
                button.SetResourceReference(
                    Control.BackgroundProperty,
                    selected ? "AccentSoftBrush" : "SurfaceSubtleBrush");
                button.BorderThickness = new Thickness(selected ? 2 : 1);
            }
        }
    }

    private sealed record PageContent(
        List<Guid> FreePointIds, List<Guid> LegacyItemIds, List<Guid> GraphIds,
        List<Guid> ThreeDIds, List<Guid> StatisticsIds, List<Guid> TextIds,
        List<Guid> ImageIds, List<Stroke> Strokes);

    private int PageIndexForY(double y)
    {
        if (_document is null) return 0;
        y = System.Math.Max(0, y);
        for (int page = 0; page < _document.PageCount; page++)
        {
            double bottom = PageTop(page) + PageHeightAt(page);
            if (y <= bottom + PageGap / 2 || page == _document.PageCount - 1) return page;
        }
        return _document.PageCount - 1;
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
        if (_document is null) return new(new(), new(), new(), new(), new(), new(), new(), new());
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
        var textIds = _document.TextWidgets
            .Where(widget => pagePredicate(PageIndexForY(widget.Y + widget.Height / 2)))
            .Select(widget => widget.Id).ToList();
        var imageIds = _document.ImageWidgets
            .Where(widget => pagePredicate(PageIndexForY(widget.Y + widget.Height / 2)))
            .Select(widget => widget.Id).ToList();
        var strokes = Board.Strokes.Where(stroke => pagePredicate(StrokePageIndex(stroke))).ToList();
        return new(pointIds, itemIds, graphIds, threeDIds, statisticsIds, textIds, imageIds, strokes);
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
        foreach (Guid id in content.TextIds)
        {
            var widget = _document.TextWidgets.FirstOrDefault(candidate => candidate.Id == id);
            if (widget is not null) widget.Y += deltaY;
        }
        foreach (Guid id in content.ImageIds)
        {
            var widget = _document.ImageWidgets.FirstOrDefault(candidate => candidate.Id == id);
            if (widget is not null) widget.Y += deltaY;
        }
        Board.Strokes.StrokesChanged -= OnStrokesChanged;
        try
        {
            var beforeInk = content.Strokes.Select(stroke => stroke.Clone()).ToList();
            var transform = new Matrix(1, 0, 0, 1, 0, deltaY);
            foreach (var stroke in content.Strokes) stroke.Transform(transform, true);
            QueueInkReplacement(beforeInk, content.Strokes);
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
                     .Concat(_document.StatisticsWorkspaces.Select(value => (value.Y, value.Height)))
                     .Concat(_document.TextWidgets.Select(value => (value.Y, value.Height)))
                     .Concat(_document.ImageWidgets.Select(value => (value.Y, value.Height))))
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

    private void RefreshPageList(int selectedPage = -1)
    {
        if (_document is null || PageList is null) return;
        selectedPage = selectedPage < 0 ? CurrentPageIndex() :
            System.Math.Clamp(selectedPage, 0, _document.PageCount - 1);
        _suppressPageList = true;
        try
        {
            if (_viewModel.Pages.Count != _document.PageCount)
            {
                _viewModel.Pages.Clear();
                for (int page = 0; page < _document.PageCount; page++)
                    _viewModel.Pages.Add(new PageListEntry(page));
            }
            PageList.SelectedItem = _viewModel.Pages.FirstOrDefault(value => value.Index == selectedPage);
            PageList.ScrollIntoView(PageList.SelectedItem);
            PageIndicatorText.Text = $"Page {selectedPage + 1} / {_document.PageCount}";
        }
        finally { _suppressPageList = false; }
    }

    private void PageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressPageList || PageList.SelectedItem is not PageListEntry page) return;
        ScrollToPage(page.Index);
    }

    private void AddPageBelow_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _document.PageCount >= MaximumPages) return;
        int current = CurrentPageIndex();
        int insertAt = current + 1;
        _autoPageAppendArmed = false;
        var laterContent = CapturePageContent(page => page >= insertAt);
        NotebookPage template = PageAt(current);
        var newPage = template.Copy();
        newPage.Id = Guid.NewGuid();
        newPage.BackgroundAssetKey = null;
        newPage.BackgroundSourceName = null;
        newPage.BackgroundSourcePage = null;
        _document.Pages.Insert(insertAt, newPage);
        _document.PageCount++;
        double span = PageHeightAt(insertAt) + PageGap;
        TranslatePageContent(laterContent, span);
        RenderNotebook();
        RecordChange();
        ScrollToPage(insertAt);
        _viewModel.StatusText = $"Inserted page {insertAt + 1}";
    }

    private void DuplicateCurrentPage_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _document.PageCount >= MaximumPages) return;
        int sourcePage = CurrentPageIndex();
        if (HasCrossPageContent(sourcePage, sourcePage))
        {
            _viewModel.StatusText = "Cannot duplicate a page while an object crosses its boundary";
            return;
        }

        int insertAt = sourcePage + 1;
        double span = PageHeightAt(sourcePage) + PageGap;
        var source = CapturePageContent(page => page == sourcePage);
        long additionalAssetBytes = source.ImageIds
            .Select(id => _document.ImageWidgets.FirstOrDefault(value => value.Id == id)?.AssetKey)
            .Where(key => key is not null && _embeddedAssets.ContainsKey(key))
            .Sum(key => _embeddedAssets[key!].LongLength);
        if (_embeddedAssets.Values.Sum(value => value.LongLength) + additionalAssetBytes > MaximumNotebookAssetBytes)
        {
            _viewModel.StatusText = "Cannot duplicate page: embedded assets would exceed 500 MB";
            return;
        }
        var sourcePoints = _document.Points
            .Where(point => PageIndexForY(PositionOf(point).Y) == sourcePage).ToList();
        var sourcePointIds = sourcePoints.Select(point => point.Id).ToHashSet();
        if (sourcePoints.Any(point => point.Parents.Any(parent => !sourcePointIds.Contains(parent))))
        {
            _viewModel.StatusText = "Cannot duplicate a page with dependencies connected to another page";
            return;
        }

        _autoPageAppendArmed = false;
        var later = CapturePageContent(page => page >= insertAt);
        TranslatePageContent(later, span);
        var duplicatedPage = PageAt(sourcePage).Copy();
        duplicatedPage.Id = Guid.NewGuid();
        _document.Pages.Insert(insertAt, duplicatedPage);
        _document.PageCount++;

        var pointMap = sourcePoints.ToDictionary(point => point.Id, _ => Guid.NewGuid());
        foreach (var original in sourcePoints)
        {
            var copy = original.Copy();
            copy.Id = pointMap[original.Id];
            copy.Y += span;
            copy.Parents = original.Parents.Select(parent => pointMap[parent]).ToList();
            copy.Trace = original.Trace.Select(value => new GeometryTracePoint { X = value.X, Y = value.Y + span }).ToList();
            _document.Points.Add(copy);
        }

        var itemMap = new Dictionary<Guid, Guid>();
        foreach (var original in _document.Geometry.Where(item =>
                     item.PointIds.Count > 0 && item.PointIds.All(sourcePointIds.Contains)).ToList())
        {
            var copy = original.Copy();
            copy.Id = Guid.NewGuid();
            itemMap[original.Id] = copy.Id;
            copy.PointIds = original.PointIds.Select(id => pointMap[id]).ToList();
            copy.Trace = original.Trace.Select(value => new GeometryTracePoint { X = value.X, Y = value.Y + span }).ToList();
            _document.Geometry.Add(copy);
        }
        foreach (Guid id in source.LegacyItemIds)
        {
            var original = _document.Geometry.FirstOrDefault(item => item.Id == id);
            if (original is null) continue;
            var copy = original.Copy();
            copy.Id = Guid.NewGuid(); copy.Y1 += span; copy.Y2 += span;
            itemMap[original.Id] = copy.Id;
            _document.Geometry.Add(copy);
        }

        foreach (var original in _document.Groups.Where(group =>
                     group.PointIds.All(sourcePointIds.Contains) && group.ItemIds.All(itemMap.ContainsKey)).ToList())
        {
            var copy = original.Copy();
            copy.Id = Guid.NewGuid();
            copy.PointIds = original.PointIds.Select(id => pointMap[id]).ToList();
            copy.ItemIds = original.ItemIds.Select(id => itemMap[id]).ToList();
            _document.Groups.Add(copy);
        }

        foreach (Guid id in source.GraphIds)
        {
            var original = _document.Graphs.FirstOrDefault(value => value.Id == id);
            if (original is null) continue;
            var copy = CloneGraphWithNewIds(original); copy.Y += span; _document.Graphs.Add(copy);
        }
        foreach (Guid id in source.ThreeDIds)
        {
            var original = _document.ThreeDWorkspaces.FirstOrDefault(value => value.Id == id);
            if (original is null) continue;
            var copy = original.Copy(); copy.Id = Guid.NewGuid(); copy.Y += span;
            foreach (var item in copy.Objects) item.Id = Guid.NewGuid();
            _document.ThreeDWorkspaces.Add(copy);
        }
        foreach (Guid id in source.StatisticsIds)
        {
            var original = _document.StatisticsWorkspaces.FirstOrDefault(value => value.Id == id);
            if (original is null) continue;
            var copy = original.Copy(); copy.Id = Guid.NewGuid(); copy.Y += span;
            _document.StatisticsWorkspaces.Add(copy);
        }
        foreach (Guid id in source.TextIds)
        {
            var original = _document.TextWidgets.FirstOrDefault(value => value.Id == id);
            if (original is null) continue;
            var copy = original.Copy(); copy.Id = Guid.NewGuid(); copy.Y += span;
            _document.TextWidgets.Add(copy);
        }
        foreach (Guid id in source.ImageIds)
        {
            var original = _document.ImageWidgets.FirstOrDefault(value => value.Id == id);
            if (original is null || !_embeddedAssets.TryGetValue(original.AssetKey, out var bytes)) continue;
            var copy = original.Copy(); copy.Id = Guid.NewGuid(); copy.Y += span;
            string extension = Path.GetExtension(original.AssetKey);
            copy.AssetKey = $"{Guid.NewGuid():N}{extension}";
            _embeddedAssets[copy.AssetKey] = bytes.ToArray();
            _document.ImageWidgets.Add(copy);
        }

        var duplicatedInk = new List<Stroke>();
        Board.Strokes.StrokesChanged -= OnStrokesChanged;
        try
        {
            foreach (var stroke in source.Strokes)
            {
                var copy = stroke.Clone();
                InkStrokeDelta.AssignNewStableId(copy);
                copy.Transform(new Matrix(1, 0, 0, 1, 0, span), true);
                if (copy.ContainsPropertyData(StrokePageIdProperty))
                    copy.RemovePropertyData(StrokePageIdProperty);
                AssignStrokePage(copy, insertAt);
                Board.Strokes.Add(copy);
                duplicatedInk.Add(copy);
            }
        }
        finally { Board.Strokes.StrokesChanged += OnStrokesChanged; }
        _queuedInkAdded.AddRange(duplicatedInk.Select(stroke => stroke.Clone()));

        ClearGeometrySelection();
        RenderNotebook();
        RecordChange();
        ScrollToPage(insertAt);
        _viewModel.StatusText = $"Duplicated page {sourcePage + 1}";
    }

    private static GraphWidget CloneGraphWithNewIds(GraphWidget original)
    {
        var copy = original.Copy();
        copy.Id = Guid.NewGuid();
        var expressionMap = copy.Expressions.ToDictionary(value => value.Id, _ => Guid.NewGuid());
        foreach (var expression in copy.Expressions) expression.Id = expressionMap[expression.Id];
        foreach (var slider in copy.Sliders) slider.Id = Guid.NewGuid();
        foreach (var analysis in copy.Analysis)
        {
            analysis.Id = Guid.NewGuid();
            if (analysis.FirstExpressionId is Guid first && expressionMap.TryGetValue(first, out Guid mappedFirst))
                analysis.FirstExpressionId = mappedFirst;
            if (analysis.SecondExpressionId is Guid second && expressionMap.TryGetValue(second, out Guid mappedSecond))
                analysis.SecondExpressionId = mappedSecond;
        }
        return copy;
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
        double removedSpan = PageHeightAt(page) + PageGap;
        var answer = MessageBox.Show(this,
            $"Delete page {page + 1} and every ink stroke or construction on it?\n\nDependent objects connected to deleted points will also be removed.",
            "Delete page", MessageBoxButton.YesNo, MessageBoxImage.Warning,
            MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;

        _autoPageAppendArmed = false;
        var pageContent = CapturePageContent(candidate => candidate == page);
        var laterContent = CapturePageContent(candidate => candidate > page);
        QueueInkRemoval(pageContent.Strokes);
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
        var removedAssets = _document.ImageWidgets
            .Where(widget => PageIndexForY(widget.Y + widget.Height / 2) == page)
            .Select(widget => widget.AssetKey).ToList();
        _document.TextWidgets.RemoveAll(widget => PageIndexForY(widget.Y + widget.Height / 2) == page);
        _document.ImageWidgets.RemoveAll(widget => PageIndexForY(widget.Y + widget.Height / 2) == page);
        foreach (string key in removedAssets)
            if (!_document.ImageWidgets.Any(widget => string.Equals(widget.AssetKey, key, StringComparison.OrdinalIgnoreCase)))
                _embeddedAssets.Remove(key);
        _document.Geometry.RemoveAll(item => item.PointIds.Count == 0 &&
            PageIndexForY((item.Y1 + item.Y2) / 2) == page);

        string? backgroundKey = PageAt(page).BackgroundAssetKey;
        _document.Pages.RemoveAt(page);
        TranslatePageContent(laterContent, -removedSpan);
        _document.PageCount--;
        if (!string.IsNullOrWhiteSpace(backgroundKey) &&
            !_document.Pages.Any(value => string.Equals(value.BackgroundAssetKey, backgroundKey, StringComparison.OrdinalIgnoreCase)) &&
            !_document.ImageWidgets.Any(value => string.Equals(value.AssetKey, backgroundKey, StringComparison.OrdinalIgnoreCase)))
            _embeddedAssets.Remove(backgroundKey);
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
        double currentSpan = PageHeightAt(current) + PageGap;
        double targetSpan = PageHeightAt(target) + PageGap;
        double currentDelta = direction > 0 ? targetSpan : -targetSpan;
        double targetDelta = direction > 0 ? -currentSpan : currentSpan;
        _autoPageAppendArmed = false;
        TranslatePageContent(currentContent, currentDelta);
        TranslatePageContent(targetContent, targetDelta);
        (_document.Pages[current], _document.Pages[target]) = (_document.Pages[target], _document.Pages[current]);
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
        int page = CurrentPageIndex();
        _document.PaperStyle = style;
        PageAt(page).PaperStyle = style;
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

    private void PenSettings_Click(object sender, RoutedEventArgs e)
    {
        string? requested = (sender as FrameworkElement)?.Tag as string;
        bool highlighter = string.Equals(requested, "Highlighter", StringComparison.OrdinalIgnoreCase) ||
                           requested is null && _tool == ToolMode.Highlighter;
        Color selectedColor = highlighter ? NormalizeHighlighterColor(_highlighterColor) : _penColor;
        double selectedWidth = highlighter ? _highlighterWidth : _penWidth;
        bool selectedPressureEnabled = _penPressureEnabled;
        InkPressureProfile selectedPressureProfile = _penPressureProfile;
        void PreviewInkStyle()
        {
            if (highlighter)
            {
                _highlighterColor = selectedColor;
                _highlighterWidth = selectedWidth;
            }
            else
            {
                _penColor = selectedColor;
                _penWidth = selectedWidth;
                _penPressureEnabled = selectedPressureEnabled;
                _penPressureProfile = selectedPressureProfile;
            }
            if ((_tool == ToolMode.Highlighter) == highlighter && _tool is ToolMode.Pen or ToolMode.Highlighter)
                ApplyInkStyle();
            else
                UpdateInkToolVisuals();
            SaveInkPreferences();
            _viewModel.StatusText = highlighter
                ? $"Highlighter saved • {_highlighterWidth:0} px"
                : _penPressureEnabled
                    ? $"Pen saved • {_penWidth:0} px • {_penPressureProfile} pressure"
                    : $"Pen saved • {_penWidth:0} px • uniform width";
        }
        string[] colors = highlighter ? HighlighterPaletteColors : PenPaletteColors;
        PressureAwareInkCanvas? pressureTest = null;
        var palette = new UniformGrid { Columns = 6, Margin = new Thickness(0, 10, 0, 18) };
        var swatches = new List<Button>();
        foreach (string hex in colors)
        {
            var swatch = new Button
            {
                Width = 44, Height = 44, Margin = new Thickness(4), Tag = hex,
                Padding = new Thickness(0), BorderThickness = new Thickness(2),
                BorderBrush = BrushOf(selectedColor == (Color)ColorConverter.ConvertFromString(hex) ? "#4F46E5" : "#E2E8F0"),
                Content = new System.Windows.Shapes.Ellipse
                {
                    Width = 26, Height = 26, Fill = BrushOf(hex),
                    Stroke = BrushOf(hex == "#FFFFFF" ? "#CBD5E1" : hex), StrokeThickness = 1
                }
            };
            swatch.Click += (_, _) =>
            {
                selectedColor = (Color)ColorConverter.ConvertFromString((string)swatch.Tag);
                foreach (var item in swatches)
                    item.BorderBrush = BrushOf(ReferenceEquals(item, swatch) ? "#4F46E5" : "#E2E8F0");
                PreviewInkStyle();
                UpdatePressureTest();
            };
            swatches.Add(swatch); palette.Children.Add(swatch);
        }
        var thickness = new Slider
        {
            Minimum = highlighter ? 8 : 1, Maximum = highlighter ? 32 : 12, Value = selectedWidth,
            TickFrequency = 1, IsSnapToTickEnabled = true, Margin = new Thickness(0, 5, 0, 0)
        };
        var valueLabel = new TextBlock { Text = $"{selectedWidth:0} px", HorizontalAlignment = HorizontalAlignment.Right };
        thickness.ValueChanged += (_, _) =>
        {
            selectedWidth = thickness.Value;
            valueLabel.Text = $"{selectedWidth:0} px";
            PreviewInkStyle();
            UpdatePressureTest();
        };
        var pressureEnabled = new CheckBox
        {
            Content = "Use pen pressure",
            IsChecked = selectedPressureEnabled,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        var pressureProfile = new ComboBox
        {
            Width = 150,
            Height = 34,
            HorizontalAlignment = HorizontalAlignment.Right,
            SelectedValuePath = "Tag"
        };
        pressureProfile.Items.Add(new ComboBoxItem { Content = "Soft", Tag = InkPressureProfile.Soft });
        pressureProfile.Items.Add(new ComboBoxItem { Content = "Balanced", Tag = InkPressureProfile.Balanced });
        pressureProfile.Items.Add(new ComboBoxItem { Content = "Firm", Tag = InkPressureProfile.Firm });
        pressureProfile.SelectedValue = selectedPressureProfile;
        pressureProfile.IsEnabled = selectedPressureEnabled;

        pressureTest = new PressureAwareInkCanvas
        {
            Height = 104,
            Background = BrushOf("#F8FAFC"),
            EditingMode = InkCanvasEditingMode.Ink,
            EditingModeInverted = InkCanvasEditingMode.EraseByStroke,
            Cursor = Cursors.Pen
        };
        var pressureMeter = new ProgressBar
        {
            Minimum = 0, Maximum = 100, Height = 7,
            Foreground = BrushOf("#4F46E5"), Background = BrushOf("#E2E8F0")
        };
        var pressureStatus = new TextBlock
        {
            Text = "Waiting for pen input…",
            Foreground = BrushOf("#64748B"), FontSize = 11,
            Margin = new Thickness(0, 5, 0, 0), TextWrapping = TextWrapping.Wrap
        };
        pressureStatus.Text = "Native Windows pen input ready • try a stroke";
        double observedPressureMin = 1;
        double observedPressureMax = 0;
        string observedPressureSource = "unknown source";
        void ReportPressure(StylusEventArgs args, bool beginStroke = false)
        {
            if (pressureTest.IsWintabPressureAvailable) return;
            if (beginStroke)
            {
                observedPressureMin = 1;
                observedPressureMax = 0;
            }
            try
            {
                StylusPointCollection points = args.GetStylusPoints(pressureTest);
                if (points.Count == 0) return;
                double pressure = points[^1].PressureFactor;
                observedPressureMin = System.Math.Min(observedPressureMin, pressure);
                observedPressureMax = System.Math.Max(observedPressureMax, pressure);
                pressureMeter.Value = pressure * 100;
                string device = args.StylusDevice?.Name ?? "Windows pen";
                observedPressureSource = device;
                pressureStatus.Text = $"Pressure {pressure * 100:0}% • {device}";
            }
            catch (InvalidOperationException)
            {
                pressureStatus.Text = "The pen packet became unavailable; try another stroke.";
            }
        }
        pressureTest.PreviewStylusDown += (_, args) => ReportPressure(args, beginStroke: true);
        pressureTest.PreviewStylusMove += (_, args) => ReportPressure(args);
        pressureTest.PreviewStylusUp += (_, args) => ReportPressure(args);
        pressureTest.NativePressureChanged += (_, args) =>
        {
            if (args.BeginsStroke)
            {
                observedPressureMin = 1;
                observedPressureMax = 0;
            }
            double pressure = args.RawPressure;
            observedPressureSource = args.Source;
            observedPressureMin = System.Math.Min(observedPressureMin, pressure);
            observedPressureMax = System.Math.Max(observedPressureMax, pressure);
            pressureMeter.Value = pressure * 100;
            pressureStatus.Text = $"Pressure {pressure * 100:0}% • {args.Source}";
            if (!args.EndsStroke) return;
            pressureStatus.Text = observedPressureMax - observedPressureMin < 0.035
                ? $"Fixed pressure {observedPressureMax * 100:0}% • {observedPressureSource}"
                : $"Pressure detected • {observedPressureMin * 100:0}%–{observedPressureMax * 100:0}% • {observedPressureSource}";
        };
        pressureTest.Loaded += (_, _) =>
        {
            pressureStatus.Text = pressureTest.IsWintabPressureAvailable
                ? $"Wintab pressure ready • {pressureTest.WintabPressureLevels:N0} levels"
                : "Windows Pointer pressure ready • try a stroke";
        };
        pressureTest.PreviewMouseLeftButtonDown += async (_, args) =>
        {
            if (args.StylusDevice is null && selectedPressureEnabled)
            {
                long mouseInputAt = Environment.TickCount64;
                await Task.Delay(120);
                if (pressureTest.LastDirectPenInputAt >= mouseInputAt - 40)
                    return;
                pressureMeter.Value = 0;
                pressureStatus.Text =
                    "Mouse-only input received • the driver did not send a pen packet for this stroke.";
            }
        };
        pressureTest.StrokeCollected += (_, _) =>
        {
            if (!selectedPressureEnabled)
            {
                pressureStatus.Text = "Pressure is off • the stroke uses a uniform width.";
                return;
            }
            if (observedPressureSource == "unknown source")
            {
                pressureMeter.Value = 0;
                pressureStatus.Text =
                    "Mouse-only input received • no pen-pressure packet was supplied by the driver.";
                return;
            }
            if (observedPressureMax - observedPressureMin < 0.035)
            {
                pressureStatus.Text =
                    $"Fixed pressure {observedPressureMax * 100:0}% • {observedPressureSource}";
            }
            else
            {
                pressureStatus.Text =
                    $"Pressure detected • {observedPressureMin * 100:0}%–{observedPressureMax * 100:0}% • {observedPressureSource}";
            }
        };
        void UpdatePressureTest()
        {
            if (pressureTest is null) return;
            var attributes = pressureTest.DefaultDrawingAttributes.Clone();
            attributes.Color = selectedColor;
            attributes.Width = selectedWidth;
            attributes.Height = selectedWidth;
            attributes.FitToCurve = true;
            attributes.IgnorePressure = !selectedPressureEnabled;
            pressureTest.ConfigurePressure(selectedPressureEnabled, selectedPressureProfile);
            pressureTest.DefaultDrawingAttributes = attributes;
            foreach (Stroke stroke in pressureTest.Strokes)
            {
                DrawingAttributes strokeAttributes = stroke.DrawingAttributes.Clone();
                strokeAttributes.Color = selectedColor;
                strokeAttributes.Width = selectedWidth;
                strokeAttributes.Height = selectedWidth;
                strokeAttributes.FitToCurve = true;
                strokeAttributes.IgnorePressure = !selectedPressureEnabled;
                stroke.DrawingAttributes = strokeAttributes;
            }
        }
        pressureEnabled.Checked += (_, _) =>
        {
            selectedPressureEnabled = true;
            pressureProfile.IsEnabled = true;
            PreviewInkStyle();
            UpdatePressureTest();
        };
        pressureEnabled.Unchecked += (_, _) =>
        {
            selectedPressureEnabled = false;
            pressureProfile.IsEnabled = false;
            PreviewInkStyle();
            UpdatePressureTest();
        };
        pressureProfile.SelectionChanged += (_, _) =>
        {
            if (pressureProfile.SelectedValue is not InkPressureProfile profile) return;
            selectedPressureProfile = profile;
            PreviewInkStyle();
            UpdatePressureTest();
        };
        UpdatePressureTest();

        var dialog = new Window
        {
            Owner = this, Title = highlighter ? "Highlighter settings" : "Pen settings", Width = 470,
            Height = highlighter ? 500 : 680,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize, Background = UiBrush("AppBackgroundBrush")
        };
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock
        {
            Text = highlighter ? "Highlighter" : "Pen",
            FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = UiBrush("TextPrimaryBrush")
        });
        root.Children.Add(new TextBlock
        {
            Text = highlighter
                ? "Choose a stable translucent marker style. Changes save automatically."
                : "Tune the pen for your handwriting and device. Changes save automatically.",
            Foreground = UiBrush("TextSecondaryBrush"), Margin = new Thickness(0, 3, 0, 18)
        });
        root.Children.Add(new TextBlock { Text = highlighter ? "Highlighter colour" : "Pen colour", FontWeight = FontWeights.SemiBold, FontSize = 14 });
        root.Children.Add(palette);
        var thicknessHeader = new Grid();
        thicknessHeader.Children.Add(new TextBlock { Text = "Thickness", FontWeight = FontWeights.SemiBold, FontSize = 14 });
        thicknessHeader.Children.Add(valueLabel);
        root.Children.Add(thicknessHeader); root.Children.Add(thickness);
        if (!highlighter)
        {
            var pressureHeader = new Grid { Margin = new Thickness(0, 20, 0, 0) };
            pressureHeader.Children.Add(pressureEnabled);
            pressureHeader.Children.Add(pressureProfile);
            root.Children.Add(pressureHeader);
            root.Children.Add(new TextBlock
            {
                Text = "Soft responds sooner to a light hand; Firm needs more force. Pressure changes stroke width in real time.",
                TextWrapping = TextWrapping.Wrap, Foreground = UiBrush("TextSecondaryBrush"),
                FontSize = 12, Margin = new Thickness(0, 7, 0, 10)
            });
            var testHeader = new Grid { Margin = new Thickness(0, 2, 0, 7) };
            testHeader.Children.Add(new TextBlock
            {
                Text = "Try your pen", FontWeight = FontWeights.SemiBold, FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center
            });
            var clearTest = new Button
            {
                Content = "Clear", Width = 62, Height = 28,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            clearTest.Click += (_, _) => pressureTest.Strokes.Clear();
            testHeader.Children.Add(clearTest);
            root.Children.Add(testHeader);
            root.Children.Add(new Border
            {
                BorderBrush = BrushOf("#CBD5E1"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10), ClipToBounds = true, Child = pressureTest
            });
            root.Children.Add(pressureMeter);
            root.Children.Add(pressureStatus);
            root.Children.Add(new TextBlock
            {
                Text = "Native Windows pen packets bypass the WPF driver parser. Mouse remains uniform; pen pressure varies from thin to thick.",
                Foreground = UiBrush("TextMutedBrush"), FontSize = 11, Margin = new Thickness(0, 6, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
        }
        dialog.Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = root
        };
        dialog.ShowDialog();
    }

    private void Undo_Click(object sender, RoutedEventArgs e) => Undo();
    private void Redo_Click(object sender, RoutedEventArgs e) => Redo();

    private void Undo()
    {
        if (_document is null) return;
        _restoring = true;
        bool changed;
        try { changed = _commandExecutor.Undo(_document); }
        finally { _restoring = false; }
        if (changed) FinishHistoryApply();
    }

    private void Redo()
    {
        if (_document is null) return;
        _restoring = true;
        bool changed;
        try { changed = _commandExecutor.Redo(_document); }
        finally { _restoring = false; }
        if (changed) FinishHistoryApply();
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) =>
        SetZoom((System.Math.Round(_zoomTarget * 100) + 1) / 100);
    private void ZoomOut_Click(object sender, RoutedEventArgs e) =>
        SetZoom((System.Math.Round(_zoomTarget * 100) - 1) / 100);

    private void FitWidth_Click(object sender, RoutedEventArgs e)
    {
        double width = BoardScroller.ViewportWidth > 0 ? BoardScroller.ViewportWidth : ActualWidth - 300;
        SetZoom((width - 84) / PageWidth);
        ScrollToPage(CurrentPageIndex());
    }

    private void FitPage_Click(object sender, RoutedEventArgs e)
    {
        double width = BoardScroller.ViewportWidth > 0 ? BoardScroller.ViewportWidth : ActualWidth - 300;
        double height = BoardScroller.ViewportHeight > 0 ? BoardScroller.ViewportHeight : ActualHeight - 160;
        int page = CurrentPageIndex();
        SetZoom(System.Math.Min((width - 84) / PageWidth, (height - 72) / PageHeightAt(page)));
        ScrollToPage(CurrentPageIndex());
    }

    private void SetZoom(double value)
    {
        double currentScale = System.Math.Max(0.0001, _scale.ScaleX);
        var boardAnchor = new Point(
            System.Math.Clamp((BoardScroller.HorizontalOffset + BoardScroller.ViewportWidth / 2 - BoardHost.Margin.Left) /
                currentScale, 0, BoardHost.Width),
            System.Math.Clamp((BoardScroller.VerticalOffset + BoardScroller.ViewportHeight / 2 - BoardHost.Margin.Top) /
                currentScale, 0, BoardHost.Height));
        var viewportAnchor = new Point(BoardScroller.ViewportWidth / 2, BoardScroller.ViewportHeight / 2);
        SetZoom(value, boardAnchor, viewportAnchor);
    }

    private void SetZoom(double value, Point boardAnchor, Point viewportAnchor)
    {
        _zoomAnimationTimer.Stop();
        value = System.Math.Clamp(value, 0.25, 2.5);
        _zoomTarget = value;
        UpdateZoomReadout(value);
        ApplyZoomFrame(value, boardAnchor, viewportAnchor);
        BeginZoomGesture();
        _zoomIdleTimer.Start();
    }

    private void QueuePointerZoom(double value, Point boardAnchor, Point viewportAnchor)
    {
        value = System.Math.Clamp(value, 0.25, 2.5);
        if (System.Math.Abs(value - _zoomTarget) < 0.0001) return;
        _zoomTarget = value;
        _zoomBoardAnchor = boardAnchor;
        _zoomViewportAnchor = viewportAnchor;
        UpdateZoomReadout(value);
        BeginZoomGesture();
        _zoomIdleTimer.Stop();
        _zoomAnimationTimer.Start();
    }

    private void ZoomAnimation_Tick(object? sender, EventArgs e)
    {
        double current = System.Math.Max(0.0001, _scale.ScaleX);
        double remaining = _zoomTarget - current;
        double next = System.Math.Abs(remaining) < 0.0005
            ? _zoomTarget
            : current + remaining * 0.34;
        ApplyZoomFrame(next, _zoomBoardAnchor, _zoomViewportAnchor);
        if (next != _zoomTarget) return;

        _zoomAnimationTimer.Stop();
        _zoomIdleTimer.Stop();
        _zoomIdleTimer.Start();
    }

    private void UpdateZoomReadout(double value)
    {
        string zoomText = $"{value:P0}";
        _viewModel.ZoomText = zoomText;
        if (ZoomPercentBox is not null && !ZoomPercentBox.IsKeyboardFocusWithin)
            ZoomPercentBox.Text = zoomText;
    }

    private void ApplyZoomFrame(double value, Point boardAnchor, Point viewportAnchor)
    {
        if (System.Math.Abs(value - _scale.ScaleX) < 0.00001) return;
        _scale.ScaleX = value;
        _scale.ScaleY = value;
        UpdateBoardScrollExtent(value);
        BoardScroller.UpdateLayout();
        BoardScroller.ScrollToHorizontalOffset(
            BoardHost.Margin.Left + boardAnchor.X * value - viewportAnchor.X);
        BoardScroller.ScrollToVerticalOffset(
            BoardHost.Margin.Top + boardAnchor.Y * value - viewportAnchor.Y);
    }

    private void BeginZoomGesture()
    {
        _zoomGestureActive = true;
        RenderOptions.SetBitmapScalingMode(BoardHost, BitmapScalingMode.LowQuality);
        _zoomIdleTimer.Stop();
    }

    private void UpdateBoardScrollExtent(double? requestedScale = null)
    {
        if (BoardScrollExtent is null || BoardHost is null) return;
        const double minimumHorizontalMargin = 34;
        const double topMargin = 28;
        const double bottomMargin = 36;
        double layoutScale = requestedScale ?? _zoomTarget;
        double scaledWidth = BoardHost.Width * layoutScale;
        double contentWidth = scaledWidth + minimumHorizontalMargin * 2;
        double contentHeight = BoardHost.Height * layoutScale + topMargin + bottomMargin;
        double viewportWidth = BoardScroller.ViewportWidth > 0
            ? BoardScroller.ViewportWidth
            : System.Math.Max(0, BoardScroller.ActualWidth);
        double extentWidth = System.Math.Max(contentWidth, viewportWidth);
        double leftMargin = System.Math.Max(minimumHorizontalMargin, (extentWidth - scaledWidth) / 2);
        BoardHost.Margin = new Thickness(leftMargin, topMargin, minimumHorizontalMargin, bottomMargin);
        BoardScrollExtent.Width = extentWidth;
        BoardScrollExtent.Height = contentHeight;
    }

    private void ApplyZoomPercentText()
    {
        string input = ZoomPercentBox.Text.Trim().TrimEnd('%').Trim();
        if (double.TryParse(input, out double percent) && double.IsFinite(percent))
            SetZoom(percent / 100);
        ZoomPercentBox.Text = $"{_zoomTarget:P0}";
    }

    private void ZoomPercentBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) =>
        ZoomPercentBox.SelectAll();

    private void ZoomPercentBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) =>
        ApplyZoomPercentText();

    private void ZoomPercentBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyZoomPercentText();
            Board.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            ZoomPercentBox.Text = $"{_zoomTarget:P0}";
            Board.Focus();
            e.Handled = true;
        }
    }

    private void ZoomPercentBox_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        double percent = System.Math.Round(_zoomTarget * 100) + (e.Delta > 0 ? 1 : -1);
        SetZoom(percent / 100);
        e.Handled = true;
    }

    private void BoardScroller_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift &&
            (Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control)
        {
            QueueBoardSmoothScroll(
                -CalibratedScrollDistance(e.Delta, ref _lastHorizontalWheelAt), 0);
            e.Handled = true;
            return;
        }

        Point position = e.GetPosition(Board);
        if (TryHandleAdvancedWheel(position, e.Delta))
        {
            e.Handled = true;
            return;
        }
        if (TryZoomSelectedGraph(position, e.Delta))
        {
            e.Handled = true;
            return;
        }

        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            Point viewportAnchor = e.GetPosition(BoardScroller);
            double factor = System.Math.Exp(e.Delta * 0.00055);
            QueuePointerZoom(_zoomTarget * factor, position, viewportAnchor);
            e.Handled = true;
            return;
        }

        QueueBoardSmoothScroll(0,
            -CalibratedScrollDistance(e.Delta, ref _lastVerticalWheelAt));
        e.Handled = true;
    }

    private void BoardScroller_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (System.Math.Abs(e.ViewportWidthChange) > 0.01) UpdateBoardScrollExtent();
        if (_zoomGestureActive) return;
        if (_restoring || _document is null || e.ViewportHeight <= 0) return;
        int visiblePage = CurrentPageIndex();
        RefreshPageList(visiblePage);
        MaterializedPageWindow nextWindow = CalculateMaterializedPageWindow();
        bool pageWindowChanged = nextWindow != _materializedPages;
        if (_forcedPdfBackgroundPage is null && !_pdfViewportRefreshPending &&
            pageWindowChanged)
        {
            _pdfViewportRefreshPending = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                _pdfViewportRefreshPending = false;
                if (_document is not null && _forcedPdfBackgroundPage is null)
                    RenderMaterializedPageDiff(CalculateMaterializedPageWindow());
            });
        }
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
        NotebookPage template = PageAt(_document.PageCount - 1);
        var page = template.Copy();
        page.Id = Guid.NewGuid();
        page.BackgroundAssetKey = null;
        page.BackgroundSourceName = null;
        page.BackgroundSourcePage = null;
        _document.Pages.Add(page);
        _document.PageCount++;
        RenderNotebook();
        RecordChange();
        _viewModel.StatusText = $"Page {_document.PageCount} created automatically";
    }

    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (HandlePhase9Shortcut(e))
        {
            e.Handled = true;
            return;
        }
        if (Keyboard.FocusedElement is not TextBoxBase &&
            Keyboard.Modifiers == ModifierKeys.None && (e.Key is Key.B or Key.E))
        {
            SetTool(e.Key == Key.E ? ToolMode.Eraser : ToolMode.Pen);
            Board.Focus();
            _viewModel.StatusText = e.Key == Key.E
                ? "Pen eraser mode"
                : "Pen writing mode";
            e.Handled = true;
            return;
        }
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
            if (Board.GetSelectedStrokes().Count > 0) Board.Select(new StrokeCollection());
            ClearGeometrySelection();
            _selectedGraphId = null;
            _selectedGraphExpressionId = null;
            _selectedGraphAnalysisId = null;
            _selectedThreeDId = null;
            _selectedStatisticsId = null;
            RenderNotebook();
            e.Handled = true;
            return;
        }
        if (e.Key is Key.Delete or Key.Back && Keyboard.FocusedElement is not TextBoxBase)
        {
            DeleteSelectedFigure();
            e.Handled = true;
            return;
        }
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control) return;
        if (e.Key == Key.V && Keyboard.FocusedElement is not TextBoxBase)
        {
            e.Handled = PasteClipboardContent();
            return;
        }
        if (e.Key == Key.S)
        {
            e.Handled = true;
            await Safely(async () => { await SaveCurrentAsync(); await RefreshListAsync(); });
        }
        else if (Keyboard.FocusedElement is not TextBoxBase)
        {
            if (e.Key == Key.Z) { Undo(); e.Handled = true; }
            if (e.Key == Key.Y) { Redo(); e.Handled = true; }
            if (e.Key == Key.D) { DuplicateContextualSelection(); e.Handled = true; }
        }
    }

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        PersistWindowPreferences();
        if (_closing || !_dirty) return;
        e.Cancel = true;
        await Safely(SaveCurrentAsync);
        if (_dirty) return;
        _closing = true;
        if (!IsVisible || System.Windows.Application.Current.Dispatcher.HasShutdownStarted) return;
        _ = Dispatcher.BeginInvoke(() =>
        {
            if (IsVisible) Close();
        }, DispatcherPriority.Background);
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
