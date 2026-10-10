namespace MathNote.Domain;

public sealed class NoteDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "Untitled note";
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public bool ShowGrid { get; set; } = true;
    public List<GeometryItem> Geometry { get; set; } = new();
}

public enum GeometryKind
{
    Segment,
    Rectangle,
    Ellipse,
    Function
}

public sealed class GeometryItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public GeometryKind Kind { get; set; }
    public double X1 { get; set; }
    public double Y1 { get; set; }
    public double X2 { get; set; }
    public double Y2 { get; set; }
    public string Expression { get; set; } = "";
    public string Color { get; set; } = "#2563EB";
    public double Thickness { get; set; } = 2.5;

    public GeometryItem Copy() => new()
    {
        Id = Id, Kind = Kind, X1 = X1, Y1 = Y1, X2 = X2, Y2 = Y2,
        Expression = Expression, Color = Color, Thickness = Thickness
    };
}

public sealed record NoteSummary(Guid Id, string Title, DateTimeOffset UpdatedUtc);
