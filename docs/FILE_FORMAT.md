# MathNote .mathnote file format (layout v2)

A notebook is a ZIP file with:

```text
notebook.mathnote
  ├── manifest.json
  └── ink.isf
```

`ink.isf` is the native Windows Ink binary stream in continuous page-spanning coordinates. All physical notebook pages use the same coordinate system.

Example `manifest.json`:

```json
{
  "id": "0a0cc7ea-d12f-4693-9dbb-8b985d1a4fc1",
  "title": "Geometry",
  "createdUtc": "2026-10-11T00:00:00+00:00",
  "updatedUtc": "2026-10-11T00:00:00+00:00",
  "layoutVersion": 2,
  "paperStyleVersion": 2,
  "paperStyle": 1,
  "pageCount": 3,
  "showGrid": false,
  "points": [
    { "id": "a5f36c0d-6a0d-47aa-8e39-7f06860108de", "label": "A", "kind": 0,
      "x": 220, "y": 180, "parents": [] }
  ],
  "geometry": [
    { "id": "857ed730-4633-4cb0-aa93-a15e8f3093cc", "kind": 3,
      "x1": 170, "y1": 300, "x2": 520, "y2": 350,
      "pointIds": [], "expression": "x^2", "color": "#2563EB",
      "thickness": 2.5 }
  ]
}
```

Geometry kind IDs remain append-only for compatibility: 0 segment, 1 rectangle, 2 ellipse, 3 preserved function card, 4 legacy triangle, 5 circle, 6 line, 7 ray, 8 polygon, 9 polyline, 10 vector, 11 semicircle, 12 circular arc, 13 circular sector, 14 angle and 15 measurement. Point kinds are also append-only and cover free points, centres/midpoints, line-line/line-circle/circle-circle intersections, line constraints, points on objects, regular-polygon vertices, fixed offsets, reflected points and copied-distance compass helpers. Geometry shapes refer to stable IDs in `pointIds`; dependent point sources are stored in `parents`, with numeric constraint values in `parameter1`/`parameter2`. Points and geometry persist visibility and lock state alongside color, opacity, size/thickness and `showLabel`.

Legacy documents without `layoutVersion` are converted once from the old 1600×1000 canvas when first opened. Exported current documents include `layoutVersion=2`.

Documents with `paperStyleVersion` below 2 are migrated once to the ruled-paper default. Version 2 stores `paperStyle`: 0 plain, 1 ruled or 2 square grid.

## Phase 4 collections

The manifest remains backward compatible and now optionally contains:

- `graphs`: embedded 2D graph cards, expression/slider lists, viewport and persisted analysis;
- `threeDWorkspaces`: card bounds, camera (`yaw`, `pitch`, `zoom`, `panX`, `panY`) and a list of
  primitive/surface objects;
- `statisticsWorkspaces`: card bounds, chart kind, source data and distribution parameters;
- `casCells`: bounded symbolic calculation history with operation, input, plain-text output and
  LaTeX output.

Missing collections are initialized as empty when opening older packages. IDs are stable GUIDs;
all card bounds and cameras are normalized and validated before a document is used or saved.
