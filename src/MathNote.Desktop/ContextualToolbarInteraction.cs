using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Media;
using MathNote.Domain;
using MathNote.Ink;

namespace MathNote.Desktop;

public partial class MainWindow
{
    private ContextualFloatingBar? _contextualFloatingBar;

    private void UpdateContextualFloatingBar()
    {
        if (InkSelectionOverlay is null) return;
        if (_contextualFloatingBar is not null)
        {
            InkSelectionOverlay.Children.Remove(_contextualFloatingBar);
            _contextualFloatingBar = null;
        }
        if (!_uiPreferences.ContextualToolbarEnabled || _document is null) return;

        if (!TryGetContextualSelection(out ContextualObjectKind kind, out string label, out Rect bounds,
                out bool locked, out bool hasHighlights, out bool aspectLocked)) return;

        Rect viewport = VisibleNotebookRect();
        if (!viewport.IntersectsWith(bounds)) return;
        var bar = new ContextualFloatingBar(kind, label, locked, hasHighlights, aspectLocked);
        bar.ActionInvoked += ContextualFloatingBar_ActionInvoked;
        double zoom = System.Math.Max(0.01, _scale.ScaleX);
        bar.LayoutTransform = new ScaleTransform(1 / zoom, 1 / zoom);
        bar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        double width = bar.DesiredSize.Width;
        double height = bar.DesiredSize.Height;
        double x = bounds.Left + (bounds.Width - width) / 2;
        // Ink has a rotation grip above its bounds. Reserve enough air for the
        // stem and handle so the command bar never covers that direct-manipulation control.
        double verticalClearance = kind == ContextualObjectKind.Ink ? 58 : 16;
        double y = bounds.Top - height - verticalClearance;
        if (y < viewport.Top + 8) y = bounds.Bottom + 18;
        x = System.Math.Clamp(x, viewport.Left + 8,
            System.Math.Max(viewport.Left + 8, viewport.Right - width - 8));
        y = System.Math.Clamp(y, viewport.Top + 8,
            System.Math.Max(viewport.Top + 8, viewport.Bottom - height - 8));

        Canvas.SetLeft(bar, x);
        Canvas.SetTop(bar, y);
        Panel.SetZIndex(bar, 5000);
        InkSelectionOverlay.Children.Add(bar);
        _contextualFloatingBar = bar;
    }

    private Rect VisibleNotebookRect()
    {
        double scale = System.Math.Max(0.01, _scale.ScaleX);
        Thickness margin = BoardHost.Margin;
        double left = System.Math.Max(0, (BoardScroller.HorizontalOffset - margin.Left) / scale);
        double top = System.Math.Max(0, (BoardScroller.VerticalOffset - margin.Top) / scale);
        double width = BoardScroller.ViewportWidth / scale;
        double height = BoardScroller.ViewportHeight / scale;
        var visible = new Rect(left, top, System.Math.Max(1, width), System.Math.Max(1, height));

        // The viewport may include the grey area beside a centred or horizontally scrolled page.
        // The floating bar lives in the notebook overlay, so allowing that extra area here can
        // position part of the bar beyond the overlay/window and clip its trailing actions.
        double boardWidth = Board.ActualWidth > 1 ? Board.ActualWidth : Board.Width;
        double boardHeight = Board.ActualHeight > 1 ? Board.ActualHeight : Board.Height;
        var notebook = new Rect(0, 0, System.Math.Max(1, boardWidth), System.Math.Max(1, boardHeight));
        visible.Intersect(notebook);
        return visible.IsEmpty ? notebook : visible;
    }

