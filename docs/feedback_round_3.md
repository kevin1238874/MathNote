# Feedback vòng 3 cho tài liệu kiến trúc Phase 9–16+

Ngày rà soát: 18/10/2026
Phiên bản được rà soát: `ARCHITECTURE_PHASE_9_PLUS.md` v2.2
Đối chiếu với:

- `docs/feedback_round_2.md`.
- `docs/IMPLEMENTATION_ROADMAP.md` hiện tại.
- Model và storage code hiện có trong `src/MathNote.Domain`, `src/MathNote.Infrastructure` và `src/MathNote.Desktop`.

## Kết luận

Phiên bản 2.2 đã sửa đúng nhiều điểm quan trọng của vòng 2, nhưng **chưa thể xem là implementation contract hoàn chỉnh**. Vấn đề hiện tại không chỉ là thiếu chi tiết; một số đoạn mã mẫu không thể biên dịch, một số migration mapping vẫn làm mất dữ liệu, và nhiều phase bị mô tả ngắn hơn đáng kể so với roadmap đã được chốt.

Không nên tiếp tục tuyên bố tài liệu đã “hoàn thiện toàn diện”. Bản tiếp theo nên được coi là v2.3-draft cho đến khi vượt qua các tiêu chí cuối tài liệu này.

## Tóm tắt trạng thái feedback vòng 2

| Mục vòng 2 | Trạng thái trong v2.2 | Nhận xét ngắn |
|---|---|---|
| 1. `IDocumentCommand.CommandName` | Đã sửa | Hai record mẫu đã triển khai property. |
| 2. Scale-relative tolerance | Sửa một phần | Đã có units-per-pixel nhưng residual, root-position và derivative vẫn dùng lẫn đơn vị. |
| 3. Graph migration | Sửa một phần, vẫn nguy hiểm | Đã tách workspace/expression/slider/analysis nhưng dùng sai tên field và bỏ sót nhiều dữ liệu. |
| 4. Watermark asset key | Đã sửa | Logical key tương thích `LocalNoteStore`. |
| 5. Watermark/PDF layer | Đã sửa | Watermark nằm trên PDF và không hit-test. |
| 6. Domain phụ thuộc WPF | Đã sửa | Có `BoundsD`. |
| 7. Tangency/intersection | Gần đạt | Đã có adaptive subdivision; tolerance acceptance vẫn cần sửa. |
| 8. Conic normalization | Đã sửa về hướng thuật toán | Có Hartley normalization, SVD và denormalization. |
| 9. Storage/reconciliation | Sửa một phần | Có state/tombstone/hash nhưng migration và conflict matrix chưa khép kín. |
| 10. `PRAGMA foreign_keys` | Sửa một phần, snippet không compile | Thứ tự đúng về ý tưởng nhưng API transaction sai và thiếu `finally`. |
| 11. Library UX | Sửa một phần | Đã đưa Hub trở lại nhưng thiếu CRUD/service/FTS/transaction contracts. |
| 12. Personalization domain | Sửa một phần | Có note/page config nhưng thiếu phần lớn project scope, transform, migration và undo. |
| 13. High Contrast | Sửa một phần | Dùng `SystemColors`, chưa có contrast/accessibility acceptance tests đầy đủ. |
| 14. Paper color | Đã sửa | Tách app preview khỏi màu giấy tài liệu. |
| 15. Detached signature | Đã sửa | Không còn self-reference. |
| 16. Localization indexer | Sửa một phần | Có `Item[]`; vẫn thiếu parity, placeholder, pluralization và corrupt-resource behavior. |
| 17. Statistics conventions | Sửa một phần nhỏ | Mới bổ sung 5 quy ước, chưa đạt roadmap Phase 14. |
| 18. Calculator architecture | Sửa một phần | Có value/state/profile sơ bộ, còn thiếu nhiều mode và error/precision/state contracts. |
| 19. AI execution semantics | Sửa một phần | Có idempotency/revision/dry-run/undo, còn thiếu result, capability, timeout, audit và permission. |
| 20. Prompt playbook | Sửa một phần | Có prompt Phase 8 nhưng nhiều prompt vẫn là checklist rút gọn, thiếu failure/acceptance/migration. |
| 21. `ui-settings.json` | Đã sửa | Khớp code hiện tại. |
| 22. Backup convention | Sửa một phần | Đúng thư mục nhưng sai mẫu tên file thật. |
| 23. Tên phase | Đã sửa cơ bản | Phase 8 và AI future đã thống nhất với roadmap. |
| 24. Overclaim | Chưa sửa dứt điểm | Note đầu tài liệu thận trọng nhưng title/version và phần mục đích vẫn tuyên bố quá mức. |

