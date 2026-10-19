# Phase 8 validation — architecture and performance

Validated baseline: 2026-10-19, .NET 10 WPF.

## Delivered contracts

| Area | Implementation | Automated evidence |
|---|---|---|
| Delta undo | `DocumentStateDelta`, `DocumentCommandExecutor`, desktop `EditorDelta`; 100 steps / 30 MB | One-point delta is bounded; undo and redo restore the same stable-ID entity |
| Atomic commands | Forward/reverse commands and reverse-order composite rollback | Integrity validation runs before history commit; failed apply is reverted |
| Schema | `DocumentSchemaVersion`, `Revision`, `JsonExtensionData` | v0 → v1 sequential migration, unknown-field retention, future-schema rejection |
| Migration safety | JSON-tree migration before typed deserialize; existing rolling backup on atomic save | Original future file is never opened for write; next migrated save backs up the old package |
| Dependency DAG | Reverse index, BFS descendants, topological order, cycle rejection | A → B → C order and A ← C cycle fixture |
| Page virtualization | 1.5-page overscan; lightweight page placeholders outside the active window | 100-page fixture materializes a bounded window around page 51 |
| Heavy visual lifetime | PDF bitmap, ruled/grid details, graph, 3D, statistics, text and image visuals only in active window | Renderer predicates share the same materialized window |
| Revision-safe save | Deep immutable document/assets/ink snapshot, background package write, stale revision check | Persisted package round trip includes current schema and remains atomically replaced |
| Latest-wins work | `RevisionedWorkCoordinator` cancellation and revision gate | Deterministic API; suitable for PDF/analysis/thumbnail pipelines |

## UX decisions

- Settings is a first-class header button beside File, not a file operation.
- Scroll position, selected IDs and logical document state survive dematerialization.
- The current page indicator remains visible in the title bar while scrolling; materialization is
  scheduled at background dispatcher priority so scroll input is not blocked.
- Save status distinguishes `Saving locally…`, `More changes to save`, and `Saved locally`.
- A notebook made by a newer incompatible build shows a precise upgrade message rather than a
  generic deserialization failure or a destructive best-effort save.

## Reproduction

```powershell
$out = Join-Path $env:TEMP 'MathNotePhase8Build'
dotnet build MathNote.slnx -c Debug --no-restore -p:BaseOutputPath="$out\"
dotnet "$out\Debug\net10.0-windows10.0.19041.0\MathNote.SmokeTests.dll"
```

Timing and memory numbers are profiling outputs, not brittle CI assertions. When collecting a
release baseline, record machine CPU/RAM/DPI, notebook fixture hash, p50/p95 scroll/render time,
steady-state private bytes, save time and undo-history bytes.
