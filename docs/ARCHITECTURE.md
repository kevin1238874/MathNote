# MathNote architecture

MathNote is a local-first **modular .NET 10 desktop application**. It runs on Windows with WPF and Windows Ink. No service, sync, web host or CDN is required.

```text
MathNote.Desktop (WPF, continuous paper + geometry event handlers)
   ├─ MathNote.Application ─> MathNote.Domain (page and geometry model)
   ├─ MathNote.Ink (Windows native ink serialization)
   ├─ MathNote.Math (safe expression parsing)
   ├─ MathNote.Infrastructure ─> SQLite + package ZIP
   └─ MathNote.Pdf (multiple A4 pages, embedded raster images)
```

## Document model

`NoteDocument` owns stable per-page metadata, paper style, a list of named `GeometryPoint` entities and a list of `GeometryItem` entities. Each page records physical dimensions and may reference a protected embedded PDF-page background. Each figure may reference multiple shared points via `PointIds`. **Move a vertex** -> all dependent figures use its new position at render time. Midpoints, polygon centroids and circumcenters store `Parents`, not disconnected visual copies, so they recompute after their parents move. Legacy independent coordinate shapes stay compatible.

A graph remains a first-class, independent `GeometryItem` for file compatibility. Its authoring, rendering and interaction are temporarily disabled in the current notebook UI.

The `.mathnote` ZIP contains `manifest.json`, `ink.isf` and optional embedded assets. `manifest.json` stores all physical pages' metadata and mathematical objects; `ink.isf` contains stroke coordinates across the same scrollable global space. PDF pages are rendered offline through `Windows.Data.Pdf`, stored as bounded PNG assets and composited below editable annotations. LaTeX source is persisted as an equation widget and rendered by WPF-Math.

## Future geometry engine direction

Separate construction rules, dependency evaluation and cycle detection into a testable `MathNote.Geometry` module. Extend it with segments, lines, rays, circumcircles, intersections, perpendicular/parallel relationships, measurements, transformation matrices and an algebra inspector.

An optional future **bundled offline JSXGraph** adapter could provide more complete interaction, but must not require CDN assets or a hosted site. Data ownership remains in the document domain layer.

## Existing limitations

- Page width is fixed; zoom is a view transform, not page reflow.
- Object hit testing for geometry is implemented manually; stylus GUI behavior requires a Windows pen test.
- Graphs are first-class `GraphWidget` objects. Expression parsing and numerical analysis live in
  `MathNote.Math`; graph interaction/rendering lives in `GraphInteraction.cs`; graph data persists
  with the notebook and participates in snapshot undo.
- UI automation tests and large file robustness need additional work.

## Phase 4 math workspaces

Graphs, 3D views and statistics charts are first-class workspace models positioned in the same
continuous notebook coordinate system as ink and geometry. CAS history is document-level. The
WPF renderers and pointer workflows live in `GraphInteraction.cs` and
`AdvancedWorkspaceInteraction.cs`; the persisted model never stores WPF or third-party AST types.

Deterministic engines remain UI-independent:

- `GraphComputationService`: sampling, roots, pairwise intersections, extrema, derivatives,
  integrals, inflections, asymptotes and value tables;
- `StatisticsService`: parsing, descriptive statistics, histograms, linear regression and
  Normal/Binomial distributions;
- `ThreeDMath`: vector operations, projection, line-plane intersection and point-plane distance;
- `CasService`: a narrow AngouriMath facade returning plain text and LaTeX strings.

Compiled graph expressions are held in a bounded process cache. All Phase 4 collections are
deep-copied by document snapshots, translated by page operations, validated before persistence
and normalized when older files omit newly introduced fields.
