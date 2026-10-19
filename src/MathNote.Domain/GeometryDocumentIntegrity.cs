namespace MathNote.Domain;

/// <summary>Validates the stable-ID dependency graph used by saved notebooks.</summary>
public static class GeometryDocumentIntegrity
{
    public static IReadOnlyList<string> Validate(NoteDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var issues = new List<string>();
        var points = document.Points ?? new List<GeometryPoint>();
        var items = document.Geometry ?? new List<GeometryItem>();
        var graphs = document.Graphs ?? new List<GraphWidget>();
        var threeD = document.ThreeDWorkspaces ?? new List<ThreeDWidget>();
        var statistics = document.StatisticsWorkspaces ?? new List<StatisticsWidget>();
        var cas = document.CasCells ?? new List<CasCell>();
        var groups = document.Groups ?? new List<GeometryGroup>();
        var texts = document.TextWidgets ?? new List<TextWidget>();
        var images = document.ImageWidgets ?? new List<ImageWidget>();
        var pages = document.Pages ?? new List<NotebookPage>();
        var pointIds = points.Select(point => point.Id).ToHashSet();
        var itemIds = items.Select(item => item.Id).ToHashSet();

        if (document.Id == Guid.Empty) issues.Add("The notebook ID is empty.");
        if (document.PageLayoutVersion > 0 && pages.Count != document.PageCount)
            issues.Add("The page metadata count does not match PageCount.");
        foreach (var duplicate in pages.GroupBy(page => page.Id).Where(group => group.Count() > 1))
            issues.Add($"Duplicate page ID: {duplicate.Key}.");
        foreach (var page in pages)
        {
            double minimumPoints = page.SizeKind == PaperSizeKind.SourcePdf ? 18 : 72;
            double maximumPoints = page.SizeKind == PaperSizeKind.SourcePdf ? 14400 : 2880;
            if (page.Id == Guid.Empty || !Enum.IsDefined(page.SizeKind) || !Enum.IsDefined(page.PaperStyle) ||
                !double.IsFinite(page.WidthPoints) || !double.IsFinite(page.HeightPoints) ||
                page.WidthPoints < minimumPoints || page.WidthPoints > maximumPoints ||
                page.HeightPoints < minimumPoints || page.HeightPoints > maximumPoints ||
                page.HeightPoints / System.Math.Max(page.WidthPoints, 0.001) is < 0.35 or > 3.45)
                issues.Add($"Notebook page {page.Id} has invalid physical metadata.");
            if (page.BackgroundSourcePage is < 1)
                issues.Add($"Notebook page {page.Id} has an invalid PDF source page.");
        }
        foreach (var duplicate in points.GroupBy(point => point.Id).Where(group => group.Count() > 1))
            issues.Add($"Duplicate point ID: {duplicate.Key}.");
        foreach (var duplicate in items.GroupBy(item => item.Id).Where(group => group.Count() > 1))
            issues.Add($"Duplicate geometry ID: {duplicate.Key}.");
        foreach (var duplicate in graphs.GroupBy(graph => graph.Id).Where(group => group.Count() > 1))
            issues.Add($"Duplicate graph ID: {duplicate.Key}.");
        foreach (var duplicate in threeD.GroupBy(value => value.Id).Where(group => group.Count() > 1))
            issues.Add($"Duplicate 3D workspace ID: {duplicate.Key}.");
        foreach (var duplicate in statistics.GroupBy(value => value.Id).Where(group => group.Count() > 1))
            issues.Add($"Duplicate statistics workspace ID: {duplicate.Key}.");
        foreach (var duplicate in cas.GroupBy(value => value.Id).Where(group => group.Count() > 1))
            issues.Add($"Duplicate CAS cell ID: {duplicate.Key}.");
        foreach (var duplicate in texts.GroupBy(value => value.Id).Where(group => group.Count() > 1))
            issues.Add($"Duplicate text widget ID: {duplicate.Key}.");
        foreach (var duplicate in images.GroupBy(value => value.Id).Where(group => group.Count() > 1))
            issues.Add($"Duplicate image widget ID: {duplicate.Key}.");
        foreach (var point in points)
        {
            if (point.Id == Guid.Empty) issues.Add("A point has an empty ID.");
            if (!Enum.IsDefined(point.Kind)) issues.Add($"Point {point.Id} has an unknown kind.");
            if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
                issues.Add($"Point {point.Id} has invalid coordinates.");
            foreach (Guid parent in point.Parents ?? new List<Guid>())
                if (!pointIds.Contains(parent))
                    issues.Add($"Point {point.Id} references missing parent {parent}.");
        }
        foreach (var item in items)
        {
            if (item.Id == Guid.Empty) issues.Add("A geometry object has an empty ID.");
            if (!Enum.IsDefined(item.Kind)) issues.Add($"Geometry {item.Id} has an unknown kind.");
            if (item.OwnerId is Guid ownerId)
            {
                var owner = items.FirstOrDefault(candidate => candidate.Id == ownerId);
                if (owner is null)
                    issues.Add($"Geometry {item.Id} references missing owner {ownerId}.");
                else if (owner.Kind is not (GeometryKind.Polygon or GeometryKind.Triangle))
                    issues.Add($"Geometry {item.Id} has a non-polygon owner {ownerId}.");
            }
            foreach (Guid pointId in item.PointIds ?? new List<Guid>())
                if (!pointIds.Contains(pointId))
                    issues.Add($"Geometry {item.Id} references missing point {pointId}.");
        }
        foreach (var graph in graphs)
        {
            if (graph.Id == Guid.Empty) issues.Add("A graph has an empty ID.");
            if (!double.IsFinite(graph.X) || !double.IsFinite(graph.Y) ||
                !double.IsFinite(graph.Width) || !double.IsFinite(graph.Height) ||
                graph.Width < 160 || graph.Height < 120)
                issues.Add($"Graph {graph.Id} has invalid bounds.");
            if (!double.IsFinite(graph.XMin) || !double.IsFinite(graph.XMax) ||
                !double.IsFinite(graph.YMin) || !double.IsFinite(graph.YMax) ||
                graph.XMin >= graph.XMax || graph.YMin >= graph.YMax)
                issues.Add($"Graph {graph.Id} has an invalid viewport.");
            foreach (var slider in graph.Sliders ?? new List<GraphSlider>())
                if (string.IsNullOrWhiteSpace(slider.Name) || !double.IsFinite(slider.Value) ||
                    !double.IsFinite(slider.Minimum) || !double.IsFinite(slider.Maximum) ||
                    !double.IsFinite(slider.Step) || slider.Minimum >= slider.Maximum || slider.Step <= 0)
                    issues.Add($"Graph {graph.Id} has an invalid slider.");
            var expressions = graph.Expressions ?? new List<GraphExpression>();
            var expressionIds = expressions.Select(value => value.Id).ToHashSet();
            foreach (var expression in expressions)
            {
                if (expression.Id == Guid.Empty || !Enum.IsDefined(expression.TransformKind) ||
                    string.IsNullOrWhiteSpace(expression.Expression) ||
                    !double.IsFinite(expression.HorizontalShift) || !double.IsFinite(expression.VerticalShift) ||
                    !double.IsFinite(expression.HorizontalScale) || !double.IsFinite(expression.VerticalScale) ||
                    expression.HorizontalScale == 0)
                    issues.Add($"Graph {graph.Id} has an invalid expression.");
                if (expression.TransformKind != GraphTransformKind.None &&
                    (expression.SourceExpressionId is not Guid sourceId || !expressionIds.Contains(sourceId)))
                    issues.Add($"Graph expression {expression.Id} references a missing source.");
                if (expression.TransformKind == GraphTransformKind.Composition &&
                    (expression.InnerExpressionId is not Guid innerId || !expressionIds.Contains(innerId)))
                    issues.Add($"Graph expression {expression.Id} references a missing inner function.");
            }
            var transformState = new Dictionary<Guid, byte>();
            bool VisitExpression(Guid id)
            {
                if (transformState.TryGetValue(id, out byte current)) return current == 1;
                transformState[id] = 1;
                var expression = expressions.FirstOrDefault(value => value.Id == id);
                if (expression is not null)
                {
                    if (expression.SourceExpressionId is Guid sourceId && expressionIds.Contains(sourceId) && VisitExpression(sourceId))
                        return true;
                    if (expression.InnerExpressionId is Guid innerId && expressionIds.Contains(innerId) && VisitExpression(innerId))
                        return true;
                }
                transformState[id] = 2;
                return false;
            }
            if (expressionIds.Any(VisitExpression))
                issues.Add($"Graph {graph.Id} has a cyclic function transformation.");
        }
        foreach (var widget in threeD)
        {
            if (widget.Id == Guid.Empty) issues.Add("A 3D workspace has an empty ID.");
            if (!double.IsFinite(widget.X) || !double.IsFinite(widget.Y) || !double.IsFinite(widget.Width) ||
                !double.IsFinite(widget.Height) || widget.Width < 160 || widget.Height < 120)
                issues.Add($"3D workspace {widget.Id} has invalid bounds.");
            if (!double.IsFinite(widget.Yaw) || !double.IsFinite(widget.Pitch) || !double.IsFinite(widget.Zoom) ||
                widget.Zoom <= 0 || !double.IsFinite(widget.PanX) || !double.IsFinite(widget.PanY))
                issues.Add($"3D workspace {widget.Id} has an invalid camera.");
            foreach (var item in widget.Objects ?? new List<ThreeDObject>())
                if (item.Id == Guid.Empty || !Enum.IsDefined(item.Kind) ||
                    new[] { item.X, item.Y, item.Z, item.X2, item.Y2, item.Z2, item.Radius, item.Height }.Any(value => !double.IsFinite(value)))
                    issues.Add($"3D workspace {widget.Id} has an invalid object.");
        }
        foreach (var widget in statistics)
        {
            if (widget.Id == Guid.Empty) issues.Add("A statistics workspace has an empty ID.");
            if (!double.IsFinite(widget.X) || !double.IsFinite(widget.Y) || !double.IsFinite(widget.Width) ||
                !double.IsFinite(widget.Height) || widget.Width < 160 || widget.Height < 120 ||
                !Enum.IsDefined(widget.ChartKind) || !Enum.IsDefined(widget.DataKind) ||
                !Enum.IsDefined(widget.InputMode))
                issues.Add($"Statistics workspace {widget.Id} is invalid.");
            if (widget.Data is null) issues.Add($"Statistics workspace {widget.Id} has null data.");
        }
        foreach (var group in groups)
        {
            foreach (Guid pointId in group.PointIds ?? new List<Guid>())
                if (!pointIds.Contains(pointId)) issues.Add($"Group {group.Id} references missing point {pointId}.");
            foreach (Guid itemId in group.ItemIds ?? new List<Guid>())
                if (!itemIds.Contains(itemId)) issues.Add($"Group {group.Id} references missing geometry {itemId}.");
        }
        foreach (var text in texts)
        {
            if (text.Id == Guid.Empty || !Enum.IsDefined(text.Kind) || string.IsNullOrWhiteSpace(text.Name) ||
                string.IsNullOrWhiteSpace(text.Text) || text.Text.Length > 20_000 ||
                new[] { text.X, text.Y, text.Width, text.Height, text.FontSize, text.Opacity }.Any(value => !double.IsFinite(value)) ||
                text.Width < 40 || text.Height < 28 || text.FontSize < 6 || text.Opacity is < 0 or > 1)
                issues.Add($"Text widget {text.Id} is invalid.");
            if (text.VariationTable is { } variation &&
                (text.Kind != TextWidgetKind.VariationTable || variation.Boundaries is null ||
                 variation.Intervals is null || variation.Boundaries.Count < 2 ||
                 variation.Intervals.Count != variation.Boundaries.Count - 1 ||
                 string.IsNullOrWhiteSpace(variation.FunctionName) ||
                 variation.Intervals.Any(interval => !Enum.IsDefined(interval.Direction))))
                issues.Add($"Variation table {text.Id} is invalid.");
        }
        foreach (var image in images)
            if (image.Id == Guid.Empty || string.IsNullOrWhiteSpace(image.AssetKey) ||
                image.AssetKey.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                new[]
                {
                    image.X, image.Y, image.Width, image.Height, image.Opacity,
                    image.CropLeft, image.CropTop, image.CropRight, image.CropBottom,
                    image.RotationDegrees
                }.Any(value => !double.IsFinite(value)) ||
                image.Width < 20 || image.Height < 20 || image.Opacity is < 0 or > 1 ||
                image.CropLeft is < 0 or >= 1 || image.CropTop is < 0 or >= 1 ||
                image.CropRight is < 0 or >= 1 || image.CropBottom is < 0 or >= 1 ||
                image.CropLeft + image.CropRight >= 0.99 ||
                image.CropTop + image.CropBottom >= 0.99)
                issues.Add($"Image widget {image.Id} is invalid.");

        var state = new Dictionary<Guid, byte>();
        bool Visit(Guid id)
        {
            if (state.TryGetValue(id, out byte current)) return current == 1;
            state[id] = 1;
            var point = points.FirstOrDefault(candidate => candidate.Id == id);
            if (point is not null)
                foreach (Guid parent in point.Parents ?? new List<Guid>())
                    if (pointIds.Contains(parent) && Visit(parent)) return true;
            state[id] = 2;
            return false;
        }
        foreach (Guid id in pointIds)
        {
            if (!Visit(id)) continue;
            issues.Add("The point dependency graph contains a cycle.");
            break;
        }
        try { _ = DependencyGraph.FromDocument(document); }
        catch (InvalidDataException exception) { issues.Add(exception.Message); }
        return issues.Distinct().ToList();
    }

    public static void ValidateOrThrow(NoteDocument document)
    {
        var issues = Validate(document);
        if (issues.Count > 0)
            throw new InvalidDataException("Invalid MathNote geometry: " + string.Join(" ", issues));
    }
}
