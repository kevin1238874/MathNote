using System.Globalization;

namespace MathNote.Math;

public sealed record DescriptiveStatistics(
    int Count, double Mean, double Median, double Minimum, double Maximum,
    double Variance, double StandardDeviation, double FirstQuartile, double ThirdQuartile);

public sealed record HistogramBin(double Start, double End, int Count);
public sealed record LinearRegression(double Slope, double Intercept, double RSquared);

/// <summary>Deterministic, dependency-free statistics used by the embedded data workspace.</summary>
public static class StatisticsService
{
    public static IReadOnlyList<double> ParseSeries(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new FormatException("Enter numeric data.");
        var result = new List<double>();
        foreach (string token in text.Split([',', ';', '\n', '\r', '\t', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) &&
                !double.TryParse(token, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
                throw new FormatException($"'{token}' is not a valid number.");
            if (!double.IsFinite(value)) throw new FormatException("Statistics data must be finite.");
            result.Add(value);
        }
        if (result.Count == 0) throw new FormatException("Enter numeric data.");
        return result;
    }

    public static IReadOnlyList<(double X, double Y)> ParsePairs(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new FormatException("Enter x,y pairs, one pair per line.");
        var pairs = new List<(double X, double Y)>();
        foreach (string rawLine in text.Split(['\n', '\r', ';'], StringSplitOptions.RemoveEmptyEntries))
        {
            string[] values = rawLine.Trim().Split([',', '\t', ' '], StringSplitOptions.RemoveEmptyEntries);
            if (values.Length != 2 ||
                !double.TryParse(values[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x) ||
                !double.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y) ||
                !double.IsFinite(x) || !double.IsFinite(y))
                throw new FormatException($"'{rawLine.Trim()}' is not a valid x,y pair.");
            pairs.Add((x, y));
        }
        if (pairs.Count < 2) throw new FormatException("Enter at least two x,y pairs.");
        return pairs;
    }

    public static DescriptiveStatistics Describe(IEnumerable<double> source)
    {
        double[] values = source.Where(double.IsFinite).OrderBy(value => value).ToArray();
        if (values.Length == 0) throw new ArgumentException("At least one finite value is required.", nameof(source));
        double mean = values.Average();
        double variance = values.Length == 1 ? 0 : values.Sum(value => (value - mean) * (value - mean)) / (values.Length - 1);
        return new DescriptiveStatistics(values.Length, mean, Quantile(values, 0.5), values[0], values[^1],
            variance, System.Math.Sqrt(variance), Quantile(values, 0.25), Quantile(values, 0.75));
    }

    public static IReadOnlyList<HistogramBin> Histogram(IEnumerable<double> source, int? binCount = null)
    {
        double[] values = source.Where(double.IsFinite).ToArray();
        if (values.Length == 0) throw new ArgumentException("At least one finite value is required.", nameof(source));
        double minimum = values.Min(), maximum = values.Max();
        int count = System.Math.Clamp(binCount ?? (int)System.Math.Ceiling(System.Math.Sqrt(values.Length)), 1, 80);
        if (maximum == minimum) return [new HistogramBin(minimum - 0.5, maximum + 0.5, values.Length)];
        double width = (maximum - minimum) / count;
        var bins = Enumerable.Range(0, count)
            .Select(index => new HistogramBin(minimum + index * width, minimum + (index + 1) * width, 0)).ToArray();
        var counts = new int[count];
        foreach (double value in values)
            counts[System.Math.Min(count - 1, (int)((value - minimum) / width))]++;
        return bins.Select((bin, index) => bin with { Count = counts[index] }).ToArray();
    }

    public static LinearRegression Regress(IEnumerable<(double X, double Y)> source)
    {
        var values = source.Where(value => double.IsFinite(value.X) && double.IsFinite(value.Y)).ToArray();
        if (values.Length < 2) throw new ArgumentException("At least two finite points are required.", nameof(source));
        double meanX = values.Average(value => value.X), meanY = values.Average(value => value.Y);
        double denominator = values.Sum(value => (value.X - meanX) * (value.X - meanX));
        if (denominator <= 1e-20) throw new InvalidOperationException("Regression requires at least two distinct x values.");
        double slope = values.Sum(value => (value.X - meanX) * (value.Y - meanY)) / denominator;
        double intercept = meanY - slope * meanX;
        double total = values.Sum(value => (value.Y - meanY) * (value.Y - meanY));
        double residual = values.Sum(value =>
        {
            double error = value.Y - (slope * value.X + intercept);
            return error * error;
        });
        double rSquared = total <= 1e-20 ? (residual <= 1e-20 ? 1 : 0) : 1 - residual / total;
        return new LinearRegression(slope, intercept, System.Math.Clamp(rSquared, 0, 1));
    }

    public static double NormalPdf(double x, double mean = 0, double standardDeviation = 1)
    {
        if (!(standardDeviation > 0) || !double.IsFinite(standardDeviation))
            throw new ArgumentOutOfRangeException(nameof(standardDeviation));
        double z = (x - mean) / standardDeviation;
        return System.Math.Exp(-0.5 * z * z) / (standardDeviation * System.Math.Sqrt(2 * System.Math.PI));
    }

    public static double NormalCdf(double x, double mean = 0, double standardDeviation = 1)
    {
        if (!(standardDeviation > 0) || !double.IsFinite(standardDeviation))
            throw new ArgumentOutOfRangeException(nameof(standardDeviation));
        return 0.5 * (1 + Erf((x - mean) / (standardDeviation * System.Math.Sqrt(2))));
    }

    public static double BinomialPmf(int successes, int trials, double probability)
    {
        if (trials < 0 || successes < 0 || successes > trials || probability is < 0 or > 1)
            return 0;
        if (probability == 0) return successes == 0 ? 1 : 0;
        if (probability == 1) return successes == trials ? 1 : 0;
        double logCombination = LogFactorial(trials) - LogFactorial(successes) - LogFactorial(trials - successes);
        return System.Math.Exp(logCombination + successes * System.Math.Log(probability) +
            (trials - successes) * System.Math.Log(1 - probability));
    }

    public static double BinomialCdf(int successes, int trials, double probability)
    {
        if (successes < 0) return 0;
        if (successes >= trials) return 1;
        double sum = 0;
        for (int index = 0; index <= successes; index++) sum += BinomialPmf(index, trials, probability);
        return System.Math.Clamp(sum, 0, 1);
    }

    private static double Quantile(IReadOnlyList<double> sorted, double probability)
    {
        if (sorted.Count == 1) return sorted[0];
        double position = probability * (sorted.Count - 1);
        int lower = (int)System.Math.Floor(position), upper = (int)System.Math.Ceiling(position);
        double fraction = position - lower;
        return sorted[lower] + (sorted[upper] - sorted[lower]) * fraction;
    }

    // Abramowitz-Stegun 7.1.26, max error about 1.5e-7.
    private static double Erf(double value)
    {
        double sign = System.Math.Sign(value);
        double x = System.Math.Abs(value);
        double t = 1 / (1 + 0.3275911 * x);
        double polynomial = (((((1.061405429 * t - 1.453152027) * t) + 1.421413741) * t -
            0.284496736) * t + 0.254829592) * t;
        return sign * (1 - polynomial * System.Math.Exp(-x * x));
    }

    private static double LogFactorial(int value)
    {
        double result = 0;
        for (int index = 2; index <= value; index++) result += System.Math.Log(index);
        return result;
    }
}
