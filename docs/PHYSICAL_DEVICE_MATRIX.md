# Physical input and display validation matrix

Record Windows build, device model, driver version, display scale and result for every release
candidate. Simulation is useful for correctness but is not evidence for hardware behavior.

| Area | Required profiles | Checks |
| --- | --- | --- |
| Mouse | standard wheel; high-resolution wheel | vertical/horizontal scroll, anchored zoom, graph pan/zoom, selection and context menus |
| Precision touchpad | Microsoft Precision; one OEM driver | two-finger X/Y pan, pinch zoom, calibrated speed, no accidental ink |
| Pen | Windows Ink pressure pen; Wintab fallback device | pressure on/off, eraser barrel, palm rejection, toolbar activation, lasso/resize/rotate |
| Touch | 10-point touch screen | pan/pinch, object selection, minimum 44 px targets, no phantom strokes |
| Displays | 100%, 125%, 150%, 200% DPI | mixed-DPI move, popup placement, contextual bar clamp, title/taskbar visibility |
| Multi-monitor | primary-left/right; monitor above; different DPI | restore placement, maximize work area, dialogs remain reachable |

Each failed row blocks release until it has an issue, owner, reproduction and disposition.
