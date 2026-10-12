using System.Globalization;
using System.IO;
using System.Collections.Concurrent;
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

/// <summary>Embedded graph workspaces. Graph input is isolated from notebook ink and geometry.</summary>
public partial class MainWindow
{
    private static readonly string[] GraphPalette =
        ["#2563EB", "#DC2626", "#059669", "#7C3AED", "#EA580C", "#0891B2", "#111827"];
    private static readonly ConcurrentDictionary<string, RealExpression> GraphExpressionCache =
        new(StringComparer.Ordinal);
    private Guid? _selectedGraphId;
    private bool _graphEditMode;
    private bool _graphDragging;
    private bool _graphResizing;
    private bool _graphPanning;
    private bool _refreshingGraphEditor;
    private Point _graphPointerStart;
    private double _graphStartX, _graphStartY, _graphStartWidth, _graphStartHeight;
    private double _graphStartXMin, _graphStartXMax, _graphStartYMin, _graphStartYMax;
    private GraphResizeHandle _graphResizeHandle;
    private Cursor _graphHoverCursor = Cursors.Hand;

    private enum GraphResizeHandle
    {
        None, Left, Top, Right, Bottom, TopLeft, TopRight, BottomLeft, BottomRight
    }

    private GraphWidget? SelectedGraph => _selectedGraphId is Guid id
        ? _document?.Graphs.FirstOrDefault(graph => graph.Id == id) : null;

    private void GraphGroup_Click(object sender, RoutedEventArgs e) => OpenGroupMenu(sender);

