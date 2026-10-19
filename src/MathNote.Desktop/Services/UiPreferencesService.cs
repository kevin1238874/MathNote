using System.IO;
using System.Text.Json;

namespace MathNote.Desktop.Services;

public enum AppTheme
{
    Light,
    Dark,
    System,
    HighContrast
}

public sealed class UiPreferences
{
    public AppTheme Theme { get; set; } = AppTheme.System;
    public bool SidebarVisible { get; set; }
    public double SidebarWidth { get; set; } = 264;
    public double InspectorWidth { get; set; } = 380;
    public double MouseWheelSpeed { get; set; } = 1;
    public double PrecisionTouchpadSpeed { get; set; } = 1;
    public bool SmoothScrolling { get; set; } = true;
    public double ScrollSmoothing { get; set; } = 0.38;
    public bool ShowContextualGuidance { get; set; } = true;
    public double GuidanceDurationSeconds { get; set; } = 6;
    public bool ContextualToolbarEnabled { get; set; } = true;
    public double TextScale { get; set; } = 1;
    public double WindowWidth { get; set; } = 1180;
    public double WindowHeight { get; set; } = 720;
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public bool WindowMaximized { get; set; }

    public void Normalize()
    {
        if (!Enum.IsDefined(Theme)) Theme = AppTheme.System;
        SidebarWidth = System.Math.Clamp(SidebarWidth, 220, 420);
        InspectorWidth = System.Math.Clamp(InspectorWidth, 320, 620);
        MouseWheelSpeed = System.Math.Clamp(MouseWheelSpeed, 0.25, 3);
        PrecisionTouchpadSpeed = System.Math.Clamp(PrecisionTouchpadSpeed, 0.25, 3);
        ScrollSmoothing = System.Math.Clamp(ScrollSmoothing, 0.12, 0.75);
        GuidanceDurationSeconds = System.Math.Clamp(GuidanceDurationSeconds, 1, 30);
        TextScale = System.Math.Clamp(TextScale, 0.85, 1.5);
        WindowWidth = System.Math.Clamp(WindowWidth, 760, 7680);
        WindowHeight = System.Math.Clamp(WindowHeight, 560, 4320);
    }
}

public sealed class UiPreferencesService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static string PreferencesPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MathNote", "ui-settings.json");

    public UiPreferences Current { get; private set; } = new();

    public event EventHandler? Changed;

    public void Load()
    {
        try
        {
            if (File.Exists(PreferencesPath))
                Current = JsonSerializer.Deserialize<UiPreferences>(
                    File.ReadAllText(PreferencesPath), JsonOptions) ?? new UiPreferences();
        }
        catch
        {
            Current = new UiPreferences();
        }
        Current.Normalize();
    }

    public void Update(UiPreferences preferences, bool save = true)
    {
        preferences.Normalize();
        Current = preferences;
        if (save) Save();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Save()
    {
        try
        {
            string? directory = Path.GetDirectoryName(PreferencesPath);
            if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
            string temporary = PreferencesPath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(Current, JsonOptions));
            File.Move(temporary, PreferencesPath, true);
        }
        catch
        {
            // The current session still keeps the user's choices if persistence fails.
        }
    }
}
