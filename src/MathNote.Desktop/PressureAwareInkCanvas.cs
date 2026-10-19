using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Input.StylusPlugIns;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using MathNote.Ink;

namespace MathNote.Desktop;

public sealed class NativePenPressureEventArgs(
    double rawPressure,
    double mappedPressure,
    string source,
    bool beginsStroke,
    bool endsStroke) : EventArgs
{
    public double RawPressure { get; } = rawPressure;
    public double MappedPressure { get; } = mappedPressure;
    public string Source { get; } = source;
    public bool BeginsStroke { get; } = beginsStroke;
    public bool EndsStroke { get; } = endsStroke;
}

public sealed class NativePenEraserEventArgs(Point position, bool inkWasErased) : EventArgs
{
    public Point Position { get; } = position;
    public bool InkWasErased { get; } = inkWasErased;
}

/// <summary>
/// Uses native WM_POINTER pen packets before mouse promotion, avoiding both lost
/// pressure in WPF's legacy stack and duplicate-property crashes in its optional
/// pointer stack. The stylus plug-in remains as a fallback for WISP-only devices.
/// </summary>
public sealed class PressureAwareInkCanvas : InkCanvas
{
    private readonly PressureCurveStylusPlugIn _pressurePlugIn;
    private HwndSource? _source;
    private WintabPenContext? _wintab;
    private uint? _nativePointerId;
    private Stroke? _nativeStroke;
    private bool _nativeErasing;
    private bool _wintabDrawing;
    private bool _wintabErasing;
    private bool _legacyStylusEraser;
    private bool _directEraserActive;
    private InkCanvasEditingMode? _editingModeBeforeDirectErase;
    private bool _pressureEnabled;
    private InkPressureProfile _pressureProfile = InkPressureProfile.Balanced;
    private StylusPoint? _lastNativePoint;
    private double _lastNativeRawPressure;
    private double _lastNativeMappedPressure;
    private string _lastPressureSource = "Windows Pointer";
    private float _lastWintabPressure;
    private long _lastWintabPacketAt;
    private long _lastWintabContactAt;
    private int _lastLegacyPressureBits = BitConverter.SingleToInt32Bits(0.5f);
    private long _lastLegacyPressureAt;
    private readonly HashSet<int> _suppressedPalmDevices = [];

    public event EventHandler<NativePenPressureEventArgs>? NativePressureChanged;
    public event EventHandler<NativePenEraserEventArgs>? NativeEraserInput;

    public bool IsWintabPressureAvailable => _wintab is not null;
    public int WintabPressureLevels => _wintab?.PressureLevels ?? 0;
    public bool IsDirectEraserInputActive => _directEraserActive;
    public bool UsesDirectPenPipeline => _pressureEnabled;
    public long LastDirectPenInputAt { get; private set; }