    private void InsertGraph_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        int page = CurrentPageIndex();
        var graph = new GraphWidget
        {
            Name = $"Graph {_document.Graphs.Count + 1}",
            X = 145, Y = PageTop(page) + 150,
            Expressions = [new GraphExpression { Expression = "x^2", Color = GraphPalette[0] }]
        };
        _document.Graphs.Add(graph);
        SetTool(ToolMode.Move);
        ClearGeometrySelection();
        _selectedThreeDId = null;
        _selectedStatisticsId = null;
        _selectedGraphId = graph.Id;
        RecordChange();
        OpenGraphEditor(graph);
        RenderNotebook();
        _viewModel.StatusText = "Graph inserted • add expressions in the algebra panel";
    }

    private void EditGraph_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedGraph is { } graph) OpenGraphEditor(graph);
        else _viewModel.StatusText = "Select a graph first";
    }

    private void CloseGraphEditor_Click(object sender, RoutedEventArgs e) => CloseGraphEditor();

    private void CloseGraphEditor(bool render = true)
    {
        _graphEditMode = false;
        GraphEditorPanel.Visibility = Visibility.Collapsed;
        if (render) RenderNotebook();
    }

    private void OpenGraphEditor(GraphWidget graph)
    {
        _selectedGraphId = graph.Id;
        _graphEditMode = true;
        PropertiesPanel.Visibility = Visibility.Collapsed;
        Board.EditingMode = InkCanvasEditingMode.None;
        GraphEditorPanel.Visibility = Visibility.Visible;
        RefreshGraphEditor();
    }

    private void RefreshGraphEditor()
    {
        var graph = SelectedGraph;
        if (graph is null)
        {
            GraphEditorPanel.Visibility = Visibility.Collapsed;
            return;
        }
        _refreshingGraphEditor = true;
        try
        {
            GraphEditorTitle.Text = graph.Name;
            GraphGridCheck.IsChecked = graph.ShowGrid;
            GraphAxesCheck.IsChecked = graph.ShowAxes;
            GraphExpressionRows.Children.Clear();
            foreach (var expression in graph.Expressions)
                GraphExpressionRows.Children.Add(CreateExpressionRow(graph, expression));
            GraphSliderRows.Children.Clear();
            foreach (var slider in graph.Sliders)
                GraphSliderRows.Children.Add(CreateSliderRow(graph, slider));
            RefreshGraphAnalysisSelectors(graph);
        }
        finally { _refreshingGraphEditor = false; }
    }

    private UIElement CreateExpressionRow(GraphWidget graph, GraphExpression expression)
    {
        var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
        var visible = new CheckBox
        {
            IsChecked = expression.IsVisible, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center, ToolTip = "Show or hide"
        };
        visible.Click += (_, _) =>
        {
            expression.IsVisible = visible.IsChecked == true;
            RecordChange(); RenderNotebook();
        };
        grid.Children.Add(visible);
        var input = new TextBox { Text = expression.Expression, Height = 36, VerticalContentAlignment = VerticalAlignment.Center };
        Grid.SetColumn(input, 1); grid.Children.Add(input);
        input.KeyDown += (_, args) => { if (args.Key == Key.Enter) { Apply(); args.Handled = true; } };
        input.LostFocus += (_, _) => Apply();
        void Apply()
        {
            string value = input.Text.Trim();
            try
            {
                var compiled = ValidateGraphExpression(value);
                input.BorderBrush = BrushOf("#D8DEE8");
                if (expression.Expression == value) return;
                expression.Expression = value;
                EnsureAutomaticSliders(graph, compiled.SelectMany(item => item.Variables));
                RecordChange(); RefreshGraphEditor(); RenderNotebook();
            }
            catch (FormatException ex)
            {
                input.BorderBrush = BrushOf("#DC2626");
                GraphAnalysisText.Text = ex.Message;
            }
        }
        var color = new Button
        {
            Width = 28, Height = 28, Margin = new Thickness(5, 3, 2, 3),
            Background = BrushOf(expression.Color), BorderBrush = BrushOf("#CBD5E1"),
            ToolTip = "Change colour"
        };
        color.Click += (_, _) =>
        {
            int index = Array.FindIndex(GraphPalette, value =>
                value.Equals(expression.Color, StringComparison.OrdinalIgnoreCase));
            expression.Color = GraphPalette[(index + 1 + GraphPalette.Length) % GraphPalette.Length];
            color.Background = BrushOf(expression.Color); RecordChange(); RenderNotebook();
        };
        Grid.SetColumn(color, 2); grid.Children.Add(color);
        var delete = new Button
        {
            Content = "×", Width = 30, Height = 30, Margin = new Thickness(3),
            Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Foreground = BrushOf("#B42318"), Cursor = Cursors.Hand
        };
        delete.Click += (_, _) =>
        {
            graph.Expressions.Remove(expression);
            graph.Analysis.RemoveAll(value => value.FirstExpressionId == expression.Id || value.SecondExpressionId == expression.Id);
            RecordChange(); RefreshGraphEditor(); RenderNotebook();
        };
        Grid.SetColumn(delete, 3); grid.Children.Add(delete);
        return new Border
        {
            Background = Brushes.White, BorderBrush = BrushOf("#E2E8F0"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9), Padding = new Thickness(4), Margin = new Thickness(0, 2, 0, 2), Child = grid
        };
    }

    private UIElement CreateSliderRow(GraphWidget graph, GraphSlider slider)
    {
        var panel = new Grid { Margin = new Thickness(3, 4, 3, 4) };
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        panel.ColumnDefinitions.Add(new ColumnDefinition());
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
        panel.Children.Add(new TextBlock
        {
            Text = slider.Name, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        });
        var control = new Slider
        {
            Minimum = slider.Minimum, Maximum = slider.Maximum, Value = slider.Value,
            TickFrequency = slider.Step, IsSnapToTickEnabled = slider.Step > 0,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 7, 0)
        };
        Grid.SetColumn(control, 1); panel.Children.Add(control);
        var valueText = new TextBlock
        {
            Text = slider.Value.ToString("0.###", CultureInfo.CurrentCulture),
            VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right
        };
        Grid.SetColumn(valueText, 2); panel.Children.Add(valueText);
        control.ValueChanged += (_, _) =>
        {
            if (_refreshingGraphEditor) return;
            slider.Value = control.Value;
            valueText.Text = slider.Value.ToString("0.###", CultureInfo.CurrentCulture);
            _dirty = true; RenderNotebook();
        };
        control.AddHandler(Mouse.PreviewMouseUpEvent, new MouseButtonEventHandler((_, _) => RecordChange()));
        var delete = new Button { Content = "×", Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = BrushOf("#B42318") };
        delete.Click += (_, _) => { graph.Sliders.Remove(slider); RecordChange(); RefreshGraphEditor(); RenderNotebook(); };
        Grid.SetColumn(delete, 3); panel.Children.Add(delete);
        return panel;
    }

    private void AddGraphExpression_Click(object sender, RoutedEventArgs e) => AddGraphExpression();
    private void GraphExpressionBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        AddGraphExpression(); e.Handled = true;
    }

    private void AddGraphExpression()
    {
        var graph = SelectedGraph;
        if (graph is null) return;
        string expression = GraphExpressionBox.Text.Trim();
        IReadOnlyList<RealExpression> compiled;
        try { compiled = ValidateGraphExpression(expression); }
        catch (FormatException ex) { GraphAnalysisText.Text = ex.Message; return; }
        graph.Expressions.Add(new GraphExpression
        {
            Expression = expression,
            Color = GraphPalette[graph.Expressions.Count % GraphPalette.Length]
        });
        EnsureAutomaticSliders(graph, compiled.SelectMany(item => item.Variables));
        GraphExpressionBox.Text = "y = ";
        RecordChange(); RefreshGraphEditor(); RenderNotebook();
    }

    private static void EnsureAutomaticSliders(GraphWidget graph, IEnumerable<string> variables)
    {
        foreach (string variable in variables.Distinct(StringComparer.OrdinalIgnoreCase)
                     .Where(value => value is not ("x" or "y" or "t" or "theta")))
            if (!graph.Sliders.Any(slider => slider.Name.Equals(variable, StringComparison.OrdinalIgnoreCase)))
                graph.Sliders.Add(new GraphSlider { Name = variable });
    }

    private static IReadOnlyList<RealExpression> ValidateGraphExpression(string raw)
    {
        raw = raw.Trim();
        if (raw.Length == 0) throw new FormatException("Enter a graph expression.");
        string lower = raw.ToLowerInvariant();
        if (raw.StartsWith('(') && raw.EndsWith(')') && raw.Contains(','))
        {
            string[] coordinates = raw[1..^1].Split(',', 2);
            return [ExpressionEvaluator.CompileExpression(coordinates[0]), ExpressionEvaluator.CompileExpression(coordinates[1])];
        }
        int inequality = raw.IndexOfAny(['>', '<']);
        if (inequality >= 0)
            return [ExpressionEvaluator.CompileExpression(raw[(inequality + 1)..])];
        if (lower.StartsWith("x=") && raw.Contains(','))
        {
            string[] pieces = raw.Split(',', 2);
            int secondEquals = pieces[1].IndexOf('=');
            if (secondEquals < 0) throw new FormatException("A parametric curve needs x=... and y=....");
            return
            [
                ExpressionEvaluator.CompileExpression(pieces[0][(pieces[0].IndexOf('=') + 1)..]),
                ExpressionEvaluator.CompileExpression(pieces[1][(secondEquals + 1)..])
            ];
        }
        if (lower.StartsWith("x=") || lower.StartsWith("r="))
            return [ExpressionEvaluator.CompileExpression(raw[(raw.IndexOf('=') + 1)..])];
        int equals = raw.IndexOf('=');
        if (equals >= 0 && !lower.StartsWith("y=") && !lower.StartsWith("f("))
            return [ExpressionEvaluator.CompileExpression($"({raw[..equals]})-({raw[(equals + 1)..]})")];
        return [ExpressionEvaluator.CompileExpression(raw)];
    }

    private static bool TryEvaluateGraphPoint(string raw, IReadOnlyDictionary<string, double> parameters,
        out GraphPoint point)
    {
        point = default;
        if (!raw.StartsWith('(') || !raw.EndsWith(')') || !raw.Contains(',')) return false;
        string[] coordinates = raw[1..^1].Split(',', 2);
        double x = ExpressionEvaluator.CompileExpression(coordinates[0]).Evaluate(parameters);
        double y = ExpressionEvaluator.CompileExpression(coordinates[1]).Evaluate(parameters);
        if (!double.IsFinite(x) || !double.IsFinite(y)) return false;
        point = new GraphPoint(x, y); return true;
    }

    private void AddGraphSlider_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        if (graph is null) return;
        string name = GraphSliderNameBox.Text.Trim().ToLowerInvariant();
        if (name.Length == 0 || name == "x" || !name.All(value => char.IsLetterOrDigit(value) || value == '_') ||
            !char.IsLetter(name[0]) || graph.Sliders.Any(value => value.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            GraphAnalysisText.Text = "Slider name must be a unique identifier other than x.";
            return;
        }
        graph.Sliders.Add(new GraphSlider { Name = name });
        GraphSliderNameBox.Text = NextSliderName(graph);
        RecordChange(); RefreshGraphEditor(); RenderNotebook();
    }

    private static string NextSliderName(GraphWidget graph)
    {
        foreach (char value in "abcdefghijklmnpqrstuvwxyz")
            if (!graph.Sliders.Any(slider => slider.Name == value.ToString())) return value.ToString();
        return $"a{graph.Sliders.Count + 1}";
    }

    private static Dictionary<string, double> GraphParameters(GraphWidget graph) =>
        graph.Sliders.ToDictionary(slider => slider.Name, slider => slider.Value, StringComparer.OrdinalIgnoreCase);

    private void RefreshGraphAnalysisSelectors(GraphWidget graph)
    {
        static Guid? SelectedId(ComboBox combo) =>
            combo.SelectedItem is ComboBoxItem { Tag: Guid id } ? id : null;
        Guid? firstId = SelectedId(GraphAnalysisFirstCombo);
        Guid? secondId = SelectedId(GraphAnalysisSecondCombo);
        GraphAnalysisFirstCombo.Items.Clear();
        GraphAnalysisSecondCombo.Items.Clear();
        for (int index = 0; index < graph.Expressions.Count; index++)
        {
            var expression = graph.Expressions[index];
            string label = $"{index + 1}. {expression.Expression}" + (expression.IsVisible ? "" : "  (hidden)");
            GraphAnalysisFirstCombo.Items.Add(new ComboBoxItem { Content = label, Tag = expression.Id });
            GraphAnalysisSecondCombo.Items.Add(new ComboBoxItem { Content = label, Tag = expression.Id });
        }
        int firstIndex = graph.Expressions.FindIndex(value => value.Id == firstId);
        if (firstIndex < 0) firstIndex = graph.Expressions.FindIndex(value => value.IsVisible);
        if (firstIndex < 0 && graph.Expressions.Count > 0) firstIndex = 0;
        int secondIndex = graph.Expressions.FindIndex(value => value.Id == secondId && value.Id != firstId);
        if (secondIndex < 0)
            secondIndex = graph.Expressions.FindIndex(value => value.IsVisible &&
                (firstIndex < 0 || value.Id != graph.Expressions[firstIndex].Id));
        if (secondIndex < 0 && graph.Expressions.Count > 1) secondIndex = firstIndex == 0 ? 1 : 0;
        GraphAnalysisFirstCombo.SelectedIndex = firstIndex;
        GraphAnalysisSecondCombo.SelectedIndex = secondIndex;
    }

    private static GraphExpression? SelectedAnalysisExpression(GraphWidget graph, ComboBox combo)
    {
        if (combo.SelectedItem is not ComboBoxItem { Tag: Guid id }) return null;
        return graph.Expressions.FirstOrDefault(value => value.Id == id);
    }

    private static RealExpression CompileAnalysisExpression(GraphExpression source)
    {
        string raw = source.Expression.Trim();
        string lower = raw.ToLowerInvariant();
        if (raw.StartsWith('(') || lower.StartsWith("x=") || lower.StartsWith("r=") || raw.Contains(','))
            throw new FormatException("This analysis currently requires an explicit graph y=f(x).");
        int inequality = raw.IndexOfAny(['>', '<']);
        if (inequality >= 0)
        {
            if (!lower.StartsWith('y'))
                throw new FormatException("This analysis currently requires an explicit graph y=f(x).");
            raw = raw[(inequality + 1)..];
        }
        int equals = raw.IndexOf('=');
        if (equals >= 0)
        {
            if (!lower.StartsWith("y=") && !lower.StartsWith("f("))
                throw new FormatException("This analysis currently requires an explicit graph y=f(x).");
            raw = raw[(equals + 1)..];
        }
        return ExpressionEvaluator.CompileExpression(raw);
    }

    private void GraphRoots_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        var source = graph is null ? null : SelectedAnalysisExpression(graph, GraphAnalysisFirstCombo);
        if (graph is null || source is null) { GraphAnalysisText.Text = "Choose Function A first."; return; }
        try
        {
            var roots = GraphComputationService.Roots(CompileAnalysisExpression(source),
                graph.XMin, graph.XMax, GraphParameters(graph));
            graph.Analysis.RemoveAll(value => value.Kind == GraphAnalysisKind.Root && value.FirstExpressionId == source.Id);
            graph.Analysis.AddRange(roots.Select((point, index) => new GraphAnalysisObject
            {
                Kind = GraphAnalysisKind.Root, FirstExpressionId = source.Id, X = point.X, Y = point.Y,
                Label = $"R{index + 1}", Color = source.Color
            }));
            GraphAnalysisText.Text = roots.Count == 0 ? "No root is visible in the current x-range." :
                string.Join("   ", roots.Select(value => $"x={value.X:0.###}"));
            RecordChange(); RenderNotebook();
        }
        catch (FormatException ex) { GraphAnalysisText.Text = ex.Message; }
    }

    private void GraphExtrema_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        var source = graph is null ? null : SelectedAnalysisExpression(graph, GraphAnalysisFirstCombo);
        if (graph is null || source is null) { GraphAnalysisText.Text = "Choose Function A first."; return; }
        try
        {
            var extrema = GraphComputationService.Extrema(CompileAnalysisExpression(source),
                graph.XMin, graph.XMax, GraphParameters(graph));
            graph.Analysis.RemoveAll(value => value.Kind == GraphAnalysisKind.Extremum && value.FirstExpressionId == source.Id);
            graph.Analysis.AddRange(extrema.Select((point, index) => new GraphAnalysisObject
            {
                Kind = GraphAnalysisKind.Extremum, FirstExpressionId = source.Id, X = point.X, Y = point.Y,
                Label = $"E{index + 1}", Color = source.Color
            }));
            GraphAnalysisText.Text = extrema.Count == 0 ? "No sampled extremum is visible." :
                string.Join("   ", extrema.Select(value => $"({value.X:0.###}, {value.Y:0.###})"));
            RecordChange(); RenderNotebook();
        }
        catch (FormatException ex) { GraphAnalysisText.Text = ex.Message; }
    }

    private void GraphInflections_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        var source = graph is null ? null : SelectedAnalysisExpression(graph, GraphAnalysisFirstCombo);
        if (graph is null || source is null) { GraphAnalysisText.Text = "Choose Function A first."; return; }
        try
        {
            var points = GraphComputationService.InflectionPoints(CompileAnalysisExpression(source),
                graph.XMin, graph.XMax, GraphParameters(graph));
            graph.Analysis.RemoveAll(value => value.Kind == GraphAnalysisKind.Inflection && value.FirstExpressionId == source.Id);
            graph.Analysis.AddRange(points.Select((point, index) => new GraphAnalysisObject
            {
                Kind = GraphAnalysisKind.Inflection, FirstExpressionId = source.Id, X = point.X, Y = point.Y,
                Label = $"P{index + 1}", Color = source.Color
            }));
            GraphAnalysisText.Text = points.Count == 0 ? "No sampled inflection point is visible." :
                string.Join("   ", points.Select(value => $"({value.X:0.###}, {value.Y:0.###})"));
            RecordChange(); RenderNotebook();
        }
        catch (FormatException ex) { GraphAnalysisText.Text = ex.Message; }
    }

    private void GraphAsymptotes_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        var source = graph is null ? null : SelectedAnalysisExpression(graph, GraphAnalysisFirstCombo);
        if (graph is null || source is null) { GraphAnalysisText.Text = "Choose Function A first."; return; }
        try
        {
            var values = GraphComputationService.VerticalAsymptotes(CompileAnalysisExpression(source),
                graph.XMin, graph.XMax, GraphParameters(graph));
            graph.Analysis.RemoveAll(value => value.Kind == GraphAnalysisKind.Asymptote && value.FirstExpressionId == source.Id);
            graph.Analysis.AddRange(values.Select((x, index) => new GraphAnalysisObject
            {
                Kind = GraphAnalysisKind.Asymptote, FirstExpressionId = source.Id,
                X = x, Label = $"a{index + 1}: x={x:0.###}", Color = source.Color
            }));
            GraphAnalysisText.Text = values.Count == 0 ? "No vertical asymptote detected in the current range." :
                string.Join("   ", values.Select(value => $"x={value:0.###}"));
            RecordChange(); RenderNotebook();
        }
        catch (FormatException ex) { GraphAnalysisText.Text = ex.Message; }
    }

    private void GraphTable_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        var source = graph is null ? null : SelectedAnalysisExpression(graph, GraphAnalysisFirstCombo);
        if (graph is null || source is null) { GraphAnalysisText.Text = "Choose Function A first."; return; }
        double? start = PromptForNumber("Table start x", graph.XMin, graph.XMin, graph.XMax);
        if (start is null) return;
        double? end = PromptForNumber("Table end x", graph.XMax, start.Value, graph.XMax);
        if (end is null) return;
        double defaultStep = System.Math.Max(.001, (end.Value - start.Value) / 10);
        double? step = PromptForNumber("Table step", defaultStep, .000001, System.Math.Max(.000001, end.Value - start.Value));
        if (step is null) return;
        try
        {
            var values = GraphComputationService.ValueTable(CompileAnalysisExpression(source), start.Value,
                end.Value, step.Value, GraphParameters(graph));
            GraphAnalysisText.Text = string.Join("   ", values.Take(12).Select(value =>
                $"{value.X:0.###} → {(double.IsFinite(value.Y) ? value.Y.ToString("0.######", CultureInfo.CurrentCulture) : "undefined")}")) +
                (values.Count > 12 ? $"   … ({values.Count} rows)" : "");
            var dialog = new SaveFileDialog { Filter = "CSV table (*.csv)|*.csv", FileName = $"{graph.Name}-table.csv" };
            if (dialog.ShowDialog(this) == true)
                File.WriteAllLines(dialog.FileName, new[] { "x,y" }.Concat(values.Select(value =>
                    $"{value.X.ToString("R", CultureInfo.InvariantCulture)},{value.Y.ToString("R", CultureInfo.InvariantCulture)}")));
        }
        catch (Exception ex) { GraphAnalysisText.Text = ex.Message; }
    }

    private void GraphIntersections_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        if (graph is null) return;
        var first = SelectedAnalysisExpression(graph, GraphAnalysisFirstCombo);
        var second = SelectedAnalysisExpression(graph, GraphAnalysisSecondCombo);
        if (first is null || second is null)
        { GraphAnalysisText.Text = "Choose Function A and Function B."; return; }
        if (first.Id == second.Id)
        { GraphAnalysisText.Text = "Choose two different functions."; return; }
        try
        {
            var points = GraphComputationService.Intersections(
                CompileAnalysisExpression(first), CompileAnalysisExpression(second),
                graph.XMin, graph.XMax, GraphParameters(graph));
            graph.Analysis.RemoveAll(value => value.Kind == GraphAnalysisKind.Intersection &&
                ((value.FirstExpressionId == first.Id && value.SecondExpressionId == second.Id) ||
                 (value.FirstExpressionId == second.Id && value.SecondExpressionId == first.Id)));
            graph.Analysis.AddRange(points.Select((point, index) => new GraphAnalysisObject
            {
                Kind = GraphAnalysisKind.Intersection, FirstExpressionId = first.Id,
                SecondExpressionId = second.Id, X = point.X, Y = point.Y,
                Label = $"I{index + 1}", Color = "#DC2626"
            }));
            GraphAnalysisText.Text = points.Count == 0 ? "No intersection is visible." :
                string.Join("   ", points.Select(value => $"({value.X:0.###}, {value.Y:0.###})"));
            RecordChange(); RenderNotebook();
        }
        catch (FormatException ex) { GraphAnalysisText.Text = ex.Message; }
    }

    private void GraphDerivative_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        var source = graph is null ? null : SelectedAnalysisExpression(graph, GraphAnalysisFirstCombo);
        if (graph is null || source is null) { GraphAnalysisText.Text = "Choose Function A first."; return; }
        double? x = PromptForNumber("Derivative at x", 0, graph.XMin, graph.XMax);
        if (x is null) return;
        try
        {
            var expression = CompileAnalysisExpression(source);
            double y = expression.Evaluate(x.Value, GraphParameters(graph));
            double slope = GraphComputationService.Derivative(expression, x.Value, GraphParameters(graph));
            graph.Analysis.RemoveAll(value => value.Kind == GraphAnalysisKind.Derivative && value.FirstExpressionId == source.Id);
            graph.Analysis.Add(new GraphAnalysisObject
            {
                Kind = GraphAnalysisKind.Derivative, FirstExpressionId = source.Id,
                X = x.Value, Y = y, EndX = slope, Label = $"f′={slope:0.###}", Color = source.Color
            });
            GraphAnalysisText.Text = $"f′({x.Value:0.###}) = {slope:0.###}";
            RecordChange(); RenderNotebook();
        }
        catch (FormatException ex) { GraphAnalysisText.Text = ex.Message; }
    }

    private void GraphIntegral_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        var source = graph is null ? null : SelectedAnalysisExpression(graph, GraphAnalysisFirstCombo);
        if (graph is null || source is null) { GraphAnalysisText.Text = "Choose Function A first."; return; }
        double? start = PromptForNumber("Integral start", 0, graph.XMin, graph.XMax);
        if (start is null) return;
        double? end = PromptForNumber("Integral end", 1, graph.XMin, graph.XMax);
        if (end is null) return;
        try
        {
            double value = GraphComputationService.Integral(CompileAnalysisExpression(source),
                start.Value, end.Value, GraphParameters(graph));
            graph.Analysis.RemoveAll(item => item.Kind == GraphAnalysisKind.Integral && item.FirstExpressionId == source.Id);
            graph.Analysis.Add(new GraphAnalysisObject
            {
                Kind = GraphAnalysisKind.Integral, FirstExpressionId = source.Id,
                X = start.Value, EndX = end.Value, Y = value, Label = $"∫={value:0.###}", Color = source.Color
            });
            GraphAnalysisText.Text = double.IsFinite(value) ? $"Integral = {value:0.######}" : "Integral is undefined across this interval.";
            RecordChange(); RenderNotebook();
        }
        catch (FormatException ex) { GraphAnalysisText.Text = ex.Message; }
    }

    private void ClearGraphAnalysis_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        if (graph is null || graph.Analysis.Count == 0) return;
        graph.Analysis.Clear();
        GraphAnalysisText.Text = "Analysis results cleared.";
        RecordChange(); RenderNotebook();
    }

    private void GraphViewOption_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph; if (graph is null) return;
        graph.ShowGrid = GraphGridCheck.IsChecked == true;
        graph.ShowAxes = GraphAxesCheck.IsChecked == true;
        RecordChange(); RenderNotebook();
    }

    private void ResetGraphView_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph; if (graph is null) return;
        graph.XMin = -10; graph.XMax = 10; graph.YMin = -7; graph.YMax = 7;
        RecordChange(); RenderNotebook();
    }

    private void SetGraphRange_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph; if (graph is null) return;
        double? xMin = PromptForNumber("Minimum x", graph.XMin, -1_000_000, 1_000_000);
        if (xMin is null) return;
        double? xMax = PromptForNumber("Maximum x", graph.XMax, xMin.Value + 0.0001, 1_000_000);
        if (xMax is null) return;
        double? yMin = PromptForNumber("Minimum y", graph.YMin, -1_000_000, 1_000_000);
        if (yMin is null) return;
        double? yMax = PromptForNumber("Maximum y", graph.YMax, yMin.Value + 0.0001, 1_000_000);
        if (yMax is null) return;
        graph.XMin = xMin.Value; graph.XMax = xMax.Value;
        graph.YMin = yMin.Value; graph.YMax = yMax.Value;
        RecordChange(); RenderNotebook();
    }

    private void FitGraphView_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph; if (graph is null) return;
        var values = new List<double>();
        var parameters = GraphParameters(graph);
        foreach (var source in graph.Expressions.Where(value => value.IsVisible))
        {
            string text = source.Expression.Trim();
            if (text.StartsWith("x=", StringComparison.OrdinalIgnoreCase) ||
                text.StartsWith("r=", StringComparison.OrdinalIgnoreCase) ||
                (text.Contains('=') && !text.StartsWith("y", StringComparison.OrdinalIgnoreCase))) continue;
            try
            {
                var expression = ExpressionEvaluator.CompileExpression(text);
                for (int index = 0; index <= 500; index++)
                {
                    double x = graph.XMin + (graph.XMax - graph.XMin) * index / 500;
                    double y = expression.Evaluate(x, parameters);
                    if (double.IsFinite(y) && System.Math.Abs(y) < 1e8) values.Add(y);
                }
            }
            catch (FormatException) { }
        }
        if (values.Count < 2) { GraphAnalysisText.Text = "No explicit function can be fitted."; return; }
        values.Sort();
        double lower = values[(int)(values.Count * 0.02)];
        double upper = values[(int)(values.Count * 0.98)];
        double padding = System.Math.Max(1, (upper - lower) * 0.12);
        graph.YMin = lower - padding; graph.YMax = upper + padding;
        RecordChange(); RenderNotebook();
    }

    private void DeleteGraph_Click(object sender, RoutedEventArgs e)
    {
        DeleteSelectedGraph();
    }

    private bool DeleteSelectedGraph()
    {
        if (_document is null || SelectedGraph is not { } graph) return false;
        if (graph.IsLocked) { _viewModel.StatusText = "Unlock the graph before deleting it"; return true; }
        _document.Graphs.Remove(graph);
        _selectedGraphId = null;
        CloseGraphEditor(false);
        RecordChange(); RenderNotebook();
        _viewModel.StatusText = "Graph deleted";
        return true;
    }

    private void ExportGraph_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        if (graph is null) { _viewModel.StatusText = "Select a graph first"; return; }
        var dialog = new SaveFileDialog { Filter = "PNG image (*.png)|*.png", FileName = $"{graph.Name}.png" };
        if (dialog.ShowDialog(this) != true) return;
        FrameworkElement visual = CreateGraphVisual(graph, false);
        visual.Measure(new Size(graph.Width, graph.Height));
        visual.Arrange(new Rect(0, 0, graph.Width, graph.Height));
        visual.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)System.Math.Ceiling(graph.Width),
            (int)System.Math.Ceiling(graph.Height), 144, 144, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(dialog.FileName); encoder.Save(stream);
        _viewModel.StatusText = "Graph exported as PNG";
    }

    private void ExportGraphSvg_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        if (graph is null) { _viewModel.StatusText = "Select a graph first"; return; }
        var dialog = new SaveFileDialog { Filter = "SVG vector image (*.svg)|*.svg", FileName = $"{graph.Name}.svg" };
        if (dialog.ShowDialog(this) != true) return;
        double header = 38, plotHeight = graph.Height - header;
        double MapX(double x) => (x - graph.XMin) / (graph.XMax - graph.XMin) * graph.Width;
        double MapY(double y) => header + (graph.YMax - y) / (graph.YMax - graph.YMin) * plotHeight;
        var lines = new List<string>
        {
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{graph.Width:0}\" height=\"{graph.Height:0}\" viewBox=\"0 0 {graph.Width:0.###} {graph.Height:0.###}\">",
            "<rect width=\"100%\" height=\"100%\" fill=\"white\"/>",
            $"<text x=\"12\" y=\"24\" font-family=\"Segoe UI, sans-serif\" font-size=\"14\" font-weight=\"600\">{System.Security.SecurityElement.Escape(graph.Name)}</text>",
            $"<clipPath id=\"plot\"><rect x=\"0\" y=\"{header}\" width=\"{graph.Width:0.###}\" height=\"{plotHeight:0.###}\"/></clipPath>",
            "<g clip-path=\"url(#plot)\">"
        };
        if (graph.ShowAxes)
        {
            if (graph.XMin <= 0 && graph.XMax >= 0) lines.Add($"<line x1=\"{MapX(0):0.###}\" y1=\"{header}\" x2=\"{MapX(0):0.###}\" y2=\"{graph.Height:0.###}\" stroke=\"#64748B\"/>");
            if (graph.YMin <= 0 && graph.YMax >= 0) lines.Add($"<line x1=\"0\" y1=\"{MapY(0):0.###}\" x2=\"{graph.Width:0.###}\" y2=\"{MapY(0):0.###}\" stroke=\"#64748B\"/>");
        }
        var parameters = GraphParameters(graph);
        foreach (var expression in graph.Expressions.Where(value => value.IsVisible))
        {
            try
            {
                foreach (var segment in SampleGraphExpression(expression.Expression, graph, parameters, (int)graph.Width))
                {
                    string points = string.Join(" ", segment.Select(point => $"{MapX(point.X):0.###},{MapY(point.Y):0.###}"));
                    lines.Add($"<polyline points=\"{points}\" fill=\"none\" stroke=\"{expression.Color}\" stroke-width=\"{expression.Thickness:0.###}\" stroke-linejoin=\"round\"/>");
                }
            }
            catch (FormatException) { }
        }
        lines.Add("</g></svg>"); File.WriteAllLines(dialog.FileName, lines);
        _viewModel.StatusText = "Graph exported as SVG";
    }

    private void RenderGraphWidgets()
    {
        if (_document is null) return;
        foreach (var graph in _document.Graphs.Where(value => value.IsVisible))
            AddCanvasChild(CreateGraphVisual(graph, graph.Id == _selectedGraphId), graph.X, graph.Y);
    }

    private FrameworkElement CreateGraphVisual(GraphWidget graph, bool selected)
    {
        var root = new Grid { Width = graph.Width, Height = graph.Height, Background = Brushes.White };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(38) });
        root.RowDefinitions.Add(new RowDefinition());
        var header = new Grid { Background = BrushOf(selected ? "#EEF2FF" : "#F8FAFC") };
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(new TextBlock
        {
            Text = graph.Name, FontSize = 14, FontWeight = FontWeights.SemiBold,
            Foreground = BrushOf("#1F2937"), VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(13, 0, 0, 0)
        });
        var range = new TextBlock
        {
            Text = $"x [{graph.XMin:0.##}, {graph.XMax:0.##}]  y [{graph.YMin:0.##}, {graph.YMax:0.##}]",
            FontSize = 10, Foreground = BrushOf("#64748B"), VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 13, 0)
        };
        Grid.SetColumn(range, 1); header.Children.Add(range);
        root.Children.Add(header);
        var plot = new Canvas
        {
            Width = graph.Width - 2, Height = graph.Height - 40,
            Background = Brushes.White, ClipToBounds = true
        };
        Grid.SetRow(plot, 1); root.Children.Add(plot);
        RenderGraphPlane(graph, plot);
        var border = new Border
        {
            Width = graph.Width, Height = graph.Height, Child = root,
            BorderBrush = BrushOf(selected ? "#6366F1" : "#CBD5E1"),
            BorderThickness = new Thickness(selected ? 2.5 : 1.2),
            CornerRadius = new CornerRadius(12), ClipToBounds = true, Background = Brushes.White
        };
        if (selected)
        {
            void AddHandle(double width, double height, HorizontalAlignment horizontal,
                VerticalAlignment vertical, Cursor cursor, Thickness margin)
            {
                var handle = new Border
                {
                    Width = width, Height = height, HorizontalAlignment = horizontal,
                    VerticalAlignment = vertical, Background = BrushOf("#6366F1"),
                    CornerRadius = new CornerRadius(System.Math.Min(width, height) / 2),
                    Margin = margin, Cursor = cursor
                };
                root.Children.Add(handle); Grid.SetRowSpan(handle, 2);
            }
            AddHandle(12, 12, HorizontalAlignment.Left, VerticalAlignment.Top,
                Cursors.SizeNWSE, new Thickness(3));
            AddHandle(12, 12, HorizontalAlignment.Right, VerticalAlignment.Top,
                Cursors.SizeNESW, new Thickness(3));
            AddHandle(12, 12, HorizontalAlignment.Left, VerticalAlignment.Bottom,
                Cursors.SizeNESW, new Thickness(3));
            AddHandle(12, 12, HorizontalAlignment.Right, VerticalAlignment.Bottom,
                Cursors.SizeNWSE, new Thickness(3));
            AddHandle(5, 32, HorizontalAlignment.Left, VerticalAlignment.Center,
                Cursors.SizeWE, new Thickness(2, 0, 0, 0));
            AddHandle(5, 32, HorizontalAlignment.Right, VerticalAlignment.Center,
                Cursors.SizeWE, new Thickness(0, 0, 2, 0));
            AddHandle(32, 5, HorizontalAlignment.Center, VerticalAlignment.Top,
                Cursors.SizeNS, new Thickness(0, 2, 0, 0));
            AddHandle(32, 5, HorizontalAlignment.Center, VerticalAlignment.Bottom,
                Cursors.SizeNS, new Thickness(0, 0, 0, 2));
        }
        return border;
    }

    private static void RenderGraphPlane(GraphWidget graph, Canvas plot)
    {
        double width = plot.Width, height = plot.Height;
        double MapX(double x) => (x - graph.XMin) / (graph.XMax - graph.XMin) * width;
        double MapY(double y) => height - (y - graph.YMin) / (graph.YMax - graph.YMin) * height;
        void AddLine(double x1, double y1, double x2, double y2, string color, double thickness)
            => plot.Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = BrushOf(color), StrokeThickness = thickness });
        static double NiceStep(double span)
        {
            double raw = span / 8;
            double power = System.Math.Pow(10, System.Math.Floor(System.Math.Log10(raw)));
            double value = raw / power;
            return (value < 2 ? 1 : value < 5 ? 2 : 5) * power;
        }
        if (graph.ShowGrid)
        {
            double xStep = NiceStep(graph.XMax - graph.XMin), yStep = NiceStep(graph.YMax - graph.YMin);
            for (double x = System.Math.Ceiling(graph.XMin / xStep) * xStep; x <= graph.XMax; x += xStep)
                AddLine(MapX(x), 0, MapX(x), height, "#E9EEF7", 0.8);
            for (double y = System.Math.Ceiling(graph.YMin / yStep) * yStep; y <= graph.YMax; y += yStep)
                AddLine(0, MapY(y), width, MapY(y), "#E9EEF7", 0.8);
        }
        if (graph.ShowAxes)
        {
            if (graph.YMin <= 0 && graph.YMax >= 0) AddLine(0, MapY(0), width, MapY(0), "#64748B", 1.25);
            if (graph.XMin <= 0 && graph.XMax >= 0) AddLine(MapX(0), 0, MapX(0), height, "#64748B", 1.25);
        }
        var parameters = GraphParameters(graph);
        foreach (var function in graph.Expressions.Where(value => value.IsVisible))
        {
            try
            {
                string raw = function.Expression.Trim();
                if (TryEvaluateGraphPoint(raw, parameters, out GraphPoint graphPoint))
                {
                    var pointDot = new Ellipse
                    {
                        Width = 9, Height = 9, Fill = BrushOf(function.Color),
                        Stroke = Brushes.White, StrokeThickness = 1.4
                    };
                    Canvas.SetLeft(pointDot, MapX(graphPoint.X) - 4.5);
                    Canvas.SetTop(pointDot, MapY(graphPoint.Y) - 4.5);
                    plot.Children.Add(pointDot);
                    continue;
                }
                bool greater = raw.Contains('>'), less = raw.Contains('<');
                if ((greater || less) && raw.TrimStart().StartsWith("y", StringComparison.OrdinalIgnoreCase))
                {
                    int separator = raw.IndexOfAny(['>', '<']);
                    var boundary = GraphComputationService.Sample(
                        ExpressionEvaluator.CompileExpression(raw[(separator + 1)..]),
                        graph.XMin, graph.XMax, graph.YMin, graph.YMax, parameters, (int)width);
                    foreach (var segment in boundary.Segments)
                    {
                        var fill = new List<Point> { new(MapX(segment[0].X), greater ? 0 : height) };
                        fill.AddRange(segment.Select(value => new Point(MapX(value.X), MapY(value.Y))));
                        fill.Add(new Point(MapX(segment[^1].X), greater ? 0 : height));
                        plot.Children.Add(new Polygon { Points = new PointCollection(fill), Fill = BrushOf(function.Color, 0.1) });
                    }
                }
                foreach (var segment in SampleGraphExpression(raw, graph, parameters, (int)width))
                    plot.Children.Add(new Polyline
                    {
                        Points = new PointCollection(segment.Select(value => new Point(MapX(value.X), MapY(value.Y)))),
                        Stroke = BrushOf(function.Color), StrokeThickness = function.Thickness,
                        StrokeLineJoin = PenLineJoin.Round
                    });
            }
            catch (FormatException) { }
        }
        foreach (var analysis in graph.Analysis.Where(value => value.IsVisible))
        {
            if (analysis.Kind == GraphAnalysisKind.Integral)
            {
                plot.Children.Add(new TextBlock
                {
                    Text = analysis.Label, Foreground = BrushOf(analysis.Color),
                    Background = BrushOf("#FFFFFF", 0.86), Padding = new Thickness(3, 1, 3, 1)
                });
                Canvas.SetLeft(plot.Children[^1], MapX((analysis.X + analysis.EndX) / 2));
                Canvas.SetTop(plot.Children[^1], 10);
                continue;
            }
            if (analysis.Kind == GraphAnalysisKind.Derivative)
            {
                double dx = (graph.XMax - graph.XMin) / 5;
                AddLine(MapX(analysis.X - dx), MapY(analysis.Y - analysis.EndX * dx),
                    MapX(analysis.X + dx), MapY(analysis.Y + analysis.EndX * dx), analysis.Color, 1.5);
            }
            if (analysis.Kind == GraphAnalysisKind.Asymptote)
            {
                AddLine(MapX(analysis.X), 0, MapX(analysis.X), height, analysis.Color, 1.4);
                continue;
            }
            double px = MapX(analysis.X), py = MapY(analysis.Y);
            var dot = new Ellipse { Width = 9, Height = 9, Fill = BrushOf(analysis.Color), Stroke = Brushes.White, StrokeThickness = 1.5 };
            Canvas.SetLeft(dot, px - 4.5); Canvas.SetTop(dot, py - 4.5); plot.Children.Add(dot);
            var label = new TextBlock
            {
                Text = $"{analysis.Label} ({analysis.X:0.##}, {analysis.Y:0.##})",
                FontSize = 10, Foreground = BrushOf(analysis.Color), Background = BrushOf("#FFFFFF", 0.82)
            };
            Canvas.SetLeft(label, px + 6); Canvas.SetTop(label, py - 18); plot.Children.Add(label);
        }
    }

    private static IReadOnlyList<IReadOnlyList<GraphPoint>> SampleGraphExpression(string raw,
        GraphWidget graph, IReadOnlyDictionary<string, double> parameters, int pixelWidth)
    {
        raw = raw.Trim();
        int inequality = raw.IndexOfAny(['>', '<']);
        if (inequality >= 0 && raw.TrimStart().StartsWith("y", StringComparison.OrdinalIgnoreCase))
            raw = "y=" + raw[(inequality + 1)..];

        string lower = raw.ToLowerInvariant();
        if (lower.StartsWith("x=") && raw.Contains(','))
        {
            string[] pieces = raw.Split(',', 2);
            string xText = pieces[0][(pieces[0].IndexOf('=') + 1)..];
            int yEquals = pieces[1].IndexOf('=');
            if (yEquals < 0) throw new FormatException("A parametric curve needs x=... and y=....");
            string yText = pieces[1][(yEquals + 1)..];
            var xExpression = CompileGraphCached(xText);
            var yExpression = CompileGraphCached(yText);
            var values = new Dictionary<string, double>(parameters, StringComparer.OrdinalIgnoreCase);
            var points = new List<GraphPoint>();
            int count = System.Math.Clamp(pixelWidth * 2, 300, 3000);
            for (int index = 0; index <= count; index++)
            {
                values["t"] = 2 * System.Math.PI * index / count;
                double x = xExpression.Evaluate(values), y = yExpression.Evaluate(values);
                if (double.IsFinite(x) && double.IsFinite(y)) points.Add(new GraphPoint(x, y));
            }
            return [points];
        }
        if (lower.StartsWith("r="))
        {
            var radial = CompileGraphCached(raw[(raw.IndexOf('=') + 1)..]);
            var values = new Dictionary<string, double>(parameters, StringComparer.OrdinalIgnoreCase);
            var points = new List<GraphPoint>();
            int count = System.Math.Clamp(pixelWidth * 2, 300, 3000);
            for (int index = 0; index <= count; index++)
            {
                double angle = 2 * System.Math.PI * index / count;
                values["t"] = angle; values["theta"] = angle;
                double radius = radial.Evaluate(values);
                if (double.IsFinite(radius)) points.Add(new GraphPoint(radius * System.Math.Cos(angle), radius * System.Math.Sin(angle)));
            }
            return [points];
        }
        if (lower.StartsWith("x=") && !raw.Contains(','))
        {
            var expression = CompileGraphCached(raw[(raw.IndexOf('=') + 1)..]);
            var values = new Dictionary<string, double>(parameters, StringComparer.OrdinalIgnoreCase);
            var points = new List<GraphPoint>();
            int count = System.Math.Clamp(pixelWidth * 2, 300, 3000);
            for (int index = 0; index <= count; index++)
            {
                double y = graph.YMin + (graph.YMax - graph.YMin) * index / count;
                values["y"] = y;
                double x = expression.Evaluate(values);
                if (double.IsFinite(x)) points.Add(new GraphPoint(x, y));
            }
            return [points];
        }
        int equals = raw.IndexOf('=');
        bool explicitY = lower.StartsWith("y=") || lower.StartsWith("f(");
        if (equals >= 0 && !explicitY)
        {
            string left = raw[..equals], right = raw[(equals + 1)..];
            return SampleImplicit(CompileGraphCached($"({left})-({right})"), graph, parameters);
        }
        return GraphComputationService.Sample(CompileGraphCached(raw),
            graph.XMin, graph.XMax, graph.YMin, graph.YMax, parameters, pixelWidth).Segments;
    }

    private static RealExpression CompileGraphCached(string expression)
    {
        expression = expression.Trim();
        if (GraphExpressionCache.Count > 512) GraphExpressionCache.Clear();
        return GraphExpressionCache.GetOrAdd(expression, ExpressionEvaluator.CompileExpression);
    }

    private static IReadOnlyList<IReadOnlyList<GraphPoint>> SampleImplicit(RealExpression expression,
        GraphWidget graph, IReadOnlyDictionary<string, double> parameters)
    {
        const int columns = 180, rows = 130;
        var values = new double[columns + 1, rows + 1];
        var variables = new Dictionary<string, double>(parameters, StringComparer.OrdinalIgnoreCase);
        for (int xIndex = 0; xIndex <= columns; xIndex++)
        {
            variables["x"] = graph.XMin + (graph.XMax - graph.XMin) * xIndex / columns;
            for (int yIndex = 0; yIndex <= rows; yIndex++)
            {
                variables["y"] = graph.YMin + (graph.YMax - graph.YMin) * yIndex / rows;
                values[xIndex, yIndex] = expression.Evaluate(variables);
            }
        }
        var segments = new List<IReadOnlyList<GraphPoint>>();
        for (int xIndex = 0; xIndex < columns; xIndex++)
        for (int yIndex = 0; yIndex < rows; yIndex++)
        {
            double x0 = graph.XMin + (graph.XMax - graph.XMin) * xIndex / columns;
            double x1 = graph.XMin + (graph.XMax - graph.XMin) * (xIndex + 1) / columns;
            double y0 = graph.YMin + (graph.YMax - graph.YMin) * yIndex / rows;
            double y1 = graph.YMin + (graph.YMax - graph.YMin) * (yIndex + 1) / rows;
            var corners = new[]
            {
                (new GraphPoint(x0, y0), values[xIndex, yIndex]),
                (new GraphPoint(x1, y0), values[xIndex + 1, yIndex]),
                (new GraphPoint(x1, y1), values[xIndex + 1, yIndex + 1]),
                (new GraphPoint(x0, y1), values[xIndex, yIndex + 1])
            };
            var crossings = new List<GraphPoint>();
            for (int edge = 0; edge < 4; edge++)
            {
                var first = corners[edge]; var second = corners[(edge + 1) % 4];
                if (!double.IsFinite(first.Item2) || !double.IsFinite(second.Item2) ||
                    System.Math.Sign(first.Item2) == System.Math.Sign(second.Item2)) continue;
                double ratio = System.Math.Abs(first.Item2) /
                    (System.Math.Abs(first.Item2) + System.Math.Abs(second.Item2));
                crossings.Add(new GraphPoint(first.Item1.X + (second.Item1.X - first.Item1.X) * ratio,
                    first.Item1.Y + (second.Item1.Y - first.Item1.Y) * ratio));
            }
            if (crossings.Count >= 2) segments.Add([crossings[0], crossings[1]]);
            if (crossings.Count == 4) segments.Add([crossings[2], crossings[3]]);
        }
        return segments;
    }

    private GraphWidget? HitGraph(Point position) => _document?.Graphs.AsEnumerable().Reverse()
        .FirstOrDefault(graph => graph.IsVisible && position.X >= graph.X && position.X <= graph.X + graph.Width &&
            position.Y >= graph.Y && position.Y <= graph.Y + graph.Height);

    private static GraphResizeHandle HitGraphResizeHandle(GraphWidget graph, Point position)
    {
        const double band = 14;
        bool left = System.Math.Abs(position.X - graph.X) <= band;
        bool right = System.Math.Abs(position.X - (graph.X + graph.Width)) <= band;
        bool top = System.Math.Abs(position.Y - graph.Y) <= band;
        bool bottom = System.Math.Abs(position.Y - (graph.Y + graph.Height)) <= band;
        if (left && top) return GraphResizeHandle.TopLeft;
        if (right && top) return GraphResizeHandle.TopRight;
        if (left && bottom) return GraphResizeHandle.BottomLeft;
        if (right && bottom) return GraphResizeHandle.BottomRight;
        if (left) return GraphResizeHandle.Left;
        if (right) return GraphResizeHandle.Right;
        if (top) return GraphResizeHandle.Top;
        if (bottom) return GraphResizeHandle.Bottom;
        return GraphResizeHandle.None;
    }

    private static Cursor CursorFor(GraphResizeHandle handle) => handle switch
    {
        GraphResizeHandle.Left or GraphResizeHandle.Right => Cursors.SizeWE,
        GraphResizeHandle.Top or GraphResizeHandle.Bottom => Cursors.SizeNS,
        GraphResizeHandle.TopLeft or GraphResizeHandle.BottomRight => Cursors.SizeNWSE,
        GraphResizeHandle.TopRight or GraphResizeHandle.BottomLeft => Cursors.SizeNESW,
        _ => Cursors.Hand
    };

    private bool UpdateGraphPointerStatus(Point position)
    {
        var graph = HitGraph(position);
        if (graph is null || _tool != ToolMode.Move) return false;
        GraphResizeHandle handle = graph.IsLocked ? GraphResizeHandle.None : HitGraphResizeHandle(graph, position);
        _graphHoverCursor = handle == GraphResizeHandle.None
            ? (_graphEditMode ? Cursors.SizeAll : Cursors.Hand)
            : CursorFor(handle);
        if (_graphEditMode && graph.Id == _selectedGraphId && position.Y >= graph.Y + 38)
        {
            double x = graph.XMin + (position.X - graph.X) / graph.Width * (graph.XMax - graph.XMin);
            double y = graph.YMax - (position.Y - graph.Y - 38) / System.Math.Max(1, graph.Height - 38) *
                (graph.YMax - graph.YMin);
            _viewModel.StatusText = $"Graph cursor  x = {x:0.###},  y = {y:0.###}";
        }
        return true;
    }

    private bool TryBeginGraphInteraction(Point location, int clickCount)
    {
        var graph = HitGraph(location);
        if (graph is null) { _selectedGraphId = null; return false; }
        ClearGeometrySelection();
        _selectedGraphId = graph.Id;
        _graphPointerStart = location;
        _graphStartX = graph.X; _graphStartY = graph.Y;
        _graphStartWidth = graph.Width; _graphStartHeight = graph.Height;
        _graphStartXMin = graph.XMin; _graphStartXMax = graph.XMax;
        _graphStartYMin = graph.YMin; _graphStartYMax = graph.YMax;
        if (clickCount >= 2) OpenGraphEditor(graph);
        _graphResizeHandle = graph.IsLocked ? GraphResizeHandle.None : HitGraphResizeHandle(graph, location);
        if (_graphResizeHandle != GraphResizeHandle.None) _graphResizing = true;
        else if (!graph.IsLocked && location.Y <= graph.Y + 40) _graphDragging = true;
        else if (_graphEditMode) _graphPanning = true;
        if (_graphDragging || _graphResizing || _graphPanning) Board.CaptureMouse();
        RenderNotebook();
        _viewModel.StatusText = clickCount >= 2 ? "Graph edit mode" : "Graph selected • double-click to edit";
        return true;
    }

    private bool HandleGraphMouseMove(MouseEventArgs e)
    {
        if (!_graphDragging && !_graphResizing && !_graphPanning) return false;
        var graph = SelectedGraph; if (graph is null) return false;
        Vector delta = e.GetPosition(Board) - _graphPointerStart;
        if (_graphDragging)
        {
            graph.X = System.Math.Clamp(_graphStartX + delta.X, 0, PageWidth - graph.Width);
            graph.Y = ClampToPaper(_graphStartY + delta.Y);
        }
        else if (_graphResizing)
        {
            ResizeGraph(graph, delta);
        }
        else
        {
            double dx = delta.X / graph.Width * (_graphStartXMax - _graphStartXMin);
            double dy = delta.Y / graph.Height * (_graphStartYMax - _graphStartYMin);
            graph.XMin = _graphStartXMin - dx; graph.XMax = _graphStartXMax - dx;
            graph.YMin = _graphStartYMin + dy; graph.YMax = _graphStartYMax + dy;
        }
        RenderNotebook(); return true;
    }

    private bool FinishGraphInteraction()
    {
        if (!_graphDragging && !_graphResizing && !_graphPanning) return false;
        _graphDragging = _graphResizing = _graphPanning = false;
        _graphResizeHandle = GraphResizeHandle.None;
        if (Board.IsMouseCaptured) Board.ReleaseMouseCapture();
        RecordChange(); RefreshGraphEditor(); RenderNotebook();
        return true;
    }

    private void ResizeGraph(GraphWidget graph, Vector delta)
    {
        bool fromLeft = _graphResizeHandle is GraphResizeHandle.Left or GraphResizeHandle.TopLeft or GraphResizeHandle.BottomLeft;
        bool fromRight = _graphResizeHandle is GraphResizeHandle.Right or GraphResizeHandle.TopRight or GraphResizeHandle.BottomRight;
        bool fromTop = _graphResizeHandle is GraphResizeHandle.Top or GraphResizeHandle.TopLeft or GraphResizeHandle.TopRight;
        bool fromBottom = _graphResizeHandle is GraphResizeHandle.Bottom or GraphResizeHandle.BottomLeft or GraphResizeHandle.BottomRight;
        bool corner = (fromLeft || fromRight) && (fromTop || fromBottom);

        double requestedWidth = _graphStartWidth + (fromRight ? delta.X : fromLeft ? -delta.X : 0);
        double requestedHeight = _graphStartHeight + (fromBottom ? delta.Y : fromTop ? -delta.Y : 0);
        double width = requestedWidth, height = requestedHeight;
        if (corner)
        {
            double widthScale = requestedWidth / _graphStartWidth;
            double heightScale = requestedHeight / _graphStartHeight;
            double scale = System.Math.Abs(widthScale - 1) >= System.Math.Abs(heightScale - 1)
                ? widthScale : heightScale;
            double maximumWidth = fromLeft ? _graphStartX + _graphStartWidth : PageWidth - _graphStartX;
            double maximumHeight = 900;
            scale = System.Math.Clamp(scale,
                System.Math.Max(320 / _graphStartWidth, 240 / _graphStartHeight),
                System.Math.Min(maximumWidth / _graphStartWidth, maximumHeight / _graphStartHeight));
            width = _graphStartWidth * scale;
            height = _graphStartHeight * scale;
        }
        else
        {
            double maximumWidth = fromLeft ? _graphStartX + _graphStartWidth : PageWidth - _graphStartX;
            width = System.Math.Clamp(width, 320, maximumWidth);
            height = System.Math.Clamp(height, 240, 900);
        }

        double rightEdge = _graphStartX + _graphStartWidth;
        double bottomEdge = _graphStartY + _graphStartHeight;
        graph.Width = width; graph.Height = height;
        graph.X = fromLeft ? rightEdge - width : _graphStartX;
        graph.Y = fromTop ? bottomEdge - height : _graphStartY;
        graph.Y = ClampToPaper(graph.Y);

        // Resizing reveals or hides coordinate space instead of stretching curves.
        double xUnitsPerPixel = (_graphStartXMax - _graphStartXMin) / _graphStartWidth;
        double oldPlotHeight = System.Math.Max(1, _graphStartHeight - 38);
        double newPlotHeight = System.Math.Max(1, height - 38);
        double yUnitsPerPixel = (_graphStartYMax - _graphStartYMin) / oldPlotHeight;
        if (fromLeft) graph.XMin = _graphStartXMax - width * xUnitsPerPixel;
        else if (fromRight) graph.XMax = _graphStartXMin + width * xUnitsPerPixel;
        if (fromTop) graph.YMax = _graphStartYMin + newPlotHeight * yUnitsPerPixel;
        else if (fromBottom) graph.YMin = _graphStartYMax - newPlotHeight * yUnitsPerPixel;
    }

    private void Board_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        Point position = e.GetPosition(Board);
        if (TryHandleAdvancedWheel(position, e.Delta)) { e.Handled = true; return; }
        if (!_graphEditMode || SelectedGraph is not { } graph) return;
        if (HitGraph(position)?.Id != graph.Id) return;
        double factor = e.Delta > 0 ? 0.82 : 1.22;
        double tx = System.Math.Clamp((position.X - graph.X) / graph.Width, 0, 1);
        double ty = System.Math.Clamp((position.Y - graph.Y - 38) / System.Math.Max(1, graph.Height - 38), 0, 1);
        double x = graph.XMin + tx * (graph.XMax - graph.XMin);
        double y = graph.YMax - ty * (graph.YMax - graph.YMin);
        graph.XMin = x + (graph.XMin - x) * factor; graph.XMax = x + (graph.XMax - x) * factor;
        graph.YMin = y + (graph.YMin - y) * factor; graph.YMax = y + (graph.YMax - y) * factor;
        _dirty = true; RenderNotebook(); e.Handled = true;
    }

    private void ShowGraphContextMenu(GraphWidget graph)
    {
        _selectedGraphId = graph.Id;
        var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint, PlacementTarget = Board };
        menu.Items.Add(MenuAction($"Graph: {graph.Name}", () => { }));
        menu.Items.Add(MenuAction("✎  Edit graph", () => OpenGraphEditor(graph)));
        menu.Items.Add(MenuAction(graph.IsLocked ? "○  Unlock" : "●  Lock", () =>
        { graph.IsLocked = !graph.IsLocked; RecordChange(); RenderNotebook(); }));
        menu.Items.Add(MenuAction("⇧  Export PNG", () => ExportGraph_Click(this, new RoutedEventArgs())));
        menu.Items.Add(MenuAction("SVG  Export vector", () => ExportGraphSvg_Click(this, new RoutedEventArgs())));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuAction("×  Delete", () => DeleteSelectedGraph()));
        menu.IsOpen = true;
    }
}
