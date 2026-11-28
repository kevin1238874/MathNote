using MathNote.Application;
using MathNote.Application.Commands;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using MathNote.Domain;
using MathNote.Desktop;
using MathNote.Desktop.Services;
using MathNote.Infrastructure;
using MathNote.Ink;
using MathNote.Math;
using MathNote.Pdf;
using MathNote.Update;
using Microsoft.Data.Sqlite;
using NSec.Cryptography;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using WpfMath.Parsers;
using WpfMath;
using WpfMath.Rendering;
using XamlMath;

static void Equal(double expected, double actual)
{
    if (!double.IsFinite(actual) || System.Math.Abs(expected - actual) > 1e-8)
        throw new Exception($"Expected {expected}; actual {actual}");
}

if (SemanticVersion.Parse("1.0.0-rc.2").CompareTo(SemanticVersion.Parse("1.0.0-rc.10")) >= 0 ||
    SemanticVersion.Parse("1.0.0-rc.10").CompareTo(SemanticVersion.Parse("1.0.0")) >= 0 ||
    SemanticVersion.Parse("1.0.0+build.2").CompareTo(SemanticVersion.Parse("1.0.0+build.1")) != 0)
    throw new Exception("Semantic-version anti-downgrade ordering is incorrect.");
try
{
    new UpdateManifest
    {
        Version = "1.0.0-rc.1", MinSupportedVersion = "1.0.0", Channel = "stable",
        ReleaseDate = DateTimeOffset.UtcNow, InstallerUrl = "https://updates.example/setup.exe",
        Sha256 = new string('a', 64), InstallerSizeBytes = 1, KeyId = "test"
    }.Validate();
    throw new Exception("An internally inconsistent stable update manifest was accepted.");
}
catch (InvalidDataException) { }
byte[] signedManifest = System.Text.Encoding.UTF8.GetBytes(
    """{"version":"1.0.0","keyId":"test","installerSizeBytes":42}""");
using (NSec.Cryptography.Key signingKey = NSec.Cryptography.Key.Create(SignatureAlgorithm.Ed25519,
           new KeyCreationParameters { ExportPolicy = KeyExportPolicies.AllowPlaintextExport }))
{
    byte[] publicKey = signingKey.PublicKey.Export(KeyBlobFormat.RawPublicKey);
    byte[] canonicalManifest = JsonCanonicalizer.Canonicalize(signedManifest);
    byte[] signature = SignatureAlgorithm.Ed25519.Sign(signingKey, canonicalManifest);
    var verifier = new ManifestSignatureVerifier(
        new Dictionary<string, byte[]> { ["test"] = publicKey });
    if (!verifier.Verify(signedManifest, signature, "test"))
        throw new Exception("A valid detached Ed25519 update signature was rejected.");
    signedManifest[^2] ^= 1;
    if (verifier.Verify(signedManifest, signature, "test"))
        throw new Exception("A modified update manifest passed detached signature verification.");

    var revokedVerifier = new ManifestSignatureVerifier(
        new Dictionary<string, byte[]> { ["test"] = publicKey },
        new HashSet<string>(StringComparer.Ordinal) { "test" });
    if (revokedVerifier.Verify(canonicalManifest, signature, "test"))
        throw new Exception("A revoked update signing key was still accepted.");
}
try
{
    _ = JsonCanonicalizer.Canonicalize(
        System.Text.Encoding.UTF8.GetBytes("{\"keyId\":\"trusted\",\"KeyId\":\"ambiguous\"}"));
    throw new Exception("A case-ambiguous signed update manifest was accepted.");
}
catch (InvalidDataException exception) when (exception.Message.Contains("ambiguous", StringComparison.OrdinalIgnoreCase)) { }

string updateTestRoot = Path.Combine(Path.GetTempPath(), $"MathNote-update-{Guid.NewGuid():N}");
try
{
    byte[] installerBytes = [0x4D, 0x5A, 1, 2, 3, 4, 5, 6];
    using var updateKey = NSec.Cryptography.Key.Create(SignatureAlgorithm.Ed25519,
        new KeyCreationParameters { ExportPolicy = KeyExportPolicies.AllowPlaintextExport });
    byte[] updatePublicKey = updateKey.PublicKey.Export(KeyBlobFormat.RawPublicKey);
    var manifest = new UpdateManifest
    {
        Version = "0.8.5", ReleaseDate = DateTimeOffset.UtcNow,
        MinSupportedVersion = "0.8.0", Channel = "stable",
        InstallerUrl = "https://updates.example/MathNote-Setup.exe",
        InstallerSizeBytes = installerBytes.Length,
        Sha256 = Convert.ToHexString(SHA256.HashData(installerBytes)).ToLowerInvariant(),
        KeyId = "test-release", ReleaseNotesEn = "Security test"
    };
    byte[] manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifest,
        new JsonSerializerOptions(JsonSerializerDefaults.Web));
    byte[] updateSignature = SignatureAlgorithm.Ed25519.Sign(updateKey,
        JsonCanonicalizer.Canonicalize(manifestBytes));
    using var updateHttp = new HttpClient(new StaticUpdateHandler(new Dictionary<string, byte[]>
    {
        ["/version.json"] = manifestBytes,
        ["/version.json.sig"] = System.Text.Encoding.UTF8.GetBytes(Convert.ToBase64String(updateSignature)),
        ["/MathNote-Setup.exe"] = installerBytes
    }));
    var updateService = new SafeUpdateService(updateHttp,
        new Uri("https://updates.example/version.json"),
        new Dictionary<string, byte[]> { ["test-release"] = updatePublicKey },
        new AcceptingAuthenticodeVerifier(), updateTestRoot);
    UpdateCheckResult noDowngrade = await updateService.CheckAsync(
        SemanticVersion.Parse("0.8.5"), UpdateChannel.Stable);
    if (noDowngrade.Availability != UpdateAvailability.UpToDate)
        throw new Exception("The updater offered a same-version replay or downgrade.");
    UpdateCheckResult check = await updateService.CheckAsync(
        SemanticVersion.Parse("0.8.4"), UpdateChannel.Stable);
    if (check.Availability != UpdateAvailability.Available)
        throw new Exception("A valid newer signed update was not offered.");
    string verifiedInstaller = await updateService.DownloadAndVerifyAsync(check.Manifest);
    if (!File.ReadAllBytes(verifiedInstaller).SequenceEqual(installerBytes) ||
        (await updateService.GetStateAsync()).Stage != UpdateStage.AwaitingConsent)
        throw new Exception("A signed update did not complete size/hash verification and consent staging.");
    try
    {
        await updateService.DownloadAndVerifyAsync(manifest with
        {
            Version = "0.8.6",
            Sha256 = new string('0', 64)
        });
        throw new Exception("An installer with the wrong signed SHA-256 was accepted.");
    }
    catch (CryptographicException) { }
    if ((await updateService.GetStateAsync()).Stage != UpdateStage.Failed ||
        Directory.EnumerateFiles(Path.Combine(updateTestRoot, "Updates"), "*.partial").Any())
        throw new Exception("A rejected installer did not enter a clean recoverable update state.");
    var updateStateStore = new UpdateStateStore(
        Path.Combine(updateTestRoot, "Updates", "update-state.json"));
    await updateStateStore.SaveAsync(new UpdateState
    {
        Stage = UpdateStage.Installing,
        Version = manifest.Version,
        InstallerPath = verifiedInstaller
    });
    await updateService.MarkCurrentVersionHealthyAsync(SemanticVersion.Parse(manifest.Version));
    if ((await updateService.GetStateAsync()).Stage != UpdateStage.Completed)
        throw new Exception("A successfully started installed version did not complete the persisted update state.");
}
finally
{
    if (Directory.Exists(updateTestRoot)) Directory.Delete(updateTestRoot, recursive: true);
}

var extents = Enumerable.Range(0, 100)
    .Select(index => new PageExtent(index, index * 1300d, 1300)).ToList();
MaterializedPageWindow pageWindow = PageMaterialization.Calculate(extents, 50 * 1300d, 900);
if (!pageWindow.Contains(50) || pageWindow.Last - pageWindow.First > 4)
    throw new Exception("Phase 8 page virtualization materialized an unbounded page range.");

var dependencyA = new GeometryPoint { Label = "A" };
var dependencyB = new GeometryPoint { Label = "B", Parents = [dependencyA.Id] };
var dependencyC = new GeometryPoint { Label = "C", Parents = [dependencyB.Id] };
var dependencyDocument = new NoteDocument { Points = [dependencyA, dependencyB, dependencyC] };
DependencyGraph dependencyGraph = DependencyGraph.FromDocument(dependencyDocument);
var affected = dependencyGraph.Descendants([new DependencyNodeId("point", dependencyA.Id)]);
if (affected.Count != 3 || affected[^1].Id != dependencyC.Id)
    throw new Exception("Phase 8 dependency propagation lost a descendant or topological order.");
dependencyB.Kind = GeometryPointKind.FixedOffset;
dependencyB.Parameter1 = 10;
dependencyB.Parameter2 = 5;
dependencyC.Kind = GeometryPointKind.FixedOffset;
dependencyC.Parameter1 = -2;
dependencyC.Parameter2 = 3;
dependencyA.X = 20;
dependencyA.Y = 30;
IReadOnlyList<Guid> recomputedPoints = GeometryEngine.RecomputeAffected(
    dependencyDocument, [dependencyA.Id]);
if (!recomputedPoints.SequenceEqual([dependencyB.Id, dependencyC.Id]) ||
    dependencyB.X != 30 || dependencyB.Y != 35 || dependencyC.X != 28 || dependencyC.Y != 38)
    throw new Exception("Dynamic geometry recomputation did not update only the dirty DAG descendants.");
dependencyA.Parents = [dependencyC.Id];
try
{
    _ = DependencyGraph.FromDocument(dependencyDocument);
    throw new Exception("A cyclic dependency graph was accepted.");
}
catch (InvalidDataException exception) when (exception.Message.Contains("cycle", StringComparison.OrdinalIgnoreCase)) { }

