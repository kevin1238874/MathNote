using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using MathNote.Desktop.Services;

namespace MathNote.Desktop;

public partial class MainWindow
{
    private UiPreferences _uiPreferences = new();
    private bool _sidebarHiddenByResponsiveLayout;

    private UiPreferencesService UiPreferencesService =>
        ((App)System.Windows.Application.Current).UiPreferences;

    private ThemeService ThemeService =>
        ((App)System.Windows.Application.Current).ThemeService;

    private void InitializePhase9Experience()
    {
        _uiPreferences = CloneUiPreferences(UiPreferencesService.Current);
        RestoreWindowPlacement();
        ApplyUiPreferences(_uiPreferences);
        ThemeService.ThemeChanged += ThemeService_ThemeChanged;
    }

    private void ThemeService_ThemeChanged(object? sender, AppTheme e)
    {
        ThemeService.ApplyWindowBackdrop(this);
        if (_document is not null) RenderNotebook();
    }

    private void ApplyUiPreferences(UiPreferences preferences)
    {
        preferences.Normalize();
        _uiPreferences = CloneUiPreferences(preferences);
        ThemeService.SetTheme(preferences.Theme);
        FontSize = 13 * preferences.TextScale;
        _toolHintTimer.Interval = TimeSpan.FromSeconds(preferences.GuidanceDurationSeconds);
        PropertiesPanel.Width = preferences.InspectorWidth;
        GraphEditorPanel.Width = preferences.InspectorWidth;
        MathLabPanel.Width = preferences.InspectorWidth;
        _sidebarVisible = preferences.SidebarVisible;
        ApplySidebarLayout();
        if (!preferences.ShowContextualGuidance)
        {
            _toolHintTimer.Stop();
            ToolHint.Visibility = Visibility.Collapsed;
        }
        UpdateResponsiveLayout();
        UpdateContextualFloatingBar();
    }

