# MathNote .mathnote file format (layout v2, page layout v1)

A notebook is a ZIP file with:

```text
notebook.mathnote
  ├── manifest.json
  └── ink.isf
```

`ink.isf` is the native Windows Ink binary stream in continuous page-spanning coordinates. All physical notebook pages use the same coordinate system. New strokes also carry a stable page-ID property inside ISF so batch actions and page operations preserve ownership; older strokes are assigned an owner when opened.

Current packages may also contain `assets/<asset-key>` entries. `pageLayoutVersion=1` makes the
`pages` array authoritative; it contains exactly `pageCount` stable page records. Dimensions are
PDF points (1/72 inch), and `sizeKind` identifies A4, A5, custom or source-PDF pages. An imported
PDF page stores `backgroundAssetKey`, the source file's display name and its one-based source page
number. The rendered background lives inside `assets/`, so reopening never depends on the original
PDF path and annotations remain separate editable objects.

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

A point created on a line, segment, ray, vector or circle may additionally store
`constraintItemId`, preserving the exact owning object and its finite movement domain when
overlapping objects share the same parent points. Older points without this optional field continue
to resolve from `parents`.

Polygon and triangle sides are persisted as first-class segment objects. Each generated side stores
the polygon ID in `ownerId`, while `polygonEdgesInitialized` prevents an intentionally deleted side
from being recreated on the next load. Deleting a polygon cascades to its owned sides but preserves
the polygon's vertex points and any coincident segment that was created independently.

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

## Phase 5 notebook content

The ZIP can additionally contain `assets/<asset-key>` entries. The manifest's `textWidgets`
collection stores editable text, page coordinates, bounds, typography, colors, opacity,
visibility and lock state. `imageWidgets` stores bounds and display state plus an `assetKey`
that resolves to binary image data inside the package, so a note never depends on the original
file path. Individual assets are limited to 50 MB and the complete asset table to 500 MB.

Graph expressions may additionally store a stable display `name` such as `f_1`. Older expressions
receive deterministic names when opened. Text widgets now have an optional `name` and `kind`;
`kind=ValueTable` identifies a persisted graph value table. `kind=Equation` stores editable LaTeX,
display size and colour; WPF-Math compiles it only at presentation time. Both remain backward
compatible with ordinary text widgets.

## Phase 7 analysis metadata

Statistics workspaces now persist `dataKind` (`Discrete` or `Continuous`) and `inputMode`
(`Raw`, `Frequency` or `RelativeFrequency`). Chart kinds remain append-only and include real
frequency tables, bar charts, frequency polygons and cumulative-frequency curves. Older files
default to continuous raw data.

A graph expression can be linked to other expressions through `transformKind`. An affine linked
function stores `sourceExpressionId`, horizontal/vertical shifts and horizontal/vertical scales;
it represents `a·f((x-h)/b)+k`. A composition additionally stores `innerExpressionId` and represents
`f(q(x))`. Dependencies use stable IDs, are checked for missing sources and cycles, and update when
their source functions change. `kind=VariationTable` identifies a persisted derivative-sign table
inserted into the notebook. New variation tables also carry a structured `variationTable` payload:
the source graph/expression IDs, editable range labels (including `−∞` and `+∞`), boundary values,
one-sided limits, discontinuity/non-differentiability flags and interval directions. Older text-only
variation tables remain readable and render through the legacy text fallback.