    public PressureAwareInkCanvas()
    {
        _pressurePlugIn = new PressureCurveStylusPlugIn(CaptureLegacyPressure);
        DefaultStylusPointDescription = new StylusPointDescription(
        [
            new StylusPointPropertyInfo(StylusPointProperties.X),
            new StylusPointPropertyInfo(StylusPointProperties.Y),
            new StylusPointPropertyInfo(StylusPointProperties.NormalPressure)
        ]);
        int rendererIndex = StylusPlugIns.IndexOf(DynamicRenderer);
        if (rendererIndex >= 0)
            StylusPlugIns.Insert(rendererIndex, _pressurePlugIn);
        else
            StylusPlugIns.Add(_pressurePlugIn);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public void ConfigurePressure(bool enabled, InkPressureProfile profile)
    {
        if (_pressureEnabled && !enabled)
        {
            FinishNativeStroke();
            _legacyStylusEraser = false;
            EndDirectEraserInput();
        }
        _pressureEnabled = enabled;
        _pressureProfile = profile;
        _pressurePlugIn.Configure(enabled, profile);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var source = HwndSource.FromVisual(this) as HwndSource;
        if (ReferenceEquals(source, _source)) return;
        _source?.RemoveHook(WindowHook);
        _source = source;
        _source?.AddHook(WindowHook);
        _wintab?.Dispose();
        _wintab = _source is null ? null : WintabPenContext.TryOpen(_source.Handle);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _source?.RemoveHook(WindowHook);
        _wintab?.Dispose();
        _wintab = null;
        _source = null;
        _legacyStylusEraser = false;
        _suppressedPalmDevices.Clear();
        FinishNativeStroke();
        EndDirectEraserInput();
    }

    private IntPtr WindowHook(
        IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (_wintab?.TryHandleMessage(message, wParam, lParam, out WintabPenSample wintabSample) == true)
        {
            _lastWintabPressure = wintabSample.Pressure;
            _lastWintabPacketAt = Environment.TickCount64;
            try
            {
                HandleWintabSample(wintabSample);
            }
            catch (ArgumentException)
            {
                FinishNativeStroke();
            }
            catch (InvalidOperationException)
            {
                FinishNativeStroke();
            }
            return IntPtr.Zero;
        }

        if (message is not (NativeWindowsPen.WmPointerDown or NativeWindowsPen.WmPointerUpdate or
            NativeWindowsPen.WmPointerUp or NativeWindowsPen.WmPointerCaptureChanged))
            return IntPtr.Zero;

        uint pointerId = NativeWindowsPen.PointerId(wParam);
        if (message == NativeWindowsPen.WmPointerCaptureChanged)
        {
            if (_nativePointerId == pointerId) FinishNativeStroke();
            return IntPtr.Zero;
        }

        if (!NativeWindowsPen.IsPenPointer(pointerId)) return IntPtr.Zero;
        if (!_pressureEnabled)
        {
            HandleWpfOnlyPointerEraser(message, wParam);
            return IntPtr.Zero;
        }

        LastDirectPenInputAt = Environment.TickCount64;
        if (_nativePointerId is uint activePointer && pointerId != activePointer)
            return IntPtr.Zero;

        try
        {
            IReadOnlyList<NativePenSample> samples = NativeWindowsPen.GetSamples(
                pointerId, includeHistory: message == NativeWindowsPen.WmPointerUpdate);
            if (samples.Count == 0) return IntPtr.Zero;
            samples = ApplyPreferredPressure(samples);
            bool packetReportsEraser = samples.Any(sample => sample.IsEraser);
            bool explicitEraseMode = IsExplicitEraseMode();
            bool pointerEraser = packetReportsEraser ||
                _directEraserActive || explicitEraseMode;
            bool hasContact = samples.Any(sample => sample.InContact);

            // Arm the eraser while it is still hovering. Highlighter previews
            // are wide enough that even one WPF-rendered contact packet is
            // noticeable, so waiting for pointer-down is too late.
            if (!hasContact && _nativePointerId is null)
            {
                if (packetReportsEraser || explicitEraseMode)
                    BeginDirectEraserInput();
                else if (!_wintabErasing)
                    EndDirectEraserInput();
                return IntPtr.Zero;
            }

            // Wintab can arrive just before WM_POINTER on the same physical
            // contact. Do not blindly suppress the pointer packet: it carries
            // the inverted/eraser flag that several tablet drivers omit from
            // their Wintab packet. Let erasing pre-empt the Wintab ink stroke.
            if ((_wintabDrawing || _wintabErasing) && _nativePointerId is null)
            {
                if (pointerEraser)
                {
                    if (_wintabDrawing) CancelNativeInkStrokeForEraser();
                    BeginDirectEraserInput();
                    _wintabErasing = true;
                    EraseNativeSamples(samples);
                }
                handled = true;
                return IntPtr.Zero;
            }

            if (message == NativeWindowsPen.WmPointerDown)
            {
                NativePenSample downSample = samples[^1];
                Point location = ToCanvasPoint(downSample);
                if (!IsCanvasInputSurface(downSample, location)) return IntPtr.Zero;
                bool erase = pointerEraser;
                if (ActiveEditingMode != InkCanvasEditingMode.Ink && !erase) return IntPtr.Zero;
                _nativePointerId = pointerId;
                _nativeErasing = erase;
                if (erase)
                {
                    BeginDirectEraserInput();
                    EraseNativeSamples(samples);
                }
                else
                    BeginNativeStroke(samples);
                handled = true;
                return IntPtr.Zero;
            }

            if (_nativePointerId != pointerId) return IntPtr.Zero;
            // Once a contact has been identified as an eraser, keep it an
            // eraser until pointer-up. Several tablet drivers intermittently
            // omit the eraser flag from individual update packets; switching
            // back to ink for one such packet leaves a short ink fragment.
            bool eraseNow = pointerEraser || _nativeErasing;
            if (eraseNow && !_nativeErasing)
            {
                CancelNativeInkStrokeForEraser();
                _nativePointerId = pointerId;
                _nativeErasing = true;
                BeginDirectEraserInput();
            }
            if (_nativeErasing)
            {
                BeginDirectEraserInput();
                EraseNativeSamples(samples);
            }
            else
                AppendNativeSamples(samples, beginsStroke: false, endsStroke: false);
            handled = true;
            if (message == NativeWindowsPen.WmPointerUp)
            {
                if (!_nativeErasing && _lastNativePoint is not null)
                    NativePressureChanged?.Invoke(this, new NativePenPressureEventArgs(
                        _lastNativeRawPressure, _lastNativeMappedPressure,
                        _lastPressureSource, false, true));
                bool keepEraserArmed = packetReportsEraser || explicitEraseMode;
                FinishNativeStroke();
                if (keepEraserArmed) BeginDirectEraserInput();
            }
        }
        catch (InvalidOperationException)
        {
            FinishNativeStroke();
        }
        catch (ArgumentException)
        {
            FinishNativeStroke();
        }
        return IntPtr.Zero;
    }

    private void HandleWintabSample(WintabPenSample sample)
    {
        if (!_pressureEnabled)
        {
            HandleWpfOnlyWintabEraser(sample);
            return;
        }

        // When WM_POINTER is available it owns the stroke and merely borrows the
        // cached Wintab pressure. Mouse-emulating drivers have no pointer id, so
        // their Wintab packets must create the stroke themselves.
        if (_nativePointerId is not null) return;

        if (!sample.InContact)
        {
            if (_wintabDrawing || _wintabErasing) FinishWintabStroke();
            if (sample.IsEraser || IsExplicitEraseMode()) BeginDirectEraserInput();
            else EndDirectEraserInput();
            return;
        }

        var nativeSample = new NativePenSample(
            sample.ScreenX,
            sample.ScreenY,
            sample.Pressure,
            true,
            "Wintab",
            true,
            sample.IsEraser);
        Point location = ToCanvasPoint(nativeSample);
        if (!IsCanvasInputSurface(nativeSample, location))
        {
            if (_wintabDrawing || _wintabErasing) FinishWintabStroke();
            return;
        }
        LastDirectPenInputAt = Environment.TickCount64;
        _lastWintabContactAt = LastDirectPenInputAt;

        // Wintab cursor flags can flicker in exactly the same way as
        // WM_POINTER flags. Latch erasing for the lifetime of the contact.
        bool erase = _wintabErasing || _directEraserActive ||
            sample.IsEraser || IsExplicitEraseMode() ||
            _legacyStylusEraser ||
            Stylus.CurrentStylusDevice?.Inverted == true ||
            Mouse.RightButton == MouseButtonState.Pressed;
        if (erase)
        {
            if (_wintabDrawing) CancelNativeInkStrokeForEraser();
            BeginDirectEraserInput();
            _wintabErasing = true;
            EraseNativeSamples([nativeSample]);
            return;
        }
        if (_wintabErasing) _wintabErasing = false;
        if (ActiveEditingMode != InkCanvasEditingMode.Ink) return;

        if (!_wintabDrawing)
        {
            _wintabDrawing = true;
            BeginNativeStroke([nativeSample]);
        }
        else
        {
            AppendNativeSamples([nativeSample], beginsStroke: false, endsStroke: false);
        }
    }

    private void FinishWintabStroke()
    {
        _lastWintabContactAt = Environment.TickCount64;
        if (_wintabDrawing && _lastNativePoint is not null)
            NativePressureChanged?.Invoke(this, new NativePenPressureEventArgs(
                _lastNativeRawPressure,
                _lastNativeMappedPressure,
                "Wintab",
                false,
                true));
        FinishNativeStroke();
    }

    private void HandleWpfOnlyWintabEraser(WintabPenSample sample)
    {
        bool erase = sample.IsEraser || _directEraserActive || IsExplicitEraseMode();
        if (sample.InContact)
        {
            if (erase) BeginDirectEraserInput();
            else EndDirectEraserInput();
            return;
        }

        if (sample.IsEraser || IsExplicitEraseMode()) BeginDirectEraserInput();
        else EndDirectEraserInput();
    }

    private void HandleWpfOnlyPointerEraser(int message, IntPtr wParam)
    {
        if (message == NativeWindowsPen.WmPointerCaptureChanged)
        {
            EndDirectEraserInput();
            return;
        }

        try
        {
            uint pointerId = NativeWindowsPen.PointerId(wParam);
            IReadOnlyList<NativePenSample> samples = NativeWindowsPen.GetSamples(
                pointerId, includeHistory: message == NativeWindowsPen.WmPointerUpdate);
            if (samples.Count == 0) return;
            bool packetReportsEraser = samples.Any(sample => sample.IsEraser);
            bool hasContact = samples.Any(sample => sample.InContact);
            bool erase = packetReportsEraser || _directEraserActive || IsExplicitEraseMode();

            if (hasContact && erase)
                BeginDirectEraserInput();
            else if (!hasContact && (packetReportsEraser || IsExplicitEraseMode()))
                BeginDirectEraserInput();
            else if (!hasContact || message == NativeWindowsPen.WmPointerUp)
                EndDirectEraserInput();
        }
        catch (ArgumentException)
        {
            EndDirectEraserInput();
        }
        catch (InvalidOperationException)
        {
            EndDirectEraserInput();
        }
    }

    private bool IsWintabMousePromotion() =>
        _pressureEnabled && _wintab is not null &&
        (_wintabDrawing ||
         Environment.TickCount64 - _lastWintabContactAt <= 180);

    private bool IsEraseMode() =>
        ActiveEditingMode is InkCanvasEditingMode.EraseByStroke or
            InkCanvasEditingMode.EraseByPoint ||
        EditingMode is InkCanvasEditingMode.EraseByStroke or
            InkCanvasEditingMode.EraseByPoint;

    private bool IsExplicitEraseMode() =>
        _editingModeBeforeDirectErase is null && IsEraseMode();

    protected override void OnPreviewStylusDown(StylusDownEventArgs e)
    {
        if (!_pressureEnabled)
        {
            base.OnPreviewStylusDown(e);
            return;
        }
        _legacyStylusEraser |= e.StylusDevice.Inverted || IsEraseMode();
        if (_legacyStylusEraser || _directEraserActive) BeginDirectEraserInput();
        base.OnPreviewStylusDown(e);
    }

    protected override void OnPreviewStylusMove(StylusEventArgs e)
    {
        if (!_pressureEnabled)
        {
            base.OnPreviewStylusMove(e);
            return;
        }
        _legacyStylusEraser = e.StylusDevice.Inverted || IsEraseMode() ||
            _legacyStylusEraser;
        if (_legacyStylusEraser || _directEraserActive) BeginDirectEraserInput();
        base.OnPreviewStylusMove(e);
    }

    protected override void OnPreviewStylusUp(StylusEventArgs e)
    {
        if (!_pressureEnabled)
        {
            base.OnPreviewStylusUp(e);
            return;
        }
        bool erasing = _legacyStylusEraser || _directEraserActive ||
            e.StylusDevice.Inverted || IsEraseMode();
        if (erasing) BeginDirectEraserInput();
        base.OnPreviewStylusUp(e);
        _legacyStylusEraser = false;
        _wintabErasing = false;
        EndDirectEraserInput();
    }

    protected override void OnPreviewStylusButtonDown(StylusButtonEventArgs e)
    {
        if (!_pressureEnabled)
        {
            base.OnPreviewStylusButtonDown(e);
            return;
        }
        string name = e.StylusButton.Name ?? string.Empty;
        if (name.Contains("barrel", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("secondary", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("eraser", StringComparison.OrdinalIgnoreCase))
        {
            _legacyStylusEraser = true;
            BeginDirectEraserInput();
        }
        base.OnPreviewStylusButtonDown(e);
    }

    protected override void OnPreviewStylusButtonUp(StylusButtonEventArgs e)
    {
        if (!_pressureEnabled)
        {
            base.OnPreviewStylusButtonUp(e);
            return;
        }
        base.OnPreviewStylusButtonUp(e);
        _legacyStylusEraser = e.StylusDevice.Inverted;
        if (!_legacyStylusEraser && !_nativeErasing && !_wintabErasing)
            EndDirectEraserInput();
    }

    protected override void OnPreviewTouchDown(TouchEventArgs e)
    {
        // A palm is commonly promoted as touch while the pen is hovering or in
        // contact. Suppress that contact near recent native pen packets without
        // changing the pen/pressure pipeline or disabling ordinary touch input.
        Rect contact = e.GetTouchPoint(this).Bounds;
        bool probablePalm = contact.Width >= 24 || contact.Height >= 24;
        if (probablePalm && Environment.TickCount64 - LastDirectPenInputAt <= 900)
        {
            _suppressedPalmDevices.Add(e.TouchDevice.Id);
            e.Handled = true;
            return;
        }
        base.OnPreviewTouchDown(e);
    }

    protected override void OnPreviewTouchMove(TouchEventArgs e)
    {
        if (_suppressedPalmDevices.Contains(e.TouchDevice.Id))
        {
            e.Handled = true;
            return;
        }
        base.OnPreviewTouchMove(e);
    }

    protected override void OnPreviewTouchUp(TouchEventArgs e)
    {
        if (_suppressedPalmDevices.Remove(e.TouchDevice.Id))
        {
            e.Handled = true;
            return;
        }
        base.OnPreviewTouchUp(e);
    }

    private void BeginDirectEraserInput()
    {
        if (_directEraserActive) return;
        _directEraserActive = true;

        // v0.6.1 delegated erasing to InkCanvas. Keep that stable path: native
        // input only identifies the eraser early, then WPF performs the erase.
        if (EditingMode == InkCanvasEditingMode.Ink)
        {
            _editingModeBeforeDirectErase = EditingMode;
            EditingMode = InkCanvasEditingMode.EraseByStroke;
        }
    }

    private void EndDirectEraserInput()
    {
        if (!_directEraserActive) return;
        if (_editingModeBeforeDirectErase is InkCanvasEditingMode previous &&
            EditingMode == InkCanvasEditingMode.EraseByStroke)
            EditingMode = previous;
        _editingModeBeforeDirectErase = null;
        _directEraserActive = false;
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && IsWintabMousePromotion())
        {
            e.Handled = true;
            return;
        }
        base.OnPreviewMouseDown(e);
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && IsWintabMousePromotion())
        {
            e.Handled = true;
            return;
        }
        base.OnPreviewMouseMove(e);
    }

    protected override void OnPreviewMouseUp(MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && IsWintabMousePromotion())
        {
            if (_wintabDrawing || _wintabErasing) FinishWintabStroke();
            e.Handled = true;
            return;
        }
        base.OnPreviewMouseUp(e);
    }