var migration = new DocumentMigrationPipeline();
var legacyManifest = JsonNode.Parse("""{"title":"Legacy","futureMetadata":{"kept":true}}""")!.AsObject();
JsonObject migratedManifest = migration.UpgradeToLatest(legacyManifest);
if (migratedManifest["documentSchemaVersion"]!.GetValue<int>() != DocumentSchema.CurrentVersion ||
    migratedManifest["futureMetadata"]?["kept"]?.GetValue<bool>() != true)
    throw new Exception("Sequential migration lost an unknown manifest field.");
var pascalCaseLegacy = JsonNode.Parse("""
{
  "Title":"Pascal v0",
  "PageCount":1,
  "Pages":[{"Name":"Legacy page"}],
  "Points":[],
  "Geometry":[],
  "Graphs":[],
  "TextWidgets":[],
  "ImageWidgets":[]
}
""")!.AsObject();
JsonObject migratedPascalCase = migration.UpgradeToLatest(pascalCaseLegacy);
if (migratedPascalCase.ContainsKey("Pages") || migratedPascalCase.ContainsKey("DocumentSchemaVersion") ||
    migratedPascalCase["pages"] is not JsonArray { Count: 1 })
    throw new Exception("The v0 PascalCase migration left duplicate case-insensitive keys or lost pages.");
var migratedPascalDocument = JsonSerializer.Deserialize<NoteDocument>(
    migratedPascalCase.ToJsonString(), new JsonSerializerOptions(JsonSerializerDefaults.Web));
if (migratedPascalDocument?.Title != "Pascal v0" || migratedPascalDocument.Pages.Count != 1)
    throw new Exception("The v0 PascalCase notebook could not be deserialized after migration.");
try
{
    migration.UpgradeToLatest(JsonNode.Parse("""{"documentSchemaVersion":999}""")!.AsObject());
    throw new Exception("A future notebook schema was accepted by an older build.");
}
catch (NotSupportedException exception) when (exception.Message.Contains("newer", StringComparison.OrdinalIgnoreCase)) { }

var deltaDocument = new NoteDocument
{
    Points = Enumerable.Range(0, 2_500).Select(index => new GeometryPoint
    {
        Label = $"P_{index}", X = index, Y = index
    }).ToList()
};
GeometryDocumentState beforeDelta = GeometryDocumentState.Capture(deltaDocument);
deltaDocument.Points[2042].X = 42_000;
GeometryDocumentState afterDelta = GeometryDocumentState.Capture(deltaDocument);
DocumentStateDelta pointDelta = DocumentStateDelta.Create(beforeDelta, afterDelta);
if (pointDelta.IsEmpty || pointDelta.EstimatedBytes > 20_000)
    throw new Exception("A one-point edit was not represented as a bounded entity delta.");
var deltaHistory = new DocumentCommandExecutor(maximumSteps: 100, maximumBytes: 30 * 1024 * 1024);
deltaHistory.RecordApplied(pointDelta);
if (!deltaHistory.Undo(deltaDocument) || deltaDocument.Points[2042].X != 2042 ||
    !deltaHistory.Redo(deltaDocument) || deltaDocument.Points[2042].X != 42_000)
    throw new Exception("Delta undo/redo did not restore the edited entity.");

var inkHistoryDocument = new NoteDocument();
var inkHistoryCanvas = new StrokeCollection();
var inkHistory = new DocumentCommandExecutor(maximumSteps: 100, maximumBytes: 30 * 1024 * 1024);
for (int strokeIndex = 0; strokeIndex < 50; strokeIndex++)
{
    var points = new StylusPointCollection(Enumerable.Range(0, 12)
        .Select(pointIndex => new StylusPoint(pointIndex, strokeIndex + pointIndex * .25)));
    var stroke = new Stroke(points);
    InkStrokeDelta delta = InkStrokeDelta.Create([stroke], null);
    inkHistoryCanvas.Add(stroke);
    inkHistory.RecordApplied(new InkStrokeDeltaCommand(inkHistoryCanvas, delta));
}
if (inkHistory.UndoCount != 50 || inkHistory.HistoryBytes >= 1024 * 1024)
    throw new Exception(
        $"50 ink deltas consumed {inkHistory.HistoryBytes} bytes or were trimmed ({inkHistory.UndoCount} steps).");
for (int step = 0; step < 50; step++)
    if (!inkHistory.Undo(inkHistoryDocument)) throw new Exception("Ink undo history ended early.");
if (inkHistoryCanvas.Count != 0)
    throw new Exception("Undoing 50 ink additions did not remove exactly those strokes.");
for (int step = 0; step < 50; step++)
    if (!inkHistory.Redo(inkHistoryDocument)) throw new Exception("Ink redo history ended early.");
if (inkHistoryCanvas.Count != 50)
    throw new Exception("Redoing 50 ink additions did not restore exactly those strokes.");

using (var workCoordinator = new RevisionedWorkCoordinator())
{
    int published = 0;
    bool stalePublished = await workCoordinator.RunLatestAsync(
        4, _ => Task.FromResult(9), revision => revision == 5, value => published = value);
    bool currentPublished = await workCoordinator.RunLatestAsync(
        5, _ => Task.FromResult(11), revision => revision == 5, value => published = value);
    if (stalePublished || !currentPublished || published != 11)
        throw new Exception("Revision-gated background work published a stale result.");
}

var phaseNinePreferences = new UiPreferences
{
    SidebarWidth = 40,
    InspectorWidth = 5000,
    MouseWheelSpeed = 0,
    PrecisionTouchpadSpeed = 9,
    ScrollSmoothing = 1,
    GuidanceDurationSeconds = 0,
    TextScale = 3,
    WindowWidth = 100,
    WindowHeight = 100
};
phaseNinePreferences.Normalize();
Equal(220, phaseNinePreferences.SidebarWidth);
Equal(620, phaseNinePreferences.InspectorWidth);
Equal(.25, phaseNinePreferences.MouseWheelSpeed);
Equal(3, phaseNinePreferences.PrecisionTouchpadSpeed);
Equal(.75, phaseNinePreferences.ScrollSmoothing);
Equal(1, phaseNinePreferences.GuidanceDurationSeconds);
Equal(1.5, phaseNinePreferences.TextScale);
Equal(760, phaseNinePreferences.WindowWidth);
Equal(560, phaseNinePreferences.WindowHeight);

var transformedImage = new ImageWidget
{
    AssetKey = "phase9.png", RotationDegrees = 270, LockAspectRatio = false,
    CropLeft = .1, CropTop = .2, CropRight = .15, CropBottom = .05
};
ImageWidget transformedImageCopy = transformedImage.Copy();
if (transformedImageCopy.RotationDegrees != 270 || transformedImageCopy.LockAspectRatio ||
    transformedImageCopy.CropLeft != .1 || transformedImageCopy.CropTop != .2 ||
    transformedImageCopy.CropRight != .15 || transformedImageCopy.CropBottom != .05)
    throw new Exception("Non-destructive image transform state was not copied.");
var quarterTurnImage = new ImageWidget { X = 100, Y = 200, Width = 400, Height = 200 };
MethodInfo rotateImageQuarterTurn = typeof(MainWindow).GetMethod(
    "RotateImageQuarterTurn", BindingFlags.Static | BindingFlags.NonPublic)
    ?? throw new Exception("Image quarter-turn helper is unavailable.");