---

## P0 — Phải sửa trước khi giao cho Codex triển khai

### 1. Migration SQLite mẫu không thể biên dịch

Tại khoảng dòng 484, tài liệu dùng:

```csharp
connection.BeginTransaction(IsolationLevel.Immediate)
```

`System.Data.IsolationLevel` không có member `Immediate`. Với `Microsoft.Data.Sqlite`, cách thể hiện `BEGIN IMMEDIATE` nên dùng API được thư viện hỗ trợ, ví dụ:

```csharp
using var transaction = connection.BeginTransaction(deferred: false);
```

Hoặc dùng một helper đã được kiểm thử để mở immediate transaction. Không nên đưa snippet “code-level” mà không compile.

Ngoài ra cần:

1. Bao toàn bộ quá trình `foreign_keys = OFF` trong `try/finally`.
2. Trong `finally`, rollback transaction đang mở và bật lại foreign keys trước khi dispose/return connection.
3. Thực thi `PRAGMA foreign_keys = ON` và `PRAGMA foreign_key_check` thành hai command riêng.
4. Đọc lại `PRAGMA foreign_keys` và xác minh kết quả là `1`.
5. Mọi connection bình thường do `OpenDatabase()` tạo phải bật foreign keys ngay sau `Open()`; code hiện tại chưa làm việc này.

### 2. `Notes_temp` không có schema triển khai rõ ràng

Phần schema tạo bảng `Notes`, nhưng migration lại insert vào `Notes_temp`, sau đó drop `Notes` và rename `Notes_temp`. `CreateNewTablesSql` được gọi nhưng không có định nghĩa chứng minh nó tạo đúng `Notes_temp`.

Đây là lỗi contract có thể khiến migration fail ngay trên installation thật. Cần đưa SQL đầy đủ:

```sql
CREATE TABLE Notes_v3_temp (... schema hoàn chỉnh giống Notes v3 ...);
INSERT INTO Notes_v3_temp (...)
SELECT ... FROM Notes;
-- validate
DROP TABLE Notes;
ALTER TABLE Notes_v3_temp RENAME TO Notes;
```

Cần test migration từ đúng schema 0 hiện tại, vốn chỉ có:

```text
Notes(Id, Title, UpdatedUtc)
```

Không được giả định cột cũ nào khác tồn tại.

### 3. Graph migration vẫn dùng tên property không tồn tại và làm mất dữ liệu

Model thật hiện tại có:

```text
GraphExpression.Id
GraphSlider.Id
GraphAnalysisObject.Id
```

Tài liệu lại ghi giữ `ExpressionId` và `SliderId`, là các property không tồn tại.

Quan trọng hơn, bảng mapping chưa bảo toàn đầy đủ:

- `GraphExpression`: `Name`, `Color`, `Thickness`, `IsVisible`, `TransformKind`, `SourceExpressionId`, `InnerExpressionId`, `HorizontalShift`, `VerticalShift`, `HorizontalScale`, `VerticalScale`.
- `GraphSlider`: `Name`, `Value`, `Minimum`, `Maximum`, `Step` và quan hệ workspace.
- `GraphAnalysisObject`: `Kind`, `FirstExpressionId`, `SecondExpressionId`, `X`, `Y`, `EndX`, `Label`, `Color`, `IsVisible`.
- `GraphWidget`: `Name`, `X`, `Y`, `Width`, `Height`, viewport, axes/grid, visibility và lock.

`AnalysisEntity` trong class diagram chỉ có `TargetEntityId` và `Parameter`, không thể chứa intersection hai hàm hoặc integral có `EndX`. `ParameterEntity` cũng chưa có `WorkspaceId`, nên không rõ slider thuộc graph nào.

Cần định nghĩa model đích đầy đủ trước khi mô tả migration. Migration phải có:

1. `oldId -> newId` map rõ ràng, dù hiện ưu tiên giữ nguyên ID.
2. Remap cả `SourceExpressionId` và `InnerExpressionId` của function transformations.
3. Remap `FirstExpressionId` và `SecondExpressionId` của analysis.
4. Kiểm tra dangling reference.
5. Kiểm tra dependency cycle trước commit.
6. Rollback toàn transaction nếu một object không thể chuyển đổi.
7. `UnknownMathEntityFallback` chứa raw JSON, type discriminator và source schema version.
8. Fixture round-trip cho graph nhiều function, chained transform, slider, intersection, derivative/integral, value table và variation table.

### 4. Tolerance vẫn chưa đồng nhất thứ nguyên

Tài liệu hiện định nghĩa:

```text
rootToleranceWorld = 0.25 * unitsPerPixelX
```

nhưng sau đó dùng nó để kiểm tra:

```text
abs(h(x*)) < rootToleranceWorld
```

Nếu `h(x) = f(x) - g(x)`, residual của `h` có đơn vị Y, còn `rootToleranceWorld` đang có đơn vị X. Tương tự, `h'(x)` có đơn vị Y/X nhưng lại so với `hitToleranceWorld`, là đơn vị tọa độ.

Cần tách rõ:

```text
rootXTolerance       = max(xFloor, 0.25 * unitsPerPixelX)
residualYTolerance   = max(yFloor, 0.25 * unitsPerPixelY)
dedupeXTolerance     = max(4 * rootXTolerance, relativeXScaleTolerance)
slopeTolerance       = dimensionless threshold scaled from unitsPerPixelY / unitsPerPixelX
screenHitToleranceX  = 6 * unitsPerPixelX
screenHitToleranceY  = 6 * unitsPerPixelY
```

Phải phân biệt tolerance phục vụ UI hit-testing và tolerance phục vụ numerical solver. Solver correctness không được thay đổi chỉ vì DPI, còn số pixel dành cho hit target có thể thay đổi theo accessibility settings.

### 5. Tài liệu bị hỏng escape sequence

Có ít nhất các dạng lỗi:

- `\rightarrow` bị biến thành dấu `$` cuối dòng rồi dòng sau bắt đầu bằng `ightarrow`.
- `\to` bị biến thành ký tự tab, hiển thị theo dạng `$<TAB>o$` trong văn bản thô.
- Các lỗi xuất hiện trong dependency map, animation, tombstone và AI command flow.

Đây không chỉ là lỗi trình bày. Nó làm công thức và prompt copy-paste sai. Cần thay toàn bộ ký tự tab ngoài code indentation bằng escape LaTeX đúng và chạy kiểm tra tự động:

```text
rg -n -P "\t|^ightarrow|\$ightarrow" docs/ARCHITECTURE_PHASE_9_PLUS.md
```

Kết quả phải rỗng, trừ tab có chủ ý trong code block nếu thực sự cần.

---

## P1 — Contract dữ liệu và khôi phục vẫn chưa khép kín

### 6. Conflict matrix của startup reconciliation chưa đủ

Hiện tài liệu chỉ quy định rõ trường hợp package revision lớn hơn DB. Cần một ma trận quyết định đầy đủ:

| DB | Package | Backup/Tombstone | Hành vi bắt buộc |
|---|---|---|---|
| Không có | Package hợp lệ | Không tombstone | Recover metadata vào khu vực phục hồi. |
| Không có | Package hợp lệ | Có tombstone mới hơn | Không phục hồi; giữ/xử lý package theo chính sách xóa. |
| Có, revision thấp | Package revision cao | — | Package thắng sau khi xác minh hash/manifest. |
| Có, revision cao | Package revision thấp | Có backup mới hơn | Không được ghi đè DB/package mù quáng; phục hồi last-known-good hoặc yêu cầu người dùng chọn. |
| Revision bằng nhau | Hash khác | — | Đánh dấu conflict/quarantine; không chọn ngẫu nhiên. |
| Có metadata | Thiếu package | Có backup hợp lệ | Restore atomically và ghi recovery provenance. |
| Có metadata | Thiếu package | Không backup | `MissingPackage`, không xóa metadata. |
| Package hỏng | Backup hợp lệ | — | Quarantine package hỏng rồi restore backup. |

Schema đang thiếu ít nhất `RecoverySource`/provenance và thông tin last-known-good đủ để giải thích file nào được phục hồi. `PackageHash` có trong schema nhưng chưa được đưa vào thuật toán quyết định.

### 7. Reconciliation chạy nền nhưng chưa có concurrency contract