    private void RestoreWindowPlacement()
    {
        var virtualScreen = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);
        Width = System.Math.Min(_uiPreferences.WindowWidth, virtualScreen.Width);
        Height = System.Math.Min(_uiPreferences.WindowHeight, virtualScreen.Height);
        if (_uiPreferences.WindowLeft is double left && _uiPreferences.WindowTop is double top &&
            left + 120 >= virtualScreen.Left && left < virtualScreen.Right - 120 &&
            top + 80 >= virtualScreen.Top && top < virtualScreen.Bottom - 80)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = System.Math.Clamp(left, virtualScreen.Left,
                virtualScreen.Right - System.Math.Min(Width, 120));
            Top = System.Math.Clamp(top, virtualScreen.Top,
                virtualScreen.Bottom - System.Math.Min(Height, 80));
        }
        if (_uiPreferences.WindowMaximized)
            Loaded += (_, _) => WindowState = WindowState.Maximized;
    }

    private void PersistWindowPreferences()
    {
        Rect bounds = RestoreBounds;
        if (bounds.Width >= MinWidth && bounds.Height >= MinHeight)
        {
            _uiPreferences.WindowWidth = bounds.Width;
            _uiPreferences.WindowHeight = bounds.Height;
            _uiPreferences.WindowLeft = bounds.Left;
            _uiPreferences.WindowTop = bounds.Top;
        }
        _uiPreferences.WindowMaximized = WindowState == WindowState.Maximized;
        _uiPreferences.SidebarVisible = _sidebarVisible;
        _uiPreferences.SidebarWidth = System.Math.Clamp(
            SidebarColumn.ActualWidth > 1 ? SidebarColumn.ActualWidth : _uiPreferences.SidebarWidth, 220, 420);
        _uiPreferences.InspectorWidth = PropertiesPanel.Width;
        UiPreferencesService.Update(CloneUiPreferences(_uiPreferences));
    }

    private static UiPreferences CloneUiPreferences(UiPreferences source) => new()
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

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        UiPreferences original = CloneUiPreferences(_uiPreferences);
        var dialog = new SettingsWindow(original) { Owner = this };
        dialog.PreviewChanged += (_, preview) => ApplyUiPreferences(preview);
        if (dialog.ShowDialog() == true)
        {
            ApplyUiPreferences(dialog.Result);
            UiPreferencesService.Update(CloneUiPreferences(_uiPreferences));
            _viewModel.StatusText = "Settings saved";
        }
        else
        {
            ApplyUiPreferences(original);
        }
    }

    private void ApplySidebarLayout()
    {
        bool show = _sidebarVisible && !_sidebarHiddenByResponsiveLayout;
        SidebarColumn.Width = show ? new GridLength(_uiPreferences.SidebarWidth) : new GridLength(0);
        SidebarSplitterColumn.Width = show ? new GridLength(5) : new GridLength(0);
        SidebarSplitter.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SidebarSplitter_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (SidebarColumn.ActualWidth <= 1) return;
        _uiPreferences.SidebarWidth = System.Math.Clamp(SidebarColumn.ActualWidth, 220, 420);
        SidebarColumn.Width = new GridLength(_uiPreferences.SidebarWidth);
        UiPreferencesService.Update(CloneUiPreferences(_uiPreferences));
    }

    private void InspectorResize_DragDelta(object sender, DragDeltaEventArgs e)
    {
        double width = System.Math.Clamp(_uiPreferences.InspectorWidth - e.HorizontalChange, 320,
            System.Math.Max(320, ActualWidth - 120));
        _uiPreferences.InspectorWidth = width;
        PropertiesPanel.Width = width;
        GraphEditorPanel.Width = width;
        MathLabPanel.Width = width;
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateResponsiveLayout();

    private void Window_DpiChanged(object sender, DpiChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            UpdateLayout();
            UpdateBoardScrollExtent();
            UpdateContextualFloatingBar();
        });
    }

    private void UpdateResponsiveLayout()
    {
        if (!IsInitialized || SidebarColumn is null) return;
        bool shouldHideSidebar = ActualWidth < 900 && _sidebarVisible;
        if (shouldHideSidebar != _sidebarHiddenByResponsiveLayout)
        {
            _sidebarHiddenByResponsiveLayout = shouldHideSidebar;
            ApplySidebarLayout();
        }

        double maximumInspector = System.Math.Max(320, ActualWidth - 120);
        double inspectorWidth = System.Math.Min(_uiPreferences.InspectorWidth, maximumInspector);
        PropertiesPanel.Width = inspectorWidth;
        GraphEditorPanel.Width = inspectorWidth;
        MathLabPanel.Width = inspectorWidth;
    }

    private bool HandlePhase9Shortcut(KeyEventArgs e)
    {
        if (e.Key == Key.F6)
        {
            FocusNextWorkspaceRegion((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift);
            return true;
        }
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control) return false;
        if (e.Key == Key.B)
        {
            ToggleSidebar();
            return true;
        }
        if (e.Key == Key.I)
        {
            if (SelectionCount > 0) ShowPropertiesPanel();
            else _viewModel.StatusText = "Select a geometry object to open its inspector";
            return true;
        }
        if (e.Key == Key.OemComma)
        {
            Settings_Click(this, new RoutedEventArgs());
            return true;
        }
        return false;
    }

    private void FocusNextWorkspaceRegion(bool backwards)
    {
        var regions = new List<UIElement>();
        bool sidebarShown = SidebarColumn.ActualWidth > 1;
        if (sidebarShown) regions.Add(NoteSearchBox);
        regions.Add(MoveGroupButton);
        regions.Add(Board);
        if (PropertiesPanel.Visibility == Visibility.Visible) regions.Add(PropertyNameBox);
        else if (GraphEditorPanel.Visibility == Visibility.Visible) regions.Add(GraphExpressionBox);
        else if (MathLabPanel.Visibility == Visibility.Visible) regions.Add(MathLabTabs);

        int current = regions.FindIndex(region => region.IsKeyboardFocusWithin);
        int offset = backwards ? -1 : 1;
        int next = current < 0 ? (backwards ? regions.Count - 1 : 0) : (current + offset + regions.Count) % regions.Count;
        regions[next].Focus();
        if (regions[next] is System.Windows.Controls.TextBox textBox) textBox.SelectAll();
        _viewModel.StatusText = next switch
        {
            0 when sidebarShown => "Notebook navigation",
            _ when ReferenceEquals(regions[next], MoveGroupButton) => "Authoring toolbar",
            _ when ReferenceEquals(regions[next], Board) => "Notebook canvas",
            _ => "Object inspector"
        };
    }

    private void ToggleSidebar()
    {
        _sidebarVisible = !_sidebarVisible;
        _sidebarHiddenByResponsiveLayout = false;
        _uiPreferences.SidebarVisible = _sidebarVisible;
        ApplySidebarLayout();
        UiPreferencesService.Update(CloneUiPreferences(_uiPreferences));
    }
}
