# MathNote

A **Windows-first, offline, continuous math notebook**. Open the app directly into a sheet of paper, write with a mouse/pen, and scroll down to create the next page. Insert editable graph cards or construct named, connected geometry on the paper.

## v0.2 features

### Paper notebook (Scrble-like workflow)
- Starts directly on **page 1** of the most recent notebook, or creates a notebook on first launch.
- White A4-proportioned paper on a soft gray workspace, one continuous vertical scroll.
- Scroll near the bottom of the current last page to append a new blank page automatically.
- Supports up to **80 pages per notebook** (initial implementation).
- Ink pen, highlighter, ink eraser and ink selection. Undo/redo, zoom.
- `Ctrl+S` or autosave every 20 seconds after changes.
- Editable `.mathnote` import/export, **real multi-page A4 PDF** export.
- Existing v0.1 notebooks are converted to the new first-page coordinate space on first open.

### Constructed geometry (native offline WPF)
Select tools from the toolbar:
- **Point:** click the page to create A, B, C, ... automatically. In **Move figures**, click a point, enter a new name in the *Point name* box and press **Rename**.
- **Segment:** click two points (or blank spots to create them).
- **Triangle:** click three points; triangle edges share their named vertices.
- **Circle:** click its center point, then a point on its circumference.
- **Midpoint:** click any two different points; the generated midpoint depends on its parents.
- **Move figures:** drag any free vertex to update all connected segments, triangles, circles and midpoints automatically. Drag inside a function card to reposition it. Click a figure to select it.
- **Delete figure:** click the shape/point/card to remove it. Alternatively select with **Move figures** and press **Delete**. Deleting a point removes linked shapes and dependent points. It does *not* erase handwriting.
- **Esc** cancels an unfinished construction or clears selection.

**Important:** This is a working subset of a dynamic geometry system, **not the complete GeoGebra toolset**. Intersections, perpendicular/parallel constraints, dynamic measurements, rotations, algebra view and advanced constructions are not implemented yet.

### Function graph cards
- Type `sin(x)`, `x^2-3*x`, `sqrt(abs(x))` or `log(x)` in the `Graph y =` input.
- Click **+ Insert graph**. The result is a standalone **graph card embedded in the paper**, rather than an axis system covering the notebook.
- Select **Move figures** and drag the graph card.
- To change a card's function: click the card in **Move figures**, edit `Graph y =` and click **Edit selected graph**.
- To remove it: choose **Delete figure** and click the card, or select it and press **Delete**.

## Run from source on Windows

Requirements: Windows 10/11, .NET 10 SDK. For Visual Studio, install the .NET Desktop Development workload.

```powershell
git clone https://github.com/kevin1238874/MathNote.git
cd MathNote
dotnet restore MathNote.slnx
dotnet run --project src/MathNote.Desktop/MathNote.Desktop.csproj
```

The **Windows build** workflow checks release compilation and tests, and uploads an artifact named **MathNote-win-x64**. On the GitHub Actions run page, download that ZIP, extract **all** files, then run `MathNote.exe`. This self-contained portable version does not require the .NET SDK or hosting.

For local packaging:

```powershell
.\scripts\publish.ps1
```

Output: `artifacts/publish/MathNote.exe` and its supporting dependency files (keep the full folder). Install Inno Setup 6, then run `.\scripts\publish.ps1 -Installer` to produce a Windows setup installer.

## Data privacy and backups

Everything is offline, stored under `%LOCALAPPDATA%\MathNote\`:
- `notes.db` — SQLite metadata and notebook list
- `Notes\<id>.mathnote` — compressed notebook file with ink and geometry JSON
- `Backups\` — last three backups per notebook

There is no backend, account or CDN. Export a `.mathnote` file to back up or move your notebook to another PC. Deleting a notebook also deletes its local backups.

## Project layout

| Module | Responsibility |
|---|---|
| `MathNote.Domain` | Notebook pages, named points, dynamic figure models |
| `MathNote.Application` | Note repository contract and note lifecycle |
| `MathNote.Ink` | Windows Ink ISF serialization |
| `MathNote.Math` | Safe real function expression evaluator |
| `MathNote.Infrastructure` | Local SQLite, ZIP packages and backups |
| `MathNote.Pdf` | Paginated standalone PDF writer |
| `MathNote.Desktop` | WPF notebook, dynamic figure interactions and graph cards |

Read [Notebook interaction guide](docs/NOTEBOOK_V2.md) and [architecture](docs/ARCHITECTURE.md).

## Known limitations

- The drawing system is a continuous global ink coordinate space with fixed A4-like page separators. It does not yet support moving pages or reflowing ink.
- The point/figure interaction engine is the first native implementation and is not a full clone of GeoGebra.
- Undo/redo covers strokes and geometry, not title edits. No online sync.
- Graph cards use fixed chart dimensions; plotting currently supports explicit real functions `y=f(x)`.
- Windows CI verifies builds and smoke tests, but automated GUI/stylus integration testing remains to be added.
