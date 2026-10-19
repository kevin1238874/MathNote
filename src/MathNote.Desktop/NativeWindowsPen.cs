using System.Runtime.InteropServices;
using MathNote.Ink;

namespace MathNote.Desktop;

internal readonly record struct NativePenSample(
    int ScreenX,
    int ScreenY,
    float Pressure,
    bool PressureReported,
    string PressureSource,
    bool InContact,
    bool IsEraser,
    int TiltX = 0,
    int TiltY = 0)
{
    public NativePenSample(int screenX, int screenY, float pressure, bool pressureReported,
        string pressureSource, bool inContact, bool isEraser)
        : this(screenX, screenY, pressure, pressureReported, pressureSource, inContact, isEraser, 0, 0)
    {
    }
}

internal readonly record struct WintabPenSample(
    int ScreenX,
    int ScreenY,
    float Pressure,
    bool InContact,
    bool IsEraser);

internal static class NativeWindowsPen
{
    internal const int WmPointerUpdate = 0x0245;
    internal const int WmPointerDown = 0x0246;
    internal const int WmPointerUp = 0x0247;
    internal const int WmPointerCaptureChanged = 0x024C;

    private const uint PointerFlagInContact = 0x00000004;
    private const uint PenFlagBarrel = 0x00000001;
    private const uint PenFlagInverted = 0x00000002;
    private const uint PenFlagEraser = 0x00000004;
    private const uint PenMaskPressure = 0x00000001;
    private const ushort DigitizerUsagePage = 0x000D;
    private const ushort TipPressureUsage = 0x0030;
    private static readonly object RawLayoutLock = new();
    private static readonly Dictionary<IntPtr, RawPointerLayout?> RawLayouts = [];

    internal static uint PointerId(IntPtr wParam) =>
        unchecked((uint)(wParam.ToInt64() & 0xFFFF));

    internal static bool IsPenPointer(uint pointerId) =>
        GetPointerType(pointerId, out uint pointerType) && pointerType == 3; // PT_PEN

    internal static IReadOnlyList<NativePenSample> GetSamples(uint pointerId, bool includeHistory)
    {
        if (includeHistory)
        {
            uint count = 0;
            if (GetPointerPenInfoHistory(pointerId, ref count, null) && count > 0)
            {
                var history = new PointerPenInfo[count];
                if (GetPointerPenInfoHistory(pointerId, ref count, history))
                {
                    float[]? rawPressures = TryGetRawPressures(
                        pointerId, count, history[0].PointerInfo.SourceDevice);
                    var samples = new List<NativePenSample>((int)count);
                    for (int index = (int)count - 1; index >= 0; index--)
                        samples.Add(ToSample(history[index], rawPressures?[index]));
                    return samples;
                }
            }
        }

        if (!GetPointerPenInfo(pointerId, out PointerPenInfo info)) return [];
        float[]? pressure = TryGetRawPressures(pointerId, 1, info.PointerInfo.SourceDevice);
        return [ToSample(info, pressure is { Length: > 0 } ? pressure[0] : null)];
    }

    private static NativePenSample ToSample(PointerPenInfo info, float? rawPressure)
    {
        bool pressureReported = (info.PenMask & PenMaskPressure) != 0;
        float pressure = rawPressure ??
            InkPressureCurve.FromWindowsPointer(info.Pressure, pressureReported);
        string pressureSource = rawPressure.HasValue ? "Raw HID pressure" : "Windows Pointer";
        bool eraser = (info.PenFlags & (PenFlagBarrel | PenFlagInverted | PenFlagEraser)) != 0;
        return new NativePenSample(
            info.PointerInfo.PixelLocation.X,
            info.PointerInfo.PixelLocation.Y,
            pressure,
            rawPressure.HasValue || pressureReported,
            pressureSource,
            (info.PointerInfo.PointerFlags & PointerFlagInContact) != 0,
            eraser,
            info.TiltX,
            info.TiltY);
    }

