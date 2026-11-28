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
    private enum ImageResizeHandle
    {
        None,
        TopLeft, Top, TopRight,
        Right,
        BottomRight, Bottom, BottomLeft,
        Left
    }

    private Guid? _selectedTextWidgetId;
    private Guid? _selectedImageWidgetId;
    private NotebookElementDrag _notebookElementDrag;
    private ImageResizeHandle _imageResizeHandle;
    private Point _notebookElementDragStart;
    private double _elementStartX, _elementStartY, _elementStartWidth, _elementStartHeight;
    private double _elementStartCropLeft, _elementStartCropTop, _elementStartCropRight, _elementStartCropBottom;
    private bool _notebookElementChanged;

    private void RenderNotebookElements()
    {
        if (_document is null) return;
        foreach (var widget in _document.ImageWidgets.Where(value => IsMaterialized(value.Y, value.Height)))
        {
            bool ghosted = !widget.IsVisible;
            if (ghosted && _tool != ToolMode.ShowHideObject) continue;
            if (!_embeddedAssets.TryGetValue(widget.AssetKey, out var bytes)) continue;
            var bitmap = DecodeBitmap(bytes);
            if (bitmap is null) continue;
            var imageBrush = CreateImageBrush(bitmap, widget);
            var imageVisual = new Border
            {
                Width = widget.Width, Height = widget.Height,
                Background = Brushes.White,
                BorderBrush = BrushOf(_selectedImageWidgetId == widget.Id ? "#4F46E5" : "#CBD5E1"),
                BorderThickness = new Thickness(_selectedImageWidgetId == widget.Id ? 2.5 : 1),
                CornerRadius = new CornerRadius(5),
                Opacity = widget.Opacity * (ghosted ? 0.2 : 1),
                ClipToBounds = true,
                IsHitTestVisible = false,
                Child = new Border { Background = imageBrush, IsHitTestVisible = false }
            };
            AddCanvasChild(imageVisual, widget.X, widget.Y);
            if (_selectedImageWidgetId == widget.Id) Panel.SetZIndex(imageVisual, 100);
            if (_selectedImageWidgetId == widget.Id && !widget.IsLocked)
                RenderImageResizeHandles(widget);
        }
        foreach (var widget in _document.TextWidgets.Where(value => IsMaterialized(value.Y, value.Height)))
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

    private void RenderElementResizeHandle(double x, double y) => AddChromeChild(new Rectangle
    {
        Width = 12, Height = 12, RadiusX = 2, RadiusY = 2,
        Fill = Brushes.White, Stroke = BrushOf("#4F46E5"), StrokeThickness = 2,
        IsHitTestVisible = false
    }, x - 7, y - 7);

    private void RenderImageResizeHandles(ImageWidget image)
    {
        double left = image.X, top = image.Y;
        double right = image.X + image.Width, bottom = image.Y + image.Height;
        double centerX = image.X + image.Width / 2, centerY = image.Y + image.Height / 2;

        RenderImageCornerHandle(left, top);
        RenderImageCornerHandle(right, top);
        RenderImageCornerHandle(right, bottom);
        RenderImageCornerHandle(left, bottom);
        RenderImageEdgeHandle(centerX, top, horizontal: true);
        RenderImageEdgeHandle(right, centerY, horizontal: false);
        RenderImageEdgeHandle(centerX, bottom, horizontal: true);
        RenderImageEdgeHandle(left, centerY, horizontal: false);
    }

    private void RenderImageCornerHandle(double x, double y) => AddChromeChild(new Ellipse
    {
        Width = 14, Height = 14,
        Fill = Brushes.White, Stroke = BrushOf("#4F46E5"), StrokeThickness = 2.5,
        IsHitTestVisible = false
    }, x - 7, y - 7);

    private void RenderImageEdgeHandle(double x, double y, bool horizontal) => AddChromeChild(new Rectangle
    {
        Width = horizontal ? 14 : 9, Height = horizontal ? 9 : 14,
        RadiusX = 2, RadiusY = 2,
        Fill = Brushes.White, Stroke = BrushOf("#4F46E5"), StrokeThickness = 2,
        IsHitTestVisible = false
    }, x - (horizontal ? 7 : 4.5), y - (horizontal ? 4.5 : 7));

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

    private static ImageBrush CreateImageBrush(BitmapSource bitmap, ImageWidget widget)
    {
        BitmapSource displayedBitmap = bitmap;
        if (widget.RotationDegrees % 360 != 0)
        {
            // Rotate the source before choosing a crop rectangle. Rotating an
            // ImageBrush after Stretch.Fill scales a 90° image into the old
            // viewport and visibly squashes it when an edge is dragged.
            var rotated = new TransformedBitmap(bitmap, new RotateTransform(widget.RotationDegrees));
            rotated.Freeze();
            displayedBitmap = rotated;
        }
        ImageCropMargins crop = ImageCropGeometry.DisplayCrop(widget);
        return new ImageBrush(displayedBitmap)
        {
            Stretch = Stretch.Fill,
            ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
            Viewbox = new Rect(
                crop.Left, crop.Top,
                System.Math.Max(0.01, 1 - crop.Left - crop.Right),
                System.Math.Max(0.01, 1 - crop.Top - crop.Bottom))
        };
    }

    private TextWidget? HitTextWidget(Point point) => _document?.TextWidgets.Where(value =>
            value.IsVisible || _tool == ToolMode.ShowHideObject).Reverse()
        .FirstOrDefault(value => Contains(value.X, value.Y, value.Width, value.Height, point));

    private ImageWidget? HitImageWidget(Point point)
    {
        if (_document is null) return null;
        var selected = _document.ImageWidgets.FirstOrDefault(value => value.Id == _selectedImageWidgetId);
        if (selected is not null && (selected.IsVisible || _tool == ToolMode.ShowHideObject) &&
            Contains(selected.X, selected.Y, selected.Width, selected.Height, point))
            return selected;
        return _document.ImageWidgets.Where(value => value.IsVisible || _tool == ToolMode.ShowHideObject)
            .Reverse().FirstOrDefault(value => Contains(value.X, value.Y, value.Width, value.Height, point));
    }

    private static bool NearResizeHandle(double x, double y, double width, double height, Point point) =>
        System.Math.Abs(point.X - (x + width)) <= 14 && System.Math.Abs(point.Y - (y + height)) <= 14;

    private static ImageResizeHandle HitImageResizeHandle(ImageWidget image, Point point)
    {
        const double radius = 14;
        double left = image.X, top = image.Y;
        double right = image.X + image.Width, bottom = image.Y + image.Height;
        double centerX = image.X + image.Width / 2, centerY = image.Y + image.Height / 2;

        if (Near(left, top)) return ImageResizeHandle.TopLeft;
        if (Near(right, top)) return ImageResizeHandle.TopRight;
        if (Near(right, bottom)) return ImageResizeHandle.BottomRight;
        if (Near(left, bottom)) return ImageResizeHandle.BottomLeft;
        if (Near(centerX, top)) return ImageResizeHandle.Top;
        if (Near(right, centerY)) return ImageResizeHandle.Right;
        if (Near(centerX, bottom)) return ImageResizeHandle.Bottom;
        if (Near(left, centerY)) return ImageResizeHandle.Left;
        return ImageResizeHandle.None;

        bool Near(double x, double y) =>
            System.Math.Abs(point.X - x) <= radius && System.Math.Abs(point.Y - y) <= radius;
    }

    private bool TryBeginNotebookElementInteraction(Point location, int clickCount)
    {
        if (_document is null) return false;
        TextWidget? text = null;
        ImageWidget? image = null;
        ImageResizeHandle imageHandle = ImageResizeHandle.None;
        if (_selectedImageWidgetId is Guid selectedImageId &&
            _document.ImageWidgets.FirstOrDefault(value => value.Id == selectedImageId) is { IsLocked: false } selectedImage &&
            (selectedImage.IsVisible || _tool == ToolMode.ShowHideObject) &&
            (imageHandle = HitImageResizeHandle(selectedImage, location)) != ImageResizeHandle.None)
        {
            // Handles straddle the image border, so test the selected image's chrome
            // before testing the image rectangle itself.
            image = selectedImage;
        }
        else
        {
            text = HitTextWidget(location);
            image = text is null ? HitImageWidget(location) : null;
        }
        if (text is null && image is null) return false;

        ClearGeometrySelection();
        _selectedGraphId = null; _selectedThreeDId = null; _selectedStatisticsId = null;
        _notebookElementChanged = false;
        _notebookElementDragStart = location;
        if (text is not null)
        {
            _imageResizeHandle = ImageResizeHandle.None;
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
            _imageResizeHandle = imageHandle;
            _elementStartX = image.X; _elementStartY = image.Y;
            _elementStartWidth = image.Width; _elementStartHeight = image.Height;
            ImageCropMargins displayCrop = ImageCropGeometry.DisplayCrop(image);
            _elementStartCropLeft = displayCrop.Left; _elementStartCropTop = displayCrop.Top;
            _elementStartCropRight = displayCrop.Right; _elementStartCropBottom = displayCrop.Bottom;
            _notebookElementDrag = image.IsLocked ? NotebookElementDrag.None :
                imageHandle != ImageResizeHandle.None
                    ? NotebookElementDrag.ResizeImage : NotebookElementDrag.MoveImage;
            _viewModel.StatusText = image.IsLocked ? "Image selected • locked" :
                imageHandle == ImageResizeHandle.None
                    ? "Image selected • drag to move; edge handles crop the image"
                    : IsCornerHandle(imageHandle)
                        ? "Resize image • corner handles preserve proportions"
                        : "Crop image • drag an edge to hide or reveal content";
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
                    ResizeImageFromHandle(resizeImage, delta);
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
        _imageResizeHandle = ImageResizeHandle.None;
        if (Board.IsMouseCaptured) Board.ReleaseMouseCapture();
        if (_notebookElementChanged) RecordChange();
        _notebookElementChanged = false;
        return true;
    }

    private bool UpdateNotebookElementPointer(Point location)
    {
        if (_document is not null && _selectedImageWidgetId is Guid selectedImageId &&
            _document.ImageWidgets.FirstOrDefault(value => value.Id == selectedImageId) is { IsLocked: false } selectedImage)
        {
            ImageResizeHandle handle = HitImageResizeHandle(selectedImage, location);
            if (handle != ImageResizeHandle.None)
            {
                Board.Cursor = CursorForImageHandle(handle);
                return true;
            }
        }
        var text = HitTextWidget(location);
        if (text is not null)
        {
            Board.Cursor = !text.IsLocked && NearResizeHandle(text.X, text.Y, text.Width, text.Height, location)
                ? Cursors.SizeNWSE : Cursors.Hand;
            return true;
        }
        var image = HitImageWidget(location);
        if (image is null) return false;
        Board.Cursor = Cursors.Hand;
        return true;
    }

    private void ResizeImageFromHandle(ImageWidget image, Vector delta)
    {
        const double minimumSize = 40;
        const double minimumVisibleFraction = 0.01;
        int page = PageIndexForY(_elementStartY + _elementStartHeight / 2);
        double pageTop = PageTop(page), pageBottom = pageTop + PageHeightAt(page);
        double startRight = _elementStartX + _elementStartWidth;
        double startBottom = _elementStartY + _elementStartHeight;
        double visibleWidthFraction = System.Math.Max(minimumVisibleFraction,
            1 - _elementStartCropLeft - _elementStartCropRight);
        double visibleHeightFraction = System.Math.Max(minimumVisibleFraction,
            1 - _elementStartCropTop - _elementStartCropBottom);
        double fullImageWidth = _elementStartWidth / visibleWidthFraction;
        double fullImageHeight = _elementStartHeight / visibleHeightFraction;

        switch (_imageResizeHandle)
        {
            case ImageResizeHandle.Left:
            {
                double minimumDelta = System.Math.Max(-_elementStartX, -_elementStartCropLeft * fullImageWidth);
                double maximumDelta = System.Math.Min(_elementStartWidth - minimumSize,
                    (visibleWidthFraction - minimumVisibleFraction) * fullImageWidth);
                double edgeDelta = System.Math.Clamp(delta.X, minimumDelta, System.Math.Max(minimumDelta, maximumDelta));
                image.X = _elementStartX + edgeDelta;
                image.Width = _elementStartWidth - edgeDelta;
                ImageCropGeometry.SetDisplayCrop(image, new ImageCropMargins(
                    System.Math.Clamp(_elementStartCropLeft + edgeDelta / fullImageWidth,
                        0, 1 - _elementStartCropRight - minimumVisibleFraction),
                    _elementStartCropTop, _elementStartCropRight, _elementStartCropBottom));
                return;
            }
            case ImageResizeHandle.Right:
            {
                double minimumDelta = System.Math.Max(minimumSize - _elementStartWidth,
                    -(visibleWidthFraction - minimumVisibleFraction) * fullImageWidth);
                double maximumDelta = System.Math.Min(PageWidth - startRight,
                    _elementStartCropRight * fullImageWidth);
                double edgeDelta = System.Math.Clamp(delta.X, minimumDelta, System.Math.Max(minimumDelta, maximumDelta));
                image.X = _elementStartX;
                image.Width = _elementStartWidth + edgeDelta;
                ImageCropGeometry.SetDisplayCrop(image, new ImageCropMargins(
                    _elementStartCropLeft, _elementStartCropTop,
                    System.Math.Clamp(_elementStartCropRight - edgeDelta / fullImageWidth,
                        0, 1 - _elementStartCropLeft - minimumVisibleFraction),
                    _elementStartCropBottom));
                return;
            }
            case ImageResizeHandle.Top:
            {
                double minimumDelta = System.Math.Max(pageTop - _elementStartY, -_elementStartCropTop * fullImageHeight);
                double maximumDelta = System.Math.Min(_elementStartHeight - minimumSize,
                    (visibleHeightFraction - minimumVisibleFraction) * fullImageHeight);
                double edgeDelta = System.Math.Clamp(delta.Y, minimumDelta, System.Math.Max(minimumDelta, maximumDelta));
                image.Y = _elementStartY + edgeDelta;
                image.Height = _elementStartHeight - edgeDelta;
                ImageCropGeometry.SetDisplayCrop(image, new ImageCropMargins(
                    _elementStartCropLeft,
                    System.Math.Clamp(_elementStartCropTop + edgeDelta / fullImageHeight,
                        0, 1 - _elementStartCropBottom - minimumVisibleFraction),
                    _elementStartCropRight, _elementStartCropBottom));
                return;
            }
            case ImageResizeHandle.Bottom:
            {
                double minimumDelta = System.Math.Max(minimumSize - _elementStartHeight,
                    -(visibleHeightFraction - minimumVisibleFraction) * fullImageHeight);
                double maximumDelta = System.Math.Min(pageBottom - startBottom,
                    _elementStartCropBottom * fullImageHeight);
                double edgeDelta = System.Math.Clamp(delta.Y, minimumDelta, System.Math.Max(minimumDelta, maximumDelta));
                image.Y = _elementStartY;
                image.Height = _elementStartHeight + edgeDelta;
                ImageCropGeometry.SetDisplayCrop(image, new ImageCropMargins(
                    _elementStartCropLeft, _elementStartCropTop, _elementStartCropRight,
                    System.Math.Clamp(_elementStartCropBottom - edgeDelta / fullImageHeight,
                        0, 1 - _elementStartCropTop - minimumVisibleFraction)));
                return;
            }
        }

        if (!IsCornerHandle(_imageResizeHandle)) return;
        if (!image.LockAspectRatio)
        {
            bool left = _imageResizeHandle is ImageResizeHandle.TopLeft or ImageResizeHandle.BottomLeft;
            bool top = _imageResizeHandle is ImageResizeHandle.TopLeft or ImageResizeHandle.TopRight;
            double newWidth = System.Math.Clamp(
                _elementStartWidth + (left ? -delta.X : delta.X), minimumSize,
                left ? startRight : PageWidth - _elementStartX);
            double newHeight = System.Math.Clamp(
                _elementStartHeight + (top ? -delta.Y : delta.Y), minimumSize,
                top ? startBottom - pageTop : pageBottom - _elementStartY);
            image.Width = newWidth;
            image.Height = newHeight;
            image.X = left ? startRight - newWidth : _elementStartX;
            image.Y = top ? startBottom - newHeight : _elementStartY;
            return;
        }
        double horizontalDirection = _imageResizeHandle is ImageResizeHandle.TopLeft or ImageResizeHandle.BottomLeft ? -1 : 1;
        double verticalDirection = _imageResizeHandle is ImageResizeHandle.TopLeft or ImageResizeHandle.TopRight ? -1 : 1;
        double denominator = _elementStartWidth * _elementStartWidth + _elementStartHeight * _elementStartHeight;
        double scale = denominator <= 0 ? 1 : 1 +
            (horizontalDirection * delta.X * _elementStartWidth +
             verticalDirection * delta.Y * _elementStartHeight) / denominator;
        double minimumScale = System.Math.Max(minimumSize / _elementStartWidth, minimumSize / _elementStartHeight);
        double maximumWidth = _imageResizeHandle is ImageResizeHandle.TopLeft or ImageResizeHandle.BottomLeft
            ? startRight : PageWidth - _elementStartX;
        double maximumHeight = _imageResizeHandle is ImageResizeHandle.TopLeft or ImageResizeHandle.TopRight
            ? startBottom - pageTop : pageBottom - _elementStartY;
        double maximumScale = System.Math.Min(maximumWidth / _elementStartWidth, maximumHeight / _elementStartHeight);
        scale = System.Math.Clamp(scale, minimumScale, System.Math.Max(minimumScale, maximumScale));

        image.Width = _elementStartWidth * scale;
        image.Height = _elementStartHeight * scale;
        image.X = _imageResizeHandle is ImageResizeHandle.TopLeft or ImageResizeHandle.BottomLeft
            ? startRight - image.Width : _elementStartX;
        image.Y = _imageResizeHandle is ImageResizeHandle.TopLeft or ImageResizeHandle.TopRight
            ? startBottom - image.Height : _elementStartY;
    }

    private static bool IsCornerHandle(ImageResizeHandle handle) => handle is
        ImageResizeHandle.TopLeft or ImageResizeHandle.TopRight or
        ImageResizeHandle.BottomRight or ImageResizeHandle.BottomLeft;

    private static Cursor CursorForImageHandle(ImageResizeHandle handle) => handle switch
    {
        ImageResizeHandle.Left or ImageResizeHandle.Right => Cursors.SizeWE,
        ImageResizeHandle.Top or ImageResizeHandle.Bottom => Cursors.SizeNS,
        ImageResizeHandle.TopRight or ImageResizeHandle.BottomLeft => Cursors.SizeNESW,
        _ => Cursors.SizeNWSE
    };

    private bool TryShowNotebookElementContextMenu(Point location)
    {
        if (_document is null) return false;
        var text = HitTextWidget(location);
        var image = text is null ? HitImageWidget(location) : null;
        if (text is null && image is null) return false;
        ClearGeometrySelection();
        _selectedTextWidgetId = text?.Id;
        _selectedImageWidgetId = image?.Id;
        string kind = image is not null ? "image" : text!.Kind switch
        {
            TextWidgetKind.Equation => "equation",
            TextWidgetKind.ValueTable => "value table",
            TextWidgetKind.VariationTable => "variation table",
            _ => "text box"
        };
        string name = text?.Name ?? image!.Name;
        string target = $"{kind} “{name}”";
        var menu = new ContextMenu
        {
            Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint,
            PlacementTarget = Board
        };
        menu.Items.Add(MenuHeader($"{char.ToUpperInvariant(kind[0])}{kind[1..]} — {name}"));
        menu.Items.Add(new Separator());
        if (text is not null)
        {
            string editLabel = text.Kind switch
            {
                TextWidgetKind.Equation => $"Edit equation “{name}”…",
                TextWidgetKind.VariationTable => $"Edit variation range for “{name}”…",
                _ => $"Edit {target}…"
            };
            menu.Items.Add(MenuAction(editLabel, () => EditTextWidget(text)));
        }
        else
        {
            menu.Items.Add(MenuAction($"Rotate {target} 90°", () =>
            {
                RotateImageQuarterTurn(image!);
                RecordChange(); RenderNotebook();
            }));
            menu.Items.Add(MenuAction($"Reset crop for {target}", () =>
            {
                image!.CropLeft = image.CropTop = image.CropRight = image.CropBottom = 0;
                RecordChange(); RenderNotebook();
            }));
            menu.Items.Add(MenuToggle("Lock Aspect Ratio", image!.LockAspectRatio, () =>
            {
                image.LockAspectRatio = !image.LockAspectRatio;
                RecordChange(); RenderNotebook();
            }));
        }
        bool visible = text?.IsVisible ?? image!.IsVisible;
        bool locked = text?.IsLocked ?? image!.IsLocked;
        menu.Items.Add(MenuToggle("Show Object", visible, () =>
        {
            if (text is not null) text.IsVisible = !text.IsVisible; else image!.IsVisible = !image.IsVisible;
            RecordChange(); RenderNotebook();
        }));
        menu.Items.Add(MenuToggle("Lock Object", locked, () =>
        {
            if (text is not null) text.IsLocked = !text.IsLocked; else image!.IsLocked = !image.IsLocked;
            RecordChange(); RenderNotebook();
        }));
        menu.Items.Add(MenuAction($"Rename {target}…", () => RenameSelectedNotebookElement(text, image)));
        menu.Items.Add(MenuAction($"Duplicate {target}", DuplicateSelectedNotebookElement));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuAction($"Delete {target}", () => DeleteSelectedNotebookElement()));
        menu.IsOpen = true;
        RenderNotebook();
        return true;
    }

    private void RenameSelectedNotebookElement(TextWidget? text, ImageWidget? image)
    {
        string current = text?.Name ?? image?.Name ?? "Object";
        string? name = PromptForName(current);
        if (name is null) return;
        if (text is not null) text.Name = name;
        else if (image is not null) image.Name = name;
        else return;
        RecordChange();
        RenderNotebook();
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
            ResizeMode = ResizeMode.CanResizeWithGrip, Background = UiBrush("AppBackgroundBrush")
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
        // Images and generated/structured widgets are deliberate page assets, not
        // erasable marks. Value tables, variation tables and equation boxes can only
        // be removed after selection via Backspace/Delete or the right-click menu.
        if (text is null || text.Kind != TextWidgetKind.Text) return false;
        _selectedTextWidgetId = text.Id;
        _selectedImageWidgetId = null;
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
        int offset = _document.ImageWidgets.Count % 6;
        Point placement = ClipboardImagePlacement(width, height, offset * 12);
        var widget = new ImageWidget
        {
            Name = string.IsNullOrWhiteSpace(name) ? "Pasted image" : name,
            AssetKey = key, MimeType = "image/png", Width = width, Height = height,
            X = placement.X,
            Y = placement.Y
        };
        _document.ImageWidgets.Add(widget);
        SetTool(ToolMode.Move); _selectedImageWidgetId = widget.Id;
        RecordChange(); RenderNotebook();
        _viewModel.StatusText = "Image pasted and embedded in notebook";
        return true;
    }

    private Point ClipboardImagePlacement(double width, double height, double stagger)
    {
        Point anchor;
        if (Board.IsMouseOver)
        {
            anchor = Mouse.GetPosition(Board);
        }
        else
        {
            double scaleX = System.Math.Max(0.0001, _scale.ScaleX);
            double scaleY = System.Math.Max(0.0001, _scale.ScaleY);
            anchor = new Point(
                (BoardScroller.HorizontalOffset + BoardScroller.ViewportWidth / 2 - BoardHost.Margin.Left) / scaleX,
                (BoardScroller.VerticalOffset + BoardScroller.ViewportHeight / 2 - BoardHost.Margin.Top) / scaleY);
        }

        int page = PageIndexForY(anchor.Y);
        return ClampPastedObjectPosition(anchor, width, height,
            PageTop(page), PageHeightAt(page), stagger);
    }

    private static Point ClampPastedObjectPosition(
        Point anchor, double width, double height, double pageTop, double pageHeight, double stagger)
    {
        double maximumX = System.Math.Max(0, PageWidth - width);
        double maximumY = System.Math.Max(pageTop, pageTop + pageHeight - height);
        return new Point(
            System.Math.Clamp(anchor.X - width / 2 + stagger, 0, maximumX),
            System.Math.Clamp(anchor.Y - height / 2 + stagger, pageTop, maximumY));
    }
}