    private bool TryGetContextualSelection(out ContextualObjectKind kind, out string label, out Rect bounds,
        out bool locked, out bool hasHighlights, out bool aspectLocked)
    {
        kind = ContextualObjectKind.Geometry;
        label = "Selection";
        bounds = Rect.Empty;
        locked = hasHighlights = false;
        aspectLocked = true;

        StrokeCollection strokes = Board.GetSelectedStrokes();
        if (strokes.Count > 0)
        {
            kind = ContextualObjectKind.Ink;
            label = strokes.Count == 1 ? "Ink" : $"{strokes.Count} strokes";
            bounds = Board.GetSelectionBounds();
            hasHighlights = strokes.Any(stroke => stroke.DrawingAttributes.IsHighlighter);
            return !bounds.IsEmpty;
        }
        if (_selectedImageWidgetId is Guid imageId &&
            _document!.ImageWidgets.FirstOrDefault(value => value.Id == imageId) is { } image)
        {
            kind = ContextualObjectKind.Image; label = image.Name; locked = image.IsLocked;
            aspectLocked = image.LockAspectRatio;
            bounds = new Rect(image.X, image.Y, image.Width, image.Height);
            return true;
        }
        if (_selectedTextWidgetId is Guid textId &&
            _document!.TextWidgets.FirstOrDefault(value => value.Id == textId) is { } text)
        {
            kind = text.Kind == TextWidgetKind.Equation ? ContextualObjectKind.Equation : ContextualObjectKind.Text;
            label = text.Name; locked = text.IsLocked;
            bounds = new Rect(text.X, text.Y, text.Width, text.Height);
            return true;
        }
        if (SelectedGraph is { } graph)
        {
            kind = ContextualObjectKind.Graph; label = graph.Name; locked = graph.IsLocked;
            bounds = new Rect(graph.X, graph.Y, graph.Width, graph.Height);
            return true;
        }
        if (SelectedThreeD is { } threeD)
        {
            kind = ContextualObjectKind.ThreeD; label = threeD.Name; locked = threeD.IsLocked;
            bounds = new Rect(threeD.X, threeD.Y, threeD.Width, threeD.Height);
            return true;
        }
        if (SelectedStatistics is { } statistics)
        {
            kind = ContextualObjectKind.Statistics; label = statistics.Name; locked = statistics.IsLocked;
            bounds = new Rect(statistics.X, statistics.Y, statistics.Width, statistics.Height);
            return true;
        }

        var pointIds = SelectedPointIds().ToHashSet();
        var itemIds = SelectedItemIds().ToHashSet();
        if (pointIds.Count == 0 && itemIds.Count == 0) return false;
        var items = _document!.Geometry.Where(value => itemIds.Contains(value.Id)).ToList();
        foreach (Guid id in items.SelectMany(value => value.PointIds ?? []).Where(id => id != Guid.Empty))
            pointIds.Add(id);
        var positions = new List<Point>();
        foreach (Guid id in pointIds)
        {
            try
            {
                var value = GeometryEngine.Resolve(_document, id);
                positions.Add(new Point(value.X, value.Y));
            }
            catch { /* An invalid dependency is surfaced by document validation. */ }
        }
        foreach (var item in items.Where(item => item.PointIds is null || item.PointIds.Count == 0))
        {
            positions.Add(new Point(item.X1, item.Y1));
            positions.Add(new Point(item.X2, item.Y2));
        }
        if (positions.Count == 0) return false;
        double left = positions.Min(value => value.X), right = positions.Max(value => value.X);
        double top = positions.Min(value => value.Y), bottom = positions.Max(value => value.Y);
        bounds = new Rect(left - 16, top - 16, System.Math.Max(32, right - left + 32),
            System.Math.Max(32, bottom - top + 32));
        locked = _document.Points.Where(value => pointIds.Contains(value.Id)).Any(value => value.IsLocked) ||
                 items.Any(value => value.IsLocked);
        label = pointIds.Count + itemIds.Count == 1
            ? _document.Points.FirstOrDefault(value => pointIds.Contains(value.Id))?.Label ??
              items.FirstOrDefault()?.Name ?? "Geometry"
            : $"{pointIds.Count + itemIds.Count} objects";
        return true;
    }