    private void BeginNativeStroke(IReadOnlyList<NativePenSample> samples)
    {
        int firstContactIndex = -1;
        for (int index = 0; index < samples.Count; index++)
        {
            if (!samples[index].InContact) continue;
            firstContactIndex = index;
            break;
        }
        if (firstContactIndex < 0) return;

        NativePenSample firstSample = samples[firstContactIndex];
        Point firstLocation = ToCanvasPoint(firstSample);
        float firstMappedPressure = _pressureEnabled
            ? InkPressureCurve.Map(firstSample.Pressure, _pressureProfile)
            : firstSample.Pressure;
        var firstPoint = new StylusPoint(
            firstLocation.X,
            firstLocation.Y,
            firstMappedPressure);
        var points = new StylusPointCollection { firstPoint };
        DrawingAttributes attributes = DefaultDrawingAttributes.Clone();
        ApplyNativeTilt(attributes, firstSample);
        _nativeStroke = new Stroke(points, attributes);
        _nativeStroke.DrawingAttributes.IgnorePressure = !_pressureEnabled;
        _lastNativePoint = firstPoint;
        _lastNativeRawPressure = firstSample.Pressure;
        _lastNativeMappedPressure = firstMappedPressure;
        _lastPressureSource = firstSample.PressureSource;
        Strokes.Add(_nativeStroke);
        NativePressureChanged?.Invoke(this, new NativePenPressureEventArgs(
            firstSample.Pressure,
            firstMappedPressure,
            firstSample.PressureSource,
            true,
            false));

        for (int index = firstContactIndex + 1; index < samples.Count; index++)
            AppendNativeSamples([samples[index]], beginsStroke: false, endsStroke: false);
    }

