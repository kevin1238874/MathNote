using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using MathNote.Domain;
using Microsoft.Win32;

namespace MathNote.Desktop;

public partial class MainWindow
{
    private enum NotebookElementDrag { None, MoveText, ResizeText, MoveImage, ResizeImage }

    private Guid? _selectedTextWidgetId;
    private Guid? _selectedImageWidgetId;
    private NotebookElementDrag _notebookElementDrag;
    private Point _notebookElementDragStart;
    private double _elementStartX, _elementStartY, _elementStartWidth, _elementStartHeight;
    private bool _notebookElementChanged;

    private void RenderNotebookElements()
    {
        if (_document is null) return;
        foreach (var widget in _document.ImageWidgets)
        {
            bool ghosted = !widget.IsVisible;
            if (ghosted && _tool != ToolMode.ShowHideObject) continue;
            if (!_embeddedAssets.TryGetValue(widget.AssetKey, out var bytes)) continue;
            var bitmap = DecodeBitmap(bytes);
            if (bitmap is null) continue;
            AddCanvasChild(new Border
            {
                Width = widget.Width, Height = widget.Height,
                Background = Brushes.White,
                BorderBrush = BrushOf(_selectedImageWidgetId == widget.Id ? "#4F46E5" : "#CBD5E1"),
                BorderThickness = new Thickness(_selectedImageWidgetId == widget.Id ? 2.5 : 1),
                CornerRadius = new CornerRadius(5),
                Opacity = widget.Opacity * (ghosted ? 0.2 : 1),
                ClipToBounds = true,
                IsHitTestVisible = false,
                Child = new Image { Source = bitmap, Stretch = Stretch.Uniform, IsHitTestVisible = false }
            }, widget.X, widget.Y);
            if (_selectedImageWidgetId == widget.Id && !widget.IsLocked)
                RenderElementResizeHandle(widget.X + widget.Width, widget.Y + widget.Height);
        }
        foreach (var widget in _document.TextWidgets)
        {
            bool ghosted = !widget.IsVisible;
            if (ghosted && _tool != ToolMode.ShowHideObject) continue;
            AddForegroundChild(new Border
            {
                Width = widget.Width, Height = widget.Height,
                Padding = widget.Kind == TextWidgetKind.VariationTable
                    ? new Thickness(0)
                    : widget.Kind == TextWidgetKind.ValueTable
                    ? new Thickness(12, 10, 12, 10)
                    : widget.Kind == TextWidgetKind.Equation ? new Thickness(14, 10, 14, 10)
                    : new Thickness(8, 5, 8, 5),
                Background = widget.Kind == TextWidgetKind.VariationTable
                    ? Brushes.Transparent : BrushOf(widget.BackgroundColor, widget.Opacity),
                BorderBrush = _selectedTextWidgetId == widget.Id
                    ? BrushOf("#4F46E5")
                    : widget.Kind is TextWidgetKind.ValueTable or TextWidgetKind.Equation ? BrushOf("#CBD5E1") : Brushes.Transparent,
                BorderThickness = new Thickness(_selectedTextWidgetId == widget.Id
                    ? 2 : widget.Kind is TextWidgetKind.ValueTable or TextWidgetKind.Equation ? 1 : 0),
                CornerRadius = new CornerRadius(widget.Kind is TextWidgetKind.ValueTable or TextWidgetKind.VariationTable or TextWidgetKind.Equation ? 10 : 5),
                Opacity = widget.Opacity * (ghosted ? 0.2 : 1),
                ClipToBounds = widget.Kind == TextWidgetKind.VariationTable,
                IsHitTestVisible = false,
                Child = CreateTextWidgetContent(widget)
            }, widget.X, widget.Y);
            if (_selectedTextWidgetId == widget.Id && !widget.IsLocked)
                RenderElementResizeHandle(widget.X + widget.Width, widget.Y + widget.Height);
        }
    }

