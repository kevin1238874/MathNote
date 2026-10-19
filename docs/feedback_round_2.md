# Feedback vòng 2 cho tài liệu kiến trúc Phase 9–16+

Ngày rà soát: 18/10/2026
Phiên bản được rà soát: `ARCHITECTURE_PHASE_9_PLUS.md` v2.1
Phạm vi: Các vấn đề còn lại sau khi tài liệu đã tích hợp 26 mục feedback vòng 1

## Kết luận

Phiên bản 2.1 đã xử lý tốt phần lớn feedback vòng 1, đặc biệt ở các phần:

- Dependency map từ Phase 8.
- WPF background computation và UI-thread rendering.
- High Contrast trong theme service.
- Benchmark methodology.
- Chữ ký updater và chống downgrade.
- Multi-strategy intersection.
- Conic bằng nullspace SVD/QR.
- SQLite `RESTRICT`, composite foreign key và migration từ schema 0.
- Startup reconciliation.
- Runtime localization binding.
- CAS domain restrictions.
- Canvas layering và asset limits cho personalization.
- Giới hạn calculator input ở structured expression.
- AI command revision, dry-run và composite transaction.
- Definition of Done theo đúng phạm vi.

Tuy nhiên, tài liệu vẫn chưa nên dùng nguyên trạng để triển khai Phase 11, Phase 12 và Phase 15.
Các vấn đề dưới đây là phần cần sửa trong vòng 2.

## P0 — Lỗi có thể làm code không compile, mất dữ liệu hoặc cho kết quả sai

### 1. `IDocumentCommand` và các record mẫu không compile

Interface yêu cầu:

```csharp
string CommandName { get; }
```

Nhưng `AddPointCommand` và `ConstructConicCommand` không có property này.

Đề nghị chọn một trong hai cách:

```csharp
public sealed record AddPointCommand(...) : IDocumentCommand
{
    public string CommandName => "geometry.add-point";
}
```

Hoặc bỏ `CommandName` khỏi interface và dùng discriminator/versioned serializer do registry quản lý.
Nếu giữ `CommandName`, tên phải ổn định, không phụ thuộc localization và có uniqueness test.

### 2. Công thức scale-relative tolerance sai đơn vị

Công thức hiện tại:

```text
Tolerance = max(10^-9, PixelResolution / (100 × ZoomFactor))
```

Với viewport rộng 1920 px và zoom 1, tolerance thành `19.2`, lớn hơn nhiều kích thước hình học thông
thường. `PixelResolution` là pixel còn solver làm việc bằng world units nên công thức không đồng
nhất thứ nguyên.

Đề nghị tách ba tolerance:

```text
unitsPerPixelX = (XMax - XMin) / viewportWidthPixels
unitsPerPixelY = (YMax - YMin) / viewportHeightPixels

hitToleranceWorld   = max(absoluteFloor, 6 × max(unitsPerPixelX, unitsPerPixelY))
rootToleranceWorld  = max(absoluteFloor, 0.25 × unitsPerPixelX)
dedupeToleranceWorld = max(rootToleranceWorld × 4, relativeScaleTolerance)
```

Solver tolerance không nên thay đổi chỉ vì DPI nếu world viewport không đổi. Cần test ở nhiều mức
zoom, DPI và scale tọa độ.

### 3. Migration `GraphWidget -> CurveEntity` không phản ánh model thật

`GraphWidget` hiện không có một property `Expression` đơn lẻ. Nó chứa:

- `List<GraphExpression> Expressions`.
- `List<GraphSlider> Sliders`.
- `List<GraphAnalysisObject> Analysis`.
- Viewport `XMin/XMax/YMin/YMax`.
- Grid, axes, widget bounds, visibility và lock state.

Nếu đổi một `GraphWidget` thành một `CurveEntity` như mapping hiện tại, dữ liệu graph sẽ bị mất.

Đề nghị dùng mô hình:

```text
GraphWidget -> GraphWorkspaceEntity / GraphViewportEntity
GraphExpression -> CurveEntity
GraphSlider -> ParameterEntity
GraphAnalysisObject -> AnalysisEntity
```

