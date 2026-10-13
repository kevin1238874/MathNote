using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using MathNote.Domain;

namespace MathNote.Desktop;

/// <summary>Bindable shell state. Pen/stylus input remains in the view as device-specific interaction.</summary>
public sealed class MainViewModel : INotifyPropertyChanged
{
    private string _statusText = "Ready • data stays on this PC";
    private string _zoomText = "100%";

    public ObservableCollection<NoteSummary> Notes { get; } = new();
    public ObservableCollection<GeometryObjectListEntry> Objects { get; } = new();
    public ObservableCollection<PageListEntry> Pages { get; } = new();

    public string StatusText
    {
        get => _statusText;
        set { if (_statusText == value) return; _statusText = value; Changed(); }
    }

    public string ZoomText
    {
        get => _zoomText;
        set { if (_zoomText == value) return; _zoomText = value; Changed(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? property = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}

public sealed record PageListEntry(int Index)
{
    public string Label => $"Page {Index + 1}";
    public string Number => (Index + 1).ToString();
}

public sealed record GeometryObjectListEntry(
    Guid Id, bool IsPoint, string Name, string Kind, bool IsVisible, bool IsLocked,
    string ObjectType = "Geometry", string Color = "#64748B")
{
    public string VisibilityGlyph => IsVisible ? "●" : "○";
    public string LockGlyph => IsLocked ? "🔒" : "○";
}
