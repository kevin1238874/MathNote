namespace MathNote.Domain;

/// <summary>Normalized crop margins in the orientation currently shown on the page.</summary>
public readonly record struct ImageCropMargins(double Left, double Top, double Right, double Bottom);

/// <summary>
/// ImageWidget stores crop margins against the original bitmap. Edge handles and
/// rendering work in the displayed orientation, which changes after rotation.
/// </summary>
public static class ImageCropGeometry
{
    public static ImageCropMargins DisplayCrop(ImageWidget image)
    {
        double left = image.CropLeft, top = image.CropTop;
        double right = image.CropRight, bottom = image.CropBottom;
        return QuarterTurns(image.RotationDegrees) switch
        {
            1 => new(bottom, left, top, right),
            2 => new(right, bottom, left, top),
            3 => new(top, right, bottom, left),
            _ => new(left, top, right, bottom)
        };
    }

    public static void SetDisplayCrop(ImageWidget image, ImageCropMargins crop)
    {
        (image.CropLeft, image.CropTop, image.CropRight, image.CropBottom) =
            QuarterTurns(image.RotationDegrees) switch
            {
                1 => (crop.Top, crop.Right, crop.Bottom, crop.Left),
                2 => (crop.Right, crop.Bottom, crop.Left, crop.Top),
                3 => (crop.Bottom, crop.Left, crop.Top, crop.Right),
                _ => (crop.Left, crop.Top, crop.Right, crop.Bottom)
            };
    }

    private static int QuarterTurns(double degrees) =>
        double.IsFinite(degrees) ? ((int)System.Math.Round(degrees / 90) % 4 + 4) % 4 : 0;
}
