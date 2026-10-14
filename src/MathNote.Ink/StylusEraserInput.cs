using System.Windows.Input;

namespace MathNote.Ink;

/// <summary>
/// Reads eraser state from raw WPF stylus packets. Some external-pen drivers
/// expose the barrel/eraser state here without raising StylusButton events.
/// </summary>
public static class StylusEraserInput
{
    // PacketStatus values documented by WPF: 2 = inverted, 8 = barrel button.
    public const int InvertedPacketFlag = 2;
    public const int BarrelButtonPacketFlag = 8;

    public static bool IsEraserPoint(StylusPoint point)
    {
        if (IsPressed(point, StylusPointProperties.BarrelButton) ||
            IsPressed(point, StylusPointProperties.SecondaryTipButton))
            return true;

        if (!point.HasProperty(StylusPointProperties.PacketStatus)) return false;
        int status = point.GetPropertyValue(StylusPointProperties.PacketStatus);
        return (status & (InvertedPacketFlag | BarrelButtonPacketFlag)) != 0;
    }

    public static bool IsEraserPacketStatus(int status) =>
        (status & (InvertedPacketFlag | BarrelButtonPacketFlag)) != 0;

    private static bool IsPressed(StylusPoint point, StylusPointProperty property) =>
        point.HasProperty(property) && point.GetPropertyValue(property) != 0;
}
