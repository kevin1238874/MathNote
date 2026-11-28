# MathNote implementation roadmap

Updated: 2026-10-19

This document turns the product brief into verifiable delivery phases. A feature is marked
`Complete` only when the end-to-end workflow works, persists correctly, and has a regression
check. A visible menu item or a partially working interaction remains `Partial`.

## Current phase

| Phase | State | Exit condition |
| --- | --- | --- |
| 0. Audit and stabilization | Complete | Clean build, repeatable smoke tests, persistence round-trip, architecture and risk inventory |
| 1. Dynamic geometry foundations | Complete | Core construction, dependency, editing, undo and persistence acceptance tests pass |
| 2. Complete 2D geometry and UI | Complete | GeoGebra-like 2D tool coverage, object view and polished notebook interaction |
| 3. Graphing workspace | Complete | Embedded graph widgets with safe expressions, axes, pan/zoom and persistence |
| 4. Advanced mathematics and polish | Complete | Offline CAS, embedded 3D/statistics, advanced graph analysis/export and Windows release checks pass |
| 5. Notebook authoring | Complete | Editable text/images, page navigation, selective export, clipboard paste and compact ink controls persist correctly |
| 6. Ink and PDF | Complete | Imported PDFs can be annotated as notebook pages and the complete ink, equation and paper workflow persists and exports faithfully |
| 7. Graph foundations and statistics prototype | Complete | Persisted graph, transformation, variation-table and prototype statistics workflows provide a stable base without blocking later architecture work |
| 8. Architecture and performance | Complete | Delta undo, migrations, dependency-aware recomputation, revision-safe persistence and page virtualization pass regression gates |
| 9. Professional UI and UX | Complete | Responsive themed shell, contextual object editing, persistent UI/input settings, accessible keyboard flow, HiDPI handling and hybrid pen/touch input pass build and regression checks |
| 10. QA and distribution | Repository complete; external signing gate | UI/recovery/performance, installer, checksum, SBOM and secure-updater gates pass; trusted signing still requires protected release credentials |
| 11. Unified graph and mathematical objects | Planned | The 2D Graph workflow and geometry share a dependency model, with independent drawing workspaces and point labels |
| 11.1. Advanced geometry and geometry completion | Planned | Advanced 2D constructions, conics, loci, inversion and ambiguous selections are dependable, editable and dependency-aware |
| 12. Projects and note library | Planned | Projects reliably contain and organize notes, with searchable management, migration, persistence and recovery coverage |
| 13. Localization | Planned | The complete UI is localizable, Vietnamese is the default and switching languages is reliable and persistent |
| 14. CAS and statistics completion | Planned | Guided CAS and statistics workflows create correct, editable notebook objects with full persistence |
| 15. Personalization | Planned | Users can safely personalize paper, watermark, pointer and decorative presentation without harming readability or export |
| 16. Integrated scientific calculator | Planned | A built-in calculator provides verified 580-style and 880-style scientific workflows, persistent state and direct note insertion |

AI-assisted tool orchestration is intentionally outside the committed phase sequence. It remains
a post-roadmap development direction after the underlying mathematics and command contracts are
stable.

## Phase 0 audit

### Architecture found in the repository

- `MathNote.Domain`: persisted notebook, point and geometry models plus the deterministic
  dependency resolver.
- `MathNote.Application`: notebook use cases and storage abstraction.
- `MathNote.Infrastructure`: local SQLite index and ZIP-based `.mathnote` packages.
- `MathNote.Ink`: WPF ink serialization.
- `MathNote.Math`: sandboxed expression parser/evaluator.
- `MathNote.Pdf`: offline PDF generation.
- `MathNote.Desktop`: WPF shell, rendering and interactions.
- `MathNote.SmokeTests`: deterministic CI test executable with a non-zero failure exit.

The saved package contains `manifest.json` and `ink.isf`. Geometry uses stable `Guid`
references to shared points, so dependent objects can be recalculated after a parent moves.
Saving is local and atomic, keeps up to three backups, and updates a searchable SQLite index.

The main architectural constraint is that rendering, hit testing, tool state, interaction and
undo are concentrated in `MainWindow.xaml.cs` and `GeometryInteraction.cs`. Phase 1 must first
extract testable construction and command services before expanding the remaining tool catalog.

### Feature coverage baseline

| Area | State | Notes |
| --- | --- | --- |
| Pen, highlighter, stroke eraser, ink selection | Complete | Stylus and mouse input are available; the eraser removes a continuous stroke as one object |
| Select, hover feedback, move and delete geometry | Partial | Ctrl/Shift and marquee multi-select, group move/delete/visibility/lock and selection highlighting work; persistent groups are absent |
| Point and point-on-object | Complete | Line/circle constraints use shared point dependencies |
| Segment, line, ray, polyline and vector | Complete | Fixed-length segment workflow exists |
| Polygon and regular polygon | Complete | Arbitrary polygon closes by selecting the first point |
| Circle tools | Partial | Centre-point, numeric radius, copied-radius compass, three-point circle, semicircle, arc and sector work; circumcircular variants are absent |
| Intersections | Complete | Line-line, line-circle and circle-circle, including click near a crossing |
| Midpoint, centroid and circle centre | Complete | Result depends on source objects |
| Parallel, perpendicular and bisectors | Complete | Point/object order is accepted for supported inputs |
| Measurements | Partial | Angle, length, area and slope exist; richer formatting/units are absent |
| Object properties | Partial | Rename, label visibility, color, thickness and opacity exist; lock/layer/caption are absent |
| Undo/redo | Partial | Snapshot history covers ink/geometry/pages; title changes are not in history |
| Notebook pages | Partial | Plain, ruled and square grid exist; dotted/dark paper, page thumbnails and reorder are absent |
| Persistence and recovery | Complete | Safe save, load, import/export, local backup and SQLite index |
| Graphing | Complete | Embedded graph cards, algebra editor, sliders, analysis, pan/zoom, persistence and PNG export |
| Algebra/object list | Complete | Geometry object list and graph algebra editor are integrated into the notebook shell |
| Transformations | Complete | Dynamic reflection, rotation, translation, dilation and inversion in a circle |
| Conics | Complete | Ellipse, parabola, hyperbola and five-point conic construction/rendering |
| CAS, 3D and statistics | Not implemented | Phase 4 candidates |

