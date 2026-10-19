using System.Globalization;
using System.IO;
using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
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
    private Guid? _selectedGraphExpressionId;
    private Guid? _selectedGraphAnalysisId;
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
            Expressions = [new GraphExpression { Name = "f_1", Expression = "x^2", Color = GraphPalette[0] }]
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
            EnsureGraphExpressionNames(graph);
            foreach (var expression in graph.Expressions)
                GraphExpressionRows.Children.Add(CreateExpressionRow(graph, expression));
            GraphSliderRows.Children.Clear();
            foreach (var slider in graph.Sliders)
                GraphSliderRows.Children.Add(CreateSliderRow(graph, slider));
            GraphAnalysisText.Text = graph.Analysis.Count == 0
                ? "Choose a tool. Each tool opens its own options."
                : $"{graph.Analysis.Count} analysis object(s) are stored with this graph.";
        }
        finally { _refreshingGraphEditor = false; }
    }

    private UIElement CreateExpressionRow(GraphWidget graph, GraphExpression expression)
    {
        var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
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
        var name = new TextBlock
        {
            Text = DisplayFunctionName(expression.Name), FontWeight = FontWeights.SemiBold, Foreground = UiBrush("TextPrimaryBrush"),
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 4, 0)
        };
        Grid.SetColumn(name, 1); grid.Children.Add(name);
        var expressionPanel = new StackPanel();
        bool generated = expression.TransformKind != GraphTransformKind.None;
        string resolved = expression.Expression;
        string? linkError = null;
        if (generated)
        {
            try { resolved = ResolveGraphExpressionText(graph, expression); }
            catch (FormatException ex) { linkError = ex.Message; }
        }
        var input = new TextBox
        {
            Text = resolved, Height = 34, VerticalContentAlignment = VerticalAlignment.Center,
            IsReadOnly = generated, Background = generated ? UiBrush("SurfaceMutedBrush") : UiBrush("SurfaceElevatedBrush"),
            ToolTip = generated ? "This formula follows its source function." : null
        };
        var preview = new TextBlock
        {
            Text = linkError ?? (generated ? TransformRelationship(graph, expression) : $"{DisplayFunctionName(expression.Name)}: y = {DisplayGraphExpression(expression.Expression)}"),
            FontSize = 11, Foreground = linkError is null ? UiBrush("TextSecondaryBrush") : UiBrush("DangerBrush"), Margin = new Thickness(3, 3, 2, 1),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        expressionPanel.Children.Add(input); expressionPanel.Children.Add(preview);
        Grid.SetColumn(expressionPanel, 2); grid.Children.Add(expressionPanel);
        input.KeyDown += (_, args) => { if (args.Key == Key.Enter) { Apply(); args.Handled = true; } };
        input.LostFocus += (_, _) => Apply();
        void Apply()
        {
            if (generated) return;
            string value = NormalizeGraphInput(input.Text);
            try
            {
                var compiled = ValidateGraphExpression(value);
                input.SetResourceReference(Control.BorderBrushProperty, "SurfaceBorderBrush");
                if (expression.Expression == value) return;
                expression.Expression = value;
                preview.Text = $"{DisplayFunctionName(expression.Name)}: y = {DisplayGraphExpression(value)}";
                EnsureAutomaticSliders(graph, compiled.SelectMany(item => item.Variables));
                RecordChange(); RefreshGraphEditor(); RenderNotebook();
            }
            catch (FormatException ex)
            {
                input.SetResourceReference(Control.BorderBrushProperty, "DangerBrush");
                GraphAnalysisText.Text = ex.Message;
            }
        }
        var color = new Button
        {
            Width = 28, Height = 28, Margin = new Thickness(5, 3, 2, 3),
            Background = BrushOf(expression.Color), BorderBrush = UiBrush("SurfaceBorderStrongBrush"),
            ToolTip = "Change colour"
        };
        color.Click += (_, _) => OpenGraphColorMenu(color, expression);
        Grid.SetColumn(color, 3); grid.Children.Add(color);
        var delete = new Button
        {
            Content = "×", Width = 30, Height = 30, Margin = new Thickness(3),
            Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Foreground = UiBrush("DangerBrush"), Cursor = Cursors.Hand
        };
        delete.Click += (_, _) =>
        {
            var dependents = graph.Expressions.Where(value => value.SourceExpressionId == expression.Id ||
                value.InnerExpressionId == expression.Id).Select(value => value.Name).ToList();
            if (dependents.Count > 0)
            {
                GraphAnalysisText.Text = $"{DisplayFunctionName(expression.Name)} is used by {string.Join(", ", dependents.Select(DisplayFunctionName))}. Delete those transformed functions first.";
                return;
            }
            graph.Expressions.Remove(expression);
            graph.Analysis.RemoveAll(value => value.FirstExpressionId == expression.Id || value.SecondExpressionId == expression.Id);
            RecordChange(); RefreshGraphEditor(); RenderNotebook();
        };
        Grid.SetColumn(delete, 4); grid.Children.Add(delete);
        return new Border
        {
            Background = UiBrush("SurfaceElevatedBrush"), BorderBrush = UiBrush("SurfaceBorderBrush"), BorderThickness = new Thickness(1),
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
        var delete = new Button { Content = "×", Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = UiBrush("DangerBrush") };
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

    private void GraphExpressionBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (GraphInputPreview is null || GraphExpressionBox is null) return;
        string normalized = NormalizeGraphInput(GraphExpressionBox.Text);
        GraphInputPreview.Text = normalized.Length == 0
            ? "Type an expression or LaTeX such as \\frac{x^2}{2}."
            : $"Preview  y = {DisplayGraphExpression(normalized)}";
    }

    private void AddGraphExpression()
    {
        var graph = SelectedGraph;
        if (graph is null) return;
        string expression = NormalizeGraphInput(GraphExpressionBox.Text);
        IReadOnlyList<RealExpression> compiled;
        try { compiled = ValidateGraphExpression(expression); }
        catch (FormatException ex) { GraphAnalysisText.Text = ex.Message; return; }
        graph.Expressions.Add(new GraphExpression
        {
            Name = NextGraphExpressionName(graph),
            Expression = expression,
            Color = GraphPalette[graph.Expressions.Count % GraphPalette.Length]
        });
        EnsureAutomaticSliders(graph, compiled.SelectMany(item => item.Variables));
        GraphExpressionBox.Text = "y = ";
        RecordChange(); RefreshGraphEditor(); RenderNotebook();
    }

    private static string NextGraphExpressionName(GraphWidget graph, int? legacyIndex = null)
    {
        int number = legacyIndex is int supplied ? supplied + 1 : 1;
        var used = graph.Expressions.Select(value => value.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        while (used.Contains($"f_{number}")) number++;
        return $"f_{number}";
    }

    private static void EnsureGraphExpressionNames(GraphWidget graph)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < graph.Expressions.Count; index++)
        {
            var expression = graph.Expressions[index];
            if (string.IsNullOrWhiteSpace(expression.Name) || !used.Add(expression.Name))
            {
                int number = index + 1;
                while (!used.Add($"f_{number}")) number++;
                expression.Name = $"f_{number}";
            }
        }
    }

    private static string DisplayGraphExpression(string raw)
    {
        raw = NormalizeGraphInput(raw);
        if (raw.StartsWith("y=", StringComparison.OrdinalIgnoreCase)) raw = raw[2..];
        return raw.Replace("*", "·", StringComparison.Ordinal).Replace("^2", "²", StringComparison.Ordinal)
            .Replace("^3", "³", StringComparison.Ordinal);
    }

    private static string TransformRelationship(GraphWidget graph, GraphExpression expression)
    {
        string source = graph.Expressions.FirstOrDefault(value => value.Id == expression.SourceExpressionId)?.Name ?? "?";
        if (expression.TransformKind == GraphTransformKind.Composition)
        {
            string inner = graph.Expressions.FirstOrDefault(value => value.Id == expression.InnerExpressionId)?.Name ?? "?";
            return $"Linked composition  {DisplayFunctionName(expression.Name)}(x) = {DisplayFunctionName(source)}({DisplayFunctionName(inner)}(x))";
        }
        return $"Linked transform of {DisplayFunctionName(source)}  ·  updates when {DisplayFunctionName(source)} changes";
    }

    private static string GraphExpressionLabel(GraphWidget graph, GraphExpression expression)
    {
        try { return $"{DisplayFunctionName(expression.Name)}: y = {DisplayGraphExpression(ResolveGraphExpressionText(graph, expression))}"; }
        catch (FormatException) { return $"{DisplayFunctionName(expression.Name)}: invalid linked function"; }
    }

    private static string DisplayFunctionName(string? name) => GeometryNameService.ToDisplayName(name);

    private static ComboBox FunctionChoiceCombo(GraphWidget graph, int selectedIndex,
        double height = 38, Thickness? margin = null, bool includeExpression = false)
    {
        var combo = new ComboBox
        {
            Height = height, Margin = margin ?? new Thickness(0),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        foreach (GraphExpression expression in graph.Expressions)
            combo.Items.Add(new ComboBoxItem
            {
                Content = includeExpression
                    ? GraphExpressionLabel(graph, expression)
                    : DisplayFunctionName(expression.Name),
                Tag = expression
            });
        combo.SelectedIndex = System.Math.Clamp(selectedIndex, 0, graph.Expressions.Count - 1);
        return combo;
    }

    private static GraphExpression? SelectedFunction(ComboBox combo) =>
        combo.SelectedItem is ComboBoxItem { Tag: GraphExpression expression }
            ? expression
            : combo.SelectedItem as GraphExpression;

    private static string ResolveGraphExpressionText(GraphWidget graph, GraphExpression expression)
        => ResolveGraphExpressionText(graph, expression, new HashSet<Guid>());

    private static string ResolveGraphExpressionText(GraphWidget graph, GraphExpression expression, HashSet<Guid> visiting)
    {
        if (!visiting.Add(expression.Id)) throw new FormatException("Function transformations contain a circular dependency.");
        try
        {
            if (expression.TransformKind == GraphTransformKind.None) return expression.Expression;
            var source = graph.Expressions.FirstOrDefault(value => value.Id == expression.SourceExpressionId)
                ?? throw new FormatException($"The source function for {expression.Name} no longer exists.");
            string sourceBody = ExplicitFunctionBody(ResolveGraphExpressionText(graph, source, visiting));
            if (expression.TransformKind == GraphTransformKind.Composition)
            {
                var inner = graph.Expressions.FirstOrDefault(value => value.Id == expression.InnerExpressionId)
                    ?? throw new FormatException($"The inner function for {expression.Name} no longer exists.");
                string innerBody = ExplicitFunctionBody(ResolveGraphExpressionText(graph, inner, visiting));
                return $"y={ReplaceVariable(sourceBody, innerBody)}";
            }
            string shift = expression.HorizontalShift.ToString("R", CultureInfo.InvariantCulture);
            string horizontalScale = expression.HorizontalScale.ToString("R", CultureInfo.InvariantCulture);
            string verticalScale = expression.VerticalScale.ToString("R", CultureInfo.InvariantCulture);
            string verticalShift = expression.VerticalShift.ToString("R", CultureInfo.InvariantCulture);
            string argument = $"((x-({shift}))/({horizontalScale}))";
            return $"y=({verticalScale})*({ReplaceVariable(sourceBody, argument)})+({verticalShift})";
        }
        finally { visiting.Remove(expression.Id); }
    }

    private static string ExplicitFunctionBody(string raw)
    {
        raw = NormalizeGraphInput(raw);
        string lower = raw.ToLowerInvariant();
        if (raw.StartsWith('(') || lower.StartsWith("x=") || lower.StartsWith("r=") || raw.Contains(',') || raw.IndexOfAny(['>', '<']) >= 0)
            throw new FormatException("Transforms currently support explicit functions y=f(x).");
        int equals = raw.IndexOf('=');
        if (equals >= 0)
        {
            if (!lower.StartsWith("y=") && !lower.StartsWith("f("))
                throw new FormatException("Transforms currently support explicit functions y=f(x).");
            raw = raw[(equals + 1)..];
        }
        return raw;
    }

    private static string ReplaceVariable(string expression, string replacement) =>
        Regex.Replace(expression, @"(?<![A-Za-z0-9_])x(?![A-Za-z0-9_])", $"({replacement})", RegexOptions.IgnoreCase);

    private static string NormalizeGraphInput(string raw)
    {
        raw = raw.Trim();
        int colon = raw.IndexOf(':');
        if (colon > 0 && Regex.IsMatch(raw[..colon].Trim(), @"^[a-zA-Z]+_?\{?\d+\}?$"))
            raw = raw[(colon + 1)..].Trim();
        raw = raw.Replace(@"\left", "", StringComparison.Ordinal)
            .Replace(@"\right", "", StringComparison.Ordinal)
            .Replace(@"\cdot", "*", StringComparison.Ordinal)
            .Replace(@"\times", "*", StringComparison.Ordinal)
            .Replace(@"\pi", "pi", StringComparison.Ordinal);
        for (int pass = 0; pass < 8; pass++)
        {
            string next = Regex.Replace(raw, @"\\frac\{([^{}]+)\}\{([^{}]+)\}", "(($1)/($2))");
            next = Regex.Replace(next, @"\\sqrt\{([^{}]+)\}", "sqrt($1)");
            if (next == raw) break;
            raw = next;
        }
        raw = Regex.Replace(raw,
            @"\\(?<name>arcsin|arccos|arctan|sin|cos|tan|ln|log|exp|abs|floor|ceil|round|sign)\b",
            match => match.Groups["name"].Value.ToLowerInvariant() switch
            {
                "arcsin" => "asin",
                "arccos" => "acos",
                "arctan" => "atan",
                string name => name
            }, RegexOptions.IgnoreCase);
        raw = Regex.Replace(raw, @"\^\{([^{}]+)\}", "^($1)");
        raw = raw.Replace("{", "(", StringComparison.Ordinal).Replace("}", ")", StringComparison.Ordinal)
            .Replace(" ", "", StringComparison.Ordinal);
        return NormalizeFunctionPowers(raw);
    }

    private static string NormalizeFunctionPowers(string raw)
    {
        string[] functionNames =
        [
            "floor", "round", "sign", "sqrt", "asin", "acos", "atan",
            "ceil", "sin", "cos", "tan", "abs", "log", "exp", "ln"
        ];
        var result = new StringBuilder(raw.Length + 16);
        int cursor = 0;
        while (cursor < raw.Length)
        {
            string? function = functionNames.FirstOrDefault(name =>
                cursor + name.Length < raw.Length &&
                raw.AsSpan(cursor).StartsWith(name, StringComparison.OrdinalIgnoreCase) &&
                (cursor == 0 || !IsIdentifierCharacter(raw[cursor - 1])) &&
                raw[cursor + name.Length] == '^');
            if (function is null)
            {
                result.Append(raw[cursor++]);
                continue;
            }

            int exponentStart = cursor + function.Length + 1;
            if (!TryReadPower(raw, exponentStart, out string exponent, out int afterExponent) ||
                afterExponent >= raw.Length || raw[afterExponent] != '(' ||
                !TryReadParenthesized(raw, afterExponent, out string argument, out int afterArgument))
            {
                result.Append(raw[cursor++]);
                continue;
            }

            result.Append('(').Append(function.ToLowerInvariant()).Append('(')
                .Append(NormalizeFunctionPowers(argument)).Append("))^(")
                .Append(NormalizeFunctionPowers(exponent)).Append(')');
            cursor = afterArgument;
        }
        return result.ToString();
    }

    private static bool TryReadPower(string text, int start, out string value, out int next)
    {
        value = string.Empty;
        next = start;
        if (start >= text.Length) return false;
        if (text[start] == '(')
            return TryReadParenthesized(text, start, out value, out next);

        int cursor = start;
        if (text[cursor] is '+' or '-') cursor++;
        int valueStart = cursor;
        while (cursor < text.Length &&
               (char.IsLetterOrDigit(text[cursor]) || text[cursor] is '_' or '.')) cursor++;
        if (cursor == valueStart) return false;
        value = text[start..cursor];
        next = cursor;
        return true;
    }

    private static bool TryReadParenthesized(string text, int start, out string value, out int next)
    {
        value = string.Empty;
        next = start;
        if (start >= text.Length || text[start] != '(') return false;
        int depth = 0;
        for (int cursor = start; cursor < text.Length; cursor++)
        {
            if (text[cursor] == '(') depth++;
            else if (text[cursor] == ')' && --depth == 0)
            {
                value = text[(start + 1)..cursor];
                next = cursor + 1;
                return true;
            }
        }
        return false;
    }

    private static bool IsIdentifierCharacter(char value) => char.IsLetterOrDigit(value) || value == '_';

    private void OpenGraphColorMenu(Button owner, GraphExpression expression)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = owner,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
            HasDropShadow = true
        };
        foreach (string value in GraphPalette)
        {
            var swatch = new Border
            {
                Width = 22, Height = 22, CornerRadius = new CornerRadius(6), Background = BrushOf(value),
                BorderBrush = value.Equals(expression.Color, StringComparison.OrdinalIgnoreCase)
                    ? BrushOf("#111827") : BrushOf("#CBD5E1"),
                BorderThickness = new Thickness(value.Equals(expression.Color, StringComparison.OrdinalIgnoreCase) ? 2 : 1)
            };
            var item = new MenuItem { Header = value, Icon = swatch, Tag = value };
            item.Click += (_, _) =>
            {
                expression.Color = value;
                owner.Background = BrushOf(value);
                RecordChange(); RefreshObjectList(); RenderNotebook();
            };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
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
        raw = NormalizeGraphInput(raw);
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
            string label = GraphExpressionLabel(graph, expression) +
                (expression.IsVisible ? "" : "  (hidden)");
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

    private static RealExpression CompileAnalysisExpression(GraphWidget graph, GraphExpression source)
    {
        string raw = ResolveGraphExpressionText(graph, source);
        return ExpressionEvaluator.CompileExpression(ExplicitFunctionBody(raw));
    }

    private sealed record GraphToolRequest(
        IReadOnlyList<GraphExpression> Expressions,
        IReadOnlyDictionary<string, double> Values);

    private sealed record VariationTableRequest(
        GraphExpression Expression, double Start, double End,
        string StartLabel, string EndLabel);

    private void GraphTransform_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        if (graph is null || graph.Expressions.Count == 0)
        {
            GraphAnalysisText.Text = "Add an explicit function before creating a transformation.";
            return;
        }

        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock
        {
            Text = "Transform a function", FontSize = 22, FontWeight = FontWeights.SemiBold,
            Foreground = UiBrush("TextPrimaryBrush")
        });
        root.Children.Add(new TextBlock
        {
            Text = "Create a linked function. It will update automatically when either source changes.",
            Foreground = UiBrush("TextSecondaryBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 14)
        });
        var formulaCard = new Border
        {
            Background = UiBrush("AccentSoftBrush"), BorderBrush = UiBrush("AccentBorderBrush"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 11, 14, 11), Margin = new Thickness(0, 0, 0, 14)
        };
        var formulaHelp = new TextBlock
        {
            Text = "g(x) = a · f((x − h) / b) + k\nMove by (h, k), then scale by b horizontally and a vertically. Negative scales reflect the graph.",
            Foreground = UiBrush("TextPrimaryBrush"), TextWrapping = TextWrapping.Wrap, LineHeight = 20
        };
        formulaCard.Child = formulaHelp; root.Children.Add(formulaCard);

        TextBlock Label(string text) => new()
        {
            Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold,
            Foreground = UiBrush("TextSecondaryBrush"), Margin = new Thickness(0, 6, 0, 4)
        };
        var nameBox = new TextBox { Text = NextGraphExpressionName(graph), Height = 36, VerticalContentAlignment = VerticalAlignment.Center };
        root.Children.Add(Label("New function name")); root.Children.Add(nameBox);
        var mode = new ComboBox { Height = 38, VerticalContentAlignment = VerticalAlignment.Center };
        mode.Items.Add(new ComboBoxItem { Content = "Move, scale or reflect", Tag = GraphTransformKind.Affine });
        mode.Items.Add(new ComboBoxItem { Content = "Compose two functions", Tag = GraphTransformKind.Composition });
        mode.SelectedIndex = 0; root.Children.Add(Label("Transformation type")); root.Children.Add(mode);

        var source = FunctionChoiceCombo(graph, 0);
        root.Children.Add(Label("Source f")); root.Children.Add(source);
        var innerLabel = Label("Inner function q");
        var inner = FunctionChoiceCombo(graph, graph.Expressions.Count > 1 ? 1 : 0);
        root.Children.Add(innerLabel); root.Children.Add(inner);

        var affine = new Grid { Margin = new Thickness(0, 7, 0, 0) };
        affine.ColumnDefinitions.Add(new ColumnDefinition()); affine.ColumnDefinitions.Add(new ColumnDefinition());
        affine.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        affine.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        (string Label, string Value, string Help)[] fields =
        [
            ("Horizontal shift h", "0", "+ right, − left"),
            ("Vertical shift k", "0", "+ up, − down"),
            ("Horizontal scale b", "1", "negative = reflect in y-axis"),
            ("Vertical scale a", "1", "negative = reflect in x-axis")
        ];
        var boxes = new List<TextBox>();
        for (int index = 0; index < fields.Length; index++)
        {
            var panel = new StackPanel { Margin = new Thickness(index % 2 == 0 ? 0 : 7, 0, index % 2 == 0 ? 7 : 0, 7) };
            panel.Children.Add(Label(fields[index].Label));
            var box = new TextBox { Text = fields[index].Value, Height = 36, VerticalContentAlignment = VerticalAlignment.Center };
            boxes.Add(box); panel.Children.Add(box);
            panel.Children.Add(new TextBlock { Text = fields[index].Help, FontSize = 10.5, Foreground = UiBrush("TextMutedBrush"), Margin = new Thickness(2, 3, 0, 0) });
            Grid.SetColumn(panel, index % 2); Grid.SetRow(panel, index / 2); affine.Children.Add(panel);
        }
        root.Children.Add(affine);
        var preview = new TextBlock
        {
            Background = UiBrush("SurfaceMutedBrush"), Foreground = UiBrush("TextPrimaryBrush"), Padding = new Thickness(12),
            Margin = new Thickness(0, 8, 0, 5), TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily("Cascadia Mono")
        };
        root.Children.Add(preview);
        var error = new TextBlock { Foreground = UiBrush("DangerBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) };
        root.Children.Add(error);
        var create = new Button { Content = "Create linked function", MinWidth = 150, Height = 38, IsDefault = true, Margin = new Thickness(8, 0, 0, 0) };
        var cancel = new Button { Content = "Cancel", Width = 92, Height = 38, IsCancel = true };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        actions.Children.Add(cancel); actions.Children.Add(create); root.Children.Add(actions);
        var dialog = new Window
        {
            Owner = this, Title = "Transform function", Width = 540, Height = 700,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            Background = UiBrush("AppBackgroundBrush"), Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
        };

        GraphTransformKind CurrentMode() => (mode.SelectedItem as ComboBoxItem)?.Tag is GraphTransformKind value ? value : GraphTransformKind.Affine;
        bool Number(TextBox box, out double value) =>
            (double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
             double.TryParse(box.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out value)) && double.IsFinite(value);
        void UpdatePreview()
        {
            bool composition = CurrentMode() == GraphTransformKind.Composition;
            affine.Visibility = composition ? Visibility.Collapsed : Visibility.Visible;
            inner.Visibility = innerLabel.Visibility = composition ? Visibility.Visible : Visibility.Collapsed;
            formulaHelp.Text = composition
                ? "g(x) = f(q(x))\nThe output of q becomes the input of f. Both functions stay linked."
                : "g(x) = a · f((x − h) / b) + k\nMove by (h, k), then scale by b horizontally and a vertically. Negative scales reflect the graph.";
            string newName = string.IsNullOrWhiteSpace(nameBox.Text) ? "g" : nameBox.Text.Trim();
            string sourceName = DisplayFunctionName(SelectedFunction(source)?.Name ?? "f");
            string displayNewName = DisplayFunctionName(newName);
            if (composition)
                preview.Text = $"Preview  {displayNewName}(x) = {sourceName}({DisplayFunctionName(SelectedFunction(inner)?.Name ?? "q")}(x))";
            else
                preview.Text = $"Preview  {displayNewName}(x) = {boxes[3].Text} · {sourceName}((x − {boxes[0].Text}) / {boxes[2].Text}) + {boxes[1].Text}";
        }
        mode.SelectionChanged += (_, _) => UpdatePreview();
        source.SelectionChanged += (_, _) => UpdatePreview(); inner.SelectionChanged += (_, _) => UpdatePreview();
        nameBox.TextChanged += (_, _) => UpdatePreview();
        foreach (var box in boxes) box.TextChanged += (_, _) => UpdatePreview();
        UpdatePreview();
        create.Click += (_, _) =>
        {
            error.Text = "";
            if (SelectedFunction(source) is not GraphExpression sourceExpression) { error.Text = "Choose a source function."; return; }
            string newName = nameBox.Text.Trim();
            if (newName.Length == 0 || !Regex.IsMatch(newName, @"^[A-Za-z][A-Za-z0-9_]*$") ||
                graph.Expressions.Any(value => value.Name.Equals(newName, StringComparison.OrdinalIgnoreCase)))
            { error.Text = "Use a unique function name beginning with a letter."; return; }
            var candidate = new GraphExpression
            {
                Name = newName, TransformKind = CurrentMode(), SourceExpressionId = sourceExpression.Id,
                Color = GraphPalette[graph.Expressions.Count % GraphPalette.Length]
            };
            if (candidate.TransformKind == GraphTransformKind.Composition)
            {
                if (SelectedFunction(inner) is not GraphExpression innerExpression) { error.Text = "Choose an inner function."; return; }
                candidate.InnerExpressionId = innerExpression.Id;
            }
            else
            {
                if (!Number(boxes[0], out double h) || !Number(boxes[1], out double k) ||
                    !Number(boxes[2], out double b) || !Number(boxes[3], out double a))
                { error.Text = "All shifts and scales must be valid finite numbers."; return; }
                if (System.Math.Abs(b) < 1e-12) { error.Text = "Horizontal scale b cannot be zero."; return; }
                candidate.HorizontalShift = h; candidate.VerticalShift = k;
                candidate.HorizontalScale = b; candidate.VerticalScale = a;
            }
            try
            {
                candidate.Expression = ResolveGraphExpressionText(graph, candidate);
                var compiled = ValidateGraphExpression(candidate.Expression);
                EnsureAutomaticSliders(graph, compiled.SelectMany(value => value.Variables));
            }
            catch (FormatException ex) { error.Text = ex.Message; return; }
            graph.Expressions.Add(candidate);
            RecordChange(); RefreshGraphEditor(); RenderNotebook();
            GraphAnalysisText.Text = $"Created {DisplayFunctionName(candidate.Name)} as a linked function.";
            dialog.DialogResult = true;
        };
        dialog.ShowDialog();
    }

    private GraphToolRequest? ShowGraphToolDialog(GraphWidget graph, string title,
        bool multiple, bool pair, params (string Key, string Label, double Initial)[] fields)
    {
        if (graph.Expressions.Count == 0)
        {
            GraphAnalysisText.Text = "Add at least one function first.";
            return null;
        }

        var selected = new List<GraphExpression>();
        var root = new StackPanel { Margin = new Thickness(22) };
        root.Children.Add(new TextBlock
        {
            Text = title, FontSize = 21, FontWeight = FontWeights.SemiBold,
            Foreground = UiBrush("TextPrimaryBrush"), Margin = new Thickness(0, 0, 0, 3)
        });
        root.Children.Add(new TextBlock
        {
            Text = pair ? "Choose two functions to compare." : multiple
                ? "Choose one or more functions." : "Choose the source function.",
            Foreground = UiBrush("TextSecondaryBrush"), Margin = new Thickness(0, 0, 0, 14)
        });

        ComboBox? first = null, second = null;
        var checks = new List<(CheckBox Check, GraphExpression Expression)>();
        if (pair)
        {
            first = FunctionChoiceCombo(graph, 0, margin: new Thickness(0, 3, 0, 9), includeExpression: true);
            second = FunctionChoiceCombo(graph, graph.Expressions.Count > 1 ? 1 : 0,
                margin: new Thickness(0, 3, 0, 9), includeExpression: true);
            root.Children.Add(FieldLabel("Function A")); root.Children.Add(first);
            root.Children.Add(FieldLabel("Function B")); root.Children.Add(second);
        }
        else if (multiple)
        {
            var choices = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            foreach (var expression in graph.Expressions)
            {
                var check = new CheckBox
                {
                    Content = GraphExpressionLabel(graph, expression),
                    IsChecked = expression.IsVisible, Margin = new Thickness(0, 4, 18, 4),
                    MinWidth = 180
                };
                checks.Add((check, expression)); choices.Children.Add(check);
            }
            root.Children.Add(choices);
        }
        else
        {
            first = FunctionChoiceCombo(graph, 0, margin: new Thickness(0, 3, 0, 9), includeExpression: true);
            root.Children.Add(FieldLabel("Function")); root.Children.Add(first);
        }

        var inputs = new Dictionary<string, TextBox>(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            root.Children.Add(FieldLabel(field.Label));
            var input = new TextBox
            {
                Text = field.Initial.ToString("0.######", CultureInfo.InvariantCulture),
                Height = 36, VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 3, 0, 8)
            };
            inputs[field.Key] = input; root.Children.Add(input);
        }
        var error = new TextBlock { Foreground = UiBrush("DangerBrush"), Margin = new Thickness(0, 4, 0, 4), TextWrapping = TextWrapping.Wrap };
        root.Children.Add(error);
        var ok = new Button { Content = "Apply", Width = 94, Height = 36, IsDefault = true, Margin = new Thickness(8, 0, 0, 0) };
        var cancel = new Button { Content = "Cancel", Width = 94, Height = 36, IsCancel = true };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        buttons.Children.Add(cancel); buttons.Children.Add(ok); root.Children.Add(buttons);
        var dialog = new Window
        {
            Owner = this, Title = title, Width = 470,
            Height = System.Math.Min(650, 255 + fields.Length * 58 + (multiple ? 80 : pair ? 100 : 55)),
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            Background = UiBrush("AppBackgroundBrush"), Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
        };
        IReadOnlyDictionary<string, double>? values = null;
        ok.Click += (_, _) =>
        {
            selected.Clear();
            if (pair)
            {
                if (first is not null && SelectedFunction(first) is GraphExpression a) selected.Add(a);
                if (second is not null && SelectedFunction(second) is GraphExpression b) selected.Add(b);
                if (selected.Count != 2 || selected[0].Id == selected[1].Id)
                { error.Text = "Choose two different functions."; return; }
            }
            else if (multiple) selected.AddRange(checks.Where(value => value.Check.IsChecked == true).Select(value => value.Expression));
            else if (first is not null && SelectedFunction(first) is GraphExpression source) selected.Add(source);
            if (selected.Count == 0) { error.Text = "Choose at least one function."; return; }
            var parsed = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var field in fields)
            {
                if ((!double.TryParse(inputs[field.Key].Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) &&
                     !double.TryParse(inputs[field.Key].Text, NumberStyles.Float, CultureInfo.CurrentCulture, out value)) ||
                    !double.IsFinite(value))
                { error.Text = $"{field.Label} must be a valid number."; return; }
                parsed[field.Key] = value;
            }
            if (parsed.TryGetValue("start", out double start) && parsed.TryGetValue("end", out double end) && end <= start)
            { error.Text = "End must be greater than start."; return; }
            if (parsed.TryGetValue("step", out double step) && step <= 0)
            { error.Text = "Step must be greater than zero."; return; }
            values = parsed; dialog.DialogResult = true;
        };
        return dialog.ShowDialog() == true && values is not null
            ? new GraphToolRequest(selected.ToList(), values) : null;

        TextBlock FieldLabel(string text) => new()
        {
            Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold,
            Foreground = UiBrush("TextSecondaryBrush"), Margin = new Thickness(0, 5, 0, 0)
        };
    }

    private void GraphRoots_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        var source = graph is null ? null : SelectedAnalysisExpression(graph, GraphAnalysisFirstCombo);
        if (graph is null || source is null) { GraphAnalysisText.Text = "Choose Function A first."; return; }
        try
        {
            var roots = GraphComputationService.Roots(CompileAnalysisExpression(graph, source),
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
        if (graph is null) return;
        var request = ShowGraphToolDialog(graph, "Find extrema", true, false,
            ("start", "Start x", graph.XMin), ("end", "End x", graph.XMax));
        if (request is null) return;
        try
        {
            var messages = new List<string>();
            foreach (var source in request.Expressions)
            {
                var extrema = GraphComputationService.Extrema(CompileAnalysisExpression(graph, source),
                    request.Values["start"], request.Values["end"], GraphParameters(graph));
                graph.Analysis.RemoveAll(value => value.Kind == GraphAnalysisKind.Extremum && value.FirstExpressionId == source.Id);
                graph.Analysis.AddRange(extrema.Select((point, index) => new GraphAnalysisObject
                {
                    Kind = GraphAnalysisKind.Extremum, FirstExpressionId = source.Id, X = point.X, Y = point.Y,
                    Label = $"E_{index + 1}({source.Name})", Color = source.Color
                }));
                messages.Add(extrema.Count == 0 ? $"{DisplayFunctionName(source.Name)}: none" :
                    $"{DisplayFunctionName(source.Name)}: " + string.Join(", ", extrema.Select(value => $"({value.X:0.###}, {value.Y:0.###})")));
            }
            GraphAnalysisText.Text = string.Join("   ", messages);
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
            var points = GraphComputationService.InflectionPoints(CompileAnalysisExpression(graph, source),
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
            var values = GraphComputationService.VerticalAsymptotes(CompileAnalysisExpression(graph, source),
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
        if (graph is null || _document is null) return;
        var request = ShowGraphToolDialog(graph, "Create value table", true, false,
            ("start", "Start x", graph.XMin), ("end", "End x", graph.XMax),
            ("step", "Step", System.Math.Max(.001, (graph.XMax - graph.XMin) / 10)));
        if (request is null) return;
        try { InsertGraphValueTable(graph, request); }
        catch (Exception ex) { GraphAnalysisText.Text = ex.Message; }
    }

    private void GraphVariationTable_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        if (graph is null || _document is null) return;
        var request = ShowVariationTableDialog(graph);
        if (request is null) return;
        try
        {
            var table = GraphComputationService.VariationTable(
                CompileAnalysisExpression(graph, request.Expression), request.Start, request.End,
                GraphParameters(graph));
            InsertGraphVariationTable(graph, request, table);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentOutOfRangeException or InvalidOperationException)
        {
            GraphAnalysisText.Text = ex.Message;
            ShowVariationTableFailure(ex.Message);
        }
    }

    private VariationTableRequest? ShowVariationTableDialog(GraphWidget graph,
        VariationTableData? existing = null)
    {
        if (graph.Expressions.Count == 0) return null;
        int selectedIndex = existing is null
            ? System.Math.Max(0, graph.Expressions.FindIndex(value => value.Id == _selectedGraphExpressionId))
            : System.Math.Max(0, graph.Expressions.FindIndex(value => value.Id == existing.ExpressionId));
        var function = FunctionChoiceCombo(graph, selectedIndex, height: 40,
            includeExpression: true);
        function.Padding = new Thickness(10, 0, 10, 0);

        var start = RangeInput(existing?.RangeStart ?? "−∞");
        var end = RangeInput(existing?.RangeEnd ?? "+∞");
        var error = new TextBlock
        {
            Foreground = UiBrush("DangerBrush"), FontSize = 12, TextWrapping = TextWrapping.Wrap,
            MinHeight = 18, Margin = new Thickness(0, 10, 0, 0)
        };

        var root = new Grid { Margin = new Thickness(24) };
        for (int index = 0; index < 5; index++)
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var heading = new StackPanel();
        heading.Children.Add(new TextBlock
        {
            Text = existing is null ? "Create variation table" : "Edit variation table",
            FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = UiBrush("TextPrimaryBrush")
        });
        heading.Children.Add(new TextBlock
        {
            Text = "Build a sign-and-variation table with domain breaks and one-sided limits.",
            FontSize = 12.5, Foreground = UiBrush("TextSecondaryBrush"), TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 17)
        });
        Grid.SetRow(heading, 0); root.Children.Add(heading);

        var functionCard = Card();
        var functionStack = new StackPanel();
        functionStack.Children.Add(FieldCaption("Function"));
        functionStack.Children.Add(function);
        functionCard.Child = functionStack;
        Grid.SetRow(functionCard, 1); root.Children.Add(functionCard);

        var rangeCard = Card();
        rangeCard.Margin = new Thickness(0, 12, 0, 0);
        var rangeStack = new StackPanel();
        var rangeHeader = new DockPanel();
        rangeHeader.Children.Add(FieldCaption("Study range"));
        var quick = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right
        };
        var allReal = SmallButton("All real numbers");
        var viewport = SmallButton("Visible graph");
        allReal.Click += (_, _) => { start.Text = "−∞"; end.Text = "+∞"; };
        viewport.Click += (_, _) =>
        {
            start.Text = graph.XMin.ToString("0.######", CultureInfo.InvariantCulture);
            end.Text = graph.XMax.ToString("0.######", CultureInfo.InvariantCulture);
        };
        quick.Children.Add(allReal); quick.Children.Add(viewport);
        DockPanel.SetDock(quick, Dock.Right); rangeHeader.Children.Add(quick);
        rangeStack.Children.Add(rangeHeader);
        var rangeGrid = new Grid { Margin = new Thickness(0, 7, 0, 0) };
        rangeGrid.ColumnDefinitions.Add(new ColumnDefinition());
        rangeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
        rangeGrid.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(start, 0); rangeGrid.Children.Add(start);
        var arrow = new TextBlock
        {
            Text = "→", FontSize = 18, Foreground = UiBrush("TextSecondaryBrush"),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(arrow, 1); rangeGrid.Children.Add(arrow);
        Grid.SetColumn(end, 2); rangeGrid.Children.Add(end);
        rangeStack.Children.Add(rangeGrid);
        rangeStack.Children.Add(new TextBlock
        {
            Text = "Use −∞ / +∞ for an unbounded side, or enter finite numbers to focus the analysis.",
            Foreground = UiBrush("TextMutedBrush"), FontSize = 11.5, Margin = new Thickness(0, 7, 0, 0)
        });
        rangeCard.Child = rangeStack;
        Grid.SetRow(rangeCard, 2); root.Children.Add(rangeCard);

        var detection = new Border
        {
            Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(13, 11, 13, 11),
            Background = UiBrush("AccentSoftBrush"), CornerRadius = new CornerRadius(10),
            Child = new TextBlock
            {
                Text = "Automatic analysis  •  stationary points  •  undefined domain  •  removable holes  •  one-sided limits",
                Foreground = UiBrush("TextPrimaryBrush"), FontSize = 11.5, TextWrapping = TextWrapping.Wrap
            }
        };
        Grid.SetRow(detection, 3); root.Children.Add(detection);

        var footer = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        footer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        footer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(error, 0); footer.Children.Add(error);
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 8, 0, 0)
        };
        var cancel = new Button { Content = "Cancel", Width = 96, Height = 38, IsCancel = true };
        var apply = new Button
        {
            Content = existing is null ? "Create table" : "Update table", Width = 118, Height = 38,
            IsDefault = true, Margin = new Thickness(8, 0, 0, 0),
            Background = UiBrush("AccentPrimaryBrush"), Foreground = UiBrush("OnAccentTextBrush"), BorderThickness = new Thickness(0)
        };
        buttons.Children.Add(cancel); buttons.Children.Add(apply);
        Grid.SetRow(buttons, 1); footer.Children.Add(buttons);
        Grid.SetRow(footer, 4); root.Children.Add(footer);

        var dialog = new Window
        {
            Owner = this, Title = existing is null ? "Create variation table" : "Edit variation table",
            Width = 590, Height = 515, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = UiBrush("AppBackgroundBrush"), Content = root
        };
        VariationTableRequest? result = null;
        apply.Click += (_, _) =>
        {
            if (SelectedFunction(function) is not GraphExpression selected)
            { error.Text = "Choose a function."; return; }
            if (!TryParseVariationRange(start.Text, isStart: true, out double startValue, out string startLabel))
            { error.Text = "Start must be a number or −∞."; start.Focus(); return; }
            if (!TryParseVariationRange(end.Text, isStart: false, out double endValue, out string endLabel))
            { error.Text = "End must be a number or +∞."; end.Focus(); return; }
            if (!(endValue > startValue))
            { error.Text = "End must be greater than start."; return; }
            result = new VariationTableRequest(selected, startValue, endValue, startLabel, endLabel);
            dialog.DialogResult = true;
        };
        start.Focus();
        return dialog.ShowDialog() == true ? result : null;

        TextBox RangeInput(string value) => new()
        {
            Text = value, Height = 40, FontSize = 15, Padding = new Thickness(11, 0, 11, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            BorderBrush = UiBrush("SurfaceBorderStrongBrush")
        };
        TextBlock FieldCaption(string text) => new()
        {
            Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold,
            Foreground = UiBrush("TextSecondaryBrush"), Margin = new Thickness(0, 0, 0, 5)
        };
        Border Card() => new()
        {
            Background = UiBrush("SurfaceElevatedBrush"), BorderBrush = UiBrush("SurfaceBorderBrush"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(11), Padding = new Thickness(14)
        };
        static Button SmallButton(string label) => new()
        {
            Content = label, Height = 27, Padding = new Thickness(9, 0, 9, 0),
            Margin = new Thickness(6, -3, 0, 0), FontSize = 11
        };
    }

    private static bool TryParseVariationRange(string text, bool isStart,
        out double value, out string label)
    {
        string normalized = text.Trim().Replace(" ", string.Empty).ToLowerInvariant();
        if (normalized is "−∞" or "-∞" or "-inf" or "-infinity")
        {
            value = double.NegativeInfinity; label = "−∞";
            return isStart;
        }
        if (normalized is "+∞" or "∞" or "+inf" or "inf" or "+infinity" or "infinity")
        {
            value = double.PositiveInfinity; label = "+∞";
            return !isStart;
        }
        bool parsed = (double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
                       double.TryParse(normalized, NumberStyles.Float, CultureInfo.CurrentCulture, out value)) &&
                      double.IsFinite(value);
        label = parsed ? value.ToString("0.######", CultureInfo.InvariantCulture) : string.Empty;
        return parsed;
    }

    private void InsertGraphVariationTable(GraphWidget graph, VariationTableRequest request,
        FunctionVariationTable table)
    {
        if (_document is null) return;
        if (table.Boundaries.Count < 2) throw new InvalidOperationException("No usable interval was found.");
        if (table.Boundaries.Count > 12)
            throw new InvalidOperationException("This range contains too many critical points. Choose a smaller interval for a readable table.");
        VariationTableData data = CreateVariationTableData(graph, request, table);
        int tableNumber = _document.TextWidgets.Count(value => value.Kind == TextWidgetKind.VariationTable) + 1;
        double width = System.Math.Min(PageWidth - 24,
            System.Math.Max(500, 120 + (table.Boundaries.Count - 1) * 125));
        double pageBottom = PageTop(CurrentPageIndex()) + PageHeightAt(CurrentPageIndex());
        double yPosition = graph.Y + graph.Height + 22;
        const double height = 218;
        if (yPosition + height > pageBottom - 20) yPosition = PageTop(CurrentPageIndex()) + 90;
        var widget = new TextWidget
        {
            Name = $"Variation table {tableNumber}", Kind = TextWidgetKind.VariationTable,
            Text = $"Variation table · {DisplayFunctionName(request.Expression.Name)} · {request.StartLabel} to {request.EndLabel}",
            FontFamily = "Segoe UI", FontSize = 13, VariationTable = data,
            X = System.Math.Clamp(graph.X, 10, PageWidth - width - 10), Y = yPosition,
            Width = width, Height = height, BackgroundColor = "#00FFFFFF", Color = "#0F172A"
        };
        _document.TextWidgets.Add(widget); _selectedTextWidgetId = widget.Id;
        _selectedGraphExpressionId = null; _selectedGraphAnalysisId = null;
        GraphAnalysisText.Text = $"Inserted {widget.Name} with {table.Intervals.Count} interval(s).";
        RecordChange(); RenderNotebook();
    }

    private static VariationTableData CreateVariationTableData(GraphWidget graph,
        VariationTableRequest request, FunctionVariationTable table)
    {
        static string Number(double value)
        {
            if (double.IsNegativeInfinity(value)) return "−∞";
            if (double.IsPositiveInfinity(value)) return "+∞";
            if (System.Math.Abs(value) < 5e-10) value = 0;
            return value.ToString("0.######", CultureInfo.InvariantCulture);
        }
        static string Limit(VariationLimit value) => value.Kind switch
        {
            VariationLimitKind.Finite => Number(value.Value),
            VariationLimitKind.PositiveInfinity => "+∞",
            VariationLimitKind.NegativeInfinity => "−∞",
            _ => "?"
        };
        static VariationDirection Direction(VariationTrend trend) => trend switch
        {
            VariationTrend.Increasing => VariationDirection.Increasing,
            VariationTrend.Decreasing => VariationDirection.Decreasing,
            VariationTrend.Constant => VariationDirection.Constant,
            VariationTrend.Undefined => VariationDirection.Undefined,
            _ => VariationDirection.Uncertain
        };

        return new VariationTableData
        {
            GraphId = graph.Id,
            ExpressionId = request.Expression.Id,
            FunctionName = request.Expression.Name,
            Expression = ExplicitFunctionBody(ResolveGraphExpressionText(graph, request.Expression)),
            RangeStart = request.StartLabel,
            RangeEnd = request.EndLabel,
            Boundaries = table.Boundaries.Select(boundary => new VariationTableBoundaryData
            {
                X = Number(boundary.X),
                Value = boundary.IsDefined ? Number(boundary.Y) : string.Empty,
                LeftLimit = Limit(boundary.LeftLimit),
                RightLimit = Limit(boundary.RightLimit),
                IsDefined = boundary.IsDefined,
                IsStationary = boundary.IsStationary,
                IsDiscontinuity = boundary.IsDiscontinuity,
                IsNonDifferentiable = boundary.IsNonDifferentiable
            }).ToList(),
            Intervals = table.Intervals.Select(interval => new VariationTableIntervalData
            {
                Direction = Direction(interval.Trend)
            }).ToList()
        };
    }

    private bool ShowVariationTableEditor(TextWidget widget)
    {
        if (_document is null || widget.VariationTable is not { } existing) return false;
        var graph = _document.Graphs.FirstOrDefault(value => value.Id == existing.GraphId);
        if (graph is null || graph.Expressions.All(value => value.Id != existing.ExpressionId))
        {
            MessageBox.Show(this, "The source graph or function no longer exists.",
                "Edit variation table", MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }
        var request = ShowVariationTableDialog(graph, existing);
        if (request is null) return false;
        try
        {
            FunctionVariationTable table = GraphComputationService.VariationTable(
                CompileAnalysisExpression(graph, request.Expression), request.Start, request.End,
                GraphParameters(graph));
            if (table.Boundaries.Count > 12)
                throw new InvalidOperationException("This range contains too many critical points. Choose a smaller interval for a readable table.");
            widget.VariationTable = CreateVariationTableData(graph, request, table);
            widget.Text = $"Variation table · {DisplayFunctionName(request.Expression.Name)} · {request.StartLabel} to {request.EndLabel}";
            widget.Width = System.Math.Min(PageWidth - 24,
                System.Math.Max(500, 120 + (table.Boundaries.Count - 1) * 125));
            widget.Height = 218;
            return true;
        }
        catch (Exception exception) when (exception is FormatException or ArgumentOutOfRangeException or InvalidOperationException)
        {
            ShowVariationTableFailure(exception.Message, editing: true);
            return false;
        }
    }

    private void ShowVariationTableFailure(string message, bool editing = false)
    {
        var icon = new Border
        {
            Width = 42, Height = 42, CornerRadius = new CornerRadius(21),
            Background = UiBrush("SurfaceMutedBrush"), VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock
            {
                Text = "!", FontSize = 24, FontWeight = FontWeights.Bold,
                Foreground = UiBrush("WarningBrush"), HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        var copy = new StackPanel { Margin = new Thickness(14, 0, 0, 0) };
        copy.Children.Add(new TextBlock
        {
            Text = editing ? "Could not update the variation table" : "Could not create the variation table",
            FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = UiBrush("TextPrimaryBrush")
        });
        copy.Children.Add(new TextBlock
        {
            Text = message, FontSize = 13, Foreground = UiBrush("TextSecondaryBrush"),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 7, 0, 0), MaxWidth = 390
        });
        copy.Children.Add(new TextBlock
        {
            Text = "No object was added to the note. Adjust the function or choose a smaller study range, then try again.",
            FontSize = 12, Foreground = UiBrush("TextMutedBrush"), TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 9, 0, 0), MaxWidth = 390
        });
        var content = new Grid { Margin = new Thickness(22) };
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new ColumnDefinition());
        content.RowDefinitions.Add(new RowDefinition());
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetColumn(icon, 0); Grid.SetRow(icon, 0); content.Children.Add(icon);
        Grid.SetColumn(copy, 1); Grid.SetRow(copy, 0); content.Children.Add(copy);
        var close = new Button
        {
            Content = "OK", Width = 96, Height = 38, IsDefault = true, IsCancel = true,
            Margin = new Thickness(0, 20, 0, 0), HorizontalAlignment = HorizontalAlignment.Right,
            Background = UiBrush("AccentPrimaryBrush"), Foreground = UiBrush("OnAccentTextBrush"), BorderThickness = new Thickness(0)
        };
        Grid.SetColumn(close, 0); Grid.SetColumnSpan(close, 2); Grid.SetRow(close, 1); content.Children.Add(close);
        var dialog = new Window
        {
            Owner = this, Title = editing ? "Edit variation table" : "Create variation table",
            Width = 520, SizeToContent = SizeToContent.Height, MinHeight = 220,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
            Background = UiBrush("AppBackgroundBrush"), Content = content
        };
        close.Click += (_, _) => dialog.DialogResult = true;
        dialog.ShowDialog();
    }

    private void InsertGraphValueTable(GraphWidget graph, GraphToolRequest request)
    {
        if (_document is null) return;
        double start = request.Values["start"], end = request.Values["end"], step = request.Values["step"];
        int rowCount = (int)System.Math.Floor((end - start) / step + 0.0000001) + 1;
        if (rowCount is < 1 or > 250)
            throw new InvalidOperationException("Choose a range and step that produce between 1 and 250 rows.");
        var compiled = request.Expressions.Select(source => (Source: source,
            Expression: CompileAnalysisExpression(graph, source))).ToList();
        var parameters = GraphParameters(graph);
        const int columnWidth = 14;
        static string Cell(string value) => value.Length > columnWidth - 1
            ? value[..(columnWidth - 2)] + "…" : value.PadLeft(columnWidth);
        var text = new StringBuilder();
        text.Append(Cell("x"));
        foreach (var item in compiled) text.Append(" │ ").Append(Cell(DisplayFunctionName(item.Source.Name)));
        text.AppendLine();
        text.Append(new string('─', columnWidth));
        foreach (var _ in compiled) text.Append("─┼─").Append(new string('─', columnWidth));
        text.AppendLine();
        for (int row = 0; row < rowCount; row++)
        {
            double x = System.Math.Min(end, start + row * step);
            text.Append(Cell(x.ToString("0.######", CultureInfo.InvariantCulture)));
            foreach (var item in compiled)
            {
                double y = item.Expression.Evaluate(x, parameters);
                text.Append(" │ ").Append(Cell(double.IsFinite(y)
                    ? y.ToString("0.######", CultureInfo.InvariantCulture) : "undefined"));
            }
            if (row + 1 < rowCount) text.AppendLine();
        }
        int tableNumber = _document.TextWidgets.Count(value => value.Kind == TextWidgetKind.ValueTable) + 1;
        double width = System.Math.Min(760, 55 + (compiled.Count + 1) * 125);
        double pageBottom = PageTop(CurrentPageIndex()) + PageHeightAt(CurrentPageIndex());
        double yPosition = graph.Y + graph.Height + 22;
        double height = System.Math.Min(560, 56 + rowCount * 19);
        if (yPosition + height > pageBottom - 20) yPosition = PageTop(CurrentPageIndex()) + 90;
        var table = new TextWidget
        {
            Name = $"Value table {tableNumber}", Kind = TextWidgetKind.ValueTable,
            Text = text.ToString(), FontFamily = "Cascadia Mono", FontSize = 13,
            X = System.Math.Clamp(graph.X, 10, PageWidth - width - 10), Y = yPosition,
            Width = width, Height = height, BackgroundColor = "#FFF8FAFC", Color = "#0F172A"
        };
        _document.TextWidgets.Add(table);
        _selectedTextWidgetId = table.Id;
        _selectedGraphExpressionId = null; _selectedGraphAnalysisId = null;
        GraphAnalysisText.Text = $"Inserted {table.Name}: {rowCount} rows × {compiled.Count} function(s).";
        RecordChange(); RenderNotebook();
    }

    private void GraphIntersections_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        if (graph is null) return;
        var request = ShowGraphToolDialog(graph, "Find intersections", false, true,
            ("start", "Start x", graph.XMin), ("end", "End x", graph.XMax));
        if (request is null) return;
        var first = request.Expressions[0];
        var second = request.Expressions[1];
        try
        {
            var points = GraphComputationService.Intersections(
                CompileAnalysisExpression(graph, first), CompileAnalysisExpression(graph, second),
                request.Values["start"], request.Values["end"], GraphParameters(graph));
            graph.Analysis.RemoveAll(value => value.Kind == GraphAnalysisKind.Intersection &&
                ((value.FirstExpressionId == first.Id && value.SecondExpressionId == second.Id) ||
                 (value.FirstExpressionId == second.Id && value.SecondExpressionId == first.Id)));
            graph.Analysis.AddRange(points.Select((point, index) => new GraphAnalysisObject
            {
                Kind = GraphAnalysisKind.Intersection, FirstExpressionId = first.Id,
                SecondExpressionId = second.Id, X = point.X, Y = point.Y,
                Label = $"I_{index + 1}({DisplayFunctionName(first.Name)},{DisplayFunctionName(second.Name)})", Color = "#DC2626"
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
        if (graph is null) return;
        var request = ShowGraphToolDialog(graph, "Derivative at a point", false, false,
            ("x", "Evaluate at x", 0));
        if (request is null) return;
        var source = request.Expressions[0];
        double x = request.Values["x"];
        try
        {
            var expression = CompileAnalysisExpression(graph, source);
            double y = expression.Evaluate(x, GraphParameters(graph));
            double slope = GraphComputationService.Derivative(expression, x, GraphParameters(graph));
            graph.Analysis.RemoveAll(value => value.Kind == GraphAnalysisKind.Derivative && value.FirstExpressionId == source.Id);
            graph.Analysis.Add(new GraphAnalysisObject
            {
                Kind = GraphAnalysisKind.Derivative, FirstExpressionId = source.Id,
                X = x, Y = y, EndX = slope, Label = $"{DisplayFunctionName(source.Name)}′({x:0.###})={slope:0.###}", Color = source.Color
            });
            GraphAnalysisText.Text = $"{DisplayFunctionName(source.Name)}′({x:0.###}) = {slope:0.###}";
            RecordChange(); RenderNotebook();
        }
        catch (FormatException ex) { GraphAnalysisText.Text = ex.Message; }
    }

    private void GraphIntegral_Click(object sender, RoutedEventArgs e)
    {
        var graph = SelectedGraph;
        if (graph is null) return;
        var request = ShowGraphToolDialog(graph, "Definite integral", false, false,
            ("start", "Lower bound", 0), ("end", "Upper bound", 1));
        if (request is null) return;
        var source = request.Expressions[0];
        double start = request.Values["start"], end = request.Values["end"];
        try
        {
            double value = GraphComputationService.Integral(CompileAnalysisExpression(graph, source),
                start, end, GraphParameters(graph));
            graph.Analysis.RemoveAll(item => item.Kind == GraphAnalysisKind.Integral && item.FirstExpressionId == source.Id);
            graph.Analysis.Add(new GraphAnalysisObject
            {
                Kind = GraphAnalysisKind.Integral, FirstExpressionId = source.Id,
                X = start, EndX = end, Y = value, Label = $"∫ {DisplayFunctionName(source.Name)}={value:0.###}", Color = source.Color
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
            try
            {
                var expression = CompileAnalysisExpression(graph, source);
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
        _selectedGraphExpressionId = null;
        _selectedGraphAnalysisId = null;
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
                foreach (var segment in SampleGraphExpression(ResolveGraphExpressionText(graph, expression), graph, parameters, (int)graph.Width))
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
        foreach (var graph in _document.Graphs.Where(value => value.IsVisible && IsMaterialized(value.Y, value.Height)))
            AddCanvasChild(CreateGraphVisual(graph, graph.Id == _selectedGraphId), graph.X, graph.Y);
    }

    private FrameworkElement CreateGraphVisual(GraphWidget graph, bool selected)
    {
        EnsureSquareGraphViewport(graph, graph.Width - 2, graph.Height - 40);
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

    private static void EnsureSquareGraphViewport(GraphWidget graph, double width, double height)
    {
        width = System.Math.Max(1, width); height = System.Math.Max(1, height);
        double xSpan = graph.XMax - graph.XMin, ySpan = graph.YMax - graph.YMin;
        if (!(xSpan > 0) || !(ySpan > 0)) return;
        double unitsPerPixel = System.Math.Max(xSpan / width, ySpan / height);
        double xCenter = (graph.XMin + graph.XMax) / 2;
        double yCenter = (graph.YMin + graph.YMax) / 2;
        double targetX = unitsPerPixel * width, targetY = unitsPerPixel * height;
        graph.XMin = xCenter - targetX / 2; graph.XMax = xCenter + targetX / 2;
        graph.YMin = yCenter - targetY / 2; graph.YMax = yCenter + targetY / 2;
    }

    private void RenderGraphPlane(GraphWidget graph, Canvas plot)
    {
        double width = plot.Width, height = plot.Height;
        double MapX(double x) => (x - graph.XMin) / (graph.XMax - graph.XMin) * width;
        double MapY(double y) => height - (y - graph.YMin) / (graph.YMax - graph.YMin) * height;
        void AddLine(double x1, double y1, double x2, double y2, string color, double thickness)
            => plot.Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = BrushOf(color), StrokeThickness = thickness });
        static double NiceStep(double target)
        {
            double power = System.Math.Pow(10, System.Math.Floor(System.Math.Log10(target)));
            double value = target / power;
            return (value < 2 ? 1 : value < 5 ? 2 : 5) * power;
        }
        static string Tick(double value, double step)
        {
            if (System.Math.Abs(value) < step * 0.0001) return "0";
            int decimals = System.Math.Clamp((int)System.Math.Ceiling(-System.Math.Log10(step)), 0, 8);
            return value.ToString(decimals == 0 ? "0" : $"0.{new string('#', decimals)}", CultureInfo.InvariantCulture);
        }
        double unitsPerPixel = (graph.XMax - graph.XMin) / width;
        double majorStep = NiceStep(unitsPerPixel * 74);
        double minorStep = majorStep / 5;
        if (graph.ShowGrid)
        {
            for (double x = System.Math.Ceiling(graph.XMin / minorStep) * minorStep; x <= graph.XMax + minorStep * .1; x += minorStep)
            {
                bool major = System.Math.Abs(x / majorStep - System.Math.Round(x / majorStep)) < .0001;
                AddLine(MapX(x), 0, MapX(x), height, major ? "#C8CED8" : "#E8EBF0", major ? 1.05 : .55);
            }
            for (double y = System.Math.Ceiling(graph.YMin / minorStep) * minorStep; y <= graph.YMax + minorStep * .1; y += minorStep)
            {
                bool major = System.Math.Abs(y / majorStep - System.Math.Round(y / majorStep)) < .0001;
                AddLine(0, MapY(y), width, MapY(y), major ? "#C8CED8" : "#E8EBF0", major ? 1.05 : .55);
            }
        }
        if (graph.ShowAxes)
        {
            if (graph.YMin <= 0 && graph.YMax >= 0) AddLine(0, MapY(0), width, MapY(0), "#64748B", 1.25);
            if (graph.XMin <= 0 && graph.XMax >= 0) AddLine(MapX(0), 0, MapX(0), height, "#64748B", 1.25);
            double xAxisY = graph.YMin <= 0 && graph.YMax >= 0 ? MapY(0) : (graph.YMin > 0 ? height - 18 : 2);
            double yAxisX = graph.XMin <= 0 && graph.XMax >= 0 ? MapX(0) : (graph.XMin > 0 ? 2 : width - 34);
            for (double x = System.Math.Ceiling(graph.XMin / majorStep) * majorStep; x <= graph.XMax + majorStep * .1; x += majorStep)
            {
                var label = new TextBlock { Text = Tick(x, majorStep), FontSize = 10.5, Foreground = BrushOf("#4B5563"), Background = BrushOf("#FFFFFF", .72) };
                label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(label, System.Math.Clamp(MapX(x) - label.DesiredSize.Width / 2, 1, width - label.DesiredSize.Width - 1));
                Canvas.SetTop(label, System.Math.Clamp(xAxisY + 3, 1, height - 17));
                plot.Children.Add(label);
            }
            for (double y = System.Math.Ceiling(graph.YMin / majorStep) * majorStep; y <= graph.YMax + majorStep * .1; y += majorStep)
            {
                if (System.Math.Abs(y) < majorStep * .0001) continue;
                var label = new TextBlock { Text = Tick(y, majorStep), FontSize = 10.5, Foreground = BrushOf("#4B5563"), Background = BrushOf("#FFFFFF", .72) };
                label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(label, System.Math.Clamp(yAxisX - label.DesiredSize.Width - 4, 1, width - label.DesiredSize.Width - 1));
                Canvas.SetTop(label, System.Math.Clamp(MapY(y) - label.DesiredSize.Height / 2, 1, height - label.DesiredSize.Height - 1));
                plot.Children.Add(label);
            }
        }
        var parameters = GraphParameters(graph);
        foreach (var function in graph.Expressions.Where(value => value.IsVisible))
        {
            try
            {
                string raw = ResolveGraphExpressionText(graph, function).Trim();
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
                        Stroke = BrushOf(function.Color),
                        StrokeThickness = function.Thickness + (_selectedGraphExpressionId == function.Id ? 1.8 : 0),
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
            double dotSize = _selectedGraphAnalysisId == analysis.Id ? 13 : 9;
            var dot = new Ellipse { Width = dotSize, Height = dotSize, Fill = BrushOf(analysis.Color), Stroke = Brushes.White, StrokeThickness = 1.5 };
            Canvas.SetLeft(dot, px - dotSize / 2); Canvas.SetTop(dot, py - dotSize / 2); plot.Children.Add(dot);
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
        bool overSelectedPlot = graph.Id == _selectedGraphId && position.Y >= graph.Y + 38;
        _graphHoverCursor = handle == GraphResizeHandle.None
            ? (overSelectedPlot ? Cursors.SizeAll : Cursors.Hand)
            : CursorFor(handle);
        if (overSelectedPlot)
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
        _selectedGraphExpressionId = null;
        _selectedGraphAnalysisId = null;
        _graphPointerStart = location;
        _graphStartX = graph.X; _graphStartY = graph.Y;
        _graphStartWidth = graph.Width; _graphStartHeight = graph.Height;
        _graphStartXMin = graph.XMin; _graphStartXMax = graph.XMax;
        _graphStartYMin = graph.YMin; _graphStartYMax = graph.YMax;
        if (clickCount >= 2) OpenGraphEditor(graph);
        _graphResizeHandle = graph.IsLocked ? GraphResizeHandle.None : HitGraphResizeHandle(graph, location);
        if (_graphResizeHandle != GraphResizeHandle.None) _graphResizing = true;
        else if (!graph.IsLocked && location.Y <= graph.Y + 40) _graphDragging = true;
        else if (location.Y >= graph.Y + 38) _graphPanning = true;
        if (_graphDragging || _graphResizing || _graphPanning) Board.CaptureMouse();
        RenderNotebook();
        _viewModel.StatusText = clickCount >= 2
            ? "Graph edit mode • drag to pan • wheel or touchpad to zoom"
            : "Graph selected • drag plot to pan • wheel or touchpad to zoom • double-click to edit";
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
        if (TryZoomSelectedGraph(position, e.Delta)) e.Handled = true;
    }

    private bool TryZoomSelectedGraph(Point position, int wheelDelta)
    {
        if (wheelDelta == 0 || SelectedGraph is not { } graph) return false;
        if (HitGraph(position)?.Id != graph.Id || position.Y < graph.Y + 38) return false;

        double factor = System.Math.Clamp(System.Math.Pow(1.0015, -wheelDelta), 0.6, 1.65);
        double tx = System.Math.Clamp((position.X - graph.X) / graph.Width, 0, 1);
        double ty = System.Math.Clamp((position.Y - graph.Y - 38) / System.Math.Max(1, graph.Height - 38), 0, 1);
        double x = graph.XMin + tx * (graph.XMax - graph.XMin);
        double y = graph.YMax - ty * (graph.YMax - graph.YMin);
        graph.XMin = x + (graph.XMin - x) * factor; graph.XMax = x + (graph.XMax - x) * factor;
        graph.YMin = y + (graph.YMin - y) * factor; graph.YMax = y + (graph.YMax - y) * factor;
        _dirty = true;
        RefreshGraphEditor();
        RenderNotebook();
        return true;
    }

    private void ShowGraphContextMenu(GraphWidget graph)
    {
        _selectedGraphId = graph.Id;
        var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint, PlacementTarget = Board };
        menu.Items.Add(MenuHeader($"Graph — {graph.Name}"));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuAction($"Edit graph “{graph.Name}”…", () => OpenGraphEditor(graph)));
        menu.Items.Add(MenuToggle("Show Object", graph.IsVisible, () =>
        { graph.IsVisible = !graph.IsVisible; RecordChange(); RenderNotebook(); }));
        menu.Items.Add(MenuToggle("Lock Object", graph.IsLocked, () =>
        { graph.IsLocked = !graph.IsLocked; RecordChange(); RenderNotebook(); }));
        menu.Items.Add(MenuAction($"Export “{graph.Name}” as PNG…", () => ExportGraph_Click(this, new RoutedEventArgs())));
        menu.Items.Add(MenuAction($"Export “{graph.Name}” as SVG…", () => ExportGraphSvg_Click(this, new RoutedEventArgs())));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuAction($"Delete graph “{graph.Name}”", () => DeleteSelectedGraph()));
        menu.IsOpen = true;
    }
}
