using System.Reflection;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using WpfMath.Parsers;
using WpfMath.Rendering;
using XamlMath;
using XamlMath.Boxes;
using XamlMath.Rendering;

namespace MathNote.Desktop;

/// <summary>
/// Renders XAML-Math formulae while correcting the per-cell vertical centering
/// used by XAML-Math 2.1.0 matrices. That centering makes glyphs with different
/// heights appear to sit on different baselines in the same matrix row.
/// </summary>
internal sealed class AlignedFormulaControl : FrameworkElement
{
    private static readonly MethodInfo CreateBoxMethod =
        typeof(TexFormula).GetMethod("CreateBox", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new MissingMethodException(typeof(TexFormula).FullName, "CreateBox");

    private static readonly ConstructorInfo RendererConstructor =
        typeof(WpfTeXFormulaParser).Assembly
            .GetType("WpfMath.Rendering.WpfElementRenderer", throwOnError: true)!
            .GetConstructor(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                binder: null,
                types: new[] { typeof(DrawingContext), typeof(double) },
                modifiers: null)
        ?? throw new MissingMethodException("WpfMath.Rendering.WpfElementRenderer", ".ctor");

    private TexFormula? _parsedFormula;
    private Box? _formulaBox;

    public static readonly DependencyProperty FormulaProperty = DependencyProperty.Register(
        nameof(Formula),
        typeof(string),
        typeof(AlignedFormulaControl),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnFormulaChanged));

    public static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(
        nameof(Scale),
        typeof(double),
        typeof(AlignedFormulaControl),
        new FrameworkPropertyMetadata(20d, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnRenderSettingChanged, CoerceScale));

    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(
        typeof(AlignedFormulaControl),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender, OnRenderSettingChanged));

    public string Formula
    {
        get => (string)GetValue(FormulaProperty);
        set => SetValue(FormulaProperty, value);
    }

    public double Scale
    {
        get => (double)GetValue(ScaleProperty);
        set => SetValue(ScaleProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    protected override System.Windows.Size MeasureOverride(System.Windows.Size availableSize)
    {
        EnsureBox();
        return _formulaBox is null
            ? new System.Windows.Size()
            : new System.Windows.Size(_formulaBox.TotalWidth * Scale, _formulaBox.TotalHeight * Scale);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        EnsureBox();
        if (_formulaBox is null) return;

        var renderer = (IElementRenderer)RendererConstructor.Invoke(new object[] { drawingContext, Scale });
        renderer.RenderElement(_formulaBox, 0, _formulaBox.Height);
        renderer.FinishRendering();
    }

    private void EnsureBox()
    {
        if (_formulaBox is not null || _parsedFormula is null) return;

        try
        {
            var environment = WpfTeXEnvironment.Create(
                scale: Scale,
                systemTextFontName: "Arial",
                foreground: Foreground);
            _formulaBox = (Box?)CreateBoxMethod.Invoke(_parsedFormula, new object[] { environment });
            if (_formulaBox is not null) MatrixBoxAlignment.Correct(_formulaBox);
        }
        catch
        {
            _formulaBox = null;
        }
    }

    private static void OnFormulaChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args)
    {
        var control = (AlignedFormulaControl)dependencyObject;
        try
        {
            control._parsedFormula = WpfTeXFormulaParser.Instance.Parse((string)args.NewValue);
        }
        catch
        {
            control._parsedFormula = null;
        }
        control.InvalidateBox();
    }

    private static void OnRenderSettingChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args) =>
        ((AlignedFormulaControl)dependencyObject).InvalidateBox();

    private static object CoerceScale(DependencyObject dependencyObject, object value) =>
        System.Math.Max(1d, (double)value);

    private void InvalidateBox()
    {
        _formulaBox = null;
        InvalidateMeasure();
        InvalidateVisual();
    }
}

public static class MatrixBoxAlignment
{
    public static void Correct(Box root)
    {
        foreach (Box child in root.Children) Correct(child);
        TryCorrectMatrix(root);
    }

    private static void TryCorrectMatrix(Box matrix)
    {
        if (!IsBox(matrix, "VerticalBox") || matrix.Children.Count == 0) return;
        if (matrix.Children.Any(row => !TryGetCells(row, out _))) return;

        double axis = (matrix.Height - matrix.Depth) / 2;
        double matrixHeight = 0;

        foreach (Box row in matrix.Children)
        {
            TryGetCells(row, out List<Box> containers);
            var cells = containers.Select(container => container.Children[1]).ToArray();
            double maxHeight = cells.Max(cell => cell.Height);
            double maxDepth = cells.Max(cell => cell.Depth);
            double oldRowHeight = cells.Max(cell => cell.TotalHeight);
            double verticalPadding = System.Math.Max(0, containers[0].TotalHeight - oldRowHeight);

            for (int index = 0; index < containers.Count; index++)
            {
                Box container = containers[index];
                Box cell = cells[index];
                Box topGap = container.Children[0];
                Box bottomGap = container.Children[2];

                topGap.Height = verticalPadding / 2 + maxHeight - cell.Height;
                topGap.Depth = 0;
                bottomGap.Height = verticalPadding / 2 + maxDepth - cell.Depth;
                bottomGap.Depth = 0;
                container.Height = topGap.TotalHeight + cell.TotalHeight + bottomGap.TotalHeight;
                container.Depth = 0;
            }

            row.Height = maxHeight + maxDepth + verticalPadding;
            row.Depth = 0;
            matrixHeight += row.TotalHeight;
        }

        matrix.Height = matrixHeight / 2 + axis;
        matrix.Depth = matrixHeight / 2 - axis;
    }

    private static bool TryGetCells(Box row, out List<Box> containers)
    {
        containers = new List<Box>();
        if (!IsBox(row, "HorizontalBox") || row.Children.Count == 0 || row.Children.Count % 3 != 0)
            return false;

        for (int index = 0; index < row.Children.Count; index += 3)
        {
            Box leftGap = row.Children[index];
            Box container = row.Children[index + 1];
            Box rightGap = row.Children[index + 2];
            if (!IsBox(leftGap, "StrutBox") || !IsBox(rightGap, "StrutBox") ||
                !IsBox(container, "VerticalBox") || container.Children.Count != 3 ||
                !IsBox(container.Children[0], "StrutBox") || !IsBox(container.Children[2], "StrutBox"))
            {
                containers.Clear();
                return false;
            }
            containers.Add(container);
        }

        return containers.Count > 0;
    }

    private static bool IsBox(Box box, string typeName) => box.GetType().Name == typeName;
}