### Stabilization delivered in Phase 0

- Clean solution build with zero warnings and zero errors.
- Geometry regression coverage for dependency propagation, deletion, intersections,
  constraints, polygon movement, reflection and circular-dependency rejection.
- Storage regression coverage for save/load, ink bytes, styles, page state, export/import and
  collision-safe imported notebook IDs.
- Point labels now continue as `A_1`, `B_1`, ... after `Z`.
- Automatic page creation is latched to user scrolling, preventing render-driven page-add loops.
- Startup errors are caught by the desktop entry point instead of silently terminating.

### Known risks and ordered backlog

1. Split construction math, hit testing, selection and tool workflow out of the WPF window.
2. Introduce a document-wide schema version and explicit migration service.
3. Replace full-canvas snapshot history with bounded commands or structured deltas.
4. Add UI automation for pen/stylus, context menus, page creation and toolbar flyouts.
5. Add world coordinates and a viewport transform before implementing the graph workspace.
6. Add malformed-package validation for duplicate IDs and dangling dependencies.
7. Update the installer version as part of the next release cut.

## Phase 1 delivery

- Added a UI-independent construction service for free points, polygons, midpoints,
  centroids, three-point circles and parallel/perpendicular lines.
- Added one UI-independent intersection engine shared by click-near-crossing and
  two-object selection workflows.
- Added a measurement engine for linked length, perimeter, area, circle measurements,
  slope and angle values.
- Added dependency-graph validation for duplicate IDs, dangling references, invalid
  coordinates and circular dependencies. Validation runs before save and after load.
- Moved editable document snapshots into Domain. Delete/undo now has a directly tested
  deep restore, and notebook-title edits participate in desktop undo/redo.
- Added automated acceptance scenarios for triangle construction, dynamic midpoint,
  parallel/perpendicular lines, line-line and line-circle intersections, measurements,
  delete/restore and full persistence round-trip.

## Phase 2 execution order

Delivered in the first Phase 2 increment:

- Compact object panel listing named points and figures separately from notebooks.
- Select hidden objects from the object panel and reopen their detailed properties.
- Persistent show/hide and lock/unlock controls in the object panel, context menu and
  properties panel. Locked objects cannot be dragged or erased.
- Dependency-safe duplication (`Ctrl+D`) that clones the complete point graph, offsets free
  ancestors, assigns unique labels and leaves the original construction independent.
- Bring-to-front and send-to-back ordering for geometry objects.

Delivered in the second Phase 2 increment:

- Ctrl/Shift multi-selection on the canvas and Extended selection in the object panel.
- Rigid group dragging of the selected construction's free ancestors, with page-boundary
  constraints and lock checks applied to the whole selection.
- Group delete, label visibility, object visibility, lock/unlock, duplicate and layer actions.
- Empty-canvas click clears selection; right-click preserves an existing multi-selection and
  exposes a selection-aware context menu. The detailed properties panel remains single-object
  only so mixed values cannot silently overwrite one another.
- Added a dynamic compass construction: copy a radius from a segment, circle, or two points,
  select a new centre, and retain the source-distance dependency while either source moves.
- Polygon and triangle sides are now persisted as shared-point segment objects. Edge hit-testing
  wins over the filled polygon, duplicated polygons retain selectable sides, and older notebooks
  backfill missing sides on open.
- Clicking a toolbar group now activates its default tool and opens the flyout immediately;
  hover-to-open remains available. The canvas forces the hand cursor over selectable geometry.

Delivered in the third Phase 2 increment:

- Replaced the stock window frame with a resizable WPF WindowChrome shell and working native
  minimize, maximize/restore and close actions. Closing continues through the autosave guard.
- Refined the desktop design system with an indigo accent, softer neutral surfaces, modern hover
  and pressed states, rounded flyouts, a compact offline-status pill and clearer active-tool states.
- Reworked the notebook toolbar, canvas chrome, floating zoom controls and properties panel into
  bordered card surfaces with consistent spacing and restrained elevation.

Delivered in the fourth Phase 2 increment:

- Added dynamic reflection in a point, rotation around a point, translation by vector and dilation
  from a point, alongside the existing reflection-in-line tool.
- Transformation results persist as dependency-backed points and figures. Moving the source,
  centre, mirror line or vector recomputes the transformed construction.
- Polygon transformations create selectable first-class sides, retain source visual style and roll
  back atomically when a construction is invalid. Regression tests cover every transform before
  and after parent points move.

Delivered in the fifth Phase 2 increment:

- Show/hide mode now reveals hidden user objects as faint, clickable ghosts and toggles visibility
  directly in either direction without requiring the object panel.
- Unified tool-aware hover feedback keeps the hand cursor over valid geometry inputs while a
  construction tool is active.
- Polygon hit-testing uses a narrow edge band: clicks on a side select its first-class segment,
  while clicks farther inside select the polygon. Circle rendering is outline-only.
- Point colors now communicate degrees of freedom and persist with the notebook: free points are
  blue, line/circle-constrained points are light blue, and dependency-defined points are dark gray.
- Box selection moved to right-button dragging on empty paper, preserving ordinary left-click
  selection and the object context menu.

Delivered in the sixth Phase 2 increment:

- Added persisted dotted and dark-dotted paper styles. The dark preset switches new default ink
  to white while keeping every existing stroke's authored color unchanged.
- Added explicit insert-below, delete-current, move-up and move-down page actions to the Paper
  menu. Ink, free geometry ancestors and legacy objects move together in notebook coordinates.
- Page deletion requires confirmation, preserves at least one page and removes dependency-linked
  geometry safely. Page reordering refuses ambiguous objects or strokes that cross page bounds.
- Manual page operations integrate with snapshot undo/redo and suppress accidental automatic page
  creation caused by programmatic scrolling. Persistence tests cover the new paper enum values,
  history restoration and package round-tripping.

Delivered in the final Phase 2 increment:

- Completed the remaining point, line/relation, polygon, circle/arc, conic, measurement and
  transformation flyouts with no disabled placeholder commands.
