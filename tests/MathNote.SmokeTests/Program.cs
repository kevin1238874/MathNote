using MathNote.Application;
using System.IO;
using MathNote.Domain;
using MathNote.Infrastructure;
using MathNote.Ink;
using MathNote.Math;
using MathNote.Pdf;
using Microsoft.Data.Sqlite;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using WpfMath.Parsers;

static void Equal(double expected, double actual)
{
    if (!double.IsFinite(actual) || System.Math.Abs(expected - actual) > 1e-8)
        throw new Exception($"Expected {expected}; actual {actual}");
}

var utcSample = new DateTimeOffset(2026, 10, 12, 9, 39, 0, TimeSpan.Zero);
if (VietnamTime.Format(utcSample) != "12/10/2026 16:39" ||
    VietnamTime.ToHanoi(utcSample).Offset != TimeSpan.FromHours(7) ||
    VietnamTime.NotebookTitle(utcSample) != "12/10/2026 16:39")
    throw new Exception("Hanoi time conversion or notebook date naming failed.");

Equal(4, ExpressionEvaluator.Compile("2+2")(0));
Equal(1, ExpressionEvaluator.Compile("sin(pi/2)")(0));
Equal(-4, ExpressionEvaluator.Compile("-x^2")(2));
Equal(512, ExpressionEvaluator.Compile("2^3^2")(0));
Equal(3, ExpressionEvaluator.Compile("sqrt(9)")(0));
Equal(10, ExpressionEvaluator.Compile("log(100) + ln(e^8)")(0));
Equal(7, ExpressionEvaluator.Compile("y = 2x + 3")(2));
foreach (string latex in new[]
{
    @"\begin{matrix}a&b\\c&d\end{matrix}",
    @"\begin{bmatrix}a&b\\c&d\end{bmatrix}",
    @"A=\begin{pmatrix}1&2\\3&4\end{pmatrix}",
    @"\begin{vmatrix}a&b\\c&d\end{vmatrix}"
})
    WpfTeXFormulaParser.Instance.Parse(EquationLatexCompatibility.ForRenderer(latex));
if (EquationLatexCompatibility.ForRenderer(@"\begin{pmatrix}a&b\\c&d\end{pmatrix}") !=
    @"\pmatrix{a&b\\c&d}")
    throw new Exception("The parenthesized matrix did not use WPF-Math's aligned native primitive.");
if (!StylusEraserInput.IsEraserPacketStatus(2) ||
    !StylusEraserInput.IsEraserPacketStatus(8) ||
    StylusEraserInput.IsEraserPacketStatus(1))
    throw new Exception("Stylus packet eraser flags were classified incorrectly.");
var parameterExpression = ExpressionEvaluator.CompileExpression("a*x^2+b");
Equal(13, parameterExpression.Evaluate(2, new Dictionary<string, double> { ["a"] = 3, ["b"] = 1 }));
Equal(12, GraphComputationService.Derivative(ExpressionEvaluator.CompileExpression("x^3"), 2));
Equal(8.0 / 3.0, GraphComputationService.Integral(
    ExpressionEvaluator.CompileExpression("x^2"), 0, 2));
var quadraticRoots = GraphComputationService.Roots(
    ExpressionEvaluator.CompileExpression("x^2-4"), -5, 5);
if (quadraticRoots.Count != 2 || System.Math.Abs(quadraticRoots[0].X + 2) > 0.01 ||
    System.Math.Abs(quadraticRoots[1].X - 2) > 0.01)
    throw new Exception("Graph root solver returned incorrect roots.");
var touchingRoot = GraphComputationService.Roots(
    ExpressionEvaluator.CompileExpression("x^2"), -2.04, 1.33);
if (touchingRoot.Count != 1 || System.Math.Abs(touchingRoot[0].X) > 1e-5)
    throw new Exception("Graph root solver missed the even-multiplicity root of x^2.");
var touchingIntersection = GraphComputationService.Intersections(
    ExpressionEvaluator.CompileExpression("x^2"), ExpressionEvaluator.CompileExpression("0"), -2.04, 1.33);
if (touchingIntersection.Count != 1 || System.Math.Abs(touchingIntersection[0].X) > 1e-5)
    throw new Exception("Graph intersection solver missed a tangential intersection.");
var asymptote = GraphComputationService.Sample(
    ExpressionEvaluator.CompileExpression("1/x"), -5, 5, -5, 5, pixelWidth: 500);
if (asymptote.Segments.Count < 2 || asymptote.Segments.Any(segment =>
        segment.Any(point => point.X < 0) && segment.Any(point => point.X > 0)))
    throw new Exception("Graph sampler connected across an asymptote.");
var exactHalf = CasService.Execute(CasOperation.Simplify, "1/3+1/6");
if (!exactHalf.Text.Replace(" ", "").Contains("1/2", StringComparison.Ordinal))
    throw new Exception($"CAS lost exact fraction arithmetic: {exactHalf.Text}");
var expanded = CasService.Execute(CasOperation.Expand, "(x+1)^2");
if (!expanded.Text.Contains("x", StringComparison.OrdinalIgnoreCase))
    throw new Exception("CAS expansion failed.");
var factored = CasService.Execute(CasOperation.Factor, "x^2-1");
if (string.IsNullOrWhiteSpace(factored.Text)) throw new Exception("CAS factorization failed.");
var solvedEquation = CasService.Execute(CasOperation.Solve, "x^2=4", "x");
if (!solvedEquation.Text.Contains("2", StringComparison.Ordinal)) throw new Exception("CAS equation solving failed.");
var derivative = CasService.Execute(CasOperation.Differentiate, "x^3", "x");
if (!derivative.Text.Contains("3", StringComparison.Ordinal))
    throw new Exception("CAS symbolic differentiation failed.");
