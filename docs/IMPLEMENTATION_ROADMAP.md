# MathNote implementation roadmap

Updated: 2026-10-13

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
| 11. Unified mathematical objects | Backlog | Graph, analysis and geometry objects share a consistent selectable, editable dependency model |
| 12. Projects and note library | Planned | Projects reliably contain and organize notes, with searchable management, migration, persistence and recovery coverage |
| 13. Localization | Planned | The complete UI is localizable, Vietnamese is the default and switching languages is reliable and persistent |
| 14. Functions, CAS and statistics completion | Planned | Function analysis, CAS and statistics workflows create correct, editable notebook objects with full persistence |
| 15. Personalization | Planned | Users can safely personalize paper, watermark, pointer and decorative presentation without harming readability or export |
| 16. AI tool orchestration | Future | AI can safely compose verified MathNote commands to create editable mathematical content after the underlying tools are complete |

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

Future work: GPU-accelerated solid 3D rendering, general 3D intersections, notebook-wide
virtualization, PDF annotation and automated GUI/stylus tests.

## Phase 11 backlog — unified mathematical objects

- Restore graph Roots, Inflections and Asymptotes after their numerical algorithms, option
  forms and object lifecycle reach the same quality as the retained analysis tools.
- Replace the temporary Clear results command with object-level selection, visibility and
  deletion so calculated objects behave consistently with geometry.
- Unify graph functions, calculated points/curves and 2D geometry behind one construction
  model, allowing geometry tools to target plotted functions without conversion.
- Add a full math-layout renderer and richer LaTeX editor beyond the lightweight LaTeX-friendly
  input normalisation and compiled preview delivered in the current graph editor.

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

## Phase 14 planned delivery — functions, CAS and statistics completion

- Revisit every previously deferred or hidden function-analysis command. Complete robust option
  forms, numerical/symbolic validation and object lifecycles for roots, extrema, intersections,
  derivatives, integrals, inflection points, asymptotes, tangents, normal lines, domain/range and
  numerical solving before exposing the command in the production UI.
- Add a first-class variation table (bảng biến thiên) generated from a selected function and
  configurable interval. It must represent domain breaks, derivative sign, critical points,
  extrema, monotonic intervals, limits and asymptotic behaviour, and be inserted into the note as
  an editable, scalable and exportable object rather than a static screenshot.
- Complete value tables with selection of one or more functions, start/end range, step size,
  precision and undefined-value handling. Generated tables remain linked to their source
  functions and can be refreshed or detached for manual editing.
- Make function expressions and every calculated result first-class objects in the object list,
  with visibility, style, rename, delete, dependency, undo/redo and persistence consistent with
  geometry. This work follows the unified-object foundation from Phase 11.
- Complete the CAS user experience around simplify, expand, factor, equation/system solving,
  substitution, exact/numeric evaluation, limits, derivatives, integrals, matrices and vectors.
  Add structured input forms, readable mathematical layout, copy/insert-to-note actions, timeout
  handling and explicit unsupported-result messages.
- Complete statistics workflows for editable datasets, descriptive summaries, frequency tables,
  histogram, box plot, scatter plot, regression, common distributions, confidence intervals and
  hypothesis tests. Results and charts must be reusable notebook objects linked to their data.
- Add mathematical regression tests against known answers, discontinuities, repeated roots,
  singular matrices, invalid samples and locale changes; include persistence and PDF/image export
  coverage for generated tables and analysis objects.

Phase 14 exit condition: the retained Functions, CAS and Statistics commands have complete option
flows, mathematically verified results and editable outputs; previously hidden analysis commands
are restored only when they meet the same interaction and persistence quality as core geometry.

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

## Phase 16 future delivery — AI tool orchestration

AI integration begins only after the underlying MathNote tools and their command contracts are
complete. The AI is an orchestrator of verified application capabilities, not a separate drawing
engine and not a substitute for unfinished mathematics features.

- Expose supported notebook actions through a typed command/tool layer with validated parameters,
  deterministic results and capability discovery. Geometry, functions, tables, CAS, statistics,
  page placement and styling must use the same services as direct UI actions.
- Translate natural-language requests in Vietnamese and supported languages into an inspectable
  action plan. For example, “Thêm bảng biến thiên của hàm số y = x^2 + 2” resolves or creates the
  function, invokes the Phase 14 variation-table tool and inserts the resulting editable object at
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

Phase 16 exit condition: a user can request a supported mathematical construction conversationally,
review the proposed actions and receive the same editable, dependency-aware result they would get
by operating MathNote's tools manually, with reliable undo, persistence and privacy controls.