- Added tangent and polar constructions, best-fit lines, vectors from a point, rigid/regular
  polygons, rectangle/square, circumcircular arcs/sectors, hyperbola, parabola, five-point conic,
  angle by size, radius/circumference/perimeter measurements and circle inversion.
- Added persistent group/ungroup, trace and point animation, construction steps, copy visual
  style and label-position controls. Hidden dependency helpers stay out of the object list.
- Hardened group cleanup, graph/group snapshot undo and document-integrity validation.

## Phase 3 delivery

- Added first-class `GraphWidget` objects stored in notebook/page coordinates. A graph can be
  selected, moved, resized, locked, deleted, double-clicked for editing and reopened after save.
- Added a compact algebra panel with multiple expressions, visibility, per-function colour,
  validation, Enter-to-add, editing and deletion.
- Added a safe parser for real expressions and parameters with implicit multiplication,
  polynomial/rational/absolute-value, trigonometric, exponential and logarithmic functions.
- Added plots for `y=f(x)`, `x=g(y)`, parametric and polar curves, points, implicit equations and
  basic inequalities. Sampling separates discontinuities so rational asymptotes are not joined.
- Added automatic parameter sliders and live recomputation.
- Added persisted roots, extrema, intersections, numerical derivative and definite-integral
  analysis overlays.
- Added independent axes/grid, range editing, reset/fit, pointer coordinates, graph-local pan and
  wheel zoom. These gestures do not zoom the notebook.
- Added PNG export of an individual graph and included graph/group state in undo, page movement,
  deletion, package persistence and integrity checks.

## Phase 4 delivery

- Added an offline AngouriMath-backed CAS facade with exact fractions, simplify, expand,
  factor, equations/systems, symbolic differentiation/integration, substitution, numerical
  evaluation, matrices and vectors. CAS execution is isolated from the UI thread, bounded by a
  visible timeout and stored as undoable notebook history with LaTeX output.
- Added first-class embedded 3D workspaces with an independent camera, orbit/pan/zoom,
  move/resize/lock, PNG export and wireframe points, lines, planes, vectors, spheres, boxes,
  cylinders, cones, explicit surfaces, parametric curves and parametric surfaces. Supported line-plane intersection and point-plane
  distance are available from the editor.
- Added persisted statistics workspaces with editable data-table preview, descriptive
  statistics, histogram, box plot, scatter/regression, Normal and Binomial views.
- Extended graph analysis with inflection points, vertical asymptotes and exportable CSV value
  tables; added SVG graph export and current-page PNG export.
- Added a bounded compiled-expression cache, Phase 4 document-integrity checks, legacy-safe
  normalization, undo/page-operation/persistence coverage and release metadata.
- Updated the portable win-x64 publish path and Inno Setup package to version 0.4.0, including
  third-party notices. Release builds complete with zero compiler warnings.

## Phase 5 delivery

- Added editable text-box and embedded-image objects with selection outlines, hover cursors,
  move/resize, locking, duplication, deletion and object-list integration.
- Images are stored inside `.mathnote` packages with bounded, validated asset entries. Text,
  image and asset state participates in autosave, import/export and snapshot undo/redo.
- Added a page navigator, duplicate-current-page action, fit-page and fit-width zoom commands.
  Page duplication remaps stable geometry IDs, nested graph IDs, ink and embedded assets.
- Extended page insert/delete/reorder logic to move notebook content objects atomically.
- Added selective PDF export with `all`, individual pages and comma/range syntax such as
  `1,3-5`, including inline guidance and validation.
- Added Ctrl+V import of clipboard text and images as editable notebook objects, Backspace
  deletion for selected objects, and a compact pen colour/thickness editor.
- Corrected toolbar button sizing so generated tool icons retain their complete bounds.

The remaining work is assigned to Phases 6-10 below rather than treated as an unstructured
backlog.

## Phase 6 delivery — ink and PDF

Phase 6 turns MathNote into a complete paper-and-PDF annotation workspace while preserving the
editable notebook model. Imported PDF content is a page background, not a flattened replacement
for MathNote objects; ink, text, equations, geometry and images placed above it remain separately
selectable and editable.

- Import a PDF as one or more notebook pages, preserving source order, page dimensions,
  orientation and crop boxes. Let the user import the complete document or a validated page
  selection, and reject corrupt, unsupported or password-protected files with a useful error.
- Offer PDF as a first-class notebook creation source. A note created from PDF starts directly on
  the first selected source page, takes a sensible title from the file and never prepends the
  default blank A4 page.
- Store imported PDF data or bounded per-page assets inside the `.mathnote` package so the note
  remains fully offline and portable. Reopening, backup recovery, editable export and duplication
  must retain the exact page-to-source mapping without depending on the original PDF path.
- Render PDF pages sharply at the current notebook zoom without blocking input. Use bounded
  caches and background rendering so large PDFs do not retain an unbounded bitmap for every page.
- Allow pen, highlighter, eraser, text, image, equation and supported geometry tools directly over
  PDF pages. Exported PDF and page images must reproduce the background and every annotation at
  the correct physical position and scale.
- Add an editable Math Equation Box with keyboard/LaTeX-friendly input, compiled preview,
  move/resize/lock, colour and size controls, object-list integration and clipboard support.
  Equation boxes are presentation objects in this phase; symbolic execution remains a CAS
  operation and unified mathematical dependencies remain Phase 11/14 work.
- Add opt-in ink shape recognition for a bounded initial set such as straight lines, arrows,
  circles, rectangles and triangles. Show a preview or replacement affordance, preserve the
  original stroke until confirmation and make recognition a single undoable transaction.
- Add rotation for ink selections with one unambiguous rotation handle and stable centre point.
  Corner handles preserve aspect ratio; side handles resize one axis. Rotation, movement,
  resizing, recolouring and highlight removal must work after save/reopen.
- Add a region eraser that removes only the touched portion of a stroke and creates the minimum
  valid remaining stroke fragments. Keep the existing whole-stroke eraser as a separate mode.
- Support selection and batch actions across page boundaries without accidentally moving an
  object to the wrong physical page. Copy, move, delete, colour and undo/redo must preserve each
  selected object's page ownership.
- Add A4, A5 and custom paper sizes with portrait/landscape orientation. Clearly distinguish
  changing the current page, future pages or all compatible pages; resizing must never silently
  clip existing content and must produce predictable PDF output dimensions.