    private static void ApplyNativeTilt(DrawingAttributes attributes, NativePenSample sample)
    {
        double magnitude = System.Math.Clamp(
            System.Math.Sqrt(sample.TiltX * sample.TiltX + sample.TiltY * sample.TiltY) / 90d, 0, 1);
        if (magnitude < 0.12) return;

        // Keep pressure mapping untouched; tilt only changes the physical nib
        // shape slightly, which avoids pressure regressions on non-tilt pens.
        attributes.StylusTip = StylusTip.Ellipse;
        attributes.Height = System.Math.Max(0.5, attributes.Height * (1 - 0.18 * magnitude));
        var transform = System.Windows.Media.Matrix.Identity;
        transform.Rotate(System.Math.Atan2(sample.TiltY, sample.TiltX) * 180 / System.Math.PI);
        attributes.StylusTipTransform = transform;
    }

    private void AppendNativeSamples(
        IReadOnlyList<NativePenSample> samples,
        bool beginsStroke,
        bool endsStroke)
    {
        if (_nativeStroke is null) return;
        bool firstAdded = true;
        foreach (NativePenSample sample in samples)
        {
            if (!sample.InContact) continue;
            Point location = ToCanvasPoint(sample);
            float mapped = _pressureEnabled
                ? InkPressureCurve.Map(sample.Pressure, _pressureProfile)
                : sample.Pressure;
            var point = new StylusPoint(location.X, location.Y, mapped);
            if (_lastNativePoint is StylusPoint previous &&
                System.Math.Abs(previous.X - point.X) < 0.01 &&
                System.Math.Abs(previous.Y - point.Y) < 0.01 &&
                System.Math.Abs(previous.PressureFactor - point.PressureFactor) < 0.001)
                continue;
            _nativeStroke.StylusPoints.Add(point);
            _lastNativePoint = point;
            _lastNativeRawPressure = sample.Pressure;
            _lastNativeMappedPressure = mapped;
            _lastPressureSource = sample.PressureSource;
            NativePressureChanged?.Invoke(this, new NativePenPressureEventArgs(
                sample.Pressure, mapped, sample.PressureSource,
                beginsStroke && firstAdded, endsStroke));
            firstAdded = false;
        }
    }

