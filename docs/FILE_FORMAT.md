# Version 0.1 .mathnote file structure

A `.mathnote` file is a ZIP archive:

```text
my-notes.mathnote
  ├── manifest.json
  └── ink.isf
```

Example manifest:

```json
{
  "id": "0a0cc7ea-d12f-4693-9dbb-8b985d1a4fc1",
  "title": "Parabola",
  "createdUtc": "2026-10-11T00:00:00+00:00",
  "updatedUtc": "2026-10-11T00:00:00+00:00",
  "showGrid": true,
  "geometry": [
    {
      "id": "857ed730-4633-4cb0-aa93-a15e8f3093cc",
      "kind": 3,
      "x1": 0, "y1": 0, "x2": 0, "y2": 0,
      "expression": "x^2",
      "color": "#2563EB",
      "thickness": 2.5
    }
  ]
}
```

Geometry kinds: `0` line segment, `1` rectangle, `2` ellipse, `3` real function.

`ink.isf` is a Windows Ink serialized stroke collection that retains stylus attributes. This is intended as a versioned internal interchange format; future migrations should introduce an explicit `formatVersion` before adding incompatible features.
