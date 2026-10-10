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

`NoteDocument` owns `pageCount`, paper style, a list of named `GeometryPoint` entities and a list of `GeometryItem` entities. Each figure may reference multiple shared points via `PointIds`. **Move a vertex** -> all dependent figures use its new position at render time. Midpoints, polygon centroids and circumcenters store `Parents`, not disconnected visual copies, so they recompute after their parents move. Legacy independent coordinate shapes stay compatible.

A graph remains a first-class, independent `GeometryItem` for file compatibility. Its authoring, rendering and interaction are temporarily disabled in the current notebook UI.

The `.mathnote` ZIP contains `manifest.json` and `ink.isf`. `manifest.json` stores all physical pages' metadata and mathematical objects; `ink.isf` contains stroke coordinates across the same scrollable global space.

## Future geometry engine direction

Separate construction rules, dependency evaluation and cycle detection into a testable `MathNote.Geometry` module. Extend it with segments, lines, rays, circumcircles, intersections, perpendicular/parallel relationships, measurements, transformation matrices and an algebra inspector.

An optional future **bundled offline JSXGraph** adapter could provide more complete interaction, but must not require CDN assets or a hosted site. Data ownership remains in the document domain layer.

## Existing limitations

- Page width is fixed; zoom is a view transform, not page reflow.
- Object hit testing for geometry is implemented manually; stylus GUI behavior requires a Windows pen test.
- Graph authoring is currently paused; preserved graph items can be restored in a later UI iteration.
- UI automation tests and large file robustness need additional work.
