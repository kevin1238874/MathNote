namespace MathNote.Domain;

/// <summary>
/// Immutable deep copy of the editable notebook model. The desktop history combines this
/// UI-independent state with ink bytes, allowing geometry operations to be restored exactly.
/// </summary>
public sealed record GeometryDocumentState(
    string Title,
    int LayoutVersion,
    int PageCount,
    int PaperStyleVersion,
    PaperStyle PaperStyle,
    bool ShowGrid,
    int PageLayoutVersion,
    IReadOnlyList<NotebookPage> Pages,
    IReadOnlyList<GeometryPoint> Points,
    IReadOnlyList<GeometryItem> Geometry,
    IReadOnlyList<GraphWidget> Graphs,
    IReadOnlyList<ThreeDWidget> ThreeDWorkspaces,
    IReadOnlyList<StatisticsWidget> StatisticsWorkspaces,
    IReadOnlyList<CasCell> CasCells,
    IReadOnlyList<GeometryGroup> Groups,
    IReadOnlyList<TextWidget> TextWidgets,
    IReadOnlyList<ImageWidget> ImageWidgets)
{
    public static GeometryDocumentState Capture(NoteDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new GeometryDocumentState(
            document.Title,
            document.LayoutVersion,
            document.PageCount,
            document.PaperStyleVersion,
            document.PaperStyle,
            document.ShowGrid,
            document.PageLayoutVersion,
            (document.Pages ?? new List<NotebookPage>()).Select(page => page.Copy()).ToList(),
            document.Points.Select(point => point.Copy()).ToList(),
            document.Geometry.Select(item => item.Copy()).ToList(),
            (document.Graphs ?? new List<GraphWidget>()).Select(graph => graph.Copy()).ToList(),
            (document.ThreeDWorkspaces ?? new List<ThreeDWidget>()).Select(value => value.Copy()).ToList(),
            (document.StatisticsWorkspaces ?? new List<StatisticsWidget>()).Select(value => value.Copy()).ToList(),
            (document.CasCells ?? new List<CasCell>()).Select(value => value.Copy()).ToList(),
            (document.Groups ?? new List<GeometryGroup>()).Select(group => group.Copy()).ToList(),
            (document.TextWidgets ?? new List<TextWidget>()).Select(value => value.Copy()).ToList(),
            (document.ImageWidgets ?? new List<ImageWidget>()).Select(value => value.Copy()).ToList());
    }

    public void Restore(NoteDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        document.Title = Title;
        document.LayoutVersion = LayoutVersion;
        document.PageCount = PageCount;
        document.PaperStyleVersion = PaperStyleVersion;
        document.PaperStyle = PaperStyle;
        document.ShowGrid = ShowGrid;
        document.PageLayoutVersion = PageLayoutVersion;
        document.Pages = Pages.Select(page => page.Copy()).ToList();
        document.Points = Points.Select(point => point.Copy()).ToList();
        document.Geometry = Geometry.Select(item => item.Copy()).ToList();
        document.Graphs = Graphs.Select(graph => graph.Copy()).ToList();
        document.ThreeDWorkspaces = ThreeDWorkspaces.Select(value => value.Copy()).ToList();
        document.StatisticsWorkspaces = StatisticsWorkspaces.Select(value => value.Copy()).ToList();
        document.CasCells = CasCells.Select(value => value.Copy()).ToList();
        document.Groups = Groups.Select(group => group.Copy()).ToList();
        document.TextWidgets = TextWidgets.Select(value => value.Copy()).ToList();
        document.ImageWidgets = ImageWidgets.Select(value => value.Copy()).ToList();
    }
}