- Add regression coverage for PDF page selection and malformed input, annotation alignment,
  package round-trips, equation objects, recognition undo, region erasing, rotated selections,
  cross-page actions, custom paper sizes and PDF re-export.

Phase 6 exit condition: a user can import selected pages from a PDF, annotate them with ink and
editable notebook objects, use the completed selection/eraser/equation workflow, mix A4, A5 and
custom pages, restart MathNote and export a visually aligned PDF without losing or flattening
editable annotations.

Delivered:

- Native offline PDF inspection/rendering, validated page-range and quality selection, cancellable
  progress, source-page mapping, embedded protected backgrounds and friendly encrypted/corrupt-file
  errors. Smoke coverage exports, reopens and renders a real generated PDF.
- Per-page physical metadata with legacy migration, variable-height notebook layout, A4/A5/custom
  portrait/landscape setup, scoped application and mixed-size PDF/PNG export using each page's
  true media box.
- Persisted LaTeX equation widgets using WPF-Math, with live validation, templates, colour/size
  controls, object-list integration and the standard move/resize/lock/delete workflow.
- Separate whole-stroke and region erasers; proportional corner handles, one-axis side handles and
  a dedicated rotation handle; recolour, remove-highlight, Delete/Backspace and cross-page batch
  selection remain undoable and persist through ISF.
- Conservative, opt-in recognition of selected line, circle, triangle and rectangle ink. The user
  sees the detected shape and confidence before one atomic replacement with editable geometry.
- Stable per-stroke page ownership, raised bounded asset limits for PDF notebooks, package
  validation for background references, and regression coverage for recognition, PDF rendering,
  page metadata, equation objects and asset round-trips.

## Phase 7 delivered — graph foundations and statistics prototype

Phase 7 is closed as a foundation milestone rather than treated as the final graph or statistics
experience. It established persisted 2D graph workspaces, linked function transformations, the
first structured variation-table workflow and an exploratory statistics workspace. Finishing the
Graph product now belongs to Phase 11, where it can share one object and dependency model with
geometry. Reworking Statistics into a dependable authoring experience belongs to Phase 14 beside
CAS. Neither deferred area blocks the architecture and product-quality work in Phases 8-10.

Delivered:

- Added the guided statistics source workflow for discrete/continuous data and raw,
  frequency-count or relative-frequency input. The editor now has dedicated Table and Summary
  views, validates percentages and grouped-class overlap, and offers mode-appropriate table,
  bar, histogram, polygon, cumulative, box, scatter and distribution views. Unequal-width
  histogram bars use relative-frequency density.
- Added linked affine function transforms and composition. The visual editor explains
  `a·f((x-h)/b)+k`, previews the relationship, validates names/scales, persists stable source IDs,
  prevents broken deletion and resolves transformed functions in rendering, analysis and export.
- Rebuilt the insertable variation table as a structured visual object instead of monospace text.
  Its range defaults to `(-∞,+∞)` and remains editable; the renderer draws the `x`, `f′(x)` and
  `f(x)` rows, sign cells, monotonic arrows, double discontinuity bars and separate one-sided
  limits. Numerical analysis now distinguishes stationary and non-differentiable points, detects
  denominator holes as well as vertical asymptotes and one-sided domains, and persists the result.
  Regression coverage includes `x²`, `x³`, `|x|`, `sqrt(x-1)`, `1/x`, `(x+1)/(x+2)` and the
  removable hole in `(x²-1)/(x-1)`.
- Added real-time pressure-sensitive pen ink. A native `WM_POINTER` collector reads normalized
  Windows pen packets before mouse promotion without enabling WPF's crash-prone optional pointer
  parser; WPF stylus input remains as a fallback. Pen samples use Soft, Balanced and Firm response
  curves; the live test pad shows the reported pressure percentage/range and calls out a
  mouse-only or fixed-pressure driver path. Settings have no Apply/Cancel step: every colour,
  thickness, pressure toggle and curve change saves immediately across launches. Mouse strokes
  and the highlighter retain predictable uniform width, pressure data remains in native ISF, and
  the existing keyboard/barrel-button/eraser-tip paths remain unchanged.
- Kept graph and 3D camera navigation independent from notebook zoom, including pointer-centred
  graph zoom, direct graph panning and export of the visible graph workspace.

Deferred by design:

- Tangent/normal, domain/range, trace, bounded numerical solving, restored hidden graph-analysis
  tools and the final graph object lifecycle move to Phase 11.
- Statistics data entry, frequency tables, charts, distributions, multi-series regression,
  residual diagnostics and final interaction/accessibility work move to Phase 14. The current
  Statistics workspace is a prototype and must not be treated as the finished workflow.
- Hardware-accelerated solid 3D rendering, polyhedra and expanded 3D construction remain future
  work outside this phase.

Phase 7 exit condition: the delivered graph, transformation, variation-table and prototype
statistics state persists and exports without corrupting a notebook; known incomplete workflows
are explicitly routed to Phase 11 or Phase 14 instead of accumulating as unowned Phase 7 work.

## Phase 8 delivered — architecture and performance

Delivered on 2026-10-19. Phase 8 pays down the structural cost of the feature-rich desktop shell
before MathNote adds more large subsystems. The executable contracts and validation matrix live in
[`PHASE_8_VALIDATION.md`](PHASE_8_VALIDATION.md); the detailed design is in
[`ARCHITECTURE_PHASE_9_PLUS.md`](ARCHITECTURE_PHASE_9_PLUS.md).

- Split `MainWindow` and the monolithic interaction partials into focused presentation,
  tool-state, selection, rendering and command modules with testable boundaries. Domain and
  application services remain independent from WPF controls and dispatcher state.
- Introduce an explicit package schema version and a sequential migration pipeline. Migrations
  must be idempotent, preserve unknown compatible data, retain a recoverable backup and cover
  every supported historical format in fixtures.
- Replace whole-document snapshot undo for routine edits with command/delta transactions.
  Composite actions remain atomic, memory use is bounded and legacy snapshot restoration remains
  available only where a safe delta has not yet been implemented.