    private static float[]? TryGetRawPressures(
        uint pointerId,
        uint historyCount,
        IntPtr sourceDevice)
    {
        if (sourceDevice == IntPtr.Zero || historyCount == 0) return null;
        RawPointerLayout? layout = GetRawLayout(sourceDevice);
        if (layout is null) return null;

        try
        {
            int valueCount = checked((int)(historyCount * (uint)layout.Properties.Length));
            var values = new int[valueCount];
            if (!GetRawPointerDeviceData(
                    pointerId,
                    historyCount,
                    (uint)layout.Properties.Length,
                    layout.Properties,
                    values))
                return null;

            var pressures = new float[historyCount];
            for (int historyIndex = 0; historyIndex < pressures.Length; historyIndex++)
            {
                int rawValue = values[historyIndex * layout.Properties.Length + layout.PressureIndex];
                pressures[historyIndex] = InkPressureCurve.FromDeviceRange(
                    rawValue, layout.Minimum, layout.Maximum);
            }
            return pressures;
        }
        catch (OverflowException) { return null; }
        catch (EntryPointNotFoundException) { return null; }
    }

    private static RawPointerLayout? GetRawLayout(IntPtr sourceDevice)
    {
        lock (RawLayoutLock)
        {
            if (RawLayouts.TryGetValue(sourceDevice, out RawPointerLayout? cached))
                return cached;

            RawPointerLayout? result = QueryRawLayout(sourceDevice);
            RawLayouts[sourceDevice] = result;
            return result;
        }
    }

