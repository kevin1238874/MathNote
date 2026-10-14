using System.Globalization;

namespace MathNote.Math;

public sealed record DescriptiveStatistics(
    int Count, double Mean, double Median, double Minimum, double Maximum,
    double Variance, double StandardDeviation, double FirstQuartile, double ThirdQuartile);

public sealed record HistogramBin(double Start, double End, int Count);
public sealed record LinearRegression(double Slope, double Intercept, double RSquared);
public enum StatisticalDataKind { Discrete, Continuous }
public enum StatisticalInputMode { Raw, Frequency, RelativeFrequency }
public sealed record FrequencyTableRow(
    double LowerBound, double UpperBound, bool IsInterval, double Centre,
    double? Frequency, double RelativeFrequency,
    double? CumulativeFrequency, double CumulativeRelativeFrequency);
public sealed record FrequencyTable(
    StatisticalDataKind DataKind, StatisticalInputMode InputMode,
    IReadOnlyList<FrequencyTableRow> Rows, bool FrequenciesKnown,
    double TotalFrequency, IReadOnlyList<double> RawValues);
public sealed record WeightedStatistics(
    double? Count, double Mean, double Median, double Minimum, double Maximum,
    double Variance, double StandardDeviation, double FirstQuartile, double ThirdQuartile);

