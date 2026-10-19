using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows.Ink;
using System.Windows.Input;
using MathNote.Application;
using MathNote.Desktop.Services;
using MathNote.Domain;
using MathNote.Infrastructure;

static (double P50, double P95) Percentiles(List<double> samples)
{
    samples.Sort();
    double At(double percentile) => samples[(int)System.Math.Ceiling(percentile * samples.Count) - 1];
    return (At(0.50), At(0.95));
}

static List<double> Measure(int count, Action action)
{
    action();
    var values = new List<double>(count);
    for (int index = 0; index < count; index++)
    {
        var stopwatch = Stopwatch.StartNew();
        action();
        stopwatch.Stop();
        values.Add(stopwatch.Elapsed.TotalMilliseconds);
    }
    return values;
}

var pages = Enumerable.Range(0, 100)
    .Select(index => new PageExtent(index, index * 1300d, 1300)).ToArray();
var materialization = Percentiles(Measure(20_000, () =>
    _ = PageMaterialization.Calculate(pages, 64_000, 900)));
if (materialization.P95 > 2)
    throw new Exception($"Page materialization p95 exceeded 2 ms: {materialization.P95:0.###} ms.");

var before = new NoteDocument
{
    PageCount = 100,
    Pages = Enumerable.Range(0, 100)
        .Select(_ => NotebookPage.Create(PaperSizeKind.A4, false, PaperStyle.Ruled)).ToList(),
    Points = Enumerable.Range(0, 2_500)
        .Select(index => new GeometryPoint { X = index, Y = index % 100 }).ToList()
};
GeometryDocumentState beforeState = GeometryDocumentState.Capture(before);
before.Points[1_250].X += 1;
GeometryDocumentState afterState = GeometryDocumentState.Capture(before);
var deltaTiming = Percentiles(Measure(100, () =>
    _ = DocumentStateDelta.Create(beforeState, afterState)));
if (deltaTiming.P95 > 100)
    throw new Exception($"Document delta p95 exceeded 100 ms: {deltaTiming.P95:0.###} ms.");

var ink = new List<Stroke>(10_000);
for (int index = 0; index < 10_000; index++)
{
    var stroke = new Stroke(new StylusPointCollection
    {
        new StylusPoint(index % 900, index / 10d),
        new StylusPoint(index % 900 + 2, index / 10d + 2),
        new StylusPoint(index % 900 + 4, index / 10d + 1)
    });
    InkStrokeDelta.EnsureStableId(stroke);
    ink.Add(stroke);
}
long inkBytes = InkStrokeDelta.Create(ink, null).EstimatedBytes;
if (inkBytes > 64L * 1024 * 1024)
    throw new Exception($"10,000-stroke delta estimate exceeded 64 MB: {inkBytes} bytes.");

using var inkStream = new MemoryStream();
new StrokeCollection(ink).Save(inkStream, compress: true);
var packagePages = Enumerable.Range(0, 100)
    .Select(index =>
    {
        NotebookPage page = NotebookPage.Create(PaperSizeKind.A4, false, PaperStyle.Ruled);
        if (index < 50)
        {
            page.BackgroundAssetKey = $"pdf-{index}.png";
            page.BackgroundSourceName = "performance-fixture.pdf";
            page.BackgroundSourcePage = index + 1;
        }
        return page;
    }).ToList();
var packageAssets = Enumerable.Range(0, 50)
    .ToDictionary(index => $"pdf-{index}.png", index => new byte[1024]);
var packageDocument = new NoteDocument
{
    Title = "100 pages, 50 PDF backgrounds and 10,000 strokes",
    PageCount = packagePages.Count,
    Pages = packagePages
};
string storageRoot = Path.Combine(Path.GetTempPath(), $"MathNote-performance-{Guid.NewGuid():N}");
double saveMilliseconds;
double openMilliseconds;
try
{
    var packageStore = new LocalNoteStore(storageRoot);
    var stopwatch = Stopwatch.StartNew();
    await packageStore.SaveAsync(new NotePackage(
        packageDocument, inkStream.ToArray(), packageAssets));
    stopwatch.Stop();
    saveMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
    stopwatch.Restart();
    NotePackage? reopened = await packageStore.LoadAsync(packageDocument.Id);
    stopwatch.Stop();
    openMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
    if (reopened is null || reopened.Document.Pages.Count != 100 ||
        reopened.Assets?.Count != 50 || reopened.InkData.Length == 0)
        throw new Exception("The loaded notebook performance fixture lost pages, PDF assets or ink.");
}
finally
{
    try { if (Directory.Exists(storageRoot)) Directory.Delete(storageRoot, recursive: true); }
    catch (IOException) { }
}

GC.Collect();
GC.WaitForPendingFinalizers();
GC.Collect();
long workingSet = Process.GetCurrentProcess().WorkingSet64;
if (workingSet > 450L * 1024 * 1024)
    throw new Exception($"Loaded performance fixture exceeded 450 MB: {workingSet / 1024 / 1024} MB.");

var report = new
{
    generatedUtc = DateTimeOffset.UtcNow,
    profile = Environment.GetEnvironmentVariable("MATHNOTE_BENCHMARK_PROFILE") ?? "correctness-runner",
    iterations = new { materialization = 20_000, documentDelta = 100 },
    pageMaterializationMs = new { p50 = materialization.P50, p95 = materialization.P95 },
    documentDeltaMs = new { p50 = deltaTiming.P50, p95 = deltaTiming.P95 },
    notebookPackageMs = new { save = saveMilliseconds, open = openMilliseconds },
    tenThousandStrokeEstimatedBytes = inkBytes,
    workingSetBytes = workingSet
};
string output = Environment.GetEnvironmentVariable("MATHNOTE_PERFORMANCE_REPORT") ??
    Path.Combine(AppContext.BaseDirectory, "performance-report.json");
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
await File.WriteAllTextAsync(output, JsonSerializer.Serialize(report,
    new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
Console.WriteLine($"Performance gates passed. Report: {output}");
