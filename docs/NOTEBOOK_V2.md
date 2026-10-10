# MathNote v0.2 — interaction specification

## Notebook lifecycle

1. Launch -> open newest local notebook, otherwise create one.
2. Show the top of **page 1** immediately.
3. Draw/write. At the end of the notebook, scroll to the bottom -> a new physical page is automatically appended. Each appended page is persisted as `pageCount`.
4. Import/export continues to use `.mathnote`. Strokes and geometry use global page-spanning coordinates and survive app restarts.
5. PDF export creates one A4 portrait PDF page for each physical notebook sheet (separate PDF /Page objects).

Page implementation: 920 × 1300 drawing units, 24 units gap, maximum 80 pages. Page backgrounds are rendered as InkCanvas child elements; Windows Ink strokes are separate from figure objects.

## Figure construction

| Tool | Clicks | Result |
|---|---|---|
| Point | 1 | Independent named point |
| Segment | 2 | Segment bound to IDs of endpoints |
| Triangle | 3 | Closed triangle bound to three named points |
| Circle | 2 | Radius computed from center and boundary vertex |
| Midpoint | 2 | Dependent point recomputed from two source vertices |
| Move figures | click/drag | Select or reposition vertices, linked shapes or graph cards |
| Delete figure | click | Delete selected point, shape or graph |
| Ink eraser | drag | Delete handwriting only |

Drawing tools snap to existing points within 17 drawing units. Different shapes may share the same vertex. Deleting a point removes every figure using that point and any descendants (for example, a midpoint computed from that point). The original point labels are editable; duplicates are prevented.

## Graph cards

An explicit expression is compiled with the safe `MathNote.Math.ExpressionEvaluator` and plotted on its own 520×350 coordinate-system card. The card is an ordinary `GeometryItem` with `Kind=Function`, `X1/Y1` position, `X2/Y2` size, and `Expression` string.

Graph cards are movable, individually selectable, editable via the function input, and deletable. They are not the notebook background.

## Backward compatibility

Legacy v0.1 notes had a 1600×1000 ink canvas and standalone legacy `Rectangle` / `Ellipse` / `Segment` elements. The first v0.2 opening scales those old objects down onto paper page 1, and converts any old full-page function plots into graph cards. Existing old `.mathnote` backups remain available. Notes produced by v0.2 include `layoutVersion=2`.

## Development limits

This is a **native MVP**, not yet a full parametric geometry engine. In particular no exact segment intersection solver, dynamic measurements, constrained circles through three points, conic construction, angle tool, parallel/perpendicular construction or GeoGebra algebra sidebar. Add these in a dedicated geometry engine with dependency cycle detection and deterministic tests before introducing a larger toolbox.