/// <summary>Deterministic, dependency-free statistics used by the embedded data workspace.</summary>
public static class StatisticsService
{
    public static FrequencyTable BuildFrequencyTable(string text, StatisticalDataKind dataKind,
        StatisticalInputMode inputMode, int? binCount = null)
    {
        if (inputMode == StatisticalInputMode.Raw)
        {
            IReadOnlyList<double> values = ParseSeries(text);
            if (dataKind == StatisticalDataKind.Discrete)
            {
                var grouped = values.GroupBy(value => value).OrderBy(group => group.Key)
                    .Select(group => (Lower: group.Key, Upper: group.Key, Weight: (double)group.Count()))
                    .ToList();
                return CreateFrequencyTable(dataKind, inputMode, grouped, true, values);
            }
            var bins = Histogram(values, binCount);
            return CreateFrequencyTable(dataKind, inputMode,
                bins.Select(bin => (bin.Start, bin.End, (double)bin.Count)).ToList(), true, values);
        }

        var parsed = new List<(double Lower, double Upper, double Weight)>();
        foreach (string rawRow in SplitTableRows(text))
        {
            string[] cells = rawRow.Split([',', '\t', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            int expected = dataKind == StatisticalDataKind.Continuous ? 3 : 2;
            if (cells.Length != expected)
                throw new FormatException(dataKind == StatisticalDataKind.Continuous
                    ? $"'{rawRow}' must contain: lower bound, upper bound, frequency."
                    : $"'{rawRow}' must contain: value, frequency.");
            double lower = ParseFinite(cells[0], "value or lower bound");
            double upper = dataKind == StatisticalDataKind.Continuous
                ? ParseFinite(cells[1], "upper bound") : lower;
            if (dataKind == StatisticalDataKind.Continuous && !(upper > lower))
                throw new FormatException($"Class [{lower}, {upper}] must have an upper bound greater than its lower bound.");
            string weightCell = cells[^1];
            double weight = inputMode == StatisticalInputMode.RelativeFrequency
                ? ParseRelativeFrequency(weightCell) : ParseFinite(weightCell, "frequency");
            if (weight < 0) throw new FormatException("Frequencies cannot be negative.");
            if (inputMode == StatisticalInputMode.Frequency && System.Math.Abs(weight - System.Math.Round(weight)) > 1e-9)
                throw new FormatException($"Frequency '{weightCell}' must be a whole count.");
            parsed.Add((lower, upper, weight));
        }
        if (parsed.Count == 0) throw new FormatException("Enter at least one data row.");

        parsed.Sort((first, second) => first.Lower.CompareTo(second.Lower));
        if (dataKind == StatisticalDataKind.Discrete)
        {
            parsed = parsed.GroupBy(row => row.Lower).Select(group =>
                (Lower: group.Key, Upper: group.Key, Weight: group.Sum(row => row.Weight)))
                .OrderBy(row => row.Lower).ToList();
        }
        else
        {
            for (int index = 1; index < parsed.Count; index++)
                if (parsed[index].Lower < parsed[index - 1].Upper - 1e-12)
                    throw new FormatException(
                        $"Classes [{parsed[index - 1].Lower}, {parsed[index - 1].Upper}) and " +
                        $"[{parsed[index].Lower}, {parsed[index].Upper}) overlap.");
        }

        double total = parsed.Sum(row => row.Weight);
        if (!(total > 0)) throw new FormatException("The total frequency must be greater than zero.");
        if (inputMode == StatisticalInputMode.RelativeFrequency && System.Math.Abs(total - 1) > 0.0005)
            throw new FormatException($"Relative frequencies total {total:P2}; they must total 100%. Values were not normalized.");
        return CreateFrequencyTable(dataKind, inputMode, parsed,
            inputMode == StatisticalInputMode.Frequency, []);
    }

    public static WeightedStatistics Describe(FrequencyTable table)
    {
        if (table.RawValues.Count > 0)
        {
            DescriptiveStatistics raw = Describe(table.RawValues);
            return new WeightedStatistics(raw.Count, raw.Mean, raw.Median, raw.Minimum, raw.Maximum,
                raw.Variance, raw.StandardDeviation, raw.FirstQuartile, raw.ThirdQuartile);
        }
        double total = table.Rows.Sum(row => row.RelativeFrequency);
        if (!(total > 0)) throw new ArgumentException("At least one positive frequency is required.", nameof(table));
        double mean = table.Rows.Sum(row => row.Centre * row.RelativeFrequency) / total;
        double variance = table.Rows.Sum(row => row.RelativeFrequency *
            (row.Centre - mean) * (row.Centre - mean)) / total;
        double QuantileAt(double probability)
        {
            FrequencyTableRow row = table.Rows.FirstOrDefault(value =>
                value.CumulativeRelativeFrequency + 1e-12 >= probability) ?? table.Rows[^1];
            return row.Centre;
        }
        return new WeightedStatistics(table.FrequenciesKnown ? table.TotalFrequency : null,
            mean, QuantileAt(.5), table.Rows[0].LowerBound, table.Rows[^1].UpperBound,
            variance, System.Math.Sqrt(variance), QuantileAt(.25), QuantileAt(.75));
    }

    private static FrequencyTable CreateFrequencyTable(StatisticalDataKind dataKind,
        StatisticalInputMode inputMode, IReadOnlyList<(double Lower, double Upper, double Weight)> values,
        bool frequenciesKnown, IReadOnlyList<double> rawValues)
    {
        double total = values.Sum(value => value.Weight);
        if (!(total > 0)) throw new FormatException("The total frequency must be greater than zero.");
        double cumulativeWeight = 0;
        var rows = new List<FrequencyTableRow>(values.Count);
        foreach (var value in values)
        {
            cumulativeWeight += value.Weight;
            double relative = value.Weight / total;
            rows.Add(new FrequencyTableRow(value.Lower, value.Upper,
                dataKind == StatisticalDataKind.Continuous, (value.Lower + value.Upper) / 2,
                frequenciesKnown ? value.Weight : null, relative,
                frequenciesKnown ? cumulativeWeight : null, cumulativeWeight / total));
        }
        return new FrequencyTable(dataKind, inputMode, rows, frequenciesKnown,
            frequenciesKnown ? total : 1, rawValues);
    }

    private static IEnumerable<string> SplitTableRows(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new FormatException("Enter statistical data.");
        string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] rows = normalized.Contains('\n')
            ? normalized.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : normalized.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return rows.Where(row => !string.IsNullOrWhiteSpace(row));
    }

    private static double ParseFinite(string token, string label)
    {
        if ((!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) &&
             !double.TryParse(token, NumberStyles.Float, CultureInfo.CurrentCulture, out value)) ||
            !double.IsFinite(value))
            throw new FormatException($"'{token}' is not a valid {label}.");
        return value;
    }

    private static double ParseRelativeFrequency(string token)
    {
        string valueText = token.Trim();
        bool percent = valueText.EndsWith('%');
        if (percent) valueText = valueText[..^1].Trim();
        double value = ParseFinite(valueText, "relative frequency");
        value = percent ? value / 100 : value;
        if (value is < 0 or > 1)
            throw new FormatException($"Relative frequency '{token}' must be between 0 and 1, or between 0% and 100%.");
        return value;
    }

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