`LocalNoteStore` hiện có `_writeGate`. Reconciliation, autosave, rename/move note và import có thể cùng sửa SQLite/package nếu không đi qua một single-writer boundary.

Cần quy định:

- Một lock/queue chung cho mọi mutation metadata + package.
- Snapshot revision khi bắt đầu và stale-result rejection trước commit.
- File replace atomic và thứ tự commit giữa ZIP package với SQLite.
- Không giữ UI thread trong lúc scan/hashing.
- Cancellation chỉ được chấp nhận trước commit point; sau commit point phải hoàn thành hoặc rollback.
- Startup Hub phải hiển thị trạng thái indexing/recovery mà không mở note nửa phục hồi.

### 8. Default project và `Unfiled / Recovered Notes` đang nhập nhằng

Tài liệu vừa gọi ID cố định là “Dự án mặc định”, vừa gọi chính mục đó là `Unfiled / Recovered Notes`, rồi lại mô tả phục hồi vào “thư mục Unfiled / Recovered Notes thuộc Dự án mặc định”.

Cần chọn một cấu trúc duy nhất, ví dụ:

```text
Default Project (fixed ProjectId)
  - Root notes / Unfiled notes (FolderId = null)
  - Recovered Notes (fixed recovery FolderId, nếu cần tách riêng)
```

Không nên dùng cùng một tên cho project, virtual view và folder vật lý.

### 9. Library Hub vẫn thiếu command/service contract và FTS strategy

Roadmap yêu cầu project/folder/note CRUD đầy đủ. Kiến trúc v2.2 mới mô tả shell, search và deletion choices, còn thiếu:

- Create/open/rename/duplicate/delete project.
- Create/open/rename/duplicate/move/delete folder.
- Create/open/rename/duplicate/move/copy/export/delete note.
- Chuyển note từ folder về project root.
- Move giữa project phải atomically clear/replace incompatible `FolderId`.
- Context menu và library command bar dùng cùng command service.
- Transaction boundary và result/error model cho từng thao tác.
- Search result phải có project/folder breadcrumb.
- FTS5 schema, tokenizer, index version, reindex policy và fallback nếu FTS hỏng/không khả dụng.
- Thumbnail generation/cache invalidation và giới hạn BLOB/cache.
- Search cancellation/debounce và stale-result rejection.

Chỉ ghi “instant search” không đủ để triển khai tìm title, indexed text và LaTeX một cách nhất quán.

### 10. Backup naming vẫn không khớp code hiện tại

Tài liệu ghi `{guid}_{timestamp}.mathnote`, nhưng code hiện dùng:

```text
{documentId:N}-{yyyyMMddHHmmssfff}-{randomGuid:N}.mathnote
```

Cần ghi chính xác pattern, retention 3 bản theo từng document, quy tắc sort và cách chọn backup hợp lệ mới nhất. Nếu đổi convention, phải có migration/reader tương thích backup cũ.

---

## P1 — Architecture đang thiếu phạm vi đã chốt trong roadmap

### 11. Phase 9 trong architecture không phản ánh Phase 9 thật

Roadmap Phase 9 đã chốt nhiều hạng mục nhưng architecture hiện chỉ có theme, shell preferences ngắn, floating bar và stylus/scroll. Cần bổ sung hoặc liên kết rõ tới implementation contract cho:

- Sidebar/inspector resize, collapse và persistence.
- Narrow-window toolbar overflow, minimum size và responsive rules.
- Contextual actions cho ink, text, equation, image, geometry, graph, 3D và statistics.
- Non-destructive image crop/rotation/aspect/reset-to-original.
- Keyboard navigation, F6 regions, tab order, visible focus và AutomationProperties.
- Text scaling, screen reader và High Contrast acceptance criteria.
- Per-monitor DPI, mixed-DPI movement và popup repositioning.
- Pointer capture recovery, pen tilt, palm rejection và touchpad horizontal scroll.
- Separate mouse/touchpad speeds, smoothing và reset.
- Guidance show/hide và duration setting với mặc định 6 giây.

Nếu Phase 9 đã delivered, tài liệu phải phân biệt rõ **implemented baseline** với **target refinement**, tránh để Codex tạo lại service/control đã tồn tại.

### 12. Phase 10 thiếu phần lớn distribution contract

Architecture mới mô tả FlaUI, một phần benchmark và updater, nhưng roadmap còn yêu cầu:

- UI coverage cho navigation, page, clipboard, save/reopen, export, undo/redo và input paths.
- Physical-device test matrix khi UI automation không mô phỏng đúng stylus/touchpad.
- Fault injection: disk full, permission denied, unavailable asset, corrupted index/package.
- SHA-256 file công khai và SBOM.
- Installer + portable archive version consistency.
- Clean install, upgrade previous stable, uninstall và portable startup tests.
- Stable/prerelease channels.
- Update rollback/recovery khi cài đặt thất bại.
- Single source of version truth cho assembly, installer, tag và assets.
- Idempotent/resumable release workflow, không di chuyển tag đã phát hành.
- License/privacy/supported-Windows release checklist.

Updater cũng cần key-rotation/revocation policy và canonicalization test vectors; chỉ ghi JCS + pinned key chưa đủ cho vòng đời phát hành dài hạn.

### 13. Phase 11 thiếu các workflow graph chính

Kiến trúc có unified entity, point-on-function, tangent, intersection và variation table, nhưng roadmap còn yêu cầu:

- Normal line.
- Domain/range analysis với interval form.
- Draggable trace point.
- Bounded numerical equation solver với convergence/error contract.
- Restore Roots, Inflections, Asymptotes chỉ sau khi đạt quality gate.
- Object-level lifecycle thay cho `Clear results`.
- Linked value table và variation table; refresh/detach/manual edit semantics.
- Undefined domains, one-sided limits và uncertain numerical output.
- Graph editor UX gồm Expressions / Objects / Analysis.
- Narrow-width và keyboard-only behavior.
- Full math-layout renderer và richer LaTeX editor.
- Cancellation/stale-result handling cho heavy analysis.
- Persistence/export/undo tests cho dependency chain.

Ngoài ra `IMathEntity` chưa thể hiện page/workspace ownership, style schema, serialization discriminator hay revision. Chỉ `Id/Name/Dependencies/BoundingBox` chưa đủ thay model đang chạy.

### 14. Phase 11.1 mới chỉ phủ conic, locus và overlap chooser

Roadmap còn yêu cầu:

- Tangent to circle/conic và normal khi xác định.
- Zero/one/multiple-result chooser.
- Circle inversion cho point/line/circle và degenerate cases.
- Authoring/editing parabola, hyperbola và general conic bằng nhiều construction form.
- Intersection line/ray/segment/circle/conic/function với finite-domain filtering.
- Algebra/properties inspector.
- Cycle prevention, missing-parent behavior và degeneracy recovery.
- Midpoint phải chọn đúng edge, không thay bằng polygon centroid.
- Undo/persistence/copy-paste/export/input regression suite.

Classification conic không thay thế được construction contract và object lifecycle.

### 15. Phase 12 chưa đạt exit condition của roadmap

Ngoài các thiếu sót Library Hub ở trên, architecture chưa có acceptance matrix cho:

- Legacy migration không đổi notebook ID/file/recent history.
- Root note và folder note.
- Move note giữa mọi location hợp lệ.
- Concurrent rename/move.
- Import/export project membership.
- Restart persistence.
- Missing/corrupt project index recovery.

### 16. Phase 13 localization vẫn thiếu production contract

Đã có `Item[]`, fallback và invariant parsing, nhưng cần thêm:

- Resource parity test giữa `vi-VN` và `en-US`.
- Placeholder count/type validation.
- Pluralization strategy.
- Corrupt JSON and missing-resource behavior.
- Persistence của lựa chọn ngôn ngữ.
- Locale-aware date/time/unit/page-range formatting.
- Quy tắc layout cho nhãn dài và toolbar hẹp.
- Export/startup errors cũng phải localize.
- Pseudolocalization test để phát hiện clipping.

`GetString` hiện gọi `string.Format` trực tiếp; format string lỗi có thể ném exception. Contract phải yêu cầu safe formatting và telemetry/log cục bộ phù hợp.

### 17. Phase 14 Statistics vẫn chỉ là outline

Cần đưa đầy đủ roadmap vào architecture:

- Dataset schema cho raw, discrete, continuous, grouped và multi-series data.
- Missing/invalid cell policy.
- Frequency là integer count hay real weight; nếu hỗ trợ cả hai phải tách type.
- Relative-frequency sum validation và tolerance.
- Ordered, non-overlapping class intervals.
- Count, relative, cumulative count, cumulative relative và percentage.
- Data/Table/Chart/Summary UX.
- Chart eligibility rules.
- Box plot, cumulative curve, frequency polygon, scatter plot.
- Regression families, model selection, residuals, diagnostics và assumptions.
- Confidence intervals, hypothesis tests và distributions.
- Linked notebook outputs, detach/manual edit, undo, persistence và export.
- Migration/replacement của Phase 7 statistics prototype.

