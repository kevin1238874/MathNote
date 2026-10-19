using System.Windows;
using System.Windows.Controls;
using MathNote.Desktop.Services;

namespace MathNote.Desktop;

public partial class SettingsWindow : Window
{
    private bool _loading;

    public UiPreferences Result { get; private set; }

    public event EventHandler<UiPreferences>? PreviewChanged;

    public SettingsWindow(UiPreferences source)
    {
        Result = Copy(source);
        InitializeComponent();
        LoadControls(Result);
    }

    private static UiPreferences Copy(UiPreferences source) => new()
    {
        Theme = source.Theme,
        SidebarVisible = source.SidebarVisible,
        SidebarWidth = source.SidebarWidth,
        InspectorWidth = source.InspectorWidth,
        MouseWheelSpeed = source.MouseWheelSpeed,
        PrecisionTouchpadSpeed = source.PrecisionTouchpadSpeed,
        SmoothScrolling = source.SmoothScrolling,
        ScrollSmoothing = source.ScrollSmoothing,
        ShowContextualGuidance = source.ShowContextualGuidance,
        GuidanceDurationSeconds = source.GuidanceDurationSeconds,
        ContextualToolbarEnabled = source.ContextualToolbarEnabled,
        TextScale = source.TextScale,
        WindowWidth = source.WindowWidth,
        WindowHeight = source.WindowHeight,
        WindowLeft = source.WindowLeft,
        WindowTop = source.WindowTop,
        WindowMaximized = source.WindowMaximized
    };

    private void LoadControls(UiPreferences preferences)
    {
        _loading = true;
        ThemeCombo.SelectedItem = ThemeCombo.Items.Cast<ComboBoxItem>()
            .First(item => string.Equals(item.Tag?.ToString(), preferences.Theme.ToString(), StringComparison.Ordinal));
        TextScaleSlider.Value = preferences.TextScale * 100;
        SidebarCheck.IsChecked = preferences.SidebarVisible;
        SidebarWidthSlider.Value = preferences.SidebarWidth;
        InspectorWidthSlider.Value = preferences.InspectorWidth;
        ContextBarCheck.IsChecked = preferences.ContextualToolbarEnabled;
        MouseSpeedSlider.Value = preferences.MouseWheelSpeed * 100;
        TouchpadSpeedSlider.Value = preferences.PrecisionTouchpadSpeed * 100;
        SmoothScrollCheck.IsChecked = preferences.SmoothScrolling;
        SmoothingSlider.Value = preferences.ScrollSmoothing * 100;
        GuidanceCheck.IsChecked = preferences.ShowContextualGuidance;
        GuidanceDurationSlider.Value = preferences.GuidanceDurationSeconds;
        _loading = false;
        RefreshValueLabels();
    }

    private void ReadControls()
    {
        if (ThemeCombo.SelectedItem is ComboBoxItem item &&
            Enum.TryParse(item.Tag?.ToString(), out AppTheme theme)) Result.Theme = theme;
        Result.TextScale = TextScaleSlider.Value / 100;
        Result.SidebarVisible = SidebarCheck.IsChecked == true;
        Result.SidebarWidth = SidebarWidthSlider.Value;
        Result.InspectorWidth = InspectorWidthSlider.Value;
        Result.ContextualToolbarEnabled = ContextBarCheck.IsChecked == true;
        Result.MouseWheelSpeed = MouseSpeedSlider.Value / 100;
        Result.PrecisionTouchpadSpeed = TouchpadSpeedSlider.Value / 100;
        Result.SmoothScrolling = SmoothScrollCheck.IsChecked == true;
        Result.ScrollSmoothing = SmoothingSlider.Value / 100;
        Result.ShowContextualGuidance = GuidanceCheck.IsChecked == true;
        Result.GuidanceDurationSeconds = GuidanceDurationSlider.Value;
        Result.Normalize();
    }

    private void Setting_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading || !IsLoaded) return;
        ReadControls();
        RefreshValueLabels();
        PreviewChanged?.Invoke(this, Copy(Result));
    }

    private void RefreshValueLabels()
    {
        TextScaleValue.Text = $"{TextScaleSlider.Value:0}%";
        SidebarWidthValue.Text = $"{SidebarWidthSlider.Value:0}px";
        InspectorWidthValue.Text = $"{InspectorWidthSlider.Value:0}px";
        MouseSpeedValue.Text = $"{MouseSpeedSlider.Value:0}%";
        TouchpadSpeedValue.Text = $"{TouchpadSpeedSlider.Value:0}%";
        SmoothingValue.Text = $"{SmoothingSlider.Value:0}%";
        GuidanceDurationValue.Text = $"{GuidanceDurationSlider.Value:0}s";
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        var defaults = new UiPreferences
        {
            WindowWidth = Result.WindowWidth,
            WindowHeight = Result.WindowHeight,
            WindowLeft = Result.WindowLeft,
            WindowTop = Result.WindowTop,
            WindowMaximized = Result.WindowMaximized
        };
        Result = defaults;
        LoadControls(defaults);
        PreviewChanged?.Invoke(this, Copy(Result));
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ReadControls();
        DialogResult = true;
    }

    private void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)System.Windows.Application.Current;
        var window = new UpdateWindow(app.UpdateService, app.UpdateConfigurationMessage)
        {
            Owner = this
        };
        window.ShowDialog();
    }
}
