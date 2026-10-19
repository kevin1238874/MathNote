# Phase 9 validation

Phase 9 was implemented on 2026-10-18 against
[`IMPLEMENTATION_ROADMAP.md`](IMPLEMENTATION_ROADMAP.md) and
[`ARCHITECTURE_PHASE_9_PLUS.md`](ARCHITECTURE_PHASE_9_PLUS.md).

## Automated evidence

- `dotnet build MathNote.slnx -c Debug --no-restore` completes with zero warnings and zero errors.
- `dotnet run --project tests/MathNote.SmokeTests/MathNote.SmokeTests.csproj -c Debug --no-build`
  reports `All MathNote smoke tests passed`.
- Smoke coverage includes UI preference normalization, pressure-aware ink startup, tilt-aware nib
  setup, image crop/rotation/aspect state copying, `.mathnote` persistence round-trip and the
  existing geometry, graph, PDF, undo-state and storage regression suite.
- A traced application startup reaches `OnStartup complete` without adding an application error
  log entry.

## Acceptance checklist

- Theme: Light, Dark, Follow Windows and High Contrast switch immediately from Settings. Windows
  high contrast overrides an explicitly selected colour theme for accessibility.
- Layout: resize/collapse the sidebar; resize each inspector; restart and verify window/layout
  restoration. At the 760×560 minimum size the authoring toolbar scrolls instead of clipping.
- Keyboard: F6 and Shift+F6 cycle notebook navigation, toolbar, canvas and visible inspector.
  Ctrl+B, Ctrl+I, Ctrl+Comma, Ctrl+D, Delete/Backspace, B and E remain available without a mouse.
- Context bar: select ink, text/equation, image, geometry, graph, 3D and statistics objects. The
  bar stays screen-sized while zooming, remains inside the visible page area and exposes the
  common edit/lock/duplicate/delete actions appropriate to the object.
- Images: side handles crop; corner handles respect the aspect lock; reset crop and 90-degree
  rotation are non-destructive; save/reopen and PDF export retain the visible transform.
- Input: pen pressure remains mapped by the selected profile; reported tilt changes only nib
  geometry; a large touch contact near an active pen is rejected; ordinary finger gestures and
  precision-touchpad horizontal scrolling remain available.
- DPI: move the window between monitors with different scaling and verify the canvas, selection
  handles and floating bar stay aligned. Restore a saved window position after disconnecting a
  monitor and verify it is clamped to the current work area.

Physical stylus, multi-touch and mixed-monitor checks should be repeated on the target release
hardware as part of the Phase 10 release matrix, because CI cannot synthesize every driver-level
Windows pointer path.
