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

Geometry kinds: 0 segment, 1 legacy rectangle, 2 legacy ellipse, 3 embedded function card, 4 triangle, 5 circle. Point kinds: 0 free, 1 dependent midpoint. Geometry shapes refer to the stable IDs in `pointIds`. Two-point midpoint parents are in `parents`.

Legacy documents without `layoutVersion` are converted once from the old 1600×1000 canvas when first opened. Exported current documents include `layoutVersion=2`.