- Virtualize pages and heavyweight embedded workspaces outside the viewport. Unloaded pages must
  preserve selection, ink, object state and scroll position while PDF/graph/image resources are
  released or cached within a measured budget.
- Add dependency-aware incremental recomputation and invalidation so moving one source updates
  only affected geometry, functions, measurements and analysis results. Reject dependency cycles
  before committing a command.
- Move expensive load, save, PDF render, analysis and preview work off the UI thread with
  cancellation, progress and stale-result rejection. Autosave must serialize a consistent
  revision without racing the active edit.
- Establish repeatable stress fixtures, including at least a 100-page notebook, thousands of
  mathematical objects, dense ink and a large imported PDF. Record startup, save, page-switch,
  zoom/pan, undo memory and steady-state memory baselines in CI or a reproducible benchmark run.
- Add leak and disposal checks for page virtualization, graph/3D views, image/PDF caches, timers,
  event subscriptions and closed notebooks.

Phase 8 exit condition: migration, command/delta, DAG and 100-page materialization fixtures pass;
off-screen paper details, PDF backgrounds and heavyweight embedded workspaces are bounded to the
overscan window; save operates on an immutable revision snapshot and the package store retains its
atomic replace plus rolling backups. Dense ink remains logically resident in the single WPF
`InkCanvas` for exact editing compatibility, but it is no longer duplicated in every non-ink undo
entry. A future renderer may page-shard ISF without changing the Phase 8 command/schema contracts.

## Phase 9 delivery — professional UI and UX

Delivered on 2026-10-18. The implementation follows
[`ARCHITECTURE_PHASE_9_PLUS.md`](ARCHITECTURE_PHASE_9_PLUS.md) and includes semantic theme
dictionaries, a system-aware theme service and Windows backdrop integration; a responsive,
remembered sidebar/inspector shell; selection-anchored contextual commands for every persisted
object family; persisted navigation/guidance/accessibility preferences; non-destructive image
crop, rotation and aspect-ratio state; F6 region navigation; per-monitor DPI repositioning; and
hybrid pen pressure, tilt, palm-rejection and precision-touchpad scrolling. Mathematical paper,
graph and export surfaces intentionally retain explicit paper colours instead of inheriting app
chrome colours. Phase 9-specific settings normalization and image-transform persistence are part
of `MathNote.SmokeTests`.

- Add complete light, dark and system-following themes using shared design tokens. Every surface,
  popup, dialog, graph, paper control, selection indicator and disabled state must remain readable
  at WCAG-oriented contrast levels; printing/export keeps an explicit paper appearance.
- Make the notebook/sidebar/properties layout resizable and responsive. Preserve useful minimum
  sizes, remember user layout, allow collapsing secondary panels and prevent toolbar commands from
  being clipped at narrow window widths.
- Provide contextual toolbars for selected ink, text, equations, images, geometry, graph, 3D and
  statistics objects. Common actions use consistent placement and keyboard shortcuts while
  advanced properties remain discoverable without modal-dialog overload.
- Add non-destructive image crop, rotation, aspect-ratio controls and reset-to-original. Embedded
  source assets remain deduplicated and export reflects the visible crop and transform.
- Complete keyboard navigation, visible focus, screen-reader names, logical tab order, shortcut
  discovery, scalable text and high-contrast compatibility. Core authoring and file workflows
  must not require a pointing device.
- Verify per-monitor HiDPI behaviour, mixed-DPI window movement, fractional scaling, minimum
  window sizes and multi-monitor restore so canvases, hit targets and popup positions stay aligned.
- Refine touch and stylus input with palm rejection, tilt-aware brushes, pointer capture recovery
  and conflict-free pinch, pan and two-finger horizontal
  scrolling. Mouse and touchpad gestures retain equivalent fallbacks.
- Add navigation sensitivity settings with independent mouse-wheel and precision-touchpad scroll
  speeds, plus smooth-scroll/inertia controls and a one-click reset. Defaults must remain balanced
  without configuration, and changing them must take effect immediately in the notebook preview.
- Add contextual guidance settings with a master show/hide switch and a configurable display
  duration. The current six-second default remains the zero-configuration behaviour, while users
  can shorten, extend or keep guidance visible to match their familiarity and accessibility needs.
- Run task-based usability and accessibility checks across the library, editor and export flows;
  convert repeated interaction failures into regression checks where automation is practical.

Phase 9 exit condition: MathNote has a coherent professional theme and responsive layout, all
core workflows are keyboard-accessible, object editing is contextual, and mouse/touchpad/touch/
stylus interactions remain aligned across supported DPI and monitor configurations.

## Phase 10 implemented baseline — QA and distribution

Implemented on 2026-10-19. See `PHASE_10_VALIDATION.md` for the automated gates, recovery contract,
secure updater design and the external certificate/key requirements that must be satisfied before a
release can be described as signed or SmartScreen-ready.

- Add automated Windows UI tests for startup, project/note navigation available at that point,
  page operations, ink selection, geometry construction, graph interaction, clipboard, undo/redo,
  save/reopen and export. Add input-level tests for mouse, touchpad and stylus paths where Windows
  automation permits, backed by a documented physical-device test matrix.
- Add fault-injection coverage for interrupted autosave, process termination during writes,
  corrupt indexes/packages, unavailable assets, disk-full/permission failures and backup recovery.
  Recovery must preserve the last known-good note and explain what was restored.
- Turn Phase 8 baselines into release performance gates with documented tolerances. Detect startup,
  save, memory, render and interaction regressions before publishing rather than relying on manual
  observation.
- Sign application binaries and the installer with a trusted Authenticode certificate and a
  timestamp service. Verify signatures in CI and document that SmartScreen reputation still
  develops independently of a valid signature.
- Publish SHA-256 checksums and a software bill of materials beside the installer and portable
  archive. Release jobs verify artifact names, embedded version metadata, signatures, clean
  install, upgrade from the previous stable version, uninstall and portable startup.
- Add a signed update manifest and safe in-app update flow with stable/prerelease channels,
  explicit user consent, download verification, release notes and rollback or recovery when an
  update cannot complete. Updating must never delete user notebooks or settings.
- Make the GitHub Release workflow single-source and repeatable: one version declaration drives
  app metadata, installer, tag and asset names; duplicate tag/main builds cannot publish
  conflicting releases; failed publishing is resumable without moving an existing tag.
