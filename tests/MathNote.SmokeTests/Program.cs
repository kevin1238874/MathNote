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

var notebook = new NoteDocument { LayoutVersion = 2, PageCount = 3 };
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
if (notebook.PageCount != 3 || notebook.LayoutVersion != 2)
    throw new Exception("Notebook metadata was changed.");
Console.WriteLine("All MathNote smoke tests passed.");