    private static FrameworkElement CreateTextWidgetContent(TextWidget widget)
    {
        if (widget.Kind == TextWidgetKind.VariationTable && widget.VariationTable is { } variationTable)
            return new VariationTableControl(variationTable);
        if (widget.Kind == TextWidgetKind.Equation)
        {
            try
            {
                return new AlignedFormulaControl
                {
                    Formula = EquationLatexCompatibility.ForRenderer(widget.Text),
                    Scale = widget.FontSize,
                    Foreground = BrushOf(widget.Color),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false
                };
            }
            catch
            {
                return new TextBlock
                {
                    Text = widget.Text, FontFamily = new FontFamily("Cascadia Mono"),
                    Foreground = BrushOf("#B42318"), TextWrapping = TextWrapping.Wrap,
                    IsHitTestVisible = false
                };
            }
        }
        return new TextBlock
        {
            Text = widget.Text, TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily(widget.Kind is TextWidgetKind.ValueTable or TextWidgetKind.VariationTable ? "Cascadia Mono" : widget.FontFamily),
            FontSize = widget.FontSize,
            FontWeight = widget.IsBold ? FontWeights.Bold : FontWeights.Normal,
            FontStyle = widget.IsItalic ? FontStyles.Italic : FontStyles.Normal,
            Foreground = BrushOf(widget.Color), IsHitTestVisible = false
        };
    }

    private void RenderElementResizeHandle(double x, double y) => AddForegroundChild(new Rectangle
    {
        Width = 12, Height = 12, RadiusX = 2, RadiusY = 2,
        Fill = Brushes.White, Stroke = BrushOf("#4F46E5"), StrokeThickness = 2,
        IsHitTestVisible = false
    }, x - 7, y - 7);

    private static BitmapSource? DecodeBitmap(byte[] bytes)
    {
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch { return null; }
    }

    private TextWidget? HitTextWidget(Point point) => _document?.TextWidgets.Where(value =>
            value.IsVisible || _tool == ToolMode.ShowHideObject).Reverse()
        .FirstOrDefault(value => Contains(value.X, value.Y, value.Width, value.Height, point));

    private ImageWidget? HitImageWidget(Point point) => _document?.ImageWidgets.Where(value =>
            value.IsVisible || _tool == ToolMode.ShowHideObject).Reverse()
        .FirstOrDefault(value => Contains(value.X, value.Y, value.Width, value.Height, point));

    private static bool NearResizeHandle(double x, double y, double width, double height, Point point) =>
        System.Math.Abs(point.X - (x + width)) <= 14 && System.Math.Abs(point.Y - (y + height)) <= 14;

    private bool TryBeginNotebookElementInteraction(Point location, int clickCount)
    {
        if (_document is null) return false;
        var text = HitTextWidget(location);
        var image = text is null ? HitImageWidget(location) : null;
        if (text is null && image is null) return false;

        ClearGeometrySelection();
        _selectedGraphId = null; _selectedThreeDId = null; _selectedStatisticsId = null;
        _notebookElementChanged = false;
        _notebookElementDragStart = location;
        if (text is not null)
        {
            _selectedTextWidgetId = text.Id; _selectedImageWidgetId = null;
            if (clickCount >= 2 && !text.IsLocked) EditTextWidget(text);
            _elementStartX = text.X; _elementStartY = text.Y;
            _elementStartWidth = text.Width; _elementStartHeight = text.Height;
            _notebookElementDrag = text.IsLocked ? NotebookElementDrag.None :
                NearResizeHandle(text.X, text.Y, text.Width, text.Height, location)
                    ? NotebookElementDrag.ResizeText : NotebookElementDrag.MoveText;
            _viewModel.StatusText = text.IsLocked ? "Text selected • locked" : "Text selected • drag to move, double-click to edit";
        }
        else
        {
            _selectedImageWidgetId = image!.Id; _selectedTextWidgetId = null;
            _elementStartX = image.X; _elementStartY = image.Y;
            _elementStartWidth = image.Width; _elementStartHeight = image.Height;
            _notebookElementDrag = image.IsLocked ? NotebookElementDrag.None :
                NearResizeHandle(image.X, image.Y, image.Width, image.Height, location)
                    ? NotebookElementDrag.ResizeImage : NotebookElementDrag.MoveImage;
            _viewModel.StatusText = image.IsLocked ? "Image selected • locked" : "Image selected • drag to move or resize";
        }
        if (_notebookElementDrag != NotebookElementDrag.None) Board.CaptureMouse();
        RenderNotebook();
        return true;
    }

