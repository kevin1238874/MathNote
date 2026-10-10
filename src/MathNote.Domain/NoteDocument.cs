namespace MathNote.Domain;

public sealed class NoteDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "Untitled note";
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
    // One continuous vertical notebook made of A4-proportioned physical pages.
    public int LayoutVersion { get; set; } // Missing in v0.1 => 0; v0.2 => 2.
    public int PageCount { get; set; } = 1;
    // Version 2 introduces explicit plain, ruled and square-grid paper styles.
    public int PaperStyleVersion { get; set; }
    public PaperStyle PaperStyle { get; set; } = PaperStyle.Plain;
    public bool ShowGrid { get; set; } = false;
    public List<GeometryPoint> Points { get; set; } = new();
    public List<GeometryItem> Geometry { get; set; } = new();
}

public enum GeometryKind
{
    Segment = 0,
    Rectangle = 1,   // legacy v0.1 object, remains readable
    Ellipse = 2,     // legacy v0.1 object, remains readable
    Function = 3,
    Triangle = 4,
    Circle = 5,
    Line = 6,
    Ray = 7,
    Polygon = 8
}

public enum GeometryPointKind
{
    Free, Midpoint, Centroid, Circumcenter,
    Intersection, ParallelHelper, PerpendicularHelper
}

public enum PaperStyle { Plain, Ruled, Grid }

/// <summary>Named, reusable geometric vertex. Dependent points resolve from their parents.</summary>
public sealed class GeometryPoint
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Label { get; set; } = "A";
    public GeometryPointKind Kind { get; set; } = GeometryPointKind.Free;
    public double X { get; set; }
    public double Y { get; set; }
    public string Color { get; set; } = "#2563EB";
    public double Opacity { get; set; } = 1;
    public double Size { get; set; } = 10;
    public bool ShowLabel { get; set; } = true;
    public List<Guid> Parents { get; set; } = new();

    public GeometryPoint Copy() => new()
    {
        Id = Id, Label = Label, Kind = Kind, X = X, Y = Y,
        Color = Color, Opacity = Opacity, Size = Size, ShowLabel = ShowLabel,
        Parents = new List<Guid>(Parents)
    };
}

public sealed class GeometryItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public GeometryKind Kind { get; set; }
    // Free-form legacy coordinates, or position + size for embedded graph cards.
    public double X1 { get; set; }
    public double Y1 { get; set; }
    public double X2 { get; set; }
    public double Y2 { get; set; }
    // When provided, the geometry follows its shared named points while dragging.
    public List<Guid> PointIds { get; set; } = new();
    public string Name { get; set; } = "";
    public string Expression { get; set; } = "";
    public string Color { get; set; } = "#2563EB";
    public string FillColor { get; set; } = "#2563EB";
    public double Opacity { get; set; } = 1;
    public bool ShowLabel { get; set; }
    public double Thickness { get; set; } = 2.5;

    public GeometryItem Copy() => new()
    {
        Id = Id, Kind = Kind, X1 = X1, Y1 = Y1, X2 = X2, Y2 = Y2,
        PointIds = new List<Guid>(PointIds ?? new List<Guid>()),
        Name = Name, Expression = Expression, Color = Color, FillColor = FillColor,
        Opacity = Opacity, ShowLabel = ShowLabel, Thickness = Thickness
    };
}

public sealed record NoteSummary(Guid Id, string Title, DateTimeOffset UpdatedUtc);
