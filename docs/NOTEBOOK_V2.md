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
| Line | 2 | Infinite line through two points, clipped to the physical page |
| Ray | 2 | Ray from the first point through the second, clipped to the physical page |
| Intersection | Click near a crossing, or select 2 objects | Dynamic line-line, line-circle and circle-circle intersection(s) |
| Parallel / perpendicular | line + point | Dynamic line through a point using a source line's direction |
| Polygon | 3+ | Click vertices, then click the first vertex again to close one polygon object |
| Circle | 2 or 3 | Center + boundary point, numeric radius, copied live radius, or circumcircle through three points |
| Center / midpoint | object or 2 points | Segment midpoint, polygon centroid, or circle center |
| Move figures | click/drag | Select or reposition vertices and linked shapes; Ctrl/Shift and an empty-area selection rectangle select a group |
| Delete figure | click | Delete selected point or shape |
| Ink eraser | drag | Touch a continuous handwriting stroke to delete that whole stroke; geometry objects are deleted as objects |

Drawing tools snap to existing points within 17 drawing units. Different shapes may share the same vertex. Deleting a point removes every figure using that point and any descendants. Midpoints, polygon centroids, line/circle intersections, parallel/perpendicular helpers, copied compass radii and three-point circle centers recompute when their parents move. A Move-tool left click selects with a neutral halo, Ctrl/Shift-click builds a multi-selection, and a right click opens the local context menu. Non-point labels are hidden by default.

Paper styles are plain, ruled and square grid. The chosen style is persisted per notebook.

## Graph cards

Graph-card data remains compatible in the domain and file format, but graph authoring, rendering and interaction are temporarily disabled in the notebook UI. Existing `Kind=Function` items are preserved when a note is saved.

## Backward compatibility

Legacy v0.1 notes had a 1600×1000 ink canvas and standalone legacy `Rectangle` / `Ellipse` / `Segment` elements. The first v0.2 opening scales those old objects down onto paper page 1, and converts any old full-page function plots into graph cards. Existing old `.mathnote` backups remain available. Notes produced by v0.2 include `layoutVersion=2`.

## Development limits

This is a **native dynamic-geometry subset**, not a full GeoGebra replacement. It includes dependent intersections, midpoint/centre tools, parallel/perpendicular and bisector constraints, regular polygons, constrained circles, arcs/sectors, angles, ellipse construction, measurements, reflection in a line or point, rotation, translation and dilation. Graph-dependent analysis, additional conics, tangents, loci, circle inversion and an algebra sidebar remain future work; their toolbar entries are disabled rather than silently producing the wrong object.
