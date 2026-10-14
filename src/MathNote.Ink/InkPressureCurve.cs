namespace MathNote.Ink;

/// <summary>
/// Describes how quickly a physical pen reaches its configured stroke width.
/// Soft favours a light hand, while Firm reserves more of the width for harder pressure.
/// </summary>
public enum InkPressureProfile
{
    Soft,
    Balanced,
    Firm
}

public static class InkPressureCurve
{
    private const float MinimumVisiblePressure = 0.08f;
    private const float WindowsPointerMaximumPressure = 1024f;

    /// <summary>Normalizes Win32 POINTER_PEN_INFO pressure; missing pressure stays neutral.</summary>
    public static float FromWindowsPointer(uint pressure, bool isReported) =>
        isReported
            ? System.Math.Clamp(pressure / WindowsPointerMaximumPressure, 0f, 1f)
            : 0.5f;

    /// <summary>Normalizes a raw HID/Wintab axis with a device-specific range.</summary>
    public static float FromDeviceRange(int value, int minimum, int maximum) =>
        maximum > minimum
            ? (float)System.Math.Clamp(
                (value - (double)minimum) / (maximum - (double)minimum), 0, 1)
            : 0.5f;

    /// <summary>Maps a digitizer pressure packet to a predictable, visible 0..1 value.</summary>
    public static float Map(float pressure, InkPressureProfile profile)
    {
        float normalised = System.Math.Clamp(pressure, 0f, 1f);
        double exponent = profile switch
        {
            InkPressureProfile.Soft => 0.68,
            InkPressureProfile.Firm => 1.5,
            _ => 1.0
        };
        return MinimumVisiblePressure +
               (1f - MinimumVisiblePressure) * (float)System.Math.Pow(normalised, exponent);
    }
}
