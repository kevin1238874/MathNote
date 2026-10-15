using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MathNote.Desktop;

public partial class MainWindow
{
    private static readonly string ToolbarPreferencePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MathNote", "toolbar-layout.txt");
    private const string ExpandedInkPreference = "@ExpandedInk";

    private IReadOnlyDictionary<string, FrameworkElement> ToolbarGroups => new Dictionary<string, FrameworkElement>(StringComparer.OrdinalIgnoreCase)
    {
        ["Move"] = MoveGroupButton,
        ["Ink"] = InkGroupButton,
        ["Point"] = PointGroupButton,
        ["Line"] = LineGroupButton,
        ["Relation"] = RelationGroupButton,
        ["Polygon"] = PolygonGroupButton,
        ["Circle"] = CircleGroupButton,
        ["Conic"] = ConicGroupButton,
        ["Measure"] = MeasureGroupButton,
        ["Transform"] = TransformGroupButton,
        ["View"] = ViewGroupButton,
        ["Graph"] = GraphGroupButton,
        ["MathLab"] = MathLabGroupButton,
        ["Insert"] = InsertGroupButton
    };

    private void ApplyDefaultToolbarWorkspace()
    {
        var groups = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "Move", "Ink", "View", "Insert" };
        ApplyToolbarGroups(groups, expandedInk: true);
        SetTool(ToolMode.Pen);
        _viewModel.StatusText = "Note toolbar • left-drag to write; hold right mouse to erase";
    }

    private void ToolbarWorkspace_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.ContextMenu is null) return;
        button.ContextMenu.PlacementTarget = button;
        button.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        button.ContextMenu.IsOpen = true;
    }

    private void ToolbarWorkspacePreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string preset }) return;
        HashSet<string>? groups = preset switch
        {
            "Note" => new(StringComparer.OrdinalIgnoreCase) { "Move", "Ink", "View", "Insert" },
            "Geometry" => new(StringComparer.OrdinalIgnoreCase)
                { "Move", "Ink", "Point", "Line", "Relation", "Polygon", "Circle", "Conic", "Measure", "Transform", "View" },
            "Functions" => new(StringComparer.OrdinalIgnoreCase) { "Move", "Ink", "Graph", "MathLab", "View", "Insert" },
            _ => ShowCustomToolbarDialog()
        };
        if (groups is null) return;
        bool expandedInk = preset == "Note";
        ApplyToolbarGroups(groups, expandedInk);
        SaveToolbarGroups(groups, expandedInk);
        if (preset == "Note") SetTool(ToolMode.Pen);
        else if (preset is "Geometry" or "Functions") SetTool(ToolMode.Move);
        _viewModel.StatusText = preset switch
        {
            "Note" => "Note toolbar • left-drag to write; hold right mouse to erase",
            "Custom" => "Custom toolbar applied",
            _ => $"{preset} toolbar applied"
        };
    }

    private void ApplyToolbarGroups(IReadOnlySet<string> visible, bool expandedInk = false)
    {
        foreach (var pair in ToolbarGroups)
            pair.Value.Visibility = visible.Contains(pair.Key) ? Visibility.Visible : Visibility.Collapsed;
        bool showInk = visible.Contains("Ink");
        NoteInkToolsPanel.Visibility = showInk && expandedInk ? Visibility.Visible : Visibility.Collapsed;
        InkGroupButton.Visibility = showInk && !expandedInk ? Visibility.Visible : Visibility.Collapsed;
        QuickInkPaletteHost.Visibility = showInk ? Visibility.Visible : Visibility.Collapsed;
        ToolBarScroller.ScrollToHorizontalOffset(0);
    }

    private HashSet<string>? ShowCustomToolbarDialog()
    {
        var checks = new Dictionary<string, CheckBox>(StringComparer.OrdinalIgnoreCase);
        var choices = new UniformGrid { Columns = 2, Margin = new Thickness(0, 8, 0, 14) };
        foreach (var pair in ToolbarGroups)
        {
            var check = new CheckBox
            {
                Content = pair.Key switch { "MathLab" => "Advanced math", "Ink" => "Pen and ink" , _ => pair.Key },
                IsChecked = pair.Key == "Ink"
                    ? NoteInkToolsPanel.Visibility == Visibility.Visible || InkGroupButton.Visibility == Visibility.Visible
                    : pair.Value.Visibility == Visibility.Visible,
                Margin = new Thickness(4, 7, 12, 7), FontSize = 14
            };
            checks[pair.Key] = check; choices.Children.Add(check);
        }
        var ok = new Button { Content = "Apply", Width = 92, Height = 36, IsDefault = true, Margin = new Thickness(8, 0, 0, 0) };
        var cancel = new Button { Content = "Cancel", Width = 92, Height = 36, IsCancel = true };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel); buttons.Children.Add(ok);
        var root = new StackPanel { Margin = new Thickness(22) };
        root.Children.Add(new TextBlock { Text = "Customise toolbar", FontSize = 21, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)) });
        root.Children.Add(new TextBlock { Text = "Choose the tool groups you want to keep on the main bar.", Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)), Margin = new Thickness(0, 4, 0, 4) });
        root.Children.Add(choices); root.Children.Add(buttons);
        var dialog = new Window
        {
            Owner = this, Title = "Customise toolbar", Width = 440, Height = 410,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            Background = Brushes.White, Content = root
        };
        ok.Click += (_, _) =>
        {
            if (checks.Values.All(value => value.IsChecked != true)) return;
            dialog.DialogResult = true;
        };
        if (dialog.ShowDialog() != true) return null;
        return checks.Where(value => value.Value.IsChecked == true).Select(value => value.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private void SaveToolbarGroups(IEnumerable<string> groups, bool expandedInk)
    {
        try
        {
            string? directory = Path.GetDirectoryName(ToolbarPreferencePath);
            if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
            var values = groups.ToList();
            if (expandedInk) values.Add(ExpandedInkPreference);
            File.WriteAllText(ToolbarPreferencePath, string.Join(',', values));
        }
        catch { /* Preferences must never prevent note editing. */ }
    }

    private void LoadToolbarGroups()
    {
        try
        {
            if (!File.Exists(ToolbarPreferencePath)) return;
            var values = File.ReadAllText(ToolbarPreferencePath).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            bool expandedInk = values.Contains(ExpandedInkPreference, StringComparer.OrdinalIgnoreCase);
            var groups = values.Where(ToolbarGroups.ContainsKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (groups.SetEquals(new[] { "Move", "View", "Insert" }))
            {
                groups.Add("Ink"); // Migrate the original Note preset to the direct ink toolbar.
                expandedInk = true;
            }
            else if (!expandedInk && groups.SetEquals(new[] { "Move", "Ink", "View", "Insert" }))
            {
                expandedInk = true; // Note preset saved by the first direct-ink implementation.
            }
            else if (groups.SetEquals(new[] { "Move", "Point", "Line", "Relation", "Polygon", "Circle", "Conic", "Measure", "Transform", "View" }) ||
                     groups.SetEquals(new[] { "Move", "Graph", "MathLab", "View", "Insert" }))
            {
                groups.Add("Ink"); // Keep ink reachable as one compact group outside Note mode.
            }
            if (groups.Count > 0) ApplyToolbarGroups(groups, expandedInk);
        }
        catch { /* Fall back to the complete toolbar. */ }
    }
}