    private static RawPointerLayout? QueryRawLayout(IntPtr sourceDevice)
    {
        try
        {
            uint count = 0;
            if (!GetPointerDeviceProperties(sourceDevice, ref count, null) || count == 0)
                return null;
            var properties = new PointerDeviceProperty[count];
            if (!GetPointerDeviceProperties(sourceDevice, ref count, properties) || count == 0)
                return null;

            int pressureIndex = -1;
            long bestRange = 0;
            for (int index = 0; index < count; index++)
            {
                PointerDeviceProperty property = properties[index];
                if (property.UsagePageId != DigitizerUsagePage ||
                    property.UsageId != TipPressureUsage)
                    continue;
                long range = (long)property.LogicalMaximum - property.LogicalMinimum;
                if (range <= bestRange) continue;
                pressureIndex = index;
                bestRange = range;
            }
            if (pressureIndex < 0) return null;
            PointerDeviceProperty pressure = properties[pressureIndex];
            return new RawPointerLayout(
                properties,
                pressureIndex,
                pressure.LogicalMinimum,
                pressure.LogicalMaximum);
        }
        catch (EntryPointNotFoundException) { return null; }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPointerType(uint pointerId, out uint pointerType);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPointerPenInfo(uint pointerId, out PointerPenInfo penInfo);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPointerPenInfoHistory(
        uint pointerId,
        ref uint entriesCount,
        [Out] PointerPenInfo[]? penInfo);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPointerDeviceProperties(
        IntPtr device,
        ref uint propertyCount,
        [Out] PointerDeviceProperty[]? pointerProperties);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetRawPointerDeviceData(
        uint pointerId,
        uint historyCount,
        uint propertiesCount,
        [In] PointerDeviceProperty[] properties,
        [Out] int[] values);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        internal int X;
        internal int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointerInfo
    {
        internal uint PointerType;
        internal uint PointerId;
        internal uint FrameId;
        internal uint PointerFlags;
        internal IntPtr SourceDevice;
        internal IntPtr HwndTarget;
        internal NativePoint PixelLocation;
        internal NativePoint HimetricLocation;
        internal NativePoint PixelLocationRaw;
        internal NativePoint HimetricLocationRaw;
        internal uint Time;
        internal uint HistoryCount;
        internal int InputData;
        internal uint KeyStates;
        internal ulong PerformanceCount;
        internal uint ButtonChangeType;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointerPenInfo
    {
        internal PointerInfo PointerInfo;
        internal uint PenFlags;
        internal uint PenMask;
        internal uint Pressure;
        internal uint Rotation;
        internal int TiltX;
        internal int TiltY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointerDeviceProperty
    {
        internal int LogicalMinimum;
        internal int LogicalMaximum;
        internal int PhysicalMinimum;
        internal int PhysicalMaximum;
        internal uint Unit;
        internal uint UnitExponent;
        internal ushort UsagePageId;
        internal ushort UsageId;
    }

    private sealed record RawPointerLayout(
        PointerDeviceProperty[] Properties,
        int PressureIndex,
        int Minimum,
        int Maximum);
}

/// <summary>
/// Reads pressure from the tablet vendor's Wintab context. Some drivers (including
/// VEIKK) expose full pressure here while their Windows Pointer packets report zero.
/// Coordinates are requested as well so mouse-emulating tablet drivers can still
/// produce a native pressure-aware stroke without relying on WM_POINTER.
/// </summary>
internal sealed class WintabPenContext : IDisposable
{
    private const uint WtiDefSysContext = 4;
    private const uint WtiDevices = 100;
    private const uint DvcPacketData = 6;
    private const uint DvcNormalPressure = 15;
    private const uint CxoMessages = 0x0004;
    private const uint PkButtons = 0x0040;
    private const uint PkCursor = 0x0020;
    private const uint PkX = 0x0080;
    private const uint PkY = 0x0100;
    private const uint PkNormalPressure = 0x0400;
    private const uint RequestedPacketData = PkButtons | PkX | PkY | PkNormalPressure;
    private const uint WtiCursors = 200;
    private const uint CsrName = 1;
    private const uint CsrType = 20;
    private const uint EraserCursorType = 0x082A;
    private const uint DefaultMessageBase = 0x7FF0;

    private readonly IntPtr _context;
    private readonly int _pressureMinimum;
    private readonly int _pressureMaximum;
    private readonly int _packetMessage;
    private readonly int _outputOriginX;
    private readonly int _outputOriginY;
    private readonly int _outputExtentX;
    private readonly int _outputExtentY;
    private readonly int _screenOriginX;
    private readonly int _screenOriginY;
    private readonly int _screenExtentX;
    private readonly int _screenExtentY;
    private readonly bool _hasCursor;
    private bool? _invertYAxis;
    private bool? _pendingYAxisOrientation;
    private int _pendingYAxisVotes;
    private bool _disposed;
    private readonly Dictionary<uint, bool> _eraserCursors = [];

    private WintabPenContext(
        IntPtr context,
        int pressureMinimum,
        int pressureMaximum,
        int packetMessage,
        bool hasCursor,
        LogContext mapping)
    {
        _context = context;
        _pressureMinimum = pressureMinimum;
        _pressureMaximum = pressureMaximum;
        _packetMessage = packetMessage;
        _hasCursor = hasCursor;
        _outputOriginX = mapping.OutputOriginX;
        _outputOriginY = mapping.OutputOriginY;
        _outputExtentX = mapping.OutputExtentX;
        _outputExtentY = mapping.OutputExtentY;
        _screenOriginX = GetSystemMetrics(76); // SM_XVIRTUALSCREEN
        _screenOriginY = GetSystemMetrics(77); // SM_YVIRTUALSCREEN
        _screenExtentX = GetSystemMetrics(78); // SM_CXVIRTUALSCREEN
        _screenExtentY = GetSystemMetrics(79); // SM_CYVIRTUALSCREEN
    }

    internal int PressureLevels => _pressureMaximum - _pressureMinimum + 1;

    internal static WintabPenContext? TryOpen(IntPtr windowHandle)
    {
        if (windowHandle == IntPtr.Zero) return null;
        try
        {
            if (WTInfoContext(WtiDefSysContext, 0, out LogContext context) == 0)
                return null;

            uint device = context.Device < 100 ? context.Device : 0;
            if (WTInfoAxis(WtiDevices + device, DvcNormalPressure, out Axis pressureAxis) == 0 ||
                pressureAxis.Maximum <= pressureAxis.Minimum)
            {
                if (WTInfoAxis(WtiDevices, DvcNormalPressure, out pressureAxis) == 0 ||
                    pressureAxis.Maximum <= pressureAxis.Minimum)
                    return null;
            }

            context.Options |= CxoMessages;
            context.MessageBase = context.MessageBase is >= 0x0400 and <= DefaultMessageBase
                ? context.MessageBase
                : DefaultMessageBase;
            bool hasCursor = WTInfoUInt(WtiDevices + device, DvcPacketData,
                out uint supportedPackets) != 0 && (supportedPackets & PkCursor) != 0;
            context.PacketData = RequestedPacketData | (hasCursor ? PkCursor : 0);
            context.PacketMode = 0;
            context.MoveMask = context.PacketData;
            // Keep the default tip-button masks. Wintab uses matching down/up
            // masks to capture the complete stroke while the tip is held down.

            IntPtr handle = WTOpenA(windowHandle, ref context, true);
            return handle == IntPtr.Zero
                ? null
                : new WintabPenContext(
                    handle,
                    pressureAxis.Minimum,
                    pressureAxis.Maximum,
                    checked((int)context.MessageBase),
                    hasCursor,
                    context);
        }
        catch (DllNotFoundException) { return null; }
        catch (EntryPointNotFoundException) { return null; }
        catch (BadImageFormatException) { return null; }
        catch (TypeLoadException) { return null; }
    }

    internal bool TryReadAvailable(out float pressure)
    {
        pressure = 0;
        if (_disposed) return false;
        try
        {
            if (_hasCursor)
            {
                var packets = new WintabCursorPacket[32];
                int count = WTPacketsGetCursor(_context, packets.Length, packets);
                if (count <= 0) return false;
                pressure = Normalize(packets[System.Math.Min(count, packets.Length) - 1].NormalPressure);
            }
            else
            {
                var packets = new WintabPacket[32];
                int count = WTPacketsGet(_context, packets.Length, packets);
                if (count <= 0) return false;
                pressure = Normalize(packets[System.Math.Min(count, packets.Length) - 1].NormalPressure);
            }
            return true;
        }
        catch (DllNotFoundException) { return false; }
        catch (EntryPointNotFoundException) { return false; }
    }

    internal bool TryHandleMessage(
        int message,
        IntPtr wParam,
        IntPtr lParam,
        out WintabPenSample sample)
    {
        sample = default;
        if (_disposed || message != _packetMessage || lParam != _context) return false;
        try
        {
            uint cursor = 0;
            uint buttons;
            int packetX;
            int packetY;
            uint normalPressure;
            if (_hasCursor)
            {
                if (!WTPacketCursor(_context, unchecked((uint)wParam.ToInt64()),
                    out WintabCursorPacket packet)) return false;
                cursor = packet.Cursor;
                buttons = packet.Buttons;
                packetX = packet.X;
                packetY = packet.Y;
                normalPressure = packet.NormalPressure;
            }
            else
            {
                if (!WTPacket(_context, unchecked((uint)wParam.ToInt64()),
                    out WintabPacket packet)) return false;
                buttons = packet.Buttons;
                packetX = packet.X;
                packetY = packet.Y;
                normalPressure = packet.NormalPressure;
            }
            float pressure = Normalize(normalPressure);
            // The driver's system context can report logical desktop pixels,
            // while WPF PointFromScreen expects the process's screen pixels.
            // Map the full packet output range. A few drivers return packet Y
            // mirrored from their own system cursor despite a positive Y extent;
            // compare the two orientations briefly, never use the cursor as ink.
            int screenX = MapAxis(
                packetX, _outputOriginX, _outputExtentX, _screenOriginX, _screenExtentX);
            int screenY = MapAxis(
                packetY, _outputOriginY, _outputExtentY, _screenOriginY, _screenExtentY);
            screenY = OrientYAxis(screenX, screenY);
            sample = new WintabPenSample(
                screenX,
                screenY,
                pressure,
                // Side-button bits must not start an ink stroke in mid-air.
                pressure > 0.0001f,
                _hasCursor && IsEraserCursor(cursor) ||
                // The first side switch is the pen's right-button equivalent.
                // Do not treat every non-tip bit as erase: another switch may
                // be configured for middle-click or navigation.
                (buttons & 0x2u) != 0);
            return true;
        }
        catch (DllNotFoundException) { return false; }
        catch (EntryPointNotFoundException) { return false; }
    }

    internal static int MapAxis(
        int packet, int outputOrigin, int outputExtent, int screenOrigin, int screenExtent)
    {
        if (outputExtent == 0 || screenExtent == 0) return packet;
        double mapped = screenOrigin +
            (packet - (double)outputOrigin) * screenExtent / outputExtent;
        return (int)System.Math.Clamp(System.Math.Round(mapped), int.MinValue, int.MaxValue);
    }

    internal static int MirrorAxis(int mapped, int screenOrigin, int screenExtent)
    {
        double reflected = screenOrigin + (double)screenExtent -
            (mapped - (double)screenOrigin);
        return (int)System.Math.Clamp(System.Math.Round(reflected), int.MinValue, int.MaxValue);
    }

    internal static bool? DetectMirroredYAxis(
        int mappedX, int mappedY, int mirroredY, int cursorX, int cursorY)
    {
        // Ignore a stale mouse cursor, e.g. when the tablet has not promoted
        // pen movement to Windows cursor input yet.
        if (System.Math.Abs((long)mappedX - cursorX) > 120) return null;
        long normalError = System.Math.Abs((long)mappedY - cursorY);
        long mirroredError = System.Math.Abs((long)mirroredY - cursorY);
        if (System.Math.Min(normalError, mirroredError) > 90 ||
            System.Math.Abs(normalError - mirroredError) < 70)
            return null;
        return mirroredError < normalError;
    }

    private int OrientYAxis(int screenX, int screenY)
    {
        if (_invertYAxis is bool locked)
            return locked ? MirrorAxis(screenY, _screenOriginY, _screenExtentY) : screenY;

        int mirroredY = MirrorAxis(screenY, _screenOriginY, _screenExtentY);
        if (!GetCursorPos(out ScreenPoint cursor)) return screenY;
        bool? suggested = DetectMirroredYAxis(
            screenX, screenY, mirroredY, cursor.X, cursor.Y);
        if (suggested is null) return screenY;

        if (_pendingYAxisOrientation == suggested)
            _pendingYAxisVotes++;
        else
        {
            _pendingYAxisOrientation = suggested;
            _pendingYAxisVotes = 1;
        }
        if (_pendingYAxisVotes >= 2) _invertYAxis = suggested;
        return suggested.Value ? mirroredY : screenY;
    }

    private float Normalize(uint pressure)
    {
        double range = _pressureMaximum - (double)_pressureMinimum;
        return (float)System.Math.Clamp((pressure - _pressureMinimum) / range, 0, 1);
    }

    private bool IsEraserCursor(uint cursor)
    {
        if (_eraserCursors.TryGetValue(cursor, out bool cached)) return cached;
        bool eraser = false;
        if (WTInfoUInt(WtiCursors + cursor, CsrType, out uint type) != 0)
            eraser = type == EraserCursorType;
        if (!eraser)
        {
            var name = new byte[128];
            if (WTInfoBytes(WtiCursors + cursor, CsrName, name) != 0)
                eraser = System.Text.Encoding.ASCII.GetString(name).Contains(
                    "eraser", StringComparison.OrdinalIgnoreCase);
        }
        _eraserCursors[cursor] = eraser;
        return eraser;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { WTClose(_context); }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    [DllImport("Wintab32.dll", EntryPoint = "WTInfoA")]
    private static extern uint WTInfoContext(uint category, uint index, out LogContext output);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out ScreenPoint point);

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenPoint
    {
        internal int X;
        internal int Y;
    }

    [DllImport("Wintab32.dll", EntryPoint = "WTInfoA")]
    private static extern uint WTInfoAxis(uint category, uint index, out Axis output);

    [DllImport("Wintab32.dll", EntryPoint = "WTInfoA")]
    private static extern uint WTInfoUInt(uint category, uint index, out uint output);

    [DllImport("Wintab32.dll", EntryPoint = "WTInfoA")]
    private static extern uint WTInfoBytes(uint category, uint index, [Out] byte[] output);

    [DllImport("Wintab32.dll", EntryPoint = "WTOpenA")]
    private static extern IntPtr WTOpenA(
        IntPtr windowHandle,
        ref LogContext context,
        [MarshalAs(UnmanagedType.Bool)] bool enable);

    [DllImport("Wintab32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTClose(IntPtr context);

    [DllImport("Wintab32.dll", EntryPoint = "WTPacket")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTPacket(
        IntPtr context,
        uint serial,
        out WintabPacket packet);

    [DllImport("Wintab32.dll", EntryPoint = "WTPacket")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTPacketCursor(
        IntPtr context,
        uint serial,
        out WintabCursorPacket packet);

    [DllImport("Wintab32.dll", EntryPoint = "WTPacketsGet")]
    private static extern int WTPacketsGet(
        IntPtr context,
        int maximumPackets,
        [Out] WintabPacket[] packets);

    [DllImport("Wintab32.dll", EntryPoint = "WTPacketsGet")]
    private static extern int WTPacketsGetCursor(
        IntPtr context,
        int maximumPackets,
        [Out] WintabCursorPacket[] packets);

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct WintabPacket
    {
        internal uint Buttons;
        internal int X;
        internal int Y;
        internal uint NormalPressure;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct WintabCursorPacket
    {
        internal uint Cursor;
        internal uint Buttons;
        internal int X;
        internal int Y;
        internal uint NormalPressure;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct Axis
    {
        internal int Minimum;
        internal int Maximum;
        internal uint Units;
        internal uint Resolution;
    }

    // LOGCONTEXTA is a 172-byte, 4-byte-packed Wintab structure. Five ulong
    // fields model its initial 40-byte ANSI name while keeping this type blittable.
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct LogContext
    {
        private ulong _name0;
        private ulong _name1;
        private ulong _name2;
        private ulong _name3;
        private ulong _name4;
        internal uint Options;
        internal uint Status;
        internal uint Locks;
        internal uint MessageBase;
        internal uint Device;
        internal uint PacketRate;
        internal uint PacketData;
        internal uint PacketMode;
        internal uint MoveMask;
        internal uint ButtonDownMask;
        internal uint ButtonUpMask;
        internal int InputOriginX;
        internal int InputOriginY;
        internal int InputOriginZ;
        internal int InputExtentX;
        internal int InputExtentY;
        internal int InputExtentZ;
        internal int OutputOriginX;
        internal int OutputOriginY;
        internal int OutputOriginZ;
        internal int OutputExtentX;
        internal int OutputExtentY;
        internal int OutputExtentZ;
        internal uint SensitivityX;
        internal uint SensitivityY;
        internal uint SensitivityZ;
        internal int SystemMode;
        internal int SystemOriginX;
        internal int SystemOriginY;
        internal int SystemExtentX;
        internal int SystemExtentY;
        internal uint SystemSensitivityX;
        internal uint SystemSensitivityY;
    }
}
