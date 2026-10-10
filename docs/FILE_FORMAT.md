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

Geometry kinds: 0 segment, 1 rectangle, 2 ellipse, 3 preserved function card, 4 legacy triangle, 5 circle, 6 line, 7 ray and 8 polygon. Point kinds: 0 free, 1 midpoint, 2 polygon centroid, 3 circumcenter, 4 line intersection, 5 parallel helper and 6 perpendicular helper. Geometry shapes refer to stable IDs in `pointIds`; dependent point sources are stored in `parents`. Points and geometry also persist color, opacity, size/thickness and `showLabel`.

Legacy documents without `layoutVersion` are converted once from the old 1600×1000 canvas when first opened. Exported current documents include `layoutVersion=2`.

Documents with `paperStyleVersion` below 2 are migrated once to the ruled-paper default. Version 2 stores `paperStyle`: 0 plain, 1 ruled or 2 square grid.