- Maintain a release checklist covering licenses, privacy-impact review, supported-Windows
  matrix, migration compatibility, manual stylus checks and final download/install verification.

Phase 10 exit condition: a release candidate passes automated UI, recovery and performance gates;
the installer and portable archive are version-consistent, signed and checksummed; upgrade,
uninstall and update recovery are verified; and GitHub Release creation is reproducible.

## Phase 11 planned delivery — unified graph and mathematical objects

Phase 11 owns completion of the 2D Graph experience as well as the shared mathematical-object
model required by advanced geometry. It replaces the current split between graph cards, analysis
results and geometry objects before either area receives more isolated features.

- Unify graph functions, calculated points/curves/lines and 2D geometry behind one construction
  model, allowing geometry tools to target plotted functions without conversion. Every object has
  a stable ID, definition, dependencies, visibility, style, selection, undo/redo and persistence.
- Insert and reopen independent geometry workspaces on a notebook page using the same workflow as
  graph cards. Each drawing workspace has its own points, figures and automatic label sequence.
  Two workspaces on the same page can each contain points `A`, `B` and `C`. Name lookups, selection
  and construction dependencies use the active workspace. Geometry and graph objects can interact
  when they share a workspace. Preserve the labels, placement and dependencies of existing
  drawings on notebook pages when opening older notes.
- Replace the temporary Clear results behaviour with object-level selection, visibility, deletion
  and dependency-aware updates so calculated results behave consistently with geometry.
- Complete tangent and normal lines at a selected graph point or x-value, domain/range analysis
  with interval controls, a draggable trace point and a bounded numerical equation solver. Solver
  failures and convergence limits must be explicit rather than returned as silent guesses.
- Restore Roots, Inflections and Asymptotes only after their algorithms, modern option forms and
  object lifecycles meet the same quality as the retained Extrema, Intersection, Derivative and
  Integral tools.
- Finish value and variation tables as linked graph results. They must refresh from their source,
  support detach/manual editing where appropriate and represent undefined domains, limits and
  uncertain numerical analysis without misleading output.
- Replace the current Graph side panel with a cohesive graph-authoring UI built around Expressions,
  Objects and Analysis. Tool-specific forms open with the relevant function/object preselected,
  show a live mathematical preview, keep validation beside the affected field and surface failed
  operations prominently. The panel remains usable at narrow widths and supports keyboard-only
  navigation; shared theming and accessibility rules come from Phase 9.
- Make graph/geometry interoperability first class: point-on-function, intersections between
  functions and supported geometric objects, and reusable calculated points or lines all use the
  same dependency and degeneracy rules.
- Add a full math-layout renderer and richer LaTeX editor beyond the lightweight LaTeX-friendly
  input normalisation and compiled preview delivered in the current graph editor.
- Add graph regression and interaction coverage for discontinuities, repeated roots, domain
  boundaries, solver non-convergence, trace updates, linked transformations, object deletion,
  save/reopen and geometry interoperability. Heavy analysis must be cancellable and reject stale
  results without blocking notebook input.

Phase 11 exit condition: the 2D Graph workflow is complete on the unified construction model;
functions and calculated outputs interoperate with geometry, remain editable and dependency-aware,
and survive undo, restart and export. On one page, a user can create two geometry workspaces with
the same point labels, edit either drawing independently, and reopen both with their labels and
dependencies intact. Statistics is explicitly outside this phase.

## Phase 11.1 planned delivery — advanced geometry and geometry completion

Phase 11.1 finishes the remaining 2D geometry workflows after Phase 11 establishes a common
mathematical-object and dependency model. The goal is dependable construction behaviour inside a
notebook, not an attempt to reproduce every feature of a separate dynamic-geometry product.

- Complete tangents to circles and conics, and normals wherever they are mathematically defined.
  Inputs with zero, one or multiple valid results must be presented explicitly instead of silently
  selecting an arbitrary construction.
- Add loci driven by a dependent point or bounded parameter. Sampling, discontinuities and
  invalid positions must be handled predictably, with a visible relationship to the driving
  object and a safe complexity limit.
- Complete circle inversion for points, lines and circles, including objects through the inversion
  centre and other degenerate cases. Unsupported inputs must produce a clear explanation rather
  than malformed geometry.
- Finish authoring and editing for parabolas, hyperbolas and general conics, including the common
  focus/directrix, centre/axis and multi-point construction forms, measurements and style controls.
- Make intersections robust across lines, rays, segments, circles, conics and function graphs.
  Finite-domain filtering, tangency, coincident objects and duplicate numerical roots must be
  resolved consistently.
- Add an algebra/properties inspector showing each object's definition, value or measurement,
  dependencies, visibility, lock state and style. Editing a definition must use the same validated
  construction pipeline as the canvas tools.
- Refine hit testing, snapping and overlap selection. When several objects are valid under the
  pointer, show a compact chooser with meaningful previews; tools such as Midpoint must prefer the
  explicitly chosen edge and never substitute a polygon centroid.
- Define cycle prevention, missing-parent behaviour and degeneracy recovery for the full geometry
  dependency graph. Moving a parent through a temporarily invalid configuration must not corrupt
  the construction or notebook package.
- Add regression coverage for every construction, ambiguous selection, undo/redo, persistence,
  copy/paste, PDF/image export and mouse, touch and stylus interaction.

Phase 11.1 exit condition: advanced constructions remain mathematically correct, selectable,
editable, dependency-aware, undoable and persistent across restart; ambiguous and degenerate
inputs are handled explicitly; and geometry can interoperate with graph objects through the Phase
11 unified model.

## Phase 12 planned delivery — projects and note library

Phase 12 changes the top-level ownership model from a flat list of notebooks to a project
library. A project is a persistent container for notes and folders. Each folder belongs to
exactly one project and can contain multiple notes. A note belongs to exactly one project but
its folder is optional, so it can live either directly at the project root or inside one folder.
A note remains the editable, portable document unit and retains its existing pages and
mathematical objects.

- Add a dedicated project-library screen inspired by modern notebook applications: project
  navigation on the left, a searchable note grid/list in the main area and compact commands
  for creating notes, folders and projects.
