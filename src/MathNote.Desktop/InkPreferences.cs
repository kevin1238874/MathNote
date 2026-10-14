using System.IO;
using System.Text.Json;
using System.Windows.Media;
using MathNote.Ink;

namespace MathNote.Desktop;

public partial class MainWindow
{
    private static readonly string InkPreferencePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MathNote", "ink-settings.json");

    private sealed class InkPreferences
    {
        public string PenColor { get; set; } = "#1F2937";
        public double PenWidth { get; set; } = 2.8;
        public bool PressureEnabled { get; set; } = true;
        public InkPressureProfile PressureProfile { get; set; } = InkPressureProfile.Balanced;
        public string HighlighterColor { get; set; } = "#FACC15";
        public double HighlighterWidth { get; set; } = 16;
    }

    private void LoadInkPreferences()
    {
        try
        {
            if (!File.Exists(InkPreferencePath)) return;
            var preferences = JsonSerializer.Deserialize<InkPreferences>(File.ReadAllText(InkPreferencePath));
            if (preferences is null) return;
            _penColor = (Color)ColorConverter.ConvertFromString(preferences.PenColor);
            _penWidth = System.Math.Clamp(preferences.PenWidth, 1, 12);
            _penPressureEnabled = preferences.PressureEnabled;
            _penPressureProfile = Enum.IsDefined(preferences.PressureProfile)
                ? preferences.PressureProfile : InkPressureProfile.Balanced;
            _highlighterColor = NormalizeHighlighterColor(
                (Color)ColorConverter.ConvertFromString(preferences.HighlighterColor));
            _highlighterWidth = System.Math.Clamp(preferences.HighlighterWidth, 8, 32);
        }
        catch
        {
            // A damaged optional preference must never prevent note editing.
        }
    }

    private static Color NormalizeHighlighterColor(Color color)
    {
        foreach (string currentHex in HighlighterPaletteColors)
        {
            Color current = (Color)ColorConverter.ConvertFromString(currentHex);
            if (current == color) return color;
        }

        for (int index = 0; index < LegacyPastelHighlighterColors.Length; index++)
        {
            Color legacyPastel = (Color)ColorConverter.ConvertFromString(LegacyPastelHighlighterColors[index]);
            if (legacyPastel == color)
                return (Color)ColorConverter.ConvertFromString(HighlighterPaletteColors[index]);
        }

        for (int index = 0; index < PenPaletteColors.Length; index++)
        {
            Color legacy = (Color)ColorConverter.ConvertFromString(PenPaletteColors[index]);
            if (legacy == color)
                return (Color)ColorConverter.ConvertFromString(HighlighterPaletteColors[index]);
        }
        return color;
    }

    private void SaveInkPreferences()
    {
        try
        {
            string? directory = Path.GetDirectoryName(InkPreferencePath);
            if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
            var preferences = new InkPreferences
            {
                PenColor = _penColor.ToString(),
                PenWidth = _penWidth,
                PressureEnabled = _penPressureEnabled,
                PressureProfile = _penPressureProfile,
                HighlighterColor = _highlighterColor.ToString(),
                HighlighterWidth = _highlighterWidth
            };
            File.WriteAllText(InkPreferencePath, JsonSerializer.Serialize(preferences));
        }
        catch
        {
            // Keep the in-memory choice even if preferences cannot be persisted.
        }
    }
}
