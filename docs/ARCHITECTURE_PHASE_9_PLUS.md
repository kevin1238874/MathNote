# MathNote — Bản Thiết Kế Kiến Trúc & Đặc Tả Kỹ Thuật Chi Tiết (Phase 8 Đến Phase 16+)
**Tài liệu bàn giao triển khai chuẩn cho OpenAI Codex & Kỹ Sư Phát Triển**

*Cập nhật: Tháng 10/2026 | Phiên bản kiến trúc: 2.4-contract-candidate | Nền tảng: .NET 10 (SDK default LangVersion), WPF, Windows 10/11 64-bit*

> [!IMPORTANT]
> **Thứ Bậc Nguồn Sự Thật (Source of Truth Hierarchy):**
> 1. Invariants của Domain/Storage và các kiểm thử hồi quy (Regression/Migration Tests).
> 2. `docs/IMPLEMENTATION_ROADMAP.md` quyết định phạm vi phân kỳ (Phase Scope) và điều kiện nghiệm thu (Exit Conditions).
> 3. `docs/ARCHITECTURE_PHASE_9_PLUS.md` đóng vai trò là đặc tả thiết kế kỹ thuật mức mã nguồn (Technical Implementation Blueprint).
> 4. Prompt Playbook là điểm khởi động bàn giao cho AI, không thay thế tài liệu kiến trúc.
>
> *Quy tắc áp dụng*: Tài liệu là bản thiết kế kiến trúc mục tiêu đang được hoàn thiện theo từng phase; mỗi phase chỉ được dùng làm hợp đồng triển khai chính thức (Implementation Contract) sau khi phần schema, migration path và acceptance tests tương ứng của phase đó đã được rà soát và thông qua đầy đủ.

---