rotateImageQuarterTurn.Invoke(null, [quarterTurnImage]);
Equal(200, quarterTurnImage.Width);
Equal(400, quarterTurnImage.Height);
Equal(200, quarterTurnImage.X);
Equal(100, quarterTurnImage.Y);
Equal(90, quarterTurnImage.RotationDegrees);
Equal(300, quarterTurnImage.X + quarterTurnImage.Width / 2);
Equal(300, quarterTurnImage.Y + quarterTurnImage.Height / 2);
var croppedQuarterTurn = new ImageWidget
{
    Width = 400, Height = 200,
    CropLeft = .1, CropTop = .2, CropRight = .3, CropBottom = .05
};
rotateImageQuarterTurn.Invoke(null, [croppedQuarterTurn]);
ImageCropMargins displayedCrop = ImageCropGeometry.DisplayCrop(croppedQuarterTurn);
Equal(.05, displayedCrop.Left);
Equal(.1, displayedCrop.Top);
Equal(.2, displayedCrop.Right);
Equal(.3, displayedCrop.Bottom);
// Pulling the displayed left edge must crop the source bottom after a 90° turn.
ImageCropGeometry.SetDisplayCrop(croppedQuarterTurn, displayedCrop with { Left = .15 });
Equal(.15, croppedQuarterTurn.CropBottom);
Equal(.1, croppedQuarterTurn.CropLeft);
Equal(.2, croppedQuarterTurn.CropTop);
Equal(.3, croppedQuarterTurn.CropRight);
for (int turn = 0; turn < 3; turn++) rotateImageQuarterTurn.Invoke(null, [croppedQuarterTurn]);
displayedCrop = ImageCropGeometry.DisplayCrop(croppedQuarterTurn);
Equal(0, croppedQuarterTurn.RotationDegrees);
Equal(.1, displayedCrop.Left);
Equal(.2, displayedCrop.Top);
Equal(.3, displayedCrop.Right);
Equal(.15, displayedCrop.Bottom);
Exception? rotatedCropRenderFailure = null;
var rotatedCropRenderThread = new Thread(() =>
{
    try
    {
        var pixels = new byte[4 * 2 * 4];
        var bitmap = BitmapSource.Create(4, 2, 96, 96,
            System.Windows.Media.PixelFormats.Bgra32, null, pixels, 4 * 4);
        bitmap.Freeze();
        var visualBrush = typeof(MainWindow).GetMethod(
            "CreateImageBrush", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new Exception("Rotated image brush builder is unavailable.");
        croppedQuarterTurn.RotationDegrees = 90;
        var brush = (System.Windows.Media.ImageBrush)visualBrush.Invoke(null,
            [bitmap, croppedQuarterTurn])!;
        var source = (BitmapSource)brush.ImageSource;
        Equal(2, source.PixelWidth);
        Equal(4, source.PixelHeight);
        Equal(.15, brush.Viewbox.X);
        Equal(.1, brush.Viewbox.Y);
        Equal(.65, brush.Viewbox.Width);
        Equal(.6, brush.Viewbox.Height);
    }
    catch (Exception error) { rotatedCropRenderFailure = error; }
});
rotatedCropRenderThread.SetApartmentState(ApartmentState.STA);
rotatedCropRenderThread.Start();
rotatedCropRenderThread.Join();
if (rotatedCropRenderFailure is not null)
    throw new Exception("Rotated image brush must crop in displayed orientation.", rotatedCropRenderFailure);
croppedQuarterTurn.RotationDegrees = 0;

MethodInfo clampPastePosition = typeof(MainWindow).GetMethod(
    "ClampPastedObjectPosition", BindingFlags.Static | BindingFlags.NonPublic)
    ?? throw new Exception("Clipboard image placement helper is unavailable.");
var visiblePaste = (Point)clampPastePosition.Invoke(null,
    [new Point(460, 700), 400d, 200d, 0d, 1300d, 0d])!;
Equal(260, visiblePaste.X);
Equal(600, visiblePaste.Y);
var edgePaste = (Point)clampPastePosition.Invoke(null,
    [new Point(900, 1290), 400d, 200d, 0d, 1300d, 12d])!;
Equal(520, edgePaste.X);
Equal(1100, edgePaste.Y);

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
MethodInfo normalizeGraphInput = typeof(MainWindow).GetMethod(
    "NormalizeGraphInput", BindingFlags.Static | BindingFlags.NonPublic)
    ?? throw new Exception("Graph input normalizer is unavailable.");
static string NormalizeGraph(MethodInfo method, string expression) =>
    (string)(method.Invoke(null, [expression]) ?? throw new Exception("Graph input normalization returned null."));
string latexCosineCube = NormalizeGraph(normalizeGraphInput, @"y = \cos^{3}(x)");
Equal(1, ExpressionEvaluator.Compile(latexCosineCube)(0));
Equal(-1, ExpressionEvaluator.Compile(latexCosineCube)(System.Math.PI));
Equal(1, ExpressionEvaluator.Compile(NormalizeGraph(normalizeGraphInput, @"\sin^2(x)"))(System.Math.PI / 2));
Equal(System.Math.Pow(System.Math.Cos(.4 + System.Math.Sin(.4)), 3),
    ExpressionEvaluator.Compile(NormalizeGraph(normalizeGraphInput, @"\cos^{3}(x+\sin(x))"))(.4));
Equal(0, ExpressionEvaluator.Compile(NormalizeGraph(normalizeGraphInput, @"\arccos(x)"))(1));
MethodInfo graphExpressionLabel = typeof(MainWindow).GetMethod(
    "GraphExpressionLabel", BindingFlags.Static | BindingFlags.NonPublic)
    ?? throw new Exception("Graph expression label formatter is unavailable.");
var labelledGraph = new GraphWidget();
var labelledExpression = new GraphExpression { Name = "f_12", Expression = "x^2" };
labelledGraph.Expressions.Add(labelledExpression);
string graphLabel = (string)(graphExpressionLabel.Invoke(null, [labelledGraph, labelledExpression])
    ?? throw new Exception("Graph expression label formatting returned null."));
if (!graphLabel.StartsWith("f₁₂:", StringComparison.Ordinal) || graphLabel.Contains("f_12", StringComparison.Ordinal))
    throw new Exception("Graph function indices were not rendered as mathematical subscripts.");
foreach (string latex in new[]
{
    @"\begin{matrix}a&b\\c&d\end{matrix}",
    @"\begin{bmatrix}a&b\\c&d\end{bmatrix}",
    @"A=\begin{pmatrix}1&2\\3&4\end{pmatrix}",
    @"\begin{vmatrix}a&b\\c&d\end{vmatrix}"
})
    WpfTeXFormulaParser.Instance.Parse(EquationLatexCompatibility.ForRenderer(latex));
if (EquationLatexCompatibility.ForRenderer(@"\begin{pmatrix}a&b\\c&d\end{pmatrix}") !=
    @"\left(\matrix{a&b\\c&d}\right)")
    throw new Exception("The parenthesized matrix was not rendered as one aligned matrix atom.");
var matrixDebugFormula = WpfTeXFormulaParser.Instance.Parse(@"\left(\matrix{a&b\\c&d}\right)");
var createBox = typeof(TexFormula).GetMethod("CreateBox", BindingFlags.Instance | BindingFlags.NonPublic)
    ?? throw new Exception("Could not locate the XAML-Math box factory.");
var matrixDebugBox = (XamlMath.Boxes.Box)(createBox.Invoke(
    matrixDebugFormula,
    new object[] { WpfTeXEnvironment.Create(TexStyle.Display, 20, "Arial") })
    ?? throw new Exception("XAML-Math returned no box."));
var matrixRows = matrixDebugBox.Children.Single(child =>
    child.GetType().Name == "VerticalBox" && child.Children.Count == 2);
static double CellBaseline(XamlMath.Boxes.Box container) =>
    -container.Height + container.Children[0].TotalHeight + container.Children[1].Height;
double uncorrectedBaselineDifference = System.Math.Abs(
    CellBaseline(matrixRows.Children[0].Children[1]) -
    CellBaseline(matrixRows.Children[0].Children[4]));
if (uncorrectedBaselineDifference < 0.01)
    throw new Exception("The matrix baseline regression fixture no longer reproduces the renderer defect.");
MatrixBoxAlignment.Correct(matrixDebugBox);
foreach (var row in matrixRows.Children)
    Equal(CellBaseline(row.Children[1]), CellBaseline(row.Children[4]));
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
var discreteFrequency = StatisticsService.BuildFrequencyTable("1,2\n2,3\n4,5",
    StatisticalDataKind.Discrete, StatisticalInputMode.Frequency);
if (discreteFrequency.Rows.Count != 3 || discreteFrequency.TotalFrequency != 10 ||
    discreteFrequency.Rows[1].CumulativeFrequency != 5)
    throw new Exception("Discrete frequency table construction failed.");
var continuousRelative = StatisticsService.BuildFrequencyTable("0,10,25%\n10,30,75%",
    StatisticalDataKind.Continuous, StatisticalInputMode.RelativeFrequency);
if (continuousRelative.Rows.Count != 2 || continuousRelative.FrequenciesKnown ||
    System.Math.Abs(continuousRelative.Rows[1].CumulativeRelativeFrequency - 1) > 1e-9)
    throw new Exception("Continuous relative-frequency table construction failed.");
try
{
    StatisticsService.BuildFrequencyTable("1,40%\n2,50%",
        StatisticalDataKind.Discrete, StatisticalInputMode.RelativeFrequency);
    throw new Exception("An invalid relative-frequency total was accepted.");
}
catch (FormatException exception) when (exception.Message.Contains("100%", StringComparison.Ordinal)) { }
try
{
    StatisticsService.BuildFrequencyTable("0,10,3\n8,20,4",
        StatisticalDataKind.Continuous, StatisticalInputMode.Frequency);
    throw new Exception("Overlapping continuous classes were accepted.");
}
catch (FormatException exception) when (exception.Message.Contains("overlap", StringComparison.OrdinalIgnoreCase)) { }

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
var quadraticVariation = GraphComputationService.VariationTable(
    ExpressionEvaluator.CompileExpression("x^2"), -3, 3);
if (quadraticVariation.Intervals.Count != 2 ||
    quadraticVariation.Intervals[0].Trend != VariationTrend.Decreasing ||
    quadraticVariation.Intervals[1].Trend != VariationTrend.Increasing ||
    !quadraticVariation.Boundaries.Any(value => value.IsStationary && System.Math.Abs(value.X) < 0.01))
    throw new Exception("The variation table did not classify the minimum of x^2 correctly.");
var cubicVariation = GraphComputationService.VariationTable(
    ExpressionEvaluator.CompileExpression("x^3"), -3, 3);
if (cubicVariation.Intervals.Any(value => value.Trend != VariationTrend.Increasing) ||
    !cubicVariation.Boundaries.Any(value => value.IsStationary && System.Math.Abs(value.X) < 0.01))
    throw new Exception("The variation table incorrectly treated the stationary point of x^3 as an extremum.");
var reciprocalVariation = GraphComputationService.VariationTable(
    ExpressionEvaluator.CompileExpression("1/x"), -3, 3);
if (!reciprocalVariation.Boundaries.Any(value => value.IsDiscontinuity && System.Math.Abs(value.X) < 0.02) ||
    reciprocalVariation.Intervals.Any(value => value.Trend != VariationTrend.Decreasing))
    throw new Exception("The variation table did not split 1/x at its discontinuity.");
var unboundedRationalVariation = GraphComputationService.VariationTable(
    ExpressionEvaluator.CompileExpression("(x+1)/(x+2)"),
    double.NegativeInfinity, double.PositiveInfinity);
var rationalBreak = unboundedRationalVariation.Boundaries.Single(value => value.IsDiscontinuity);
if (System.Math.Abs(rationalBreak.X + 2) > 0.02 ||
    unboundedRationalVariation.Boundaries[0].X != double.NegativeInfinity ||
    unboundedRationalVariation.Boundaries[^1].X != double.PositiveInfinity ||
    unboundedRationalVariation.Boundaries[0].RightLimit.Kind != VariationLimitKind.Finite ||
    System.Math.Abs(unboundedRationalVariation.Boundaries[0].RightLimit.Value - 1) > 0.01 ||
    unboundedRationalVariation.Boundaries[^1].LeftLimit.Kind != VariationLimitKind.Finite ||
    System.Math.Abs(unboundedRationalVariation.Boundaries[^1].LeftLimit.Value - 1) > 0.01 ||
    rationalBreak.LeftLimit.Kind != VariationLimitKind.PositiveInfinity ||
    rationalBreak.RightLimit.Kind != VariationLimitKind.NegativeInfinity ||
    unboundedRationalVariation.Intervals.Any(value => value.Trend != VariationTrend.Increasing))
    throw new Exception($"The unbounded variation table lost an asymptote or one-sided limit: " +
        $"x={rationalBreak.X}, left={rationalBreak.LeftLimit}, right={rationalBreak.RightLimit}, " +
        $"at−∞={unboundedRationalVariation.Boundaries[0].RightLimit}, " +
        $"at+∞={unboundedRationalVariation.Boundaries[^1].LeftLimit}, " +
        $"trends={string.Join(',', unboundedRationalVariation.Intervals.Select(value => value.Trend))}.");
var removableVariation = GraphComputationService.VariationTable(
    ExpressionEvaluator.CompileExpression("(x^2-1)/(x-1)"), -4, 4);
var removableHole = removableVariation.Boundaries.Single(value => value.IsDiscontinuity);
if (System.Math.Abs(removableHole.X - 1) > 0.01 ||
    removableHole.LeftLimit.Kind != VariationLimitKind.Finite ||
    removableHole.RightLimit.Kind != VariationLimitKind.Finite ||
    System.Math.Abs(removableHole.LeftLimit.Value - 2) > 0.01 ||
    System.Math.Abs(removableHole.RightLimit.Value - 2) > 0.01)
    throw new Exception("The variation table did not retain a removable discontinuity.");
var absoluteVariation = GraphComputationService.VariationTable(
    ExpressionEvaluator.CompileExpression("abs(x)"),
    double.NegativeInfinity, double.PositiveInfinity);
if (!absoluteVariation.Boundaries.Any(value => value.IsNonDifferentiable && System.Math.Abs(value.X) < 0.01) ||
    absoluteVariation.Intervals.Count != 2 ||
    absoluteVariation.Intervals[0].Trend != VariationTrend.Decreasing ||
    absoluteVariation.Intervals[1].Trend != VariationTrend.Increasing)
    throw new Exception("The variation table did not classify the cusp of abs(x).");
var wrappedAbsoluteVariation = GraphComputationService.VariationTable(
    ExpressionEvaluator.CompileExpression("sqrt((x-1)^2)"), -3, 4);
if (wrappedAbsoluteVariation.Boundaries.Any(value => value.IsDiscontinuity) ||
    !wrappedAbsoluteVariation.Boundaries.Any(value => value.IsNonDifferentiable && System.Math.Abs(value.X - 1) < 0.01))
    throw new Exception("A continuous square-root cusp was misclassified as a discontinuity.");
var squareRootVariation = GraphComputationService.VariationTable(
    ExpressionEvaluator.CompileExpression("sqrt(x-1)"),
    double.NegativeInfinity, double.PositiveInfinity);
if (squareRootVariation.Boundaries.Count != 3 || squareRootVariation.Intervals.Count != 2 ||
    !squareRootVariation.Boundaries.Any(value => value.IsDiscontinuity && System.Math.Abs(value.X - 1) < 0.01) ||
    squareRootVariation.Intervals[0].Trend != VariationTrend.Undefined ||
    squareRootVariation.Intervals[^1].Trend != VariationTrend.Increasing)
    throw new Exception("The variation table did not preserve a one-sided domain boundary.");
Exception? variationRenderFailure = null;
var variationRenderThread = new Thread(() =>
{
    try
    {
        var visualData = new VariationTableData
        {
            FunctionName = "f₁", Expression = "(x+1)/(x+2)", RangeStart = "−∞", RangeEnd = "+∞",
            Boundaries =
            [
                new() { X = "−∞", RightLimit = "1" },
                new() { X = "−2", LeftLimit = "+∞", RightLimit = "−∞", IsDiscontinuity = true },
                new() { X = "+∞", LeftLimit = "1" }
            ],
            Intervals =
            [
                new() { Direction = VariationDirection.Increasing },
                new() { Direction = VariationDirection.Increasing }
            ]
        };
        Type controlType = typeof(MainWindow).Assembly.GetType(
            "MathNote.Desktop.VariationTableControl", throwOnError: true)!;
        var control = (FrameworkElement)(Activator.CreateInstance(controlType,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null, args: [visualData], culture: null)
            ?? throw new Exception("Could not create the variation-table renderer."));
        control.Measure(new System.Windows.Size(700, 218));
        control.Arrange(new Rect(0, 0, 700, 218));
        control.UpdateLayout();
        var bitmap = new RenderTargetBitmap(700, 218, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(control);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = new MemoryStream();
        encoder.Save(output);
        if (output.Length < 2_000) throw new Exception("The variation-table renderer produced an empty image.");
        string? previewPath = Environment.GetEnvironmentVariable("MATHNOTE_VARIATION_PREVIEW");
        if (!string.IsNullOrWhiteSpace(previewPath)) File.WriteAllBytes(previewPath, output.ToArray());
    }
    catch (Exception exception) { variationRenderFailure = exception; }
});
variationRenderThread.SetApartmentState(ApartmentState.STA);
variationRenderThread.Start();
variationRenderThread.Join();
if (variationRenderFailure is not null)
    throw new Exception("The variation-table visual smoke test failed.", variationRenderFailure);
var graphDependencyDocument = new NoteDocument();
var dependencySource = new GraphExpression { Name = "f_1", Expression = "x^2" };
var dependencyTransform = new GraphExpression
{
    Name = "f_2", Expression = "2*(x-1)^2", TransformKind = GraphTransformKind.Affine,
    SourceExpressionId = dependencySource.Id, HorizontalShift = 1, VerticalScale = 2
};
graphDependencyDocument.Graphs.Add(new GraphWidget { Expressions = [dependencySource, dependencyTransform] });
if (GeometryDocumentIntegrity.Validate(graphDependencyDocument).Count != 0)
    throw new Exception("A valid graph transformation dependency failed integrity validation.");
dependencySource.TransformKind = GraphTransformKind.Affine;
dependencySource.SourceExpressionId = dependencyTransform.Id;
if (!GeometryDocumentIntegrity.Validate(graphDependencyDocument)
        .Any(value => value.Contains("cyclic", StringComparison.OrdinalIgnoreCase)))
    throw new Exception("A cyclic graph transformation dependency was accepted.");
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
float softPressure = InkPressureCurve.Map(0.25f, InkPressureProfile.Soft);
float balancedPressure = InkPressureCurve.Map(0.25f, InkPressureProfile.Balanced);
float firmPressure = InkPressureCurve.Map(0.25f, InkPressureProfile.Firm);
if (!(softPressure > balancedPressure && balancedPressure > firmPressure))
    throw new Exception("Ink pressure profiles are not ordered correctly for a light touch.");
if (InkPressureCurve.Map(-1, InkPressureProfile.Balanced) < 0 ||
    InkPressureCurve.Map(2, InkPressureProfile.Balanced) > 1)
    throw new Exception("Ink pressure mapping escaped the supported 0..1 range.");
Equal(0f, InkPressureCurve.FromWindowsPointer(0, isReported: true));
Equal(0.5f, InkPressureCurve.FromWindowsPointer(512, isReported: true));
Equal(1f, InkPressureCurve.FromWindowsPointer(1024, isReported: true));
Equal(1f, InkPressureCurve.FromWindowsPointer(8191, isReported: true));
Equal(0.5f, InkPressureCurve.FromWindowsPointer(0, isReported: false));
Equal(0f, InkPressureCurve.FromDeviceRange(0, 0, 8191));
if (System.Math.Abs(InkPressureCurve.FromDeviceRange(4096, 0, 8191) - 0.5f) > 0.001f)
    throw new Exception("Raw pressure midpoint normalization failed.");
Equal(1f, InkPressureCurve.FromDeviceRange(8191, 0, 8191));
Equal(0.5f, InkPressureCurve.FromDeviceRange(5, 5, 5));
var pressureStroke = new Stroke(new StylusPointCollection
{
    new StylusPoint(10, 10, 0.12f),
    new StylusPoint(20, 20, 0.55f),
    new StylusPoint(30, 30, 0.94f)
});
pressureStroke.DrawingAttributes.IgnorePressure = false;
var pressureRoundTrip = InkBinarySerializer.Deserialize(
    InkBinarySerializer.Serialize(new StrokeCollection { pressureStroke }));
if (pressureRoundTrip.Count != 1 || pressureRoundTrip[0].DrawingAttributes.IgnorePressure ||
    pressureRoundTrip[0].StylusPoints[2].PressureFactor <= pressureRoundTrip[0].StylusPoints[0].PressureFactor)
    throw new Exception("Pressure-aware ink did not survive the ISF round-trip.");
float previousMappedPressure = 0;
foreach (float rawPressure in new[] { 0f, 0.05f, 0.2f, 0.5f, 0.8f, 1f })
{
    float mappedPressure = InkPressureCurve.Map(rawPressure, InkPressureProfile.Balanced);
    if (mappedPressure < previousMappedPressure)
        throw new Exception("The ink pressure curve is not monotonic.");
    previousMappedPressure = mappedPressure;
}
static Stroke ConstantPressureStroke(float pressure, bool ignorePressure)
{
    var attributes = new DrawingAttributes
    {
        Width = 10, Height = 10, IgnorePressure = ignorePressure, FitToCurve = true
    };
    return new Stroke(new StylusPointCollection
    {
        new StylusPoint(0, 0, pressure),
        new StylusPoint(50, 0, pressure),
        new StylusPoint(100, 0, pressure)
    }, attributes);
}
double lightPressureHeight = ConstantPressureStroke(0.1f, ignorePressure: false).GetBounds().Height;
double hardPressureHeight = ConstantPressureStroke(1f, ignorePressure: false).GetBounds().Height;
if (hardPressureHeight < lightPressureHeight * 2)
    throw new Exception("WPF pressure rendering did not produce a visibly wider hard stroke.");
double uniformLightHeight = ConstantPressureStroke(0.1f, ignorePressure: true).GetBounds().Height;
double uniformHardHeight = ConstantPressureStroke(1f, ignorePressure: true).GetBounds().Height;
if (System.Math.Abs(uniformLightHeight - uniformHardHeight) > 0.01)
    throw new Exception("Uniform-width mouse fallback still responded to pressure.");
Exception? pressureCanvasFailure = null;
var pressureCanvasThread = new Thread(() =>
{
    try
    {
        var canvas = new PressureAwareInkCanvas();
        if (!canvas.DefaultStylusPointDescription.HasProperty(StylusPointProperties.NormalPressure))
            throw new Exception("PressureAwareInkCanvas does not request NormalPressure packets.");
        canvas.ConfigurePressure(true, InkPressureProfile.Soft);
        canvas.ConfigurePressure(false, InkPressureProfile.Firm);
        var window = new Window { Width = 320, Height = 240, Content = canvas, ShowInTaskbar = false };
        window.Show();
        Type nativeSampleType = typeof(PressureAwareInkCanvas).Assembly.GetType(
            "MathNote.Desktop.NativePenSample", throwOnError: true)!;
        object nativeSample = Activator.CreateInstance(
            nativeSampleType,
            20,
            20,
            0.4f,
            true,
            "Smoke test",
            true,
            false)!;
        object tiltedSample = Activator.CreateInstance(
            nativeSampleType,
            20,
            20,
            0.4f,
            true,
            "Smoke test",
            true,
            false,
            55,
            20)!;
        var tiltedAttributes = new DrawingAttributes { Width = 8, Height = 8 };
        MethodInfo applyNativeTilt = typeof(PressureAwareInkCanvas).GetMethod(
            "ApplyNativeTilt", BindingFlags.Static | BindingFlags.NonPublic)!;
        applyNativeTilt.Invoke(null, [tiltedAttributes, tiltedSample]);
        if (tiltedAttributes.Height >= 8 || tiltedAttributes.StylusTipTransform.IsIdentity)
            throw new Exception("Native pen tilt was not reflected in the brush nib without altering pressure input.");
        Array nativeSamples = Array.CreateInstance(nativeSampleType, 1);
        nativeSamples.SetValue(nativeSample, 0);
        MethodInfo beginNativeStroke = typeof(PressureAwareInkCanvas).GetMethod(
            "BeginNativeStroke",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        beginNativeStroke.Invoke(canvas, [nativeSamples]);
        if (canvas.Strokes.Count != 1 || canvas.Strokes[0].StylusPoints.Count == 0)
            throw new Exception("A native pressure stroke was not seeded with its first point.");
        MethodInfo appendNativeSamples = typeof(PressureAwareInkCanvas).GetMethod(
            "AppendNativeSamples",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        Array movementSamples = Array.CreateInstance(nativeSampleType, 3);
        for (int index = 0; index < movementSamples.Length; index++)
        {
            movementSamples.SetValue(Activator.CreateInstance(
                nativeSampleType,
                40 + index * 24,
                32 + index * 9,
                0.45f + index * 0.15f,
                true,
                "Wintab",
                true,
                false), index);
        }
        appendNativeSamples.Invoke(canvas, [movementSamples, false, false]);
        if (canvas.Strokes[0].StylusPoints.Count != 4 ||
            canvas.Strokes[0].StylusPoints[^1].X - canvas.Strokes[0].StylusPoints[0].X < 40)
            throw new Exception("Native Wintab movement packets collapsed into a single dot.");
        Type wintabContext = typeof(PressureAwareInkCanvas).Assembly.GetType(
            "MathNote.Desktop.WintabPenContext", throwOnError: true)!;
        MethodInfo mapWintabAxis = wintabContext.GetMethod(
            "MapAxis",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        int mappedX = (int)mapWintabAxis.Invoke(
            null, [800, 0, 1536, 0, 1920])!;
        int mappedY = (int)mapWintabAxis.Invoke(
            null, [432, 0, 864, 0, 1080])!;
        Equal(1000, mappedX);
        Equal(540, mappedY);
        Equal(-500, (int)mapWintabAxis.Invoke(
            null, [384, 0, 1536, -980, 1920])!);
        MethodInfo mirrorWintabAxis = wintabContext.GetMethod(
            "MirrorAxis", BindingFlags.Static | BindingFlags.NonPublic)!;
        Equal(980, (int)mirrorWintabAxis.Invoke(null, [100, 0, 1080])!);
        Equal(930, (int)mirrorWintabAxis.Invoke(null, [-50, -100, 1080])!);
        MethodInfo detectMirroredY = wintabContext.GetMethod(
            "DetectMirroredYAxis", BindingFlags.Static | BindingFlags.NonPublic)!;
        if (detectMirroredY.Invoke(null, [600, 100, 980, 605, 974]) is not true ||
            detectMirroredY.Invoke(null, [600, 100, 980, 605, 106]) is not false)
            throw new Exception("Wintab Y-axis orientation was inferred incorrectly.");
        if (detectMirroredY.Invoke(null, [600, 100, 980, 900, 974]) is not null ||
            detectMirroredY.Invoke(null, [600, 500, 580, 605, 540]) is not null)
            throw new Exception("Ambiguous or stale cursor data changed Wintab Y orientation.");
        window.Close();

        var eraserCanvas = new PressureAwareInkCanvas
        {
            Width = 240, Height = 150,
            Background = System.Windows.Media.Brushes.White,
            EditingMode = System.Windows.Controls.InkCanvasEditingMode.Ink
        };
        eraserCanvas.ConfigurePressure(true, InkPressureProfile.Balanced);
        var eraserWindow = new Window
        {
            Width = 300, Height = 210,
            Content = eraserCanvas, ShowInTaskbar = false
        };
        eraserWindow.Show();
        eraserWindow.UpdateLayout();
        Type wintabSampleType = typeof(PressureAwareInkCanvas).Assembly.GetType(
            "MathNote.Desktop.WintabPenSample", throwOnError: true)!;
        MethodInfo handleWintab = typeof(PressureAwareInkCanvas).GetMethod(
            "HandleWintabSample", BindingFlags.Instance | BindingFlags.NonPublic)!;
        void SendWintab(double x, double y, bool contact, bool erase)
        {
            Point screen = eraserCanvas.PointToScreen(new Point(x, y));
            object packet = Activator.CreateInstance(wintabSampleType,
                (int)System.Math.Round(screen.X), (int)System.Math.Round(screen.Y),
                contact ? 0.6f : 0f, contact, erase)!;
            handleWintab.Invoke(eraserCanvas, [packet]);
        }
        eraserCanvas.Strokes.Add(new Stroke(new StylusPointCollection
        {
            new StylusPoint(30, 50), new StylusPoint(120, 50)
        }));
        SendWintab(70, 50, false, true);
        if (eraserCanvas.EditingMode != System.Windows.Controls.InkCanvasEditingMode.EraseByStroke ||
            !eraserCanvas.IsDirectEraserInputActive)
            throw new Exception("Wintab did not arm erasing while the pen was hovering.");
        SendWintab(70, 50, true, true);
        if (eraserCanvas.EditingMode != System.Windows.Controls.InkCanvasEditingMode.EraseByStroke ||
            !eraserCanvas.IsDirectEraserInputActive)
            throw new Exception("Wintab erasing left WPF's ink renderer active.");
        eraserCanvas.Strokes.Add(new Stroke(new StylusPointCollection
        {
            new StylusPoint(30, 80), new StylusPoint(120, 80)
        }));
        SendWintab(70, 80, true, false);
        if (eraserCanvas.Strokes.Count != 0)
            throw new Exception("A flickering Wintab eraser flag created an ink fragment.");
        SendWintab(70, 50, false, true);
        if (eraserCanvas.EditingMode != System.Windows.Controls.InkCanvasEditingMode.EraseByStroke ||
            !eraserCanvas.IsDirectEraserInputActive)
            throw new Exception("A hovering eraser was disarmed immediately after pointer-up.");
        SendWintab(70, 50, false, false);
        if (eraserCanvas.EditingMode != System.Windows.Controls.InkCanvasEditingMode.Ink ||
            eraserCanvas.IsDirectEraserInputActive)
            throw new Exception("Wintab erasing did not restore the Pen editing state.");
        if (eraserCanvas.Strokes.Count != 0)
            throw new Exception("A Wintab pen-side eraser wrote instead of deleting ink.");
        SendWintab(35, 65, true, false);
        SendWintab(90, 65, true, false);
        SendWintab(90, 65, false, false);
        if (eraserCanvas.Strokes.Count != 1 ||
            eraserCanvas.Strokes[0].StylusPoints.Count < 2)
            throw new Exception("Wintab writing did not resume after the pen eraser.");
        var highlightAttributes = eraserCanvas.DefaultDrawingAttributes.Clone();
        highlightAttributes.IsHighlighter = true;
        highlightAttributes.Width = 16;
        highlightAttributes.Height = 16;
        eraserCanvas.DefaultDrawingAttributes = highlightAttributes;
        SendWintab(35, 100, true, false);
        SendWintab(55, 100, true, true);
        if (eraserCanvas.Strokes.Any(stroke => stroke.DrawingAttributes.IsHighlighter))
            throw new Exception("A delayed eraser flag left a highlighter preview fragment.");
        SendWintab(55, 100, false, true);
        eraserCanvas.EditingMode = System.Windows.Controls.InkCanvasEditingMode.EraseByStroke;
        SendWintab(70, 65, true, false);
        SendWintab(70, 65, false, false);
        if (eraserCanvas.Strokes.Count != 0)
            throw new Exception("Wintab packets ignored the selected Eraser tool.");
        eraserCanvas.ConfigurePressure(false, InkPressureProfile.Balanced);
        eraserCanvas.EditingMode = System.Windows.Controls.InkCanvasEditingMode.Ink;
        eraserCanvas.Strokes.Add(new Stroke(new StylusPointCollection
        {
            new StylusPoint(30, 120), new StylusPoint(120, 120)
        }));
        SendWintab(70, 120, true, true);
        if (eraserCanvas.Strokes.Count != 1 || eraserCanvas.UsesDirectPenPipeline ||
            eraserCanvas.EditingMode != System.Windows.Controls.InkCanvasEditingMode.EraseByStroke ||
            !eraserCanvas.IsDirectEraserInputActive)
            throw new Exception("Pressure-disabled highlighter did not delegate erasing to WPF.");
        SendWintab(70, 120, false, false);
        if (eraserCanvas.EditingMode != System.Windows.Controls.InkCanvasEditingMode.Ink ||
            eraserCanvas.IsDirectEraserInputActive)
            throw new Exception("Highlighter did not return from its WPF eraser mode.");
        eraserWindow.Close();

        var scrolledCanvas = new PressureAwareInkCanvas
        {
            Width = 400,
            Height = 600,
            Background = System.Windows.Media.Brushes.White
        };
        var zoomedHost = new System.Windows.Controls.Grid
        {
            Width = 400,
            Height = 600,
            RenderTransform = new System.Windows.Media.ScaleTransform(1.3, 1.3)
        };
        zoomedHost.Children.Add(scrolledCanvas);
        var scroller = new System.Windows.Controls.ScrollViewer
        {
            Content = zoomedHost,
            HorizontalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto
        };
        var scrolledWindow = new Window
        {
            Width = 320,
            Height = 240,
            Content = scroller,
            ShowInTaskbar = false
        };
        scrolledWindow.Show();
        scroller.ScrollToVerticalOffset(140);
        scroller.ScrollToHorizontalOffset(30);
        scrolledWindow.UpdateLayout();
        Point targetOnPage = new(100, 160);
        Point screenPoint = scrolledCanvas.PointToScreen(targetOnPage);
        Array scrolledSample = Array.CreateInstance(nativeSampleType, 1);
        scrolledSample.SetValue(Activator.CreateInstance(
            nativeSampleType,
            (int)System.Math.Round(screenPoint.X),
            (int)System.Math.Round(screenPoint.Y),
            0.55f,
            true,
            "Wintab",
            true,
            false), 0);
        beginNativeStroke.Invoke(scrolledCanvas, [scrolledSample]);
        StylusPoint placedPoint = scrolledCanvas.Strokes[0].StylusPoints[0];
        if (System.Math.Abs(placedPoint.X - targetOnPage.X) > 1 ||
            System.Math.Abs(placedPoint.Y - targetOnPage.Y) > 1)
            throw new Exception("A pen packet was misplaced on a scrolled, zoomed notebook page.");
        scrolledWindow.Close();

        var layeredNotebook = new System.Windows.Controls.Grid
        {
            Width = 220,
            Height = 100
        };
        layeredNotebook.Children.Add(new System.Windows.Controls.Canvas
        {
            Background = System.Windows.Media.Brushes.White
        });
        var objectLayer = new System.Windows.Controls.Canvas
        {
            IsHitTestVisible = false
        };
        var graphFixture = new System.Windows.Controls.Border
        {
            Width = 120,
            Height = 20,
            Background = System.Windows.Media.Brushes.CornflowerBlue
        };
        System.Windows.Controls.Canvas.SetLeft(graphFixture, 50);
        System.Windows.Controls.Canvas.SetTop(graphFixture, 70);
        objectLayer.Children.Add(graphFixture);
        layeredNotebook.Children.Add(objectLayer);
        var inkLayer = new System.Windows.Controls.InkCanvas
        {
            Background = System.Windows.Media.Brushes.Transparent
        };
        var highlight = new Stroke(new StylusPointCollection
        {
            new StylusPoint(20, 50),
            new StylusPoint(200, 50)
        }, new DrawingAttributes
        {
            Color = System.Windows.Media.Color.FromRgb(250, 204, 21),
            Width = 28,
            Height = 28,
            IsHighlighter = true
        });
        inkLayer.Strokes.Add(highlight);
        inkLayer.Strokes.Add(new Stroke(new StylusPointCollection
        {
            new StylusPoint(20, 80),
            new StylusPoint(200, 80)
        }, new DrawingAttributes
        {
            Color = System.Windows.Media.Colors.Black,
            Width = 10,
            Height = 10
        }));
        layeredNotebook.Children.Add(inkLayer);
        var contentLayer = new System.Windows.Controls.Canvas
        {
            Background = System.Windows.Media.Brushes.Transparent,
            IsHitTestVisible = false
        };
        var blackTextFixture = new System.Windows.Controls.Border
        {
            Width = 120,
            Height = 24,
            Background = System.Windows.Media.Brushes.Black
        };
        System.Windows.Controls.Canvas.SetLeft(blackTextFixture, 50);
        System.Windows.Controls.Canvas.SetTop(blackTextFixture, 38);
        contentLayer.Children.Add(blackTextFixture);
        layeredNotebook.Children.Add(contentLayer);
        layeredNotebook.Measure(new Size(220, 100));
        layeredNotebook.Arrange(new Rect(0, 0, 220, 100));
        layeredNotebook.UpdateLayout();
        var rendered = new RenderTargetBitmap(220, 100, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        rendered.Render(layeredNotebook);
        var pixels = new byte[220 * 100 * 4];
        rendered.CopyPixels(pixels, 220 * 4, 0);
        static (byte Red, byte Green, byte Blue) Pixel(byte[] data, int x, int y)
        {
            int index = (y * 220 + x) * 4;
            return (data[index + 2], data[index + 1], data[index]);
        }
        var protectedTextPixel = Pixel(pixels, 100, 50);
        if (protectedTextPixel != (0, 0, 0))
            throw new Exception("Highlighter compositing faded foreground notebook content.");
        var markerPixel = Pixel(pixels, 30, 50);
        if (markerPixel.Red < 240 || markerPixel.Green > 238 || markerPixel.Blue > 180)
            throw new Exception("The default highlighter is still too pale or desaturated.");
        if (Pixel(pixels, 100, 80) != (0, 0, 0))
            throw new Exception("A graph rendered above the pen stroke and hid it.");

        var pdfPixels = new byte[220 * 100 * 4];
        for (int y = 0; y < 100; y++)
        for (int x = 0; x < 220; x++)
        {
            int index = (y * 220 + x) * 4;
            byte shade = x is >= 50 and < 170 && y is >= 44 and < 56
                ? (byte)0 : (byte)255;
            pdfPixels[index] = shade;
            pdfPixels[index + 1] = shade;
            pdfPixels[index + 2] = shade;
            pdfPixels[index + 3] = 255;
        }
        var pdfBitmap = System.Windows.Media.Imaging.BitmapSource.Create(
            220, 100, 96, 96, System.Windows.Media.PixelFormats.Bgra32,
            null, pdfPixels, 220 * 4);
        Type contrastType = typeof(PressureAwareInkCanvas).Assembly.GetType(
            "MathNote.Desktop.PdfHighlightContrast", throwOnError: true)!;
        MethodInfo createContrast = contrastType.GetMethod(
            "Create", BindingFlags.Static | BindingFlags.NonPublic)!;
        var contrastBitmap = (System.Windows.Media.Imaging.BitmapSource)createContrast.Invoke(
            null, [pdfBitmap])!;
        var pdfTestLayers = new System.Windows.Controls.Grid { Width = 220, Height = 100 };
        pdfTestLayers.Children.Add(new System.Windows.Controls.Image
        {
            Source = pdfBitmap, Width = 220, Height = 100
        });
        var pdfInk = new System.Windows.Controls.InkCanvas
        {
            Background = System.Windows.Media.Brushes.Transparent
        };
        var pdfHighlight = highlight.Clone();
        var redAnnotation = new Stroke(new StylusPointCollection
        {
            new StylusPoint(100, 50), new StylusPoint(130, 50)
        }, new DrawingAttributes
        {
            Color = System.Windows.Media.Colors.Red, Width = 8, Height = 8
        });
        pdfInk.Strokes.Add(pdfHighlight);
        pdfInk.Strokes.Add(redAnnotation);
        pdfTestLayers.Children.Add(pdfInk);
        var pdfContrastLayer = new System.Windows.Controls.Canvas
        {
            Width = 220, Height = 100, IsHitTestVisible = false,
            Clip = new System.Windows.Media.CombinedGeometry(
                System.Windows.Media.GeometryCombineMode.Exclude,
                pdfHighlight.GetGeometry(), redAnnotation.GetGeometry())
        };
        pdfContrastLayer.Children.Add(new System.Windows.Controls.Image
        {
            Source = contrastBitmap, Width = 220, Height = 100
        });
        pdfTestLayers.Children.Add(pdfContrastLayer);
        pdfTestLayers.Measure(new Size(220, 100));
        pdfTestLayers.Arrange(new Rect(0, 0, 220, 100));
        pdfTestLayers.UpdateLayout();
        var pdfRendered = new RenderTargetBitmap(
            220, 100, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        pdfRendered.Render(pdfTestLayers);
        var pdfResult = new byte[220 * 100 * 4];
        pdfRendered.CopyPixels(pdfResult, 220 * 4, 0);
        if (Pixel(pdfResult, 75, 50) != (0, 0, 0))
            throw new Exception("A PDF text pixel faded beneath the highlighter.");
        if (Pixel(pdfResult, 30, 50).Red < 220 ||
            Pixel(pdfResult, 30, 50).Green > 245)
            throw new Exception("The PDF contrast layer hid the highlighter on white paper.");
        if (Pixel(pdfResult, 115, 50).Red < 240 ||
            Pixel(pdfResult, 115, 50).Green > 30)
            throw new Exception("PDF contrast restoration covered a normal pen annotation.");

        var graphLayers = new System.Windows.Controls.Grid { Width = 220, Height = 100 };
        graphLayers.Children.Add(new System.Windows.Controls.Border
        {
            Background = System.Windows.Media.Brushes.White
        });
        var graphObjects = new System.Windows.Controls.Canvas
        {
            Width = 220, Height = 100, IsHitTestVisible = false
        };
        var graphSurface = new System.Windows.Controls.Border
        {
            Width = 180, Height = 40, Background = System.Windows.Media.Brushes.White
        };
        System.Windows.Controls.Canvas.SetLeft(graphSurface, 20);
        System.Windows.Controls.Canvas.SetTop(graphSurface, 30);
        graphObjects.Children.Add(graphSurface);
        var graphLabel = new System.Windows.Controls.Border
        {
            Width = 55, Height = 5, Background = System.Windows.Media.Brushes.Black
        };
        System.Windows.Controls.Canvas.SetLeft(graphLabel, 80);
        System.Windows.Controls.Canvas.SetTop(graphLabel, 48);
        graphObjects.Children.Add(graphLabel);
        graphLayers.Children.Add(graphObjects);
        graphLayers.Children.Add(new System.Windows.Controls.InkCanvas
        {
            Background = System.Windows.Media.Brushes.Transparent,
            Strokes = new StrokeCollection { highlight.Clone() }
        });
        graphLayers.Measure(new Size(220, 100));
        graphLayers.Arrange(new Rect(0, 0, 220, 100));
        graphLayers.UpdateLayout();
        MethodInfo createFromVisual = contrastType.GetMethod(
            "CreateFromVisual", BindingFlags.Static | BindingFlags.NonPublic)!;
        var graphContrast = (System.Windows.Media.Imaging.BitmapSource)createFromVisual.Invoke(
            null, [graphObjects, new Rect(0, 0, 220, 100)])!;
        var graphContrastLayer = new System.Windows.Controls.Canvas
        {
            Width = 220, Height = 100,
            IsHitTestVisible = false,
            Clip = highlight.GetGeometry()
        };
        graphContrastLayer.Children.Add(new System.Windows.Controls.Image
        {
            Source = graphContrast, Width = 220, Height = 100
        });
        graphLayers.Children.Add(graphContrastLayer);
        graphLayers.UpdateLayout();
        var graphRendered = new RenderTargetBitmap(
            220, 100, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        graphRendered.Render(graphLayers);
        var graphPixels = new byte[220 * 100 * 4];
        graphRendered.CopyPixels(graphPixels, 220 * 4, 0);
        if (Pixel(graphPixels, 100, 50) != (0, 0, 0))
            throw new Exception("Graph labels faded beneath the highlighter.");
        if (Pixel(graphPixels, 50, 50).Red < 220 ||
            Pixel(graphPixels, 50, 50).Green > 245)
            throw new Exception("Graph contrast restoration hid the highlighter colour.");

        var handwrittenInk = new System.Windows.Controls.InkCanvas
        {
            Width = 220, Height = 100,
            Background = System.Windows.Media.Brushes.White
        };
        handwrittenInk.Strokes.Add(redAnnotation.Clone());
        handwrittenInk.Strokes.Add(highlight.Clone());
        handwrittenInk.Measure(new Size(220, 100));
        handwrittenInk.Arrange(new Rect(0, 0, 220, 100));
        var handwrittenBitmap = new RenderTargetBitmap(
            220, 100, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        handwrittenBitmap.Render(handwrittenInk);
        var handwrittenPixels = new byte[220 * 100 * 4];
        handwrittenBitmap.CopyPixels(handwrittenPixels, 220 * 4, 0);
        if (Pixel(handwrittenPixels, 115, 50).Red < 240 ||
            Pixel(handwrittenPixels, 115, 50).Green > 30)
            throw new Exception("Handwritten ink faded under a later highlighter stroke.");
    }
    catch (Exception exception) { pressureCanvasFailure = exception; }
});
pressureCanvasThread.SetApartmentState(ApartmentState.STA);
pressureCanvasThread.Start();
pressureCanvasThread.Join();
if (pressureCanvasFailure is not null)
    throw new Exception("The pressure-aware InkCanvas integration failed.", pressureCanvasFailure);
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
if (GeometryNameService.NextAvailableIndexedName("B", ["B"]) != "B_1" ||
    GeometryNameService.NextAvailableIndexedName("A", ["A", "A_1"]) != "A_2" ||
    GeometryNameService.NextAvailableIndexedName("A_1", ["A", "A_1", "A_2"]) != "A_3")
    throw new Exception("Rename collision displacement did not select the next family index.");
if (GeometryNameService.Normalize("A₁") != "A_1" ||
    GeometryNameService.Normalize("A_{12}") != "A_12" ||
    GeometryNameService.ToDisplayName("M_10") != "M₁₀")
    throw new Exception("LaTeX-style geometry subscripts were not normalized and displayed correctly.");

var constrainedCopySource = new GeometryPoint
{
    Kind = GeometryPointKind.PointOnLine,
    ConstraintItemId = Guid.NewGuid(),
    Parents = [Guid.NewGuid(), Guid.NewGuid()],
    Parameter1 = 0.4
};
var constrainedCopy = constrainedCopySource.Copy();
if (constrainedCopy.ConstraintItemId != constrainedCopySource.ConstraintItemId)
    throw new Exception("A constrained point lost its owning object during copy/history capture.");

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
var tangentConstruction = advancedConstruction.AddExternalTangents(
    externalPoint.Id, circleCenter.Id, circleRadius.Id);
if (tangentConstruction.Count != 2 || tangentConstruction.Any(pair =>
        !pair.Contact.IsVisible || !pair.Contact.ShowLabel ||
        pair.Contact.Kind != GeometryPointKind.TangentPoint ||
        pair.Line.PointIds.Count != 2 || pair.Line.PointIds[1] != pair.Contact.Id))
    throw new Exception("External tangents must expose both named contact points.");
foreach (var (contact, line) in tangentConstruction)
{
    var position = GeometryEngine.Resolve(advanced, contact.Id);
    Equal(5, System.Math.Sqrt(position.X * position.X + position.Y * position.Y));
    contact.IsVisible = false;
    if (!advanced.Geometry.Contains(line))
        throw new Exception("Hiding a tangent contact must preserve its tangent line.");
    contact.IsVisible = true;
}
externalPoint.X = 14;
if (System.Math.Abs(GeometryEngine.Resolve(advanced, tangentConstruction[0].Contact.Id).X -
                    tangentConstruction[0].Contact.X) < .01)
    throw new Exception("The tangent contact must stay dependent on the moving source.");
externalPoint.X = 13;
int tangentPointCount = advanced.Points.Count;
int tangentLineCount = advanced.Geometry.Count;
externalPoint.X = 2;
try
{
    advancedConstruction.AddExternalTangents(externalPoint.Id, circleCenter.Id, circleRadius.Id);
    throw new Exception("An interior point must not produce real tangents.");
}
catch (InvalidDataException) { }
Equal(tangentPointCount, advanced.Points.Count);
Equal(tangentLineCount, advanced.Geometry.Count);
externalPoint.X = 13;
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
    var persistedFunction = new GraphExpression { Name = "f_1", Expression = "a*x^2", Color = "#7C3AED" };
    var persistedTransform = new GraphExpression
    {
        Name = "f_2", Expression = "2*((x-1)^2)+3", TransformKind = GraphTransformKind.Affine,
        SourceExpressionId = persistedFunction.Id, HorizontalShift = 1, VerticalShift = 3,
        HorizontalScale = 1, VerticalScale = 2, Color = "#DC2626"
    };
    persisted.Graphs.Add(new GraphWidget
    {
        Name = "Graph 1", X = 100, Y = 200, Width = 640, Height = 400,
        Expressions = [persistedFunction, persistedTransform],
        Sliders = [new GraphSlider { Name = "a", Value = 2 }]
    });
    persisted.ThreeDWorkspaces.Add(new ThreeDWidget
    {
        Name = "Space", Objects = [new ThreeDObject { Kind = ThreeDObjectKind.Plane, X2 = 0, Y2 = 1, Z2 = 0 }]
    });
    persisted.StatisticsWorkspaces.Add(new StatisticsWidget
    {
        Data = "2,20%\n4,30%\n6,50%", ChartKind = StatisticsChartKind.Table,
        DataKind = StatisticsDataKind.Discrete, InputMode = StatisticsInputMode.RelativeFrequency
    });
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
    persisted.TextWidgets.Add(new TextWidget
    {
        Name = "Variation table 1", Kind = TextWidgetKind.VariationTable,
        Text = "Variation table · f_1 · −∞ to +∞", X = 80, Y = 540, Width = 560, Height = 218,
        VariationTable = new VariationTableData
        {
            GraphId = persisted.Graphs[0].Id, ExpressionId = persistedFunction.Id,
            FunctionName = "f_1", Expression = "a*x^2", RangeStart = "−∞", RangeEnd = "+∞",
            Boundaries =
            [
                new() { X = "−∞", RightLimit = "+∞" },
                new() { X = "0", Value = "0", LeftLimit = "0", RightLimit = "0", IsDefined = true, IsStationary = true },
                new() { X = "+∞", LeftLimit = "+∞" }
            ],
            Intervals =
            [
                new() { Direction = VariationDirection.Decreasing },
                new() { Direction = VariationDirection.Increasing }
            ]
        }
    });
    const string assetKey = "sample.png";
    byte[] imageAsset = [137, 80, 78, 71, 13, 10, 26, 10];
    byte[] pdfPageAsset = [137, 80, 78, 71, 1, 2, 3, 4];
    persisted.ImageWidgets.Add(new ImageWidget
    {
        Name = "Diagram", AssetKey = assetKey, X = 100, Y = 260, Width = 320, Height = 200,
        CropLeft = 0.1, CropTop = 0.05, CropRight = 0.2, CropBottom = 0.15,
        RotationDegrees = 90, LockAspectRatio = false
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
        loaded.Document.Graphs.Count != 1 || loaded.Document.Graphs[0].Expressions.Count != 2 ||
        loaded.Document.Graphs[0].Expressions[0].Name != "f_1" ||
        loaded.Document.Graphs[0].Expressions[1].TransformKind != GraphTransformKind.Affine ||
        loaded.Document.Graphs[0].Expressions[1].SourceExpressionId != persistedFunction.Id ||
        loaded.Document.Graphs[0].Expressions[1].VerticalScale != 2 ||
        loaded.Document.Graphs[0].Sliders[0].Value != 2 ||
        loaded.Document.ThreeDWorkspaces.Count != 1 || loaded.Document.ThreeDWorkspaces[0].Objects.Count != 1 ||
        loaded.Document.StatisticsWorkspaces.Count != 1 ||
        loaded.Document.StatisticsWorkspaces[0].DataKind != StatisticsDataKind.Discrete ||
        loaded.Document.StatisticsWorkspaces[0].InputMode != StatisticsInputMode.RelativeFrequency ||
        loaded.Document.StatisticsWorkspaces[0].ChartKind != StatisticsChartKind.Table ||
        loaded.Document.CasCells.Count != 1 ||
        loaded.Document.PageLayoutVersion != 1 || loaded.Document.Pages.Count != 4 ||
        loaded.Document.Pages[1].SizeKind != PaperSizeKind.A5 ||
        loaded.Document.Pages[3].BackgroundSourcePage != 3 ||
        loaded.Document.TextWidgets.Count != 3 || !loaded.Document.TextWidgets[0].IsBold ||
        loaded.Document.TextWidgets[0].Kind != TextWidgetKind.ValueTable ||
        loaded.Document.TextWidgets[0].Name != "Value table 1" ||
        loaded.Document.TextWidgets[1].Kind != TextWidgetKind.Equation ||
        loaded.Document.TextWidgets[2].VariationTable?.RangeStart != "−∞" ||
        loaded.Document.TextWidgets[2].VariationTable?.Intervals[1].Direction != VariationDirection.Increasing ||
        loaded.Document.ImageWidgets.Count != 1 ||
        loaded.Document.ImageWidgets[0].CropLeft != 0.1 ||
        loaded.Document.ImageWidgets[0].CropTop != 0.05 ||
        loaded.Document.ImageWidgets[0].CropRight != 0.2 ||
        loaded.Document.ImageWidgets[0].CropBottom != 0.15 ||
        loaded.Document.ImageWidgets[0].RotationDegrees != 90 ||
        loaded.Document.ImageWidgets[0].LockAspectRatio || loaded.Assets is null ||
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
    string pdfAssetKey = "created-from-pdf-page.png";
    var pdfNotebook = await new NoteService(store).CreateFromPagesAsync(
        "Lesson handout",
        [
            new NotebookPage
            {
                SizeKind = PaperSizeKind.SourcePdf, WidthPoints = 595.28, HeightPoints = 841.89,
                PaperStyle = PaperStyle.Plain, BackgroundAssetKey = pdfAssetKey,
                BackgroundSourceName = "lesson.pdf", BackgroundSourcePage = 1
            }
        ],
        new Dictionary<string, byte[]> { [pdfAssetKey] = pdfPageAsset });
    if (pdfNotebook.Document.Title != "Lesson handout" ||
        pdfNotebook.Document.PageCount != 1 || pdfNotebook.Document.Pages.Count != 1 ||
        pdfNotebook.Document.Pages[0].SizeKind != PaperSizeKind.SourcePdf ||
        pdfNotebook.Document.Pages[0].BackgroundSourcePage != 1 ||
        pdfNotebook.Assets is null || !pdfNotebook.Assets.ContainsKey(pdfAssetKey))
        throw new Exception("Creating a notebook directly from PDF pages added or lost page content.");

    string recoveryRoot = Path.Combine(temporaryRoot, "recovery");
    var recoveryStore = new LocalNoteStore(recoveryRoot);
    var recoveryDocument = new NoteDocument
    {
        Title = "Known good generation 1", PageCount = 1,
        Pages = [NotebookPage.Create(PaperSizeKind.A4, false, PaperStyle.Ruled)]
    };
    await recoveryStore.SaveAsync(new NotePackage(recoveryDocument, []));
    recoveryDocument.Title = "Known good generation 2";
    recoveryDocument.UpdatedUtc = DateTimeOffset.UtcNow.AddSeconds(1);
    await recoveryStore.SaveAsync(new NotePackage(recoveryDocument, []));
    string primaryPackage = Path.Combine(recoveryRoot, "Notes", $"{recoveryDocument.Id:N}.mathnote");
    await File.WriteAllBytesAsync(primaryPackage, [0x13, 0x37, 0x00]);
    NoteRecoveryNotice? recoveryNotice = null;
    var reopeningStore = new LocalNoteStore(recoveryRoot);
    reopeningStore.NoteRecovered += (_, notice) => recoveryNotice = notice;
    NotePackage? recoveredPackage = await reopeningStore.LoadAsync(recoveryDocument.Id);
    if (recoveredPackage?.Document.Title != "Known good generation 1" ||
        recoveryNotice is null || !File.Exists(primaryPackage) ||
        string.IsNullOrWhiteSpace(recoveryNotice.QuarantinedPackage) ||
        !File.Exists(recoveryNotice.QuarantinedPackage))
        throw new Exception("A corrupt primary note was not recovered and quarantined from its last known-good backup.");

    string interruptedRoot = Path.Combine(temporaryRoot, "interrupted-save");
    var uninterruptedStore = new LocalNoteStore(interruptedRoot);
    var interruptedDocument = new NoteDocument
    {
        Title = "Before interrupted save", PageCount = 1,
        Pages = [NotebookPage.Create(PaperSizeKind.A4, false, PaperStyle.Ruled)]
    };
    await uninterruptedStore.SaveAsync(new NotePackage(interruptedDocument, []));
    interruptedDocument.Title = "Must not replace primary";
    var failingStore = new LocalNoteStore(interruptedRoot,
        new TestFaultInjector(StorageCommitPoint.TemporaryPackageValidated));
    try
    {
        await failingStore.SaveAsync(new NotePackage(interruptedDocument, []));
        throw new Exception("The storage fault injector did not interrupt save.");
    }
    catch (TestStorageFaultException) { }
    NotePackage? afterInterruptedSave = await uninterruptedStore.LoadAsync(interruptedDocument.Id);
    if (afterInterruptedSave?.Document.Title != "Before interrupted save")
        throw new Exception("An interrupted save replaced the last known-good notebook.");

    interruptedDocument.Title = "Package committed before index crash";
    interruptedDocument.UpdatedUtc = DateTimeOffset.UtcNow.AddSeconds(2);
    var postReplaceFailure = new LocalNoteStore(interruptedRoot,
        new TestFaultInjector(StorageCommitPoint.PrimaryPackageReplaced));
    try
    {
        await postReplaceFailure.SaveAsync(new NotePackage(interruptedDocument, []));
        throw new Exception("The post-replace fault injector did not interrupt save.");
    }
    catch (TestStorageFaultException) { }
    var repairedIndexStore = new LocalNoteStore(interruptedRoot);
    NoteSummary? repairedSummary = (await repairedIndexStore.ListAsync())
        .SingleOrDefault(summary => summary.Id == interruptedDocument.Id);
    if (repairedSummary?.Title != "Package committed before index crash")
        throw new Exception("A pending package commit did not repair its metadata index after restart.");

    string lockedRoot = Path.Combine(temporaryRoot, "locked-primary");
    var lockedStore = new LocalNoteStore(lockedRoot);
    var lockedDocument = new NoteDocument
    {
        Title = "Locked primary remains valid", PageCount = 1,
        Pages = [NotebookPage.Create(PaperSizeKind.A4, false, PaperStyle.Ruled)]
    };
    await lockedStore.SaveAsync(new NotePackage(lockedDocument, []));
    string lockedPackagePath = Path.Combine(lockedRoot, "Notes", $"{lockedDocument.Id:N}.mathnote");
    await using (var lockedPackage = new FileStream(
                     lockedPackagePath, FileMode.Open, FileAccess.Read, FileShare.Read))
    {
        lockedDocument.Title = "Must not replace a locked primary";
        try
        {
            await lockedStore.SaveAsync(new NotePackage(lockedDocument, []));
            throw new Exception("Saving over a locked primary unexpectedly succeeded.");
        }
        catch (IOException) { }
    }
    NotePackage? afterLockedSave = await lockedStore.LoadAsync(lockedDocument.Id);
    if (afterLockedSave?.Document.Title != "Locked primary remains valid")
        throw new Exception("A failed locked-file save damaged the last known-good package.");

    string corruptIndexRoot = Path.Combine(temporaryRoot, "corrupt-index");
    var indexedStore = new LocalNoteStore(corruptIndexRoot);
    var indexedDocument = new NoteDocument
    {
        Title = "Rebuild index from package", PageCount = 1,
        Pages = [NotebookPage.Create(PaperSizeKind.A4, false, PaperStyle.Ruled)]
    };
    await indexedStore.SaveAsync(new NotePackage(indexedDocument, []));
    SqliteConnection.ClearAllPools();
    await File.WriteAllBytesAsync(Path.Combine(corruptIndexRoot, "notes.db"), [1, 2, 3, 4, 5]);
    var rebuiltIndexStore = new LocalNoteStore(corruptIndexRoot);
    if (!(await rebuiltIndexStore.ListAsync()).Any(note =>
            note.Id == indexedDocument.Id && note.Title == indexedDocument.Title) ||
        !Directory.EnumerateFiles(corruptIndexRoot, "notes.db.corrupt-*").Any())
        throw new Exception("A corrupt SQLite index was not quarantined and rebuilt from packages.");
}
finally
{
    SqliteConnection.ClearAllPools();
    if (Directory.Exists(temporaryRoot)) Directory.Delete(temporaryRoot, recursive: true);
}
Console.WriteLine("All MathNote smoke tests passed.");
Console.Out.Flush();
NativeProcess.TerminateProcess(NativeProcess.GetCurrentProcess(), 0);

sealed class TestStorageFaultException : IOException
{
}

sealed class TestFaultInjector(StorageCommitPoint target) : IStorageFaultInjector
{
    public void ThrowIfRequested(StorageCommitPoint point, Guid documentId)
    {
        if (point == target) throw new TestStorageFaultException();
    }
}

sealed class AcceptingAuthenticodeVerifier : IAuthenticodeVerifier
{
    public bool IsTrusted(string filePath) => File.Exists(filePath);
}

sealed class StaticUpdateHandler(IReadOnlyDictionary<string, byte[]> responses) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string path = request.RequestUri?.AbsolutePath ?? string.Empty;
        if (!responses.TryGetValue(path, out byte[]? bytes))
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(bytes), RequestMessage = request
        };
        response.Content.Headers.ContentLength = bytes.Length;
        return Task.FromResult(response);
    }
}

static class NativeProcess
{
    [DllImport("kernel32.dll")]
    internal static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool TerminateProcess(IntPtr process, uint exitCode);
}