    private void EraseNativeSamples(IReadOnlyList<NativePenSample> samples)
    {
        foreach (NativePenSample sample in samples.Where(sample => sample.InContact))
        {
            Point location = ToCanvasPoint(sample);
            StrokeCollection hits = Strokes.HitTest(location, 12);
            bool erased = hits.Count > 0;
            if (erased) Strokes.Remove(hits);
            NativeEraserInput?.Invoke(this, new NativePenEraserEventArgs(location, erased));
        }
    }

    private Point ToCanvasPoint(NativePenSample sample) =>
        PointFromScreen(new Point(sample.ScreenX, sample.ScreenY));

    private IReadOnlyList<NativePenSample> ApplyPreferredPressure(
        IReadOnlyList<NativePenSample> samples)
    {
        if (samples.Any(sample => sample.PressureSource == "Raw HID pressure"))
            return samples;

        if (_wintab?.TryReadAvailable(out float pressure) == true)
        {
            _lastWintabPressure = pressure;
            _lastWintabPacketAt = Environment.TickCount64;
        }

        bool wintabIsFresh = _wintab is not null &&
            Environment.TickCount64 - _lastWintabPacketAt <= 300;
        if (!wintabIsFresh)
        {
            long legacyAge = Environment.TickCount64 -
                Interlocked.Read(ref _lastLegacyPressureAt);
            if (legacyAge is < 0 or > 300) return samples;
            float legacyPressure = BitConverter.Int32BitsToSingle(
                Volatile.Read(ref _lastLegacyPressureBits));
            return ReplacePressure(samples, legacyPressure, "WPF stylus pressure");
        }

        return ReplacePressure(samples, _lastWintabPressure, "Wintab");
    }