    private void ContextualFloatingBar_ActionInvoked(object? sender, ContextualActionEventArgs e)
    {
        if (_document is null) return;
        switch (e.Action)
        {
            case "delete":
                DeleteSelectedFigure();
                return;
            case "duplicate":
                DuplicateContextualSelection();
                return;
            case "edit":
                if (_selectedTextWidgetId is Guid textId &&
                    _document.TextWidgets.FirstOrDefault(value => value.Id == textId) is { } text)
                    EditTextWidget(text);
                else if (SelectedGraph is { } graph) OpenGraphEditor(graph);
                else if (SelectedThreeD is not null)
                {
                    MathLabPanel.Visibility = Visibility.Visible; MathLabTabs.SelectedIndex = 1;
                    RefreshThreeDEditor();
                }
                else if (SelectedStatistics is not null)
                {
                    MathLabPanel.Visibility = Visibility.Visible; MathLabTabs.SelectedIndex = 2;
                    RefreshStatisticsEditor();
                }
                return;
            case "colour" when e.Value is not null:
                SetContextualColour(e.Value);
                return;
            case "thinner":
                if (Board.GetSelectedStrokes().Count == 0)
                {
                    AdjustContextualSize(-0.5);
                    return;
                }
                UpdateSelectedInk(attributes =>
                {
                    attributes.Width = System.Math.Max(1, attributes.Width - 1);
                    attributes.Height = System.Math.Max(1, attributes.Height - 1);
                }, "Ink made thinner");
                return;
            case "thicker":
                if (Board.GetSelectedStrokes().Count == 0)
                {
                    AdjustContextualSize(0.5);
                    return;
                }
                UpdateSelectedInk(attributes =>
                {
                    attributes.Width = System.Math.Min(48, attributes.Width + 1);
                    attributes.Height = System.Math.Min(48, attributes.Height + 1);
                }, "Ink made thicker");
                return;
            case "remove-highlight":
                RemoveSelectedHighlights();
                return;
            case "recognize":
                if (InkShapeRecognizer.Recognize(Board.GetSelectedStrokes()) is { } recognized)
                    ConfirmAndConvertSelectedInk(recognized);
                else
                    _viewModel.StatusText = "This ink does not yet match a supported shape";
                return;
            case "label":
                ToggleSelectedLabel();
                return;
            case "rename":
                RenameSelected();
                return;
            case "smaller":
                AdjustSelectedTextSize(-2);
                return;
            case "larger":
                AdjustSelectedTextSize(2);
                return;
            case "copy-tex":
                if (_selectedTextWidgetId is Guid equationId &&
                    _document.TextWidgets.FirstOrDefault(value => value.Id == equationId) is { } equation)
                {
                    Clipboard.SetText(equation.Text);
                    _viewModel.StatusText = "TeX copied";
                }
                return;
            case "send-cas":
                if (_selectedTextWidgetId is Guid casEquationId &&
                    _document.TextWidgets.FirstOrDefault(value => value.Id == casEquationId) is { } casEquation)
                {
                    MathLabPanel.Visibility = Visibility.Visible;
                    MathLabTabs.SelectedIndex = 0;
                    CasInputBox.Text = casEquation.Text;
                    CasInputBox.Focus(); CasInputBox.SelectAll();
                }
                return;
            case "lock":
                ToggleContextualLock();
                return;
            case "reset-crop":
                if (SelectedImage() is { } cropImage)
                {
                    cropImage.CropLeft = cropImage.CropTop = cropImage.CropRight = cropImage.CropBottom = 0;
                    RecordChange(); RenderNotebook();
                    _viewModel.StatusText = "Image crop reset";
                }
                return;
            case "rotate":
                if (SelectedImage() is { } rotateImage)
                {
                    RotateImageQuarterTurn(rotateImage);
                    RecordChange(); RenderNotebook();
                    _viewModel.StatusText = $"Image rotated to {rotateImage.RotationDegrees:0}°";
                }
                return;
            case "aspect":
                if (SelectedImage() is { } aspectImage)
                {
                    aspectImage.LockAspectRatio = !aspectImage.LockAspectRatio;
                    RecordChange(); RenderNotebook();
                    _viewModel.StatusText = aspectImage.LockAspectRatio ? "Aspect ratio locked" : "Aspect ratio unlocked";
                }
                return;
        }
    }

    private static void RotateImageQuarterTurn(ImageWidget image)
    {
        double centerX = image.X + image.Width / 2;
        double centerY = image.Y + image.Height / 2;
        (image.Width, image.Height) = (image.Height, image.Width);
        image.X = centerX - image.Width / 2;
        image.Y = centerY - image.Height / 2;
        image.RotationDegrees = (image.RotationDegrees + 90) % 360;
    }

    private ImageWidget? SelectedImage() => _selectedImageWidgetId is Guid id
        ? _document?.ImageWidgets.FirstOrDefault(value => value.Id == id) : null;

    private void SetContextualColour(string colour)
    {
        if (_selectedTextWidgetId is Guid textId &&
            _document?.TextWidgets.FirstOrDefault(value => value.Id == textId) is { } text)
        {
            text.Color = colour; RecordChange(); RenderNotebook(); return;
        }
        if (Board.GetSelectedStrokes().Count > 0)
        {
            Color value = (Color)ColorConverter.ConvertFromString(colour);
            UpdateSelectedInk(attributes => attributes.Color = value, "Ink colour changed");
            return;
        }
        if (_document is null) return;
        var pointIds = SelectedPointIds().ToHashSet();
        var itemIds = SelectedItemIds().ToHashSet();
        var points = _document.Points.Where(value => pointIds.Contains(value.Id)).ToList();
        var items = _document.Geometry.Where(value => itemIds.Contains(value.Id)).ToList();
        if (points.Count == 0 && items.Count == 0) return;
        points.ForEach(value => value.Color = colour);
        items.ForEach(value => { value.Color = colour; value.FillColor = colour; });
        RecordChange(); RenderNotebook();
    }

