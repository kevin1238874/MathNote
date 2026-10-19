# MathNote

Implementation status and phase gates are tracked in
[`docs/IMPLEMENTATION_ROADMAP.md`](docs/IMPLEMENTATION_ROADMAP.md).

A **Windows-first, offline, continuous math notebook**. Open the app directly into ruled paper, write with a mouse/pen, scroll down to create the next page, or construct named, connected geometry on the paper.

## v0.5 features

### Paper notebook (Scrble-like workflow)
- Starts directly on **page 1** of the most recent notebook, or creates a notebook on first launch.
- White A4-proportioned paper on a soft gray workspace, one continuous vertical scroll.
- Scroll near the bottom of the current last page to append a new blank page automatically.
- Supports up to **500 pages per notebook**, with Phase 8 viewport virtualization for long notes.
- Ink pen, highlighter, whole-stroke ink eraser and ink selection. Undo/redo, zoom.
- Modern resizable Windows shell with minimize, maximize/restore, close and guarded autosave.
- `Ctrl+S` or autosave every 20 seconds after changes.
- Editable `.mathnote` import/export, **real multi-page A4 PDF** export.
- Existing v0.1 notebooks are converted to the new first-page coordinate space on first open.

### Constructed geometry (native offline WPF)
Tools follow GeoGebra's toolbar order. Clicking a group selects its first tool; hovering opens the complete group and choosing an alternative updates the group icon:
- **Point / point on object / attach-detach:** create free points or points constrained to a line or circle.
- **Segment / fixed-length segment / polyline / vector:** construct reusable linked line objects.
- **Line / Ray:** click two points. A line extends in both directions across the current page; a ray starts at the first point and follows the direction of the second.
- **Intersect / Parallel / Perpendicular:** create dynamic points and lines that recompute from their source objects.
- **Polygon:** click any number of vertices, then click the first point again to close one selectable polygon object. A triangle is simply a three-vertex polygon.
- **Circle:** create one from a center and boundary point, a numeric radius, three non-collinear
  points, or use the compass to copy a live radius from a segment/circle/two points.
- **Regular polygon / arcs / sectors / angles / ellipse:** dynamic constructions backed by shared points.
- **Measurements:** linked length, perimeter, area and slope labels.
- **Transform:** reflection in a line creates a dynamic reflected point or figure.
- **Center / midpoint:** click two points or a segment for a midpoint, a polygon for its centroid, or a circle to select its center.
- **Intersection:** click close to a crossing for automatic source detection, or select two supported objects. Line-line, line-circle and circle-circle points stay dynamically attached to their parents.
- **Move figures:** drag any free vertex to update connected geometry. Ctrl/Shift-click selects
  multiple objects, or drag on empty paper to select everything inside a rectangle.
- **Dynamic transformations:** reflect in a line or point, rotate around a point, translate by a
  vector, or dilate from a centre while retaining source dependencies.
  multiple points or figures; dragging one selected member moves the group rigidly. Hover shows
  a hand cursor, empty-paper click clears selection, and right-click opens group-aware actions.
- **Delete figure:** click a shape or point to remove it. Alternatively select with **Move figures** and press **Delete**. Deleting a point removes linked shapes and dependent points. It does *not* erase handwriting.
- **Esc** cancels an unfinished construction or clears selection.

**Important:** MathNote uses its own native offline geometry and graph engines; it does not copy
GeoGebra code or branding. Degenerate constructions are rejected without corrupting the notebook.

### Embedded graph workspaces
- Insert a graph directly on any notebook page, then move or resize it like a note object.
- Double-click a graph to edit several expressions in its algebra panel. Supported forms include
  `y=f(x)`, `x=g(y)`, implicit equations, basic inequalities, points, parametric and polar curves.
- Parameter names create live sliders automatically. Each expression has its own colour and
  visibility state.
- Toggle axes/grid, pan and zoom inside the graph, set a numeric range, reset/fit the viewport,
  and export the selected graph as PNG.
- Analyse roots, extrema and intersections, or add numerical derivative and integral overlays.
- Graph content, viewport, sliders and analysis objects participate in save/load and undo/redo.
- Advanced analysis includes selectable-function roots, extrema, pairwise intersections,
  derivative, definite integral, inflection points, vertical asymptotes and CSV value tables.
- Graphs export as either PNG or resolution-independent SVG. Current notebook pages can also
  be exported as PNG.

### Math Lab (Phase 4)

- **CAS:** offline exact arithmetic, simplify/expand/factor, equation and system solving,
  symbolic differentiation/integration, substitution, numerical evaluation, matrices and
  vectors. Results keep plain text and LaTeX forms in a persisted, undoable history.
