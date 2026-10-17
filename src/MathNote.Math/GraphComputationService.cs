namespace MathNote.Math;

public readonly record struct GraphPoint(double X, double Y);

public sealed record GraphCurve(IReadOnlyList<IReadOnlyList<GraphPoint>> Segments);

public enum VariationTrend { Increasing, Decreasing, Constant, Undefined, Uncertain }

public enum VariationLimitKind { Finite, PositiveInfinity, NegativeInfinity, Undefined }

public readonly record struct VariationLimit(VariationLimitKind Kind, double Value = double.NaN)
{
    public static VariationLimit Finite(double value) => new(VariationLimitKind.Finite, value);
    public static VariationLimit PositiveInfinity => new(VariationLimitKind.PositiveInfinity);
    public static VariationLimit NegativeInfinity => new(VariationLimitKind.NegativeInfinity);
    public static VariationLimit Undefined => new(VariationLimitKind.Undefined);
}

public sealed record VariationBoundary(double X, double Y, bool IsDefined,
    bool IsStationary, bool IsDiscontinuity, bool IsNonDifferentiable,
    VariationLimit LeftLimit, VariationLimit RightLimit);

public sealed record VariationInterval(double Start, double End, VariationTrend Trend);

public sealed record FunctionVariationTable(IReadOnlyList<VariationBoundary> Boundaries,
    IReadOnlyList<VariationInterval> Intervals);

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
            bool finiteLeft = double.IsFinite(left);
            bool finiteRight = double.IsFinite(right);
            bool divergent = (!double.IsFinite(center) && (finiteLeft || finiteRight)) ||
                (double.IsFinite(left) && double.IsFinite(right) &&
                 System.Math.Abs(left) > 100 && System.Math.Abs(right) > 100 &&
                 System.Math.Abs(left - right) > 100);
            if (!divergent || candidates.Any(value => System.Math.Abs(value - x) < step * 3)) continue;
            candidates.Add(x);
        }
        return candidates;
    }

    /// <summary>
    /// Builds a numerical variation table from stationary points, discontinuities and
    /// the sign of f'. A stationary point remains in the table even when the sign does
    /// not change (for example x³ at zero), so callers must not infer an extremum from
    /// f'(x)=0 alone.
    /// </summary>
    public static FunctionVariationTable VariationTable(RealExpression expression,
        double xMin, double xMax, IReadOnlyDictionary<string, double>? parameters = null)
    {
        if (double.IsNaN(xMin) || double.IsNaN(xMax) || double.IsPositiveInfinity(xMin) ||
            double.IsNegativeInfinity(xMax) || !(xMax > xMin))
            throw new ArgumentOutOfRangeException(nameof(xMax), "The variation range must be increasing.");

        (double scanMin, double scanMax) = FiniteAnalysisRange(xMin, xMax);
        double span = scanMax - scanMin;
        double merge = System.Math.Max(1e-7, span / 12000);
        double DerivativeAt(double x) => Derivative(expression, x, parameters);

        var discontinuities = VerticalAsymptotes(expression, scanMin, scanMax, parameters).ToList();
        var structuralCandidates = new List<double>();
        var structuralDiscontinuities = new List<double>();
        var nonDifferentiable = new List<double>();
        foreach (ExpressionEvaluator.FeatureProbe probe in
                 ExpressionEvaluator.CreateFeatureProbes(expression, parameters))
        {
            IReadOnlyList<double> roots = FindZeros(probe.Evaluate, scanMin, scanMax);
            if (probe.Kind == ExpressionEvaluator.FeatureKind.DomainBoundary)
                structuralCandidates.AddRange(roots);
            else
                nonDifferentiable.AddRange(roots);
        }

        foreach (double candidate in MergeFinite(structuralCandidates, scanMin, scanMax, merge))
        {
            double epsilon = System.Math.Max(1e-7,
                System.Math.Max(1, System.Math.Abs(candidate)) * 1e-6);
            double center = expression.Evaluate(candidate, parameters);
            double left = expression.Evaluate(candidate - epsilon, parameters);
            double right = expression.Evaluate(candidate + epsilon, parameters);
            double valueScale = System.Math.Max(1,
                new[] { center, left, right }.Where(double.IsFinite).Select(System.Math.Abs).DefaultIfEmpty(1).Max());
            bool continuous = double.IsFinite(center) && double.IsFinite(left) && double.IsFinite(right) &&
                System.Math.Abs(left - center) <= valueScale * 1e-3 &&
                System.Math.Abs(right - center) <= valueScale * 1e-3;
            if (!continuous)
            {
                structuralDiscontinuities.Add(candidate);
                discontinuities.Add(candidate);
                continue;
            }

            double derivativeOffset = System.Math.Max(1e-3,
                System.Math.Max(1, System.Math.Abs(candidate)) * 1e-3);
            double leftDerivative = DerivativeAt(candidate - derivativeOffset);
            double rightDerivative = DerivativeAt(candidate + derivativeOffset);
            if (!double.IsFinite(leftDerivative) || !double.IsFinite(rightDerivative) ||
                System.Math.Abs(leftDerivative - rightDerivative) > 1e-3 *
                System.Math.Max(1, System.Math.Max(System.Math.Abs(leftDerivative), System.Math.Abs(rightDerivative))))
                nonDifferentiable.Add(candidate);
        }

        // Catch domain edges that are not represented by an algebraic probe. This
        // covers evaluator overflow and one-sided domains while structural probes
        // above retain removable holes that sampling alone can never see.
        const int domainSamples = 4800;
        double domainStep = span / domainSamples;
        double previousX = scanMin;
        bool previousFinite = double.IsFinite(expression.Evaluate(previousX, parameters));
        for (int index = 1; index <= domainSamples; index++)
        {
            double x = index == domainSamples ? scanMax : scanMin + index * domainStep;
            bool finite = double.IsFinite(expression.Evaluate(x, parameters));
            if (finite != previousFinite)
            {
                double left = previousX, right = x;
                bool leftFinite = previousFinite;
                for (int iteration = 0; iteration < 52; iteration++)
                {
                    double middle = (left + right) / 2;
                    bool middleFinite = double.IsFinite(expression.Evaluate(middle, parameters));
                    if (middleFinite == leftFinite) left = middle; else right = middle;
                }
                discontinuities.Add((left + right) / 2);
            }
            previousX = x;
            previousFinite = finite;
        }

        discontinuities = MergeFinite(discontinuities, scanMin, scanMax, merge);
        foreach (double exact in structuralDiscontinuities)
        {
            int nearest = discontinuities.FindIndex(value => System.Math.Abs(value - exact) <= merge * 6);
            if (nearest >= 0) discontinuities[nearest] = exact;
        }
        discontinuities.Sort();
        nonDifferentiable = MergeFinite(nonDifferentiable, scanMin, scanMax, merge)
            .Where(value => !Near(discontinuities, value, merge * 3)).ToList();

        var stationary = FindZeros(DerivativeAt, scanMin + merge, scanMax - merge)
            .Where(x => double.IsFinite(expression.Evaluate(x, parameters)))
            .Where(x => !Near(discontinuities, x, merge * 3) &&
                        !Near(nonDifferentiable, x, merge * 3))
            .ToList();

        var finitePositions = MergeFinite(
            discontinuities.Concat(nonDifferentiable).Concat(stationary), scanMin, scanMax, merge);
        var positions = new List<double> { xMin };
        positions.AddRange(finitePositions.Where(value => value > xMin && value < xMax));
        positions.Add(xMax);

        var boundaries = new List<VariationBoundary>();
        foreach (double x in positions)
        {
            bool finiteX = double.IsFinite(x);
            double y = finiteX ? expression.Evaluate(x, parameters) : double.NaN;
            bool discontinuity = finiteX && Near(discontinuities, x, merge * 3);
            bool nonSmooth = finiteX && Near(nonDifferentiable, x, merge * 3) && !discontinuity;
            bool stationaryPoint = finiteX && Near(stationary, x, merge * 3) && !discontinuity && !nonSmooth;
            bool defined = finiteX && double.IsFinite(y) && !discontinuity;

            VariationLimit leftLimit;
            VariationLimit rightLimit;
            if (double.IsNegativeInfinity(x))
            {
                leftLimit = VariationLimit.Undefined;
                rightLimit = EstimateInfinityLimit(expression, -1, scanMin, parameters);
            }
            else if (double.IsPositiveInfinity(x))
            {
                leftLimit = EstimateInfinityLimit(expression, 1, scanMax, parameters);
                rightLimit = VariationLimit.Undefined;
            }
            else if (!discontinuity && !nonSmooth && double.IsFinite(y))
            {
                leftLimit = rightLimit = VariationLimit.Finite(y);
            }
            else
            {
                leftLimit = EstimateOneSidedLimit(expression, x, -1, span, parameters);
                rightLimit = EstimateOneSidedLimit(expression, x, 1, span, parameters);
            }

            boundaries.Add(new VariationBoundary(x, y, defined, stationaryPoint,
                discontinuity, nonSmooth, leftLimit, rightLimit));
        }

        var intervals = new List<VariationInterval>();
        for (int index = 0; index + 1 < boundaries.Count; index++)
        {
            double start = boundaries[index].X, end = boundaries[index + 1].X;
            double[] samples = IntervalSamples(start, end);
            int positive = 0, negative = 0, nearZero = 0, finiteDerivative = 0, finiteFunction = 0;
            foreach (double x in samples)
            {
                double y = expression.Evaluate(x, parameters);
                if (!double.IsFinite(y)) continue;
                finiteFunction++;
                double derivative = DerivativeAt(x);
                if (!double.IsFinite(derivative)) continue;
                finiteDerivative++;
                double tolerance = 1e-7 * System.Math.Max(1, System.Math.Abs(y));
                if (derivative > tolerance) positive++;
                else if (derivative < -tolerance) negative++;
                else nearZero++;
            }

            int agreement = System.Math.Max(2, (int)System.Math.Ceiling(finiteDerivative * .65));
            VariationTrend trend = finiteFunction < System.Math.Max(2, samples.Length / 2)
                ? VariationTrend.Undefined
                : finiteDerivative == 0 ? VariationTrend.Uncertain
                : positive >= agreement ? VariationTrend.Increasing
                : negative >= agreement ? VariationTrend.Decreasing
                : nearZero >= agreement ? VariationTrend.Constant
                : VariationTrend.Uncertain;
            intervals.Add(new VariationInterval(start, end, trend));
        }
        return new FunctionVariationTable(boundaries, intervals);
    }

    private static (double Minimum, double Maximum) FiniteAnalysisRange(double minimum, double maximum)
    {
        const double defaultRadius = 64;
        if (double.IsNegativeInfinity(minimum) && double.IsPositiveInfinity(maximum))
            return (-defaultRadius, defaultRadius);
        if (double.IsNegativeInfinity(minimum))
        {
            double radius = System.Math.Max(defaultRadius, System.Math.Abs(maximum) * 2 + 8);
            return (maximum - radius, maximum);
        }
        if (double.IsPositiveInfinity(maximum))
        {
            double radius = System.Math.Max(defaultRadius, System.Math.Abs(minimum) * 2 + 8);
            return (minimum, minimum + radius);
        }
        return (minimum, maximum);
    }

    private static List<double> MergeFinite(IEnumerable<double> values, double minimum,
        double maximum, double tolerance)
    {
        var result = new List<double>();
        foreach (double value in values.Where(double.IsFinite).Where(value =>
                     value > minimum + tolerance && value < maximum - tolerance).OrderBy(value => value))
        {
            if (result.Count == 0 || System.Math.Abs(result[^1] - value) > tolerance * 3)
                result.Add(value);
            else
                result[^1] = (result[^1] + value) / 2;
        }
        return result;
    }

    private static bool Near(IReadOnlyList<double> values, double value, double tolerance) =>
        values.Any(candidate => System.Math.Abs(candidate - value) <= tolerance);

    private static double[] IntervalSamples(double start, double end)
    {
        if (double.IsNegativeInfinity(start) && double.IsPositiveInfinity(end))
            return [-32, -12, -4, -1, 0, 1, 4, 12, 32];
        if (double.IsNegativeInfinity(start))
        {
            double scale = System.Math.Max(1, System.Math.Abs(end) + 1);
            return [end - 32 * scale, end - 12 * scale, end - 5 * scale,
                end - 2 * scale, end - scale, end - .4 * scale, end - .12 * scale];
        }
        if (double.IsPositiveInfinity(end))
        {
            double scale = System.Math.Max(1, System.Math.Abs(start) + 1);
            return [start + .12 * scale, start + .4 * scale, start + scale,
                start + 2 * scale, start + 5 * scale, start + 12 * scale, start + 32 * scale];
        }
        return Enumerable.Range(1, 9).Select(index => start + (end - start) * index / 10).ToArray();
    }

    private static VariationLimit EstimateOneSidedLimit(RealExpression expression, double boundary,
        int direction, double span, IReadOnlyDictionary<string, double>? parameters)
    {
        double initial = System.Math.Max(1e-3, System.Math.Min(span / 40,
            System.Math.Max(1, System.Math.Abs(boundary)) * .08));
        var values = new List<double>();
        for (int index = 0; index < 9; index++)
        {
            double distance = initial * System.Math.Pow(.2, index);
            values.Add(expression.Evaluate(boundary + direction * distance, parameters));
        }
        return ClassifyLimit(values);
    }

    private static VariationLimit EstimateInfinityLimit(RealExpression expression, int direction,
        double scanEdge, IReadOnlyDictionary<string, double>? parameters)
    {
        double radius = System.Math.Max(8, System.Math.Abs(scanEdge));
        var values = new List<double>();
        for (int index = 0; index < 7; index++)
            values.Add(expression.Evaluate(direction * radius * System.Math.Pow(2, index), parameters));
        return ClassifyLimit(values);
    }

    private static VariationLimit ClassifyLimit(IReadOnlyList<double> rawValues)
    {
        var values = rawValues.Where(double.IsFinite).ToList();
        if (values.Count < rawValues.Count * .6 || values.Count < 3) return VariationLimit.Undefined;
        double last = values[^1];
        double scale = System.Math.Max(1, System.Math.Abs(last));
        double lastDifference = System.Math.Abs(values[^1] - values[^2]);
        double previousDifference = System.Math.Abs(values[^2] - values[^3]);
        if (lastDifference <= 1e-5 * scale ||
            lastDifference < previousDifference * .8 && lastDifference <= 1e-3 * scale)
            return VariationLimit.Finite(last);

        bool sameSign = values.All(value => value == 0 || System.Math.Sign(value) == System.Math.Sign(last));
        bool growing = values.Zip(values.Skip(1), (first, second) =>
                System.Math.Abs(second) >= System.Math.Abs(first) * .98).Count(value => value) >= values.Count - 2;
        bool clearlyUnbounded = System.Math.Abs(last) > System.Math.Max(100,
            System.Math.Abs(values[0]) * 4) ||
            (growing && lastDifference >= previousDifference * .65 &&
             System.Math.Abs(last) > System.Math.Abs(values[0]) * 1.5);
        if (sameSign && growing && clearlyUnbounded)
            return last >= 0 ? VariationLimit.PositiveInfinity : VariationLimit.NegativeInfinity;
        return VariationLimit.Undefined;
    }

    private static void ValidateRange(double xMin, double xMax, double yMin, double yMax)
    {
        if (!double.IsFinite(xMin) || !double.IsFinite(xMax) || xMax <= xMin ||
            !double.IsFinite(yMin) || !double.IsFinite(yMax) || yMax <= yMin)
            throw new ArgumentOutOfRangeException(nameof(xMax), "Graph range must be finite and increasing.");
    }
}