- Add stable IDs for projects and folders, plus names, created/modified timestamps and optional
  descriptions or cover colours. Store `ProjectId` on every note and an optional `FolderId`;
  enforce that the referenced folder belongs to the same project. Existing installations
  migrate all current notes safely into the root of a default project without changing notebook
  IDs, file contents or recent-note history.
- Support create, open, rename, duplicate and delete for projects. Project deletion must require
  confirmation and offer an explicit choice to move its notes elsewhere or delete them; it must
  never silently destroy notes.
- Support project search by name and folder/note search within the selected project. Search is
  case-insensitive, updates as the user types, searches both project-root and folder notes, and
  includes note title and indexed text metadata where available. Search results show each note's
  project/folder path so identically named notes remain distinguishable.
- Add note cards with title, modified time, page count and a generated first-page preview.
  Provide sorting by name, creation time and last modified time, plus grid/list presentation.
- Add note actions inside a project: create at the project root or in the currently open folder,
  open, rename, duplicate, move/copy to another folder or project, remove from its folder back to
  the project root, export editable note, export PDF and delete. Existing note menus and export
  services must be reused rather than duplicated.
- Allow notes that do not belong to a user-created project through an `Unfiled`/`All notes`
  view, so migration, import and recovery always have a safe destination.
- Support create, open, rename, duplicate, move and delete for folders within a project. A folder
  contains notes but not nested folders in the first implementation, avoiding ambiguous paths
  and recursive deletion. Folder deletion must offer an explicit choice to move its notes to the
  project root, move them to another folder or delete them; it must never silently delete notes.
- Extend the SQLite index and local persistence layer with project and optional folder membership,
  foreign-key/integrity validation and transactional updates. Moving a note across projects must
  clear or replace an incompatible folder reference atomically. Autosave, backup recovery,
  import/export and concurrent rename/move operations must not leave dangling references.
- Keep the editor notebook-first: opening a note enters the existing canvas directly, while a
  clear Back command returns to its project without losing edits or tool state.
- Add regression coverage for legacy migration, project/folder CRUD, root-level and folder-level
  notes, rename/search, moving notes between every valid location, folder/project deletion
  choices, restart persistence and recovery from a missing/corrupt project index.

Phase 12 exit condition: a user can create and rename a project, create folders, keep notes at
the project root or inside a folder, find and move notes between every valid location, restart
MathNote and recover the exact same organization without data loss. All project, folder and note
commands are available through both their contextual menus and the library command bar.

## Phase 13 planned delivery — localization

- Move every user-visible string out of XAML and code-behind into versioned localization
  resources. Tool names, instructions, validation messages, dialogs, menus, exports and startup
  errors must all use the same localization service.
- Make Vietnamese the default language for new installations. Detect and preserve the user's
  selected language on subsequent launches, with a language picker in Settings and no restart
  requirement where technically safe.
- Keep English as the first complete secondary language and provide a documented resource format
  for adding more languages without changing application code.
- Localize dates, times, decimal separators, list separators, page ranges, units and mathematical
  display carefully. Expression parsing must remain deterministic: localized UI must not silently
  reinterpret a saved formula or corrupt the portable notebook format.
- Define layout rules for longer translated labels, toolbar flyouts and compact windows; no
  translated text may be clipped or force important commands outside the visible area.
- Add automated resource-key completeness checks and representative UI tests in Vietnamese and
  English, including language switching, persistence, export and error messages.

Phase 13 exit condition: a fresh installation opens in Vietnamese, every supported workflow is
fully translated, users can switch to English and back without losing state, and notebooks remain
portable across machines using different display languages.

## Phase 14 planned delivery — CAS and statistics completion

Phase 14 replaces the exploratory Statistics workspace with a complete workflow and finishes CAS
on top of the mathematical-object and command foundation delivered by Phase 11. Graph completion
is not deferred here; it must already be complete before this phase begins.

- Complete the CAS user experience around simplify, expand, factor, equation/system solving,
  substitution, exact/numeric evaluation, limits, derivatives, integrals, matrices and vectors.
  Add structured input forms, readable mathematical layout, copy/insert-to-note actions, timeout
  handling and explicit unsupported-result messages.
- Replace free-form Statistics input with an editable dataset model and grid-based editor. Support
  discrete and continuous variables, raw observations, frequency counts, relative frequencies,
  grouped classes, missing/invalid cells and multiple named series without forcing users to encode
  the dataset manually as comma-separated text.
- Replace the prototype Statistics panel with a modern Data, Table, Chart and Summary workflow.
  Changes receive a live preview, invalid rows remain visible with specific guidance, ordinary
  corrections do not trigger modal-error loops and the layout remains usable with keyboard,
  touch and narrow windows under the shared Phase 9 design system.
- Complete descriptive summaries and frequency tables with value/class interval, class centre,
  count, relative frequency, cumulative count, cumulative relative frequency and percentage.
  Tables must remain linked to their dataset and support intentional detach/manual editing.
- Complete statistically appropriate charts: bar/stick, unequal-width density histogram,
  frequency polygon, cumulative curve, box plot and scatter plot. Chart availability must follow
  the selected data model rather than offering mathematically invalid combinations.
- Complete multi-series regression with configurable columns, supported regression families,
  residuals, fit diagnostics and clear assumptions. Ordinary data-entry problems use row-level
  guidance and live preview instead of repeated modal errors.
- Complete common distributions, confidence intervals and hypothesis tests with structured
  parameters, assumptions, exact/numerical results and explicit invalid-domain messages.
- Make datasets, summaries, frequency tables, charts, regression outputs and CAS results reusable
  notebook objects. They participate in selection, layering, dependency updates, undo/redo,
  autosave, copy/paste and PDF/image export through the Phase 11 object model.
- Add mathematical regression tests against known answers, singular matrices, invalid samples,
  unequal class widths, invalid relative-frequency totals, regression datasets and locale changes;
  include persistence and export coverage for every generated table and analysis object.

Phase 14 exit condition: CAS and Statistics have complete guided option flows, mathematically
verified results and editable linked outputs; the Phase 7 Statistics prototype has been fully
migrated or replaced without losing existing notebook data.

## Phase 15 planned delivery — personalization

- Add notebook- and project-level visual themes while keeping a readable default and a one-click
  reset. Personalization is optional and must not change mathematical values or object styles.
