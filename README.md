# MathNote

**Windows-first, offline mathematical notebook** combining pen/stylus handwriting with lines, shapes and real function plotting. Inspired by digital ink note apps and dynamic-math workspaces.

> **Status:** v0.1 MVP source. The Windows build workflow is responsible for validating compilation and producing a portable build. Advanced GeoGebra-style geometry constraints and JSXGraph/WebView2 integration are roadmap items, not implemented features.

## Features implemented in source

- Native **WPF InkCanvas**: write with mouse/pen, highlighter, point eraser, select existing ink.
- Draw a line, rectangle or ellipse using click-and-drag.
- Plot real functions in a Cartesian coordinate system using the safe built-in expression parser. Examples: `sin(x)`, `x^2-3*x`, `sqrt(abs(x))`, `log(x)`.
- Toggle grid, undo/redo canvas edits, zoom with buttons or **Ctrl + mouse wheel**.
- Create, rename, select and delete local notes; automatic saves every 20 seconds after changes.
- Import/export an **editable `.mathnote`** package; export a **single-page A4 landscape PDF**.
- Local **SQLite** note index and up to three automatic per-note backup copies. No accounts, network service or hosting required.

## Run on Windows

Requirements for development: **Windows 10/11**, **.NET 10 SDK**, optionally Visual Studio 2022+ with .NET desktop development workload.

```powershell
git clone https://github.com/kevin1238874/MathNote.git
cd MathNote
dotnet restore MathNote.slnx
dotnet run --project src/MathNote.Desktop/MathNote.Desktop.csproj
```

Test expression parser:

```powershell
dotnet run --project tests/MathNote.SmokeTests
```

## Publish a Windows application

```powershell
.\scripts\publish.ps1
```

This publishes a **self-contained** `artifacts/publish/MathNote.exe` plus supporting local DLL/native dependency files. **Keep the whole published folder**, not just the EXE. To build a normal Windows `MathNote_Setup_0.1.0.exe` installer, install Inno Setup 6 and run:

```powershell
.\scripts\publish.ps1 -Installer
```

The GitHub **Windows build** action also produces an artifact named `MathNote-win-x64` containing a ZIP of the portable app if compilation succeeds.

## Offline data

- Data root: `%LOCALAPPDATA%\MathNote\`
- Note content: `Notes\<note-id>.mathnote`
- SQLite metadata index: `notes.db`
- Last 3 backups per note: `Backups\`
- `.mathnote` files are ZIP archives containing `manifest.json` and `ink.isf` (Windows Ink).

You can back up exported `.mathnote` files yourself. Deleting a note removes its local backups; export a copy first if needed.

## Project layout

| Project | Responsibility |
|---|---|
| `MathNote.Domain` | Note + geometry models |
| `MathNote.Application` | Note repository contract and application service |
| `MathNote.Ink` | Windows Ink serialization/deserialization |
| `MathNote.Math` | Offline safe mathematical expression interpreter |
| `MathNote.Infrastructure` | SQLite index, on-disk package files, backups |
| `MathNote.Pdf` | PDF export from rendered bitmap |
| `MathNote.Desktop` | WPF presentation and pen interactions |

See [ARCHITECTURE.md](docs/ARCHITECTURE.md) for design decisions and roadmap.

## Current limitations

- Fixed 1600 × 1000 note canvas (scrollable); not yet infinite canvas or multi-page.
- Undo/redo covers strokes and geometry, not title changes. Ink selection gestures are provided by WPF.
- Graphs display sampled real-valued y=f(x), not an interactive constrained GeoGebra construction engine.
- PDF export rasterizes the full canvas to one landscape A4 page; it is not vector PDF.
- Windows only; no Android/iPad client or online sync yet.
- No WebView2/JSXGraph bundle in v0.1; that will be introduced as an optional geometry adapter in later iterations.
- Build verification is through the Windows CI workflow, not a local Windows UI run.

## Keyboard shortcuts

`Ctrl+S` save, `Ctrl+Z` undo, `Ctrl+Y` redo, `Ctrl + wheel` zoom.

## License

Private project — no license granted for redistribution without repository owner permission.