    private static IReadOnlyList<NativePenSample> ReplacePressure(
        IReadOnlyList<NativePenSample> samples,
        float pressure,
        string source)
    {
        var preferred = new NativePenSample[samples.Count];
        for (int index = 0; index < samples.Count; index++)
        {
            NativePenSample sample = samples[index];
            preferred[index] = sample.InContact
                ? sample with
                {
                    Pressure = pressure,
                    PressureReported = true,
                    PressureSource = source
                }
                : sample;
        }
        return preferred;
    }

    private void CaptureLegacyPressure(float pressure)
    {
        Volatile.Write(
            ref _lastLegacyPressureBits,
            BitConverter.SingleToInt32Bits(System.Math.Clamp(pressure, 0, 1)));
        Interlocked.Exchange(ref _lastLegacyPressureAt, Environment.TickCount64);
    }

    private bool ContainsPoint(Point point) =>
        IsVisible && IsEnabled && point.X >= 0 && point.Y >= 0 &&
        point.X <= ActualWidth && point.Y <= ActualHeight;

    private bool IsCanvasInputSurface(NativePenSample sample, Point canvasPoint)
    {
        if (!ContainsPoint(canvasPoint)) return false;

        // Some Wintab system contexts report a Y coordinate offset by the
        // window chrome. That made controls directly above the sheet look as if
        // they were inside the canvas, while controls beside the sheet worked.
        // When the Windows cursor closely tracks this packet, use WPF's actual
        // topmost hit target as a veto. This preserves native pressure on Board
        // and yields every toolbar/overlay button back to normal stylus routing.
        if (!GetCursorPos(out ScreenPoint cursor) ||
            System.Math.Abs((long)cursor.X - sample.ScreenX) > 160 ||
            System.Math.Abs((long)cursor.Y - sample.ScreenY) > 280)
            return true;

        Window? window = Window.GetWindow(this);
        if (window is null) return true;
        Point cursorInWindow = window.PointFromScreen(new Point(cursor.X, cursor.Y));
        if (window.InputHitTest(cursorInWindow) is not DependencyObject hit) return true;
        return IsSelfOrDescendant(hit);
    }