## MỤC LỤC
1. [TỔNG QUAN HỆ THỐNG & TRIẾT LÝ THIẾT KẾ NỀN TẢNG](#1-tổng-quan-hệ-thống--triết-lý-thiết-kế-nền-tảng)
2. [PHASE 8: KIẾN TRÚC HIỆU NĂNG, ẢO HÓA, HOÀN TÁC DELTA & TRẢI NGHIỆM MƯỢT MÀ (ARCHITECTURE, PERFORMANCE & UX FOUNDATION)](#2-phase-8-kiến-trúc-hiệu-năng-ảo-hóa-hoàn-tác-delta--trải-nghiệm-mượt-mà-architecture-performance--ux-foundation)
3. [PHASE 9: KIẾN TRÚC GIAO DIỆN HIỆN ĐẠI & TRẢI NGHIỆM NGƯỜI DÙNG (MODERN UI/UX)](#3-phase-9-kiến-trúc-giao-diện-hiện-đại--trải-nghiệm-người-dùng-modern-uiux)
4. [PHASE 10: KIẾN TRÚC KIỂM THỬ TỰ ĐỘNG, BENCHMARK & BẢO MẬT PHÁT HÀNH (QA, BENCHMARK & SECURE DISTRIBUTION)](#4-phase-10-kiến-trúc-kiểm-thử-tự-động-benchmark--bảo-mật-phát-hành-qa-benchmark--secure-distribution)
5. [PHASE 11: HỢP NHẤT KHÔNG GIAN TOÁN HỌC & ĐỒ THỊ 2D (UNIFIED GRAPH & MATH OBJECTS)](#5-phase-11-hợp-nhất-không-gian-toán-học--đồ-thị-2d-unified-graph--math-objects)
6. [PHASE 11.1: HÌNH HỌC PHẲNG NÂNG CAO & CONIC (ADVANCED GEOMETRY ENGINE)](#6-phase-111-hình-học-phẳng-nâng-cao--conic-advanced-geometry-engine)
7. [PHASE 12: QUẢN LÝ DỰ ÁN, THƯ VIỆN SỔ TAY HIERARCHICAL, UX & STORAGE V3](#7-phase-12-quản-lý-dự-án-thư-viện-sổ-tay-hierarchical-ux--storage-v3)
8. [PHASE 13: HỆ THỐNG ĐA NGÔN NGỮ ĐỘNG (DYNAMIC LOCALIZATION SYSTEM - TIẾNG VIỆT DEFAULT)](#8-phase-13-hệ-thống-đa-ngôn-ngữ-động-dynamic-localization-system---tiếng-việt-default)
9. [PHASE 14: TOÀN DIỆN HÓA CAS & PHÒNG THÍ NGHIỆM THỐNG KÊ (CAS & STATISTICS STUDIO)](#9-phase-14-toàn-diện-hóa-cas--phòng-thí-nghiệm-thống-kê-cas--statistics-studio)
10. [PHASE 15: CÁ NHÂN HÓA SỔ TAY & TRANG TRÍ (NOTEBOOK PERSONALIZATION & 7-LAYER CANVAS)](#10-phase-15-cá-nhân-hóa-sổ-tay--trang-trí-notebook-personalization--7-layer-canvas)
11. [PHASE 16: MÁY TÍNH KHOA HỌC TÍCH HỢP ĐỘC LẬP (INTEGRATED SCIENTIFIC CALCULATOR FX-STYLE)](#11-phase-16-máy-tính-khoa-học-tích-hợp-độc-lập-integrated-scientific-calculator-fx-style)
12. [HƯỚNG PHÁT TRIỂN TƯƠNG LAI: ĐIỀU PHỐI CÔNG CỤ BẰNG AI (AI TOOL ORCHESTRATION LAYER)](#12-hướng-phát-triển-tương-lai-điều-phối-công-cụ-bằng-ai-ai-tool-orchestration-layer)
13. [HƯỚNG DẪN BÀN GIAO TRIỂN KHAI CHO OPENAI CODEX (CODEX PROMPT PLAYBOOK PHASE 8-16)](#13-hướng-dẫn-bàn-giao-triển-khai-cho-openai-codex-codex-prompt-playbook-phase-8-16)
14. [QUY TRÌNH DUYỆT CHẤT LƯỢNG (DEFINITION OF DONE THEO PHẠM VI)](#14-quy-trình-duyệt-chất-lượng-definition-of-done-theo-phạm-vi)
15. [MA TRẬN PHASE GATE & QUY TẮC PHIÊN BẢN](#15-ma-trận-phase-gate--quy-tắc-phiên-bản)

---

## 1. TỔNG QUAN HỆ THỐNG & TRIẾT LÝ THIẾT KẾ NỀN TẢNG

### 1.1 Mục Đích Của Bản Thiết Kế
Tài liệu này là đặc tả kỹ thuật chi tiết mức mã nguồn (code-level architectural blueprint) hướng dẫn triển khai từ **Phase 9 đến Phase 16** cùng tầng điều phối AI tương lai của **MathNote**. Bản thiết kế định nghĩa rõ ranh giới:
- **Current Baseline**: Những gì đã tồn tại trong codebase hiện tại và bắt buộc phải bảo toàn tính tương thích.
- **Target Architecture**: Các mục tiêu thiết kế và hợp đồng kỹ thuật bắt buộc phải hoàn thành của từng phase.
- **Deferred**: Các tính năng ngoài phạm vi cam kết phase, cấm tự ý triển khai ngầm.

### 1.2 Triết Lý Kiến Trúc Cốt Lõi
1. **Offline-First & Local Sovereignty (Tách biệt ranh giới rõ ràng)**:
   - Toàn bộ dữ liệu sổ tay, danh mục dự án, nét mực và thiết lập cá nhân hóa lưu trữ cục bộ 100% tại máy tính người dùng (`%LOCALAPPDATA%\MathNote`). Ứng dụng hoạt động đầy đủ khi ngắt mạng hoàn toàn.
   - Các tính năng mở rộng Cloud (như AI Assistant tùy chọn ở Phase tương lai) là **Optional Capability, mặc định tắt (Opt-in)**. Mọi yêu cầu gửi dữ liệu lên Cloud bắt buộc phải hiển thị hộp thoại xác nhận từng lần (Per-request Consent), cho phép xem trước dữ liệu (Data Preview) và loại bỏ thông tin nhạy cảm (Redaction).
2. **Modern Fluent 2 Design System**:
   - Giao diện sắc nét, bo góc mềm mại (`CornerRadius 8-12px`), hiệu ứng nền Mica/Acrylic (DwmApi), màu sắc chuẩn WCAG AA, typography chuẩn `Segoe UI Variable`.
3. **Deterministic Mathematical Dependency Graph (DAG) & Thuật Toán Phát Hiện Vòng Lặp**:
   - Mọi thực thể (điểm, đoạn thẳng, đồ thị, phương trình, tiếp tuyến, bảng biến thiên) đều liên kết qua Directed Acyclic Graph (DAG) với `Guid` cố định.
   - **Phát hiện vòng lặp (Cycle Detection)**: Trước khi chấp thuận bất kỳ liên kết phụ thuộc mới nào (ví dụ: hàm $f$ biến đổi từ $g$, hoặc điểm $A$ phụ thuộc $B$), hệ thống thực thi thuật toán kiểm tra chu trình bằng **DFS / Topological Sort**. Nếu phát hiện chu trình phụ thuộc $\to$ Lệnh bị từ chối nguyên tử (`CycleDependencyException`) và thông báo trực quan cho người dùng, không bao giờ để tài liệu rơi vào trạng thái lặp vô hạn.
4. **Hiệu Năng & Frame Pacing**:
   - Mục tiêu hiệu năng chuẩn: Đạt tối thiểu **60 FPS ổn định (sustained 60 FPS)** trong các thao tác tương tác liên tục (pan, zoom, viết mực) và tương thích thích ứng với màn hình tần số quét cao (90Hz, 120Hz, 144Hz) thông qua cơ chế frame pacing dựa trên `CompositionTarget.Rendering`.
   - **Mô hình dựng hình đa luồng WPF chính xác**: Do các đối tượng WPF visual (`DependencyObject`, `DrawingContext`) gắn chặt với UI thread (Thread Affinity), kiến trúc tách luồng tuân thủ nghiêm ngặt mô hình 4 bước:
     - *Bước 1 (UI Thread)*: Chụp lại bản sao bất biến của trạng thái (Immutable Snapshot / Revision State).
     - *Bước 2 (Background Thread Pool)*: Tính toán hình học, giải tích, phân khoảng, lấy mẫu (sampling), chuẩn bị danh sách hình học dạng phẳng (Geometry primitives). Có hỗ trợ `CancellationToken` để hủy ngay khi khung nhìn (viewport) thay đổi.
     - *Bước 3 (Validation)*: Kiểm tra nếu kết quả tính toán đã lỗi thời (Stale Result) so với Revision hiện tại thì hủy bỏ.
     - *Bước 4 (UI Dispatcher)*: Nạp dữ liệu bất biến đã tính toán để render visual diff hoặc cập nhật `DrawingVisual` trên UI thread.

### 1.3 Bản Đồ Phụ Thuộc Từ Phase 8 Đến Phase 16 (Dependency Map)
Các Phase từ 9 đến 16 phụ thuộc mật thiết vào nền tảng hạ tầng cốt lõi được định nghĩa trong `Phase 8: Architecture and Performance`:
- **Page Virtualization (Phase 8)** $\to$ Là nền tảng bắt buộc để Phase 9 và Phase 10 giữ memory budget dưới 180MB (baseline) và 450MB (tải nặng).
- **Command / Delta Undo & Document Transaction (Phase 8)** $\to$ Cung cấp cơ chế hoàn tác từng phần thay vì snapshot toàn tài liệu, phục vụ Phase 11 (hợp nhất MathEntity), Phase 12 (thao tác note/folder), Phase 15 (cá nhân hóa) và tầng AI Planner tương lai.
- **Schema Versioning & Migration Pipeline (Phase 8)** $\to$ Cung cấp khung di trú cho SQLite v3 của Phase 12 và cấu trúc JSON mở rộng của `.mathnote`.
- **Dynamic Dependency Graph & Dirty Tracking (Phase 8)** $\to$ Phục vụ tái tính toán hiệu năng cao cho Phase 11 (Unified Graph), Phase 11.1 (Conic & Locus) và Phase 14 (Live Variation Table).

### 1.4 Cổng Điều Kiện Bắt Buộc Của Phase 8 (Foundation Gate)

Phase 9 đã có thể cải thiện giao diện trên nền hiện tại, nhưng **Phase 10 trở đi không được xem là hoàn tất** nếu các nền tảng sau chưa tồn tại trong code và chưa có kiểm thử:

1. **Command/Delta Undo**:
   - Thao tác thường ngày không còn đẩy toàn bộ `NoteDocument` vào undo stack.
   - Mỗi command khai báo phạm vi thay đổi, precondition, inverse delta và revision trước/sau.
   - Composite command commit nguyên tử; một child command lỗi phải rollback toàn bộ.
   - Legacy snapshot chỉ được giữ như compatibility fallback có đo memory, không phải đường mặc định.
2. **Document Schema & Sequential Migration**:
   - Mỗi package có `DocumentSchemaVersion` nguyên tăng dần.
   - Migration chạy tuần tự `n -> n+1`, idempotent, giữ unknown compatible fields và tạo backup trước ghi đè.
   - Fixture phải bao phủ mọi phiên bản đã phát hành từ `0.5.0` đến phiên bản hiện hành.
3. **Page/Workspace Virtualization**:
   - Chỉ page trong viewport và vùng overscan được materialize thành WPF visuals.
   - PDF bitmap, graph cache và image decode của page ngoài viewport được giải phóng theo memory budget, nhưng document state, selection logical và scroll anchor vẫn còn.
4. **Dependency Graph & Incremental Recompute**:
   - Có reverse dependency index, dirty propagation và topological recomputation.
   - Cycle bị từ chối trước commit; missing parent và temporary degeneracy không làm hỏng package.
5. **Revision-Safe Background Work**:
   - Load/save/PDF/analysis/thumbnail chạy ngoài UI thread, nhận `CancellationToken` và revision token.
   - Kết quả cũ bị bỏ nếu revision không còn khớp.
   - Autosave serialize một immutable document revision, không đọc collection đang bị mutate.
6. **Stress & Leak Baseline**:
   - Fixture tối thiểu: 100 pages, 50 imported PDF pages, 10,000 ink strokes và hàng nghìn math objects.
   - Có disposal test cho page visuals, graph/PDF/image cache, timers, event subscriptions và closed notebook.

**Phase 8 exit gate:** migration, delta undo, virtualization, incremental recomputation và revision-safe save đều có automated tests; nếu gate này chưa đạt, Phase 10 chỉ được triển khai ở trạng thái infrastructure preparation chứ không được tuyên bố release-ready.

### 1.5 Ma Trận Current / Target / Deferred Toàn Chương Trình

| Phase | Current baseline cần bảo toàn | Target của phase | Deferred / ngoài phase |
|---|---|---|---|
| 8 | Snapshot undo, flat package schema, eager page visuals | Delta command, migrations, virtualization, DAG, stress baseline | Feature toán học mới |
| 9 | Theme/settings/contextual/input implementation hiện có | Accessibility, DPI, responsive và interaction refinement đầy đủ | Thay đổi domain toán học |
| 10 | Smoke tests, Inno installer, GitHub build/release workflow | UI/recovery/performance gates, signing/checksum/SBOM/update safety | Project Library, CAS, calculator |
| 11 | `GraphWidget`, geometry và analysis objects tách rời | Unified 2D math model và graph completion | Statistics, solid 3D |
| 11.1 | Geometry tools cơ bản | Advanced conic/locus/inversion/intersections/inspector | Mọi tính năng của một full GeoGebra clone |
| 12 | Flat note index + local `.mathnote` packages | Project/folder Library và Storage v3 | Cloud sync/collaboration |
| 13 | Chuỗi tiếng Anh hard-coded rải rác | Runtime Vietnamese-default localization | Dịch mọi ngôn ngữ thế giới |
| 14 | Phase 7 Statistics prototype + math services hiện có | Complete CAS/Statistics guided workflows | AI explanation/tutoring |
| 15 | Paper/theme/object layers hiện có | Background/watermark/cursor/decoration personalization | Marketplace/theme sharing cloud |
| 16 | Chưa có calculator first-class | Independent fx-style scientific calculator | Firmware emulation/brand cloning |
| AI future | Command ideas, chưa có provider/runtime | Safe tool orchestration sau khi tools hoàn tất | AI tự sửa domain hoặc bypass command layer |

---


---

## 2. PHASE 8: KIẾN TRÚC HIỆU NĂNG, ẢO HÓA, HOÀN TÁC DELTA & TRẢI NGHIỆM MƯỢT MÀ (ARCHITECTURE, PERFORMANCE & UX FOUNDATION)

### 2.0 Hợp Đồng Vận Hành Đã Chốt (2026-10-19)

Các nguyên tắc dưới đây thay thế những chỗ còn mơ hồ trong bản thiết kế ban đầu:

- `Revision` là số nguyên 64-bit, chỉ tăng sau một logical edit đã commit, undo hoặc redo. Mọi
  background result mang revision lúc khởi tạo và bị bỏ nếu revision không còn hiện hành.
- Một gesture kéo/resize/ink là một history entry. History giữ entity delta; ISF trước/sau chỉ
  xuất hiện ở entry thực sự đổi ink. Giới hạn đồng thời là 100 entry và 30 MB, dọn entry cũ nhất.
- Command có hai chiều `Apply/Revert`. Executor validate sau apply, tự revert nếu validation hoặc
  command con thất bại. Composite command rollback theo thứ tự ngược và chỉ tăng revision một lần.
- Trong giai đoạn chuyển đổi khỏi các partial interaction cũ, `DocumentStateDelta` là compatibility
  bridge: so sánh stable ID và chỉ giữ entity thêm/xóa/sửa, không giữ toàn bộ document trong history.
  Code mới phải phát command trực tiếp; bridge không phải lý do để thêm mutation trực tiếp mới.
- Virtualization tách logical state khỏi visual state. Trang ngoài overscan vẫn giữ page bounds,
  model, selection và ink data; chỉ paper details, PDF bitmap và embedded workspace visual bị bỏ.
  Focus/selection không được tự đổi khi materialize lại.
- Snapshot autosave phải được clone trên UI thread, sau đó chỉ snapshot bất biến được chuyển sang
  worker. Atomic file replace đã bắt đầu thì không hủy giữa chừng. UI chỉ báo Saved nếu revision
  hoàn tất vẫn bằng revision đã chụp; nếu không sẽ giữ trạng thái Dirty/More changes to save.
- Schema tương lai lớn hơn app hiện tại bị từ chối bằng thông báo có thể hành động và tuyệt đối
  không ghi lại file. Unknown field chỉ được round-trip khi schema nằm trong dải app hiểu được;
  đây an toàn hơn việc âm thầm mở rồi phá semantics của phiên bản mới.
- Mục tiêu 16 ms là budget profiling trên máy tham chiếu, không phải assertion timing cứng trong
  CI. Automated tests kiểm tra tính bị chặn (bounded window/history/cache), đúng revision và tính
  nguyên tử; benchmark riêng ghi p50/p95 cùng cấu hình máy.

### 2.1 Định Vị Kiến Trúc & Ranh Giới Module (Decoupled Modular Architecture)
Trước Phase 8, toàn bộ logic giao diện, quản lý công cụ, hit-testing, điều hướng trang, nét mực và lưu trữ bị dồn nén nguyên khối trong `MainWindow.xaml.cs` và các file partial interaction. Phase 8 tái cấu trúc triệt để thành các module độc lập có ranh giới kiểm thử rõ ràng:

```mermaid
graph TD
    subgraph Presentation Layer [MathNote.Desktop - WPF Shell]
        SHELL[MainWindow & Shell View]
        CANVAS[VirtualizingCanvasContainer]
        INPUT[InputManager & Gesture Dispatcher]
        ADORNER[Adorner & Selection Chrome Overlay]
    end

    subgraph Interaction & State [MathNote.Desktop.Interactions]
        TOOL_STATE[ToolStateManager & Tool Catalog]
        SEL_SERVICE[SelectionService & Multi-select State]
        VIEWPORT_STATE[ViewportController & Smooth Navigation]
    end

    subgraph Application & Command Layer [MathNote.Application]
        CMD_EXEC[DocumentCommandExecutor & HistoryManager]
        RECOMP_SVC[DependencyRecomputationService]
        BG_WORKER[BackgroundWorkerPipeline]
    end

    subgraph Core Domain [MathNote.Domain]
        DOC[NoteDocument & PageCollection]
        DAG[DependencyGraph & CycleDetector]
    end

    SHELL --> TOOL_STATE
    SHELL --> SEL_SERVICE
    CANVAS --> INPUT
    CANVAS --> ADORNER
    INPUT --> TOOL_STATE
    TOOL_STATE --> CMD_EXEC
    CMD_EXEC --> DOC
    CMD_EXEC --> DAG
    CMD_EXEC --> RECOMP_SVC
    RECOMP_SVC --> CANVAS
```

#### Quy Tắc Tách Rời (Separation Contracts):
1. **Presentation $\to$ Application**: Tầng giao diện WPF (`MainWindow`, UserControl) không bao giờ trực tiếp sửa đổi danh sách đối tượng trong `NoteDocument`. Mọi thao tác bắt buộc thông qua `IDocumentCommandExecutor`.
2. **Domain Thuần C#**: `MathNote.Domain` tuyệt đối không tham chiếu bất kỳ thư viện WPF nào (`System.Windows`, `DependencyObject`, `Dispatcher`).
3. **Dispatcher Independence**: Các phép tính toán hình học, đồ thị và tuần tự hóa ZIP chạy hoàn toàn trên Background ThreadPool. Chỉ việc đẩy dữ liệu hiển thị đã chuẩn bị xong (render visual primitives) mới gửi về UI Dispatcher.

---

### 2.2 Kiến Trúc Ảo Hóa Trang & Trải Nghiệm Điều Hướng Mượt Mà (Page Virtualization & Continuous Canvas UX)
Khi người dùng làm việc với sổ tay dày (50 đến 100+ trang hoặc sách giáo khoa PDF nhập khẩu), việc render đồng thời toàn bộ visual của các trang sẽ gây tràn RAM và sụt giảm khung hình nghiêm trọng. Phase 8 thiết kế cơ chế ảo hóa trang liên tục kết hợp trải nghiệm cuộn mượt mà:

```
                              [ VÙNG KHUNG NHÌN VIEWPORT HIỆN TẠI ]
                                 +--------------------------------+
                                 |  TRANG N-1 (Vùng đệm trước)     | <-- Materialized (Pre-rendered)
     Overscan Buffer (1.5 trang) |  +--------------------------+  |
                                 |  |                          |  |
                                 |  |  TRANG N (Đang xem)      |  | <-- Full Active Interactive
                                 |  |  - Windows Ink Tầng trên |  |     (WPF DrawingVisual + Canvas)
                                 |  |  - Math Entities & Text  |  |
                                 |  |  - Background PDF Bitmap |  |
                                 |  +--------------------------+  |
     Overscan Buffer (1.5 trang) |  TRANG N+1 (Vùng đệm sau)    | <-- Materialized (Pre-rendered)
                                 +--------------------------------+
     Các trang ngoài vùng đệm:   |  TRANG N+2 (Virtual Page)   | <-- Unloaded Visuals!
                                 |  - Chỉ giữ Lightweight Page |     Chỉ chiếm ~2 KB bộ nhớ!
                                 |    Bounds, Guid, PageIndex  |     Giải phóng PDF Bitmap & Visual
```

#### 1. Cơ Chế Ảo Hóa Vùng Đệm (Overscan Windowing):
- **Vùng hoạt động (Active Window)**: Chỉ những trang nằm trong khung nhìn Viewport hiện tại kèm vùng đệm dự phòng (1.5 trang về phía trước và phía sau chiều cuộn) mới được tạo thực thể visual WPF (`DrawingVisual`, `InkCanvas`).
- **Giải phóng tài nguyên trang khuất (Off-screen De-materialization)**: Khi một trang trượt ra ngoài vùng đệm:
  - Giải phóng toàn bộ WPF Visuals, Bitmap Image Cache của trang PDF nền, các kết cấu Direct2D và cache đồ thị.
  - **Bảo toàn trạng thái logic 100%**: Trọng số nét mực (ISF bytes), danh sách thực thể hình học, văn bản và trạng thái lựa chọn (Selection State) vẫn được lưu giữ trọn vẹn trong `PageModel` cấp Domain (chiếm chưa đầy vài KB RAM).
  - Vị trí cuộn (`ScrollAnchor`) được cố định chính xác, người dùng cuộn ngược lại trang sẽ xuất hiện tức thì trong vòng dưới 16ms nhờ việc giải nén bất đồng bộ vùng đệm trước (Async Pre-warming).

#### 2. Trải Nghiệm Cuộn Mượt Mà & Vật Lý Quán Tính (Smooth Continuous Canvas UX):
- **Không ngắt quãng giữa các trang**: Các trang sổ tay xếp chồng liên tục theo chiều dọc với khoảng cách khe 16px bóng đổ nhẹ. Người dùng có thể viết nét mực hoặc đặt hình vẽ ở bất kỳ vị trí nào mà không bị gián đoạn.
- **Vật lý cuộn làm mịn (Exponential Inertia Decay)**:
  Tích hợp bộ điều khiển quán tính mượt mà khi cuộn bằng con lăn chuột hoặc vuốt touchpad:
  $$v(t) = v_0 \cdot e^{-k t}, \quad \text{với hệ số làm mịn } k \text{ tùy chỉnh từ } 0.12 \text{ đến } 0.75$$
- **Nhảy trang thông minh (Smart Jump & Mini-Map Preview)**:
  Thanh cuộn hiển thị nhãn nổi trang hiện tại (VD: `Trang 14 / 85`). Khi rê chuột trên thanh cuộn, một cửa sổ nổi nhỏ (Thumbnail Popup) hiển thị hình thu nhỏ của trang đích trước khi người dùng thả chuột.

---

### 2.3 Kiến Trúc Hoàn Tác Delta & Giao Dịch Tài Liệu (Delta Undo / Document Transaction Engine)
Loại bỏ hoàn toàn cơ chế cũ (chụp toàn bộ bản sao `NoteDocument` nhét vào Stack mỗi lần sửa 1 tọa độ điểm, gây tốn hàng trăm MB RAM và lag giật). Phase 8 thiết lập động cơ hoàn tác dựa trên Command & Delta Transaction:

```csharp
namespace MathNote.Application.Commands;

public interface IDocumentCommand
{
    Guid CommandId { get; }
    string Name { get; }
    long ExpectedRevision { get; }
    long EstimatedBytes { get; }
    void Apply(NoteDocument document);
    void Revert(NoteDocument document);
}

public interface ICompositeDocumentTransaction : IDocumentCommand
{
    IReadOnlyList<IDocumentCommand> ChildCommands { get; }
    void AddChild(IDocumentCommand command);
}
```

#### Hợp Đồng Giao Dịch Hoàn Tác (Undo Transaction Contract):
1. **Lưu trữ biến thiên vi mô (Micro-Delta Storage)**:
   - Thao tác di chuyển 1 điểm chỉ lưu trữ: `MovePointDelta(PointId, OldX, OldY, NewX, NewY)`. Dung lượng cho 1 bước Undo chỉ khoảng 48 bytes (thay vì 5 MB snapshot toàn bộ sổ).
2. **Giao dịch tổ hợp nguyên tử (Atomic Composite Transaction)**:
   - Khi thực hiện một thao tác phức tạp (ví dụ: người dùng kéo rê đỉnh tam giác làm tiếp tuyến, đường tròn ngoại tiếp và bảng biến thiên cùng cập nhật, hoặc thao tác của AI Planner): Toàn bộ tập hợp lệnh con được gói gọn trong 1 `CompositeDocumentTransaction`.
   - **Nguyên tắc "Tất cả hoặc không gì cả" (All-or-Nothing)**: Nếu bất kỳ lệnh con nào thất bại hoặc vi phạm ràng buộc hình học, toàn bộ giao dịch tự động Rollback về trạng thái trước đó. Khi bấm `Ctrl+Z`, toàn bộ chuỗi biến đổi hoàn tác đồng loạt trong 1 lần bấm duy nhất.
3. **Giới hạn bộ nhớ Undo & Dọn dẹp an toàn**:
   - Stack Undo/Redo được giới hạn tối đa 100 bước hoặc trần bộ nhớ tối đa **30 MB**. Khi vượt ngưỡng, các delta cũ nhất tự động được dọn dẹp giải phóng mà không làm hỏng tài liệu hiện tại.

---

### 2.4 Quản Lý Phiên Bản Lược Đồ Tài Liệu & Đường Dẫn Di Trú Tuần Tự (Document Schema & Sequential Migration Pipeline)
Để đảm bảo các file `.mathnote` từ phiên bản cũ nhất (0.5.0) hoặc các phiên bản tương lai luôn mở được mà không bị lỗi crash:

```csharp
namespace MathNote.Domain.Migration;

public interface IDocumentMigrationStep
{
    int FromSchemaVersion { get; }
    int ToSchemaVersion { get; }
    JsonDocument Migrate(JsonDocument sourceJson);
}

public sealed class DocumentMigrationPipeline
{
    private readonly List<IDocumentMigrationStep> _steps = new();

    public JsonDocument UpgradeToLatest(JsonDocument packageJson, int currentAppSchemaVersion)
    {
        int documentVersion = GetSchemaVersion(packageJson);
        while (documentVersion < currentAppSchemaVersion)
        {
            var step = _steps.FirstOrDefault(s => s.FromSchemaVersion == documentVersion)
                ?? throw new NotSupportedException($"Không tìm thấy bước di trú từ schema v{documentVersion} lên v{documentVersion + 1}");

            packageJson = step.Migrate(packageJson);
            documentVersion = step.ToSchemaVersion;
        }
        return packageJson;
    }
}
```

#### Quy Tắc Di Trú Tuần Tự (Migration Invariants):
1. **Di trú theo từng nấc tuần tự ($n \to n+1$)**: Tuyệt đối không viết migration nhảy cóc ($1 \to 4$) gây rủi ro logic; hệ thống luôn chạy tuần tự qua từng bước đã được kiểm thử hồi quy khép kín bằng Test Fixtures.
2. **Bảo tồn trường tương thích không nhận dạng được (Unknown Fields Preservation)**: Với schema nằm trong dải phiên bản ứng dụng hiểu được, thuộc tính JSON chưa nhận dạng được lưu trong `ExtensionData` và ghi nguyên vẹn khi lưu. Schema mới hơn `CurrentVersion` bị từ chối trước deserialize, kèm hướng dẫn dùng MathNote mới hơn; ứng dụng cũ không được phép ghi đè file đó.
3. **Sao lưu tự động trước di trú**: Trước khi nâng cấp file `.mathnote` lên schema mới, hệ thống tự động tạo bản sao lưu an toàn trong thư mục `Backups/` theo mẫu `{documentId:N}-{yyyyMMddHHmmssfff}-{randomGuid:N}.mathnote`.

---

### 2.5 Đồ Thị Phụ Thuộc Toán Học Động & Tái Tính Toán Tăng Dần (Dynamic DAG & Incremental Recompute)
Khi một hình vẽ có hàng trăm điểm và đường phụ thuộc lẫn nhau, việc di chuyển một điểm nguồn không được phép tính lại toàn bộ tài liệu.

```
       [ Điểm A (Di chuyển) ] -------> [ Đoạn thẳng AB ] -------> [ Trung điểm M ]
                 |                                                      |
                 v                                                      v
      [ Đường tròn (A, R) ]                                   [ Điểm quỹ tích P(M) ]
                 |
                 v
   [ Tiếp tuyến tại T ] (Thuộc DAG con của A)
   --------------------------------------------------------------------------------
   [ Tam giác CDE độc lập ]  <-- KHÔNG BỊ ĐÁNH DẤU DIRTY, KHÔNG TÍNH LẠI! (Tiết kiệm CPU)
```

#### Thuật Toán Tái Tính Toán Tăng Dần (Incremental Propagation):
1. **Chỉ số phụ thuộc đảo (Reverse Dependency Index)**:
   Mỗi thực thể lưu danh sách các thực thể đang phụ thuộc vào nó (`Dependents`).
2. **Đánh dấu bẩn theo vết (Dirty Propagation)**:
   Khi thực thể nguồn $A$ di chuyển, hệ thống chỉ duyệt các nhánh con cháu (Descendants) trong DAG bằng Breadth-First Search (BFS) và đánh dấu `IsDirty = true`. Các đối tượng độc lập khác trong trang hoàn toàn không bị ảnh hưởng.
3. **Tái tính toán theo thứ tự sắp xếp tô-pô (Topological Sort Execution)**:
   Toàn bộ danh sách đối tượng bị bẩn được sắp xếp theo thứ tự topo và tính toán lại tuần tự: cha tính trước, con tính sau.
4. **Từ chối chu trình nguyên tử (Cycle Rejection)**:
   Nếu người dùng cố tình thiết lập ràng buộc lặp (ví dụ: $A$ phụ thuộc $B$, $B$ phụ thuộc $C$, $C$ lại quay lại phụ thuộc $A$), thuật toán kiểm tra chu trình DFS chặn đứng lệnh trước khi commit và hiển thị cảnh báo: *"Không thể tạo ràng buộc phụ thuộc vòng lặp."*

---

### 2.6 Tải Nặng Bất Đồng Bộ, Autosave Không Chặn UI & Phản Hồi Trạng Thái (Async Pipeline & Responsive Feedback)
1. **Đường Ống Xử Lý Nền (Background Pipeline)**:
   - Các tác vụ tốn tài nguyên: Xuất PDF, sinh ảnh thumbnail, nạp trang PDF vector độ phân giải cao và tính toán ma trận CAS được chuyển hoàn toàn sang Background ThreadPool với `CancellationToken`.
   - Nếu người dùng chuyển trang hoặc phóng to/thu nhỏ khung nhìn trong lúc background đang tính $\to$ Tác vụ cũ bị hủy ngay lập tức (`CancellationToken.Cancel()`), loại bỏ lãng phí tài nguyên.
2. **Tự Động Lưu Không Tranh Chấp (Race-Free Revision Autosave)**:
   - Khi đến chu kỳ tự động lưu (mặc định mỗi 60 giây hoặc 5 giây sau lần sửa đổi cuối):
     - *Tại UI Thread*: Chụp nhanh một bản sao trạng thái bất biến (Immutable Snapshot Revision) của tài liệu trong thời gian cực ngắn (< 3ms).
     - *Tại Background Thread*: Ghi bản sao đó ra file tạm thời `.mathnote.tmp` $\to$ Nén ZIP $\to$ Hoán đổi nguyên tử (Atomic Replace) vào file chính thức $\to$ Cập nhật chỉ mục SQLite.
     - **Không bao giờ khóa UI thread**: Người dùng vẫn tiếp tục viết mực và thao tác trên sổ tay mượt mà mà không hề bị khựng hay giật khung hình.
3. **Phản Hồi Trạng Thái Trực Quan (UX Status Feedback)**:
   - Thanh trạng thái đáy cửa sổ hiển thị trực quan các biểu tượng:
     - Biểu tượng mây / đĩa xoay nhẹ êm ái: *"Đang tự động lưu..."*
     - Biểu tượng tích xanh: *"Đã lưu vào đĩa lúc 14:25"*
     - Thanh tiến trình mảnh (Indeterminate Progress Bar) nằm sát mép dưới toolbar hiển thị tiến trình khi đang nạp tài liệu lớn hoặc xuất PDF.

## 3. PHASE 9: KIẾN TRÚC GIAO DIỆN HIỆN ĐẠI & TRẢI NGHIỆM NGƯỜI DÙNG (MODERN UI/UX)

### 2.1 Ma Trận Hiện Trạng & Mục Tiêu Triển Khai
| Thành phần | Trạng thái hiện tại (Current Baseline) | Mục tiêu kiến trúc (Target Refinement) |
|---|---|---|
| Theming | Đã có Light/Dark/System/HighContrast qua `ThemeService` và `Themes/` | Bổ sung kiểm thử độ tương phản WCAG 2.1 AA tự động; tách biệt rõ màu giấy khỏi theme |
| Cấu hình UI | `UiPreferencesService` lưu trữ `%LOCALAPPDATA%\MathNote\ui-settings.json` | Chuẩn hóa toàn bộ schema và binding với shell responsive |
| Floating Bar | Đã có `ContextualFloatingBar.cs` cho nét mực và hình học cơ bản | Bổ sung thao tác cho Equation, Image (crop không phá hủy, xoay), clamp viewport bounds |
| Bút & Cảm ứng | `PressureAwareInkCanvas` và `NativeWindowsPen` | Chuẩn hóa hàm áp lực $P_{out}$, chống chạm nhầm lòng bàn tay (Palm Rejection) và làm mịn quán tính |

### 2.2 Hệ Thống Design Tokens (Design System & Theming)
Tách toàn bộ mã màu cứng ra khỏi giao diện, tổ chức thành hệ thống tài nguyên động:
- `Themes/Tokens.xaml`: Kích thước chuẩn, lề, bo góc, thời gian animation.
- `Themes/LightTheme.xaml`: Bảng màu sáng hiện đại chuẩn Windows 11.
- `Themes/DarkTheme.xaml`: Bảng màu tối tương phản sâu, chống mỏi mắt ban đêm.
- `Themes/HighContrastTheme.xaml`: Tuân thủ chuẩn tiếp cận người khiếm thị WCAG 2.1 AA, tham chiếu dynamic system brushes của Windows.

#### Bảng Ánh Xạ Tokens Ngữ Nghĩa (Semantic Tokens)
| Token Key | Light Theme | Dark Theme | High Contrast (Hệ Thống Windows) | Mô tả công dụng |
|---|---|---|---|---|
| `AppBackgroundBrush` | `#F6F8FB` | `#0F172A` | `{DynamicResource {x:Static SystemColors.WindowBrushKey}}` | Nền tổng thể cửa sổ |
| `SurfaceBrush` | `#FFFFFF` | `#1E293B` | `{DynamicResource {x:Static SystemColors.WindowBrushKey}}` | Nền thẻ (cards), panel nổi |
| `SurfaceBorderBrush` | `#E2E8F0` | `#334155` | `{DynamicResource {x:Static SystemColors.WindowTextBrushKey}}` | Viền các khối giao diện (1-2px) |
| `TextPrimaryBrush` | `#0F172A` | `#F8FAFC` | `{DynamicResource {x:Static SystemColors.WindowTextBrushKey}}` | Chữ chính, tiêu đề |
| `TextSecondaryBrush` | `#64748B` | `#94A3B8` | `{DynamicResource {x:Static SystemColors.WindowTextBrushKey}}` | Chữ phụ, hướng dẫn |
| `AccentPrimaryBrush` | `#4F46E5` | `#6366F1` | `{DynamicResource {x:Static SystemColors.HighlightBrushKey}}` | Màu chủ đạo tương tác |
| `AccentHoverBrush` | `#4338CA` | `#4F46E5` | `{DynamicResource {x:Static SystemColors.HighlightBrushKey}}` | Trạng thái hover nút chính |
| `CanvasBackgroundBrush`| `#EBF0F7` | `#0B0F19` | `{DynamicResource {x:Static SystemColors.WindowBrushKey}}` | Nền vùng cuộn chứa các trang |
| `AppPaperPreviewBrush` | `#FFFFFF` | `#1E2533` | `{DynamicResource {x:Static SystemColors.WindowBrushKey}}` | Chỉ dùng làm preview màn hình nếu user bật dark canvas preview |
| `SelectionHaloBrush` | `#A5B4FC` (alpha 0.4)| `#818CF8` (alpha 0.4)| `{DynamicResource {x:Static SystemColors.HighlightBrushKey}}` | Vùng sáng bao quanh đối tượng chọn |

> [!IMPORTANT]
> **Tách biệt màu giấy khỏi App Theme**:
> `AppPaperPreviewBrush` chỉ là tùy chọn hiển thị tạm thời trên màn hình editor. Màu nền giấy thực sự của trang tài liệu (`DocumentPaperColor`) nằm trong model trang sổ tay (`PageModel`). Khi xuất file PDF hoặc in ấn, MathNote **luôn sử dụng `DocumentPaperColor` danh nghĩa**, không tự ý đổi nền giấy sang đen để tránh biến đổi màu mực và làm hỏng chất lượng in ấn.

#### Trình Quản Lý Giao Diện (`IThemeService`)
```csharp
namespace MathNote.Desktop.Services;

public enum AppTheme
{
    Light,
    Dark,
    HighContrast,
    System
}

public interface IThemeService
{
    AppTheme CurrentTheme { get; }
    AppTheme EffectiveTheme { get; }
    void SetTheme(AppTheme theme);
    void ApplySystemTheme();
    event EventHandler<AppTheme>? ThemeChanged;
}
```
*Cơ chế thực thi:*
1. Lắng nghe thay đổi theme từ Windows Registry (`HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize\AppsUseLightTheme`) và sự kiện `SystemEvents.UserPreferenceChanged`.
2. Kiểm tra cờ High Contrast của hệ điều hành qua `SystemParameters.HighContrast`. Khi người dùng bật High Contrast ở cấp Windows, ứng dụng ưu tiên kích hoạt `HighContrastTheme.xaml` để đảm bảo quyền tiếp cận của hệ điều hành.
3. Trong `HighContrastTheme.xaml`, màu sắc sử dụng dynamic resource liên kết với `SystemColors` để tôn trọng theme tương phản mà người dùng cấu hình trong Windows Settings.

### 2.3 Kiến Trúc Shell Đáp Ứng & Lưu Trữ Cấu Hình UI
- Tệp lưu trữ cấu hình giao diện người dùng chính thức trong codebase là:
  `%LOCALAPPDATA%\MathNote\ui-settings.json` (được quản lý bởi `UiPreferencesService`).
- Hỗ trợ lưu trữ kích thước cửa sổ, trạng thái phóng to, độ rộng thanh bên, tốc độ cuộn chuột, đường cong làm mịn và tùy chọn hiển thị thanh công cụ ngữ cảnh.
- Hỗ trợ thanh bên (Sidebar) và bảng thanh công cụ (Inspector) có thể co giãn mượt mà hoặc gập gọn khi độ rộng cửa sổ thu hẹp dưới 1100px.

### 2.4 Thanh Điều Khiển Ngữ Cảnh Nổi (Smart Contextual Floating Command Bar)
Thanh công cụ nổi thu nhỏ (Floating Action Bar) tự động xuất hiện cách mép trên của bounding box đối tượng được chọn 8px:
- **Khi chọn nét mực (Ink Stroke)**: Bảng chọn 5 màu mực nhanh, Slider độ dày, Tẩy nét này, Chuyển đổi thành hình học (Shape Recognition), Cắt/Xoay nét mực.
- **Khi chọn đối tượng hình học (Point, Line, Circle, Conic)**: Đổi màu nét/màu tô, độ dày, hiện/ẩn nhãn (Label), Khóa đối tượng (Lock), Đổi tên đỉnh, Xóa.
- **Khi chọn hộp công thức Equation**: Sửa LaTeX, tăng giảm cỡ chữ, sao chép TeX, gửi vào Scientific Calculator.
- **Khi chọn ảnh**: Công cụ Cắt ảnh không phá hủy (Non-destructive Crop), Xoay ảnh 90°, Khóa tỷ lệ khung hình.

*Animation & Giới hạn khung nhìn:*
- Xuất hiện bằng hiệu ứng `DoubleAnimation` (Opacity 0 $\to$ 1, TranslateY 10px $\to$ 0px) với `CubicEase EaseOut` trong 150ms.
- Tự động clamp tọa độ vào khung nhìn của Canvas (`Rect ViewportBounds`) để không bao giờ bị tràn ra ngoài màn hình.

### 2.5 Trải Nghiệm Mực & Cảm Ứng Bút Chuyên Nghiệp (Stylus & Multi-Touch)
1. **Palm Rejection Kết Hợp (Hybrid)**:
   - Tận dụng `WM_POINTER` (`PT_PEN` vs `PT_TOUCH`). Khi phát hiện đầu bút đang trong cự ly cảm ứng (hover hoặc in-contact), toàn bộ tương tác cảm ứng tay 1 ngón bị vô hiệu hóa vẽ mực, chỉ cho phép cử chỉ phóng to/thu nhỏ (pinch-to-zoom) và cuộn trang 2 ngón tay.
2. **Cơ Chế Đường Cong Lực Bút (Pressure Curve Engine) & Xử Lý Biên An Toàn**:
   - Cung cấp 3 profile: **Mềm (Soft)**, **Cân bằng (Balanced)**, **Chắc tay (Firm)**.
   - Hàm chuẩn hóa áp lực kèm bộ bảo vệ chia cho 0:
     $$P_{norm} = \begin{cases} 0.5, & \text{nếu } P_{max} \le P_{min} \\ \text{Clamp}\left(\frac{P_{in} - P_{min}}{P_{max} - P_{min}}, 0.0, 1.0\right), & \text{ngược lại} \end{cases}$$
     $$P_{out} = (P_{norm})^\gamma, \quad \text{với } \gamma = 0.65 \text{ (Soft)}, \; \gamma = 1.0 \text{ (Balanced)}, \; \gamma = 1.6 \text{ (Firm)}$$
3. **Smooth Scroll & Inertia Physics**:
   - Khi cuộn chuột hoặc vuốt trên touchpad đa điểm, trang trượt mượt mà theo hàm giảm dần lũy thừa: $v(t) = v_0 \cdot e^{-k t}$, loại bỏ gián đoạn giữa các trang.

### 2.6 Responsive, Accessibility, HiDPI Và Điều Hướng

- Toolbar dùng overflow menu theo nhóm công cụ, không cắt mất command ở cửa sổ hẹp; kích thước tối thiểu phải giữ được canvas và command chính.
- Sidebar và inspector resize/collapse độc lập, được lưu trong `ui-settings.json`; restore phải clamp theo working area hiện tại thay vì tin tuyệt đối tọa độ màn hình cũ.
- F6 chuyển lần lượt giữa title bar, toolbar, sidebar, canvas và inspector. Mọi command chính có keyboard path, visible focus và `AutomationProperties.Name` đã localization.
- Text scale từ 85% đến 150% không làm clip nhãn, dialog hoặc flyout. High Contrast dùng `SystemColors`, bao gồm `HighlightTextBrushKey`, disabled/focus/error tokens.
- Popup, selection handle và hit-test được đổi tọa độ đúng theo per-monitor DPI; khi cửa sổ chuyển màn hình, adorner được reposition sau `DpiChanged`.
- Image editing là non-destructive: source asset bất biến, crop rectangle chuẩn hóa, rotation, aspect mode và reset-to-original đều persist/undo/export được.
- Pointer capture loss, stylus leaving window và app deactivation phải kết thúc/cancel gesture an toàn, không để tool mắc kẹt.
- `UiPreferences` lưu riêng mouse-wheel speed, precision-touchpad speed, smooth-scroll strength, guidance enabled và guidance duration; thay đổi preview tức thời và có Reset.

### 2.7 Phase 9 Acceptance Matrix

- Light/Dark/System/High Contrast qua screenshot/contrast checks cho normal, hover, pressed, disabled, focus, selected và validation error.
- Keyboard-only hoàn thành được open note, đổi tool, chọn/xóa object, save và export.
- Mixed-DPI 100/125/150/200%, multi-monitor và minimum window size không làm lệch canvas/popup.
- Mouse, touchpad, touch và pen có test tương đương; physical-device matrix bổ sung cho hành vi không thể mô phỏng tin cậy.
- Crop/rotate/theme/preferences save-reopen giữ nguyên và không thay đổi màu giấy danh nghĩa khi export.

---

## 4. PHASE 10: KIẾN TRÚC KIỂM THỬ TỰ ĐỘNG, BENCHMARK & BẢO MẬT PHÁT HÀNH (QA, BENCHMARK & SECURE DISTRIBUTION)

### 3.1 Khung Kiểm Thử Tự Động Giao Diện (Automated UI Testing Framework)
Tách riêng project `tests/MathNote.UITests` sử dụng **FlaUI.UIA3** (dựa trên Windows UI Automation API):
- Kiểm thử luồng khởi động và mở lại sổ gần nhất.
- Kiểm thử dựng hình học: Click dựng đoạn thẳng -> Di chuyển điểm đầu -> Xác minh tọa độ điểm cuối và trung điểm cập nhật chuẩn xác.
- Kiểm thử vẽ mực ảo (Simulated Stylus Input) qua injection `WM_POINTER` events.
- Kiểm thử chuyển đổi ngôn ngữ runtime không làm vỡ giao diện (Không bị clip chữ, không tràn toolbar).

### 3.2 Khung Kiểm Thử Phục Hồi Lỗi & Chống Mất Dữ Liệu (Fault-Injection Testing)
Xây dựng bộ test suite `MathNote.RecoveryTests`:
- **Simulated Power Failure / Crash**: Tiến hành ngắt tiến trình đột ngột trong khi hàm `SaveAsync` đang ghi dữ liệu. Kiểm tra cơ chế sao lưu 3 bản đầy đủ trong thư mục `Backups/` (theo định dạng chuẩn hiện tại `{documentId:N}-{yyyyMMddHHmmssfff}-{randomGuid:N}.mathnote`) có tự động khôi phục và bảo toàn dữ liệu không.
- **Corrupted Zip / Manifest**: Bơm dữ liệu hỏng vào package, kiểm tra `LocalNoteStore` phát hiện ngoại lệ an toàn, cách ly file hỏng và hiển thị thông báo cứu hộ.

### 3.3 Phương Pháp Đo Hiệu Năng & Tiêu Chuẩn CI Gate (Performance Budgets & Benchmarking)
Để tránh sai lệch môi trường và đảm bảo kết quả tái lập được, MathNote tách biệt:
1. **Functional / Correctness CI**: Chạy trên mọi GitHub Actions runner chuẩn (Windows Server VM).
2. **Hardware Benchmark Profile (Dedicated Benchmark Runner)**:
   - Cấu hình máy chuẩn: Windows 11 x64, 4 Cores / 8 Threads @ 3.0GHz, 16GB RAM, SSD NVMe, Màn hình Full HD @ 100% DPI.
   - Phương thức đo lường: Chạy kiểm thử lặp lại tối thiểu 10 lần (10 iterations), tính kết quả theo **Median (p50)** và **95th Percentile (p95)**.
   - Đo lường Cold Start (khởi động lần đầu khi OS chưa cache assembly) và Warm Start (mở sổ tay khi process đã chạy).
   - Ngưỡng đánh giá CI: Cảnh báo hồi quy nếu chỉ số p95 tăng quá **15% so với baseline cùng máy**, kèm trần tuyệt đối:
     - **Bộ nhớ RAM tĩnh (Baseline Memory)**: Không vượt quá **180 MB**.
     - **Bộ nhớ RAM tải nặng (100 trang + 50 trang PDF import + 10,000 nét mực)**: Không vượt quá **450 MB** nhờ cơ chế ảo hóa giải phóng trang ngoài tầm nhìn (`VirtualizingCanvasContainer`).
     - **FPS Render**: Tối thiểu **58 FPS** ổn định trong thao tác Pan/Zoom liên tục trên màn hình 60Hz.

### 3.4 Quy Trình Ký Số, Xác Thực & Tự Động Cập Nhật An Toàn (Secure Distribution & Updater)
Để loại bỏ triệt để vấn đề chữ ký tự tham chiếu (self-reference) và ngăn chặn tấn công giả mạo cập nhật (MitM, DNS spoofing):
1. **Ký Số Bản Quyền (Authenticode Signing)**:
   - Toàn bộ file thực thi (`.exe`, `.dll`) và installer Inno Setup được ký số bằng chứng chỉ số Authenticode (SHA-256 with RFC-3161 Timestamping). Trước khi thực thi bất kỳ installer nào tải về, ứng dụng kiểm tra chữ ký WinTrust Authenticode thông qua Win32 API `WinVerifyTrust`.
2. **Kiến Trúc Chữ Ký Tách Rời (Detached Signature Architecture)**:
   - File cấu hình cập nhật `version.json` **hoàn toàn không chứa trường signature bên trong**:
     ```json
     {
       "version": "1.0.0",
       "releaseDate": "2026-11-01T00:00:00Z",
       "minSupportedVersion": "0.8.0",
       "channel": "stable",
       "installerUrl": "https://github.com/kevin1238874/MathNote/releases/download/v1.0.0/MathNote-Setup.exe",
       "sha256": "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
       "installerSizeBytes": 45218900,
       "keyId": "mathnote-release-2026",
       "releaseNotesVi": "Bản cập nhật lớn: Tích hợp máy tính khoa học và thư viện dự án.",
       "releaseNotesEn": "Major update: Integrated scientific calculator and project library."
     }
     ```
   - Chữ ký số tách rời được lưu trong file riêng: `version.json.sig` (chứa Base64 chuỗi ký Ed25519 được tính trên toàn bộ byte chuẩn hóa theo chuẩn RFC 8785 JSON Canonicalization Scheme - JCS của `version.json`).
   - Public Key Ed25519 được **ghim cứng (pinned)** trực tiếp trong mã nguồn `MathNote.Desktop.Updater`.
3. **Quy Tắc So Khớp Phiên Bản & Chống Hạ Cấp (Strict SemVer Anti-Downgrade)**:
   - Sử dụng thư viện phân tích cú pháp Semantic Versioning chuẩn (hỗ trợ `Major.Minor.Patch-Prerelease+BuildMetadata`), tuyệt đối không so sánh chuỗi hoặc dùng `System.Version` vì sẽ xử lý sai phần prerelease (ví dụ: `1.0.0-rc.1` phải nhỏ hơn `1.0.0`).
   - Phiên bản mới bắt buộc phải thỏa mãn: `SemVer.Parse(newVersion) > SemVer.Parse(currentVersion)`. Từ chối cập nhật nếu phiên bản nhỏ hơn hoặc bằng để chống tấn công replay / rollback.
4. **Quy Trình Tải & Cài Đặt**:
   - Tải file vào thư mục cách ly `%LOCALAPPDATA%\MathNote\Updates\temp_{guid}.exe` với giới hạn dung lượng tải tối đa (MaxDownloadSize = 200MB) và hỗ trợ `CancellationToken`.
   - Bước 1: Tải `version.json` và `version.json.sig`. Xác thực chữ ký Ed25519 với Public Key được ghim.
   - Bước 2: Tải installer, so khớp mã băm SHA-256 từng block và kiểm tra `WinVerifyTrust`.
   - Bước 3: Hỏi xác nhận người dùng -> Khởi chạy installer và thoát ứng dụng an toàn. Không bao giờ can thiệp vào thư mục dữ liệu ghi chú của người dùng.

### 3.5 Ma Trận Kiểm Thử Phase 10

1. **UI automation**:
   - Startup, Library/editor navigation, page create/delete/reorder, ink select/transform/delete, geometry construction, graph pan/zoom, clipboard, undo/redo, save/reopen và PDF export.
   - Dùng stable AutomationId thay vì phụ thuộc text đã localization hoặc tọa độ tuyệt đối.
   - Test chạy trên dữ liệu tạm riêng; không đọc/ghi `%LOCALAPPDATA%\MathNote` thật của runner/user.
2. **Input validation**:
   - Mouse path và keyboard path chạy trong CI.
   - Stylus pressure, tilt, palm rejection và precision touchpad dùng physical-device matrix có ghi model driver/Windows build; test mô phỏng không được thay thế tuyên bố phần cứng.
3. **Fault injection**:
   - Kill process tại từng commit point của autosave/package replace/index update.
   - Corrupt ZIP, manifest, SQLite index, asset và backup.
   - Disk full, read-only directory, access denied, locked file, path too long và asset unavailable.
   - Mỗi case phải bảo toàn last-known-good package và hiển thị recovery result có thể hiểu được.
4. **Performance**:
   - Ghi cold/warm startup, open, page switch, save, export, undo memory, p50/p95 frame time và dropped frames.
   - 58 FPS là tolerance cho target 60 Hz; high-refresh dùng frame-time budget riêng và không được suy diễn từ kết quả 60 Hz.
   - Baseline chỉ so trên cùng hardware profile; hosted runner chỉ làm correctness gate.

### 3.6 Artifact, Installer Và Release Contract

- Một nguồn version duy nhất điều khiển `Version`, `AssemblyVersion`, `FileVersion`, Inno Setup, tag, artifact name và update manifest. CI fail nếu bất kỳ giá trị nào lệch.
- Mỗi release tạo cả installer và portable ZIP, kèm SHA-256 checksum file, SBOM SPDX/CycloneDX và release notes.
- Pipeline kiểm tra clean install, upgrade từ stable liền trước, uninstall không xóa user notebooks/settings và portable startup trên máy sạch.
- Release hỗ trợ `stable` và `prerelease`; app không tự chuyển channel và không downgrade.
- Job theo tag phải idempotent: không ghi đè/move tag đã phát hành; rerun có thể tiếp tục upload artifact còn thiếu sau khi xác minh hash.
- Authenticode signing chỉ bật khi secret/certificate tồn tại trong protected release environment. Pull request từ fork không được tiếp cận signing secrets.
- Release checklist gồm license inventory, privacy impact, supported Windows matrix, migration compatibility, manual pen checks và tải/cài artifact công khai lần cuối.

### 3.7 Updater Failure, Key Lifecycle Và Rollback

- Manifest có `keyId`; app mang key ring versioned để hỗ trợ rotation. Key bị revoke phải được chặn dù signature hợp lệ.
- JCS canonicalization và Ed25519 verification có fixed test vectors; signature, size, SHA-256 và Authenticode đều phải đạt trước khi hỏi cài.
- Download ghi vào `.partial`, giới hạn kích thước, hỗ trợ timeout/cancel/resume an toàn và atomic rename sau verify.
- Nếu installer fail hoặc app mới không hoàn tất health check, giữ installer/log và hướng dẫn phục hồi; không xóa bản cài cũ hoặc dữ liệu người dùng.
- Update state machine persist các bước `Discovered -> Downloading -> Verified -> AwaitingConsent -> Installing -> Completed/Failed`, cho phép restart không chạy installer hai lần.
- SmartScreen reputation được mô tả trung thực: chữ ký hợp lệ không bảo đảm hết cảnh báo ngay lập tức.

### 3.8 Phase 10 Exit Gate

Phase 10 chỉ hoàn tất khi UI/recovery/performance suites chạy lặp lại được; installer và portable artifact cùng version, signed/checksummed/SBOM; upgrade/uninstall/update-recovery đã kiểm chứng; và một tag sạch có thể tạo GitHub Release tái lập. Nếu chưa có chứng chỉ ký thương mại, release phải ghi rõ unsigned limitation và không tuyên bố vượt SmartScreen.

---

## 5. PHASE 11: HỢP NHẤT KHÔNG GIAN TOÁN HỌC & ĐỒ THỊ 2D (UNIFIED GRAPH & MATH OBJECTS)

### 4.1 Mô Hình Thực Thể Toán Học Hợp Nhất (Thuần Domain, Tách Rời WPF)
Để đảm bảo tính độc lập kiến trúc của `MathNote.Domain`, toàn bộ các cấu trúc hình học không sử dụng `System.Windows.Rect` của presentation layer mà sử dụng kiểu struct thuần domain:

```csharp
namespace MathNote.Domain;

public readonly record struct BoundsD(double X, double Y, double Width, double Height)
{
    public bool Contains(double px, double py) =>
        px >= X && px <= X + Width && py >= Y && py <= Y + Height;
}

public interface IMathEntity
{
    Guid Id { get; }
    Guid PageId { get; }
    string Name { get; }
    bool IsVisible { get; }
    bool IsLocked { get; }
    int ZIndex { get; }
    IReadOnlyList<Guid> Dependencies { get; }
    BoundsD BoundingBox { get; }
    void Invalidate();
    void Recompute(MathContext context);
}
```

### 4.2 Kế Hoạch Di Trú Thực Thể & GraphWidget Đầy Đủ (Object Migration Mapping)
Để bảo toàn 100% dữ liệu của `GraphWidget` (bao gồm mọi hàm số, phép biến đổi đồ thị, thanh trượt, đối tượng phân tích giải tích và khung nhìn viewport), quá trình nâng cấp di trú phân tách như sau:

| Đối tượng cũ trong `NoteDocument.cs` | Thực thể mới trong Phase 11 | Quy tắc chuyển đổi trường dữ liệu (Field-by-Field Mapping) |
|---|---|---|
| `GeometryPoint` | `PointEntity` | Giữ nguyên `Id`, `X`, `Y`. Gán `Binding = Free` nếu điểm tự do, hoặc `OnCurve` / `Intersection` nếu có phụ thuộc. Giữ `Label`, `Color`, `Size`, `ShowLabel`. |
| `GeometryItem (Segment/Line)` | `GeometricFigureEntity` | `Vertices = [StartPointId, EndPointId]`. Giữ nguyên màu vẽ, độ dày và nhãn hiển thị. |
| `GeometryItem (Circle/Polygon)` | `GeometricFigureEntity` | Đường tròn: `Vertices = [CenterPointId, RadiusPointId]`. Đa giác: giữ nguyên thứ tự đỉnh khép kín. |
| `GraphWidget (Container)` | `GraphWorkspaceEntity` | Giữ nguyên `GraphWidget.Id`. Lưu trữ `XMin, XMax, YMin, YMax`, vị trí/kích thước widget trên trang (`X, Y, Width, Height`), trạng thái lưới trục (`ShowAxes, ShowGrid`), khóa (`IsLocked`) và hiển thị (`IsVisible`). |
| `GraphWidget.Expressions[i]` | `CurveEntity` | Mỗi hàm số trở thành một `CurveEntity` độc lập. Giữ nguyên `GraphExpression.Id`. Liên kết `WorkspaceId = GraphWidget.Id`. Giữ nguyên `Name`, `Expression`, `Color`, `Thickness`, `IsVisible`, `TransformKind`, `SourceExpressionId`, `InnerExpressionId`, `HorizontalShift`, `VerticalShift`, `HorizontalScale`, `VerticalScale`. |
| `GraphWidget.Sliders[i]` | `ParameterEntity` | Giữ nguyên `GraphSlider.Id`. Liên kết `WorkspaceId = GraphWidget.Id`. Giữ nguyên `Name` (tên biến tham số như $m, a$), `Value`, `Minimum`, `Maximum`, `Step`. |
| `GraphWidget.Analysis[i]` | `AnalysisEntity` | Giữ nguyên `GraphAnalysisObject.Id`. Liên kết `WorkspaceId = GraphWidget.Id`. Giữ nguyên `Kind` (Point, Root, Extremum, Intersection, Integral, Derivative, Inflection, Asymptote), `FirstExpressionId`, `SecondExpressionId`, `X`, `Y`, `EndX`, `Label`, `Color`, `IsVisible`. |
| Widget không nhận dạng được | `UnknownMathEntityFallback` | Lưu trữ JSON thô (`RawJsonData`), loại thực thể ban đầu (`OriginalTypeDiscriminator`) và phiên bản lược đồ nguồn (`SourceSchemaVersion`) để bảo toàn khi mở chéo phiên bản (Forward Compatibility). |

### 4.3 Tương Tác Hai Chiều & Bộ Tìm Giao Điểm Đa Chiến Lược
1. **Điểm Thuộc Đồ Thị ($P \in f(x)$)**:
   - Cho phép người dùng bấm công cụ *Point on Object* lên đường cong $y = f(x)$. Điểm $P$ có hoành độ $x_P$ tự do di chuyển (bằng cách kéo chuột), và tung độ tự động tính: $y_P = f(x_P)$.
2. **Tiếp Tuyến & Pháp Tuyến Động**:
   - Dựng tiếp tuyến tại điểm $P(x_0, f(x_0))$: Tính hệ số góc $k = f'(x_0)$ bằng đạo hàm giải tích (hoặc vi phân số sai phân hữu hạn chính xác cao $k = \frac{f(x_0+h) - f(x_0-h)}{2h}$). Phương trình tiếp tuyến $y - f(x_0) = k(x - x_0)$ được render như một `Line` hình học thực thụ và tự xoay khi kéo rê điểm $P$.
   - Dựng pháp tuyến: Đường thẳng vuông góc với tiếp tuyến tại tiếp điểm, có hệ số góc $k_n = -1/k$ (nếu $k \neq 0$).
3. **Bộ Tìm Giao Điểm Đa Chiến Lược & Tính Toán Sai Số Chuẩn Thứ Nguyên (Dimensional Consistency)**:
   Để đảm bảo tính đúng đắn toán học không bị ảnh hưởng bởi DPI màn hình và mức độ zoom, toàn bộ các ngưỡng sai số được phân tách rõ ràng theo thứ nguyên:

   ```text
   // Dùng WPF device-independent pixels (DIP), không dùng physical pixels,
   // để đổi DPI không tự làm thay đổi solver tolerance.
   unitsPerDipX = (XMax - XMin) / viewportWidthDip
   unitsPerDipY = (YMax - YMin) / viewportHeightDip
   worldScaleX = max(1, abs(XMin), abs(XMax), abs(XMax - XMin))
   worldScaleY = max(1, abs(YMin), abs(YMax), abs(YMax - YMin))

   // 1. Ngưỡng hội tụ tọa độ hoành độ X (Đơn vị: World Units X)
   rootXTolerance       = max(1e-12 * worldScaleX, 0.05 * unitsPerDipX)
   dedupeXTolerance     = max(rootXTolerance * 4, 1e-10 * worldScaleX)

   // 2. Ngưỡng phần dư tung độ Y (Đơn vị: World Units Y)
   residualYTolerance   = max(1e-12 * worldScaleY, 0.05 * unitsPerDipY)

   // 3. Ngưỡng đạo hàm tiếp xúc (Không thứ nguyên - Dimensionless)
   slopeTolerance       = max(1e-10 * worldScaleY / worldScaleX,
                              0.02 * unitsPerDipY / unitsPerDipX)

   // 4. Ngưỡng bắt điểm trên màn hình phục vụ UI Hit-testing
   screenHitToleranceX  = hitTargetDip * unitsPerDipX
   screenHitToleranceY  = hitTargetDip * unitsPerDipY
   ```

   - **Tầng 1 (Giải tích - Analytic Solver)**:
     - Ưu tiên giải tích cho đường thẳng - đường thẳng (chuẩn hóa $L_2$ để kiểm tra điều kiện gần song song), đường thẳng - đường tròn, đường thẳng - conic, đường tròn - đường tròn.
   - **Tầng 2 (Phân đoạn thích ứng & Phân tích điểm dừng)**:
     - Phân tích miền xác định của hàm sai phân $h(x) = f(x) - g(x)$. Loại trừ tiệm cận và gián đoạn.
     - Chia nhỏ miền tìm kiếm dựa trên độ cong và dấu của đạo hàm $h'(x)$ để xác định các khoảng chứa điểm dừng.
   - **Tầng 3 (Sign-Change Bracketing & Brent-Dekker)**:
     - Trên các khoảng đổi dấu $h(a) \cdot h(b) < 0$, áp dụng Brent-Dekker với ngưỡng dừng `rootXTolerance`.
   - **Tầng 4 (Nghiệm tiếp xúc & Cực tiểu đa khoảng)**:
     - Tối ưu tìm cực tiểu $|h(x)|$ trên từng khoảng riêng biệt. Chỉ công nhận nghiệm tiếp xúc nếu thỏa mãn đồng thời:
       $$|h(x^*)| < \text{residualYTolerance} \quad \text{và} \quad |h'(x^*)| < \text{slopeTolerance}$$
     - Khử trùng lặp các nghiệm tìm được bằng `dedupeXTolerance`.

### 4.4 Bảng Biến Thiên Sống & Biên Giới Năng Lực (Live Variation Table & Capability Boundary)
1. **Ngữ Pháp Hàm Số Được Hỗ Trợ (Supported Grammar)**:
   - Hỗ trợ giải tích đầy đủ (Symbolic-First): Đa thức bậc $\le 4$, phân thức hữu tỉ bậc nhất/bậc nhất, bậc hai/bậc nhất, hàm trùng phương, hàm căn thức cơ bản và lượng giác đơn trục.
   - Phân loại dấu đạo hàm $f'(x)$ chính xác bằng định lý dấu đa thức / phân thức đại số.
2. **Biên Giới Thất Bại & Cơ Chế Dự Phòng (Failure Boundary & Fallback)**:
   - Đối với các hàm siêu việt phức tạp, hàm từng đoạn (piecewise), chứa trị tuyệt đối hoặc hàm tham số không thể giải nghiệm đạo hàm chính xác: Hệ thống tự động chuyển sang phân tích số (Numeric Analysis) trên khoảng hiển thị hữu hạn ($x \in [-50, 50]$), lấy mẫu đạo hàm sai phân và tìm cực trị số.
   - Nếu số điểm tới hạn vượt quá **20 điểm** hoặc hàm số dao động vô hạn: Bảng biến thiên từ chối dựng đồ hình vô hạn, hiển thị thông báo trạng thái rõ ràng giữa màn hình: *"Hàm số có quá nhiều điểm tới hạn trên miền khảo sát hoặc không thể xác định dấu đạo hàm giải tích."*

### 4.5 Hoàn Thiện Workflow Graph Và Object Lifecycle

- **Tangent/Normal**: Form chọn function và điểm/x-value; output là linked line entity. Normal từ chối khi tangent/normal không xác định và mô tả nguyên nhân.
- **Domain/Range**: Form có interval hữu hạn/vô hạn, endpoint open/closed và assumptions. Kết quả lưu structured interval set, không chỉ string.
- **Trace Point**: Điểm kéo được trên function, giữ parameter $x$ làm source of truth; label tọa độ dùng math layout và cập nhật theo dependency graph.
- **Bounded Numerical Solver**: Người dùng chọn function/equation, interval, tolerance và giới hạn iteration. Trả `Converged`, `NoBracket`, `DomainError`, `IterationLimit` hoặc `Cancelled`, không trả nghiệm đoán im lặng.
- **Restored Analysis Tools**: Roots, Inflections và Asymptotes chỉ bật khi solver tương ứng có failure contract, option form, dependency lifecycle và regression tests.
- **Không còn Clear Results toàn cục**: Mỗi calculated entity có visibility/delete/style riêng; xóa source yêu cầu cascade preview hoặc từ chối nếu dependent cần giữ.
- **Value/Variation Tables**: Là linked notebook entities. Source thay đổi thì refresh; `Detach` biến thành editable static table qua một undoable command. Undefined value, one-sided limit và uncertain numeric result có cell state riêng, không dùng ký tự mơ hồ.
- **Graph Authoring Panel**: Ba vùng Expressions, Objects và Analysis; form mở với selection hiện tại, preview toán học trực tiếp, lỗi đặt cạnh field và thông báo failure nổi bật. Toàn bộ dùng được bằng keyboard ở narrow width.
- **LaTeX/Math Layout**: Parser lưu canonical expression riêng với user input; renderer không được dùng chuỗi plain-text như source of truth.

### 4.6 Unified Entity Ownership, Serialization Và Migration Gate

- Mọi entity có `PageId`, optional `WorkspaceId`, stable type discriminator, entity schema version, style, placement, visibility, lock và revision.
- Mỗi vùng vẽ hình học chèn vào trang có `WorkspaceId` riêng và có thể mở lại để chỉnh sửa như một vùng đồ thị. Mỗi điểm và hình mới thuộc vùng đang mở. Bộ sinh nhãn, kiểm tra trùng tên, tra cứu theo tên và thao tác chọn đều giới hạn trong vùng đó. Hai vùng trên cùng trang có thể cùng dùng `A`, `B`, `C`.
- Các phép dựng giữ tham chiếu bằng ID ổn định trong cùng vùng. Đồ thị và hình học dùng chung mô hình nên có thể tham gia cùng phép dựng khi ở trong cùng workspace.
- `ParameterEntity` và `AnalysisEntity` thuộc workspace rõ ràng; shared parameter phải là loại entity riêng có explicit references.
- Delete workspace mặc định hiển thị dependent count và xóa composite; không để orphan curve/analysis.
- Migration tạo ID map, remap toàn bộ dependency, kiểm tra dangling/cycle rồi mới commit. Unknown entity giữ raw payload + original discriminator/schema.
- Khi mở ghi chú cũ có hình vẽ trực tiếp trên giấy, giữ nhãn, vị trí hiển thị và các liên kết phụ thuộc của hình đã lưu.
- Fixture bắt buộc: nhiều expressions, chained transform, sliders, intersection, derivative/integral, value/variation tables, undo, save/reopen và export.
- Kiểm thử hai vùng trên cùng trang đều có `A`, `B`, `C`. Kéo điểm hoặc hoàn tác trong một vùng chỉ tác động lên hình và các đối tượng phụ thuộc của vùng đó. Lưu và mở lại vẫn giữ cả hai bộ nhãn và liên kết.
- Heavy sampling/analysis chạy background với cancellation/revision; visual chỉ nhận immutable primitives trên UI thread.

**Phase 11 exit gate:** toàn bộ workflow graph 2D hoạt động trên unified object model, tương tác được với geometry, linked output cập nhật đúng, undo/save/reopen/export không mất dependency và Statistics vẫn nằm ngoài phase này.

---

## 6. PHASE 11.1: HÌNH HỌC PHẲNG NÂNG CAO & CONIC (ADVANCED GEOMETRY ENGINE)

### 5.1 Động Cơ Đường Conic Hoàn Thiện
Triển khai phương trình tổng quát dạng ma trận đối xứng bậc hai:
$$Ax^2 + Bxy + Cy^2 + Dx + Ey + F = 0$$
$$\mathbf{x}^T \mathbf{M}_{3\times 3} \mathbf{x} = 0, \quad \text{với } \mathbf{M}_{3\times 3} = \begin{pmatrix} A & B/2 & D/2 \\ B/2 & C & E/2 \\ D/2 & E/2 & F \end{pmatrix}$$

#### 1. Thuật Toán Chuẩn Hóa Hartley & Nullspace SVD Cho 5 Điểm
Để thuật toán ổn định ở mọi tỉ lệ tọa độ (dù là tọa độ vi mô $10^{-4}$ hay thiên văn $10^5$), MathNote áp dụng quy trình chuẩn hóa tọa độ kiểu Hartley trước khi phân tích SVD:
1. **Chuẩn hóa tọa độ điểm (Hartley Normalization)**:
   - Tính trọng tâm: $\bar{x} = \frac{1}{5}\sum_{i=1}^5 x_i, \; \bar{y} = \frac{1}{5}\sum_{i=1}^5 y_i$.
   - Tính khoảng cách RMS trung bình tới trọng tâm: $d_{rms} = \sqrt{\frac{1}{5}\sum_{i=1}^5 ((x_i - \bar{x})^2 + (y_i - \bar{y})^2)}$.
   - Nếu $d_{rms} < 10^{-12}$: Ném lỗi dữ liệu trùng điểm `CoincidentPointsException`.
   - Ma trận chuẩn hóa $\mathbf{T}$:
     $$\mathbf{T} = \begin{pmatrix} \frac{\sqrt{2}}{d_{rms}} & 0 & -\frac{\sqrt{2}\bar{x}}{d_{rms}} \\ 0 & \frac{\sqrt{2}}{d_{rms}} & -\frac{\sqrt{2}\bar{y}}{d_{rms}} \\ 0 & 0 & 1 \end{pmatrix}, \quad \tilde{\mathbf{x}}_i = \mathbf{T} \mathbf{x}_i$$
2. **Giải Nullspace trên ma trận chuẩn hóa $\tilde{\mathbf{D}}_{5\times 6}$**:
   - Lập ma trận $\tilde{\mathbf{D}}$ từ các tọa độ đã chuẩn hóa $(\tilde{x}_i, \tilde{y}_i)$.
   - Chạy phân tích SVD: $\tilde{\mathbf{D}} = \mathbf{U} \boldsymbol{\Sigma} \mathbf{V}^T$.
   - Vector hệ số chuẩn hóa $\tilde{\mathbf{c}} = [\tilde{A}, \tilde{B}, \tilde{C}, \tilde{D}, \tilde{E}, \tilde{F}]^T$ là cột thứ 6 của ma trận $\mathbf{V}$.
   - Kiểm tra điều kiện kỳ dị tương đối: $\sigma_5 / \sigma_1 < 10^{-10}$ hoặc có $\ge 4$ điểm thẳng hàng $\to$ Ném ngoại lệ `CollinearPointsConicException`.
3. **Phục hồi ma trận Conic gốc (Denormalization)**:
   - Ma trận conic chuẩn hóa: $\tilde{\mathbf{M}} = \begin{pmatrix} \tilde{A} & \tilde{B}/2 & \tilde{D}/2 \\ \tilde{B}/2 & \tilde{C} & \tilde{E}/2 \\ \tilde{D}/2 & \tilde{E}/2 & \tilde{F} \end{pmatrix}$.
   - Ma trận thực tế trong hệ tọa độ gốc: $\mathbf{M}_{3\times 3} = \mathbf{T}^T \tilde{\mathbf{M}} \mathbf{T}$.
   - Rút ra các hệ số $A, B, C, D, E, F$ từ $\mathbf{M}_{3\times 3}$ và chuẩn hóa để $\|(A,B,C,D,E,F)\|_2 = 1$.

#### 2. Phân Loại Conic Đầy Đủ Qua Ma Trận Đối Xứng $3\times 3$
Sử dụng định thức toàn phần $\det(\mathbf{M}_{3\times 3})$, biệt thức con $\Delta = B^2 - 4AC$ và vết $T = A + C$:

| Biệt thức $\Delta = B^2 - 4AC$ | Định thức $\det(\mathbf{M}_{3\times 3})$ | Vết $T = A + C$ | Phân loại Conic hình học |
|---|---|---|---|
| $\Delta < 0$ | $\det(\mathbf{M}) \neq 0$ và $(A+C)\det(\mathbf{M}) < 0$ | $A = C$ và $B = 0$ | **Đường tròn thực (Real Circle)** |
| $\Delta < 0$ | $\det(\mathbf{M}) \neq 0$ và $(A+C)\det(\mathbf{M}) < 0$ | Khác | **Ellipse thực (Real Ellipse)** |
| $\Delta < 0$ | $\det(\mathbf{M}) \neq 0$ và $(A+C)\det(\mathbf{M}) > 0$ | — | **Ellipse rỗng / Ảo (Empty Conic)** |
| $\Delta < 0$ | $\det(\mathbf{M}) = 0$ | — | **Điểm đơn suy biến (Point Conic)** |
| $\Delta = 0$ | $\det(\mathbf{M}) \neq 0$ | — | **Parabola thực** |
| $\Delta = 0$ | $\det(\mathbf{M}) = 0$ | — | **Cặp đường thẳng song song hoặc trùng nhau** |
| $\Delta > 0$ | $\det(\mathbf{M}) \neq 0$ | — | **Hyperbola thực** (Vuông góc nếu $A+C=0$) |
| $\Delta > 0$ | $\det(\mathbf{M}) = 0$ | — | **Cặp đường thẳng cắt nhau (Intersecting Lines)** |

### 5.2 Động Cơ Quỹ Tích Điểm (Loci Engine) & Bảo Toàn Định Nghĩa
- **Nguồn sự thật bất biến (Source of Truth)**: Đối tượng `LocusEntity` lưu trữ định nghĩa toán học nguyên bản:
  - `DrivingEntityId`: ID điểm chuyển động dẫn đường (ví dụ điểm $M$ chạy trên đường tròn).
  - `DependentEntityId`: ID điểm quỹ tích theo sau ($P = \mathcal{F}(M)$).
  - `ParameterDomain`: Miền tham số $t \in [t_{min}, t_{max}]$.
- **Bộ nhớ đệm Polyline có phiên bản (Versioned Sampled Cache)**:
  - Danh sách điểm spline lấy mẫu chỉ đóng vai trò là Cache hiển thị (`SampledPolylineCache`). Khi đối tượng dẫn đường thay đổi, cache này bị hủy (`Invalidate()`) và tính toán lại từ định nghĩa.
  - Thuật toán Ramer-Douglas-Peucker (RDP) được cấu hình cấm xóa các điểm kỳ dị (Cusps), điểm uốn (Inflection Points) và các điểm gián đoạn của đạo hàm để không làm biến dạng cấu trúc hình học của đường cong.

### 5.3 Phép Nghịch Đảo Đường Tròn (Circle Inversion)
Hỗ trợ dựng ảnh của điểm, đoạn thẳng, đường tròn qua phép nghịch đảo đối với đường tròn tâm $O$, bán kính $R$:
- Điểm $P \mapsto P'$ thỏa mãn: $P, P'$ cùng thuộc tia $OP$ và $OP \cdot OP' = R^2$.
- Dựng ảnh của đường thẳng d (không qua O) thành đường tròn đi qua O; đường thẳng qua O biến thành chính nó.
- Tự động nhận diện và xử lý các trường hợp suy biến khi đối tượng nguồn đi qua tâm nghịch đảo $O$.

### 5.4 Bộ Phân Giải Điểm Va Chạm & Menu Chọn Trùng Lặp (Disambiguation Chooser)
Khi người dùng bấm vào một vị trí có nhiều đối tượng nằm đè lên nhau trong bán kính hit-test (8px):
- Popup nhỏ xuất hiện ngay cạnh con trỏ chuột hiển thị danh sách các đối tượng kèm icon và tên trực quan (VD: *Đường tròn c*, *Cạnh AB*, *Nét mực*).
- Highlight đường viền đối tượng tương ứng trên Canvas khi người dùng di chuột lướt qua từng mục trong popup (Hover preview).

### 5.5 Construction, Inspector Và Degeneracy Contract

- Tangent tới circle/conic từ điểm hoặc tại điểm trên object phải trả đúng zero/one/multiple result và cho người dùng chọn, không tự chèn tiếp điểm ngoài yêu cầu.
- Normal chỉ tạo tại vị trí toán học xác định. Temporary degeneracy khi kéo parent làm child chuyển sang `InvalidTemporary`, không xóa definition; child tự phục hồi khi cấu hình hợp lệ trở lại.
- Circle inversion hỗ trợ point/line/circle; object qua inversion center có explicit infinite/line result hoặc unsupported explanation, không tạo NaN geometry.
- Parabola, hyperbola và general conic có các form focus/directrix, center/axes và multi-point; mọi form tạo cùng canonical conic entity.
- Intersection phân biệt line/ray/segment domains, circle/conic/function, coincident/infinite intersections và tangency. Finite object phải lọc nghiệm ngoài miền.
- Algebra/Properties Inspector hiển thị definition, value/measurement, dependencies, validity, visibility, lock và style. Edit definition đi qua cùng validation/command pipeline với canvas tool.
- Midpoint tool chỉ nhận point pair hoặc edge được người dùng chọn; không được thay edge bằng polygon centroid. Overlap chooser lưu explicit candidate ID.
- Missing parent, dependency cycle và unsupported legacy object có state/error riêng; không mutate nửa chừng.

### 5.6 Numerical Và Regression Gate Cho Geometry

- Conic tests bao phủ duplicate/near-duplicate points, $d_{rms}$ gần 0, four-collinear, translate/scale/rotate invariance và deterministic coefficient sign.
- Relative singular threshold được cấu hình/tune từ fixture; adapter SVD có test xác nhận đúng nullspace column cho matrix 5x6.
- Mọi construction có test zero/one/multiple/degenerate, undo/redo, copy/paste, save/reopen, PDF/image export và mouse/touch/pen hit-testing.
- Locus có complexity cap, discontinuity segmentation, cache revision và cancellation; RDP không nối qua singularity.

**Phase 11.1 exit gate:** advanced geometry đúng toán học, dependency-aware, editable, undoable và persistent; ambiguity/degeneracy luôn được biểu diễn rõ, không chọn ngầm object khác.

---

## 7. PHASE 12: QUẢN LÝ DỰ ÁN, THƯ VIỆN SỔ TAY HIERARCHICAL, UX & STORAGE V3

### 6.1 Cấu Trúc Dữ Liệu Phân Cấp & Phân Biệt Rõ Ràng Khái Niệm
Mô hình tổ chức:
$$\text{Project (Dự án)} \longrightarrow \text{Folders (Thư mục)} \longrightarrow \text{Notes (Sổ tay/Tập vở)}$$

- **Dự án (Project)**: Đơn vị tổ chức cấp cao nhất của người dùng.
- **Dự án Mặc định (Default Project)**: Có ID cố định `00000000-0000-0000-0000-000000000001`, đóng vai trò là nơi tiếp nhận toàn bộ ghi chú từ các phiên bản cũ di trú lên.
- **Thư mục (Folder)**: Phân nhóm nằm bên trong một dự án cụ thể. Thư mục `Recovered Notes` có ID cố định `00000000-0000-0000-0000-000000000002`, là thư mục con thuộc Dự án mặc định chuyên chứa các ghi chú phục hồi sau sự cố.
- **Mục chưa phân loại (Unfiled Notes)**: Là khung nhìn ảo (Virtual View) trên giao diện hiển thị toàn bộ ghi chú có `FolderId = null`.

### 6.2 Lược Đồ Cơ Sở Dữ Liệu SQLite v3 Khép Kín (Tombstone & State Tracking)
Để giải quyết triệt để rủi ro mất dữ liệu, loại bỏ hiện tượng note đã xóa bị phục hồi lại (resurrection bug) và theo dõi tính toàn vẹn của package:

```sql
-- Kích hoạt khóa ngoại trên MỌI kết nối mở database
PRAGMA foreign_keys = ON;

-- Bảng Dự án
CREATE TABLE IF NOT EXISTS Projects (
    Id TEXT PRIMARY KEY,
    Name TEXT NOT NULL,
    Description TEXT,
    CoverColor TEXT NOT NULL DEFAULT '#4F46E5',
    CreatedUtc TEXT NOT NULL,
    UpdatedUtc TEXT NOT NULL
);

-- Bảng Thư mục (Ràng buộc phức hợp UNIQUE(Id, ProjectId))
CREATE TABLE IF NOT EXISTS Folders (
    Id TEXT NOT NULL,
    ProjectId TEXT NOT NULL,
    Name TEXT NOT NULL,
    CreatedUtc TEXT NOT NULL,
    UpdatedUtc TEXT NOT NULL,
    PRIMARY KEY (Id),
    UNIQUE (Id, ProjectId),
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id) ON DELETE RESTRICT
);

-- Bảng Ghi chú phiên bản 3 (Notes)
CREATE TABLE IF NOT EXISTS Notes (
    Id TEXT PRIMARY KEY,
    ProjectId TEXT NOT NULL,
    FolderId TEXT,
    Title TEXT NOT NULL,
    CreatedUtc TEXT NOT NULL,
    UpdatedUtc TEXT NOT NULL,
    PageCount INTEGER NOT NULL DEFAULT 1,
    ThumbnailAsset BLOB,
    ContentRevision INTEGER NOT NULL DEFAULT 1,
    PackageRelativePath TEXT NOT NULL,
    PackageHash TEXT,
    LastKnownGoodHash TEXT,
    StorageState TEXT NOT NULL DEFAULT 'Healthy', -- 'Healthy' | 'MissingPackage' | 'Recovered' | 'Quarantined'
    RecoverySource TEXT,
    LastRecoveryUtc TEXT,
    LastIndexedUtc TEXT NOT NULL,
    FOREIGN KEY (ProjectId) REFERENCES Projects(Id) ON DELETE RESTRICT,
    FOREIGN KEY (FolderId, ProjectId) REFERENCES Folders(Id, ProjectId) ON DELETE RESTRICT
);

-- Bảng Tombstone ghi nhận các ghi chú đã bị người dùng chủ động xóa
CREATE TABLE IF NOT EXISTS NoteTombstones (
    NoteId TEXT PRIMARY KEY,
    DeletedUtc TEXT NOT NULL,
    LastKnownRevision INTEGER NOT NULL,
    Reason TEXT NOT NULL DEFAULT 'UserDeleted'
);

CREATE INDEX IF NOT EXISTS idx_notes_project ON Notes(ProjectId);
CREATE INDEX IF NOT EXISTS idx_notes_folder ON Notes(FolderId);
CREATE INDEX IF NOT EXISTS idx_notes_updated ON Notes(UpdatedUtc DESC);
CREATE INDEX IF NOT EXISTS idx_notes_state ON Notes(StorageState);

-- FTS là derived index do ProjectLibraryIndexer cập nhật trong cùng write queue.
-- Không dùng trigger join chéo Projects/Folders vì rename cần reindex theo batch.
CREATE VIRTUAL TABLE IF NOT EXISTS Notes_fts USING fts5(
    NoteId UNINDEXED,
    Title,
    ProjectName,
    FolderName,
    IndexedText,
    LatexText,
    tokenize = 'unicode61 remove_diacritics 2'
);

CREATE TABLE IF NOT EXISTS SearchIndexState (
    Id INTEGER PRIMARY KEY CHECK (Id = 1),
    IndexVersion INTEGER NOT NULL,
    LastFullRebuildUtc TEXT
);
```

### 6.3 Quy Trình Di Trú Transaction Từ Schema 0
Trong SQLite, `PRAGMA foreign_keys` **bắt buộc phải được cấu hình bên ngoài transaction** để có hiệu lực. Pseudocode dưới đây dùng API hợp lệ của `Microsoft.Data.Sqlite`; các helper `GetUserVersion`, `ExecuteSql`, `CountRows` và hằng `CreateSearchIndexSchemaSql` phải được định nghĩa trong migration service và kiểm chứng bằng integration test:

```csharp
// 1. Mở connection riêng biệt dành cho migration
using var connection = new SqliteConnection(connectionString);
connection.Open();

// Bắt buộc cấu hình foreign_keys = OFF TRƯỚC KHI mở transaction
using (var pragmaOffCmd = connection.CreateCommand())
{
    pragmaOffCmd.CommandText = "PRAGMA foreign_keys = OFF;";
    pragmaOffCmd.ExecuteNonQuery();
}

try
{
    // BeginTransaction(deferred: false) tương đương BEGIN IMMEDIATE trong SQLite
    using (var transaction = connection.BeginTransaction(deferred: false))
    {
        long currentVersion = GetUserVersion(connection, transaction);
        if (currentVersion == 0)
        {
            // 2. Tạo bảng Projects, Folders, NoteTombstones
            ExecuteSql(connection, transaction, @"
                CREATE TABLE IF NOT EXISTS Projects (
                    Id TEXT PRIMARY KEY, Name TEXT NOT NULL, Description TEXT,
                    CoverColor TEXT NOT NULL DEFAULT '#4F46E5', CreatedUtc TEXT NOT NULL, UpdatedUtc TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS Folders (
                    Id TEXT NOT NULL, ProjectId TEXT NOT NULL, Name TEXT NOT NULL,
                    CreatedUtc TEXT NOT NULL, UpdatedUtc TEXT NOT NULL,
                    PRIMARY KEY (Id), UNIQUE (Id, ProjectId),
                    FOREIGN KEY (ProjectId) REFERENCES Projects(Id) ON DELETE RESTRICT
                );
                CREATE TABLE IF NOT EXISTS NoteTombstones (
                    NoteId TEXT PRIMARY KEY, DeletedUtc TEXT NOT NULL,
                    LastKnownRevision INTEGER NOT NULL, Reason TEXT NOT NULL DEFAULT 'UserDeleted'
                );");

            // 3. Tạo bảng tạm Notes_v3_temp có schema 100% giống bảng đích Notes v3
            ExecuteSql(connection, transaction, @"
                CREATE TABLE Notes_v3_temp (
                    Id TEXT PRIMARY KEY, ProjectId TEXT NOT NULL, FolderId TEXT,
                    Title TEXT NOT NULL, CreatedUtc TEXT NOT NULL, UpdatedUtc TEXT NOT NULL,
                    PageCount INTEGER NOT NULL DEFAULT 1, ThumbnailAsset BLOB,
                    ContentRevision INTEGER NOT NULL DEFAULT 1, PackageRelativePath TEXT NOT NULL,
                    PackageHash TEXT, LastKnownGoodHash TEXT,
                    StorageState TEXT NOT NULL DEFAULT 'Healthy', RecoverySource TEXT, LastRecoveryUtc TEXT,
                    LastIndexedUtc TEXT NOT NULL,
                    FOREIGN KEY (ProjectId) REFERENCES Projects(Id) ON DELETE RESTRICT,
                    FOREIGN KEY (FolderId, ProjectId) REFERENCES Folders(Id, ProjectId) ON DELETE RESTRICT
                );");

            // 4. Tạo dự án mặc định
            ExecuteSql(connection, transaction, @"
                INSERT OR IGNORE INTO Projects (Id, Name, Description, CoverColor, CreatedUtc, UpdatedUtc)
                VALUES ('00000000-0000-0000-0000-000000000001', 'Dự án của tôi', 'Dự án mặc định chứa các sổ tay đã tạo', '#4F46E5', datetime('now'), datetime('now'));");

            // 4b. Tạo thư mục phục hồi cố định, tách khỏi Unfiled virtual view
            ExecuteSql(connection, transaction, @"
                INSERT OR IGNORE INTO Folders (Id, ProjectId, Name, CreatedUtc, UpdatedUtc)
                VALUES ('00000000-0000-0000-0000-000000000002', '00000000-0000-0000-0000-000000000001', 'Recovered Notes', datetime('now'), datetime('now'));");

            // 5. Sao chép dữ liệu từ bảng Notes cũ (chỉ có Id, Title, UpdatedUtc) sang Notes_v3_temp
            ExecuteSql(connection, transaction, @"
                INSERT INTO Notes_v3_temp (Id, ProjectId, FolderId, Title, CreatedUtc, UpdatedUtc, PageCount, ContentRevision, PackageRelativePath, StorageState, LastIndexedUtc)
                SELECT Id, '00000000-0000-0000-0000-000000000001', NULL, Title, UpdatedUtc, UpdatedUtc, 1, 1, 'Notes/' || Id || '.mathnote', 'Healthy', UpdatedUtc
                FROM Notes;");

            // 6. Kiểm tra toàn vẹn số dòng
            long oldCount = CountRows(connection, transaction, "Notes");
            long newCount = CountRows(connection, transaction, "Notes_v3_temp");
            if (oldCount != newCount)
                throw new InvalidOperationException("Migration verification failed: row counts do not match.");

            // 7. Hoán đổi bảng và index
            ExecuteSql(connection, transaction, "DROP TABLE Notes;");
            ExecuteSql(connection, transaction, "ALTER TABLE Notes_v3_temp RENAME TO Notes;");
            ExecuteSql(connection, transaction, @"
                CREATE INDEX IF NOT EXISTS idx_notes_project ON Notes(ProjectId);
                CREATE INDEX IF NOT EXISTS idx_notes_folder ON Notes(FolderId);
                CREATE INDEX IF NOT EXISTS idx_notes_updated ON Notes(UpdatedUtc DESC);
                CREATE INDEX IF NOT EXISTS idx_notes_state ON Notes(StorageState);");
            ExecuteSql(connection, transaction, CreateSearchIndexSchemaSql);
            ExecuteSql(connection, transaction, @"
                PRAGMA user_version = 3;");

            transaction.Commit();
        }
    }
}
finally
{
    // Đảm bảo LUÔN LUÔN bật lại foreign_keys trước khi connection được giải phóng
    using (var pragmaOnCmd = connection.CreateCommand())
    {
        pragmaOnCmd.CommandText = "PRAGMA foreign_keys = ON;";
        pragmaOnCmd.ExecuteNonQuery();
    }
}

// Kiểm tra toàn vẹn khóa ngoại sau commit
using (var checkCmd = connection.CreateCommand())
{
    checkCmd.CommandText = "PRAGMA foreign_key_check;";
    using var reader = checkCmd.ExecuteReader();
    if (reader.HasRows)
        throw new InvalidOperationException("Foreign key integrity check failed after migration.");
}
```

### 6.4 Ma Trận Xử Lý Xung Đột & Giao Thức Đối Soát Khởi Động (Conflict Matrix)
Khi ứng dụng khởi động, `LocalNoteStore` chạy một chu trình đối soát ngầm theo ma trận quyết định khép kín:

| Trạng thái DB SQLite | Trạng thái Package trên đĩa | Backup / Tombstone | Hành vi xử lý bắt buộc |
|---|---|---|---|
| Không có bản ghi | Package hợp lệ | Không có Tombstone | **Phục hồi**: Tự động phục hồi metadata vào thư mục `Recovered Notes` thuộc Dự án mặc định với `StorageState = 'Recovered'`. |
| Không có bản ghi | Package hợp lệ | Có Tombstone mới hơn | **Dọn dẹp**: Không phục hồi; xóa package mồ côi trên đĩa theo chính sách xóa của người dùng. |
| Có bản ghi, Revision thấp | Package Revision cao | — | **Package thắng**: Đọc lại `manifest.json`, xác minh hash SHA-256 và cập nhật metadata mới vào SQLite. |
| Có bản ghi, Revision cao | Package Revision thấp | Có Backup mới hơn | **Không ghi đè mù quáng**: Đánh dấu `StorageState = 'Quarantined'`, thử nạp từ backup mới nhất hoặc hiển thị hộp thoại cứu hộ người dùng. |
| Revision bằng nhau | Hash nội dung khác nhau | — | **Xung đột**: Đánh dấu `StorageState = 'Quarantined'`, tạo bản sao cách ly và yêu cầu người dùng chọn phiên bản giữ lại. |
| Có bản ghi metadata | Thiếu file Package | Có Backup hợp lệ | **Tự động khôi phục**: Phục hồi file package từ bản backup gần nhất trong `Backups/`, ghi log recovery provenance. |
| Có bản ghi metadata | Thiếu file Package | Không có Backup | **Cảnh báo**: Đánh dấu `StorageState = 'MissingPackage'`, giữ nguyên metadata, không tự ý xóa bản ghi của người dùng. |
| Package bị lỗi hỏng | — | Có Backup hợp lệ | **Cách ly & Khôi phục**: Di chuyển file hỏng vào `Corrupted/`, khôi phục từ backup hợp lệ. |

### 6.5 Trải Nghiệm Thư Viện Sổ Tay Hiện Đại (Modern Library Hub UX)
Khi người dùng bấm nút Library hoặc đóng sổ tay đang mở:
1. **Bố Cục Giao Diện Hub (Library Hub Shell)**:
   - **Thanh bên điều hướng (Left Navigation Rail)**:
     - *Tất cả ghi chú (All Notes)* & *Gần đây (Recent)*.
     - *Cây phân cấp Dự án & Thư mục*: Hiển thị danh sách dự án với màu bìa (CoverColor), các thư mục con và số lượng sổ tay trong từng mục.
     - *Mục chưa phân loại (Unfiled Notes)* & *Mục phục hồi (Recovered Notes)*.
   - **Khung nội dung trung tâm (Center Content Canvas)**:
     - Chuyển đổi linh hoạt giữa **Grid View** (Thẻ trực quan với hình thu nhỏ thumbnail trang 1) và **List View** (Bảng chi tiết hiển thị ngày sửa đổi, số trang, kích thước).
     - Hỗ trợ sắp xếp theo: Tên (A-Z), Ngày chỉnh sửa mới nhất, Số trang.
   - **Thanh tìm kiếm tức thì & Chiến lược FTS (Instant Search & FTS Index)**:
     - Xây dựng bảng ảo SQLite FTS5 (`Notes_fts`) đánh chỉ mục: Tiêu đề sổ tay, Tên dự án/thư mục và nội dung công thức toán LaTeX đã lập chỉ mục.
     - Hỗ trợ tìm kiếm theo thời gian thực (Debounce 250ms), trả về kết quả kèm đường dẫn breadcrumb rõ ràng (`Dự án > Thư mục > Tên sổ`).
2. **Quy Tắc Xóa Dự Án & Thư Mục An Toàn (Explicit User Choices)**:
   - Khi xóa một Thư mục: Hiển thị hộp thoại lựa chọn rõ ràng:
     - [Option 1 - Mặc định]: Chuyển toàn bộ sổ tay bên trong ra thư mục gốc của Dự án.
     - [Option 2]: Chuyển toàn bộ sổ tay sang một Thư mục khác.
     - [Option 3]: Xóa toàn bộ sổ tay trong thư mục (ghi nhận vào Tombstone).
   - Khi xóa một Dự án: Bắt buộc chọn chuyển các sổ tay con về mục *Unfiled Notes* hoặc xác nhận xóa vĩnh viễn. Không bao giờ âm thầm xóa package của người dùng.
3. **Điều Hướng Trở Lại (Back Navigation Contract)**:
   - Khi mở sổ tay từ thư viện, ứng dụng lưu ngữ cảnh điều hướng. Khi bấm nút **Back** trên thanh tiêu đề của editor, ứng dụng quay trở lại đúng vị trí Thư mục/Dự án đang làm việc mà không làm mất trạng thái của sổ tay.

### 6.6 Command, Transaction Và Concurrency Boundary

- `IProjectLibraryService` là cổng duy nhất cho create/open/rename/duplicate/move/copy/delete project, folder và note. Command bar và context menu gọi cùng service.
- Mỗi mutation trả structured result/error, chạy trong SQLite transaction và giữ `_writeGate`/single-writer queue chung với autosave, import, reconciliation và thumbnail/index update.
- Move note giữa project atomically cập nhật `ProjectId` và clear/replace `FolderId`; composite foreign key được kiểm tra trước commit.
- Delete project/folder yêu cầu explicit disposition plan cho children. Note deletion ghi tombstone trước khi dọn package; package cleanup failure không được rollback ý định xóa.
- Package write dùng temporary file + flush + atomic replace; SQLite metadata chỉ trỏ revision/hash đã tồn tại. Nếu crash giữa hai commit point, startup reconciliation xử lý theo matrix, không đoán.
- Background reconciliation/hash/index chụp revision, không khóa UI; kết quả stale bị bỏ. Cancellation chỉ trước commit point.

### 6.7 Search, FTS Và Thumbnail Contract

- `Notes_fts` dùng external-content/contentless strategy được chọn rõ, có `IndexVersion`, rebuild command và fallback `LIKE` theo title khi FTS unavailable/corrupt.
- Tokenizer hỗ trợ Unicode tiếng Việt không dấu/có dấu theo policy được kiểm thử; LaTeX có normalized searchable text riêng.
- Search debounce/cancel; response mang query revision để kết quả cũ không ghi đè query mới.
- Thumbnail là cache tái tạo được, không phải nguồn dữ liệu. Cache key gồm note content revision, page theme/PDF asset revision và renderer version.
- Search result luôn trả breadcrumb project/folder và không mở package chỉ để render list nếu thumbnail/cache metadata đã đủ.

### 6.8 Storage Compatibility Và Recovery Provenance

- Thêm `RecoverySource`, `LastKnownGoodHash` hoặc recovery log liên kết note ID, source path/hash/revision, timestamp và outcome.
- Nếu DB revision cao hơn package hoặc cùng revision khác hash, không auto-overwrite; quarantine và cho người dùng xem metadata hai bản.
- Backup pattern chính thức là `{documentId:N}-{yyyyMMddHHmmssfff}-{randomGuid:N}.mathnote`, giữ tối đa ba bản hợp lệ mỗi note. Reader vẫn nhận backup convention cũ trong migration window.
- `OpenDatabase()` bật `PRAGMA foreign_keys = ON` trên mọi connection và xác minh giá trị. Migration connection dùng `try/finally`, transaction immediate và `foreign_key_check` riêng.
- Asset/package/path đều có size limit, zip-entry path validation, checksum và quarantine behavior.

### 6.9 Phase 12 Acceptance Matrix

- Migrate schema 0 thực tế sang v3 mà không đổi note ID/package/recent history; fault ở từng migration step rollback được.
- CRUD project/folder/note, root/folder notes, move/copy giữa mọi location, delete choices, concurrent rename/move, import/export membership và restart persistence.
- Missing/corrupt index/package/backup/hash conflict phục hồi theo matrix và không resurrection note có tombstone.
- Library keyboard/accessibility, grid/list/sort/search/thumbnail/back-navigation có UI tests.

**Phase 12 exit gate:** người dùng tổ chức, tìm và di chuyển note giữa project/folder/root, restart giữ đúng cấu trúc và mọi failure path không làm mất package.

---

## 8. PHASE 13: HỆ THỐNG ĐA NGÔN NGỮ ĐỘNG (DYNAMIC LOCALIZATION SYSTEM - TIẾNG VIỆT DEFAULT)

### 7.1 Nguyên Tắc Bản Địa Hóa
- **Tiếng Việt là ngôn ngữ mặc định số 1** của toàn bộ ứng dụng MathNote.
- Tiếng Anh là ngôn ngữ thứ hai hoàn chỉnh.
- Chuyển đổi ngôn ngữ tức thời trong phần Cài đặt mà **không cần khởi động lại ứng dụng**.
- Không bao giờ mã hóa cứng chuỗi ký tự trong XAML hay file `.cs`.

### 7.2 Kiến Trúc Dịch Thuật Động Trong WPF Bằng Binding Proxy & Thông Báo Indexer
Để toàn bộ control trên giao diện tự động cập nhật ngay khi đổi ngôn ngữ runtime, `LocalizationManager` phát tín hiệu `PropertyChanged` đối với indexer:

```csharp
namespace MathNote.Desktop.Localization;

public sealed class LocalizationManager : INotifyPropertyChanged
{
    private static readonly Lazy<LocalizationManager> _instance = new(() => new LocalizationManager());
    public static LocalizationManager Instance => _instance.Value;

    private readonly Dictionary<string, string> _strings = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _fallbackStrings = new(StringComparer.OrdinalIgnoreCase);

    public string CurrentCulture { get; private set; } = "vi-VN";

    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key] => GetString(key);

    public string GetString(string key, params object[] args)
    {
        if (!_strings.TryGetValue(key, out var format))
        {
            if (!_fallbackStrings.TryGetValue(key, out format))
                return $"[{key}]"; // Missing-key safe fallback
        }

        try
        {
            return args is { Length: > 0 } ? string.Format(CultureInfo.CurrentCulture, format, args) : format;
        }
        catch (FormatException)
        {
            // Tránh crash khi file tài nguyên chứa chuỗi format không hợp lệ
            return format;
        }
    }

    public void SetCulture(string cultureName)
    {
        CurrentCulture = cultureName;
        LoadResourceDictionary(cultureName);

        // BẮT BUỘC: Phát thông báo thay đổi cho Indexer để làm mới mọi Binding [Key] trong WPF
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentCulture)));
    }
}

public sealed class LocExtension : MarkupExtension
{
    public string Key { get; set; }
    public LocExtension(string key) => Key = key;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding($"[{Key}]")
        {
            Source = LocalizationManager.Instance,
            Mode = BindingMode.OneWay
        };
        return binding.ProvideValue(serviceProvider);
    }
}
```

*Sử dụng trong XAML hiện đại:*
```xml
<TextBlock Text="{local:Loc Key='Toolbar.Pen'}" />
<Button ToolTip="{local:Loc Key='Action.SaveTooltip'}" />
```

### 7.3 Bảo Toàn Tính Bất Biến Trong Tính Toán Toán Học
- **Quy tắc vàng**: Tách biệt hoàn toàn giữa *Định dạng hiển thị giao diện* và *Bộ phân tích cú pháp toán học (Math Parser)*.
- Khi hiển thị ngoài màn hình: Có thể format ngày giờ dạng `dd/MM/yyyy HH:mm`, số thập phân hiển thị dấu phẩy `,` theo chuẩn sách giáo khoa Việt Nam ($3,14$).
- Trong tầng logic tính toán (`ExpressionEvaluator`, `CasService`, lưu trữ tọa độ trong `.mathnote`): **Bắt buộc 100% sử dụng `CultureInfo.InvariantCulture`** (dấu chấm thập phân `3.14`).

### 7.4 Resource Contract, Formatting Và Layout Safety

- `Strings.vi-VN.json` là default complete set; `en-US` phải có key parity. CI fail khi thiếu/thừa key, placeholder count/type không khớp hoặc JSON hỏng.
- Missing key trả `[Key]` trong development và localized safe fallback trong release; lỗi resource được log cục bộ nhưng không crash startup.
- Pluralization dùng message variants theo count category; không nối chuỗi bằng code. Tên tool, validation, dialog, startup error, export text và accessibility name đều qua localization service.
- Lựa chọn language persist trong `ui-settings.json`; invalid/unsupported culture fallback về `vi-VN` mà không ghi đè lựa chọn hợp lệ trước đó.
- Date/time, number, list separator, unit và page range format theo UI culture; parser, serialized numeric và command payload luôn invariant.
- Pseudolocalization tăng độ dài 30–40% để bắt clipping. Toolbar hẹp dùng wrapping/overflow, không ẩn command quan trọng.
- `string.Format` lỗi không được nuốt im lặng: trả fallback an toàn và ghi diagnostic gồm key/culture, không ghi dữ liệu người dùng.

### 7.5 Phase 13 Exit Gate

Fresh install mở tiếng Việt; đổi Việt/Anh runtime và restart giữ lựa chọn; key/placeholder parity pass; representative workflows không còn hard-coded string, không clip ở text scale/DPI; note mở trên máy culture khác vẫn giữ nguyên biểu thức và tọa độ.

---

## 9. PHASE 14: TOÀN DIỆN HÓA CAS & PHÒNG THÍ NGHIỆM THỐNG KÊ (CAS & STATISTICS STUDIO)

### 8.1 CAS Studio Chuyên Nghiệp & Bảo Toàn Miền Xác Định (Domain-Preserving CAS)
Hệ thống tính toán đại số CAS hỗ trợ đầy đủ chương trình phổ thông và đại học, tuân thủ nguyên tắc bảo toàn điều kiện xác định:
1. **Bảo Toàn Điều Kiện Rút Gọn (Domain Restrictions & Assumptions)**:
   - Các phép biến đổi đại số ký hiệu không bao giờ làm mở rộng tập xác định mà không cảnh báo.
   - Ví dụ: Phép rút gọn $\frac{\sin(2x)}{2\cos(x)}$ trả về kết quả đi kèm điều kiện:
     $$\frac{\sin(2x)}{2\cos(x)} = \sin(x) \quad \text{với điều kiện } \cos(x) \neq 0 \iff x \neq \frac{\pi}{2} + k\pi \; (k \in \mathbb{Z})$$
   - Giao diện CAS Studio hiển thị rõ kết quả thu gọn cùng nhãn điều kiện ràng buộc xác định.
2. **Khả Năng Tính Toán Cốt Lõi**:
   - Rút gọn căn thức, phân thức hữu tỉ, khai triển đa thức, phân tích nhân tử.
   - Giải phương trình và hệ phương trình: Đại số tuyến tính, phương trình bậc 2, 3, 4, lượng giác, mũ, logarit. Trả về cả nghiệm giải tích chính xác (dạng căn, phân số) và nghiệm số thập phân.
   - Giải tích ký hiệu: Đạo hàm cấp cao, nguyên hàm, tích phân từng phần, giới hạn khử vô định (L'Hôpital), khai triển chuỗi Taylor.
   - Đại số ma trận: Định thức ($det$), ma trận nghịch đảo, trị riêng/vectơ riêng, giải hệ ma trận $4\times 4$.
3. **Cơ Chế Timeout & Hủy Tính Toán An Toàn**:
   - Mọi tác vụ CAS nặng (tính nguyên hàm phức tạp hoặc khai triển bậc cao) đều chạy trên background thread kèm `CancellationTokenSource` với thời gian chờ mặc định tối đa là **10 giây**.
   - Nếu quá 10 giây: Hệ thống dừng tính toán an toàn, hiển thị thông báo: *"Phép tính vượt quá giới hạn thời gian xử lý. Bạn có thể thử giới hạn lại phạm vi hoặc sử dụng phương pháp tính số xấp xỉ."*

### 8.2 Statistics Studio Toàn Diện & Quy Ước Toán Học Chuẩn Mực
Để đảm bảo kết quả thống kê có thể kiểm chứng độc lập và không phụ thuộc cách hiểu mơ hồ, Statistics Studio quy định các quy ước toán học rõ ràng:
1. **Mô Hình Dữ Liệu Lưới Đa Biến (Editable Dataset Model)**:
   - Hỗ trợ dữ liệu rời rạc (Discrete) và dữ liệu liên tục (Continuous).
   - Chế độ nhập: Dữ liệu thô (Raw Observations), Bảng tần số (Frequency Counts), Bảng tần suất (Relative Frequencies) và Bảng ghép nhóm (Grouped Classes).
   - Cho phép định nghĩa nhiều chuỗi dữ liệu (Multi-series Datasets) có gắn nhãn độc lập.
2. **Quy Ước Phương Sai & Độ Lệch Chuẩn**:
   - Mặc định hiển thị đồng thời cả **Mẫu hiệu chỉnh (Sample Variance $s^2$, mẫu $n-1$)** theo chương trình giáo dục phổ thông Việt Nam và **Tổng thể (Population Variance $\sigma^2$, mẫu $n$)**. Nhãn hiển thị ký hiệu rõ ràng: $s$ và $\sigma$.
3. **Quy Ước Tứ Phân Vị (Quartiles)**:
   - Sử dụng phương pháp chuẩn Moore and McCabe (M&M / TUKEY): Tìm trung vị $Q_2$. Nếu cỡ mẫu lẻ, loại bỏ trung vị để chia tập dữ liệu thành 2 nửa bằng nhau rồi tìm trung vị của mỗi nửa để ra $Q_1$ và $Q_3$.
4. **Quy Ước Dữ Liệu Ghép Nhóm (Grouped Continuous Data)**:
   - Khoảng ghép nhóm nửa mở nửa đóng chuẩn: $[a_i, a_{i+1})$. Giá trị đại diện của nhóm là trung điểm $x_i = \frac{a_i + a_{i+1}}{2}$.
   - **Xử lý biên nhóm cuối**: Nhóm cuối cùng được tính là đoạn đóng cả hai đầu $[a_{k}, a_{k+1}]$ để chứa giá trị lớn nhất của mẫu.
5. **Mật Độ Histogram Với Bề Rộng Nhóm Không Đều (Density Histogram)**:
   - Khi các khoảng ghép nhóm có bề rộng $w_i = a_{i+1} - a_i$ không bằng nhau, chiều cao cột biểu đồ không lấy theo tần số $f_i$ mà lấy theo **Mật độ tần số (Frequency Density)**:
     $$h_i = \frac{f_i}{w_i}$$
     Đảm bảo diện tích hình chữ nhật tỷ lệ chính xác với tần số quan sát.
6. **Hồi Quy Tuyến Tính & Phân Rã QR (Ill-Conditioned Robustness)**:
   - Để tránh thất bại do ma trận chuẩn bị suy biến (Singular Matrix trong phương trình Normal Equations $\mathbf{X}^T \mathbf{X} \boldsymbol{\beta} = \mathbf{X}^T \mathbf{y}$), hệ thống sử dụng phân tích **QR Decomposition** trên ma trận thiết kế $\mathbf{X}$.
   - Nếu điều kiện ma trận không thỏa mãn (ví dụ mọi điểm dữ liệu đều có cùng giá trị $x$), hệ thống bắt lỗi an toàn `SingularRegressionException` và hiển thị cảnh báo chi tiết thay vì trả về `NaN` hoặc crash ứng dụng.

### 8.3 CAS Result Và Execution Contract

- Input parse thành expression tree canonical; result gồm exact expression, optional approximation, assumptions/domain restrictions, warnings và provenance của operation.
- Structured forms hỗ trợ simplify, expand, factor, substitute, solve equation/system, limit, derivative, integral, matrix và vector; unsupported operation trả typed error.
- Timeout/cancel không được mutate notebook. Background result chỉ insert sau revision validation và user confirmation khi operation tạo nhiều object.
- `Insert to note` tạo editable linked CAS entity qua document command; `Detach` tạo static equation/table. Copy hỗ trợ plain text và LaTeX.
- Domain restriction là structured predicate/set, không chỉ suffix string; simplification equivalence tests luôn kiểm tra restriction.

### 8.4 Dataset Schema Và Validation

- `DatasetEntity` có stable ID, name, schema version, ordered columns và rows. Column khai báo role/type: raw numeric, category, count, weight, lower/upper class bound hoặc paired variable.
- Missing cell là state riêng; invalid text được giữ trong editor với row/column error, không âm thầm coi là zero.
- Frequency count bắt buộc integer không âm. Nếu cần real weight, dùng `Weight` column riêng và không gắn nhãn là count.
- Relative frequency không âm; tổng phải bằng 1 trong tolerance đã khai báo hoặc người dùng chọn normalize. Percentage được suy ra, không làm source of truth thứ hai.
- Grouped intervals phải ordered, positive width và không overlap; mặc định $[a_i,a_{i+1})$, bin cuối đóng phải. Boundary policy persist cùng dataset.
- Multi-series lưu mapping column/role rõ ràng; unequal row count và missing pairs có policy per analysis.

### 8.5 Table, Chart, Regression Và Inference Contract

- UI gồm Data, Table, Chart và Summary. Editing có live preview, row-level guidance, keyboard grid navigation và không lặp modal error.
- Frequency table gồm value/class interval, center, count, relative, cumulative count, cumulative relative và percentage.
- Chart eligibility dựa trên dataset type: bar/stick, density histogram, frequency polygon, cumulative curve, box plot và scatter plot; invalid pairing bị vô hiệu hóa kèm lý do.
- Regression hỗ trợ explicit family registry, QR/SVD least squares, residuals, $R^2$/adjusted metrics phù hợp, condition diagnostics và assumptions. Singular/ill-conditioned result không xuất hệ số giả.
- Confidence intervals, hypothesis tests và distributions dùng structured parameters, tail/alpha/assumptions, exact/numeric result và domain/error states.
- Dataset, table, chart, regression, inference và CAS output là notebook entities: selection, layering, dependency refresh, detach, undo, copy/paste, autosave và export.
- Migration chuyển Phase 7 prototype thành supported entity hoặc `LegacyStatisticsFallback` giữ raw data; không bỏ object không đọc được.

### 8.6 Phase 14 Exit Gate

Known-answer tests bao phủ raw/grouped/frequency/missing data, quartile convention, unequal bins, invalid totals, singular regression, distributions/inference, locale và CAS domain restrictions. Mọi linked output refresh/undo/save/reopen/export chính xác và UI hoàn thành workflow bằng keyboard/touch.

---

## 10. PHASE 15: CÁ NHÂN HÓA SỔ TAY & TRANG TRÍ (NOTEBOOK PERSONALIZATION & 7-LAYER CANVAS)

### 9.1 Mô Hình Dữ Liệu Cá Nhân Hóa (Domain Model & Multi-Level Scope)
Cá nhân hóa được phân tách rành mạch theo 3 phạm vi: Dự án (`ProjectPersonalization`), Sổ tay (`NotePersonalization`) và Ghi đè cấp trang (`PagePersonalizationOverride`). `PreferredCursor` được lưu trong `UiPreferences` (thiết lập ứng dụng) để không làm thay đổi con trỏ chuột bất ngờ khi người dùng mở sổ tay của người khác.

```csharp
namespace MathNote.Domain;

public sealed class ProjectPersonalization
{
    public int SchemaVersion { get; set; } = 1;
    public PageRulingKind DefaultRuling { get; set; } = PageRulingKind.Grid;
    public string DefaultPaperColorHex { get; set; } = "#FFFFFF";
    public WatermarkConfig? DefaultWatermark { get; set; }
    public BackgroundImageConfig? DefaultBackgroundImage { get; set; }
    public HeaderFooterConfig? DefaultHeaderFooter { get; set; }
}

public sealed class NotePersonalization
{
    public int SchemaVersion { get; set; } = 1;
    public WatermarkConfig? Watermark { get; set; }
    public BackgroundImageConfig? BackgroundImage { get; set; }
    public PageRulingKind DefaultRuling { get; set; } = PageRulingKind.Grid;
    public string PaperColorHex { get; set; } = "#FFFFFF";
    public HeaderFooterConfig? HeaderFooter { get; set; }
}

public sealed class PagePersonalizationOverride
{
    // Stable ID; không dùng PageIndex vì reorder page sẽ làm override trỏ sai trang.
    public Guid PageId { get; set; }
    public PageRulingKind? RulingOverride { get; set; }
    public string? PaperColorHexOverride { get; set; }
    public WatermarkConfig? WatermarkOverride { get; set; }
    public BackgroundImageConfig? BackgroundImageOverride { get; set; }
    public bool SuppressWatermark { get; set; }
    public bool SuppressBackgroundImage { get; set; }
}

public sealed class WatermarkConfig
{
    public string? TextContent { get; set; }
    public string? AssetKey { get; set; } // Logical key: "watermark_{sha256}.png" (KHÔNG chứa tiền tố assets/)
    public double Opacity { get; set; } = 0.15; // Giới hạn 0.05 đến 0.40 để đảm bảo tương phản
    public double RotationAngleDegrees { get; set; } = 45.0;
    public double AnchorX { get; set; } = 0.5; // normalized 0..1
    public double AnchorY { get; set; } = 0.5;
    public double Scale { get; set; } = 1.0;
    public double TileSpacingPoints { get; set; }
    public WatermarkLayoutKind Layout { get; set; } = WatermarkLayoutKind.Centered;
    public bool ShowOnScreen { get; set; } = true;
    public bool IncludeInExport { get; set; } = true;
}

public sealed class BackgroundImageConfig
{
    public string AssetKey { get; set; } = string.Empty;
    public double Opacity { get; set; } = 1.0;
    public ImagePlacementKind Placement { get; set; } = ImagePlacementKind.FitPage;
    public double AnchorX { get; set; } = 0.5;
    public double AnchorY { get; set; } = 0.5;
    public double Scale { get; set; } = 1.0;
    public double RotationAngleDegrees { get; set; }
    public double TileSpacingPoints { get; set; }
    public string? TintHex { get; set; }
    public double TintOpacity { get; set; }
    public bool IsLocked { get; set; } = true;
    public bool IncludeInExport { get; set; } = true;
}
```

### 9.2 Thứ Tự Xếp Lớp 7 Tầng Chuẩn Mực & Phân Tách Adorner (7-Layer Canvas Architecture)
Để giải quyết triệt để lỗi tài liệu PDF nền trắng đục che khuất watermark, đồng thời tách biệt nội dung tài liệu xuất bản khỏi các thành phần Adorner UI editor:

```
TẦNG TRÊN CÙNG:
  Layer 6: Nét mực đang vẽ (Live Ink Preview)
  Layer 5: Nét mực đã hoàn tất (Committed Ink / ISF Strokes)
  Layer 4: Đối tượng toán học & Widget (Math Entities: Points, Curves, Figures, Tables, Widgets)
  Layer 3: Watermark, Tiêu đề đầu/cuối trang (Header/Footer), Trang trí trang (Non-interactive)
  Layer 2: Trang tài liệu PDF đính kèm (Imported PDF Page)
  Layer 1: Ảnh nền mặt giấy tùy chọn (Optional Background Image)
TẦNG ĐÁY CÙNG:
  Layer 0: Mặt giấy & Kẻ ô dòng (Paper Surface & Ruling Grid / Seyès / Dot Grid)

VÙNG BỔ SUNG KHÔNG XUẤT BẢN (Adorner Presentation Surface):
  - Khung chọn đối tượng (Selection Chrome / Handles)
  - Thanh công cụ ngữ cảnh nổi (Floating Command Bar)
  - Menu lựa chọn trùng lặp (Disambiguation Popup)
  *Toàn bộ Adorner nằm trên Layer 6 trong giao diện tương tác nhưng KHÔNG BAO GIỜ bị chụp khi xuất file PDF.*
```

**Quy tắc Hit-Test & Hiển thị:**
- **Layer 0, Layer 1, Layer 2, Layer 3 bắt buộc cấu hình `IsHitTestVisible = false`**. Nhờ đó, thao tác rê chuột, chạm bút stylus hoặc khoanh vùng Lasso Selection luôn xuyên qua lớp watermark và tương tác chuẩn xác vào nét mực và đối tượng hình học.
- Watermark nằm ở **Layer 3** (nằm TRÊN trang PDF đính kèm Layer 2), nhờ đó watermark và con dấu bản quyền không bao giờ bị trang PDF nền trắng đục che khuất.
- Cờ `IncludeInExport` quyết định Layer 3 có được đưa vào file xuất PDF/Print hay không, hoàn toàn độc lập với việc hiển thị trên màn hình editor (`ShowOnScreen`).

### 9.3 Quản Lý Asset Key Tương Thích & Bảo Vệ Chống Decompression Bomb
- Tầng Domain chỉ lưu trữ Logical Asset Key chuẩn: `watermark_{sha256}.png`. Tuyệt đối không chứa ký tự `/` hay `\` để vượt qua kiểm tra an toàn `IsSafeAssetKey`.
- Tầng Infrastructure `LocalNoteStore` tự động gắn tiền tố `assets/` chữ thường khi ghi vào gói file nén ZIP và tự động bóc tách khi đọc.
- **Giới hạn kích thước asset & chống Decompression Bomb**:
  - Dung lượng file ảnh nén tối đa: **5 MB**.
  - Độ phân giải tối đa khi giải nén: $4096 \times 4096$ pixel. Khi nạp ảnh vào bộ nhớ, ứng dụng đọc kích thước Header trước; nếu số pixel vượt quá 16 megapixel thì từ chối nạp hoặc tự động downsample để ngăn chặn cạn kiệt bộ nhớ RAM.
  - Tự động khử trùng lặp (Deduplication) theo mã băm SHA-256.

### 9.4 Inheritance, Transform Và Apply Scope

- Giá trị hiệu lực resolve theo thứ tự `Page Override -> Note -> Project Default -> App Default`. `null` nghĩa inherit; `Suppress*` là explicit none.
- `BackgroundImageConfig` bổ sung normalized anchor/position, scale, rotation, repeat mode, tile spacing, tint/blend, opacity, lock và export flag.
- Apply form cho Current Page, Selected Pages, Whole Note hoặc Project Default; preview dùng temporary transaction, Apply tạo một composite undo command, Cancel không mutate document.
- Reset phân biệt `Clear Page Override`, `Reset Note Personalization` và `Reset Project Default`; UI hiển thị phạm vi bị ảnh hưởng trước xác nhận.
- Missing/unsupported asset render placeholder không tương tác và giữ logical key để máy khác có thể phục hồi asset; nội dung toán học vẫn mở/save được.
- Print preview và PDF/image export dùng cùng resolved personalization snapshot, explicit paper color và color-space policy.

### 9.5 Asset Compatibility, Cursor Và Decoration

- Giới hạn 5 MB/16 MP áp dụng cho import mới. Notebook cũ vượt limit vẫn được mở ở safe decode/downsample mode; không từ chối toàn package.
- Kiểm tra compressed size, decoded pixel count, dimensions, supported MIME/header và aggregate package budget trước decode. Original asset được deduplicate; derivative thumbnail/cache không ghi đè original.
- Cursor customization nằm trong `UiPreferences`: size, contrast và application-owned themes. Tool-specific hotspot/shape luôn nhận biết được; missing cursor fallback system cursor.
- Border, header/footer ornament, sticker và paper template dùng layer/object model; decoration interactive phải có lock và không chặn pen/hit-test khi locked.
- Personalization schema version/migration giữ unknown fields; older app giữ raw extension payload khi save nếu có thể.

### 9.6 Phase 15 Exit Gate

Inheritance/apply/reset/undo/save/reopen/export pass trên multi-page note; missing/large/corrupt assets không crash hoặc mất math content; package size/memory/contrast tests đạt; mở chéo version giữ dữ liệu dù không render được effect.

---

## 11. PHASE 16: MÁY TÍNH KHOA HỌC TÍCH HỢP ĐỘC LẬP (INTEGRATED SCIENTIFIC CALCULATOR FX-STYLE)

### 10.1 Định Vị & Triết Lý Triển Khai
- **Mục tiêu**: Cung cấp một máy tính khoa học cao cấp nằm ngay trong ứng dụng, tái hiện trọn vẹn thói quen bấm phím và quy trình giải toán thân thuộc của học sinh, sinh viên Việt Nam (mô phỏng trải nghiệm quy trình dòng máy **fx-580-style** và **fx-880-style**).
- **Cam kết pháp lý & độc lập**: Triển khai hoàn toàn bằng thuật toán toán học Clean-Room nội bộ của MathNote; **tuyệt đối không sử dụng ROM lậu, không sao chép firmware độc quyền, không nhái thương hiệu hoặc kiểu dáng công nghiệp của Casio**.

### 10.2 Kiến Trúc Số Học Độc Lập & Máy Trạng Thái Bàn Phím (Numeric Architecture & Key State Machine)
Động cơ tính toán `CalculatorEngine` hoạt động dựa trên biểu diễn số học chính xác:
1. **Biểu diễn số học chính xác (Exact Numeric Representation)**:
   - Sử dụng kiểu hợp nhất `CalculatorValue`:
     - *Dạng hữu tỉ chính xác*: `RationalNumber(BigInteger Numerator, BigInteger Denominator)`.
     - *Dạng căn thức / Hằng số biểu tượng*: Hỗ trợ dạng $\frac{a + b\sqrt{c}}{d}$ và các bội số của $\pi, e$.
     - *Dạng số thực mở rộng*: `decimal` (28-29 chữ số có nghĩa) phục vụ tính toán xấp xỉ khi người dùng nhấn nút chuyển đổi `[S<=>D]`.
2. **Máy trạng thái bàn phím (Keypad State Machine)**:
   - Quản lý các cờ trạng thái phím chức năng: `IsShiftActive`, `IsAlphaActive`, `ActiveInputMenu`.
   - Khi nhấn `Shift`, các phím tự động chuyển sang chức năng phụ màu vàng; tự động reset về trạng thái bình thường ngay sau khi một phím hợp lệ được kích hoạt.
3. **Bảng Ma Trận Năng Lực Giữa Hai Profile (Profile Capability Matrix)**:

| Tiêu chí | Profile `fx-580-style` | Profile `fx-880-style` |
|---|---|---|
| **Cơ chế Menu** | Phím `MODE / MENU` phân số thứ tự truyền thống | Phím `HOME` điều hướng danh mục dạng lưới ứng dụng |
| **Phím xác nhận** | Phím `=` đóng vai trò thực thi phép tính | Phím `EXE` và `OK` riêng biệt |
| **Bảng giá trị hàm số** | Hỗ trợ 2 hàm số $f(x)$ và $g(x)$ đồng thời | Hỗ trợ $f(x)$ và $g(x)$ kèm đồ thị trực quan hóa mini |
| **Bảo toàn khi đổi Profile** | Giữ nguyên các biến nhớ độc lập ($A, B, C, D, E, F, x, y, z$) và giá trị `Ans` gần nhất | Giữ nguyên các biến nhớ và chuyển đổi lịch sử tính toán sang định dạng hiển thị tương ứng |

### 10.3 Bố Cục Giao Diện Đa Dạng (3-in-1 Layout)
1. **Docked Panel**: Neo cố định bên phải trang sổ tay, giúp vừa xem đề bài vừa bấm máy tính mà không bị che khuất nội dung.
2. **Floating Window (Mini-Calc)**: Cửa sổ nổi thu nhỏ có thể kéo đi bất cứ màn hình nào, có chế độ ghim trên cùng (*Always on Top*).
3. **Full-Screen Inspection**: Chế độ mở rộng toàn màn hình phục vụ cho việc kiểm tra các bảng dữ liệu lớn, ma trận $4\times 4$ hoặc bảng giá trị hàm số nhiều bước nhảy.

### 10.4 Tương Tác Hai Chiều Với Sổ Tay & Ranh Giới Nhận Dạng Toán Học
- **Chiều Sổ Tay -> Máy Tính (Phạm vi rõ ràng)**:
  - Để tránh phụ thuộc vào một hệ thống nhận dạng chữ viết tay toán học chưa có trong Phase này: **Tính năng "Gửi sang máy tính" ở Phase 16 được giới hạn trong việc lấy nội dung từ các hộp công thức LaTeX đã cấu trúc (`EquationWidget`) hoặc chuỗi văn bản toán học được bôi chọn**.
- **Chiều Máy Tính -> Sổ Tay**:
  - Sau khi tính toán xong nghiệm phương trình, ma trận hay bảng giá trị: Bấm nút **"Chèn vào Sổ Tay"** để chuyển đổi kết quả thành một `EquationWidget` hoặc `TableWidget` vector chèn trực tiếp lên trang sổ tay đang mở.

### 10.5 Numeric Context, Error Và Exactness Contract

- `CalculatorValue` là discriminated union của integer, rational, symbolic expression, complex, matrix/vector và approximate real. Exact result chỉ được gắn nhãn exact khi engine chứng minh biểu diễn đó.
- Radical/constant không giới hạn ở $(a+b\sqrt{c})/d`; dùng normalized symbolic expression tree với complexity cap và canonical equality.
- Approximate backend khai báo precision context, rounding mode, significant digits, exponent range, overflow/underflow và deterministic serialization. `decimal` chỉ dùng cho phạm vi phù hợp, không giả làm arbitrary precision/transcendental engine.
- Typed errors: syntax, domain, division by zero, overflow, underflow, singular matrix, no convergence, iteration limit và cancelled. Error không thay `Ans` hoặc memory.
- Mode state gồm Degree/Radian/Grad, notation Normal/Scientific/Engineering, precision, complex format, base và active calculator mode; indicator luôn nhìn thấy.
- Random functions dùng injectable RNG; deterministic seeded mode dành cho tests, production seed không được dùng cho security.

### 10.6 Mode Và Profile Capability Registry

- Registry khai báo cho từng profile: keypad layout, key sequence, menu, mode, function availability, display formatter và state migration rule.
- Modes mục tiêu: Calculate, Complex, Base-N/bitwise, Matrix, Vector, Statistics, Distribution, Table, Equation/Polynomial, numerical solve/differentiate/integrate.
- Common workflows gồm fractions/mixed numbers, powers/roots/log/trig, coordinate/angle/DMS, percent, combinatorics, constants, units và memory operations.
- Switching profile tạo preview về feature/state không tương thích; compatible variables/Ans giữ nguyên, unsupported mode trở về Calculate và không reinterpret history.
- History là editable entries với replay/correct/duplicate/clear; persistence scope User/Project là explicit setting và có reset path.
- Physical keyboard mapping, shortcut legend, focus order, screen-reader names, contrast và scalable key targets theo Phase 9.

### 10.7 Notebook Integration Và Phase 16 Exit Gate

- Input chỉ nhận `EquationWidget` hoặc structured selected math text trong phase này; handwriting recognition là deferred.
- Output equation, matrix, statistics summary và value table là editable notebook object, đi qua command/undo/layer/autosave/export.
- Profile-parity tests dùng published mathematical examples/open reference data, không firmware dump. Bao phủ key sequences, mode transitions, exact/decimal, error, convergence, history và state restore.

**Phase 16 exit gate:** cả hai profile hoàn thành representative workflows đã khai báo, state chuyển profile/restart đúng, result đã verified và insert-to-note editable mà không dùng proprietary firmware/assets/branding.

---

## 12. HƯỚNG PHÁT TRIỂN TƯƠNG LAI: ĐIỀU PHỐI CÔNG CỤ BẰNG AI (AI TOOL ORCHESTRATION LAYER)

### 11.1 Tầng Lệnh Thực Thi Mạnh Mẽ (Robust Structured Command Contract)
AI không bao giờ được phép thao tác trực tiếp vào các mảng đối tượng nội bộ của Domain. Toàn bộ các tương tác đều đi qua cùng một hệ thống Command Service như UI của con người:

```csharp
namespace MathNote.Application.Commands;

public interface IDocumentCommand
{
    Guid CommandId { get; }
    string CommandName { get; }
    int SchemaVersion { get; }
    long ExpectedDocumentRevision { get; }
}

public sealed record AddPointCommand(
    Guid CommandId,
    int SchemaVersion,
    long ExpectedDocumentRevision,
    string Label,
    double X,
    double Y,
    PointBindingKind Binding = PointBindingKind.Free
) : IDocumentCommand
{
    public string CommandName => "geometry.add-point";
}

public sealed record ConstructConicCommand(
    Guid CommandId,
    int SchemaVersion,
    long ExpectedDocumentRevision,
    IReadOnlyList<Guid> FivePointIds
) : IDocumentCommand
{
    public string CommandName => "geometry.construct-conic";
}
```

### 11.2 Cơ Chế Idempotency, Kiểm Tra Điều Kiện & Preview Hoàn Tác
1. **Bộ lưu trữ Idempotency (Idempotency Store)**:
   - Mỗi lệnh gửi từ AI đều mang một `CommandId` duy nhất. Hệ thống lưu trữ các `CommandId` đã thực thi trong session. Nếu AI gửi lại lệnh có cùng `CommandId` do timeout mạng hoặc retry $\to$ Hệ thống trả về kết quả đã thực hiện trước đó mà không thực thi lần hai.
2. **Kiểm tra phiên bản & Tiền điều kiện (Preconditions & Revision Check)**:
   - Mỗi lệnh đều mang `ExpectedDocumentRevision` dạng `long`. Nếu người dùng đã kịp chỉnh sửa trang sổ tay trong lúc AI đang suy nghĩ khiến revision không khớp $\to$ Lệnh bị từ chối an toàn để chống xung đột dữ liệu.
3. **Chế độ chạy thử (Dry-Run / Preview Diff)**:
   - Trước khi áp dụng vào sổ, hệ thống tạo bản sao trang ảo và thực thi toàn bộ danh sách lệnh ở chế độ Dry-Run để kiểm tra tính hợp lệ hình học.
   - Người dùng xem trước hình dạng sắp được vẽ trên canvas (Ghost overlay màu xanh). Bấm **"Chấp thuận"** thì lệnh mới được commit vào tài liệu chính.
4. **Hoàn tác toàn vẹn theo khối (Composite Transaction Undo)**:
   - Toàn bộ chuỗi thao tác của AI được đóng gói thành một `CompositeDocumentTransaction`. Khi người dùng bấm `Ctrl+Z`, toàn bộ hình vẽ của AI được hoàn tác đồng thời chỉ trong 1 lần nhấn phím.

### 11.3 Capability, Result Và Atomic Execution Contract

- Tool registry công bố stable command name, schema versions, parameter JSON Schema, required capability/permission và deterministic result type.
- Capability negotiation chọn phiên bản chung trước planning; model không được gọi command không được registry công bố.
- Mọi execution trả `CommandResult<T>` với status, error code, localized-safe message key, created/changed entity IDs, before/after revision và warnings.
- Composite request khai báo ordered commands + shared expected revision; validate/dry-run trên transactional document/project snapshot đúng scope, không chỉ page copy.
- Một child command fail/cancel/timeout thì không commit child nào. Idempotency ledger lưu đủ lâu qua retry/crash theo transaction policy, không chỉ trong memory session.
- Preconditions gồm entity existence/type/revision, selection/page scope, capability, permission, placement bounds và dependency validity.
- Placement service tránh đè nội dung hoặc hỏi user khi ambiguous; AI không tự bịa object ID.

### 11.4 Permission, Privacy, Audit Và Provider Boundary

- Read current note, mutate note, mutate library, file export và network là permission scope riêng. Destructive/external action luôn cần confirmation.
- Provider nằm sau interface; cloud/on-device/user-configured provider nhận cùng redacted request contract. Network mặc định off.
- Trước mỗi cloud request, hiển thị provider, selected context, data preview, redaction và retention disclosure; không gửi notebook ngoài phạm vi được duyệt.
- Cancellation/timeout propagate từ UI qua planner đến command executor. Malformed model output chỉ tạo validation error, không fallback sang free-form mutation.
- Audit record lưu request ID, provider/model metadata tối thiểu, approved plan, command IDs, result và user confirmation; không mặc định lưu raw sensitive prompt/content.
- AI-created entity có provenance có thể xem, nhưng dùng cùng domain object với UI và có thể chỉnh/xóa bình thường.

### 11.5 Future AI Exit Gate

Prompt-to-command mapping, unsupported tool, malformed output, stale revision, denied permission, timeout, partial failure rollback, save/reopen và privacy consent đều có tests. Kết quả AI phải giống kết quả gọi cùng command bằng UI và undo trong một bước composite.

---

## 13. HƯỚNG DẪN BÀN GIAO TRIỂN KHAI CHO OPENAI CODEX (CODEX PROMPT PLAYBOOK PHASE 8-16)

Playbook cung cấp trọn bộ các prompt kỹ thuật chuẩn xác từ Phase 8 đến Phase 16, đi kèm ràng buộc kiến trúc, kiểm thử và tiêu chí hoàn thành để copy-paste trực tiếp cho Codex:

Mọi prompt bên dưới bắt buộc được hiểu theo template chung; danh sách rút gọn trong prompt không thay thế section kiến trúc tương ứng:

1. Xác minh prerequisite/phase gate và đọc roadmap + toàn bộ section liên quan.
2. Khảo sát implementation hiện tại, giữ user changes và ghi rõ Current/Target/Deferred.
3. Chốt domain, serialization, migration và backward compatibility trước UI.
4. Chốt transaction, undo/redo, threading, cancellation và stale-result behavior.
5. Triển khai failure/recovery, localization, accessibility và performance budget.
6. Thêm unit/integration/UI fixtures, migration/fault tests và acceptance criteria.
7. Build/test sạch; không tuyên bố complete khi còn deferred item thuộc exit gate.
8. Không commit/release hoặc đổi version nếu người dùng chưa yêu cầu rõ trong turn triển khai.

---

### PROMPT 0: TRIỂN KHAI PHASE 8 — KIẾN TRÚC HIỆU NĂNG, ẢO HÓA, HOÀN TÁC DELTA & TRẢI NGHIỆM MƯỢT MÀ
`markdown
Bạn là kỹ sư phần mềm cao cấp chuyên sâu về .NET 10, WPF và thuật toán cấu trúc dữ liệu hiệu năng cao.
Hãy triển khai trọn bộ nền tảng hạ tầng Phase 8 (Architecture, Performance & UX Foundation) theo đặc tả Mục 2 trong docs/ARCHITECTURE_PHASE_9_PLUS.md:

1. Tái cấu trúc phân tách Module (Decoupled Modular Architecture):
   - Tách rời hoàn toàn MainWindow nguyên khối: Tạo Presentation Layer (Shell, VirtualizingCanvasContainer, InputManager), Interaction Layer (ToolStateManager, SelectionService, ViewportController) và Application Layer (DocumentCommandExecutor, DependencyRecomputationService).
   - Domain Model thuần C#, tuyệt đối không phụ thuộc WPF Dispatcher hay DependencyObject.

2. Ảo hóa trang & Canvas cuộn liên tục mượt mà (Page Virtualization & Continuous Canvas UX):
   - Triển khai VirtualizingCanvasContainer với cơ chế vùng đệm overscan (1.5 trang trước/sau viewport).
   - Trang khuất giải phóng toàn bộ Visual, PDF Bitmap, cache đồ thị; bảo toàn 100% logic nét mực (ISF bytes) và selection state trong PageModel.
   - Trải nghiệm cuộn mượt mà không ngắt quãng giữa các trang với vật lý quán tính Exponential Decay: v(t) = v0 * exp(-k*t).
   - Tích hợp Smart Jump popup thumbnail khi rê chuột trên thanh cuộn.

3. Động cơ Hoàn tác Delta & Giao dịch tài liệu (Delta Undo / Composite Transaction):
   - Triển khai IDocumentCommand, ICompositeDocumentTransaction: Thay thế snapshot toàn bộ tài liệu bằng micro-delta (MovePointDelta chỉ ~48 bytes).
   - Nguyên tắc All-or-Nothing: Rollback toàn bộ chuỗi biến đổi nếu có lệnh con lỗi; hoàn tác nguyên khối 1 lần nhấn Ctrl+Z.
   - Bounded memory stack: Giới hạn tối đa 100 bước hoặc trần 30 MB RAM.

4. Quản lý phiên bản Schema & Đường dẫn di trú tuần tự:
   - Package có DocumentSchemaVersion nguyên tăng dần. Di trú tuần tự n -> n+1, bảo tồn unknown fields và tự động sao lưu trước khi nâng cấp.

5. Đồ thị phụ thuộc động (Dynamic DAG) & Tái tính toán tăng dần:
   - Xây dựng Reverse Dependency Index và Dirty Propagation BFS: Chỉ đánh dấu bẩn và tính lại các nhánh con cháu chịu ảnh hưởng.
   - Sắp xếp Topological Sort trước khi recompute. Thuật toán DFS phát hiện chu trình phụ thuộc và từ chối nguyên tử (Cycle Rejection).

6. Xử lý nền bất đồng bộ & Autosave không khóa UI:
   - Tác vụ nặng (PDF, thumbnail, CAS) chạy trên ThreadPool có CancellationToken và stale-result rejection.
   - Autosave chụp Immutable Snapshot (< 3ms) trên UI thread và ghi file ZIP nguyên tử ngoài background; hiển thị trạng thái trực quan mây/tích xanh trên thanh trạng thái.

7. Yêu cầu kiểm thử & Benchmark:
   - Viết Stress Fixture: 100 trang, 50 trang PDF đính kèm, 10,000 nét mực, hàng nghìn math objects; chứng minh baseline RAM < 180 MB, tải nặng < 450 MB, sustained FPS >= 58 FPS.
   - Kiểm thử chống rò rỉ bộ nhớ (Memory Leak & Disposal Checks) khi đóng sổ tay.
`

---

### PROMPT 1: TRIỂN KHAI PHASE 9 — HỆ THỐNG GIAO DIỆN THEME & DESIGN TOKENS
```markdown
Tiếp tục dự án MathNote trong `src/MathNote.Desktop`:
Hãy triển khai hệ thống Modern Fluent Design System theo đặc tả tại Mục 2 trong `docs/ARCHITECTURE_PHASE_9_PLUS.md`:

1. Tạo thư mục `src/MathNote.Desktop/Themes/` chứa 4 file ResourceDictionary:
   - `Tokens.xaml`: Định nghĩa hằng số CornerRadius (8, 12, 16px), Margin, Shadow.
   - `LightTheme.xaml`: Màu sắc sáng chuẩn (Indigo accent #4F46E5, Surface #FFFFFF, Text #0F172A).
   - `DarkTheme.xaml`: Màu sắc tối tương phản sâu (Background #0F172A, Surface #1E293B, Text #F8FAFC).
   - `HighContrastTheme.xaml`: Sử dụng dynamic resource liên kết với SystemColors (WindowBrushKey, WindowTextBrushKey, HighlightBrushKey) để tôn trọng cấu hình tương phản người dùng trong Windows.

2. Đảm bảo tách biệt AppPaperPreviewBrush (chỉ dùng cho preview editor) khỏi màu giấy danh nghĩa trong tài liệu.
3. Sử dụng file cấu hình `%LOCALAPPDATA%\MathNote\ui-settings.json` thông qua `UiPreferencesService`.
Viết mã hoàn chỉnh, sạch, biên dịch 0 cảnh báo.
```

---

### PROMPT 2: TRIỂN KHAI PHASE 9 — THANH ĐIỀU KHIỂN NỔI NGỮ CẢNH (FLOATING COMMAND BAR)
```markdown
Tiếp tục dự án MathNote trong `src/MathNote.Desktop`:
Xây dựng UserControl `ContextualFloatingBarControl.xaml` và code-behind theo Mục 2.3 trong `docs/ARCHITECTURE_PHASE_9_PLUS.md`:

1. Chức năng:
   - Tự động xuất hiện phía trên bounding box của đối tượng được chọn (cách mép trên 8px).
   - Phân loại đối tượng được chọn để hiển thị các nút chức năng ngữ cảnh (Nét mực, Hình học, Equation, Ảnh).
2. Animation & Giới hạn:
   - DoubleAnimation (Opacity 0 -> 1, TranslateY 10px -> 0px) trong 150ms.
   - Tự động clamp tọa độ vào khung nhìn của Canvas để không bị tràn ra ngoài màn hình.
```

---

### PROMPT 3: TRIỂN KHAI PHASE 10 — BENCHMARK CI & BẢO MẬT BỘ CẬP NHẬT (UPDATER)
```markdown
Trong project `src/MathNote.Desktop/Updater` và `tests/MathNote.PerformanceTests` theo Mục 3 trong `docs/ARCHITECTURE_PHASE_9_PLUS.md`:

1. Viết `SafeUpdateService.cs`:
   - Kiểm tra phiên bản mới từ file `version.json` trên GitHub Releases.
   - Xác thực chữ ký Ed25519 từ file chữ ký tách rời `version.json.sig` với Public Key được ghim trong app (không dùng chữ ký tự tham chiếu).
   - Chống hạ cấp: Sử dụng bộ so khớp SemVer chuẩn xác.
   - Tải bộ cài đặt vào file tạm, kiểm tra SHA-256 và chữ ký Authenticode qua P/Invoke WinVerifyTrust.

2. Viết Benchmark suite đo lường RAM baseline và sustained FPS theo mẫu 10 lần lặp p50/p95.
3. Tạo UI/recovery test projects và physical-device test matrix theo Mục 3.5.
4. Chuẩn hóa single-source version, installer + portable ZIP, SHA-256, SBOM, install/upgrade/uninstall checks.
5. Bổ sung updater state machine, stable/prerelease channel, key rotation/revocation, timeout và rollback/recovery.
6. Chỉ triển khai release-ready gate sau khi Phase 8 foundation gate đã đạt; nếu chưa đạt phải báo prerequisite thay vì giả lập kết quả.
```

---

### PROMPT 4: TRIỂN KHAI PHASE 11 — MÔ HÌNH HỢP NHẤT TOÁN HỌC & TÌM GIAO ĐIỂM
```markdown
Trong `src/MathNote.Domain` và `src/MathNote.Math` theo Mục 4 trong `docs/ARCHITECTURE_PHASE_9_PLUS.md`:

1. Triển khai kiến trúc `IMathEntity`:
   - Sử dụng kiểu thuần domain `BoundsD(double X, double Y, double Width, double Height)`, không tham chiếu System.Windows.Rect.
   - Bảng di trú GraphWidget: Phân tách đầy đủ thành GraphWorkspaceEntity, CurveEntity, ParameterEntity, AnalysisEntity để bảo toàn mọi expressions, sliders và analysis.
   - Triển khai vùng vẽ hình học theo mục 4.6, với `WorkspaceId` riêng và nhãn điểm độc lập theo vùng.

2. Triển khai `MultiStrategyIntersectionSolver.cs`:
   - Đảm bảo tính toán sai số chuẩn thứ nguyên world units/DIP (rootXTolerance, residualYTolerance, slopeTolerance, screenHitTolerance), bất biến khi chỉ đổi DPI.
   - Phân tầng giải quyết giao điểm: Giải tích -> Phân đoạn thích ứng -> Brent-Dekker -> Nghiệm tiếp xúc đa khoảng cực tiểu.
Viết kèm Unit Test bao phủ trường hợp nghiệm tiếp xúc và kiểm tra dung sai theo tỉ lệ zoom.
```

---

### PROMPT 5: TRIỂN KHAI PHASE 11.1 — ĐỘNG CƠ CONIC NÂNG CAO
```markdown
Trong `src/MathNote.Math/Geometry` theo Mục 5 trong `docs/ARCHITECTURE_PHASE_9_PLUS.md`:
Triển khai `ConicEngine.cs`:

1. Thuật toán Conic 5 điểm:
   - Áp dụng chuẩn hóa tọa độ kiểu Hartley trước khi lập ma trận thiết kế 5x6.
   - Chạy SVD nullspace, kiểm tra condition number tương đối sigma5 / sigma1, bắt lỗi CollinearPointsConicException.
   - Denormalize ma trận conic về hệ tọa độ gốc.

2. Phân loại Conic:
   - Dùng ma trận đối xứng 3x3, det(M) và Delta = B^2 - 4AC để phân loại đầy đủ mọi trường hợp (bao gồm ellipse rỗng và điểm suy biến).

3. Quỹ tích Locus:
   - Lưu trữ DrivingEntity, DependentEntity, ParameterDomain làm nguồn sự thật; danh sách spline chỉ là versioned cache bảo toàn topology RDP.
```

---

### PROMPT 6: TRIỂN KHAI PHASE 12 — QUẢN LÝ DỰ ÁN, THƯ VIỆN & RECONCILIATION SQLITE V3
```markdown
Trong `src/MathNote.Domain`, `src/MathNote.Infrastructure` và `src/MathNote.Desktop` theo Mục 6 trong `docs/ARCHITECTURE_PHASE_9_PLUS.md`:

1. Cơ sở dữ liệu SQLite v3:
   - Thực thi migration từ Schema 0 hiện tại lên Schema v3 trong transaction với PRAGMA foreign_keys = OFF trước transaction và ON sau commit.
   - Bảng Projects, Folders (UNIQUE(Id, ProjectId)), Notes và NoteTombstones.
   - Khóa ngoại phức hợp: FOREIGN KEY (FolderId, ProjectId) REFERENCES Folders(Id, ProjectId) ON DELETE RESTRICT.

2. Giao thức Startup Reconciliation:
   - Quét package đối soát với SQLite, kiểm tra Tombstone chống hồi sinh note đã xóa, tự động phục hồi note mồ côi vào mục 'Unfiled / Recovered Notes'.

3. Library Hub UX:
   - Triển khai màn hình quản lý thư viện dự án (Grid/List View, tìm kiếm tức thì, cây thư mục, lựa chọn rõ ràng khi xóa dự án/thư mục).
```

---

### PROMPT 7: TRIỂN KHAI PHASE 13 — ĐA NGÔN NGỮ ĐỘNG (TIẾNG VIỆT DEFAULT)
```markdown
Trong `src/MathNote.Desktop/Localization` theo Mục 7 trong `docs/ARCHITECTURE_PHASE_9_PLUS.md`:

1. Tạo file từ điển `Strings.vi-VN.json` (ngôn ngữ chính) và `Strings.en-US.json`.
2. Triển khai `LocalizationManager` (kế thừa INotifyPropertyChanged):
   - Bắt buộc phát tín hiệu PropertyChanged cho "Item[]" khi đổi ngôn ngữ để làm mới mọi Binding [Key] trong WPF.
3. Đảm bảo quy tắc toán học an toàn: Toàn bộ Math Parser, CAS và lưu trữ JSON tọa độ luôn chạy ở CultureInfo.InvariantCulture.
```

---

### PROMPT 8: TRIỂN KHAI PHASE 14 — TOÀN DIỆN HÓA CAS & THỐNG KÊ
```markdown
Trong `src/MathNote.Math/Cas` và `src/MathNote.Math/Statistics` theo Mục 8 trong `docs/ARCHITECTURE_PHASE_9_PLUS.md`:

1. CAS Studio:
   - Mở rộng CAS rút gọn biểu thức, giải phương trình, tích phân, đạo hàm, ma trận.
   - Bảo toàn tập xác định: Biểu thức rút gọn phải đi kèm điều kiện xác định (Domain restrictions).

2. Statistics Studio:
   - Bảng nhập liệu lưới (Data, Table, Chart, Summary).
   - Quy ước toán học: Tính cả phương sai mẫu (n-1) và tổng thể (n); Tứ phân vị Moore & McCabe; Mật độ tần số cho histogram không đều; Xử lý đóng biên khoảng cuối; Hồi quy tuyến tính bằng phân rã QR chống ma trận kỳ dị.
   - Dataset schema/validation, frequency/cumulative tables, chart eligibility, regression diagnostics, inference/distributions và linked notebook outputs.
3. Migrate hoặc bảo toàn Phase 7 prototype; thêm timeout/cancellation, undo, persistence, locale và export tests theo Mục 8.3–8.6.
```

---

### PROMPT 9: TRIỂN KHAI PHASE 15 — CÁ NHÂN HÓA SỔ TAY & XẾP LỚP 7 TẦNG CANVAS
```markdown
Trong `src/MathNote.Domain` và `src/MathNote.Desktop` theo Mục 9 trong `docs/ARCHITECTURE_PHASE_9_PLUS.md`:

1. Mô hình dữ liệu:
   - Hỗ trợ ProjectPersonalization, NotePersonalization và PagePersonalizationOverride (tách riêng BackgroundImageConfig và WatermarkConfig).
   - AssetKey không chứa dấu gạch chéo ('/' hoặc '\') để tương thích với LocalNoteStore.

2. Kiến trúc 7 tầng Canvas:
   - Layer 0 (Mặt giấy) -> Layer 1 (Ảnh nền) -> Layer 2 (PDF) -> Layer 3 (Watermark & Header/Footer) -> Layer 4 (Math Objects) -> Layer 5 (Committed Ink) -> Layer 6 (Live Ink).
   - Tách biệt bề mặt Adorner không xuất bản (Selection chrome, Floating bar, Chooser).
   - Layer 0-3 bắt buộc cấu hình IsHitTestVisible = false. Watermark nằm ở Layer 3 để không bị PDF nền trắng đục che khuất.
3. Triển khai inheritance/apply scope/reset, preview transaction, undo, asset compatibility/fallback, cursor và export/print contract theo Mục 9.4–9.6.
```

---

### PROMPT 10: TRIỂN KHAI PHASE 16 — MÁY TÍNH KHOA HỌC TÍCH HỢP (FX-STYLE)
```markdown
Trong `src/MathNote.Math/Calculator` và `src/MathNote.Desktop` theo Mục 10 trong `docs/ARCHITECTURE_PHASE_9_PLUS.md`:

1. Xây dựng `CalculatorEngine.cs` clean-room độc lập:
   - Kiểu CalculatorValue có rational/symbolic/complex/matrix/vector/approximate và NumericContext rõ precision/rounding/error.
   - Keypad state machine quản lý Shift, Alpha, Menu.
   - Capability registry và quy tắc migrate state giữa profile fx-580-style và fx-880-style.

2. Giao diện `ScientificCalculatorView.xaml`:
   - Hỗ trợ 3 chế độ: Docked, Floating (Always-on-top), Fullscreen.
   - Tương tác với sổ tay: Nhận biểu thức từ EquationWidget đang chọn; Xuất kết quả tính toán thành thẻ EquationWidget/TableWidget gắn lên sổ tay.
3. Triển khai modes, history, angle/notation/memory persistence, keyboard/accessibility và profile-parity tests theo Mục 10.5–10.7; không dùng firmware/proprietary assets.
```

---

## 14. QUY TRÌNH DUYỆT CHẤT LƯỢNG (DEFINITION OF DONE THEO PHẠM VI)

Để không áp dụng cơ chế Undo/Redo sai phạm vi (tránh đưa các thao tác giao diện như đổi theme, đổi kích thước cửa sổ hay xuất PDF vào stack Undo của sổ tay), MathNote phân định rõ phạm vi quản lý:

### 1. Thao Tác Tài Liệu (Document Commands)
*Bao gồm: Vẽ/xóa nét mực, thêm/sửa/xóa điểm, đường thẳng, conic, công thức toán, bảng biến thiên, đổi kẻ ô của trang.*
- **Tiêu chí bắt buộc**:
  - Hỗ trợ Undo/Redo toàn vẹn (Ctrl+Z / Ctrl+Y) qua cơ chế Delta/Command Transaction.
  - Sau khi Undo/Redo, đồ thị phụ thuộc toán học (DAG) và tọa độ các đối tượng phải bảo toàn tính nhất quán 100%.
  - Tự động đánh dấu tài liệu có thay đổi (`IsDirty = true`) và kích hoạt cơ chế tự động lưu an toàn.

### 2. Thiết Lập Người Dùng (User Preferences)
*Bao gồm: Đổi theme (Sáng/Tối/High Contrast), đổi ngôn ngữ ứng dụng (Việt/Anh), tùy chọn đường cong lực bút, tùy chọn con trỏ chuột.*
- **Tiêu chí bắt buộc**:
  - Không ghi vào lịch sử Undo của tài liệu.
  - Lưu trữ độc lập vào file cấu hình `%LOCALAPPDATA%\MathNote\ui-settings.json`.
  - Cập nhật tức thời trên giao diện mà không yêu cầu khởi động lại ứng dụng.

### 3. Thao Tác Bên Ngoài & Thao Tác Phá Hủy (External & Destructive Operations)
*Bao gồm: Xóa dự án, xóa thư mục, xuất file PDF, cập nhật phiên bản ứng dụng.*
- **Tiêu chí bắt buộc**:
  - Không sử dụng Undo/Redo của tài liệu.
  - Phải hiển thị hộp thoại xác nhận rõ ràng đối với thao tác phá hủy (xóa dự án: hỏi chuyển sổ con hay xóa sổ con).
  - Tự động tạo bản sao lưu an toàn trong thư mục `Backups/` theo định dạng `{documentId:N}-{yyyyMMddHHmmssfff}-{randomGuid:N}.mathnote` trước khi thực hiện thao tác ghi đè hoặc nâng cấp phiên bản.
  - Toàn bộ bộ kiểm thử hồi quy `MathNote.SmokeTests` tiếp tục vượt qua (`All MathNote smoke tests passed`).

---

## 15. MA TRẬN PHASE GATE & QUY TẮC PHIÊN BẢN

### 14.1 Phase Gate

| Phase | Prerequisite cứng | Evidence bắt buộc | Không được tuyên bố hoàn tất khi |
|---|---|---|---|
| 8 | Phase 0–7 package compatibility | Migration/command/virtualization/stress tests | Vẫn dùng whole-document snapshot làm đường undo mặc định hoặc chưa virtualize |
| 9 | Baseline editor hoạt động | Accessibility, DPI, input và persistence tests | Command bị clip, keyboard path thiếu hoặc paper/export đổi theo app theme |
| 10 | Phase 8 performance/recovery baseline | UI/recovery/benchmark/release artifacts | Chưa test upgrade/uninstall/rollback hoặc artifact lệch version |
| 11 | Phase 8 DAG/command/migration | Graph migration + numerical + lifecycle tests | Calculated result chưa là entity hoặc dependency bị mất |
| 11.1 | Phase 11 unified model | Construction/degeneracy/interop tests | Ambiguous selection chọn ngầm hoặc temporary invalid làm mất definition |
| 12 | Phase 8 storage/migration | Schema 0->v3, CRUD, conflict/recovery tests | Có dangling membership, resurrection hoặc chưa có delete disposition |
| 13 | Shared UI/resource inventory | Key parity, layout, locale portability | Còn hard-coded user string hoặc parser phụ thuộc UI culture |
| 14 | Phase 11 entities + Phase 13 locale | Known-answer, dataset, linked-output tests | Prototype data mất hoặc statistical convention mơ hồ |
| 15 | Phase 8 command/schema + Phase 9 layers | Inheritance/asset/export compatibility tests | Decoration chặn ink hoặc missing asset làm mất note |
| 16 | Math engine + Phase 9 accessibility | Profile parity, numeric/error/state tests | Kết quả chưa verified hoặc phụ thuộc firmware/proprietary asset |
| AI future | Tất cả tool contract liên quan đã hoàn tất | Mapping/permission/privacy/atomic rollback tests | Model mutate trực tiếp hoặc gửi dữ liệu không consent |

### 14.2 Quy Tắc Semantic Version Cho MathNote

- Phase number không tự quyết định app version.
- Khi app còn đang hoàn thiện prerequisite/release gate, dùng minor prerelease hợp lý, ví dụ `0.9.0` hoặc `1.0.0-rc.1`.
- `1.0.0` là stable contract đầu tiên: installer/update/recovery được kiểm chứng, dữ liệu cũ migrate an toàn và core authoring workflows được hỗ trợ chính thức.
- `1.0.1` chỉ là patch tương thích sau `1.0.0`, không dùng làm tên cho lần stable đầu tiên.
- Major tăng khi có breaking compatibility được quản lý; minor thêm capability backward-compatible; patch sửa lỗi backward-compatible.
- Tag, assembly, installer, portable artifact và manifest phải lấy từ cùng một version source và được CI xác minh.

### 14.3 Architecture Validation Checklist

- Không có broken Markdown/LaTeX escape hoặc tab ngoài ý muốn.
- Snippet C#/SQL trọng yếu compile/chạy trong fixture hoặc được đánh dấu pseudocode rõ ràng.
- Mọi persistence model có schema version, migration, unknown-data preservation và failure recovery.
- Mọi document mutation có transaction/undo/revision semantics; preference/external action nằm đúng scope.
- Mọi background task có cancellation và stale-result rejection.
- Mỗi phase có accessibility/localization, performance và automated-test evidence tương ứng.
- Roadmap quyết định scope; architecture quyết định design; prompt chỉ dẫn tới hai nguồn này.

Tài liệu `2.4-contract-candidate` được xem là đầy đủ về phạm vi thiết kế mục tiêu. Từng phase chỉ chuyển từ candidate sang implementation contract đã duyệt khi evidence trong bảng Phase Gate của chính phase đó tồn tại trong repository và vượt qua CI.
