using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace MathNote.Desktop.Services;

public sealed class ThemeService : IDisposable
{
    private static readonly Uri LightThemeUri = new("Themes/LightTheme.xaml", UriKind.Relative);
    private static readonly Uri DarkThemeUri = new("Themes/DarkTheme.xaml", UriKind.Relative);
    private static readonly Uri HighContrastThemeUri = new("Themes/HighContrastTheme.xaml", UriKind.Relative);
    private bool _disposed;

    public AppTheme CurrentTheme { get; private set; } = AppTheme.System;
    public AppTheme EffectiveTheme { get; private set; } = AppTheme.Light;

    public event EventHandler<AppTheme>? ThemeChanged;

    public ThemeService()
    {
        SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
    }

    public void SetTheme(AppTheme theme)
    {
        CurrentTheme = theme;
        ApplySystemTheme();
    }

    public void ApplySystemTheme()
    {
        AppTheme effective = SystemParameters.HighContrast
            ? AppTheme.HighContrast
            : CurrentTheme switch
            {
                AppTheme.HighContrast => AppTheme.HighContrast,
                AppTheme.System => SystemUsesLightTheme() ? AppTheme.Light : AppTheme.Dark,
                _ => CurrentTheme
            };

        Uri source = effective switch
        {
            AppTheme.Dark => DarkThemeUri,
            AppTheme.HighContrast => HighContrastThemeUri,
            _ => LightThemeUri
        };
        ResourceDictionary resources = System.Windows.Application.Current.Resources;
        ResourceDictionary? existing = resources.MergedDictionaries.FirstOrDefault(dictionary =>
            dictionary.Source is { } uri && IsThemeDictionary(uri));
        var replacement = new ResourceDictionary { Source = source };
        if (existing is null)
            resources.MergedDictionaries.Add(replacement);
        else
        {
            int index = resources.MergedDictionaries.IndexOf(existing);
            resources.MergedDictionaries[index] = replacement;
        }

        EffectiveTheme = effective;
        foreach (Window window in System.Windows.Application.Current.Windows)
            ApplyWindowBackdrop(window);
        ThemeChanged?.Invoke(this, effective);
    }

    public void ApplyWindowBackdrop(Window window)
    {
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        int dark = EffectiveTheme == AppTheme.Dark ? 1 : 0;
        int backdrop = EffectiveTheme == AppTheme.HighContrast ? 1 : 2;
        _ = DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
        _ = DwmSetWindowAttribute(handle, 38, ref backdrop, sizeof(int));
    }

    private void OnSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(ApplySystemTheme);
    }

    private static bool IsThemeDictionary(Uri source)
    {
        string path = source.OriginalString.Replace('\\', '/');
        return path.EndsWith("LightTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
               path.EndsWith("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
               path.EndsWith("HighContrastTheme.xaml", StringComparison.OrdinalIgnoreCase);
    }

    private static bool SystemUsesLightTheme()
    {
        try
        {
            object? value = Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1);
            return Convert.ToInt32(value) != 0;
        }
        catch { return true; }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd, int attribute, ref int value, int size);
}
