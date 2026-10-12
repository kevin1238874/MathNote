using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using MathNote.Domain;
using MathNote.Math;
using Microsoft.Win32;

namespace MathNote.Desktop;

/// <summary>Phase 4 workspaces: symbolic CAS, lightweight 3D and statistics.</summary>
public partial class MainWindow
{
    private Guid? _selectedThreeDId;
    private Guid? _selectedStatisticsId;
    private bool _advancedDragging;
    private bool _advancedOrbiting;
    private bool _advancedPanning;
    private bool _advancedResizing;
    private Point _advancedStart;
    private double _advancedX;
    private double _advancedY;
    private double _advancedYaw;
    private double _advancedPitch;
    private double _advancedPanX;
    private double _advancedPanY;
    private double _advancedWidth;
    private double _advancedHeight;

    private ThreeDWidget? SelectedThreeD =>
        _document?.ThreeDWorkspaces.FirstOrDefault(value => value.Id == _selectedThreeDId);
    private StatisticsWidget? SelectedStatistics =>
        _document?.StatisticsWorkspaces.FirstOrDefault(value => value.Id == _selectedStatisticsId);

    private void MathLabGroup_Click(object sender, RoutedEventArgs e)
    {
        MathLabPanel.Visibility = Visibility.Visible;
        GraphEditorPanel.Visibility = Visibility.Collapsed;
        PropertiesPanel.Visibility = Visibility.Collapsed;
        RefreshMathLab();
    }

    private void OpenCas_Click(object sender, RoutedEventArgs e)
    {
        MathLabGroup_Click(sender, e);
        MathLabTabs.SelectedIndex = 0;
        CasInputBox.Focus();
    }

    private void CloseMathLab_Click(object sender, RoutedEventArgs e) => MathLabPanel.Visibility = Visibility.Collapsed;

