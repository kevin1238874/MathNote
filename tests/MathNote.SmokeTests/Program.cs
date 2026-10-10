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
Console.WriteLine("All MathNote smoke tests passed.");
