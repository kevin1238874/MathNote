# Feedback Thẩm Định Triển Khai Phase 8 — Kiến Trúc & Hiệu Năng (Architecture & Performance)

**Ngày thẩm định**: 19/10/2026
**Phiên bản thẩm định**: Triển khai Phase 8 của Codex (theo `docs/PHASE_8_VALIDATION.md`)
**Đối chiếu tiêu chuẩn**:
- [`docs/IMPLEMENTATION_ROADMAP.md`](IMPLEMENTATION_ROADMAP.md) (Phase 8: Architecture, Performance, Undo & Continuous Canvas).
- [`docs/ARCHITECTURE_PHASE_9_PLUS.md`](ARCHITECTURE_PHASE_9_PLUS.md) (Hợp đồng kỹ thuật v2.4 Contract Candidate).
- Mã nguồn thực tế tại `src/MathNote.Domain`, `src/MathNote.Application`, `src/MathNote.Infrastructure`, `src/MathNote.Desktop` và `tests/MathNote.SmokeTests`.

---

## 1. Kết Luận Chung (Executive Verdict)

> [!WARNING]
> **ĐÁNH GIÁ CHUNG: CHƯA ĐẠT CHUẨN HOÀN THIỆN (PARTIAL IMPLEMENTATION / FACADE WITHOUT INTEGRATION).**
>
> Codex đã hoàn thành việc viết các lớp thuật toán thuần túy (pure algorithmic classes) trong `Domain` và `Application` (`DependencyGraph`, `DocumentCommands`, `DocumentStateDelta`, `PageMaterialization`, `RevisionedWorkCoordinator`, `DocumentMigrationPipeline`) và các lớp này vượt qua smoke test cô lập.
>
> **Tuy nhiên, khi đối chiếu vào ứng dụng thực tế (`MathNote.Desktop`), các tính năng cốt lõi của Phase 8 hầu hết chỉ là "vỏ bọc giả" (Facade) hoặc "mã chết" (Dead Code), không được tích hợp thật sự vào tương tác người dùng, thậm chí còn gây ra hồi quy hiệu năng và nguy cơ mất dữ liệu/lịch sử nghiêm trọng.**

---

## 2. Ma Trận Đối Chiếu: Tuyên Bố (Validation Report) vs Thực Tế Triển Khai

| Tiêu chí Phase 8 | Codex Tuyên Bố (`PHASE_8_VALIDATION.md`) | Thực Tế Trong Mã Nguồn | Trạng Thái Thẩm Định |
|---|---|---|---|
| **Delta Undo** | `DocumentStateDelta`, `DocumentCommandExecutor`, 100 steps / 30 MB; một entity đổi là bounded delta. | `MainWindow.xaml.cs` **hoàn toàn không dùng** `DocumentCommandExecutor`. Ink bị serialize toàn bộ ISF thành mảng byte **mỗi nét vẽ**, khiến 30 MB bị cạn kiệt chỉ sau 3–5 nét vẽ và **xóa sạch toàn bộ lịch sử Undo**. | 🔴 **P0 (Lỗi nghiêm trọng)** |
| **Atomic Commands** | Forward/reverse commands, composite rollback theo thứ tự ngược. | `DocumentCommands.cs` tồn tại nhưng là **mã chết** trong Desktop. Desktop vẫn dùng `RecordChange()` và snapshot bridge cũ. | 🟠 **P1 (Sai lệch kiến trúc)** |
| **Dependency DAG** | Reverse index, BFS descendants, topological order, cycle rejection. | `DependencyGraph.cs` **hoàn toàn không được dùng** khi người dùng tương tác, kéo điểm hay tính đồ thị. `GeometryEngine` vẫn duyệt đệ quy toàn bộ từ đầu. DAG chỉ được gọi đúng 1 lần trong hàm Validate. | 🟠 **P1 (Mã chết runtime)** |
| **Page Virtualization** | 1.5-page overscan; placeholder nhẹ ngoài active window; giải phóng visual nặng. | Khi cuộn qua ranh giới trang, `RenderNotebook()` **xóa sạch toàn bộ Canvas** (`Children.Clear()`) rồi vẽ lại từ đầu $\to$ giật hình cục bộ. Nét mực của 100 trang vẫn nạp nguyên trong visual tree của `InkCanvas`. | 🟡 **P2 (Hồi quy UX cuộn)** |
| **Revision Autosave** | Deep snapshot, background save, stale revision check qua `RevisionedWorkCoordinator`. | `RevisionedWorkCoordinator` **không hề được gọi** trong `MainWindow.xaml.cs`. Autosave vẫn dùng `Task.Run` thủ công, không có khả năng hủy tác vụ cũ khi có thao tác mới. | 🟠 **P1 (Mã chết)** |
| **Schema Migration** | $n \to n+1$ tuần tự, bảo tồn unknown fields, chặn tương lai. | Pipeline hoạt động tốt về mặt logic, nhưng có **bug xung đột Casing (PascalCase vs camelCase)** khiến ứng dụng crash khi đọc file v0 hợp lệ. | 🔴 **P0 (Crash dữ liệu)** |
| **Decoupled Architecture** | Tách rời `MainWindow.xaml.cs` thành `VirtualizingCanvasContainer`, `ToolStateManager`, `SelectionService`. | Bị bỏ qua 100%. `MainWindow.xaml.cs` cùng các file partial interaction vẫn là khối monolith khổng lồ **>15.000 dòng code**. | 🟠 **P1 (Nợ kỹ thuật lớn)** |

