namespace MathNote.Math;

public readonly record struct GraphPoint(double X, double Y);

public sealed record GraphCurve(IReadOnlyList<IReadOnlyList<GraphPoint>> Segments);

/// <summary>Numerical graph operations shared by the renderer and automated tests.</summary>
public static class GraphComputationService
{
    public static GraphCurve Sample(RealExpression expression,
        double xMin, double xMax, double yMin, double yMax,
        IReadOnlyDictionary<string, double>? parameters = null, int pixelWidth = 700)
    {
        ValidateRange(xMin, xMax, yMin, yMax);
        int count = System.Math.Clamp(pixelWidth * 2, 160, 4000);
        double step = (xMax - xMin) / count;
        double visibleHeight = yMax - yMin;
        var result = new List<IReadOnlyList<GraphPoint>>();
        var current = new List<GraphPoint>();
        GraphPoint? previous = null;
        for (int index = 0; index <= count; index++)
        {
            double x = index == count ? xMax : xMin + index * step;
            double y = expression.Evaluate(x, parameters);
            bool discontinuity = !double.IsFinite(y) || System.Math.Abs(y) > visibleHeight * 1_000_000;
            if (!discontinuity && previous is GraphPoint before)
            {
                double jump = System.Math.Abs(y - before.Y);
                discontinuity = jump > visibleHeight * 3 &&
                    (System.Math.Abs(y) > visibleHeight || System.Math.Abs(before.Y) > visibleHeight);
                if (!discontinuity)
                {
                    double midpointY = expression.Evaluate((x + before.X) / 2, parameters);
                    double linearMidpoint = (y + before.Y) / 2;
                    discontinuity = !double.IsFinite(midpointY) ||
                        System.Math.Abs(midpointY - linearMidpoint) > visibleHeight * 2;
                }
            }
            if (discontinuity)
            {
                if (current.Count > 1) result.Add(current);
                current = new List<GraphPoint>();
                previous = null;
                continue;
            }
            var point = new GraphPoint(x, y);
            current.Add(point);
            previous = point;
        }
        if (current.Count > 1) result.Add(current);
        return new GraphCurve(result);
    }

    public static IReadOnlyList<GraphPoint> Roots(RealExpression expression, double xMin, double xMax,
        IReadOnlyDictionary<string, double>? parameters = null) =>
        Crossings(expression, null, xMin, xMax, parameters);

    public static IReadOnlyList<GraphPoint> Intersections(RealExpression first, RealExpression second,
        double xMin, double xMax, IReadOnlyDictionary<string, double>? parameters = null) =>
        Crossings(first, second, xMin, xMax, parameters);

    private static IReadOnlyList<GraphPoint> Crossings(RealExpression first, RealExpression? second,
        double xMin, double xMax, IReadOnlyDictionary<string, double>? parameters)
    {
        if (!(xMax > xMin)) throw new ArgumentOutOfRangeException(nameof(xMax));
        double Evaluate(double x) => first.Evaluate(x, parameters) - (second?.Evaluate(x, parameters) ?? 0);
        return FindZeros(Evaluate, xMin, xMax)
            .Select(x => new GraphPoint(x, first.Evaluate(x, parameters)))
            .Where(point => double.IsFinite(point.Y)).ToList();
    }