var integrated = CasService.Execute(CasOperation.Integrate, "2*x", "x");
if (!integrated.Text.Contains("x", StringComparison.OrdinalIgnoreCase)) throw new Exception("CAS symbolic integration failed.");
var substituted = CasService.Execute(CasOperation.Substitute, "x^2+1", "x", "3");
if (!substituted.Text.Contains("10", StringComparison.Ordinal)) throw new Exception("CAS substitution failed.");
var evaluated = CasService.Execute(CasOperation.Evaluate, "sqrt(2)");
if (string.IsNullOrWhiteSpace(evaluated.Text)) throw new Exception("CAS numerical evaluation failed.");
var solvedSystem = CasService.SolveSystem(["x+y=3", "x-y=1"], ["x", "y"]);
if (string.IsNullOrWhiteSpace(solvedSystem.Text)) throw new Exception("CAS system solving failed.");
var determinant = CasService.Matrix("[[1,2],[3,4]]", "determinant");
if (!determinant.Text.Contains("-2", StringComparison.Ordinal))
    throw new Exception("CAS determinant failed.");
var cross = CasService.Vector("1,0,0", "0,1,0", "cross");
if (!cross.Text.Replace(" ", "").Contains("[0,0,1]", StringComparison.Ordinal))
    throw new Exception($"CAS vector cross product failed: {cross.Text}");

var stats = StatisticsService.Describe(StatisticsService.ParseSeries("1,2,3,4,5"));
Equal(3, stats.Mean); Equal(3, stats.Median); Equal(System.Math.Sqrt(2.5), stats.StandardDeviation);
var regression = StatisticsService.Regress(StatisticsService.ParsePairs("0,1\n1,3\n2,5"));
Equal(2, regression.Slope); Equal(1, regression.Intercept); Equal(1, regression.RSquared);
Equal(0.5, StatisticsService.NormalCdf(0));
Equal(0.375, StatisticsService.BinomialPmf(2, 3, 0.5));

var projected = ThreeDMath.Project(new Vector3D(1, 0, 0), 0, 0, 10, 100, 100);
Equal(110, projected.X); Equal(100, projected.Y);
var linePlane = ThreeDMath.IntersectLinePlane(new Vector3D(0, 0, -2), new Vector3D(0, 0, 1),
    new Vector3D(0, 0, 0), new Vector3D(0, 0, 1));
if (linePlane is not Vector3D intersection3D) throw new Exception("3D line-plane intersection failed.");
Equal(0, intersection3D.Z);
Equal(3, ThreeDMath.DistancePointPlane(new Vector3D(0, 0, 3), new Vector3D(0, 0, 0), new Vector3D(0, 0, 1)));

var table = GraphComputationService.ValueTable(ExpressionEvaluator.CompileExpression("x^2"), -1, 1, 1);
if (table.Count != 3 || System.Math.Abs(table[1].Y) > 1e-9) throw new Exception("Graph value table failed.");
var inflections = GraphComputationService.InflectionPoints(ExpressionEvaluator.CompileExpression("x^3"), -3, 3);
if (!inflections.Any(point => System.Math.Abs(point.X) < 0.02)) throw new Exception("Graph inflection detection failed.");
var verticalAsymptotes = GraphComputationService.VerticalAsymptotes(ExpressionEvaluator.CompileExpression("1/x"), -3, 3);
if (!verticalAsymptotes.Any(value => System.Math.Abs(value) < 0.02)) throw new Exception("Graph asymptote detection failed.");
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

static Stroke InkStroke(IEnumerable<Point> points) => new(new StylusPointCollection(
    points.Select(point => new StylusPoint(point.X, point.Y))));
var lineRecognition = InkShapeRecognizer.Recognize(new StrokeCollection
{
    InkStroke(Enumerable.Range(0, 21).Select(index => new Point(index * 10, 30 + index % 2)))
});
if (lineRecognition?.Kind != RecognizedInkShapeKind.Line || lineRecognition.Confidence < 0.7)
    throw new Exception("Ink line recognition failed.");
var circleRecognition = InkShapeRecognizer.Recognize(new StrokeCollection
{
    InkStroke(Enumerable.Range(0, 65).Select(index =>
    {
        double angle = 2 * System.Math.PI * index / 64;
        return new Point(150 + 70 * System.Math.Cos(angle), 160 + 70 * System.Math.Sin(angle));
    }))
});
if (circleRecognition?.Kind != RecognizedInkShapeKind.Circle || circleRecognition.Confidence < 0.6)
    throw new Exception("Ink circle recognition failed.");
var triangleRecognition = InkShapeRecognizer.Recognize(new StrokeCollection
{
    InkStroke(new[]
    {
        new Point(20, 180), new Point(105, 20), new Point(190, 180), new Point(20, 180)
    })
});
if (triangleRecognition?.Kind != RecognizedInkShapeKind.Triangle)
    throw new Exception("Ink triangle recognition failed.");
var rectangleRecognition = InkShapeRecognizer.Recognize(new StrokeCollection
{
    InkStroke(new[]
    {
        new Point(20, 20), new Point(220, 20), new Point(220, 140),
        new Point(20, 140), new Point(20, 20)
    })
});
if (rectangleRecognition?.Kind != RecognizedInkShapeKind.Rectangle)
    throw new Exception("Ink rectangle recognition failed.");
var ownedStroke = InkStroke([new Point(0, 0), new Point(20, 20)]);
Guid ownershipProperty = Guid.NewGuid();
ownedStroke.AddPropertyData(ownershipProperty, Guid.NewGuid().ToString("D"));
StrokeCollection ownedRoundTrip = InkBinarySerializer.Deserialize(
    InkBinarySerializer.Serialize(new StrokeCollection { ownedStroke }));
if (ownedRoundTrip.Count != 1 || !ownedRoundTrip[0].ContainsPropertyData(ownershipProperty))
    throw new Exception("ISF did not preserve custom stroke page ownership metadata.");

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
if ((int)PaperStyle.Dotted != 3 || (int)PaperStyle.Dark != 4)
    throw new Exception("Paper style IDs must remain stable for saved notebooks.");

