using MathNote.Domain;
using MathNote.Math;

static void Equal(double expected, double actual)
{
    if (!double.IsFinite(actual) || System.Math.Abs(expected - actual) > 1e-8)
        throw new Exception($"Expected {expected}; actual {actual}");
}

Equal(4, ExpressionEvaluator.Compile("2+2")(0));
Equal(1, ExpressionEvaluator.Compile("sin(pi/2)")(0));
Equal(-4, ExpressionEvaluator.Compile("-x^2")(2));
Equal(512, ExpressionEvaluator.Compile("2^3^2")(0));
Equal(3, ExpressionEvaluator.Compile("sqrt(9)")(0));
Equal(10, ExpressionEvaluator.Compile("log(100) + ln(e^8)")(0));
var original = new GeometryItem { Kind = GeometryKind.Segment, X2 = 123 };
var copy = original.Copy();
copy.X2 = 789;
Equal(123, original.X2);
try
{
    ExpressionEvaluator.Compile("unsafe-call(1)");
    throw new Exception("Invalid expression was accepted.");
}
catch (FormatException) { }

var notebook = new NoteDocument { LayoutVersion = 2, PaperStyleVersion = 1, PageCount = 3 };
var a = new GeometryPoint { Label = "A", X = 10, Y = 20 };
var b = new GeometryPoint { Label = "B", X = 30, Y = 40 };
var m = new GeometryPoint
{
    Label = "M", Kind = GeometryPointKind.Midpoint, Parents = new() { a.Id, b.Id }
};
notebook.Points.AddRange(new[] { a, b, m });
notebook.Geometry.Add(new GeometryItem
{
    Kind = GeometryKind.Triangle, PointIds = new() { a.Id, b.Id, m.Id }
});
var middle = GeometryEngine.Resolve(notebook, m.Id);
Equal(20, middle.X);
Equal(30, middle.Y);
a.X = 50;
middle = GeometryEngine.Resolve(notebook, m.Id);
Equal(40, middle.X);
Equal(30, middle.Y);
if (GeometryEngine.NextLabel(notebook) != "C")
    throw new Exception("Incorrect auto label.");
if (!GeometryEngine.DeletePoint(notebook, a.Id) ||
    notebook.Points.Count != 1 || notebook.Points[0].Id != b.Id ||
    notebook.Geometry.Count != 0)
    throw new Exception("Dependent objects were not removed on point deletion.");
if (notebook.PageCount != 3 || notebook.LayoutVersion != 2 || notebook.PaperStyleVersion != 1)
    throw new Exception("Notebook metadata was changed.");
if ((int)GeometryKind.Line != 6 || (int)GeometryKind.Ray != 7)
    throw new Exception("Geometry kind IDs must remain stable for saved notebooks.");

var construction = new NoteDocument { LayoutVersion = 2, PaperStyleVersion = 2, PaperStyle = PaperStyle.Grid };
var p1 = new GeometryPoint { Label = "A", X = 0, Y = 0, Size = 15, ShowLabel = false };
var p2 = new GeometryPoint { Label = "B", X = 6, Y = 0 };
var p3 = new GeometryPoint { Label = "C", X = 0, Y = 6 };
var centroid = new GeometryPoint
{
    Label = "G", Kind = GeometryPointKind.Centroid,
    Parents = new() { p1.Id, p2.Id, p3.Id }
};
var circumcenter = new GeometryPoint
{
    Label = "O", Kind = GeometryPointKind.Circumcenter,
    Parents = new() { p1.Id, p2.Id, p3.Id }
};
construction.Points.AddRange(new[] { p1, p2, p3, centroid, circumcenter });
var pointCopy = p1.Copy();
if (pointCopy.Size != 15 || pointCopy.ShowLabel)
    throw new Exception("Point style was not copied.");
var g = GeometryEngine.Resolve(construction, centroid.Id);
Equal(2, g.X); Equal(2, g.Y);
var o = GeometryEngine.Resolve(construction, circumcenter.Id);
Equal(3, o.X); Equal(3, o.Y);
p2.X = 8;
g = GeometryEngine.Resolve(construction, centroid.Id);
Equal(8.0 / 3, g.X);

var polygon = new GeometryItem
{
    Kind = GeometryKind.Polygon, Name = "Polygon 1", Opacity = 0.4,
    FillColor = "#DC2626", ShowLabel = true, PointIds = new() { p1.Id, centroid.Id, p3.Id }
};
var polygonCopy = polygon.Copy();
if (polygonCopy.Name != polygon.Name || polygonCopy.Opacity != polygon.Opacity ||
    polygonCopy.FillColor != polygon.FillColor || !polygonCopy.ShowLabel || polygonCopy.PointIds.Count != 3 ||
    construction.PaperStyle != PaperStyle.Grid)
    throw new Exception("Styled geometry or paper settings were not preserved.");

var movable = GeometryEngine.FreeAncestors(construction, polygon.PointIds);
if (movable.Select(p => p.Id).ToHashSet().SetEquals(new[] { p1.Id, p2.Id, p3.Id }) is false)
    throw new Exception("Dependent polygon vertices did not expose every free ancestor.");
var before = polygon.PointIds.Select(id => GeometryEngine.Resolve(construction, id)).ToList();
foreach (var point in movable) { point.X += 17; point.Y += 9; }
var after = polygon.PointIds.Select(id => GeometryEngine.Resolve(construction, id)).ToList();
for (int i = 0; i < before.Count; i++)
{
    Equal(before[i].X + 17, after[i].X);
    Equal(before[i].Y + 9, after[i].Y);
}

var lineA = new GeometryPoint { Label = "L1", X = 0, Y = 0 };
var lineB = new GeometryPoint { Label = "L2", X = 10, Y = 10 };
var lineC = new GeometryPoint { Label = "L3", X = 0, Y = 10 };
var lineD = new GeometryPoint { Label = "L4", X = 10, Y = 0 };
var crossing = new GeometryPoint
{
    Label = "X", Kind = GeometryPointKind.Intersection,
    Parents = new() { lineA.Id, lineB.Id, lineC.Id, lineD.Id }
};
var through = new GeometryPoint { Label = "P", X = 2, Y = 3 };
var parallelHelper = new GeometryPoint
{
    Label = "Q", Kind = GeometryPointKind.ParallelHelper,
    Parents = new() { through.Id, lineA.Id, lineB.Id }
};
var perpendicularHelper = new GeometryPoint
{
    Label = "R", Kind = GeometryPointKind.PerpendicularHelper,
    Parents = new() { through.Id, lineA.Id, lineB.Id }
};
construction.Points.AddRange(new[]
{
    lineA, lineB, lineC, lineD, crossing, through, parallelHelper, perpendicularHelper
});
var x = GeometryEngine.Resolve(construction, crossing.Id);
Equal(5, x.X); Equal(5, x.Y);
var q = GeometryEngine.Resolve(construction, parallelHelper.Id);
Equal(12, q.X); Equal(13, q.Y);
var r = GeometryEngine.Resolve(construction, perpendicularHelper.Id);
Equal(-8, r.X); Equal(13, r.Y);
Console.WriteLine("All MathNote smoke tests passed.");