    private static IReadOnlyList<double> FindZeros(Func<double, double> evaluate, double xMin, double xMax)
    {
        const int samples = 2400;
        double step = (xMax - xMin) / samples;
        var xValues = new double[samples + 1];
        var yValues = new double[samples + 1];
        for (int index = 0; index <= samples; index++)
        {
            double x = index == samples ? xMax : xMin + index * step;
            xValues[index] = x;
            yValues[index] = evaluate(x);
        }

        var roots = new List<double>();
        void Add(double root)
        {
            if (!double.IsFinite(root)) return;
            double mergeTolerance = System.Math.Max(1e-8, step * 0.35);
            if (roots.Any(value => System.Math.Abs(value - root) <= mergeTolerance)) return;
            roots.Add(root);
        }

        for (int index = 0; index <= samples; index++)
            if (double.IsFinite(yValues[index]) && yValues[index] == 0) Add(xValues[index]);

        // Ordinary crossings are bracketed and refined with bisection.
        for (int index = 1; index <= samples; index++)
        {
            double leftY = yValues[index - 1], rightY = yValues[index];
            if (!double.IsFinite(leftY) || !double.IsFinite(rightY) || leftY == 0 || rightY == 0 ||
                System.Math.Sign(leftY) == System.Math.Sign(rightY)) continue;
            double left = xValues[index - 1], right = xValues[index];
            for (int iteration = 0; iteration < 64; iteration++)
            {
                double middle = (left + right) / 2;
                double middleY = evaluate(middle);
                if (!double.IsFinite(middleY)) break;
                if (middleY == 0) { left = right = middle; break; }
                if (System.Math.Sign(middleY) == System.Math.Sign(leftY))
                { left = middle; leftY = middleY; }
                else right = middle;
            }
            Add((left + right) / 2);
        }

        // Even-multiplicity roots touch the axis without changing sign. Detect a
        // local minimum of |f| and refine it before applying a scale-aware test.
        for (int index = 1; index < samples; index++)
        {
            double previous = yValues[index - 1], current = yValues[index], next = yValues[index + 1];
            if (!double.IsFinite(previous) || !double.IsFinite(current) || !double.IsFinite(next) ||
                System.Math.Abs(current) > System.Math.Abs(previous) ||
                System.Math.Abs(current) > System.Math.Abs(next)) continue;
            double left = xValues[index - 1], right = xValues[index + 1];
            for (int iteration = 0; iteration < 64; iteration++)
            {
                double firstThird = left + (right - left) / 3;
                double secondThird = right - (right - left) / 3;
                double firstValue = System.Math.Abs(evaluate(firstThird));
                double secondValue = System.Math.Abs(evaluate(secondThird));
                if (!double.IsFinite(firstValue) || !double.IsFinite(secondValue)) break;
                if (firstValue <= secondValue) right = secondThird;
                else left = firstThird;
            }
            double candidate = (left + right) / 2;
            double candidateValue = System.Math.Abs(evaluate(candidate));
            double localScale = System.Math.Max(System.Math.Abs(previous), System.Math.Abs(next));
            double tolerance = 1e-12 + localScale * 1e-7;
            if (double.IsFinite(candidateValue) && candidateValue <= tolerance) Add(candidate);
        }
        roots.Sort();
        return roots;
    }

    public static IReadOnlyList<GraphPoint> Extrema(RealExpression expression, double xMin, double xMax,
        IReadOnlyDictionary<string, double>? parameters = null)
    {
        if (!(xMax > xMin)) throw new ArgumentOutOfRangeException(nameof(xMax));
        const int samples = 1600;
        double step = (xMax - xMin) / samples;
        var result = new List<GraphPoint>();
        double y0 = expression.Evaluate(xMin, parameters);
        double y1 = expression.Evaluate(xMin + step, parameters);
        for (int i = 2; i <= samples; i++)
        {
            double x = xMin + i * step;
            double y2 = expression.Evaluate(x, parameters);
            if (double.IsFinite(y0) && double.IsFinite(y1) && double.IsFinite(y2) &&
                ((y1 > y0 && y1 > y2) || (y1 < y0 && y1 < y2)))
            {
                bool maximum = y1 > y0 && y1 > y2;
                double left = x - 2 * step, right = x;
                for (int iteration = 0; iteration < 56; iteration++)
                {
                    double firstThird = left + (right - left) / 3;
                    double secondThird = right - (right - left) / 3;
                    double firstValue = expression.Evaluate(firstThird, parameters);
                    double secondValue = expression.Evaluate(secondThird, parameters);
                    if (!double.IsFinite(firstValue) || !double.IsFinite(secondValue)) break;
                    bool keepLeft = maximum ? firstValue >= secondValue : firstValue <= secondValue;
                    if (keepLeft) right = secondThird; else left = firstThird;
                }
                double extremumX = (left + right) / 2;
                double extremumY = expression.Evaluate(extremumX, parameters);
                if (double.IsFinite(extremumY) && (result.Count == 0 ||
                    System.Math.Abs(result[^1].X - extremumX) > step * 2))
                    result.Add(new GraphPoint(extremumX, extremumY));
            }
            y0 = y1; y1 = y2;
        }
        return result;
    }

    public static double Derivative(RealExpression expression, double x,
        IReadOnlyDictionary<string, double>? parameters = null)
    {
        double h = System.Math.Max(1e-5, System.Math.Max(1, System.Math.Abs(x)) * 1e-4);
        double plusTwo = expression.Evaluate(x + 2 * h, parameters);
        double plusOne = expression.Evaluate(x + h, parameters);
        double minusOne = expression.Evaluate(x - h, parameters);
        double minusTwo = expression.Evaluate(x - 2 * h, parameters);
        if (!double.IsFinite(plusTwo) || !double.IsFinite(plusOne) ||
            !double.IsFinite(minusOne) || !double.IsFinite(minusTwo)) return double.NaN;
        return (-plusTwo + 8 * plusOne - 8 * minusOne + minusTwo) / (12 * h);
    }

