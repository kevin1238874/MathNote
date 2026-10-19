namespace MathNote.Application;

public readonly record struct PageExtent(int Index, double Top, double Height)
{
    public double Bottom => Top + Height;
}

public readonly record struct MaterializedPageWindow(int First, int Last)
{
    public bool IsEmpty => First < 0 || Last < First;
    public bool Contains(int page) => !IsEmpty && page >= First && page <= Last;
    public static MaterializedPageWindow Empty => new(-1, -1);
}

/// <summary>Pure viewport calculation shared by WPF and Phase 8 stress tests.</summary>
public static class PageMaterialization
{
    public static MaterializedPageWindow Calculate(
        IReadOnlyList<PageExtent> pages, double viewportTop, double viewportHeight,
        double overscanPages = 1.5)
    {
        if (pages.Count == 0) return MaterializedPageWindow.Empty;
        if (!double.IsFinite(viewportTop)) viewportTop = 0;
        if (!double.IsFinite(viewportHeight) || viewportHeight <= 0)
            viewportHeight = pages[0].Height;
        var heights = pages
            .Select(value => value.Height)
            .Where(value => double.IsFinite(value) && value > 0)
            .OrderBy(value => value)
            .ToList();
        double representativeHeight = heights.Count == 0 ? 1 : heights[heights.Count / 2];
        double overscan = System.Math.Max(0, overscanPages) * representativeHeight;
        double start = viewportTop - overscan;
        double end = viewportTop + viewportHeight + overscan;
        int first = -1, last = -1;
        foreach (PageExtent page in pages)
        {
            if (page.Bottom < start || page.Top > end) continue;
            if (first < 0) first = page.Index;
            last = page.Index;
        }
        if (first >= 0) return new MaterializedPageWindow(first, last);
        int nearest = pages.MinBy(value => System.Math.Abs((value.Top + value.Bottom) / 2 - viewportTop)).Index;
        return new MaterializedPageWindow(nearest, nearest);
    }
}