    private async void CasOperation_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || sender is not FrameworkElement { Tag: string operationName } ||
            !Enum.TryParse<CasOperation>(operationName, out var operation)) return;
        await RunCasAsync(operationName, CasInputBox.Text, () =>
            CasService.Execute(operation, CasInputBox.Text, CasVariableBox.Text, CasSubstitutionBox.Text));
    }

    private async void CasSolveSystem_Click(object sender, RoutedEventArgs e) =>
        await RunCasAsync("Solve system", CasSystemBox.Text, () => CasService.SolveSystem(
            CasSystemBox.Text.Split(';', StringSplitOptions.RemoveEmptyEntries),
            CasSystemVariablesBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries)));

    private async void CasMatrix_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string operation }) return;
        await RunCasAsync($"Matrix {operation}", CasMatrixBox.Text,
            () => CasService.Matrix(CasMatrixBox.Text, operation));
    }

    private async void CasVector_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string operation }) return;
        await RunCasAsync($"Vector {operation}", $"{CasVectorABox.Text}; {CasVectorBBox.Text}",
            () => CasService.Vector(CasVectorABox.Text, CasVectorBBox.Text, operation));
    }

    private async Task RunCasAsync(string operation, string input, Func<CasResult> work)
    {
        if (_document is null) return;
        CasResult result;
        try
        {
            CasResult? completed = null;
            Exception? failure = null;
            var calculation = Task.Run(() =>
            {
                try { completed = work(); }
                catch (Exception exception) { failure = exception; }
            });
            if (await Task.WhenAny(calculation, Task.Delay(TimeSpan.FromSeconds(8))) != calculation)
                throw new TimeoutException("The symbolic calculation exceeded 8 seconds.");
            if (failure is not null) throw failure;
            result = completed ?? throw new InvalidOperationException("CAS returned no result.");
        }
        catch (Exception exception)
        {
            CasResultText.Text = exception.Message;
            CasResultText.Foreground = BrushOf("#B42318");
            return;
        }

        CasResultText.Text = result.Text;
        CasResultText.ToolTip = result.Latex;
        CasResultText.Foreground = BrushOf("#1F2937");
        _document.CasCells.Insert(0, new CasCell
        {
            Operation = operation, Input = input, Output = result.Text, Latex = result.Latex
        });
        if (_document.CasCells.Count > 50) _document.CasCells.RemoveRange(50, _document.CasCells.Count - 50);
        RecordChange();
        RefreshCasHistory();
        _viewModel.StatusText = $"CAS · {operation} complete";
    }

    private void RefreshMathLab()
    {
        RefreshCasHistory();
        RefreshThreeDEditor();
        RefreshStatisticsEditor();
    }

    private void RefreshCasHistory()
    {
        CasHistoryRows.Children.Clear();
        if (_document is null) return;
        foreach (var cell in _document.CasCells.Take(20))
        {
            var grid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var button = new Button
            {
                Content = $"{cell.Operation}: {cell.Input}\n= {cell.Output}", Tag = cell,
                HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(9, 6, 9, 6),
                Background = Brushes.White, BorderBrush = BrushOf("#E2E8F0"),
                BorderThickness = new Thickness(1), Cursor = Cursors.Hand
            };
            button.Click += (_, _) => { CasInputBox.Text = cell.Input; CasResultText.Text = cell.Output; CasResultText.ToolTip = cell.Latex; };
            var delete = new Button { Content = "×", Tag = cell.Id, Margin = new Thickness(5, 0, 0, 0), Foreground = BrushOf("#B42318") };
            delete.Click += (_, _) => { _document.CasCells.RemoveAll(value => value.Id == cell.Id); RecordChange(); RefreshCasHistory(); };
            Grid.SetColumn(delete, 1); grid.Children.Add(button); grid.Children.Add(delete);
            CasHistoryRows.Children.Add(grid);
        }
    }

    private void InsertThreeD_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        int page = CurrentPageIndex();
        var widget = new ThreeDWidget { X = 150, Y = PageTop(page) + 150 };
        widget.Objects.Add(new ThreeDObject { Kind = ThreeDObjectKind.Surface, Name = "Surface 1", Expression = "sin(x)*cos(y)", Color = "#7C3AED" });
        _document.ThreeDWorkspaces.Add(widget);
        _selectedThreeDId = widget.Id; _selectedStatisticsId = null; _selectedGraphId = null;
        MathLabPanel.Visibility = Visibility.Visible; MathLabTabs.SelectedIndex = 1;
        RecordChange(); RefreshThreeDEditor(); RenderNotebook();
        _viewModel.StatusText = "3D workspace inserted · drag to orbit, wheel to zoom";
    }

    private void AddThreeDObject_Click(object sender, RoutedEventArgs e)
    {
        var widget = SelectedThreeD;
        if (widget is null) { ThreeDStatusText.Text = "Select or insert a 3D workspace first."; return; }
        try
        {
            string tag = (ThreeDKindCombo.SelectedItem as FrameworkElement)?.Tag?.ToString() ?? "Point";
            var kind = Enum.Parse<ThreeDObjectKind>(tag);
            string spec = ThreeDSpecBox.Text.Trim();
            bool expressionObject = kind is ThreeDObjectKind.Surface or ThreeDObjectKind.ParametricCurve or ThreeDObjectKind.ParametricSurface;
            double[] values = expressionObject ? [] : ParseNumbers(spec);
            int required = kind switch
            {
                ThreeDObjectKind.Point => 3,
                ThreeDObjectKind.Line or ThreeDObjectKind.Vector or ThreeDObjectKind.Plane => 6,
                ThreeDObjectKind.Sphere => 4,
                ThreeDObjectKind.Cylinder or ThreeDObjectKind.Cone => 5,
                ThreeDObjectKind.Box => 6,
                _ => 0
            };
            if (values.Length < required) throw new FormatException($"{kind} requires {required} numeric values.");
            if (kind == ThreeDObjectKind.Surface)
                _ = ExpressionEvaluator.CompileExpression(spec).Evaluate(0, new Dictionary<string, double> { ["x"] = 0, ["y"] = 0 });
            else if (kind is ThreeDObjectKind.ParametricCurve or ThreeDObjectKind.ParametricSurface)
            {
                string[] components = spec.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                if (components.Length != 3) throw new FormatException("Parametric objects require x;y;z expressions separated by semicolons.");
                foreach (string component in components) _ = ExpressionEvaluator.CompileExpression(component);
            }
            var item = new ThreeDObject
            {
                Kind = kind, Name = $"{kind} {widget.Objects.Count(value => value.Kind == kind) + 1}",
                X = values.ElementAtOrDefault(0), Y = values.ElementAtOrDefault(1), Z = values.ElementAtOrDefault(2),
                X2 = values.ElementAtOrDefault(3), Y2 = values.ElementAtOrDefault(4), Z2 = values.ElementAtOrDefault(5),
                Radius = kind is ThreeDObjectKind.Sphere or ThreeDObjectKind.Cylinder or ThreeDObjectKind.Cone ? values.ElementAtOrDefault(3) : 1,
                Height = kind is ThreeDObjectKind.Cylinder or ThreeDObjectKind.Cone ? values.ElementAtOrDefault(4) : 2,
                Expression = expressionObject ? spec : ""
            };
            widget.Objects.Add(item); RecordChange(); RefreshThreeDEditor(); RenderNotebook();
            ThreeDStatusText.Text = $"Added {item.Name}.";
        }
        catch (Exception exception) { ThreeDStatusText.Text = exception.Message; }
    }

    private void RefreshThreeDEditor()
    {
        ThreeDObjectRows.Children.Clear();
        var widget = SelectedThreeD;
        if (widget is null) { ThreeDStatusText.Text = "Select or insert a 3D workspace."; return; }
        ThreeDStatusText.Text = $"{widget.Name} · {widget.Objects.Count} objects · yaw {widget.Yaw:0}° · pitch {widget.Pitch:0}°";
        foreach (var item in widget.Objects)
        {
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var delete = new Button { Content = "×", Tag = item.Id, Foreground = BrushOf("#B42318"), Width = 30 };
            delete.Click += (_, _) => { widget.Objects.RemoveAll(value => value.Id == item.Id); RecordChange(); RefreshThreeDEditor(); RenderNotebook(); };
            DockPanel.SetDock(delete, Dock.Right); row.Children.Add(delete);
            var visible = new CheckBox { Content = item.Name, IsChecked = item.IsVisible, VerticalAlignment = VerticalAlignment.Center };
            visible.Click += (_, _) => { item.IsVisible = visible.IsChecked == true; RecordChange(); RenderNotebook(); };
            row.Children.Add(visible); ThreeDObjectRows.Children.Add(row);
        }
    }

    private void ResetThreeDCamera_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedThreeD is not { } widget) return;
        widget.Yaw = -35; widget.Pitch = 24; widget.Zoom = 46; widget.PanX = widget.PanY = 0;
        RecordChange(); RefreshThreeDEditor(); RenderNotebook();
    }

    private void AnalyseThreeD_Click(object sender, RoutedEventArgs e)
    {
        var widget = SelectedThreeD;
        if (widget is null) return;
        var line = widget.Objects.FirstOrDefault(value => value.IsVisible && value.Kind == ThreeDObjectKind.Line);
        var plane = widget.Objects.FirstOrDefault(value => value.IsVisible && value.Kind == ThreeDObjectKind.Plane);
        var point = widget.Objects.FirstOrDefault(value => value.IsVisible && value.Kind == ThreeDObjectKind.Point);
        var messages = new List<string>();
        if (line is not null && plane is not null)
        {
            var intersection = ThreeDMath.IntersectLinePlane(
                new Vector3D(line.X, line.Y, line.Z), new Vector3D(line.X2, line.Y2, line.Z2),
                new Vector3D(plane.X, plane.Y, plane.Z), new Vector3D(plane.X2, plane.Y2, plane.Z2));
            if (intersection is Vector3D p)
            {
                var existing = widget.Objects.FirstOrDefault(value => value.Name == "Line-plane intersection");
                if (existing is null)
                {
                    existing = new ThreeDObject { Kind = ThreeDObjectKind.Point, Name = "Line-plane intersection", Color = "#DC2626" };
                    widget.Objects.Add(existing);
                }
                existing.X = p.X; existing.Y = p.Y; existing.Z = p.Z;
                messages.Add($"Line ∩ plane = ({p.X:0.###}, {p.Y:0.###}, {p.Z:0.###})");
            }
            else messages.Add("Line and plane are parallel.");
        }
        if (point is not null && plane is not null)
        {
            double distance = ThreeDMath.DistancePointPlane(
                new Vector3D(point.X, point.Y, point.Z), new Vector3D(plane.X, plane.Y, plane.Z),
                new Vector3D(plane.X2, plane.Y2, plane.Z2));
            messages.Add($"Point-to-plane distance = {distance:0.######}");
        }
        ThreeDStatusText.Text = messages.Count == 0
            ? "Add a line and plane for an intersection, or a point and plane for distance."
            : string.Join(" · ", messages);
        if (messages.Count > 0) { RecordChange(); RefreshThreeDEditor(); RenderNotebook(); }
    }

    private void DeleteThreeD_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _selectedThreeDId is not Guid id) return;
        _document.ThreeDWorkspaces.RemoveAll(value => value.Id == id); _selectedThreeDId = null;
        RecordChange(); RefreshThreeDEditor(); RenderNotebook();
    }

    private void ExportThreeD_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedThreeD is { } widget) ExportWorkspaceVisual(CreateThreeDVisual(widget, false), widget.Width, widget.Height, widget.Name);
    }

    private void InsertStatistics_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        int page = CurrentPageIndex();
        var widget = new StatisticsWidget { X = 170, Y = PageTop(page) + 170 };
        _document.StatisticsWorkspaces.Add(widget);
        _selectedStatisticsId = widget.Id; _selectedThreeDId = null; _selectedGraphId = null;
        MathLabPanel.Visibility = Visibility.Visible; MathLabTabs.SelectedIndex = 2;
        RecordChange(); RefreshStatisticsEditor(); RenderNotebook();
    }

    private void ApplyStatistics_Click(object sender, RoutedEventArgs e)
    {
        var widget = SelectedStatistics;
        if (widget is null) { StatisticsSummaryText.Text = "Select or insert a statistics workspace first."; return; }
        try
        {
            string tag = (StatisticsKindCombo.SelectedItem as FrameworkElement)?.Tag?.ToString() ?? "Histogram";
            widget.ChartKind = Enum.Parse<StatisticsChartKind>(tag);
            widget.Data = StatisticsDataBox.Text;
            StatisticsSummaryText.Text = DescribeStatistics(widget);
            RefreshStatisticsTable(widget);
            RecordChange(); RenderNotebook();
        }
        catch (Exception exception) { StatisticsSummaryText.Text = exception.Message; }
    }

    private void RefreshStatisticsEditor()
    {
        var widget = SelectedStatistics;
        if (widget is null) { StatisticsSummaryText.Text = "Select or insert a statistics workspace."; return; }
        StatisticsDataBox.Text = widget.Data;
        for (int index = 0; index < StatisticsKindCombo.Items.Count; index++)
            if ((StatisticsKindCombo.Items[index] as FrameworkElement)?.Tag?.ToString() == widget.ChartKind.ToString())
                StatisticsKindCombo.SelectedIndex = index;
        try { StatisticsSummaryText.Text = DescribeStatistics(widget); }
        catch (Exception exception) { StatisticsSummaryText.Text = exception.Message; }
        RefreshStatisticsTable(widget);
    }

    private void RefreshStatisticsTable(StatisticsWidget widget)
    {
        StatisticsDataRows.Children.Clear();
        try
        {
            if (widget.ChartKind == StatisticsChartKind.Scatter)
            {
                int index = 1;
                foreach (var pair in StatisticsService.ParsePairs(widget.Data).Take(80))
                    StatisticsDataRows.Children.Add(new TextBlock { Text = $"{index++,3}   x={pair.X,10:0.####}   y={pair.Y,10:0.####}", FontFamily = new FontFamily("Consolas") });
            }
            else
            {
                int index = 1;
                foreach (double value in StatisticsService.ParseSeries(widget.Data).Take(120))
                    StatisticsDataRows.Children.Add(new TextBlock { Text = $"{index++,3}   {value:0.######}", FontFamily = new FontFamily("Consolas") });
            }
        }
        catch { }
    }

    private static string DescribeStatistics(StatisticsWidget widget)
    {
        if (widget.ChartKind == StatisticsChartKind.Scatter)
        {
            var regression = StatisticsService.Regress(StatisticsService.ParsePairs(widget.Data));
            return $"Linear regression: y = {regression.Slope:0.####}x + {regression.Intercept:0.####} · R² = {regression.RSquared:0.####}";
        }
        if (widget.ChartKind == StatisticsChartKind.NormalDistribution)
        {
            var values = StatisticsService.ParseSeries(widget.Data);
            double mean = values.Count > 0 ? values[0] : 0, sd = values.Count > 1 ? values[1] : 1;
            return $"Normal distribution · μ = {mean:0.####} · σ = {sd:0.####} · P(X≤μ) = {StatisticsService.NormalCdf(mean, mean, sd):0.####}";
        }
        if (widget.ChartKind == StatisticsChartKind.BinomialDistribution)
        {
            var values = StatisticsService.ParseSeries(widget.Data);
            int n = (int)values[0]; double p = values.Count > 1 ? values[1] : 0.5;
            return $"Binomial distribution · n = {n} · p = {p:0.####} · mean = {n * p:0.####} · variance = {n * p * (1 - p):0.####}";
        }
        var summary = StatisticsService.Describe(StatisticsService.ParseSeries(widget.Data));
        return $"n={summary.Count} · mean={summary.Mean:0.####} · median={summary.Median:0.####}\nmin={summary.Minimum:0.####} · Q1={summary.FirstQuartile:0.####} · Q3={summary.ThirdQuartile:0.####} · max={summary.Maximum:0.####}\nvariance={summary.Variance:0.####} · s={summary.StandardDeviation:0.####}";
    }

    private void DeleteStatistics_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _selectedStatisticsId is not Guid id) return;
        _document.StatisticsWorkspaces.RemoveAll(value => value.Id == id); _selectedStatisticsId = null;
        RecordChange(); RefreshStatisticsEditor(); RenderNotebook();
    }

    private void ExportStatistics_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedStatistics is { } widget) ExportWorkspaceVisual(CreateStatisticsVisual(widget, false), widget.Width, widget.Height, widget.Name);
    }

    private void RenderAdvancedWorkspaces()
    {
        if (_document is null) return;
        foreach (var widget in _document.ThreeDWorkspaces)
            AddCanvasChild(CreateThreeDVisual(widget, widget.Id == _selectedThreeDId), widget.X, widget.Y);
        foreach (var widget in _document.StatisticsWorkspaces)
            AddCanvasChild(CreateStatisticsVisual(widget, widget.Id == _selectedStatisticsId), widget.X, widget.Y);
    }

    private FrameworkElement CreateThreeDVisual(ThreeDWidget widget, bool selected)
    {
        var root = CreateWorkspaceFrame(widget.Width, widget.Height, widget.Name, "3D · drag to orbit", selected, out Canvas plot);
        double w = widget.Width, h = widget.Height - 42;
        ProjectedPoint P(Vector3D p) => ThreeDMath.Project(p, widget.Yaw, widget.Pitch, widget.Zoom, w / 2, h / 2, widget.PanX, widget.PanY);
        void Segment(Vector3D a, Vector3D b, Brush brush, double thickness = 1.4, DoubleCollection? dash = null)
        {
            var pa = P(a); var pb = P(b);
            plot.Children.Add(new Line { X1 = pa.X, Y1 = pa.Y, X2 = pb.X, Y2 = pb.Y, Stroke = brush, StrokeThickness = thickness, StrokeDashArray = dash, IsHitTestVisible = false });
        }
        for (int value = -5; value <= 5; value++)
        {
            Segment(new Vector3D(value, 0, -5), new Vector3D(value, 0, 5), BrushOf("#E2E8F0"), .7);
            Segment(new Vector3D(-5, 0, value), new Vector3D(5, 0, value), BrushOf("#E2E8F0"), .7);
        }
        Segment(new Vector3D(-5, 0, 0), new Vector3D(5, 0, 0), BrushOf("#DC2626"), 1.8);
        Segment(new Vector3D(0, -5, 0), new Vector3D(0, 5, 0), BrushOf("#059669"), 1.8);
        Segment(new Vector3D(0, 0, -5), new Vector3D(0, 0, 5), BrushOf("#2563EB"), 1.8);
        foreach (var item in widget.Objects.Where(value => value.IsVisible))
            DrawThreeDObject(plot, item, P, Segment);
        return root;
    }

    private void DrawThreeDObject(Canvas plot, ThreeDObject item, Func<Vector3D, ProjectedPoint> project,
        Action<Vector3D, Vector3D, Brush, double, DoubleCollection?> segment)
    {
        Brush color = BrushOf(item.Color);
        var origin = new Vector3D(item.X, item.Y, item.Z);
        var direction = new Vector3D(item.X2, item.Y2, item.Z2);
        switch (item.Kind)
        {
            case ThreeDObjectKind.Point:
                var point = project(origin);
                var dot = new Ellipse { Width = 9, Height = 9, Fill = color, Stroke = Brushes.White, StrokeThickness = 1.5, IsHitTestVisible = false };
                Canvas.SetLeft(dot, point.X - 4.5); Canvas.SetTop(dot, point.Y - 4.5); plot.Children.Add(dot); break;
            case ThreeDObjectKind.Line:
                segment(origin - direction.Normalized * 7, origin + direction.Normalized * 7, color, 2, null); break;
            case ThreeDObjectKind.Vector:
                segment(origin, origin + direction, color, 2.4, null); break;
            case ThreeDObjectKind.Plane:
                DrawPlane(origin, direction, color, segment); break;
            case ThreeDObjectKind.Sphere:
                DrawSphere(origin, item.Radius, color, segment); break;
            case ThreeDObjectKind.Box:
                DrawBox(origin, direction, color, segment); break;
            case ThreeDObjectKind.Cylinder:
                DrawCylinder(origin, item.Radius, item.Height, false, color, segment); break;
            case ThreeDObjectKind.Cone:
                DrawCylinder(origin, item.Radius, item.Height, true, color, segment); break;
            case ThreeDObjectKind.Surface:
                DrawSurface(item.Expression, color, segment); break;
            case ThreeDObjectKind.ParametricCurve:
                DrawParametricCurve(item.Expression, color, segment); break;
            case ThreeDObjectKind.ParametricSurface:
                DrawParametricSurface(item.Expression, color, segment); break;
        }
    }

    private static void DrawPlane(Vector3D center, Vector3D normal, Brush color,
        Action<Vector3D, Vector3D, Brush, double, DoubleCollection?> segment)
    {
        var n = normal.Normalized; if (n.Length == 0) return;
        var seed = System.Math.Abs(n.Y) < .9 ? new Vector3D(0, 1, 0) : new Vector3D(1, 0, 0);
        var u = Vector3D.Cross(n, seed).Normalized * 2.2; var v = Vector3D.Cross(n, u).Normalized * 2.2;
        var a = center - u - v; var b = center + u - v; var c = center + u + v; var d = center - u + v;
        segment(a, b, color, 1.5, null); segment(b, c, color, 1.5, null); segment(c, d, color, 1.5, null); segment(d, a, color, 1.5, null);
    }

    private static void DrawSphere(Vector3D center, double radius, Brush color,
        Action<Vector3D, Vector3D, Brush, double, DoubleCollection?> segment)
    {
        radius = System.Math.Abs(radius); if (radius < .01) return;
        for (int plane = 0; plane < 3; plane++) for (int i = 0; i < 36; i++)
        {
            double a = i * System.Math.PI / 18, b = (i + 1) * System.Math.PI / 18;
            Vector3D V(double angle) => plane switch
            {
                0 => center + new Vector3D(System.Math.Cos(angle) * radius, System.Math.Sin(angle) * radius, 0),
                1 => center + new Vector3D(System.Math.Cos(angle) * radius, 0, System.Math.Sin(angle) * radius),
                _ => center + new Vector3D(0, System.Math.Cos(angle) * radius, System.Math.Sin(angle) * radius)
            };
            segment(V(a), V(b), color, 1.1, null);
        }
    }

    private static void DrawBox(Vector3D origin, Vector3D size, Brush color,
        Action<Vector3D, Vector3D, Brush, double, DoubleCollection?> segment)
    {
        var p = new Vector3D[8];
        for (int i = 0; i < 8; i++) p[i] = origin + new Vector3D((i & 1) == 0 ? 0 : size.X, (i & 2) == 0 ? 0 : size.Y, (i & 4) == 0 ? 0 : size.Z);
        foreach (var (a, b) in new[] { (0,1),(0,2),(0,4),(1,3),(1,5),(2,3),(2,6),(3,7),(4,5),(4,6),(5,7),(6,7) }) segment(p[a], p[b], color, 1.5, null);
    }

    private static void DrawCylinder(Vector3D origin, double radius, double height, bool cone, Brush color,
        Action<Vector3D, Vector3D, Brush, double, DoubleCollection?> segment)
    {
        radius = System.Math.Abs(radius); height = System.Math.Abs(height);
        var top = origin + new Vector3D(0, height, 0);
        for (int i = 0; i < 32; i++)
        {
            double a = i * 2 * System.Math.PI / 32, b = (i + 1) * 2 * System.Math.PI / 32;
            var p1 = origin + new Vector3D(radius * System.Math.Cos(a), 0, radius * System.Math.Sin(a));
            var p2 = origin + new Vector3D(radius * System.Math.Cos(b), 0, radius * System.Math.Sin(b));
            segment(p1, p2, color, 1.2, null);
            if (!cone)
            {
                var q1 = p1 + new Vector3D(0, height, 0); var q2 = p2 + new Vector3D(0, height, 0);
                segment(q1, q2, color, 1.2, null); if (i % 8 == 0) segment(p1, q1, color, 1.2, null);
            }
            else if (i % 4 == 0) segment(p1, top, color, 1.2, null);
        }
    }

    private static void DrawSurface(string expression, Brush color,
        Action<Vector3D, Vector3D, Brush, double, DoubleCollection?> segment)
    {
        RealExpression compiled;
        try { compiled = ExpressionEvaluator.CompileExpression(expression); } catch { return; }
        double Z(double x, double y) => compiled.Evaluate(x, new Dictionary<string, double> { ["y"] = y });
        const int n = 12; const double min = -3, step = .5;
        for (int i = 0; i <= n; i++) for (int j = 0; j < n; j++)
        {
            double a = min + i * step, b = min + j * step, c = b + step;
            double z1 = Z(a, b), z2 = Z(a, c);
            if (double.IsFinite(z1) && double.IsFinite(z2)) segment(new Vector3D(a, z1, b), new Vector3D(a, z2, c), color, .85, null);
            z1 = Z(b, a); z2 = Z(c, a);
            if (double.IsFinite(z1) && double.IsFinite(z2)) segment(new Vector3D(b, z1, a), new Vector3D(c, z2, a), color, .85, null);
        }
    }

    private static void DrawParametricCurve(string expression, Brush color,
        Action<Vector3D, Vector3D, Brush, double, DoubleCollection?> segment)
    {
        string[] parts = expression.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3) return;
        RealExpression[] functions;
        try { functions = parts.Select(ExpressionEvaluator.CompileExpression).ToArray(); } catch { return; }
        var variables = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        Vector3D Evaluate(double t)
        {
            variables["t"] = t;
            return new Vector3D(functions[0].Evaluate(variables), functions[1].Evaluate(variables), functions[2].Evaluate(variables));
        }
        Vector3D previous = Evaluate(0);
        for (int index = 1; index <= 160; index++)
        {
            Vector3D current = Evaluate(2 * System.Math.PI * index / 160);
            if (Finite(previous) && Finite(current)) segment(previous, current, color, 1.8, null);
            previous = current;
        }
    }

    private static void DrawParametricSurface(string expression, Brush color,
        Action<Vector3D, Vector3D, Brush, double, DoubleCollection?> segment)
    {
        string[] parts = expression.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3) return;
        RealExpression[] functions;
        try { functions = parts.Select(ExpressionEvaluator.CompileExpression).ToArray(); } catch { return; }
        var variables = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        Vector3D Evaluate(double u, double v)
        {
            variables["u"] = u; variables["v"] = v;
            return new Vector3D(functions[0].Evaluate(variables), functions[1].Evaluate(variables), functions[2].Evaluate(variables));
        }
        const int count = 16;
        for (int i = 0; i <= count; i++) for (int j = 0; j < count; j++)
        {
            double a = -System.Math.PI + 2 * System.Math.PI * i / count;
            double b = -System.Math.PI + 2 * System.Math.PI * j / count;
            double c = -System.Math.PI + 2 * System.Math.PI * (j + 1) / count;
            Vector3D p1 = Evaluate(a, b), p2 = Evaluate(a, c), q1 = Evaluate(b, a), q2 = Evaluate(c, a);
            if (Finite(p1) && Finite(p2)) segment(p1, p2, color, .8, null);
            if (Finite(q1) && Finite(q2)) segment(q1, q2, color, .8, null);
        }
    }

    private static bool Finite(Vector3D point) =>
        double.IsFinite(point.X) && double.IsFinite(point.Y) && double.IsFinite(point.Z);

    private FrameworkElement CreateStatisticsVisual(StatisticsWidget widget, bool selected)
    {
        var root = CreateWorkspaceFrame(widget.Width, widget.Height, widget.Name, widget.ChartKind.ToString(), selected, out Canvas plot);
        double w = widget.Width, h = widget.Height - 42, margin = 34;
        void Axis() { AddPlotLine(plot, margin, h - margin, w - 15, h - margin, "#64748B", 1); AddPlotLine(plot, margin, 15, margin, h - margin, "#64748B", 1); }
        try
        {
            switch (widget.ChartKind)
            {
                case StatisticsChartKind.Histogram:
                    Axis(); var bins = StatisticsService.Histogram(StatisticsService.ParseSeries(widget.Data));
                    int max = System.Math.Max(1, bins.Max(value => value.Count)); double bw = (w - margin - 20) / bins.Count;
                    for (int i = 0; i < bins.Count; i++)
                    {
                        double bh = (h - margin - 25) * bins[i].Count / max;
                        var bar = new Rectangle { Width = System.Math.Max(1, bw - 2), Height = bh, Fill = BrushOf("#6366F1", .72), IsHitTestVisible = false };
                        Canvas.SetLeft(bar, margin + i * bw + 1); Canvas.SetTop(bar, h - margin - bh); plot.Children.Add(bar);
                    }
                    break;
                case StatisticsChartKind.BoxPlot:
                    Axis(); DrawBoxPlot(plot, StatisticsService.Describe(StatisticsService.ParseSeries(widget.Data)), w, h); break;
                case StatisticsChartKind.Scatter:
                    Axis(); DrawScatter(plot, StatisticsService.ParsePairs(widget.Data), w, h, margin); break;
                case StatisticsChartKind.NormalDistribution:
                    Axis(); DrawNormal(plot, StatisticsService.ParseSeries(widget.Data), w, h, margin); break;
                case StatisticsChartKind.BinomialDistribution:
                    Axis(); DrawBinomial(plot, StatisticsService.ParseSeries(widget.Data), w, h, margin); break;
            }
        }
        catch (Exception exception)
        {
            var error = new TextBlock { Text = exception.Message, Foreground = BrushOf("#B42318"), TextWrapping = TextWrapping.Wrap, Width = w - 40, IsHitTestVisible = false };
            Canvas.SetLeft(error, 20); Canvas.SetTop(error, 30); plot.Children.Add(error);
        }
        return root;
    }

    private static void DrawBoxPlot(Canvas plot, DescriptiveStatistics s, double width, double height)
    {
        double left = 42, right = width - 20, y = height / 2, range = System.Math.Max(1e-9, s.Maximum - s.Minimum);
        double X(double value) => left + (value - s.Minimum) / range * (right - left);
        AddPlotLine(plot, X(s.Minimum), y, X(s.Maximum), y, "#4F46E5", 2);
        var box = new Rectangle { Width = X(s.ThirdQuartile) - X(s.FirstQuartile), Height = 70, Fill = BrushOf("#6366F1", .18), Stroke = BrushOf("#4F46E5"), StrokeThickness = 2, IsHitTestVisible = false };
        Canvas.SetLeft(box, X(s.FirstQuartile)); Canvas.SetTop(box, y - 35); plot.Children.Add(box);
        foreach (double value in new[] { s.Minimum, s.Median, s.Maximum }) AddPlotLine(plot, X(value), y - 35, X(value), y + 35, "#4F46E5", 2);
    }

    private static void DrawScatter(Canvas plot, IReadOnlyList<(double X, double Y)> points, double width, double height, double margin)
    {
        double minX = points.Min(p => p.X), maxX = points.Max(p => p.X), minY = points.Min(p => p.Y), maxY = points.Max(p => p.Y);
        if (maxX == minX) maxX++; if (maxY == minY) maxY++;
        double X(double value) => margin + (value - minX) / (maxX - minX) * (width - margin - 20);
        double Y(double value) => height - margin - (value - minY) / (maxY - minY) * (height - margin - 20);
        foreach (var p in points) { var dot = new Ellipse { Width = 8, Height = 8, Fill = BrushOf("#2563EB"), IsHitTestVisible = false }; Canvas.SetLeft(dot, X(p.X) - 4); Canvas.SetTop(dot, Y(p.Y) - 4); plot.Children.Add(dot); }
        var r = StatisticsService.Regress(points); AddPlotLine(plot, X(minX), Y(r.Slope * minX + r.Intercept), X(maxX), Y(r.Slope * maxX + r.Intercept), "#DC2626", 2);
    }

    private static void DrawNormal(Canvas plot, IReadOnlyList<double> values, double width, double height, double margin)
    {
        double mean = values[0], sd = values.Count > 1 ? values[1] : 1; if (!(sd > 0)) throw new FormatException("Standard deviation must be positive.");
        var line = new Polyline { Stroke = BrushOf("#7C3AED"), StrokeThickness = 2.5, IsHitTestVisible = false };
        double peak = StatisticsService.NormalPdf(mean, mean, sd);
        for (int i = 0; i <= 240; i++) { double x = mean - 4 * sd + 8 * sd * i / 240; double y = StatisticsService.NormalPdf(x, mean, sd); line.Points.Add(new Point(margin + i / 240d * (width - margin - 20), height - margin - y / peak * (height - margin - 25))); }
        plot.Children.Add(line);
    }

    private static void DrawBinomial(Canvas plot, IReadOnlyList<double> values, double width, double height, double margin)
    {
        int n = (int)values[0]; double p = values.Count > 1 ? values[1] : .5; if (n is < 1 or > 200 || p is < 0 or > 1) throw new FormatException("Use n,p with 1≤n≤200 and 0≤p≤1.");
        double max = Enumerable.Range(0, n + 1).Max(k => StatisticsService.BinomialPmf(k, n, p)); double bw = (width - margin - 20) / (n + 1);
        for (int k = 0; k <= n; k++) { double bh = StatisticsService.BinomialPmf(k, n, p) / max * (height - margin - 25); var bar = new Rectangle { Width = System.Math.Max(1, bw - 1), Height = bh, Fill = BrushOf("#0EA5E9", .75), IsHitTestVisible = false }; Canvas.SetLeft(bar, margin + k * bw); Canvas.SetTop(bar, height - margin - bh); plot.Children.Add(bar); }
    }

    private static Border CreateWorkspaceFrame(double width, double height, string title, string subtitle, bool selected, out Canvas plot)
    {
        var grid = new Grid(); grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(42) }); grid.RowDefinitions.Add(new RowDefinition());
        var header = new Grid { Background = BrushOf(selected ? "#EEF2FF" : "#F8FAFC") };
        header.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(13, 7, 0, 0), VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false });
        header.Children.Add(new TextBlock { Text = subtitle, Foreground = BrushOf("#64748B"), FontSize = 10, Margin = new Thickness(13, 25, 0, 0), IsHitTestVisible = false });
        grid.Children.Add(header); plot = new Canvas { Background = Brushes.White, ClipToBounds = true, IsHitTestVisible = false }; Grid.SetRow(plot, 1); grid.Children.Add(plot);
        return new Border { Width = width, Height = height, Background = Brushes.White, BorderBrush = BrushOf(selected ? "#6366F1" : "#CBD5E1"), BorderThickness = new Thickness(selected ? 2 : 1), CornerRadius = new CornerRadius(12), ClipToBounds = true, Child = grid, IsHitTestVisible = false };
    }

    private static void AddPlotLine(Canvas canvas, double x1, double y1, double x2, double y2, string color, double thickness) =>
        canvas.Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = BrushOf(color), StrokeThickness = thickness, IsHitTestVisible = false });

    private bool TryBeginAdvancedWorkspaceInteraction(Point location)
    {
        if (_document is null) return false;
        var threeD = _document.ThreeDWorkspaces.LastOrDefault(value => Contains(value.X, value.Y, value.Width, value.Height, location));
        if (threeD is not null)
        {
            _selectedThreeDId = threeD.Id; _selectedStatisticsId = null; _selectedGraphId = null;
            _advancedStart = location; _advancedX = threeD.X; _advancedY = threeD.Y;
            _advancedYaw = threeD.Yaw; _advancedPitch = threeD.Pitch; _advancedPanX = threeD.PanX; _advancedPanY = threeD.PanY;
            _advancedWidth = threeD.Width; _advancedHeight = threeD.Height;
            _advancedResizing = !threeD.IsLocked && IsBottomRight(threeD.X, threeD.Y, threeD.Width, threeD.Height, location);
            _advancedDragging = !threeD.IsLocked && !_advancedResizing && location.Y <= threeD.Y + 42;
            _advancedPanning = !threeD.IsLocked && !_advancedResizing && !_advancedDragging && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            _advancedOrbiting = !threeD.IsLocked && !_advancedResizing && !_advancedDragging && !_advancedPanning;
            if (_advancedResizing || _advancedDragging || _advancedPanning || _advancedOrbiting) Board.CaptureMouse();
            MathLabPanel.Visibility = Visibility.Visible; MathLabTabs.SelectedIndex = 1; RefreshThreeDEditor(); RenderNotebook();
            return true;
        }
        var statistics = _document.StatisticsWorkspaces.LastOrDefault(value => Contains(value.X, value.Y, value.Width, value.Height, location));
        if (statistics is null) return false;
        _selectedStatisticsId = statistics.Id; _selectedThreeDId = null; _selectedGraphId = null;
        _advancedStart = location; _advancedX = statistics.X; _advancedY = statistics.Y;
        _advancedWidth = statistics.Width; _advancedHeight = statistics.Height;
        _advancedResizing = !statistics.IsLocked && IsBottomRight(statistics.X, statistics.Y, statistics.Width, statistics.Height, location);
        _advancedDragging = !statistics.IsLocked && !_advancedResizing && location.Y <= statistics.Y + 42;
        if (_advancedDragging || _advancedResizing) Board.CaptureMouse();
        MathLabPanel.Visibility = Visibility.Visible; MathLabTabs.SelectedIndex = 2; RefreshStatisticsEditor(); RenderNotebook();
        return true;
    }

    private bool HandleAdvancedMouseMove(MouseEventArgs e)
    {
        if (!_advancedDragging && !_advancedOrbiting && !_advancedPanning && !_advancedResizing) return false;
        Vector delta = e.GetPosition(Board) - _advancedStart;
        if (SelectedThreeD is { } threeD)
        {
            if (_advancedResizing) { threeD.Width = System.Math.Clamp(_advancedWidth + delta.X, 320, PageWidth - threeD.X); threeD.Height = System.Math.Clamp(_advancedHeight + delta.Y, 240, 900); }
            else if (_advancedDragging) { threeD.X = System.Math.Clamp(_advancedX + delta.X, 0, PageWidth - threeD.Width); threeD.Y = System.Math.Max(0, _advancedY + delta.Y); }
            else if (_advancedPanning) { threeD.PanX = _advancedPanX + delta.X; threeD.PanY = _advancedPanY + delta.Y; }
            else { threeD.Yaw = _advancedYaw + delta.X * .45; threeD.Pitch = System.Math.Clamp(_advancedPitch - delta.Y * .45, -89, 89); }
        }
        else if (SelectedStatistics is { } statistics)
        {
            if (_advancedResizing) { statistics.Width = System.Math.Clamp(_advancedWidth + delta.X, 320, PageWidth - statistics.X); statistics.Height = System.Math.Clamp(_advancedHeight + delta.Y, 240, 900); }
            else if (_advancedDragging) { statistics.X = System.Math.Clamp(_advancedX + delta.X, 0, PageWidth - statistics.Width); statistics.Y = System.Math.Max(0, _advancedY + delta.Y); }
        }
        RenderNotebook(); return true;
    }

    private bool FinishAdvancedWorkspaceInteraction()
    {
        if (!_advancedDragging && !_advancedOrbiting && !_advancedPanning && !_advancedResizing) return false;
        _advancedDragging = _advancedOrbiting = _advancedPanning = _advancedResizing = false; Board.ReleaseMouseCapture();
        RecordChange(); RefreshThreeDEditor(); return true;
    }

    private bool TryHandleAdvancedWheel(Point location, int delta)
    {
        if (_document?.ThreeDWorkspaces.LastOrDefault(value => Contains(value.X, value.Y, value.Width, value.Height, location)) is not { } widget) return false;
        _selectedThreeDId = widget.Id; _selectedStatisticsId = null;
        widget.Zoom = System.Math.Clamp(widget.Zoom * (delta > 0 ? 1.1 : 1 / 1.1), 8, 180);
        _dirty = true; RefreshThreeDEditor(); RenderNotebook(); return true;
    }

    private bool TryShowAdvancedContextMenu(Point location)
    {
        if (_document is null) return false;
        ThreeDWidget? threeD = _document.ThreeDWorkspaces.LastOrDefault(value => Contains(value.X, value.Y, value.Width, value.Height, location));
        StatisticsWidget? stats = threeD is null ? _document.StatisticsWorkspaces.LastOrDefault(value => Contains(value.X, value.Y, value.Width, value.Height, location)) : null;
        if (threeD is null && stats is null) return false;
        var menu = new ContextMenu();
        if (threeD is not null)
        {
            _selectedThreeDId = threeD.Id; _selectedStatisticsId = null;
            menu.Items.Add(MenuAction("✎  Edit 3D workspace", () => { MathLabPanel.Visibility = Visibility.Visible; MathLabTabs.SelectedIndex = 1; RefreshThreeDEditor(); }));
            menu.Items.Add(MenuAction(threeD.IsLocked ? "Unlock" : "Lock", () => { threeD.IsLocked = !threeD.IsLocked; RecordChange(); RenderNotebook(); }));
            menu.Items.Add(MenuAction("Export PNG", () => ExportThreeD_Click(this, new RoutedEventArgs())));
            menu.Items.Add(MenuAction("×  Delete", () => DeleteThreeD_Click(this, new RoutedEventArgs())));
        }
        else if (stats is not null)
        {
            _selectedStatisticsId = stats.Id; _selectedThreeDId = null;
            menu.Items.Add(MenuAction("✎  Edit statistics", () => { MathLabPanel.Visibility = Visibility.Visible; MathLabTabs.SelectedIndex = 2; RefreshStatisticsEditor(); }));
            menu.Items.Add(MenuAction(stats.IsLocked ? "Unlock" : "Lock", () => { stats.IsLocked = !stats.IsLocked; RecordChange(); RenderNotebook(); }));
            menu.Items.Add(MenuAction("Export PNG", () => ExportStatistics_Click(this, new RoutedEventArgs())));
            menu.Items.Add(MenuAction("×  Delete", () => DeleteStatistics_Click(this, new RoutedEventArgs())));
        }
        menu.IsOpen = true; RenderNotebook(); return true;
    }

    private void ExportWorkspaceVisual(FrameworkElement visual, double width, double height, string name)
    {
        var dialog = new SaveFileDialog { Filter = "PNG image (*.png)|*.png", FileName = SanitizeFileName(name) + ".png" };
        if (dialog.ShowDialog(this) != true) return;
        visual.Measure(new Size(width, height)); visual.Arrange(new Rect(0, 0, width, height)); visual.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)System.Math.Ceiling(width), (int)System.Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(dialog.FileName); encoder.Save(stream);
    }

    private static bool Contains(double x, double y, double width, double height, Point point) =>
        point.X >= x && point.X <= x + width && point.Y >= y && point.Y <= y + height;
    private static bool IsBottomRight(double x, double y, double width, double height, Point point) =>
        point.X >= x + width - 18 && point.Y >= y + height - 18;
    private static double[] ParseNumbers(string text) => text.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries)
        .Select(value => double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture)).ToArray();
    private static string SanitizeFileName(string value) => string.Concat(value.Select(character => System.IO.Path.GetInvalidFileNameChars().Contains(character) ? '_' : character));
}