    private bool HandleNotebookElementMouseMove(MouseEventArgs e)
    {
        if (_document is null || _notebookElementDrag == NotebookElementDrag.None ||
            e.LeftButton != MouseButtonState.Pressed) return false;
        Point location = e.GetPosition(Board);
        Vector delta = location - _notebookElementDragStart;
        if (delta.Length < 0.5 && !_notebookElementChanged) return true;
        switch (_notebookElementDrag)
        {
            case NotebookElementDrag.MoveText:
                if (_document.TextWidgets.FirstOrDefault(value => value.Id == _selectedTextWidgetId) is { } text)
                { text.X = ClampElementX(_elementStartX + delta.X, text.Width); text.Y = ClampElementY(_elementStartY + delta.Y, text.Height); }
                break;
            case NotebookElementDrag.ResizeText:
                if (_document.TextWidgets.FirstOrDefault(value => value.Id == _selectedTextWidgetId) is { } resizeText)
                {
                    int page = PageIndexForY(resizeText.Y);
                    double minimumWidth = resizeText.Kind == TextWidgetKind.VariationTable ? 360 : 80;
                    double minimumHeight = resizeText.Kind == TextWidgetKind.VariationTable ? 180 : 44;
                    resizeText.Width = System.Math.Clamp(_elementStartWidth + delta.X, minimumWidth, PageWidth - resizeText.X);
                    resizeText.Height = System.Math.Clamp(_elementStartHeight + delta.Y, minimumHeight,
                        PageHeightAt(page) - (resizeText.Y - PageTop(page)));
                }
                break;
            case NotebookElementDrag.MoveImage:
                if (_document.ImageWidgets.FirstOrDefault(value => value.Id == _selectedImageWidgetId) is { } image)
                { image.X = ClampElementX(_elementStartX + delta.X, image.Width); image.Y = ClampElementY(_elementStartY + delta.Y, image.Height); }
                break;
            case NotebookElementDrag.ResizeImage:
                if (_document.ImageWidgets.FirstOrDefault(value => value.Id == _selectedImageWidgetId) is { } resizeImage)
                {
                    double ratio = _elementStartHeight <= 0 ? 1 : _elementStartWidth / _elementStartHeight;
                    double width = System.Math.Clamp(_elementStartWidth + delta.X, 40, PageWidth - resizeImage.X);
                    double height = width / ratio;
                    int page = PageIndexForY(resizeImage.Y);
                    double remaining = PageHeightAt(page) - (resizeImage.Y - PageTop(page));
                    if (height > remaining) { height = remaining; width = height * ratio; }
                    resizeImage.Width = width; resizeImage.Height = System.Math.Max(40, height);
                }
                break;
        }
        _notebookElementChanged = true;
        RenderNotebook();
        return true;
    }

    private double ClampElementX(double x, double width) => System.Math.Clamp(x, 0, System.Math.Max(0, PageWidth - width));

    private double ClampElementY(double y, double height)
    {
        int page = PageIndexForY(y + height / 2);
        return System.Math.Clamp(y, PageTop(page), PageTop(page) + PageHeightAt(page) - height);
    }