    private bool IsSelfOrDescendant(DependencyObject current)
    {
        while (current is not null)
        {
            if (ReferenceEquals(current, this)) return true;
            current = current is System.Windows.Media.Visual or
                System.Windows.Media.Media3D.Visual3D
                ? System.Windows.Media.VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }
        return false;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out ScreenPoint point);

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenPoint
    {
        internal int X;
        internal int Y;
    }

    private void FinishNativeStroke()
    {
        Stroke? completedStroke = _nativeStroke;
        _nativePointerId = null;
        _nativeStroke = null;
        _nativeErasing = false;
        _wintabDrawing = false;
        _wintabErasing = false;
        _lastNativePoint = null;
        _lastNativeRawPressure = 0;
        _lastNativeMappedPressure = 0;
        _lastPressureSource = "Windows Pointer";
        EndDirectEraserInput();
        if (completedStroke is not null && completedStroke.StylusPoints.Count > 0)
            OnStrokeCollected(new InkCanvasStrokeCollectedEventArgs(completedStroke));
    }

    private void CancelNativeInkStrokeForEraser()
    {
        Stroke? canceledStroke = _nativeStroke;
        _nativeStroke = null;
        _wintabDrawing = false;
        _lastNativePoint = null;
        _lastNativeRawPressure = 0;
        _lastNativeMappedPressure = 0;
        _lastPressureSource = "Windows Pointer";
        if (canceledStroke is not null && Strokes.Contains(canceledStroke))
            Strokes.Remove(canceledStroke);
    }

    private sealed class PressureCurveStylusPlugIn : StylusPlugIn
    {
        private readonly Action<float> _captureRawPressure;
        private volatile bool _enabled;
        private volatile int _profile = (int)InkPressureProfile.Balanced;

        internal PressureCurveStylusPlugIn(Action<float> captureRawPressure) =>
            _captureRawPressure = captureRawPressure;

        public void Configure(bool enabled, InkPressureProfile profile)
        {
            _profile = (int)profile;
            _enabled = enabled;
        }

        protected override void OnStylusDown(RawStylusInput rawStylusInput)
        {
            base.OnStylusDown(rawStylusInput);
            ApplyPressureCurve(rawStylusInput);
        }

        protected override void OnStylusMove(RawStylusInput rawStylusInput)
        {
            base.OnStylusMove(rawStylusInput);
            ApplyPressureCurve(rawStylusInput);
        }

        protected override void OnStylusUp(RawStylusInput rawStylusInput)
        {
            base.OnStylusUp(rawStylusInput);
            ApplyPressureCurve(rawStylusInput);
        }

        private void ApplyPressureCurve(RawStylusInput input)
        {
            if (!_enabled) return;
            try
            {
                StylusPointCollection points = input.GetStylusPoints();
                var profile = (InkPressureProfile)_profile;
                for (int index = 0; index < points.Count; index++)
                {
                    StylusPoint point = points[index];
                    _captureRawPressure(point.PressureFactor);
                    point.PressureFactor = InkPressureCurve.Map(point.PressureFactor, profile);
                    points[index] = point;
                }
                input.SetStylusPoints(points);
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
        }
    }
}