Phần CAS cũng cần timeout/cancellation, unsupported-result model, assumptions/domain object, structured input/output và insert-to-note contract.

### 18. Phase 15 personalization model chưa đủ để triển khai

Tài liệu nhắc `ProjectPersonalization` nhưng không định nghĩa class. Còn thiếu:

- Project default và inheritance/override precedence.
- Position, scale, repeat/tile spacing, tint/blend và anchor.
- Apply scope: current page, selected pages, whole note, project default.
- Missing/corrupt/unsupported asset fallback.
- Schema version và migration.
- Preview transaction, undo/redo và cancel semantics.
- Reset current override so với reset entire note/project.
- Print preview and export color-space behavior.
- Validated image formats, decode limits và decompression-bomb protection.
- Page borders, ornaments, stickers và reusable paper templates từ roadmap.
- Package-size/performance acceptance tests.

Pointer customization đã được chuyển đúng về `UiPreferences`, nhưng architecture vẫn cần mô tả cursor size/contrast/theme, fallback và recognizability của tool cursor.

### 19. Phase 16 calculator mới mô tả phần vỏ và một phần numeric core

Các phần còn thiếu so với roadmap:

- Rounding mode, significant digits, overflow, underflow, NaN/domain/divide-by-zero policy.
- Degree/radian/grad state.
- Scientific/engineering notation.
- Complex, Base-N, Matrix, Vector, Statistics, Distribution, Table và Equation/Polynomial modes.
- Numerical solve/differentiate/integrate convergence contract.
- Constants, units, DMS, combinatorics, random and memory operations.
- Editable history, replay/correct/duplicate/clear.
- Persistence scope: user or project.
- Complete compatibility matrix, not only four UI rows.
- State retained/dropped when switching profile.
- Physical keyboard mapping and accessibility.
- Profile-parity regression vectors.

`decimal` không đủ làm generic backend cho transcendental/high-precision operations. `HighPrecisionFloat` đang là tên placeholder; cần chọn representation/library hoặc định nghĩa interface, precision context và deterministic rounding.

Dạng `(a + b√c) / d` cũng không đủ biểu diễn mọi exact result mà roadmap hứa hẹn. Cần giới hạn capability rõ ràng hoặc dùng symbolic expression tree chuẩn hóa.

### 20. AI future contract vẫn thiếu các ranh giới an toàn

Đã có command ID, revision, dry-run và composite undo. Vẫn thiếu:

- `CommandResult<T>` và structured error codes.
- Capability discovery/version negotiation.
- Per-command preconditions ngoài document revision.
- Cancellation/timeout semantics.
- Composite command schema và partial-failure prohibition.
- Durable audit/provenance record.
- Permission scopes cho destructive/file/network actions.
- Placement policy và collision handling.
- Grounding contract cho current project/note/page/selection.
- Provider interface, privacy consent, redaction và retention disclosure.
- Malformed model output handling.

Idempotency store chỉ trong session không chống duplicate sau crash/restart. Cần quy định store sống bao lâu và gắn với document transaction ledger hay chỉ request session.

Dry-run trên “bản sao trang” không đủ cho command tác động nhiều trang, project, folder hoặc shared dependency graph. Preview phải chạy trên transactional document/project snapshot đúng scope.

---

## P2 — Mâu thuẫn và chi tiết kỹ thuật cần chốt

### 21. `GraphWorkspaceEntity`, `ParameterEntity` và `AnalysisEntity` chưa có ownership rõ ràng

Cần thêm ít nhất:

- `PageId` hoặc placement owner cho workspace/widget.
- `WorkspaceId` cho parameter và analysis nếu chúng không phải global entity.
- Style/visibility/lock fields ở model đích tương ứng.
- Serialization discriminator + schema version.
- Quy tắc một parameter được share giữa nhiều graph hay chỉ thuộc một workspace.
- Quy tắc xóa workspace cascade/restrict đối với curve, parameter và analysis.

### 22. Dependency graph được tuyên bố là DAG nhưng chưa có cycle algorithm

