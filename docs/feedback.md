# Feedback cho tài liệu kiến trúc Phase 9–16+

Ngày rà soát: 18/10/2026
Tài liệu được rà soát: `docs/ARCHITECTURE_PHASE_9_PLUS.md`
Tài liệu đối chiếu: `docs/IMPLEMENTATION_ROADMAP.md` và mã nguồn MathNote hiện tại

## Kết luận chung

Tài liệu hiện dùng tốt như một bản định hướng sản phẩm, nhưng chưa đạt mức **code-level
architectural blueprint không mơ hồ** như phần mở đầu tuyên bố. Phase 9 có thể dùng làm định hướng
triển khai, nhưng từ Phase 11 trở đi còn thiếu migration, failure model, command contract, test
contract và nhiều chi tiết toán học quan trọng.

Không nên triển khai nguyên trạng phần schema Phase 12 hoặc thuật toán conic Phase 11.1. Roadmap
hiện tại nên được xem là nguồn yêu cầu chính cho đến khi các vấn đề dưới đây được giải quyết.

## P0 — Cần sửa trước khi dùng để triển khai

### 1. Thuật toán conic qua năm điểm chưa đúng

Tài liệu mô tả hệ thuần nhất năm ẩn rồi dùng Cramer để tìm sáu hệ số `A, B, C, D, E, F`.

Vấn đề:

- Phương trình có sáu hệ số và chỉ xác định đến một hệ số tỷ lệ.
- Cố định tùy ý một hệ số rồi dùng Cramer sẽ thất bại khi hệ số được chọn bằng 0.
- Điều kiện “không có bốn điểm thẳng hàng” vẫn cho phép ba điểm thẳng hàng và tạo conic suy biến.

Đề nghị:

- Lập ma trận thiết kế `5×6` và tìm nullspace bằng QR/SVD.
- Kiểm tra rank, condition number và chuẩn hóa vector hệ số.
- Phân biệt rõ conic hợp lệ, không duy nhất, suy biến và dữ liệu gần suy biến.
- Nếu yêu cầu conic không suy biến, dùng điều kiện hình học phù hợp và báo lỗi rõ ràng.

### 2. Phân loại conic chỉ bằng `B² - 4AC` là chưa đủ

Biệt thức này không phân biệt được ellipse thật, ellipse rỗng, một điểm, cặp đường thẳng hoặc các
conic suy biến khác.

Đề nghị bổ sung:

- Ma trận conic đối xứng `3×3`.
- Determinant, rank và kiểm tra nghiệm thực.
- Điều kiện riêng để nhận dạng đường tròn (`A=C`, `B=0` sau chuẩn hóa).
- Test cho point conic, empty conic, parallel lines, intersecting lines và repeated line.

### 3. Schema Phase 12 có thể làm note biến mất khỏi thư viện

`Projects -> Notes_v3` đang dùng `ON DELETE CASCADE`, trong khi roadmap yêu cầu xóa project phải
cho người dùng chọn chuyển note hoặc xóa note.

Xóa cascade có thể xóa metadata và để lại package `.mathnote` mồ côi, khiến note không còn xuất
hiện trong thư viện dù file vẫn còn trên đĩa.

Đề nghị:

- Dùng `ON DELETE RESTRICT` cho quan hệ sở hữu có dữ liệu người dùng.
- Thực hiện Move/Delete bằng application service và transaction có lựa chọn rõ ràng.
- Có recovery scan để phát hiện package không còn metadata.
- Kiểm thử crash tại từng bước của thao tác chuyển/xóa project.

### 4. Schema không đảm bảo folder và note thuộc cùng project

Hai foreign key độc lập vẫn cho phép note thuộc Project A nhưng trỏ tới folder thuộc Project B.

Đề nghị:

- Dùng composite foreign key `(FolderId, ProjectId)` trỏ tới `(Id, ProjectId)` của `Folders`, hoặc
  trigger tương đương.
- Khi chuyển note giữa project, phải cập nhật `ProjectId` và `FolderId` trong cùng transaction.
- Thêm integrity test cho mọi tổ hợp move root/folder/project.

### 5. Migration Phase 12 không khớp kho dữ liệu hiện tại

Tài liệu giả định `v2 -> v3`, nhưng database hiện tại chưa đặt `PRAGMA user_version`, nên giá trị
khởi đầu thực tế là `0`. Tài liệu tạo `Notes_v3`, trong khi code hiện vẫn truy vấn bảng `Notes` và
không có bước rename/swap.

Đề nghị:

