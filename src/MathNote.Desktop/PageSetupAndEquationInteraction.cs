using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Media;
using MathNote.Domain;
using WpfMath.Parsers;

namespace MathNote.Desktop;

public partial class MainWindow
{
    private sealed record PageLayoutSnapshot(PageContent Content, double Top, double Height);

    private void PageSetup_Click(object sender, RoutedEventArgs e) => ShowPageSetup();

    private void PageOrientation_Click(object sender, RoutedEventArgs e)
    {
        bool? landscape = (sender as MenuItem)?.Tag?.ToString() switch
        {
            "Portrait" => false,
            "Landscape" => true,
            _ => null
        };
        ShowPageSetup(landscape);
    }

    private void ShowPageSetup(bool? requestedLandscape = null)
    {
        if (_document is null) return;
        int currentPage = CurrentPageIndex();
        NotebookPage current = PageAt(currentPage);
        bool currentLandscape = current.WidthPoints > current.HeightPoints;

        var size = new ComboBox { Height = 38, SelectedIndex = current.SizeKind switch
        {
            PaperSizeKind.A5 => 1,
            PaperSizeKind.Custom or PaperSizeKind.SourcePdf => 2,
            _ => 0
        }};
        size.Items.Add("A4 · 210 × 297 mm");
        size.Items.Add("A5 · 148 × 210 mm");
        size.Items.Add(current.SizeKind == PaperSizeKind.SourcePdf
            ? "Custom · current PDF proportions" : "Custom size");

        var orientation = new ComboBox { Height = 38, SelectedIndex = (requestedLandscape ?? currentLandscape) ? 1 : 0 };
        orientation.Items.Add("Portrait (vertical)");
        orientation.Items.Add("Landscape (horizontal)");
        var width = new TextBox { Height = 38, Text = PointsToMillimetres(current.WidthPoints).ToString("0.##", CultureInfo.CurrentCulture) };
        var height = new TextBox { Height = 38, Text = PointsToMillimetres(current.HeightPoints).ToString("0.##", CultureInfo.CurrentCulture) };
        var customGrid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        customGrid.ColumnDefinitions.Add(new ColumnDefinition());
        customGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        customGrid.ColumnDefinitions.Add(new ColumnDefinition());
        var widthHost = LabelledField("Width (mm)", width);
        var heightHost = LabelledField("Height (mm)", height);
        Grid.SetColumn(widthHost, 0); Grid.SetColumn(heightHost, 2);
        customGrid.Children.Add(widthHost); customGrid.Children.Add(heightHost);

        var paperStyle = new ComboBox { Height = 38 };
        foreach (PaperStyle style in Enum.GetValues<PaperStyle>()) paperStyle.Items.Add(style.ToString());
        paperStyle.SelectedItem = current.PaperStyle.ToString();
        var scope = new ComboBox { Height = 38, SelectedIndex = 0 };
        scope.Items.Add($"Current page · {currentPage + 1}");
        scope.Items.Add("Current page and following pages");
        scope.Items.Add("All pages");
        var helper = new TextBlock
        {
            Foreground = UiBrush("TextSecondaryBrush"), FontSize = 12, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0),
            Text = current.HasPdfBackground
                ? "The imported PDF remains the page background and will scale to the new page proportions."
                : "Existing content is kept on its page. If a page becomes shorter, content scales down proportionally to avoid clipping."
        };
        var error = new TextBlock
        {
            Foreground = UiBrush("DangerBrush"), Margin = new Thickness(0, 8, 0, 0),
            TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed
        };
        void RefreshCustomFields()
        {
            customGrid.Visibility = size.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
            if (size.SelectedIndex == 0)
            {
                (width.Text, height.Text) = orientation.SelectedIndex == 1
                    ? ("297", "210") : ("210", "297");
            }
            else if (size.SelectedIndex == 1)
            {
                (width.Text, height.Text) = orientation.SelectedIndex == 1
                    ? ("210", "148") : ("148", "210");
            }
        }
        size.SelectionChanged += (_, _) => RefreshCustomFields();
        orientation.SelectionChanged += (_, _) =>
        {
            if (!TryParsePositive(width.Text, out double w) || !TryParsePositive(height.Text, out double h)) return;
            bool landscape = orientation.SelectedIndex == 1;
            if ((landscape && h > w) || (!landscape && w > h))
                (width.Text, height.Text) = (height.Text, width.Text);
        };