var paperHistory = new NoteDocument
{
    Title = "Paper history", PageCount = 3, PaperStyleVersion = 3,
    PaperStyle = PaperStyle.Dark, ShowGrid = true
};
var paperSnapshot = GeometryDocumentState.Capture(paperHistory);
paperHistory.PageCount = 1;
paperHistory.PaperStyle = PaperStyle.Plain;
paperSnapshot.Restore(paperHistory);
if (paperHistory.PageCount != 3 || paperHistory.PaperStyleVersion != 3 ||
    paperHistory.PaperStyle != PaperStyle.Dark || !paperHistory.ShowGrid)
    throw new Exception("Page count and extended paper style did not survive history restore.");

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
    FillColor = "#DC2626", ShowLabel = true, IsLocked = true,
    PointIds = new() { p1.Id, centroid.Id, p3.Id }
};
var polygonCopy = polygon.Copy();
if (polygonCopy.Name != polygon.Name || polygonCopy.Opacity != polygon.Opacity ||
    polygonCopy.FillColor != polygon.FillColor || !polygonCopy.ShowLabel || !polygonCopy.IsLocked ||
    polygonCopy.PointIds.Count != 3 ||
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

var onLine = new GeometryPoint
{
    Label = "S", Kind = GeometryPointKind.PointOnLine,
    Parents = new() { lineA.Id, lineB.Id }, Parameter1 = 0.25
};
var circleEdge = new GeometryPoint { Label = "U", X = 10, Y = 0 };
var onCircle = new GeometryPoint
{
    Label = "V", Kind = GeometryPointKind.PointOnCircle,
    Parents = new() { lineA.Id, circleEdge.Id }, Parameter1 = System.Math.PI / 2
};
var regularVertex = new GeometryPoint
{
    Label = "W", Kind = GeometryPointKind.RegularPolygonVertex,
    Parents = new() { lineA.Id, circleEdge.Id }, Parameter1 = 2, Parameter2 = 4
};
var angleHelper = new GeometryPoint
{
    Label = "Y", Kind = GeometryPointKind.AngleBisectorHelper,
    Parents = new() { circleEdge.Id, lineA.Id, lineC.Id }, IsVisible = false
};
var reflected = new GeometryPoint
{
    Label = "Z", Kind = GeometryPointKind.ReflectInLine,
    Parents = new() { through.Id, lineA.Id, lineC.Id }
};
construction.Points.AddRange(new[] { onLine, circleEdge, onCircle, regularVertex, angleHelper, reflected });
var s = GeometryEngine.Resolve(construction, onLine.Id);
Equal(2.5, s.X); Equal(2.5, s.Y);
var v = GeometryEngine.Resolve(construction, onCircle.Id);
Equal(0, v.X); Equal(10, v.Y);
var w = GeometryEngine.Resolve(construction, regularVertex.Id);
Equal(10, w.X); Equal(10, w.Y);
var y = GeometryEngine.Resolve(construction, angleHelper.Id);
Equal(1, y.X); Equal(1, y.Y);
var z = GeometryEngine.Resolve(construction, reflected.Id);
Equal(-2, z.X); Equal(3, z.Y);
if (angleHelper.Copy().IsVisible)
    throw new Exception("Construction-helper visibility was not copied.");

var transformDocument = new NoteDocument();
var transformSource = new GeometryPoint { Label = "A", X = 2, Y = 3 };
var transformCenter = new GeometryPoint { Label = "B", X = 1, Y = 1 };
var vectorStart = new GeometryPoint { Label = "C", X = 0, Y = 0 };
var vectorEnd = new GeometryPoint { Label = "D", X = 4, Y = -2 };
transformDocument.Points.AddRange([transformSource, transformCenter, vectorStart, vectorEnd]);
var transforms = new GeometryConstructionService(transformDocument);
var pointReflection = transforms.AddReflectionInPoint(transformSource.Id, transformCenter.Id);
var translation = transforms.AddTranslation(transformSource.Id, vectorStart.Id, vectorEnd.Id);
var rotation = transforms.AddRotation(transformSource.Id, transformCenter.Id, System.Math.PI / 2);
var dilation = transforms.AddDilation(transformSource.Id, transformCenter.Id, 2);
if (pointReflection.Color != GeometryConstructionService.DependentPointColor ||
    translation.Color != GeometryConstructionService.DependentPointColor ||
    rotation.Color != GeometryConstructionService.DependentPointColor ||
    dilation.Color != GeometryConstructionService.DependentPointColor)
    throw new Exception("Dependent transformation points did not use the dependent-point color.");
var transformed = GeometryEngine.Resolve(transformDocument, pointReflection.Id);
Equal(0, transformed.X); Equal(-1, transformed.Y);
transformed = GeometryEngine.Resolve(transformDocument, translation.Id);
Equal(6, transformed.X); Equal(1, transformed.Y);
transformed = GeometryEngine.Resolve(transformDocument, rotation.Id);
Equal(-1, transformed.X); Equal(2, transformed.Y);
transformed = GeometryEngine.Resolve(transformDocument, dilation.Id);
Equal(3, transformed.X); Equal(5, transformed.Y);
transformSource.X = 4; transformSource.Y = 5; vectorEnd.X = 10; vectorEnd.Y = 0;
transformed = GeometryEngine.Resolve(transformDocument, pointReflection.Id);
Equal(-2, transformed.X); Equal(-3, transformed.Y);
transformed = GeometryEngine.Resolve(transformDocument, translation.Id);
Equal(14, transformed.X); Equal(5, transformed.Y);
transformed = GeometryEngine.Resolve(transformDocument, rotation.Id);
Equal(-3, transformed.X); Equal(4, transformed.Y);
transformed = GeometryEngine.Resolve(transformDocument, dilation.Id);
Equal(7, transformed.X); Equal(9, transformed.Y);

var horizontalA = new GeometryPoint { Label = "HA", X = -10, Y = 0 };
var horizontalB = new GeometryPoint { Label = "HB", X = 10, Y = 0 };
var firstCenter = new GeometryPoint { Label = "C1", X = 0, Y = 0 };
var firstRadius = new GeometryPoint { Label = "R1", X = 5, Y = 0 };
var secondCenter = new GeometryPoint { Label = "C2", X = 8, Y = 0 };
var secondRadius = new GeometryPoint { Label = "R2", X = 13, Y = 0 };
var lineCircleLeft = new GeometryPoint
{
    Label = "LC1", Kind = GeometryPointKind.LineCircleIntersection,
    Parents = new() { horizontalA.Id, horizontalB.Id, firstCenter.Id, firstRadius.Id },
    Parameter1 = 0
};
var lineCircleRight = new GeometryPoint
{
    Label = "LC2", Kind = GeometryPointKind.LineCircleIntersection,
    Parents = new() { horizontalA.Id, horizontalB.Id, firstCenter.Id, firstRadius.Id },
    Parameter1 = 1
};
var circleCircleLower = new GeometryPoint
{
    Label = "CC1", Kind = GeometryPointKind.CircleCircleIntersection,
    Parents = new() { firstCenter.Id, firstRadius.Id, secondCenter.Id, secondRadius.Id },
    Parameter1 = 0
};
var circleCircleUpper = new GeometryPoint
{
    Label = "CC2", Kind = GeometryPointKind.CircleCircleIntersection,
    Parents = new() { firstCenter.Id, firstRadius.Id, secondCenter.Id, secondRadius.Id },
    Parameter1 = 1
};
construction.Points.AddRange(new[]
{
    horizontalA, horizontalB, firstCenter, firstRadius, secondCenter, secondRadius,
    lineCircleLeft, lineCircleRight, circleCircleLower, circleCircleUpper
});
var lc1 = GeometryEngine.Resolve(construction, lineCircleLeft.Id);
var lc2 = GeometryEngine.Resolve(construction, lineCircleRight.Id);
Equal(-5, lc1.X); Equal(0, lc1.Y); Equal(5, lc2.X); Equal(0, lc2.Y);
var cc1 = GeometryEngine.Resolve(construction, circleCircleLower.Id);
var cc2 = GeometryEngine.Resolve(construction, circleCircleUpper.Id);
Equal(4, cc1.X); Equal(-3, cc1.Y); Equal(4, cc2.X); Equal(3, cc2.Y);
secondCenter.X = 6;
secondRadius.X = 11;
cc2 = GeometryEngine.Resolve(construction, circleCircleUpper.Id);
Equal(3, cc2.X); Equal(4, cc2.Y);

var labels = new NoteDocument();
for (char letter = 'A'; letter <= 'Z'; letter++)
    labels.Points.Add(new GeometryPoint { Label = letter.ToString() });
if (GeometryEngine.NextLabel(labels) != "A_1")
    throw new Exception("Point labels after Z must use the A_1 convention.");
labels.Points.Add(new GeometryPoint { Label = "A_1" });
if (GeometryEngine.NextLabel(labels) != "B_1")
    throw new Exception("Suffixed point labels were not incremented correctly.");

var cycleDocument = new NoteDocument();
var cycleA = new GeometryPoint { Kind = GeometryPointKind.FixedOffset };
var cycleB = new GeometryPoint { Kind = GeometryPointKind.FixedOffset };
cycleA.Parents.Add(cycleB.Id);
cycleB.Parents.Add(cycleA.Id);
cycleDocument.Points.AddRange(new[] { cycleA, cycleB });
try
{
    GeometryEngine.Resolve(cycleDocument, cycleA.Id);
    throw new Exception("A circular dependency was accepted.");
}
catch (InvalidDataException) { }

var phaseOne = new NoteDocument
{
    Title = "Phase 1 acceptance", LayoutVersion = 2, PaperStyleVersion = 2,
    PaperStyle = PaperStyle.Ruled, ShowGrid = true
};
var constructionService = new GeometryConstructionService(phaseOne);
var triangleA = constructionService.AddFreePoint(0, 0);
var triangleB = constructionService.AddFreePoint(8, 0);
var triangleC = constructionService.AddFreePoint(2, 6);
var triangle = constructionService.AddPolygon([triangleA.Id, triangleB.Id, triangleC.Id]);
var triangleMidpoint = constructionService.AddMidpoint(triangleA.Id, triangleB.Id);
if (triangleA.Color != GeometryConstructionService.FreePointColor ||
    triangleMidpoint.Color != GeometryConstructionService.DependentPointColor ||
    GeometryConstructionService.DefaultPointColor(GeometryPointKind.PointOnLine) !=
        GeometryConstructionService.ConstrainedPointColor)
    throw new Exception("Point mobility roles did not receive their semantic default colors.");
var (_, parallel) = constructionService.AddRelatedLine(
    LineRelationKind.Parallel, triangleC.Id, triangleA.Id, triangleB.Id);
var (_, perpendicular) = constructionService.AddRelatedLine(
    LineRelationKind.Perpendicular, triangleC.Id, triangleA.Id, triangleB.Id);
var triangleSides = phaseOne.Geometry.Where(item => item.Kind == GeometryKind.Segment &&
    item.PointIds.All(triangle.PointIds.Contains)).ToList();
if (triangle.PointIds.Count != 3 || triangleSides.Count != 3 || phaseOne.Geometry.Count != 6)
    throw new Exception("The Phase 1 triangle workflow did not create selectable side objects.");
if (!triangle.PolygonEdgesInitialized || triangleSides.Any(side => side.OwnerId != triangle.Id))
    throw new Exception("Polygon sides were not linked to their owning polygon.");
if (triangle.Color != GeometryConstructionService.DefaultShapeColor ||
    triangle.FillColor != GeometryConstructionService.DefaultShapeFillColor ||
    triangleSides.Any(side => side.Color != triangle.Color) ||
    triangleA.Color == triangle.Color)
    throw new Exception("Geometry defaults do not visually distinguish points, outlines, and fills.");

var ownershipDocument = new NoteDocument();
var ownershipConstruction = new GeometryConstructionService(ownershipDocument);
var squareA = ownershipConstruction.AddFreePoint(0, 0);
var squareB = ownershipConstruction.AddFreePoint(10, 0);
var squareC = ownershipConstruction.AddFreePoint(10, 10);
var squareD = ownershipConstruction.AddFreePoint(0, 10);
var independentAB = ownershipConstruction.AddFigure(GeometryKind.Segment, [squareA.Id, squareB.Id]);
var square = ownershipConstruction.AddPolygon([squareA.Id, squareB.Id, squareC.Id, squareD.Id]);
var ownedSquareEdges = ownershipDocument.Geometry.Where(item => item.OwnerId == square.Id).ToList();
if (ownedSquareEdges.Count != 4 || ownershipDocument.Geometry.Count != 6)
    throw new Exception("A polygon did not create exactly one owned object per side.");
var removedEdge = ownedSquareEdges[0];
ownershipConstruction.DeleteFigures([removedEdge.Id]);
if (!ownershipDocument.Geometry.Contains(square) || ownershipDocument.Geometry.Contains(removedEdge) ||
    ownershipConstruction.EnsurePolygonEdges() != 0)
    throw new Exception("Deleting one polygon side either deleted or silently rebuilt its polygon.");
ownershipConstruction.DeleteFigures([square.Id]);
if (ownershipDocument.Geometry.Any(item => item.Id == square.Id || item.OwnerId == square.Id) ||
    !ownershipDocument.Geometry.Contains(independentAB) || ownershipDocument.Points.Count != 4)
    throw new Exception("Deleting a polygon did not remove only its owned sides while preserving vertices.");
var midpointPosition = GeometryEngine.Resolve(phaseOne, triangleMidpoint.Id);
Equal(4, midpointPosition.X); Equal(0, midpointPosition.Y);
var parallelStart = GeometryEngine.Resolve(phaseOne, parallel.PointIds[0]);
var parallelEnd = GeometryEngine.Resolve(phaseOne, parallel.PointIds[1]);
var perpendicularStart = GeometryEngine.Resolve(phaseOne, perpendicular.PointIds[0]);
var perpendicularEnd = GeometryEngine.Resolve(phaseOne, perpendicular.PointIds[1]);
Equal(0, parallelEnd.Y - parallelStart.Y);
Equal(0, perpendicularEnd.X - perpendicularStart.X);

triangleB.X = 10;
midpointPosition = GeometryEngine.Resolve(phaseOne, triangleMidpoint.Id);
Equal(5, midpointPosition.X);
var circleResult = constructionService.AddCircleThroughThreePoints(
    triangleA.Id, triangleB.Id, triangleC.Id);
if (circleResult.Circle.PointIds[0] != circleResult.Center.Id || circleResult.Circle.PointIds.Count != 4)
    throw new Exception("The three-point circle did not preserve its dependency graph.");

var compassResult = constructionService.AddCompassCircle(
    triangleC.Id, triangleA.Id, triangleB.Id);
var compassRadiusPoint = GeometryEngine.Resolve(phaseOne, compassResult.RadiusPoint.Id);
Equal(12, compassRadiusPoint.X); Equal(6, compassRadiusPoint.Y);
triangleB.X = 14;
compassRadiusPoint = GeometryEngine.Resolve(phaseOne, compassResult.RadiusPoint.Id);
Equal(16, compassRadiusPoint.X); Equal(6, compassRadiusPoint.Y);
triangleB.X = 10;
if (compassResult.Circle.PointIds.Count != 2 ||
    compassResult.Circle.PointIds[0] != triangleC.Id ||
    compassResult.Circle.PointIds[1] != compassResult.RadiusPoint.Id)
    throw new Exception("The compass circle did not preserve its copied-radius dependency.");

var duplicateTriangle = constructionService.DuplicateFigure(triangle.Id);
var duplicateSides = phaseOne.Geometry.Where(item => item.Kind == GeometryKind.Segment &&
    item.PointIds.All(duplicateTriangle.PointIds.Contains)).ToList();
if (duplicateSides.Count != 3)
    throw new Exception("Duplicating a polygon did not duplicate its selectable sides.");
var originalFirst = GeometryEngine.Resolve(phaseOne, triangle.PointIds[0]);
var duplicateFirst = GeometryEngine.Resolve(phaseOne, duplicateTriangle.PointIds[0]);
Equal(originalFirst.X + 20, duplicateFirst.X);
Equal(originalFirst.Y + 20, duplicateFirst.Y);
var duplicateFreePoint = phaseOne.Points.First(point => point.Id == duplicateTriangle.PointIds[0]);
duplicateFreePoint.X += 7;
Equal(originalFirst.X, GeometryEngine.Resolve(phaseOne, triangle.PointIds[0]).X);
if (duplicateTriangle.IsLocked || !duplicateTriangle.IsVisible ||
    phaseOne.Points.Select(point => point.Label).Distinct(StringComparer.OrdinalIgnoreCase).Count() !=
    phaseOne.Points.Count)
    throw new Exception("Duplicated geometry was not independent and uniquely named.");

var beforeDelete = GeometryDocumentState.Capture(phaseOne);
int pointCountBeforeDelete = phaseOne.Points.Count;
int figureCountBeforeDelete = phaseOne.Geometry.Count;
if (!GeometryEngine.DeletePoint(phaseOne, triangleA.Id) ||
    phaseOne.Points.Count >= pointCountBeforeDelete || phaseOne.Geometry.Count >= figureCountBeforeDelete)
    throw new Exception("Deleting a source point did not remove dependent objects.");
beforeDelete.Restore(phaseOne);
if (phaseOne.Points.Count != pointCountBeforeDelete || phaseOne.Geometry.Count != figureCountBeforeDelete ||
    phaseOne.Title != "Phase 1 acceptance")
    throw new Exception("Restoring a geometry history state did not undo deletion exactly.");
if (GeometryDocumentIntegrity.Validate(phaseOne).Count != 0)
    throw new Exception("A valid Phase 1 dependency graph failed integrity validation.");

var areaMeasurement = new GeometryItem
{
    Kind = GeometryKind.Measurement,
    Expression = "Area",
    PointIds = [triangleA.Id, triangleB.Id, triangleC.Id]
};
Equal(30, GeometryMeasurementService.Measure(phaseOne, areaMeasurement));
var perimeterMeasurement = new GeometryItem
{
    Kind = GeometryKind.Measurement,
    Expression = "DistanceClosed",
    PointIds = [triangleA.Id, triangleB.Id, triangleC.Id]
};
double expectedPerimeter = 20 + System.Math.Sqrt(40);
Equal(expectedPerimeter, GeometryMeasurementService.Measure(phaseOne, perimeterMeasurement));

var firstCrossingLine = new GeometryItem
{
    Kind = GeometryKind.Line, PointIds = [lineA.Id, lineB.Id]
};
var secondCrossingLine = new GeometryItem
{
    Kind = GeometryKind.Line, PointIds = [lineC.Id, lineD.Id]
};
var crossingCandidates = GeometryIntersectionService.Find(
    construction, firstCrossingLine, secondCrossingLine);
if (crossingCandidates.Count != 1)
    throw new Exception("Line intersection discovery returned an incorrect candidate count.");
Equal(5, crossingCandidates[0].X); Equal(5, crossingCandidates[0].Y);
var horizontalLine = new GeometryItem
{
    Kind = GeometryKind.Line, PointIds = [horizontalA.Id, horizontalB.Id]
};
var firstCircle = new GeometryItem
{
    Kind = GeometryKind.Circle, PointIds = [firstCenter.Id, firstRadius.Id]
};
var lineCircleCandidates = GeometryIntersectionService.Find(
    construction, horizontalLine, firstCircle);
if (lineCircleCandidates.Count != 2)
    throw new Exception("Line-circle discovery did not return both intersections.");
Equal(-5, lineCircleCandidates[0].X); Equal(5, lineCircleCandidates[1].X);

var advanced = new NoteDocument();
var advancedConstruction = new GeometryConstructionService(advanced);
var circleCenter = advancedConstruction.AddFreePoint(0, 0);
var circleRadius = advancedConstruction.AddFreePoint(5, 0);
var externalPoint = advancedConstruction.AddFreePoint(13, 0);
var tangentPoint = new GeometryPoint
{
    Label = GeometryEngine.NextLabel(advanced), Kind = GeometryPointKind.TangentPoint,
    Parents = [externalPoint.Id, circleCenter.Id, circleRadius.Id], Parameter1 = 0,
    Color = GeometryConstructionService.DependentPointColor
};
advanced.Points.Add(tangentPoint);
var resolvedTangent = GeometryEngine.Resolve(advanced, tangentPoint.Id);
double radiusDx = resolvedTangent.X, radiusDy = resolvedTangent.Y;
double tangentDx = externalPoint.X - resolvedTangent.X, tangentDy = externalPoint.Y - resolvedTangent.Y;
Equal(0, radiusDx * tangentDx + radiusDy * tangentDy);
var pointOnTangentCircle = new GeometryPoint
{
    Label = GeometryEngine.NextLabel(advanced), Kind = GeometryPointKind.PointOnCircle,
    Parents = [circleCenter.Id, circleRadius.Id], Parameter1 = System.Math.PI / 2,
    Color = GeometryConstructionService.ConstrainedPointColor
};
advanced.Points.Add(pointOnTangentCircle);
var onCircleTangentHelper = new GeometryPoint
{
    Label = GeometryEngine.NextLabel(advanced), Kind = GeometryPointKind.PerpendicularHelper,
    Parents = [pointOnTangentCircle.Id, circleCenter.Id, pointOnTangentCircle.Id],
    IsVisible = false, ShowLabel = false,
    Color = GeometryConstructionService.DependentPointColor
};
advanced.Points.Add(onCircleTangentHelper);
var resolvedCirclePoint = GeometryEngine.Resolve(advanced, pointOnTangentCircle.Id);
var resolvedOnCircleHelper = GeometryEngine.Resolve(advanced, onCircleTangentHelper.Id);
double onCircleRadiusX = resolvedCirclePoint.X - circleCenter.X;
double onCircleRadiusY = resolvedCirclePoint.Y - circleCenter.Y;
double onCircleTangentX = resolvedOnCircleHelper.X - resolvedCirclePoint.X;
double onCircleTangentY = resolvedOnCircleHelper.Y - resolvedCirclePoint.Y;
Equal(0, onCircleRadiusX * onCircleTangentX + onCircleRadiusY * onCircleTangentY);
if (onCircleTangentX * onCircleTangentX + onCircleTangentY * onCircleTangentY < 0.000001)
    throw new Exception("The tangent at a point on the circle has no drawable direction.");
var inversion = advancedConstruction.AddInversion(externalPoint.Id, circleCenter.Id, circleRadius.Id);
var resolvedInversion = GeometryEngine.Resolve(advanced, inversion.Id);
Equal(25, System.Math.Sqrt(externalPoint.X * externalPoint.X + externalPoint.Y * externalPoint.Y) *
    System.Math.Sqrt(resolvedInversion.X * resolvedInversion.X + resolvedInversion.Y * resolvedInversion.Y));
var opposite = advancedConstruction.AddFreePoint(8, 6);
var rectangleCorner = new GeometryPoint
{
    Label = GeometryEngine.NextLabel(advanced), Kind = GeometryPointKind.RectangleCorner,
    Parents = [circleCenter.Id, opposite.Id]
};
advanced.Points.Add(rectangleCorner);
var resolvedCorner = GeometryEngine.Resolve(advanced, rectangleCorner.Id);
Equal(8, resolvedCorner.X); Equal(0, resolvedCorner.Y);
var fitA = advancedConstruction.AddFreePoint(0, 1);
var fitB = advancedConstruction.AddFreePoint(2, 5);
var fitC = advancedConstruction.AddFreePoint(4, 9);
var fitAnchor = new GeometryPoint
{
    Label = GeometryEngine.NextLabel(advanced), Kind = GeometryPointKind.BestFitAnchor,
    Parents = [fitA.Id, fitB.Id, fitC.Id]
};
advanced.Points.Add(fitAnchor);
var fitDirection = new GeometryPoint
{
    Label = GeometryEngine.NextLabel(advanced), Kind = GeometryPointKind.BestFitDirection,
    Parents = [fitA.Id, fitB.Id, fitC.Id]
};
advanced.Points.Add(fitDirection);
var resolvedAnchor = GeometryEngine.Resolve(advanced, fitAnchor.Id);
var resolvedDirection = GeometryEngine.Resolve(advanced, fitDirection.Id);
Equal(2, resolvedAnchor.X); Equal(5, resolvedAnchor.Y);
Equal(2, (resolvedDirection.Y - resolvedAnchor.Y) / (resolvedDirection.X - resolvedAnchor.X));

advanced.Graphs.Add(new GraphWidget
{
    Expressions = [new GraphExpression { Expression = "a*x^2" }],
    Sliders = [new GraphSlider { Name = "a", Value = 2 }]
});
advanced.ThreeDWorkspaces.Add(new ThreeDWidget
{
    Objects = [new ThreeDObject { Kind = ThreeDObjectKind.Sphere, Radius = 3 }]
});
advanced.StatisticsWorkspaces.Add(new StatisticsWidget { Data = "1,2,3", ChartKind = StatisticsChartKind.BoxPlot });
advanced.CasCells.Add(new CasCell { Operation = "Simplify", Input = "2/4", Output = "1/2" });
advanced.Groups.Add(new GeometryGroup
{
    PointIds = [fitA.Id, fitB.Id]
});
var advancedState = GeometryDocumentState.Capture(advanced);
advanced.Graphs.Clear(); advanced.Groups.Clear(); advanced.ThreeDWorkspaces.Clear();
advanced.StatisticsWorkspaces.Clear(); advanced.CasCells.Clear();
advancedState.Restore(advanced);
if (advanced.Graphs.Count != 1 || advanced.Groups.Count != 1 ||
    advanced.Graphs[0].Sliders[0].Value != 2 || advanced.ThreeDWorkspaces.Count != 1 ||
    advanced.ThreeDWorkspaces[0].Objects[0].Radius != 3 || advanced.StatisticsWorkspaces.Count != 1 ||
    advanced.CasCells.Count != 1)
    throw new Exception("Phase 4 undo state did not deep-copy correctly.");

var brokenDocument = new NoteDocument();
brokenDocument.Points.Add(new GeometryPoint
{
    Kind = GeometryPointKind.Midpoint,
    Parents = [Guid.NewGuid(), Guid.NewGuid()]
});
if (!GeometryDocumentIntegrity.Validate(brokenDocument)
        .Any(issue => issue.Contains("missing parent", StringComparison.OrdinalIgnoreCase)))
    throw new Exception("Dangling geometry dependencies were not detected.");

var brokenGraph = new NoteDocument();
brokenGraph.Graphs.Add(new GraphWidget { XMin = 2, XMax = -2, Width = double.NaN });
if (!GeometryDocumentIntegrity.Validate(brokenGraph)
        .Any(issue => issue.Contains("graph", StringComparison.OrdinalIgnoreCase)))
    throw new Exception("Invalid graph bounds were not detected.");

if (!PageRangeParser.Parse("all", 6).SequenceEqual(new[] { 0, 1, 2, 3, 4, 5 }) ||
    !PageRangeParser.Parse("1, 3-5, 3", 6).SequenceEqual(new[] { 0, 2, 3, 4 }))
    throw new Exception("PDF page range parsing failed.");
try
{
    PageRangeParser.Parse("2-7", 6);
    throw new Exception("Out-of-range PDF pages were accepted.");
}
catch (FormatException) { }

string temporaryRoot = Path.GetFullPath(Path.Combine(
    Path.GetTempPath(), "MathNote-SmokeTests", Guid.NewGuid().ToString("N")));
string systemTemp = Path.GetFullPath(Path.GetTempPath());
if (!temporaryRoot.StartsWith(systemTemp, StringComparison.OrdinalIgnoreCase))
    throw new Exception("Refusing to use a test directory outside the system temp folder.");
try
{
    var store = new LocalNoteStore(temporaryRoot);
    string generatedPdf = Path.Combine(temporaryRoot, "native-import-test.pdf");
    var sourceBitmap = new WriteableBitmap(40, 40, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null);
    PdfPageExporter.ExportPages(
        [new PdfPageExporter.ExportPage(sourceBitmap, 419.53, 595.28)], generatedPdf);
    PdfSourceInfo pdfInfo = await PdfImportService.InspectAsync(generatedPdf);
    if (pdfInfo.PageCount != 1 || System.Math.Abs(pdfInfo.Pages[0].WidthPoints - 419.53) > 1)
        throw new Exception("Native PDF inspection did not preserve physical page size.");
    IReadOnlyList<RenderedPdfPage> renderedPdf = await PdfImportService.RenderAsync(generatedPdf, [0], 800);
    if (renderedPdf.Count != 1 || renderedPdf[0].PngData.Length < 100 ||
        !renderedPdf[0].PngData.Take(8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        throw new Exception("Native PDF rendering did not produce a PNG page.");
    var missingBackground = new NoteDocument
    {
        Title = "Missing background", PageCount = 1, PageLayoutVersion = 1,
        Pages = [new NotebookPage { BackgroundAssetKey = "missing.pdf-page.png", SizeKind = PaperSizeKind.SourcePdf }]
    };
    try
    {
        await store.SaveAsync(new NotePackage(missingBackground, Array.Empty<byte>(),
            new Dictionary<string, byte[]>()));
        throw new Exception("A missing PDF background asset was accepted.");
    }
    catch (InvalidDataException exception) when (exception.Message.Contains("missing PDF background", StringComparison.OrdinalIgnoreCase)) { }
    var persisted = new NoteDocument
    {
        Title = "  Persistence test  ", LayoutVersion = 2, PaperStyleVersion = 3,
        PaperStyle = PaperStyle.Dotted, PageCount = 4, PageLayoutVersion = 1,
        Pages =
        [
            NotebookPage.Create(PaperSizeKind.A4, false, PaperStyle.Dotted),
            NotebookPage.Create(PaperSizeKind.A5, false, PaperStyle.Ruled),
            NotebookPage.Create(PaperSizeKind.Custom, true, PaperStyle.Grid, 720, 432),
            new NotebookPage
            {
                SizeKind = PaperSizeKind.SourcePdf, WidthPoints = 612, HeightPoints = 792,
                PaperStyle = PaperStyle.Plain, BackgroundAssetKey = "pdf-page.png",
                BackgroundSourceName = "source.pdf", BackgroundSourcePage = 3
            }
        ]
    };
    var persistedA = new GeometryPoint { Label = "A", X = 12, Y = 34, IsLocked = true };
    var persistedB = new GeometryPoint { Label = "B", X = 56, Y = 78 };
    persisted.Points.AddRange(new[] { persistedA, persistedB });
    persisted.Geometry.Add(new GeometryItem
    {
        Kind = GeometryKind.Segment, Name = "s_1", ShowLabel = false,
        PointIds = new() { persistedA.Id, persistedB.Id }, Color = "#DC2626", Opacity = 0.7,
        IsVisible = false, IsLocked = true
    });
    persisted.Graphs.Add(new GraphWidget
    {
        Name = "Graph 1", X = 100, Y = 200, Width = 640, Height = 400,
        Expressions = [new GraphExpression { Name = "f_1", Expression = "a*x^2", Color = "#7C3AED" }],
        Sliders = [new GraphSlider { Name = "a", Value = 2 }]
    });
    persisted.ThreeDWorkspaces.Add(new ThreeDWidget
    {
        Name = "Space", Objects = [new ThreeDObject { Kind = ThreeDObjectKind.Plane, X2 = 0, Y2 = 1, Z2 = 0 }]
    });
    persisted.StatisticsWorkspaces.Add(new StatisticsWidget { Data = "2,4,6", ChartKind = StatisticsChartKind.Histogram });
    persisted.CasCells.Add(new CasCell { Operation = "Factor", Input = "x^2-1", Output = "(x-1)(x+1)" });
    persisted.TextWidgets.Add(new TextWidget
    {
        Name = "Value table 1", Kind = TextWidgetKind.ValueTable,
        Text = "x | f_1\n0 | 0", X = 90, Y = 120, Width = 310, Height = 90,
        FontSize = 22, IsBold = true
    });
    persisted.TextWidgets.Add(new TextWidget
    {
        Name = "Equation", Kind = TextWidgetKind.Equation,
        Text = @"\frac{x^2+1}{2}", X = 120, Y = 420, Width = 320, Height = 100
    });
    const string assetKey = "sample.png";
    byte[] imageAsset = [137, 80, 78, 71, 13, 10, 26, 10];
    byte[] pdfPageAsset = [137, 80, 78, 71, 1, 2, 3, 4];
    persisted.ImageWidgets.Add(new ImageWidget
    {
        Name = "Diagram", AssetKey = assetKey, X = 100, Y = 260, Width = 320, Height = 200
    });
    byte[] ink = [1, 2, 3, 4, 5];
    await store.SaveAsync(new NotePackage(persisted, ink,
        new Dictionary<string, byte[]> { [assetKey] = imageAsset, ["pdf-page.png"] = pdfPageAsset }));
    NotePackage? loaded = await store.LoadAsync(persisted.Id);
    if (loaded is null || loaded.Document.Title != "Persistence test" ||
        loaded.Document.PageCount != 4 || loaded.Document.PaperStyle != PaperStyle.Dotted ||
        loaded.Document.Points.Count != 2 || !loaded.Document.Points[0].IsLocked ||
        loaded.Document.Geometry.Count != 1 || loaded.Document.Geometry[0].IsVisible ||
        !loaded.Document.Geometry[0].IsLocked ||
        loaded.Document.Graphs.Count != 1 || loaded.Document.Graphs[0].Expressions.Count != 1 ||
        loaded.Document.Graphs[0].Expressions[0].Name != "f_1" ||
        loaded.Document.Graphs[0].Sliders[0].Value != 2 ||
        loaded.Document.ThreeDWorkspaces.Count != 1 || loaded.Document.ThreeDWorkspaces[0].Objects.Count != 1 ||
        loaded.Document.StatisticsWorkspaces.Count != 1 || loaded.Document.CasCells.Count != 1 ||
        loaded.Document.PageLayoutVersion != 1 || loaded.Document.Pages.Count != 4 ||
        loaded.Document.Pages[1].SizeKind != PaperSizeKind.A5 ||
        loaded.Document.Pages[3].BackgroundSourcePage != 3 ||
        loaded.Document.TextWidgets.Count != 2 || !loaded.Document.TextWidgets[0].IsBold ||
        loaded.Document.TextWidgets[0].Kind != TextWidgetKind.ValueTable ||
        loaded.Document.TextWidgets[0].Name != "Value table 1" ||
        loaded.Document.TextWidgets[1].Kind != TextWidgetKind.Equation ||
        loaded.Document.ImageWidgets.Count != 1 || loaded.Assets is null ||
        !loaded.Assets.TryGetValue(assetKey, out var loadedAsset) || !loadedAsset.SequenceEqual(imageAsset) ||
        !loaded.InkData.SequenceEqual(ink))
        throw new Exception("A saved notebook did not round-trip correctly.");

    string exported = Path.Combine(temporaryRoot, "round-trip.mathnote");
    await store.ExportAsync(persisted.Id, exported);
    NotePackage imported = await store.ImportAsync(exported);
    if (imported.Document.Id == persisted.Id || !imported.Document.Title.EndsWith(" (imported)"))
        throw new Exception("Import must create an independent notebook identity.");
    if ((await store.ListAsync()).Count != 2)
        throw new Exception("The notebook index did not track saved and imported notes.");
    var datedNote = await new NoteService(store).CreateAsync();
    if (datedNote.Document.Title != VietnamTime.NotebookTitle(datedNote.Document.CreatedUtc))
        throw new Exception("New notebooks are not named from their Hanoi creation time.");
}
finally
{
    SqliteConnection.ClearAllPools();
    if (Directory.Exists(temporaryRoot)) Directory.Delete(temporaryRoot, recursive: true);
}
Console.WriteLine("All MathNote smoke tests passed.");
Environment.Exit(0);