- Định nghĩa migration từ schema `0` hiện tại.
- Thực hiện migration trong transaction: tạo bảng mới, copy, validate count/checksum, swap tên,
  tạo index rồi mới tăng `user_version`.
- Migration phải idempotent và có fixture cho database cũ thật.
- `PRAGMA foreign_keys = ON` phải được bật trên **mọi connection**, không chỉ connection migration.

### 6. Chưa có consistency protocol giữa SQLite và file `.mathnote`

Nội dung note nằm trong package, metadata nằm trong SQLite; hai kho này không thể tham gia cùng một
SQLite transaction. Crash sau khi thay file nhưng trước khi upsert database sẽ tạo note không được
lập chỉ mục.

Đề nghị:

- Định nghĩa journal/reconciliation protocol.
- Khi khởi động, quét package và đối chiếu metadata theo ID/revision.
- Ghi revision hoặc content hash vào index.
- Mọi recovery phải giữ nguyên package gốc và báo rõ cho người dùng.

### 7. Updater chưa có thiết kế xác thực chữ ký hoàn chỉnh

Tài liệu nói `version.json` được ký nhưng JSON mẫu không có signature, key ID, thuật toán hoặc quy
tắc canonicalization. SHA-256 chỉ kiểm tra installer khớp manifest; nó không chứng minh manifest
đến từ MathNote.

Đề nghị:

- Dùng detached signature hoặc envelope signature với public key được pin trong app.
- Xác định canonical JSON, thuật toán và key rotation.
- Chống downgrade/replay bằng version monotonic và release channel.
- Kiểm tra cả hash lẫn Authenticode của installer trước khi chạy.
- Tải vào file tạm, giới hạn kích thước, xử lý cancellation và không chạy installer nếu bất kỳ bước
  xác thực nào thất bại.

## P1 — Rủi ro kiến trúc và toán học lớn

### 8. Tài liệu bỏ Phase 8 nhưng lại phụ thuộc trực tiếp vào Phase 8

Các phase sau giả định đã có page virtualization, command/delta undo, schema migration, dependency
graph và incremental recomputation. Trong repo hiện tại, undo vẫn chủ yếu là snapshot toàn tài liệu.

Đề nghị:

- Đưa Phase 8 vào dependency map chính thức.
- Không bắt đầu migration hợp nhất Phase 11 trước khi có schema version và migration pipeline.
- Không mở rộng thêm subsystem lớn trước khi có command transaction và boundary testable.

### 9. “Rendering đa luồng độc lập UI thread” không chính xác với WPF

Phần lớn WPF `DependencyObject` có thread affinity. Có thể chạy parse, tính toán, sampling,
rasterization và chuẩn bị immutable data ở background thread, nhưng việc tạo/cập nhật visual phải
quay về Dispatcher.

Đề nghị viết lại thành pipeline:

1. Capture immutable revision.
2. Compute ở background thread có cancellation.
3. Reject stale result.
4. Apply visual diff trên UI thread.

### 10. Giải giao điểm bằng Brent-Dekker chưa đủ

Brent cần khoảng đổi dấu. Nó bỏ sót nghiệm tiếp xúc bội chẵn và có thể báo nghiệm giả qua tiệm cận,
ví dụ `1/(x-2)` đổi dấu quanh `x=2` nhưng không có nghiệm.

Đề nghị:

- Tách domain thành các khoảng liên tục.
- Ưu tiên nghiệm giải tích cho line/circle/conic hỗ trợ được.
- Kết hợp sign-change bracketing, cực tiểu của `|f-g|`, derivative/tangency detection và root
  deduplication.
- Tolerance phải theo scale, không dùng một ngưỡng tuyệt đối cho mọi viewport.
- Không cam kết hội tụ `<10^-10` nếu chưa nêu assumptions.

### 11. Ví dụ CAS làm mất miền xác định

`sin(2x)/(2cos(x)) -> sin(x)` chỉ tương đương trên miền `cos(x) != 0`. Kết quả rút gọn không được
làm biểu thức xác định tại những điểm mà biểu thức gốc không xác định.

Đề nghị:

- Mọi symbolic result mang theo assumptions/domain restrictions.
- UI hiển thị điều kiện kèm kết quả.
- Equality test phải kiểm tra cả expression và domain.

### 12. Bảng biến thiên chưa xác định capability boundary

Tài liệu đang mô tả như thể mọi hàm đều có thể tự động phân tích chính xác.

Cần xác định:

- Grammar hàm được hỗ trợ.
- Symbolic-first hay numeric fallback.
- Cách xử lý hàm từng đoạn, trị tuyệt đối, căn, gián đoạn và tham số.
- Giới hạn số điểm tới hạn/khoảng phân tích.
- Khi nào trả kết quả “không chứng minh được” thay vì tạo bảng gần đúng.
- Error model và log hiển thị giữa màn hình như yêu cầu UX hiện tại.