Function transformations có `SourceExpressionId` và `InnerExpressionId`; geometry cũng có nhiều dependency. Cần mô tả:

- Cycle detection tại command validation bằng DFS/topological insertion.
- Atomic rejection trước khi mutate document.
- Missing-parent state và UI feedback.
- Recompute ordering.
- Revision/cancellation và stale-result rejection.
- Cách giữ unknown forward-compatible entity mà không làm hỏng DAG.

### 23. Conic SVD cần acceptance tests và degeneracy policy

Hartley normalization là đúng hướng nhưng cần làm rõ:

- Hành vi khi `d_rms` gần 0.
- Relative threshold được hiệu chỉnh từ test data, không hard-code không giải thích.
- 5x6 SVD trả nullspace vector như thế nào với library được chọn.
- Tolerance cho “4 điểm thẳng hàng”.
- Duplicate/near-duplicate points.
- Denormalization và coefficient sign normalization để kết quả deterministic.
- Test invariance khi translate/scale/rotate cùng một point set.

### 24. High Contrast mapping và test vẫn chưa đủ

Nên bổ sung `SystemColors.HighlightTextBrushKey`, disabled text/border resources và visible-focus resource. `SurfaceBorderBrush` ánh xạ thẳng sang `WindowTextBrushKey` có thể tạo border quá mạnh nhưng vẫn không đảm bảo mọi state dễ đọc.

Cần automated contrast/state tests cho normal, hover, pressed, disabled, selected, focus và validation error; đồng thời có manual Windows High Contrast matrix.

### 25. Performance target đang chưa nhất quán

Phần tổng quan nói sustained 60 FPS và hỗ trợ màn hình 90/120/144 Hz, nhưng CI gate chỉ yêu cầu 58 FPS. Có thể chấp nhận 58 FPS như tolerance cho target 60 Hz, nhưng không thể dùng nó để tuyên bố “tương thích tối đa” với high-refresh.

Cần tách:

- 60 Hz minimum frame budget.
- High-refresh best-effort/adaptive frame pacing.
- Input latency budget.
- p95 frame time, không chỉ average FPS.
- Test workload, duration, warm-up và dropped-frame definition.

### 26. Pressure curve thiếu guard và calibration contract

Công thức chia cho `Pmax - Pmin` nhưng không nói xử lý khi thiết bị báo range bằng nhau, pressure unavailable hoặc giá trị ngoài range. Cần clamp input/output, fallback pressure, per-device calibration và test pointer-capture loss.

### 27. Updater cần failure and key lifecycle

Ngoài detached signature, cần:

- Key ID/version và key rotation path.
- Revoked key/update response.
- Network timeout/retry/cancellation.
- Atomic download and resume policy.
- Disk-full behavior.
- Installer failure/rollback.
- Stable/prerelease channel switching.
- Canonical JCS test vectors.
- Không chạy `/SILENT` nếu policy/UI cần hiển thị license/UAC; xác định rõ UX.

### 28. Canvas layers cần tách document content khỏi editor chrome

Layer 6 đang gộp live ink, selection chrome, floating UI và disambiguation popup. Các thành phần này có lifecycle/export/hit-test khác nhau. Nên quy định ít nhất hai presentation surfaces:

- Document overlay: live ink preview.
- Adorner/UI overlay: selection handles, floating bar, chooser; không bao giờ export.

Việc cùng gọi là Layer 6 dễ khiến implementation chụp nhầm UI chrome khi export canvas.

### 29. Asset limit không khớp code hiện tại và thiếu decode limit

Architecture đặt 5 MB/4096×4096, còn `LocalNoteStore` hiện cho 50 MB mỗi asset và 500 MB tổng. Đây có thể là thay đổi chủ động nhưng phải ghi migration/compatibility:

- Existing asset > 5 MB có còn mở được không?
- Limit áp dụng lúc import mới hay cả lúc load?
- Có downsample hay chỉ reject?
- Limit compressed bytes và decoded pixels riêng.
- Chống image decompression bomb.

Không được làm notebook cũ không mở được chỉ vì siết limit mới.

### 30. Prompt playbook chưa đủ để làm implementation handoff

Mỗi prompt hiện chỉ liệt kê vài đầu việc, trong khi title gọi đây là “trọn bộ prompt kỹ thuật”. Cần một template chung bắt buộc:

```text
Prerequisites / phase gates
Files and projects in scope
Existing implementation to preserve
Domain and serialization contract
Migration and backward compatibility
Threading/cancellation/stale results
Undo/redo transaction boundary
Failure and recovery behavior
Accessibility/localization
Unit/integration/UI tests
Performance budget
Definition of done
Explicit non-goals
```

Prompt của mỗi phase phải yêu cầu đọc toàn bộ section tương ứng và roadmap, không được xem bullet prompt là nguồn sự thật duy nhất.

---

## P3 — Chất lượng tài liệu và tính trung thực trạng thái

### 31. Phần mở đầu vẫn overclaim

Dòng phiên bản ghi “Hoàn thiện toàn diện sau rà soát vòng 2”; phần mục đích nói đã “bổ sung đầy đủ” và giúp triển khai “không gặp lỗi biên dịch hay mơ hồ logic”. Các phát biểu này không đúng với snippet transaction, graph mapping và các phase còn thiếu.

Đề nghị dùng:

> Phiên bản kiến trúc 2.3-draft. Tài liệu đang được rà soát theo roadmap; chỉ section vượt qua schema, migration và acceptance review mới được dùng làm implementation contract.

### 32. Cần phân biệt `Current`, `Target` và `Deferred`

Mỗi phase nên có bảng:

| Trạng thái | Ý nghĩa |
|---|---|
| Current | Đã tồn tại trong repo và phải bảo toàn. |
| Target | Phải triển khai trong phase này. |
| Deferred | Không thuộc phase, không được triển khai ngầm. |

Hiện tài liệu trộn code đang tồn tại, target architecture và ví dụ tương lai. Điều này dễ khiến Codex viết lại phần đã có hoặc coi target là đã triển khai.

### 33. Cần source-of-truth hierarchy

Đề nghị chốt thứ tự ưu tiên khi tài liệu mâu thuẫn:

1. Domain/storage invariants và migration tests.
2. `IMPLEMENTATION_ROADMAP.md` cho phase scope và exit condition.
3. `ARCHITECTURE_PHASE_9_PLUS.md` cho thiết kế triển khai.
4. Prompt playbook chỉ là entrypoint, không thay thế architecture.

Mọi thay đổi scope phải cập nhật roadmap và architecture trong cùng commit.

---

## Thứ tự sửa đề xuất cho v2.3

1. Sửa toàn bộ escape corruption và bỏ overclaim.
2. Sửa SQLite snippet để compile; viết schema `Notes_v3_temp` đầy đủ và conflict matrix.
3. Thiết kế lại unified graph target model rồi viết migration mapping field-by-field từ model thật.
4. Sửa tolerance theo đúng thứ nguyên và thêm numerical test matrix.
5. Khôi phục đầy đủ scope Phase 9–16 từ roadmap; đánh dấu Current/Target/Deferred.
6. Hoàn thiện Library command/search/reconciliation contracts.
7. Hoàn thiện personalization, statistics, calculator và AI contracts.
8. Đồng bộ backup/asset conventions với code và có compatibility policy.
9. Viết acceptance matrix cho từng phase.
10. Cuối cùng mới cập nhật prompt playbook từ các contract đã duyệt.

## Tiêu chí chấp nhận v2.3

Tài liệu chỉ nên được duyệt khi:

- Không còn tab/escape LaTeX hỏng.
- Tất cả C# và SQL snippet quan trọng compile/chạy được trong test fixture.
- Migration schema 0 -> v3 chạy trên bản sao database thực và rollback an toàn khi fault injection.
- Graph migration round-trip không mất bất kỳ field/reference nào của model hiện tại.
- Numerical tolerance có đơn vị rõ ràng và test qua zoom, DPI, anisotropic viewport và coordinate scale.
- Mỗi phase bao phủ đầy đủ scope và exit condition của roadmap hoặc ghi rõ lý do deferred.
- Storage reconciliation có conflict matrix, tombstone, backup, hash, provenance và concurrency contract.
- Library có CRUD command contract và search-index strategy.
- Personalization có inheritance, scope, undo, fallback, migration và export contract.
- Statistics có dataset/table/chart/inference contract đầy đủ.
- Calculator có mode/profile/numeric/error/state/test contract đầy đủ.
- AI có typed result, capability, permission, timeout, audit, privacy và atomic execution contract.
- Prompt playbook dẫn tới section đã duyệt và mang theo migration, failure cases, tests cùng Definition of Done.
