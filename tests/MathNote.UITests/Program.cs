using System.Diagnostics;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;

string? appPath = args.FirstOrDefault() ?? Environment.GetEnvironmentVariable("MATHNOTE_UI_TEST_APP");
if (string.IsNullOrWhiteSpace(appPath) || !File.Exists(appPath))
{
    Console.WriteLine("UI tests skipped: pass the published MathNote.exe path as the first argument.");
    return;
}

string dataDirectory = Path.Combine(Path.GetTempPath(), $"MathNote-UI-{Guid.NewGuid():N}");
Directory.CreateDirectory(dataDirectory);
Application? application = null;
try
{
    var startInfo = new ProcessStartInfo(Path.GetFullPath(appPath))
    {
        UseShellExecute = false,
        WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(appPath))!
    };
    startInfo.Environment["MATHNOTE_DATA_DIR"] = dataDirectory;
    startInfo.Environment["MATHNOTE_UI_TEST"] = "1";
    application = Application.Launch(startInfo);
    using var automation = new UIA3Automation();
    Window main = application.GetMainWindow(automation, TimeSpan.FromSeconds(20)) ??
        throw new Exception("MathNote did not expose its main window within 20 seconds.");

    void Require(string automationId, ControlType? controlType = null)
    {
        AutomationElement? element = main.FindFirstDescendant(query =>
            controlType is null
                ? query.ByAutomationId(automationId)
                : query.ByAutomationId(automationId).And(query.ByControlType(controlType.Value)));
        if (element is null) throw new Exception($"Required UI element '{automationId}' was not found.");
    }

    static void WaitUntil(Func<bool> predicate, string failure, int milliseconds = 5000)
    {
        var timeout = Stopwatch.StartNew();
        while (timeout.ElapsedMilliseconds < milliseconds)
        {
            if (predicate()) return;
            Thread.Sleep(75);
        }
        throw new Exception(failure);
    }

    Require("NotebookBoard");
    Require("PageList");
    Require("MoveToolButton", ControlType.Button);
    Require("SaveNotebookButton", ControlType.Button);
    Require("NotebookTitleBox", ControlType.Edit);
    Require("SettingsButton", ControlType.Button);
    Require("SidebarToggleButton", ControlType.Button);
    Require("PenToolButton", ControlType.Button);
    Require("InkSelectToolButton", ControlType.Button);
    Require("ToolbarWorkspaceButton", ControlType.Button);
    Require("UndoButton", ControlType.Button);
    Require("RedoButton", ControlType.Button);
    Require("ObjectList");
    Require("EditorStatusText", ControlType.Text);

    void SelectWorkspace(string menuName, string expectedAutomationId)
    {
        AutomationElement? workspaceButton = null;
        WaitUntil(() =>
        {
            workspaceButton = main.FindFirstDescendant(query =>
                query.ByAutomationId("ToolbarWorkspaceButton"));
            return workspaceButton is not null && workspaceButton.IsEnabled;
        }, "The toolbar workspace menu was not available after layout changed.");
        workspaceButton!.AsButton().Invoke();
        AutomationElement? menuItem = null;
        WaitUntil(() =>
        {
            menuItem = automation.GetDesktop().FindFirstDescendant(query =>
                query.ByName(menuName).And(query.ByControlType(ControlType.MenuItem)));
            return menuItem is not null;
        }, $"The '{menuName}' workspace choice did not open.");
        menuItem!.AsMenuItem().Invoke();
        WaitUntil(() => main.FindFirstDescendant(query =>
                query.ByAutomationId(expectedAutomationId)) is not null,
            $"The '{menuName}' workspace did not expose '{expectedAutomationId}'.");
    }

    SelectWorkspace("Geometry tools", "PointToolGroupButton");
    SelectWorkspace("Function tools", "GraphToolGroupButton");
    SelectWorkspace("Note tools", "PenToolButton");

    bool StatusContains(string expected, bool prefix = false)
    {
        string value = main.FindFirstDescendant(query =>
            query.ByAutomationId("EditorStatusText"))?.Name ?? string.Empty;
        return prefix
            ? value.StartsWith(expected, StringComparison.Ordinal)
            : value.Contains(expected, StringComparison.Ordinal);
    }
    WaitUntil(() =>
    {
        AutomationElement? pageListElement = main.FindFirstDescendant(query =>
            query.ByAutomationId("PageList"));
        return pageListElement?.AsListBox().Items is { Length: > 0 };
    },
        "The initial notebook page did not finish loading.", milliseconds: 15000);
    main.FindFirstDescendant(query => query.ByAutomationId("PenToolButton"))!.AsButton().Invoke();
    WaitUntil(() => StatusContains("Pen:", prefix: true),
        "The pen command did not become active through UI Automation.");
    main.FindFirstDescendant(query => query.ByAutomationId("InkSelectToolButton"))!.AsButton().Invoke();
    WaitUntil(() => StatusContains("InkSelect"),
        "The ink-selection command did not become active through UI Automation.");
    main.FindFirstDescendant(query => query.ByAutomationId("UndoButton"))!.AsButton().Invoke();
    main.FindFirstDescendant(query => query.ByAutomationId("RedoButton"))!.AsButton().Invoke();

    Button sidebarToggle = main.FindFirstDescendant(query =>
        query.ByAutomationId("SidebarToggleButton"))!.AsButton();
    AutomationElement? pageList = main.FindFirstDescendant(query =>
        query.ByAutomationId("PageList"));
    if (pageList is null || pageList.IsOffscreen)
    {
        sidebarToggle.Invoke();
        WaitUntil(() =>
        {
            AutomationElement? visiblePageList = main.FindFirstDescendant(query =>
                query.ByAutomationId("PageList"));
            return visiblePageList is not null && !visiblePageList.IsOffscreen &&
                   visiblePageList.BoundingRectangle.Width > 1;
        },
            "The notebook sidebar did not open through its accessible command.");
    }

    TextBox title = main.FindFirstDescendant(query =>
        query.ByAutomationId("NotebookTitleBox"))!.AsTextBox();
    title.Text = $"UI automation {DateTimeOffset.UtcNow:HHmmss}";
    WaitUntil(() => StatusContains("Changes pending"),
        "Editing the notebook title did not mark the document as changed.");
    main.FindFirstDescendant(query => query.ByAutomationId("SaveNotebookButton"))!.AsButton().Invoke();
    WaitUntil(() => StatusContains("Saved locally"),
        "The notebook did not report a successful save through the real UI command.");

    Button settings = main.FindFirstDescendant(query => query.ByAutomationId("SettingsButton"))!.AsButton();
    settings.Invoke();
    Window? settingsWindow = null;
    for (int attempt = 0; attempt < 50 && settingsWindow is null; attempt++)
    {
        settingsWindow = main.ModalWindows
            .Concat(application.GetAllTopLevelWindows(automation))
            .FirstOrDefault(window => window.AutomationId == "SettingsWindow" ||
                                      window.Title == "MathNote settings");
        if (settingsWindow is null) Thread.Sleep(100);
    }
    if (settingsWindow is null)
        throw new Exception("Settings did not open through its accessible command.");
    if (settingsWindow.FindFirstDescendant(query => query.ByName("Save settings")) is null)
        throw new Exception("Settings actions are not available to UI Automation.");
    Button updateButton = settingsWindow.FindFirstDescendant(query =>
        query.ByAutomationId("CheckForUpdatesButton"))?.AsButton() ??
        throw new Exception("The secure update entry point is not available to UI Automation.");
    updateButton.Invoke();
    Window? updateWindow = null;
    for (int attempt = 0; attempt < 50 && updateWindow is null; attempt++)
    {
        updateWindow = settingsWindow.ModalWindows
            .Concat(application.GetAllTopLevelWindows(automation))
            .FirstOrDefault(window => window.AutomationId == "UpdateWindow" ||
                                      window.Title == "MathNote updates");
        if (updateWindow is null) Thread.Sleep(100);
    }
    if (updateWindow is null)
        throw new Exception("The update status window did not open.");
    updateWindow.Close();
    settingsWindow.Close();

    main.Close();
    Console.WriteLine("MathNote UI automation smoke tests passed.");
}
finally
{
    if (application is not null)
    {
        try
        {
            if (!application.HasExited) application.Kill();
            application.Dispose();
        }
        catch (InvalidOperationException) { }
    }
    try { if (Directory.Exists(dataDirectory)) Directory.Delete(dataDirectory, recursive: true); }
    catch (IOException) { }
}