### 13. Phase 11 chưa có migration plan cho object model hợp nhất

Class diagram `IMathEntity` chưa giải quyết:

- Chuyển `GeometryPoint`, `GeometryItem`, `GraphWidget`, analysis widget và các widget hiện tại.
- Giữ nguyên ID và dependency.
- Polymorphic serialization an toàn.
- Unknown entity/version fallback.
- Rollback khi migration hỏng.
- Copy/paste, undo, export và mở file cũ.

Đề nghị bổ sung mapping table cho từng loại object cũ và fixture migration trước khi sửa domain.

### 14. Locus đang lưu kết quả sampled thay vì ưu tiên định nghĩa

Nếu chỉ lưu spline đã RDP, locus sẽ mất khả năng tái tính chính xác khi đối tượng nguồn thay đổi và
có thể bị biến dạng tại cusp/discontinuity.

Đề nghị:

- Lưu driving object, dependency và parameter domain làm nguồn sự thật.
- Sampled polyline chỉ là cache có version/tolerance.
- RDP phải bảo vệ breakpoints, cusp và topology.

## P2 — Thiếu chi tiết để triển khai an toàn

### 15. Performance budget chưa đủ điều kiện làm CI gate

Các ngưỡng 800 ms, 180 MB, 450 MB và 58 FPS chưa quy định máy chuẩn, cold/warm start, DPI, GPU,
fixture, số lần chạy hoặc percentile. Kết quả GitHub Actions sẽ dao động và khó tái lập.

Đề nghị:

- Tách correctness CI khỏi hardware benchmark.
- Có benchmark profile/machine cụ thể.
- Đo median và p95 qua nhiều lần chạy.
- Dùng regression percentage so với baseline cùng máy, kèm giới hạn tuyệt đối hợp lý.

### 16. Runtime localization binding chưa hoàn chỉnh

`LocExtension.ProvideValue()` chưa chỉ ra nó trả về `Binding`, dynamic resource hay đối tượng có
`INotifyPropertyChanged`. Nếu chỉ trả chuỗi, control hiện có sẽ không cập nhật khi đổi ngôn ngữ.

Đề nghị:

- Chọn một cơ chế duy nhất: binding proxy/INPC hoặc ResourceDictionary runtime.
- Định nghĩa pluralization, fallback, missing-key telemetry cục bộ và resource completeness test.
- Không dùng mục tiêu “40 key mẫu” để đại diện cho yêu cầu dịch toàn bộ UI.

### 17. Phase 15 chưa phải kiến trúc triển khai

Phần Personalization còn thiếu:

- Model C# và scope project/note/page.
- Layer order giữa paper, PDF background, personalization, math objects và ink.
- `IsHitTestVisible=false` để background/decorations không chặn pen/select.
- Asset format, dimensions, byte limits, decompression limits và deduplication key.
- Undo command, schema migration và compatibility fallback.
- Preview, reset, missing-asset state, PDF/image export và print contract.
- Quy tắc opacity/contrast để watermark không làm mất khả năng đọc.

Roadmap Phase 15 hiện mô tả yêu cầu đầy đủ hơn phần kiến trúc này.

### 18. Calculator phụ thuộc một subsystem nhận dạng toán chưa được thiết kế

Yêu cầu quét chữ viết tay rồi gửi thẳng sang calculator cần math handwriting recognition, nhưng tài
liệu chưa xác định engine, offline/cloud, confidence, preview, correction flow hoặc privacy.

Đề nghị:

- Tách `MathRecognitionService` thành capability độc lập.
- Calculator chỉ nhận structured expression đã được người dùng xác nhận.
- Nếu chưa có recognition engine, giới hạn Phase 16 ở EquationWidget/LaTeX selection.

### 19. Statistics chưa quy định convention toán học

Cần bổ sung rõ:

- Sample variance hay population variance.
- Quy ước quartile/median.
- Class boundaries và khoảng mở/đóng.
- Missing value policy.
- Weight/frequency validation.
- Regression assumptions, singular design matrix và numerical precision.
- Exact definition của histogram density với unequal bins.

Nếu thiếu các quy ước này, hai implementation đúng theo hai sách khác nhau vẫn cho kết quả khác.

### 20. Command layer cho AI còn quá đơn giản

Các record command hiện chưa có:

- Schema version.
- Command ID/idempotency key.
- Expected document revision.
- Preconditions và capability version.
- Transaction/composite command.
- Dry-run/preview result.
- Structured error và rollback contract.