        var cancel = new Button { Content = "Cancel", Width = 92, Height = 38, IsCancel = true };
        var apply = new Button
        {
            Content = "Apply layout", Width = 118, Height = 38, IsDefault = true,
            Margin = new Thickness(8, 0, 0, 0), Background = UiBrush("AccentPrimaryBrush"), Foreground = UiBrush("OnAccentTextBrush")
        };
        var dialog = new Window
        {
            Owner = this, Title = "Page size and layout", Width = 520, Height = 650,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize, Background = UiBrush("AppBackgroundBrush")
        };
        (PaperSizeKind Kind, double WidthPoints, double HeightPoints, PaperStyle Style, int Scope)? result = null;
        apply.Click += (_, _) =>
        {
            try
            {
                if (!TryParsePositive(width.Text, out double widthMm) || !TryParsePositive(height.Text, out double heightMm))
                    throw new FormatException("Enter valid positive numbers for width and height.");
                if (widthMm is < 25.4 or > 1016 || heightMm is < 25.4 or > 1016)
                    throw new FormatException("Page dimensions must be between 25.4 mm and 1016 mm.");
                double aspect = heightMm / widthMm;
                if (aspect is < 0.35 or > 3.45)
                    throw new FormatException("Use a width-to-height proportion between 1:2.85 and 2.85:1 so the page remains usable.");
                PaperSizeKind kind = size.SelectedIndex switch { 0 => PaperSizeKind.A4, 1 => PaperSizeKind.A5, _ => PaperSizeKind.Custom };
                if (!Enum.TryParse(paperStyle.SelectedItem?.ToString(), out PaperStyle selectedStyle))
                    selectedStyle = PaperStyle.Ruled;
                result = (kind, MillimetresToPoints(widthMm), MillimetresToPoints(heightMm), selectedStyle, scope.SelectedIndex);
                dialog.DialogResult = true;
            }
            catch (FormatException exception)
            {
                error.Text = exception.Message; error.Visibility = Visibility.Visible;
            }
        };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel); buttons.Children.Add(apply);
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock { Text = "Page size and layout", FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = UiBrush("TextPrimaryBrush") });
        root.Children.Add(new TextBlock
        {
            Text = "Choose a familiar paper size or enter an exact size for worksheets, handouts and imported material.",
            Foreground = UiBrush("TextSecondaryBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 18)
        });
        root.Children.Add(LabelledField("Paper size", size));
        root.Children.Add(customGrid);
        root.Children.Add(LabelledField("Orientation", orientation, 14));
        root.Children.Add(LabelledField("Paper background", paperStyle, 14));
        root.Children.Add(LabelledField("Apply to", scope, 14));
        root.Children.Add(helper); root.Children.Add(error);
        root.Children.Add(new Border { Child = buttons, Margin = new Thickness(0, 22, 0, 0) });
        dialog.Content = root;
        RefreshCustomFields();
        if (size.SelectedIndex == 2 && requestedLandscape.HasValue && requestedLandscape.Value != currentLandscape)
            (width.Text, height.Text) = (height.Text, width.Text);
        if (dialog.ShowDialog() != true || result is null) return;

        int first = result.Value.Scope == 2 ? 0 : currentPage;
        int last = result.Value.Scope == 0 ? currentPage : _document.PageCount - 1;
        if (Enumerable.Range(first, last - first + 1).Any(page => HasCrossPageContent(page, page)))
        {
            MessageBox.Show(this,
                "One or more objects cross a page boundary. Move or resize those objects onto a single page before changing page dimensions.",
                "Page size and layout", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var snapshots = Enumerable.Range(0, _document.PageCount)
            .Select(page => new PageLayoutSnapshot(CapturePageContent(candidate => candidate == page), PageTop(page), PageHeightAt(page)))
            .ToList();
        for (int page = first; page <= last; page++)
        {
            NotebookPage metadata = PageAt(page);
            metadata.SizeKind = result.Value.Kind;
            metadata.WidthPoints = result.Value.WidthPoints;
            metadata.HeightPoints = result.Value.HeightPoints;
            metadata.PaperStyle = result.Value.Style;
        }
        _document.PaperStyle = result.Value.Style;
        _document.PaperStyleVersion = 3;
        for (int page = 0; page < _document.PageCount; page++)
        {
            double newTop = PageTop(page);
            double newHeight = PageHeightAt(page);
            double scaleFactor = page >= first && page <= last
                ? System.Math.Min(1, newHeight / snapshots[page].Height) : 1;
            ReflowPageContent(snapshots[page].Content, snapshots[page].Top, newTop, scaleFactor);
        }
        ClearGeometrySelection();
        RenderNotebook(); RecordChange(); ScrollToPage(currentPage);
        _viewModel.StatusText = $"Page layout applied to {last - first + 1} page(s)";
    }

    private static FrameworkElement LabelledField(string label, FrameworkElement field, double topMargin = 0)
    {
        var panel = new StackPanel { Margin = new Thickness(0, topMargin, 0, 0) };
        panel.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 7) });
        panel.Children.Add(field);
        return panel;
    }

    private static bool TryParsePositive(string text, out double value)
    {
        bool parsed = double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) ||
                      double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        return parsed && double.IsFinite(value) && value > 0;
    }

    private static double PointsToMillimetres(double points) => points * 25.4 / 72;
    private static double MillimetresToPoints(double millimetres) => millimetres * 72 / 25.4;

    private void ReflowPageContent(PageContent content, double oldTop, double newTop, double scaleFactor)
    {
        if (_document is null) return;
        double xOffset = (PageWidth - PageWidth * scaleFactor) / 2;
        var matrix = new Matrix(scaleFactor, 0, 0, scaleFactor, xOffset, newTop - oldTop * scaleFactor);
        static void TransformTrace(IEnumerable<GeometryTracePoint> trace, Matrix transform)
        {
            foreach (GeometryTracePoint point in trace)
            {
                Point mapped = transform.Transform(new Point(point.X, point.Y));
                point.X = mapped.X; point.Y = mapped.Y;
            }
        }
        foreach (Guid id in content.FreePointIds)
        {
            GeometryPoint? point = _document.Points.FirstOrDefault(value => value.Id == id);
            if (point is null) continue;
            Point mapped = matrix.Transform(new Point(point.X, point.Y));
            point.X = mapped.X; point.Y = mapped.Y; TransformTrace(point.Trace, matrix);
        }
        foreach (Guid id in content.LegacyItemIds)
        {
            GeometryItem? item = _document.Geometry.FirstOrDefault(value => value.Id == id);
            if (item is null) continue;
            Point a = matrix.Transform(new Point(item.X1, item.Y1));
            Point b = matrix.Transform(new Point(item.X2, item.Y2));
            item.X1 = a.X; item.Y1 = a.Y; item.X2 = b.X; item.Y2 = b.Y;
            TransformTrace(item.Trace, matrix);
        }
        foreach (Guid id in content.GraphIds)
            if (_document.Graphs.FirstOrDefault(value => value.Id == id) is { } graph)
                (graph.X, graph.Y, graph.Width, graph.Height) = TransformWidget(
                    graph.X, graph.Y, graph.Width, graph.Height, matrix, scaleFactor);
        foreach (Guid id in content.ThreeDIds)
            if (_document.ThreeDWorkspaces.FirstOrDefault(value => value.Id == id) is { } threeD)
                (threeD.X, threeD.Y, threeD.Width, threeD.Height) = TransformWidget(
                    threeD.X, threeD.Y, threeD.Width, threeD.Height, matrix, scaleFactor);
        foreach (Guid id in content.StatisticsIds)
            if (_document.StatisticsWorkspaces.FirstOrDefault(value => value.Id == id) is { } statistics)
                (statistics.X, statistics.Y, statistics.Width, statistics.Height) = TransformWidget(
                    statistics.X, statistics.Y, statistics.Width, statistics.Height, matrix, scaleFactor);
        foreach (Guid id in content.TextIds)
            if (_document.TextWidgets.FirstOrDefault(value => value.Id == id) is { } text)
                (text.X, text.Y, text.Width, text.Height) = TransformWidget(
                    text.X, text.Y, text.Width, text.Height, matrix, scaleFactor);
        foreach (Guid id in content.ImageIds)
            if (_document.ImageWidgets.FirstOrDefault(value => value.Id == id) is { } image)
                (image.X, image.Y, image.Width, image.Height) = TransformWidget(
                    image.X, image.Y, image.Width, image.Height, matrix, scaleFactor);
        Board.Strokes.StrokesChanged -= OnStrokesChanged;
        try
        {
            var beforeInk = content.Strokes.Select(stroke => stroke.Clone()).ToList();
            foreach (Stroke stroke in content.Strokes) stroke.Transform(matrix, true);
            QueueInkReplacement(beforeInk, content.Strokes);
        }
        finally { Board.Strokes.StrokesChanged += OnStrokesChanged; }
    }

    private static (double X, double Y, double Width, double Height) TransformWidget(
        double x, double y, double width, double height, Matrix transform, double scaleFactor)
    {
        Point mapped = transform.Transform(new Point(x, y));
        return (mapped.X, mapped.Y, width * scaleFactor, height * scaleFactor);
    }

    private void InsertEquation_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        int page = CurrentPageIndex();
        var equation = new TextWidget
        {
            Kind = TextWidgetKind.Equation, Name = "Equation", Text = @"y=x^2",
            X = 120, Y = PageTop(page) + 120, Width = 360, Height = 100, FontSize = 24,
            Color = PageAt(page).PaperStyle == PaperStyle.Dark ? "#F8FAFC" : "#111827"
        };
        if (!ShowEquationEditor(equation, true)) return;
        _document.TextWidgets.Add(equation);
        SetTool(ToolMode.Move); _selectedTextWidgetId = equation.Id;
        RecordChange(); RenderNotebook();
        _viewModel.StatusText = "Equation inserted · double-click it to edit LaTeX";
    }

    private bool ShowEquationEditor(TextWidget widget, bool creating)
    {
        var input = new TextBox
        {
            Text = widget.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            MinHeight = 94, MaxHeight = 130, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Cascadia Mono"), FontSize = 15, Padding = new Thickness(10)
        };
        string selectedColor = widget.Color;
        double selectedSize = widget.FontSize;
        var preview = new AlignedFormulaControl
        {
            Formula = "x", Scale = selectedSize, Foreground = BrushOf(selectedColor),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var previewHost = new Border
        {
            Height = 130, Background = Brushes.White, BorderBrush = BrushOf("#D8DEE8"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(16),
            Child = preview
        };
        var feedback = new TextBlock { FontSize = 12, Margin = new Thickness(0, 7, 0, 0), TextWrapping = TextWrapping.Wrap };
        var size = new ComboBox { Width = 92, Height = 34, Margin = new Thickness(0, 0, 14, 0) };
        foreach (double value in new[] { 16d, 18, 20, 24, 28, 32, 40, 48, 64 }) size.Items.Add(value);
        size.SelectedItem = new[] { 16d, 18, 20, 24, 28, 32, 40, 48, 64 }
            .OrderBy(value => System.Math.Abs(value - widget.FontSize)).First();
        var palette = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (string color in new[] { "#111827", "#475569", "#DC2626", "#EA580C", "#0F766E", "#2563EB", "#4F46E5", "#7C3AED" })
        {
            var swatch = new Button
            {
                Width = 28, Height = 28, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(0),
                Background = BrushOf(color), BorderBrush = BrushOf(string.Equals(color, selectedColor, StringComparison.OrdinalIgnoreCase) ? "#4F46E5" : "#CBD5E1"),
                BorderThickness = new Thickness(string.Equals(color, selectedColor, StringComparison.OrdinalIgnoreCase) ? 3 : 1),
                ToolTip = color, Tag = color
            };
            swatch.Click += (_, _) =>
            {
                selectedColor = color;
                foreach (Button item in palette.Children.OfType<Button>())
                    item.BorderThickness = new Thickness(ReferenceEquals(item, swatch) ? 3 : 1);
                preview.Foreground = BrushOf(selectedColor);
            };
            palette.Children.Add(swatch);
        }
        size.SelectionChanged += (_, _) =>
        {
            selectedSize = size.SelectedItem is double value ? value : 24;
            preview.Scale = selectedSize;
        };
        var insert = new Button
        {
            Content = creating ? "Insert equation" : "Apply", Width = 124, Height = 38,
            IsDefault = true, Margin = new Thickness(8, 0, 0, 0), Background = UiBrush("AccentPrimaryBrush"), Foreground = UiBrush("OnAccentTextBrush")
        };
        void Validate()
        {
            try
            {
                string renderLatex = EquationLatexCompatibility.ForRenderer(input.Text);
                WpfTeXFormulaParser.Instance.Parse(renderLatex);
                preview.Formula = renderLatex;
                feedback.Text = "Preview is valid"; feedback.Foreground = UiBrush("SuccessBrush");
                insert.IsEnabled = !string.IsNullOrWhiteSpace(input.Text);
            }
            catch (Exception exception)
            {
                feedback.Text = $"Check the LaTeX syntax: {exception.Message}";
                feedback.Foreground = UiBrush("DangerBrush"); insert.IsEnabled = false;
            }
        }
        input.TextChanged += (_, _) => Validate();
        var templates = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        foreach ((string Label, string Latex) template in new[]
        {
            ("Fraction", @"\frac{a}{b}"), ("Square root", @"\sqrt{x}"),
            ("Power", @"x^{n}"), ("Integral", @"\int_{a}^{b} f(x)\,dx"),
            ("Sum", @"\sum_{i=1}^{n} a_i"),
            ("Matrix", "\\begin{pmatrix}\na & b \\\\\nc & d\n\\end{pmatrix}")
        })
        {
            var button = new Button { Content = template.Label, Height = 32, Margin = new Thickness(0, 0, 7, 7), Padding = new Thickness(10, 0, 10, 0) };
            button.Click += (_, _) => { input.SelectedText = template.Latex; input.Focus(); };
            templates.Children.Add(button);
        }
        var cancel = new Button { Content = "Cancel", Width = 92, Height = 38, IsCancel = true };
        var dialog = new Window
        {
            Owner = this, Title = creating ? "Insert math equation" : "Edit math equation",
            Width = 650, Height = 620, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.CanResizeWithGrip, MinWidth = 560, MinHeight = 540,
            Background = UiBrush("AppBackgroundBrush")
        };
        insert.Click += (_, _) => { Validate(); if (insert.IsEnabled) dialog.DialogResult = true; };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel); buttons.Children.Add(insert);
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock { Text = creating ? "Insert a math equation" : "Edit equation", FontSize = 22, FontWeight = FontWeights.SemiBold });
        root.Children.Add(new TextBlock
        {
            Text = "Type LaTeX below. The preview updates as you type, so syntax problems are visible before the equation reaches the page.",
            Foreground = UiBrush("TextSecondaryBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 16)
        });
        root.Children.Add(new TextBlock { Text = "LaTeX", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 7) });
        root.Children.Add(input); root.Children.Add(templates);
        var appearance = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 12) };
        appearance.Children.Add(new TextBlock { Text = "Size", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        appearance.Children.Add(size);
        appearance.Children.Add(new TextBlock { Text = "Colour", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        appearance.Children.Add(palette);
        root.Children.Add(appearance);
        root.Children.Add(new TextBlock { Text = "Live preview", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 7, 0, 7) });
        root.Children.Add(previewHost); root.Children.Add(feedback);
        root.Children.Add(new Border { Child = buttons, Margin = new Thickness(0, 18, 0, 0) });
        dialog.Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Validate(); input.Focus(); input.SelectAll();
        if (dialog.ShowDialog() != true) return false;
        widget.Text = input.Text.Trim(); widget.Name = "Equation";
        widget.FontSize = selectedSize; widget.Color = selectedColor;
        return true;
    }
}
