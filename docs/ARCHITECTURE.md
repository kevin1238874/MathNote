# MathNote architecture and roadmap

## Architectural principles

- **Offline first:** no backend, no browser/CDN runtime dependency, no login.
- **Windows native MVP:** .NET 10 WPF and native Windows Ink for pressure-sensitive stylus interactions.
- **Modular monolith:** presentation -> application -> domain; infrastructure implements the persistence contract.
- **User-owned notebooks:** `.mathnote` files can be copied/exported/imported independently of the SQLite index.
- **Extension seams:** future constrained geometry adapter and sync transport stay separate from document format.

## Current dependency flow

```text
MathNote.Desktop (WPF UI, note canvas)
  ├── MathNote.Application -> MathNote.Domain
  ├── MathNote.Ink (native Ink ISF)
  ├── MathNote.Math (expression evaluator)
  ├── MathNote.Infrastructure -> Application + Domain (+ SQLite)
  └── MathNote.Pdf (JPEG-in-PDF raster snapshot)
```

## How a note is stored

Each note is a ZIP archive with `manifest.json` containing ID/title/time/geometry/grid state and `ink.isf` containing Microsoft Ink serialized strokes. The SQLite `Notes` table is metadata for fast listing and does not hold pen data. Writes use a temporary file followed by replacement; old packages are retained as bounded backups.

**Security:** function input runs through a dedicated grammar, not a script engine or C# compilation. Imported ZIPs are read by named entries, not extracted to folders, and entry sizes are bounded.

## Development milestones

- **P0 [source implemented]:** desktop shell, local notes, Windows Ink, line/rectangle/ellipse, Cartesian plotting, editable packages, autosave, simple undo/redo, PDF snapshot, packaging scripts.
- **P1:** richer pen presets, infinite/extendable page, shape selection and manipulation, clipboard integration, robust autosave recovery, multiple sheets per document.
- **P2:** interactive geometry objects (points, segments, circles, dependent points, measurements), dedicated `IGeometryEngine`, JSXGraph running from locally bundled assets in WebView2 (no CDN), coordinate mapping to Ink.
- **P3:** LaTeX/math formula objects, PDF background import, export vector content, searchable notebooks and template gallery.
- **P4:** optional online sync and account adapter. Existing local files and core operation must remain usable without internet.

## Why no WebView2 in P0?

The first milestone uses WPF primitives for geometry and a dedicated `MathNote.Math` parser to keep the app fully self-contained at runtime. Introducing JSXGraph later requires vendoring its JS/CSS source into the installation and defining stable geometry/ink coordinate bridging. An online CDN dependency is explicitly not acceptable.

## Windows packaging

`dotnet publish -c Release -r win-x64 --self-contained true` makes a portable **directory** containing MathNote.exe and dependencies. Inno Setup wraps that complete directory into an installer. It is not necessary to pay for hosting or rent a server for this application.
