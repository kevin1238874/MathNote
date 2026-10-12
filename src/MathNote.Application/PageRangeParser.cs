namespace MathNote.Application;

/// <summary>Parses human-friendly one-based page selections such as "1,3-5".</summary>
public static class PageRangeParser
{
    public static IReadOnlyList<int> Parse(string? input, int pageCount)
    {
        if (pageCount < 1) throw new ArgumentOutOfRangeException(nameof(pageCount));
        string value = (input ?? "").Trim();
        if (value.Length == 0 || value.Equals("all", StringComparison.OrdinalIgnoreCase))
            return Enumerable.Range(0, pageCount).ToList();

        var pages = new SortedSet<int>();
        foreach (string rawPart in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] range = rawPart.Split('-', StringSplitOptions.TrimEntries);
            if (range.Length is < 1 or > 2 || !int.TryParse(range[0], out int start) ||
                (range.Length == 2 && !int.TryParse(range[1], out _)))
                throw new FormatException($"'{rawPart}' is not a valid page or page range.");
            int end = range.Length == 1 ? start : int.Parse(range[1]);
            if (start < 1 || end < 1 || start > pageCount || end > pageCount)
                throw new FormatException($"Pages must be between 1 and {pageCount}.");
            if (end < start)
                throw new FormatException($"Range '{rawPart}' must go from a smaller page to a larger page.");
            for (int page = start; page <= end; page++) pages.Add(page - 1);
        }
        if (pages.Count == 0) throw new FormatException("Enter at least one page.");
        return pages.ToList();
    }
}