- **3D:** independent notebook cards for points, lines, planes, vectors, spheres, boxes,
  cylinders, cones, `z=f(x,y)` surfaces, parametric curves and parametric surfaces. Drag to
  orbit, Shift-drag to pan, use the wheel to
  zoom, resize/move cards, calculate supported intersections/distances and export PNG.
- **Statistics:** editable data with preview table, descriptive statistics, histograms, box
  plots, scatter plots with linear regression, and Normal/Binomial distribution views.
- CAS, 3D and statistics data are stored in `.mathnote`, participate in undo/redo and move with
  their physical notebook page.

### Notebook authoring (Phase 5)

- Insert editable text boxes and embedded images directly on a page; select, move, resize, lock,
  duplicate or delete them like other notebook objects.
- Image bytes travel inside the `.mathnote` file, so imported notes do not depend on files left
  behind on the original computer.
- Use the sidebar page navigator, duplicate a complete page, and switch quickly between fit-page,
  fit-width and manual zoom.
- Text, images, page operations and embedded assets participate in undo/redo and autosave.
- Export all PDF pages or enter a selection such as `1,3-5`; paste clipboard text/images with
  `Ctrl+V`, and remove selected objects with either Delete or Backspace.

### Ink and PDF annotation (Phase 6)

- Create a notebook directly from all or selected PDF pages, using the PDF filename as the note
  title and starting on the first PDF page without inserting an empty sheet.
- Import all or selected pages from a PDF as protected notebook backgrounds. Source page order,
  portrait/landscape proportions and physical PDF dimensions are retained inside `.mathnote`;
  reopening does not require the original PDF.
- Annotate imported pages with pen, highlighter, text, images, LaTeX equations and geometry, then
  export mixed A4/A5/custom/PDF-sized pages back to a correctly sized multi-page PDF.
- Use separate whole-stroke and region erasers. Ink selection supports proportional corner resize,
  one-axis side resize, rotation, recolouring, highlight removal, Delete/Backspace and actions over
  strokes belonging to different pages.
- Convert confidently recognized pen selections into editable line segments, circles, triangles or
  rectangles only after confirmation; Undo restores the original ink.
- Insert an equation with live LaTeX validation/preview, templates, colour and display-size controls.
  Equation boxes remain movable, resizable, lockable, selectable and editable after reopening.
- Configure the current page, following pages or the whole notebook as A4, A5 or an exact custom
  portrait/landscape size. Existing content scales down proportionally if a shorter page would clip it.

## Run from source on Windows

Requirements: Windows 10/11, .NET 10 SDK. For Visual Studio, install the .NET Desktop Development workload.

```powershell
git clone https://github.com/kevin1238874/MathNote.git
cd MathNote
dotnet restore MathNote.slnx
dotnet run --project src/MathNote.Desktop/MathNote.Desktop.csproj
```

The **Windows build** workflow checks release compilation and tests, then uploads both
**MathNote-win-x64** (portable ZIP) and **MathNote-Setup** (Windows installer). Extract the complete
portable ZIP before running `MathNote.exe`; it is self-contained and does not require the .NET SDK.
Pushing a semantic-version tag such as `v0.8.0` also creates a GitHub Release and attaches both downloads automatically.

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
| `MathNote.Ink` | Windows Ink ISF serialization and opt-in shape recognition |
| `MathNote.Math` | Safe real function expression evaluator |
| `MathNote.Infrastructure` | Local SQLite, ZIP packages and backups |
| `MathNote.Pdf` | Native offline PDF import and mixed-size paginated PDF export |
| `MathNote.Desktop` | WPF notebook and dynamic figure interactions |

Read [Notebook interaction guide](docs/NOTEBOOK_V2.md), [core architecture](docs/ARCHITECTURE.md),
[Phase 9+ implementation blueprint](docs/ARCHITECTURE_PHASE_9_PLUS.md), and
[Phase 8 validation](docs/PHASE_8_VALIDATION.md) / [Phase 9 validation](docs/PHASE_9_VALIDATION.md).

## Known limitations

- The drawing system uses one continuous global ink coordinate space; stable page IDs are embedded
  into new strokes, while page reordering still refuses genuinely boundary-crossing objects.
- This is a focused native notebook mathematics engine, not a full GeoGebra clone. The 3D
  renderer is intentionally wireframe and currently supports line-plane intersection and
  point-plane distance rather than a general solid modeller.
- There is no online sync.
- Windows CI verifies builds and smoke tests, but automated GUI/stylus integration testing remains to be added.