    public static double Integral(RealExpression expression, double start, double end,
        IReadOnlyDictionary<string, double>? parameters = null, int intervals = 800)
    {
        intervals = System.Math.Clamp(intervals, 20, 10000);
        if ((intervals & 1) == 1) intervals++;
        double h = (end - start) / intervals;
        double sum = expression.Evaluate(start, parameters) + expression.Evaluate(end, parameters);
        for (int i = 1; i < intervals; i++)
        {
            double value = expression.Evaluate(start + i * h, parameters);
            if (!double.IsFinite(value)) return double.NaN;
            sum += (i & 1) == 0 ? 2 * value : 4 * value;
        }
        return sum * h / 3;
    }

    public static IReadOnlyList<GraphPoint> ValueTable(RealExpression expression, double start,
        double end, double step, IReadOnlyDictionary<string, double>? parameters = null)
    {
        if (!double.IsFinite(start) || !double.IsFinite(end) || !double.IsFinite(step) ||
            end < start || step <= 0) throw new ArgumentOutOfRangeException(nameof(step));
        int count = System.Math.Min(2000, (int)System.Math.Floor((end - start) / step) + 1);
        var result = new List<GraphPoint>(count);
        for (int index = 0; index < count; index++)
        {
            double x = index == count - 1 ? System.Math.Min(end, start + index * step) : start + index * step;
            result.Add(new GraphPoint(x, expression.Evaluate(x, parameters)));
        }
        return result;
    }

    public static IReadOnlyList<GraphPoint> InflectionPoints(RealExpression expression,
        double xMin, double xMax, IReadOnlyDictionary<string, double>? parameters = null)
    {
        if (!(xMax > xMin)) throw new ArgumentOutOfRangeException(nameof(xMax));
        double span = xMax - xMin;
        double Second(double x)
        {
            double h = System.Math.Max(1e-4, span / 20000);
            double left = expression.Evaluate(x - h, parameters), middle = expression.Evaluate(x, parameters), right = expression.Evaluate(x + h, parameters);
            return double.IsFinite(left) && double.IsFinite(middle) && double.IsFinite(right)
                ? (left - 2 * middle + right) / (h * h) : double.NaN;
        }
        var zeros = FindZeros(Second, xMin + span / 5000, xMax - span / 5000);
        var result = new List<GraphPoint>();
        foreach (double x in zeros)
        {
            double epsilon = span / 3000;
            double before = Second(x - epsilon), after = Second(x + epsilon);
            double y = expression.Evaluate(x, parameters);
            if (double.IsFinite(before) && double.IsFinite(after) && double.IsFinite(y) &&
                System.Math.Sign(before) != System.Math.Sign(after)) result.Add(new GraphPoint(x, y));
        }
        return result;
    }

    public static IReadOnlyList<double> VerticalAsymptotes(RealExpression expression,
        double xMin, double xMax, IReadOnlyDictionary<string, double>? parameters = null)
    {
        if (!(xMax > xMin)) throw new ArgumentOutOfRangeException(nameof(xMax));
        const int samples = 3000;
        double step = (xMax - xMin) / samples;
        var candidates = new List<double>();
        for (int index = 1; index < samples; index++)
        {
            double x = xMin + index * step;
            double left = expression.Evaluate(x - step * .35, parameters);
            double right = expression.Evaluate(x + step * .35, parameters);
            double center = expression.Evaluate(x, parameters);
            bool divergent = !double.IsFinite(center) ||
                (double.IsFinite(left) && double.IsFinite(right) &&
                 System.Math.Abs(left) > 100 && System.Math.Abs(right) > 100 &&
                 System.Math.Abs(left - right) > 100);
            if (!divergent || candidates.Any(value => System.Math.Abs(value - x) < step * 3)) continue;
            candidates.Add(x);
        }
        return candidates;
    }

    private static void ValidateRange(double xMin, double xMax, double yMin, double yMax)
    {
        if (!double.IsFinite(xMin) || !double.IsFinite(xMax) || xMax <= xMin ||
            !double.IsFinite(yMin) || !double.IsFinite(yMax) || yMax <= yMin)
            throw new ArgumentOutOfRangeException(nameof(xMax), "Graph range must be finite and increasing.");
    }
}