    private void AdjustSelectedTextSize(double delta)
    {
        if (_selectedTextWidgetId is not Guid id ||
            _document?.TextWidgets.FirstOrDefault(value => value.Id == id) is not { } text) return;
        text.FontSize = System.Math.Clamp(text.FontSize + delta, 8, 96);
        RecordChange(); RenderNotebook();
        _viewModel.StatusText = $"Text size {text.FontSize:0} pt";
    }

    private void AdjustContextualSize(double delta)
    {
        if (_document is null) return;
        var pointIds = SelectedPointIds().ToHashSet();
        var itemIds = SelectedItemIds().ToHashSet();
        var points = _document.Points.Where(value => pointIds.Contains(value.Id)).ToList();
        var items = _document.Geometry.Where(value => itemIds.Contains(value.Id)).ToList();
        if (points.Count == 0 && items.Count == 0) return;
        points.ForEach(value => value.Size = System.Math.Clamp(value.Size + delta * 2, 4, 24));
        items.ForEach(value => value.Thickness = System.Math.Clamp(value.Thickness + delta, 0.5, 12));
        RecordChange(); RenderNotebook();
    }

    private void ToggleContextualLock()
    {
        if (_document is null) return;
        if (SelectedImage() is { } image) image.IsLocked = !image.IsLocked;
        else if (_selectedTextWidgetId is Guid textId &&
                 _document.TextWidgets.FirstOrDefault(value => value.Id == textId) is { } text)
            text.IsLocked = !text.IsLocked;
        else if (SelectedGraph is { } graph) graph.IsLocked = !graph.IsLocked;
        else if (SelectedThreeD is { } threeD) threeD.IsLocked = !threeD.IsLocked;
        else if (SelectedStatistics is { } statistics) statistics.IsLocked = !statistics.IsLocked;
        else { ToggleSelectedLock(); return; }
        RecordChange(); RenderNotebook();
    }

    private void DuplicateContextualSelection()
    {
        if (_document is null) return;
        if (_selectedTextWidgetId is not null || _selectedImageWidgetId is not null)
        {
            DuplicateSelectedNotebookElement();
            return;
        }
        if (SelectedGraph is { } graph)
        {
            var copy = graph.Copy(); copy.Id = Guid.NewGuid(); copy.Name = $"{graph.Name} copy";
            copy.X += 20; copy.Y += 20;
            var expressionIds = copy.Expressions.ToDictionary(value => value.Id, _ => Guid.NewGuid());
            foreach (var expression in copy.Expressions)
            {
                Guid originalId = expression.Id;
                expression.Id = expressionIds[originalId];
                if (expression.SourceExpressionId is Guid sourceId && expressionIds.TryGetValue(sourceId, out Guid newSourceId))
                    expression.SourceExpressionId = newSourceId;
                if (expression.InnerExpressionId is Guid innerId && expressionIds.TryGetValue(innerId, out Guid newInnerId))
                    expression.InnerExpressionId = newInnerId;
            }
            foreach (var slider in copy.Sliders) slider.Id = Guid.NewGuid();
            foreach (var analysis in copy.Analysis)
            {
                analysis.Id = Guid.NewGuid();
                if (analysis.FirstExpressionId is Guid firstId && expressionIds.TryGetValue(firstId, out Guid newFirstId))
                    analysis.FirstExpressionId = newFirstId;
                if (analysis.SecondExpressionId is Guid secondId && expressionIds.TryGetValue(secondId, out Guid newSecondId))
                    analysis.SecondExpressionId = newSecondId;
            }
            _document.Graphs.Add(copy); _selectedGraphId = copy.Id;
        }
        else if (SelectedThreeD is { } threeD)
        {
            var copy = threeD.Copy(); copy.Id = Guid.NewGuid(); copy.Name = $"{threeD.Name} copy";
            copy.X += 20; copy.Y += 20;
            foreach (var item in copy.Objects) item.Id = Guid.NewGuid();
            _document.ThreeDWorkspaces.Add(copy); _selectedThreeDId = copy.Id;
        }
        else if (SelectedStatistics is { } statistics)
        {
            var copy = statistics.Copy(); copy.Id = Guid.NewGuid(); copy.Name = $"{statistics.Name} copy";
            copy.X += 20; copy.Y += 20;
            _document.StatisticsWorkspaces.Add(copy); _selectedStatisticsId = copy.Id;
        }
        else
        {
            DuplicateSelected();
            return;
        }
        RecordChange(); RenderNotebook();
        _viewModel.StatusText = "Object duplicated";
    }
}