- Allow a background image or watermark on a note, selected pages or the whole notebook, with
  position, scale, repeat, opacity, tint and lock controls. Clearly choose whether each background
  appears in PDF/image export and print preview.
- Store imported personalization assets once inside the notebook/project package with bounded
  dimensions, validated formats and deduplication instead of copying full image data per page.
- Add pointer customization with accessible size, contrast and a small set of application-owned
  cursor themes. Tool-specific cursors and selection feedback must remain recognizable regardless
  of the chosen theme.
- Add restrained decorative options such as page borders, header/footer ornaments, stickers and
  reusable paper templates. Decorations use the normal object/layer model where editing is needed
  and cannot block writing or selecting mathematical objects by accident.
- Include personalization in undo/redo, autosave, import/export and compatibility fallback. A
  notebook opened on an older or unsupported environment must retain its content even if a visual
  effect cannot be rendered.
- Add contrast, performance, package-size and export regression tests, especially for large
  backgrounds and multi-page notebooks.

Phase 15 exit condition: users can personalize a notebook's background, watermark, pointer and
decorative presentation, save/reopen/export it faithfully and reset to the standard MathNote look
without modifying their mathematical content.

## Phase 16 planned delivery — integrated scientific calculator

Phase 16 adds a first-class scientific-calculator workspace inside MathNote. It should preserve
the familiar speed and key-driven workflow of popular classroom calculators while using
MathNote's own offline mathematics engine. Compatibility profiles may be described as
`fx-580-style` and `fx-880-style`, but the application must not copy calculator firmware,
proprietary assets, product casing or Casio branding, and must clearly state that MathNote is an
independent product not affiliated with Casio.

- Provide a dockable calculator that can also open in a compact floating or focused full-screen
  layout. It must remain usable beside the current note, avoid covering the active writing area
  where possible and support mouse, touch, stylus and physical-keyboard input.
- Add a profile switcher for `fx-580-style` and `fx-880-style` workflows. Each profile defines its
  visible keypad, menu organization, key sequences, available modes and result presentation.
  Switching profile must preserve compatible memory safely, explain unavailable features and
  never reinterpret an existing calculation silently.
- Reproduce familiar scientific-calculator workflows, not the original firmware or exact visual
  design. Include Calculate, Complex, Base-N, Matrix, Vector, Statistics, Distribution, Table and
  Equation/Polynomial modes where supported by the selected profile.
- Render natural textbook input and output for fractions, mixed numbers, powers, roots, logarithms,
  trigonometry and calculus notation. Support exact forms using fractions, radicals and pi, a clear
  exact/decimal toggle, scientific and engineering notation, configurable precision, and
  degree/radian/grad angle modes.
- Include coordinate and angle conversion, degrees-minutes-seconds, percentages, combinatorics,
  random values, scientific constants, unit conversion and common memory operations. Every stateful
  value must have an obvious reset path and a visible mode indicator.
- Complete equation and polynomial solving, simultaneous linear systems, numerical solve,
  numerical differentiation and integration, function tables, complex arithmetic, matrices,
  vectors, Base-N/bitwise operations, descriptive statistics, regression and supported probability
  distributions with explicit domain and convergence errors.
- Maintain an editable calculation history with replay, correction, duplicate and clear actions.
  Provide `Ans` and named memories, and persist calculator profile, mode, variables and history per
  user or project according to an explicit setting.
- Integrate bidirectionally with the notebook: send a selected expression to the calculator, and
  insert an input, exact result, decimal result, equation, matrix, statistics summary or generated
  value table back into the note as an editable object. Insertion must participate in normal
  selection, layering, undo/redo, autosave and export.
- Add discoverable keyboard shortcuts and an optional on-screen key legend. Focus, screen-reader
  names, contrast, scalable key targets and keyboard-only operation must meet the accessibility
  rules established in Phase 9.
- Keep all core calculations deterministic and offline. Do not depend on physical-calculator ROMs
  or emulation. Use independent implementations and verify results against published mathematical
  examples and openly usable reference data.
- Build a profile-parity regression suite covering representative key sequences, mode transitions,
  exact/numeric conversions, error cases, solver convergence, history replay, state restoration and
  insertion into/reopening from a notebook.

Phase 16 exit condition: a user can choose either the 580-style or 880-style profile, complete the
representative scientific, equation, matrix, vector, table and statistics workflows available in
that profile, insert editable results into a note, close and reopen MathNote with the intended
calculator state intact, and obtain mathematically verified results without proprietary firmware.

## Future development — AI tool orchestration

AI integration begins only after the underlying MathNote tools and their command contracts are
complete. The AI is an orchestrator of verified application capabilities, not a separate drawing
engine and not a substitute for unfinished mathematics features.

- Expose supported notebook actions through a typed command/tool layer with validated parameters,
  deterministic results and capability discovery. Geometry, functions, tables, CAS, statistics,
  page placement and styling must use the same services as direct UI actions.
- Translate natural-language requests in Vietnamese and supported languages into an inspectable
  action plan. For example, “Thêm bảng biến thiên của hàm số y = x^2 + 2” resolves or creates the
  function, invokes the Phase 11 variation-table tool and inserts the resulting editable object at
  an appropriate location in the current note.
- Show a preview for destructive, ambiguous or multi-step requests and require confirmation before
  applying them. Every applied AI operation is a normal undoable transaction and is recorded with
  enough provenance to explain what was created or changed.
- Ground the AI in the current project, note, selection and available tool schemas. It must never
  invent object IDs, silently replace user content or claim that an unsupported command succeeded.
- Keep provider integration behind an interface so cloud, on-device or user-configured models can
  be evaluated later. Clearly disclose network use, requested context and data retention; send no
  notebook content externally without explicit user consent.
- Add command-level permission limits, cancellation, timeouts, result validation and audit logs.
  Automated tests must verify prompt-to-command mapping, malformed model output, unavailable tools,
  rollback and save/reopen behaviour of AI-created content.

Future AI exit condition: a user can request a supported mathematical construction conversationally,
review the proposed actions and receive the same editable, dependency-aware result they would get
by operating MathNote's tools manually, with reliable undo, persistence and privacy controls.