---

## 3. P0 — Lỗi Nghiêm Trọng / Rủi Ro Mất Lịch Sử & Crash Ứng Dụng

### P0.1. Ink Undo làm cạn kiệt 30 MB History trong vài nét vẽ và lag giật giao diện
- **Vị trí**: [`MainWindow.xaml.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Desktop/MainWindow.xaml.cs#L190-L206) (hàm `Capture()` và `EditorDelta.Create()`).
- **Hiện trạng**:
  ```csharp
  // Tại MainWindow.xaml.cs dòng 708:
  private CanvasSnapshot Capture() => new(
      InkBinarySerializer.Serialize(Board.Strokes), // <-- SERIALIZE TOÀN BỘ NÉT MỰC CẢ SỔ!
      ...);

  // Tại EditorDelta.Create dòng 202:
  return new EditorDelta(DocumentStateDelta.Create(before.Document, after.Document),
      inkChanged ? before.Ink.ToArray() : null,     // <-- CLONE NGUYÊN TOÀN BỘ ISF CŨ
      inkChanged ? after.Ink.ToArray() : null,      // <-- CLONE NGUYÊN TOÀN BỘ ISF MỚI
      assets);
  ```
- **Hậu quả chết người**:
  1. Với một cuốn sổ tay bình thường (khoảng 5 MB mực ISF), mỗi khi người dùng vẽ **MỘT NÉT DUY NHẤT**, `EditorDelta` sẽ nhét vào Undo Stack $5\text{ MB} + 5\text{ MB} = 10\text{ MB}$.
  2. Do giới hạn `MaximumUndoBytes = 30 * 1024 * 1024` (30 MB), chỉ cần người dùng vẽ đến nét thứ 4, hàm `Trim()` sẽ kích hoạt và **xóa sạch toàn bộ các bước Undo trước đó**! Người dùng không thể Undo về các thao tác vẽ hay gõ công thức trước đó.
  3. Khi bấm Undo (`Ctrl+Z`), `MainWindow.xaml.cs` chạy dòng 213:
     `board.Strokes = InkBinarySerializer.Deserialize(ink);`
     Hệ thống giải nén lại toàn bộ hàng ngàn nét mực từ ISF và gán đè lên `Board.Strokes`, gây đơ chuột (UI freezing) và chớp nháy toàn màn hình.
- **Yêu cầu khắc phục**:
  - Ink Micro-Delta **tuyệt đối không được serialize toàn bộ ISF**.
  - Tận dụng `StrokeCollectionChangedEventArgs` (`e.Added`, `e.Removed`):
    - Một thao tác vẽ nét mới chỉ lưu trữ: `StrokeDelta(AddedStrokes: [newStroke], RemovedStrokes: [])`.
    - Thao tác xóa nét mực chỉ lưu trữ: `StrokeDelta(AddedStrokes: [], RemovedStrokes: [deletedStrokes])`.
    - Khi Undo: `Board.Strokes.Remove(AddedStrokes)` và `Board.Strokes.Add(RemovedStrokes)`. Dung lượng delta cho mỗi nét chỉ tốn vài chục bytes thay vì 10 MB!

---

### P0.2. Bug xung đột Casing trong `DocumentMigrationPipeline.UpgradeZeroToOne` gây crash `JsonException`
- **Vị trí**: [`DocumentMigrationPipeline.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Infrastructure/DocumentMigrationPipeline.cs#L59-L71).
- **Hiện trạng**:
  ```csharp
  private static JsonObject UpgradeZeroToOne(JsonObject source)
  {
      source["documentSchemaVersion"] = 1;
      source["revision"] ??= 0L;
      string[] collections = [ "pages", "points", "geometry", ... ];
      foreach (string property in collections)
          source[property] ??= new JsonArray(); // <-- CHỈ KIỂM TRA CHỮ THƯỜNG
      return source;
  }
  ```
- **Hậu quả**:
  - Trong các notebook cũ (v0) hoặc file được sinh bởi các công cụ dùng quy ước C# mặc định (PascalCase), JSON có thể chứa `"Pages": [...]` hoặc `"Points": [...]`.
  - Trong khi `ReadVersion` có kiểm tra cả hai (`source["documentSchemaVersion"] ?? source["DocumentSchemaVersion"]`), thì `UpgradeZeroToOne` lại chỉ gán `source["pages"] ??= new JsonArray()`.
  - Kết quả: Đối tượng JSON sau khi nâng cấp sẽ chứa đồng thời cả `"Pages"` (chứa dữ liệu thật) và `"pages": []` (rỗng).
  - Khi `LocalNoteStore.cs` gọi `upgraded.Deserialize<NoteDocument>(JsonOptions)` với `PropertyNameCaseInsensitive = true`, `System.Text.Json` sẽ ném ngoại lệ:
    `System.Text.Json.JsonException: The JSON property 'pages' already exists on the specified object.`
    $\to$ Người dùng mở file cũ bị crash hoàn toàn!
- **Yêu cầu khắc phục**:
  - Trong `UpgradeZeroToOne`, phải kiểm tra nếu thuộc tính PascalCase đã tồn tại thì di chuyển sang camelCase hoặc chỉ thêm mới nếu cả hai dạng chữ hoa/thường đều không có:
    ```csharp
    if (source[property] is null && source[char.ToUpperInvariant(property[0]) + property[1..]] is null)
    {
        source[property] = new JsonArray();
    }
    ```

---

### P0.3. Xung đột quyền sở hữu file build (`MC1000 Access Denied: DarkTheme.baml`)
- **Vị trí**: `src/MathNote.Desktop/obj/Debug/net10.0-windows10.0.19041.0/Themes/DarkTheme.baml`.
- **Hiện trạng**:
  - File này được sinh ra trong môi trường sandbox của Codex (`KEVIN\CodexSandboxOffline`) với quyền độc quyền, khiến các tiến trình chạy ngoài sandbox không thể ghi/xóa/build sạch.
- **Yêu cầu khắc phục**:
  - Thêm cấu hình phân lập thư mục build hoặc sửa build target để đảm bảo môi trường CI/local dev bình thường luôn biên dịch được mà không bị kẹt file lock/permission.

---

## 4. P1 — Sai Lệch Kiến Trúc / Triển Khai Giả Lập (Facade & Dead Code)

### P1.1. `DependencyGraph` là mã chết trong runtime tính toán tương tác
- **Vị trí**: [`DependencyGraph.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Domain/DependencyGraph.cs), [`GeometryEngine.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Domain/GeometryEngine.cs).
- **Hiện trạng**:
  - `DependencyGraph` được xây dựng rất đẹp với DFS cycle detection, BFS `Descendants()` và `TopologicalOrder()`.
  - Nhưng trong toàn bộ solution, `DependencyGraph` chỉ xuất hiện ở đúng một dòng tại [`GeometryDocumentIntegrity.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Domain/GeometryDocumentIntegrity.cs#L215) để kiểm tra tính hợp lệ lúc lưu file!
  - Trong runtime vẽ và kéo thả (`GeometryInteraction.cs`), khi người dùng kéo rê một điểm $A$, `GeometryEngine.Resolve()` vẫn duyệt đệ quy toàn bộ cây phụ thuộc qua `visiting HashSet<Guid>`. Hệ thống không hề dùng DAG để đánh dấu bẩn (`IsDirty`) hay tái tính toán tăng dần (Incremental Recompute) theo thứ tự Topo như tài liệu kiến trúc cam kết tại mục 2.5.
- **Yêu cầu khắc phục**:
  - Tích hợp `DependencyGraph` vào luồng cập nhật tương tác của Canvas:
    1. Khi người dùng bắt đầu kéo điểm $A$, truy vấn `dependencyGraph.Descendants([A])` để lấy tập hợp các node con cháu thực sự bị ảnh hưởng.
    2. Đánh dấu dirty và chỉ tính toán lại các node trong tập con này theo `TopologicalOrder()`.
    3. Các hình vẽ, đoạn thẳng và đồ thị độc lập khác không được phép duyệt lại.

---

### P1.2. `DocumentCommandExecutor` bị cô lập, `MainWindow` tự quản lý Undo riêng
- **Vị trí**: [`DocumentCommands.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Application/DocumentCommands.cs), [`MainWindow.xaml.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Desktop/MainWindow.xaml.cs#L65).
- **Hiện trạng**:
  - Codex tạo lớp `DocumentCommandExecutor` trong `MathNote.Application`, nhưng trong `MainWindow.xaml.cs` lại tự khai báo:
    ```csharp
    private readonly LinkedList<EditorDelta> _undo = new();
    private readonly LinkedList<EditorDelta> _redo = new();
    ```
  - Lớp `MainWindow` hoàn toàn không tương tác với `DocumentCommandExecutor` hay `IDocumentCommand`. Khái niệm `CompositeDocumentCommand` (cho phép gom nhiều lệnh con thành 1 transaction nguyên tử) không hề được UI sử dụng.
- **Yêu cầu khắc phục**:
  - Chuyển `MainWindow` sang sử dụng trực tiếp `DocumentCommandExecutor`.
  - Gói các thao tác đa bước (ví dụ: tạo hình đa giác gồm nhiều điểm + cạnh, hoặc AI sửa đồng thời biểu thức và đồ thị) vào `CompositeDocumentCommand`.

---

### P1.3. `RevisionedWorkCoordinator` không được kết nối với Autosave và Async Pipeline
- **Vị trí**: [`RevisionedWorkCoordinator.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Application/RevisionedWorkCoordinator.cs), [`MainWindow.xaml.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Desktop/MainWindow.xaml.cs#L249-L260).
- **Hiện trạng**:
  - `RevisionedWorkCoordinator` được viết để hiện thực mẫu "Latest-wins": hủy tác vụ nền cũ khi có revision mới và chỉ chấp nhận kết quả nếu revision vẫn khớp.
  - Tuy nhiên, trong `MainWindow.xaml.cs`, Autosave vẫn chạy theo cách cũ:
    ```csharp
    long version = _revision;
    await Task.Run(() => _notes.SaveAsync(...));
    ```
  - Nếu một lần lưu tốn 3 giây trên đĩa HDD/USB chậm, và người dùng tiếp tục vẽ thêm nét trong lúc đó: tác vụ lưu cũ không hề bị cancel, và lần lưu tiếp theo sẽ bị xếp hàng kẹt tại `_writeGate` trong `LocalNoteStore`.
- **Yêu cầu khắc phục**:
  - Đưa `RevisionedWorkCoordinator` vào quản lý:
    1. Tiến trình Autosave nền.
    2. Tiến trình render ảnh thumbnail / xuất PDF nền.
    3. Khi có revision mới, lập tức gửi tín hiệu cancel tác vụ lưu/render cũ đã lỗi thời.

---

## 5. P2 — Hiệu Năng Giao Diện & Ảo Hóa (UI/UX Performance & Virtualization)

### P2.1. Ảo hóa gây giật giật (Flicker/Hitch) do `RenderNotebook()` xóa trắng Canvas (`Children.Clear()`)
- **Vị trí**: [`GeometryInteraction.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Desktop/GeometryInteraction.cs#L284-L292).
- **Hiện trạng**:
  - Khi người dùng cuộn tài liệu qua một ranh giới trang, `CalculateMaterializedPageWindow()` phát hiện cửa sổ trang thay đổi và kích hoạt `RenderNotebook()`.
  - Hàm này lập tức chạy:
    ```csharp
    Board.Children.Clear();
    PaperLayer.Children.Clear();
    ObjectLayer.Children.Clear();
    PdfContrastLayer.Children.Clear();
    ContentLayer.Children.Clear();
    ChromeLayer.Children.Clear();
    ```
    Sau đó duyệt lại từ đầu mọi trang và tái khởi tạo hàng trăm đối tượng WPF Visual (`Rectangle`, `Line`, `TextBlock`, `Image`, v.v.).
  - **Hậu quả**: Thay vì ảo hóa mượt mà (chỉ thêm trang mới xuất hiện và gỡ trang vừa khuất), Canvas bị xóa trắng hoàn toàn rồi vẽ lại, gây hiện tượng giật khung hình (frame drop) và rách hình (tearing) rõ rệt khi cuộn liên tục.
- **Yêu cầu khắc phục**:
  - Triển khai **Virtualization Diffing / Element Recycling**:
    - Chỉ gỡ bỏ (`Remove`) các phần tử của những trang trượt ra ngoài `_materializedPages`.
    - Chỉ tạo mới (`Add`) các phần tử của những trang mới lọt vào `_materializedPages`.
    - Giữ nguyên các trang đang nằm trong tầm nhìn để không gây bất kỳ gián đoạn nào trên UI thread.

---

### P2.2. Nét mực (Strokes) của 100 trang không được ảo hóa
- **Vị trí**: [`PressureAwareInkCanvas.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Desktop/PressureAwareInkCanvas.cs), [`MainWindow.xaml.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Desktop/MainWindow.xaml.cs).
- **Hiện trạng**:
  - Toàn bộ nét mực của toàn bộ cuốn sổ tay (dù có 50 hay 100 trang) đều được add chung vào duy nhất một đối tượng `Board.Strokes` của `PressureAwareInkCanvas`.
  - Khi tài liệu có 20.000 nét mực, dù người dùng chỉ đang nhìn trang 1, WPF InkCanvas vẫn phải duy trì cây visual và tính toán hit-testing cho toàn bộ 20.000 nét mực của cả 100 trang!
- **Yêu cầu khắc phục**:
  - Phân vùng Stroke theo từng trang (`PageStrokesCache[pageIndex]`).
  - Trong `PressureAwareInkCanvas`, chỉ nạp vào bộ hiển thị của InkCanvas các nét mực thuộc các trang nằm trong `_materializedPages` (cộng vùng đệm overscan).

---

### P2.3. 5.000 phép tuần tự hóa JSON trên mỗi thao tác chỉnh sửa trong `DocumentStateDelta`
- **Vị trí**: [`DocumentStateDelta.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Application/DocumentStateDelta.cs#L140-L142).
- **Hiện trạng**:
  - Để phát hiện một đối tượng có thay đổi hay không, `EntityCollectionDelta.Create` thực hiện:
    ```csharp
    bool same = hasBefore && hasAfter &&
        JsonSerializer.SerializeToUtf8Bytes(oldValue, ComparisonOptions)
            .AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(newValue, ComparisonOptions));
    ```
  - Với một tài liệu có 2.500 điểm hình học, mỗi cử chỉ di chuột (mouse drag) sinh ra:
    $$2.500 \times 2 = 5.000 \text{ phép serialize JSON sang UTF-8 bytes}!$$
  - Nếu chuột di chuyển với tốc độ 60 fps, hệ thống sẽ thực hiện $300.000$ phép tuần tự hóa JSON mỗi giây, gây áp lực khủng khiếp lên Garbage Collector (GC Gen 0/1) và làm khựng giao diện.
- **Yêu cầu khắc phục**:
  - Đối với các đối tượng hình học cốt lõi (`GeometryPoint`, `GeometryItem`, v.v.), hãy so sánh trực tiếp các trường giá trị (Value Equality hoặc `IEquatable<T>`) thay vì tuần tự hóa toàn bộ sang JSON. Chỉ dùng JSON cho các đối tượng có cấu trúc tự do không xác định.

---

## 6. P3 — Bóc Tách Kiến Trúc (Decoupling) & Kế Hoạch Cho Codex

### P3.1. Phá vỡ khối Monolith `MainWindow.xaml.cs`
- Hợp đồng Phase 8 yêu cầu Presentation Layer tách biệt rõ:
  1. `VirtualizingCanvasContainer`: Chuyên trách viewport, cuộn, và materialization.
  2. `ToolStateManager`: Quản lý trạng thái công cụ đang chọn (Pen, Eraser, Polygon, Ruler, v.v.).
  3. `SelectionService`: Quản lý danh sách ID đối tượng đang được chọn và Adorner.
- Hiện nay, `MainWindow.xaml.cs` (3.267 dòng) kết hợp với các file partial interaction như `GeometryInteraction.cs` (5.221 dòng), `NotebookElementInteraction.cs` (1.800 dòng)... tạo thành một khối monolith vượt quá 15.000 dòng.
- Codex cần bắt đầu di chuyển các trách nhiệm độc lập này sang các Service/Manager riêng biệt trong `src/MathNote.Desktop/Services/` và `Interactions/`.

---

## 7. Hành Động Cụ Thể Giao Cho Codex (Actionable Prompt for Codex)

> **PROMPT ĐỂ GIAO CHO CODEX**:
>
> "Hãy đọc kỹ toàn bộ tài liệu phản biện tại `docs/feedback_phase_8.md`. Bạn cần thực hiện ngay các sửa đổi theo thứ tự ưu tiên sau:
>
> 1. **Khắc phục ngay P0.1 (Ink Undo)**:
>    - Viết lại cơ chế Undo cho nét mực trong `MainWindow.xaml.cs` và `EditorDelta`. Tuyệt đối không serialize toàn bộ `Board.Strokes` thành mảng ISF byte trong mỗi bước Undo.
>    - Lưu delta nét mực dạng thêm/bớt (`AddedStrokes` / `RemovedStrokes`). Đảm bảo vẽ 50 nét liên tục thì dung lượng Undo history vẫn < 1 MB và không bao giờ bị dọn mất lịch sử vì vượt trần 30 MB.
>
> 2. **Khắc phục P0.2 (Casing bug trong Migration)**:
>    - Sửa `DocumentMigrationPipeline.UpgradeZeroToOne` để xử lý an toàn cả thuộc tính PascalCase lẫn camelCase của notebook v0, không tạo ra 2 key trùng tên gây crash `JsonException`.
>
> 3. **Tích hợp thật P1.1 (Dynamic DAG) & P1.2 (Command Executor)**:
>    - Kết nối `DependencyGraph` vào luồng tính toán tương tác của `GeometryEngine`: khi 1 điểm nguồn di chuyển, dùng `Descendants()` và `TopologicalOrder()` để chỉ tính lại đúng các đối tượng bị bẩn.
>    - Chuyển `MainWindow` sang dùng `DocumentCommandExecutor` thay vì tự quản lý danh sách Undo riêng.
>
> 4. **Khắc phục P2.1 (Ảo hóa Canvas không giật cục)**:
>    - Sửa `RenderNotebook()`: không dùng `Children.Clear()` toàn bộ canvas khi cuộn trang; áp dụng cơ chế diffing chỉ thêm/xóa các trang thay đổi ở biên của `MaterializedPageWindow`.
>
> 5. **Bổ sung Smoke Tests thực tế**:
>    - Thêm test case cho Undo Ink 50 bước liên tục mà bộ nhớ vẫn bounded < 1 MB.
>    - Thêm test case cho migration file v0 có key PascalCase.
>    - Chạy và đảm bảo toàn bộ smoke test vượt qua với lệnh:
>      `dotnet run --project tests/MathNote.SmokeTests/MathNote.SmokeTests.csproj`"