AI chỉ nên gọi cùng command services với UI, không thao tác trực tiếp domain collection.

## P3 — Mâu thuẫn và lỗi tài liệu

### 21. High Contrast được yêu cầu nhưng enum không có

Tài liệu yêu cầu `HighContrastTheme.xaml`, nhưng ví dụ `AppTheme` chỉ có `Light`, `Dark`, `System`.
Phải thêm `HighContrast` hoặc nói rõ High Contrast luôn do Windows override và không phải lựa chọn
độc lập. Implementation hiện tại đã hỗ trợ cả hai trường hợp.

### 22. Prompt playbook không bao phủ các phase đã tuyên bố

Hiện chỉ có prompt cho Phase 9, 12, 13 và 16. Thiếu Phase 10, 11, 11.1, 14 và 15. Prompt Phase 16
cũng chỉ yêu cầu một phần nhỏ hơn đặc tả chính.

Đề nghị:

- Không gọi đây là playbook hoàn chỉnh cho Phase 9–16 cho đến khi đủ prompt.
- Mỗi prompt phải dẫn schema, migration, test và exit criteria tương ứng.
- Prompt không được yêu cầu “code hoàn chỉnh” khi đặc tả nền vẫn còn mơ hồ.

### 23. Definition of Done áp dụng undo/redo sai phạm vi

Không phải mọi thao tác đều nên đi vào lịch sử tài liệu. Đổi theme, export file, cập nhật ứng dụng
hoặc thay kích thước cửa sổ không nên Ctrl+Z cùng với nội dung note.

Nên chia:

- Document commands: bắt buộc undo/redo.
- User preferences: lưu riêng, không thuộc note history.
- External/destructive operations: confirmation, backup/recovery thay vì document undo.

### 24. Các tuyên bố 120 Hz/60 FPS đang mâu thuẫn

“120Hz/60FPS” không phải một mục tiêu rõ ràng. Nếu mục tiêu là 60 FPS tối thiểu thì màn hình 120 Hz
vẫn chỉ hiển thị lặp frame; nếu mục tiêu là tận dụng refresh rate thì phải dùng frame pacing theo
monitor và đo dropped frames.

### 25. Phiên bản ngôn ngữ C# chưa nhất quán

Tài liệu ghi `.NET 10 (C# 13)`, trong khi project không pin `LangVersion`. Nên ghi `.NET 10` với
SDK language version mặc định hoặc pin rõ phiên bản ngôn ngữ trong toàn bộ `.csproj`.

### 26. “100% dữ liệu nằm trên thiết bị” mâu thuẫn với AI cloud tương lai

Phần đầu tuyên bố local sovereignty tuyệt đối; phần AI sau đó cho phép cloud provider nếu có consent.
Nên viết rõ:

- Core app và notebook storage là offline-first/local-only.
- AI cloud là optional capability, mặc định tắt.
- Có data preview, redaction, consent cho từng lần gửi và retention disclosure.

## Những phần đang đi đúng hướng

- Tách parser/serializer khỏi culture hiển thị.
- Clean-room calculator, không dùng firmware hoặc asset độc quyền.
- AI chỉ điều phối các tool đã được xác minh, có preview và undo.
- Giữ note làm portable document unit trong Phase 12.
- Có backup, atomic temporary file và asset-size validation trong storage hiện tại.
- Phase 9 design tokens, contextual toolbar và input settings phù hợp với implementation hiện tại.

## Thứ tự chỉnh tài liệu đề xuất

1. Sửa thuật toán conic, CAS domain và numerical root finding.
2. Viết lại schema/migration/recovery Phase 12.
3. Bổ sung dependency map từ Phase 8 đến Phase 16.
4. Bổ sung object migration và command contract cho Phase 11.
5. Viết đặc tả kỹ thuật riêng cho Phase 14 và Phase 15.
6. Hoàn thiện updater security và benchmark methodology của Phase 10.
7. Đồng bộ prompt playbook với roadmap và Definition of Done.

## Tiêu chí để tài liệu có thể gọi là code-level blueprint

Mỗi phase nên có tối thiểu:

- Phạm vi và phần không làm.
- Domain model/schema cụ thể.
- Public interfaces và ownership boundaries.
- Persistence format, schema version và migration path.
- Command/undo transaction.
- Rendering/layering/hit-testing contract nếu có UI canvas.
- Error, cancellation, concurrency và recovery model.
- Security/privacy model nếu có file/network/process ngoài.
- Acceptance tests, regression fixtures và measurable exit criteria.
- Compatibility plan với `.mathnote` và database hiện tại.