Migration phải:

1. Giữ nguyên `GraphWidget.Id` cho workspace container.
2. Giữ nguyên ID từng expression, slider và analysis object.
3. Remap `SourceExpressionId`, `InnerExpressionId`, `FirstExpressionId`, `SecondExpressionId`.
4. Bảo toàn viewport, graph position/size, axes/grid, visibility và lock.
5. Kiểm tra dangling reference và dependency cycle trước commit.
6. Có fixture cho graph nhiều hàm, transformation, slider, intersection và variation table.

### 4. Asset key của watermark không tương thích `LocalNoteStore`

Tài liệu đang lưu:

```text
Assets/watermark_{sha256}.png
```

Storage hiện tại:

- Chỉ đọc ZIP entry bắt đầu bằng `assets/` chữ thường.
- `IsSafeAssetKey` cấm `/` và `\` trong asset key.
- Khi ghi package, store tự thêm prefix `assets/`.

Domain model chỉ nên lưu key:

```text
watermark_{sha256}.png
```

ZIP writer sẽ tạo:

```text
assets/watermark_{sha256}.png
```

Đổi `AssetRelativePath` thành `AssetKey` để tránh nhầm path vật lý với logical key.

### 5. Watermark nằm dưới PDF nên có thể bị che hoàn toàn

Layering hiện đặt PDF ở tầng 2 và watermark/header/footer ở tầng 1. Một trang PDF nền trắng đục sẽ
che toàn bộ watermark.

Đề nghị tách background và overlay:

```text
Layer 0: Paper surface and ruling
Layer 1: Optional background image
Layer 2: Imported PDF page
Layer 3: Watermark, header, footer and non-interactive page decoration
Layer 4: Mathematical objects and notebook widgets
Layer 5: Committed ink
Layer 6: Live ink, selection chrome, contextual UI and disambiguation popup
```

Layer 0–3 phải `IsHitTestVisible=false`. `IncludeInExport` quyết định Layer 3 có đi vào export/print,
không ảnh hưởng việc hiển thị trên editor.

## P1 — Lỗ hổng kiến trúc lớn

### 6. `MathNote.Domain` không được phụ thuộc `System.Windows.Rect`

`IMathEntity.BoundingBox` đang dùng `Rect`. Nếu đây là `System.Windows.Rect`, Domain sẽ phụ thuộc
WPF và không còn độc lập với presentation layer.

Đề nghị tạo type thuần domain:

```csharp
public readonly record struct BoundsD(double X, double Y, double Width, double Height);
```

Desktop chịu trách nhiệm chuyển `BoundsD` sang `System.Windows.Rect`.

### 7. Golden Section Search không đủ để tìm mọi nghiệm tiếp xúc

Golden Section Search giả định hàm mục tiêu đơn đỉnh trên khoảng tìm kiếm. `|f(x)-g(x)|` có thể có
nhiều cực tiểu trong cùng một khoảng và thuật toán có thể hội tụ vào cực tiểu không phải nghiệm.

Đề nghị:

1. Adaptive subdivision theo độ cong và derivative sign changes.
2. Tạo candidate intervals quanh stationary points của `h(x)=f(x)-g(x)`.
3. Tối ưu từng candidate interval riêng.
4. Chỉ chấp nhận nghiệm nếu residual và derivative/tangency conditions cùng đạt tolerance.
5. Deduplicate nghiệm theo world-scale tolerance.

Không gọi hệ Cramér cho line-line là “ổn định”. Với đường gần song song phải dùng determinant đã
normalize và condition/tolerance check.

### 8. SVD conic phải normalize dữ liệu trước khi kiểm tra condition

Ngưỡng tuyệt đối `sigma5 < 10^-12` phụ thuộc scale tọa độ. Năm điểm quanh `10^6` và năm điểm quanh
`10^-3` sẽ có condition behavior khác nhau dù hình dạng giống nhau.

Đề nghị dùng Hartley-style normalization:

1. Dịch centroid về gốc.
2. Scale để khoảng cách RMS tới gốc bằng `sqrt(2)`.
3. Chạy SVD trên normalized design matrix.
4. Denormalize conic matrix.
5. Dùng relative singular-value threshold theo `sigma1`, không chỉ ngưỡng tuyệt đối.

### 9. Phase 12 schema và reconciliation chưa khép kín

Các thiếu sót hiện tại:

- Schema không có cột/trạng thái `MissingPackage` dù reconciliation yêu cầu đánh dấu trạng thái này.
- Migration không tạo `Unfiled / Recovered Notes` nhưng recovery lại tham chiếu tới nó.
- Chưa quy định xử lý khi DB và package có cùng ID nhưng `ContentRevision` khác nhau.
- Chưa quy định package hash, last-known-good revision hoặc recovery provenance.
- Chưa có tombstone để phân biệt “người dùng đã xóa” với “metadata bị mất do crash”. Không có
  tombstone, startup scan có thể phục hồi lại note mà người dùng vừa xóa có chủ ý.
- `Notes_v3_temp` cần được tạo bằng schema chính xác giống bảng đích; tài liệu hiện chỉ đưa schema
  `Notes_v3` và pseudocode dùng tên khác.

Đề nghị bổ sung:

```text
StorageState: Healthy | MissingPackage | Recovered | Quarantined
PackageHash
ContentRevision
LastIndexedUtc
RecoverySource
```

Phải xác định quy tắc thắng khi DB/package/backup có revision khác nhau và không được tự ghi đè bản
có revision cao hơn.

### 10. Thứ tự `PRAGMA foreign_keys` và transaction phải chính xác

Trong SQLite, thay đổi `PRAGMA foreign_keys` bên trong một transaction đang hoạt động không có tác
dụng. Tài liệu phải ghi rõ:

```text
Open connection
PRAGMA foreign_keys = OFF
BEGIN IMMEDIATE
... migrate and validate ...
COMMIT
PRAGMA foreign_keys = ON
PRAGMA foreign_key_check
```

Trong `finally`, phải đảm bảo connection không được đưa lại vào pool ở trạng thái foreign key off.
Tốt hơn là dùng connection migration riêng và mọi connection bình thường luôn bật foreign key ngay
sau `Open()`.

### 11. Phase 12 bị mất toàn bộ Library UX và command contract

Phiên bản trước có Library Hub; v2.1 hiện dừng ở reconciliation rồi chuyển thẳng sang Phase 13.
Roadmap yêu cầu nhưng architecture chưa mô tả:

- Project navigation và project search.
- Note grid/list, thumbnail và sorting.
- Root notes và folder notes.
- Create/rename/duplicate/move/copy/delete project, folder và note.
- Lựa chọn khi xóa project/folder.
- Search title, indexed text và LaTeX.
- Back navigation từ editor về đúng project/folder.
- Command/service interfaces và transaction boundaries.
- FTS schema hoặc search index strategy.

Cần đưa phần này trở lại architecture; nếu không Phase 12 chỉ là storage migration chứ chưa phải
tính năng project library.

### 12. Phase 15 domain model vẫn chưa đủ

Tài liệu nói có `PagePersonalizationOverride` nhưng không định nghĩa class. Ngoài ra còn thiếu:

- `ProjectPersonalization` hoặc template cấp project như roadmap yêu cầu.
- Background image riêng, không gộp với watermark.
- Position, scale, tint, tile spacing, repeat và lock.
- Apply scope: current page, selected pages, note, project default.
- Missing-asset fallback.
- Schema version và migration.
- Undo command và preview transaction.
- Reset-to-default semantics.
- Print preview contract.

`PreferredCursor` không nên nằm trong `NotePersonalization`; cursor là user preference và nên lưu
trong `UiPreferences`. Mở một note không nên âm thầm thay con trỏ toàn ứng dụng, trừ khi tính năng
“per-note cursor” được yêu cầu rõ ràng.

### 13. High Contrast phải dùng màu hệ thống

Hard-code nền đen, chữ trắng và cyan không tôn trọng bảng màu High Contrast do người dùng tự chọn
trong Windows.

Đề nghị `HighContrastTheme.xaml` tham chiếu dynamic system brushes như:

- `SystemColors.WindowBrushKey`.
- `SystemColors.WindowTextBrushKey`.
- `SystemColors.HighlightBrushKey`.
- `SystemColors.HighlightTextBrushKey`.

WCAG AA phải được kiểm tra bằng automated contrast test; không chỉ gắn nhãn “WCAG AA”.

### 14. Màu giấy phải tách khỏi app theme

`PaperSurfaceBrush` chuyển sang tối trong Dark/High Contrast có thể thay đổi nội dung note, độ tương
phản ink và kết quả export. Theme của app chrome không được tự thay đổi paper appearance.

Đề nghị:

- `AppPaperPreviewBrush`: chỉ dùng ở editor nếu người dùng bật dark canvas preview.
- `DocumentPaperColor`: nằm trong document/page model.
- Export/print luôn dùng explicit document paper color.
- Ink contrast warning không tự ý đổi màu ink đã lưu.

### 15. Manifest signature cần bỏ self-reference

Tài liệu vừa mô tả detached signature vừa đặt `manifestSignature` bên trong JSON được canonicalize.
Nếu ký toàn bộ JSON bao gồm chính signature thì quy trình tự tham chiếu.

Chọn một cơ chế duy nhất:

**Khuyến nghị:**

```text
version.json      = canonical JCS payload, không có signature field
version.json.sig  = Base64 Ed25519 signature của toàn bộ byte version.json canonical
```

Hoặc dùng envelope `{ payload, signature }`, nhưng chỉ canonicalize và ký `payload`.

SemVer comparison phải hỗ trợ prerelease/build metadata đúng chuẩn, không so sánh chuỗi hoặc dùng
`System.Version` trực tiếp.

## P2 — Chưa đủ chi tiết để đạt exit condition

### 16. Runtime localization cần quy tắc thông báo indexer thay đổi

Binding tới `this[key]` chỉ cập nhật nếu `LocalizationManager` phát `PropertyChanged` đúng tên:

```csharp
PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
```

Hoặc phát `null`/`string.Empty` để refresh toàn bộ binding. Cần ghi rõ:

- Missing-key fallback.
- Resource parity test giữa `vi-VN` và `en-US`.
- Placeholder/format-argument validation.
- Pluralization strategy.
- Không crash khi resource lỗi hoặc thiếu.

### 17. Statistics mới chỉ định nghĩa một phần convention

Cần bổ sung:

- Missing-value policy.
- Tần số bắt buộc nguyên không âm hay có hỗ trợ weight thực.
- Kiểm tra tổng relative frequency.
- Class intervals không overlap và có thứ tự.
- Cumulative frequency/percentage.
- Quy tắc bin cuối có bao gồm right endpoint hay không.
- Multi-series dataset schema.
- Confidence intervals và hypothesis tests.
- Model selection và diagnostic cho regression.
- QR/SVD least squares thay vì normal equations khi dữ liệu ill-conditioned.
- UI Data/Table/Chart/Summary và linked notebook output.

### 18. Calculator chưa có numeric architecture và profile mapping

Cần định nghĩa:

- Exact number representation: integer, rational, radical, symbolic pi.
- Decimal type/precision và rounding policy.
- Overflow/underflow/domain errors.
- Angle-mode state.
- Memory/history persistence.
- State machine cho Shift/Alpha/Menu.
- Capability matrix cụ thể giữa `580-style` và `880-style`.
- Khi đổi profile, state nào được giữ và state nào bị loại bỏ.

Nếu thiếu các phần này, UI có thể giống calculator nhưng kết quả và key workflow không ổn định.

### 19. AI command contract vẫn thiếu execution semantics

Đã có `CommandId`, schema và revision nhưng còn thiếu:

- Idempotency store: nhận lại cùng `CommandId` không được thực thi hai lần.
- Structured command result/error.
- Capability version negotiation.
- Preconditions cụ thể.
- Cancellation và timeout.
- Composite command schema.
- Audit/provenance record.
- Permission boundary cho destructive commands.

`ExpectedDocumentRevision` nên dùng `long` hoặc revision token thay vì `int`.

### 20. Prompt playbook chưa mang đầy đủ migration và test contract

Các prompt đã phủ đủ phase hơn vòng 1, nhưng nhiều prompt vẫn quá ngắn so với phần kiến trúc:

- Prompt Phase 11 không yêu cầu object migration mapping.
- Prompt Phase 12 không yêu cầu tombstone/conflict resolution.
- Prompt Phase 15 không yêu cầu page/project scope, undo và fallback.
- Prompt Phase 16 không yêu cầu numeric architecture/profile matrix.
- Không có prompt Phase 8 dù mọi phase sau phụ thuộc Phase 8.

Mỗi prompt nên liên kết tới mục kiến trúc tương ứng và yêu cầu đọc toàn mục trước khi sửa code,
không copy một danh sách ngắn rồi xem là đầy đủ.

## P3 — Sai khác với repo hiện tại

### 21. Tên file UI settings không khớp

Tài liệu dùng:

```text
%LOCALAPPDATA%\MathNote\settings.json
```

Implementation Phase 9 hiện dùng:

```text
%LOCALAPPDATA%\MathNote\ui-settings.json
```

Chọn một tên chính thức. Nếu đổi tên phải có fallback migration và không làm mất preferences hiện
tại.

### 22. Tên và vị trí backup không khớp code hiện tại

Tài liệu nói `.mathnote.bak`, trong khi code hiện lưu ba package backup đầy đủ trong thư mục
`Backups/` với timestamp và GUID.

Nên mô tả đúng cơ chế hiện tại hoặc chủ động thiết kế migration; không nên dùng hai convention song
song.

### 23. Tên Phase 8 và Phase AI chưa nhất quán

- Roadmap gọi Phase 8 là Architecture & Performance, nhưng tài liệu dùng “Polish, Multi-Page,
  Robust Storage & Packaging”.
- Dependency map gọi AI Planner là Phase 11.2, trong khi mục lục và roadmap đặt AI ở hướng phát
  triển sau Phase 16.

Phải thống nhất tên và số phase để tránh tạo issue/commit sai milestone.

### 24. Tài liệu đang tuyên bố quá sớm rằng đã “bổ sung đầy đủ”

Phần mở đầu nói đã bổ sung đầy đủ model, thuật toán và migration contract, nhưng các thiếu sót ở
Graph migration, Library UX, Phase 15 và calculator vẫn còn đáng kể.

Đề nghị đổi câu này thành:

> Tài liệu là kiến trúc mục tiêu đang được hoàn thiện theo từng phase; mỗi phase chỉ được dùng làm
> implementation contract sau khi phần schema, migration và acceptance tests của phase đó được
> duyệt.

## Thứ tự sửa vòng 2 đề xuất

1. Sửa command code, tolerance formula và GraphWidget migration.
2. Sửa watermark asset key và layer order với PDF.
3. Hoàn thiện schema/reconciliation và đưa Library UX trở lại Phase 12.
4. Hoàn thiện Phase 15 model, scope, undo, export và fallback.
5. Tách WPF types khỏi Domain; normalize SVD và hoàn thiện intersection solver.
6. Chốt updater manifest format và High Contrast system colors.
7. Bổ sung statistics, calculator và AI execution contracts.
8. Đồng bộ prompt playbook, tên phase, settings và backup với repo hiện tại.

## Tiêu chí hoàn tất vòng 2

Tài liệu v2.2 chỉ nên được xem là hoàn tất feedback vòng 2 khi:

- Tất cả code snippet có thể compile về mặt interface/type contract.
- Mọi công thức numerical đều đồng nhất đơn vị và có test case cụ thể.
- Graph migration bảo toàn toàn bộ expressions, sliders, analysis và viewport.
- Schema Phase 12 khép kín cả migration, recovery, conflict, tombstone và Library UX.
- Phase 15 có background/watermark tách biệt, đúng asset key và đúng layer với PDF.
- Domain không tham chiếu type WPF.
- Updater chỉ có một signature format không tự tham chiếu.
- Settings, backup và phase naming khớp với repo/roadmap.
- Prompt của mỗi phase bao gồm migration, failure cases và acceptance tests tương ứng.