    private bool FinishNotebookElementInteraction()
    {
        if (_notebookElementDrag == NotebookElementDrag.None) return false;
        _notebookElementDrag = NotebookElementDrag.None;
        if (Board.IsMouseCaptured) Board.ReleaseMouseCapture();
        if (_notebookElementChanged) RecordChange();
        _notebookElementChanged = false;
        return true;
    }

    private bool UpdateNotebookElementPointer(Point location)
    {
        var text = HitTextWidget(location);
        if (text is not null)
        {
            Board.Cursor = !text.IsLocked && NearResizeHandle(text.X, text.Y, text.Width, text.Height, location)
                ? Cursors.SizeNWSE : Cursors.Hand;
            return true;
        }
        var image = HitImageWidget(location);
        if (image is null) return false;
        Board.Cursor = !image.IsLocked && NearResizeHandle(image.X, image.Y, image.Width, image.Height, location)
            ? Cursors.SizeNWSE : Cursors.Hand;
        return true;
    }

    private bool TryShowNotebookElementContextMenu(Point location)
    {
        if (_document is null) return false;
        var text = HitTextWidget(location);
        var image = text is null ? HitImageWidget(location) : null;
        if (text is null && image is null) return false;
        ClearGeometrySelection();
        _selectedTextWidgetId = text?.Id;
        _selectedImageWidgetId = image?.Id;
        var menu = new ContextMenu();
        if (text is not null)
        {
            string editLabel = text.Kind switch
            {
                TextWidgetKind.Equation => "Edit equation…",
                TextWidgetKind.VariationTable => "Edit variation range…",
                _ => "Edit text…"
            };
            menu.Items.Add(MenuAction(editLabel, () => EditTextWidget(text)));
        }
        bool locked = text?.IsLocked ?? image!.IsLocked;
        menu.Items.Add(MenuAction(locked ? "Unlock" : "Lock", () =>
        {
            if (text is not null) text.IsLocked = !text.IsLocked; else image!.IsLocked = !image.IsLocked;
            RecordChange(); RenderNotebook();
        }));
        menu.Items.Add(MenuAction("Duplicate", DuplicateSelectedNotebookElement));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuAction("Delete", () => { DeleteSelectedNotebookElement(); }));
        menu.IsOpen = true;
        RenderNotebook();
        return true;
    }

    private void CreateTextWidgetAt(Point location)
    {
        if (_document is null) return;
        int page = PageIndexForY(location.Y);
        var widget = new TextWidget
        {
            X = ClampElementX(location.X, 280),
            Y = ClampElementY(location.Y, 110),
            Color = PageAt(page).PaperStyle == PaperStyle.Dark ? "#F8FAFC" : "#111827"
        };
        if (!ShowTextEditor(widget, true)) return;
        _document.TextWidgets.Add(widget);
        SetTool(ToolMode.Move);
        _selectedTextWidgetId = widget.Id;
        RecordChange(); RenderNotebook();
    }

    private void EditTextWidget(TextWidget widget)
    {
        if (widget.IsLocked) return;
        bool accepted = widget.Kind switch
        {
            TextWidgetKind.Equation => ShowEquationEditor(widget, false),
            TextWidgetKind.VariationTable when widget.VariationTable is not null => ShowVariationTableEditor(widget),
            _ => ShowTextEditor(widget, false)
        };
        if (!accepted) return;
        RecordChange(); RenderNotebook();
    }

    private bool ShowTextEditor(TextWidget widget, bool creating)
    {
        var editor = new TextBox
        {
            Text = creating ? "" : widget.Text, AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap, MinHeight = 150,
            MaxLength = 20_000,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(8), FontSize = 15
        };
        var size = new ComboBox { Width = 90, Margin = new Thickness(8, 0, 16, 0) };
        foreach (double value in new[] { 12d, 14, 16, 18, 22, 28, 36, 48, 64 }) size.Items.Add(value);
        size.SelectedItem = new[] { 12d, 14, 16, 18, 22, 28, 36, 48, 64 }.OrderBy(v => System.Math.Abs(v - widget.FontSize)).First();
        var bold = new CheckBox { Content = "Bold", IsChecked = widget.IsBold, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        var italic = new CheckBox { Content = "Italic", IsChecked = widget.IsItalic, VerticalAlignment = VerticalAlignment.Center };
        var ok = new Button { Content = creating ? "Insert" : "Apply", IsDefault = true, Width = 88, Margin = new Thickness(8, 0, 0, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, Width = 88 };
        var dialog = new Window
        {
            Owner = this, Title = creating ? "Insert text" : "Edit text",
            Width = 510, Height = 330, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.CanResizeWithGrip, Background = Brushes.White
        };
        ok.Click += (_, _) => { if (!string.IsNullOrWhiteSpace(editor.Text)) dialog.DialogResult = true; };
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        controls.Children.Add(new TextBlock { Text = "Size", VerticalAlignment = VerticalAlignment.Center });
        controls.Children.Add(size); controls.Children.Add(bold); controls.Children.Add(italic);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(cancel); buttons.Children.Add(ok);
        var root = new StackPanel { Margin = new Thickness(18) };
        root.Children.Add(editor); root.Children.Add(controls); root.Children.Add(buttons); dialog.Content = root;
        editor.Focus();
        if (dialog.ShowDialog() != true) return false;
        widget.Text = editor.Text.Trim(); widget.FontSize = (double)(size.SelectedItem ?? 22d);
        widget.IsBold = bold.IsChecked == true; widget.IsItalic = italic.IsChecked == true;
        return true;
    }

    private void InsertImage_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        var dialog = new OpenFileDialog
        {
            Title = "Insert image",
            Filter = "Image files|*.png;*.jpg;*.jpeg;*.gif;*.bmp|PNG|*.png|JPEG|*.jpg;*.jpeg|All files|*.*"
        };
        if (dialog.ShowDialog(this) != true) return;
        byte[] bytes;
        try
        {
            var info = new FileInfo(dialog.FileName);
            if (info.Length > 25_000_000) throw new InvalidDataException("Images must be smaller than 25 MB.");
            bytes = File.ReadAllBytes(dialog.FileName);
            if (_embeddedAssets.Values.Sum(value => value.LongLength) + bytes.LongLength > MaximumNotebookAssetBytes)
                throw new InvalidDataException("Embedded assets in one notebook cannot exceed 500 MB.");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Insert image", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        var bitmap = DecodeBitmap(bytes);
        if (bitmap is null) { MessageBox.Show(this, "This image cannot be decoded.", "Insert image"); return; }
        double width = System.Math.Min(440, bitmap.PixelWidth);
        double height = width * bitmap.PixelHeight / System.Math.Max(1d, bitmap.PixelWidth);
        if (height > 620) { height = 620; width = height * bitmap.PixelWidth / System.Math.Max(1d, bitmap.PixelHeight); }
        string extension = System.IO.Path.GetExtension(dialog.FileName).ToLowerInvariant();
        if (extension is not (".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp")) extension = ".img";
        string key = $"{Guid.NewGuid():N}{extension}";
        _embeddedAssets[key] = bytes;
        int page = CurrentPageIndex();
        var widget = new ImageWidget
        {
            Name = System.IO.Path.GetFileNameWithoutExtension(dialog.FileName), AssetKey = key,
            MimeType = extension is ".jpg" or ".jpeg" ? "image/jpeg" : $"image/{extension.TrimStart('.')} ".Trim(),
            Width = width, Height = height, X = (PageWidth - width) / 2, Y = PageTop(page) + 90
        };
        _document.ImageWidgets.Add(widget);
        SetTool(ToolMode.Move); _selectedImageWidgetId = widget.Id;
        RecordChange(); RenderNotebook();
        _viewModel.StatusText = "Image embedded in notebook";
    }

    private void DuplicateSelectedNotebookElement()
    {
        if (_document is null) return;
        if (_selectedTextWidgetId is Guid textId && _document.TextWidgets.FirstOrDefault(value => value.Id == textId) is { } text)
        {
            var copy = text.Copy(); copy.Id = Guid.NewGuid(); copy.X += 20; copy.Y += 20;
            _document.TextWidgets.Add(copy); _selectedTextWidgetId = copy.Id;
        }
        else if (_selectedImageWidgetId is Guid imageId && _document.ImageWidgets.FirstOrDefault(value => value.Id == imageId) is { } image &&
                 _embeddedAssets.TryGetValue(image.AssetKey, out var bytes))
        {
            if (_embeddedAssets.Values.Sum(value => value.LongLength) + bytes.LongLength > MaximumNotebookAssetBytes)
            {
                _viewModel.StatusText = "Cannot duplicate image: notebook assets would exceed 100 MB";
                return;
            }
            var copy = image.Copy(); copy.Id = Guid.NewGuid(); copy.X += 20; copy.Y += 20;
            copy.AssetKey = $"{Guid.NewGuid():N}{System.IO.Path.GetExtension(image.AssetKey)}";
            _embeddedAssets[copy.AssetKey] = bytes.ToArray();
            _document.ImageWidgets.Add(copy); _selectedImageWidgetId = copy.Id;
        }
        else return;
        RecordChange(); RenderNotebook();
    }

    private bool DeleteSelectedNotebookElement()
    {
        if (_document is null) return false;
        if (_selectedTextWidgetId is Guid textId)
        {
            var widget = _document.TextWidgets.FirstOrDefault(value => value.Id == textId);
            if (widget is null) return false;
            if (widget.IsLocked) { _viewModel.StatusText = "Unlock the text before deleting it"; return true; }
            _document.TextWidgets.Remove(widget); _selectedTextWidgetId = null;
        }
        else if (_selectedImageWidgetId is Guid imageId)
        {
            var widget = _document.ImageWidgets.FirstOrDefault(value => value.Id == imageId);
            if (widget is null) return false;
            if (widget.IsLocked) { _viewModel.StatusText = "Unlock the image before deleting it"; return true; }
            _document.ImageWidgets.Remove(widget); _selectedImageWidgetId = null;
            if (!_document.ImageWidgets.Any(value => string.Equals(value.AssetKey, widget.AssetKey, StringComparison.OrdinalIgnoreCase)))
                _embeddedAssets.Remove(widget.AssetKey);
        }
        else return false;
        RecordChange(); RenderNotebook(); _viewModel.StatusText = "Notebook object deleted";
        return true;
    }

    private bool EraseNotebookElementAt(Point location)
    {
        var text = HitTextWidget(location);
        var image = text is null ? HitImageWidget(location) : null;
        if (text is null && image is null) return false;
        _selectedTextWidgetId = text?.Id; _selectedImageWidgetId = image?.Id;
        return DeleteSelectedNotebookElement();
    }

    private bool HandleNotebookElementActionTool(Point location)
    {
        if (_document is null || _tool != ToolMode.ShowHideObject) return false;
        var text = HitTextWidget(location);
        var image = text is null ? HitImageWidget(location) : null;
        if (text is null && image is null) return false;
        if (text is not null) text.IsVisible = !text.IsVisible;
        else image!.IsVisible = !image.IsVisible;
        RecordChange(); RenderNotebook();
        _viewModel.StatusText = (text?.IsVisible ?? image!.IsVisible) ? "Object shown" : "Object hidden";
        return true;
    }

    private bool PasteClipboardContent()
    {
        if (_document is null) return false;
        try
        {
            if (Clipboard.ContainsImage() && Clipboard.GetImage() is { } bitmap)
            {
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream = new MemoryStream();
                encoder.Save(stream);
                return InsertClipboardImage(stream.ToArray(), "Pasted image");
            }
            if (Clipboard.ContainsFileDropList())
            {
                string? file = Clipboard.GetFileDropList().Cast<string>().FirstOrDefault(path =>
                    new[] { ".png", ".jpg", ".jpeg", ".gif", ".bmp" }
                        .Contains(System.IO.Path.GetExtension(path), StringComparer.OrdinalIgnoreCase));
                if (file is not null)
                    return InsertClipboardImage(File.ReadAllBytes(file), System.IO.Path.GetFileNameWithoutExtension(file));
            }
            if (Clipboard.ContainsText())
            {
                string text = Clipboard.GetText().Trim();
                if (text.Length == 0) return false;
                if (text.Length > 20_000) text = text[..20_000];
                int page = CurrentPageIndex();
                int offset = _document.TextWidgets.Count % 6;
                var widget = new TextWidget
                {
                    Text = text, X = 110 + offset * 16, Y = PageTop(page) + 100 + offset * 16,
                    Width = 420, Height = System.Math.Clamp(58 + text.Count(character => character == '\n') * 24, 80, 420),
                    FontSize = 18,
                    Color = PageAt(page).PaperStyle == PaperStyle.Dark ? "#F8FAFC" : "#111827"
                };
                _document.TextWidgets.Add(widget);
                SetTool(ToolMode.Move); _selectedTextWidgetId = widget.Id;
                RecordChange(); RenderNotebook();
                _viewModel.StatusText = "Text pasted as an editable notebook object";
                return true;
            }
        }
        catch (Exception ex)
        {
            _viewModel.StatusText = $"Cannot paste clipboard content: {ex.Message}";
            return true;
        }
        _viewModel.StatusText = "Clipboard does not contain text or a supported image";
        return false;
    }

    private bool InsertClipboardImage(byte[] bytes, string name)
    {
        if (_document is null) return false;
        if (bytes.LongLength > 25_000_000 ||
            _embeddedAssets.Values.Sum(value => value.LongLength) + bytes.LongLength > MaximumNotebookAssetBytes)
        {
            _viewModel.StatusText = "Cannot paste image: notebook asset limit exceeded";
            return true;
        }
        var bitmap = DecodeBitmap(bytes);
        if (bitmap is null)
        {
            _viewModel.StatusText = "Clipboard image format is not supported";
            return true;
        }
        var normalizedEncoder = new PngBitmapEncoder();
        normalizedEncoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (var normalizedStream = new MemoryStream())
        {
            normalizedEncoder.Save(normalizedStream);
            bytes = normalizedStream.ToArray();
        }
        if (_embeddedAssets.Values.Sum(value => value.LongLength) + bytes.LongLength > MaximumNotebookAssetBytes)
        {
            _viewModel.StatusText = "Cannot paste image: notebook asset limit exceeded";
            return true;
        }
        double width = System.Math.Min(440, bitmap.PixelWidth);
        double height = width * bitmap.PixelHeight / System.Math.Max(1d, bitmap.PixelWidth);
        if (height > 620) { height = 620; width = height * bitmap.PixelWidth / System.Math.Max(1d, bitmap.PixelHeight); }
        string key = $"{Guid.NewGuid():N}.png";
        _embeddedAssets[key] = bytes;
        int page = CurrentPageIndex();
        int offset = _document.ImageWidgets.Count % 6;
        var widget = new ImageWidget
        {
            Name = string.IsNullOrWhiteSpace(name) ? "Pasted image" : name,
            AssetKey = key, MimeType = "image/png", Width = width, Height = height,
            X = System.Math.Clamp((PageWidth - width) / 2 + offset * 12, 0, PageWidth - width),
            Y = PageTop(page) + 90 + offset * 12
        };
        _document.ImageWidgets.Add(widget);
        SetTool(ToolMode.Move); _selectedImageWidgetId = widget.Id;
        RecordChange(); RenderNotebook();
        _viewModel.StatusText = "Image pasted and embedded in notebook";
        return true;
    }
}
