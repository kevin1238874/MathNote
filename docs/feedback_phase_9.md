# Feedback Thẩm Định Triển Khai Phase 9 — Giao Diện Hiện Đại & Trải Nghiệm Người Dùng (Modern UI & UX)

**Ngày thẩm định**: 19/10/2026
**Phiên bản thẩm định**: Triển khai Phase 9 của Codex (theo [`docs/PHASE_9_VALIDATION.md`](file:///d:/FILE/MathNote/MathNote/docs/PHASE_9_VALIDATION.md))
**Đối chiếu tiêu chuẩn**:
- [`docs/IMPLEMENTATION_ROADMAP.md`](file:///d:/FILE/MathNote/MathNote/docs/IMPLEMENTATION_ROADMAP.md) (Mục Phase 9 Delivery — Professional UI and UX).
- [`docs/ARCHITECTURE_PHASE_9_PLUS.md`](file:///d:/FILE/MathNote/MathNote/docs/ARCHITECTURE_PHASE_9_PLUS.md) (Mục 3: Phase 9 Architecture).
- Mã nguồn thực tế tại:
  - `src/MathNote.Desktop/Themes/`
  - `src/MathNote.Desktop/Services/ThemeService.cs`
  - `src/MathNote.Desktop/Services/UiPreferencesService.cs`
  - `src/MathNote.Desktop/SettingsWindow.xaml` (.cs)
  - `src/MathNote.Desktop/ContextualFloatingBar.cs`
  - `src/MathNote.Desktop/ContextualToolbarInteraction.cs`
  - `src/MathNote.Desktop/Phase9Interaction.cs`
  - `src/MathNote.Desktop/NativeWindowsPen.cs`
  - `src/MathNote.Desktop/PressureAwareInkCanvas.cs`
  - `src/MathNote.Desktop/NotebookElementInteraction.cs`

---

## 1. Kết Luận Chung (Executive Verdict)

> [!NOTE]
> **ĐÁNH GIÁ CHUNG: ĐẠT MỨC KHÁ, NHIỀU TÍNH NĂNG ĐƯỢC CHĂM CHÚT TỐT, NHƯNG CÒN CÁC LỖI TƯƠNG TÁC UI/UX NGHIÊM TRỌNG CẦN SỬA DỨT ĐIỂM.**
>
> Codex đã xây dựng được nền móng UI/UX rất ấn tượng:
> - Hệ thống Design Tokens phân tách rõ ràng (`Tokens.xaml`, `LightTheme.xaml`, `DarkTheme.xaml`, `HighContrastTheme.xaml`).
> - Tích hợp Windows DWM Backdrop (Mica / Dark Titlebar).
> - Shell co giãn thích ứng tốt (Toolbar có thanh cuộn ngang chống tràn ở màn hình hẹp 760px; Sidebar tự ẩn khi chiều rộng < 900px).
> - Hộp thoại Cài đặt (`SettingsWindow.xaml`) chuyên nghiệp, hỗ trợ live-preview ngay lập tức.
> - Hỗ trợ phần cứng bút vẽ hybrid (WM_POINTER + Wintab fallback, đường cong áp lực mượt mà).
>
> **Tuy nhiên, qua kiểm tra sâu ở cấp mã nguồn và tương tác người dùng, vẫn tồn tại 3 lỗi P0 gây khó chịu tột độ khi sử dụng và 3 lỗi P1 về kiến trúc hệ thống.**

---

## 2. Ma Trận Đối Chiếu: Cam Kết Phase 9 vs Thực Tế Mã Nguồn

| Thành phần Phase 9 | Yêu Cầu Kỹ Thuật (Architecture & Roadmap) | Thực Tế Triển Khai Trong Mã Nguồn | Trạng Thái Thẩm Định |
|---|---|---|---|
| **Hệ thống Theming** | Light, Dark, System-follow, High Contrast; tương phản WCAG AA; tách biệt màu giấy. | Đã hoàn thành 4 theme và `ThemeService`. Màu giấy giữ nguyên độc lập. Nhưng High Contrast dùng Static SystemColors thay vì DynamicResource. | 🟡 **P1 (Cần chuẩn hóa)** |
| **Shell & Responsive** | Lưu layout vào `ui-settings.json`; khôi phục vị trí cửa sổ an toàn; Toolbar không bị cắt ở 760px. | Toolbar có `ToolBarScroller` cuộn ngang rất tốt. Resize sidebar/inspector mượt. Nhưng khôi phục vị trí cửa sổ **bị lỗi trên hệ thống đa màn hình (Dual Monitor)**. | 🟡 **P1 (Lỗi đa màn hình)** |
| **Contextual Floating Bar** | Thanh nổi ngữ cảnh cho mọi loại đối tượng; giữ nguyên kích thước vật lý khi zoom canvas; clamp viewport. | `ScaleTransform(1/zoom)` giữ kích thước tuyệt vời. Có đủ action cho Ink, Text, Equation, Image, Geometry, Graph, 3D, Stats. Nhưng **các nút cướp focus** và **không cập nhật vị trí khi cuộn**. | 🟡 **P1 (Focus bug & Scroll)** |
| **Non-destructive Image** | Crop cạnh bên; Corner handle khóa tỷ lệ; Reset crop; Xoay 90°; Không phá hủy asset gốc. | Crop và Reset crop hoạt động rất chuẩn. Nhưng **khi xoay 90°, hình ảnh bị méo (bẹp/squished) nghiêm trọng** do không hoán đổi $W \times H$. | 🔴 **P0 (Lỗi hiển thị méo hình)** |
| **Bút, Cảm ứng & Palm Rejection** | Chuẩn hóa lực $P_{out}$; chống chạm nhầm lòng bàn tay (Palm Rejection); hỗ trợ Wintab và nghiêng bút (Tilt). | Thuật toán nhận diện Wintab và áp lực rất tốt. Nhưng **Palm Rejection bị vô hiệu hóa hoàn toàn nếu người dùng tắt tính năng Pen Pressure**! | 🔴 **P0 (Lỗi logic Palm Rejection)** |
| **Điều hướng bàn phím** | F6 cycle giữa các vùng; các phím tắt nhanh `B`, `E`, `Ctrl+B`, `Ctrl+I`, `Ctrl+,`, `Ctrl+D`. | F6 cycle hoạt động tốt. Nhưng phím tắt `B`/`E` **nuốt phím khi người dùng đang gõ văn bản trong TextBox** nếu con trỏ chuột đang nằm trên Canvas! | 🔴 **P0 (Nuốt ký tự khi gõ)** |

---

## 3. P0 — Lỗi Nghiêm Trọng / Phá Hỏng Trải Nghiệm Người Dùng (UX Blockers)

### P0.1. Phím tắt `B` và `E` nuốt ký tự khi người dùng đang gõ văn bản trong TextBox
- **Vị trí**: [`MainWindow.xaml.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Desktop/MainWindow.xaml.cs#L3207-L3218).
- **Hiện trạng mã nguồn**:
  ```csharp
  bool penShortcutOverCanvas = Board.IsMouseOver || Board.IsStylusOver;
  if (Keyboard.Modifiers == ModifierKeys.None && (e.Key is Key.B or Key.E) &&
      (penShortcutOverCanvas || Keyboard.FocusedElement is not TextBoxBase))
  {
      SetTool(e.Key == Key.E ? ToolMode.Eraser : ToolMode.Pen);
      Board.Focus();
      _viewModel.StatusText = e.Key == Key.E ? "Pen eraser mode" : "Pen writing mode";
      e.Handled = true;
      return;
  }
  ```
- **Hậu quả cực kỳ nghiêm trọng**:
  - Khi người dùng đang nhập văn bản trong bất kỳ ô TextBox nào (ví dụ: tìm kiếm ghi chú `NoteSearchBox`, đổi tên điểm `PropertyNameBox`, nhập biểu thức đồ thị `GraphExpressionBox`, hoặc nhập lệnh CAS), nếu **vô tình con trỏ chuột đang nằm trên vùng Canvas** (`Board.IsMouseOver == true`):
  - Biểu thức `(penShortcutOverCanvas || Keyboard.FocusedElement is not TextBoxBase)` sẽ luôn trả về `true`!
  - Khi người dùng gõ phím `B` hoặc `E` (ví dụ gõ chữ "table", "box", "equation"): ký tự `B` hoặc `E` **bị nuốt mất**, ứng dụng lập tức chuyển đổi công cụ sang Bút/Tẩy và cướp luôn bàn phím về Board!
- **Yêu cầu khắc phục**:
  - Phải ưu tiên tuyệt đối cho TextBox: Khi đang focus vào một ô nhập liệu (`Keyboard.FocusedElement is TextBoxBase`), **tuyệt đối không bao giờ được kích hoạt phím tắt một phím `B` hay `E`**!
  ```csharp
  if (Keyboard.FocusedElement is not TextBoxBase &&
      Keyboard.Modifiers == ModifierKeys.None &&
      (e.Key is Key.B or Key.E))
  {
      // Kích hoạt Pen / Eraser an toàn
  }
  ```

---

### P0.2. Lỗi xoay ảnh 90° (`rotate`) làm méo tỷ lệ khung hình nghiêm trọng (Squished/Distorted Image)
- **Vị trí**: [`ContextualToolbarInteraction.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Desktop/ContextualToolbarInteraction.cs#L255-L262) & [`NotebookElementInteraction.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Desktop/NotebookElementInteraction.cs#L44-L66).
- **Hiện trạng mã nguồn**:
  ```csharp
  // Tại ContextualToolbarInteraction.cs dòng 258:
  case "rotate":
      if (SelectedImage() is { } rotateImage)
      {
          rotateImage.RotationDegrees = (rotateImage.RotationDegrees + 90) % 360;
          RecordChange(); RenderNotebook();
          ...
      }

  // Tại NotebookElementInteraction.cs dòng 44-54:
  var imageBrush = new ImageBrush(bitmap)
  {
      Stretch = Stretch.Fill,
      ...
      RelativeTransform = new RotateTransform(widget.RotationDegrees, 0.5, 0.5)
  };
  AddCanvasChild(new Border
  {
      Width = widget.Width, Height = widget.Height, // <-- KHÔNG HỀ ĐỔI WIDTH VÀ HEIGHT
      Child = new Border { Background = imageBrush }
  }, widget.X, widget.Y);
  ```
- **Hậu quả**:
  - Giả sử người dùng chèn một bức ảnh chữ nhật nằm ngang kích thước $400 \times 200$ (tỷ lệ $2:1$).
  - Khi bấm xoay 90°, hình ảnh bên trong xoay dọc, nhưng khung chứa `Border` bên ngoài vẫn giữ nguyên kích thước $400 \times 200$.
  - Do thuộc tính `Stretch = Stretch.Fill`, nội dung ảnh dọc bị kéo dãn bẹp ngang để nhồi vào khung ngang $400 \times 200$, làm bức ảnh **bị biến dạng méo mó gấp 4 lần**!
  - Lỗi méo hình này xuất hiện trên cả Canvas lẫn trong file PDF xuất ra (`RenderPageForExport`).
- **Yêu cầu khắc phục**:
  - Khi xoay 90° hoặc 270°, phải hoán đổi kích thước `Width` và `Height` của `ImageWidget`, đồng thời điều chỉnh lại tọa độ `X`, `Y` để ảnh xoay mượt mà quanh tâm của nó:
  ```csharp
  case "rotate":
      if (SelectedImage() is { } rotateImage)
      {
          double centerX = rotateImage.X + rotateImage.Width / 2;
          double centerY = rotateImage.Y + rotateImage.Height / 2;
          (rotateImage.Width, rotateImage.Height) = (rotateImage.Height, rotateImage.Width);
          rotateImage.X = centerX - rotateImage.Width / 2;
          rotateImage.Y = centerY - rotateImage.Height / 2;
          rotateImage.RotationDegrees = (rotateImage.RotationDegrees + 90) % 360;
          RecordChange(); RenderNotebook();
      }
  ```

---

### P0.3. Palm Rejection bị vô hiệu hóa hoàn toàn khi người dùng tắt tính năng Pen Pressure
- **Vị trí**: [`PressureAwareInkCanvas.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Desktop/PressureAwareInkCanvas.cs#L496).
- **Hiện trạng mã nguồn**:
  ```csharp
  protected override void OnPreviewTouchDown(TouchEventArgs e)
  {
      Rect contact = e.GetTouchPoint(this).Bounds;
      bool probablePalm = contact.Width >= 24 || contact.Height >= 24;
      if (_pressureEnabled && probablePalm && Environment.TickCount64 - LastDirectPenInputAt <= 900)
      {
          _suppressedPalmDevices.Add(e.TouchDevice.Id);
          e.Handled = true;
          return;
      }
      base.OnPreviewTouchDown(e);
  }
  ```
- **Hậu quả**:
  - Điều kiện lọc chạm tay: `if (_pressureEnabled && probablePalm && ...)`.
  - Nếu người dùng vào Settings tắt tùy chọn lực nhấn bút (để vẽ nét đều như bút kỹ thuật / dạ quang), biến `_pressureEnabled` sẽ bằng `false`.
  - Khi đó, điều kiện `if (_pressureEnabled && ...)` sẽ không bao giờ được thỏa mãn! **Tính năng chống chạm lòng bàn tay (Palm Rejection) bị tắt ngấm hoàn toàn**! Người dùng tì tay lên màn hình sẽ tạo ra hàng loạt nét vẽ rác bằng ngón/lòng bàn tay.
- **Yêu cầu khắc phục**:
  - Palm Rejection là tính năng bảo vệ phần cứng, **không được phụ thuộc vào việc bật/tắt đường cong lực nhấn** (`_pressureEnabled`). Chỉ cần thiết bị có bút đang hoạt động hoặc vừa di chuyển gần đây (`LastDirectPenInputAt <= 900` hoặc phát hiện bút hover), thì phải luôn kích hoạt chống chạm lòng bàn tay!

---

## 4. P1 — Sai Lệch Kiến Trúc & Tương Tác Cần Khắc Phục

### P1.1. Khôi phục vị trí cửa sổ (`RestoreWindowPlacement`) làm mất vị trí trên hệ thống đa màn hình
- **Vị trí**: [`Phase9Interaction.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Desktop/Phase9Interaction.cs#L54-L66).
- **Hiện trạng**:
  - Mã nguồn chỉ đối chiếu với `SystemParameters.WorkArea` (vốn chỉ đại diện cho **màn hình chính — Primary Monitor**):
  ```csharp
  Rect workArea = SystemParameters.WorkArea;
  if (_uiPreferences.WindowLeft is double left && ... &&
      left + 120 >= workArea.Left && left < workArea.Right - 120)
  ```
  - Nếu người dùng sử dụng 2 màn hình (ví dụ: màn hình phụ nằm bên phải với tọa độ `Left` từ 1920 đến 3840), thì điều kiện `left < workArea.Right - 120` sẽ bị `false`!
  - Ứng dụng kết luận sai là vị trí cửa sổ bị tràn màn hình, và **tự ý bỏ qua vị trí đã lưu hoặc ép cửa sổ nhảy về màn hình chính**.
- **Yêu cầu khắc phục**:
  - Kiểm tra dựa trên diện tích toàn bộ không gian làm việc ảo (Virtual Screen): `SystemParameters.VirtualScreenLeft`, `SystemParameters.VirtualScreenTop`, `SystemParameters.VirtualScreenWidth`, `SystemParameters.VirtualScreenHeight`.

---

### P1.2. Các nút trên `ContextualFloatingBar` cướp Keyboard Focus
- **Vị trí**: [`ContextualFloatingBar.cs`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Desktop/ContextualFloatingBar.cs#L142-L162).
- **Hiện trạng**:
  - Lớp `ContextualFloatingBar` có đặt `Focusable = false;`, nhưng trong hàm `AddButton()`, các đối tượng `Button` con bên trong lại không đặt `Focusable = false;`.
  - Khi người dùng đang chọn một hộp văn bản (TextWidget) hoặc công thức (Equation) và bấm vào nút đổi màu / tăng cỡ chữ / duplicate trên Floating Bar, **nút bấm này sẽ cướp lấy Keyboard Focus từ Canvas/TextWidget**.
  - Kết quả: Hộp văn bản bị mất focus và tự động đóng chế độ chỉnh sửa, gây gián đoạn thao tác liên tục của người dùng.
- **Yêu cầu khắc phục**:
  - Đặt `Focusable = false;` cho toàn bộ các nút bấm và icon trong `ContextualFloatingBar`.

---

### P1.3. `HighContrastTheme.xaml` dùng Static SystemColors thay vì DynamicResource
- **Vị trí**: [`HighContrastTheme.xaml`](file:///d:/FILE/MathNote/MathNote/src/MathNote.Desktop/Themes/HighContrastTheme.xaml#L3-L20).
- **Hiện trạng**:
  ```xaml
  <SolidColorBrush x:Key="AppBackgroundBrush" Color="{x:Static SystemColors.WindowColor}" />
  <SolidColorBrush x:Key="AccentPrimaryBrush" Color="{x:Static SystemColors.HighlightColor}" />
  ```
  - Việc dùng `{x:Static SystemColors...}` khiến màu sắc được gán cứng một lần duy nhất lúc nạp ResourceDictionary. Nếu người dùng đổi bảng màu High Contrast trong Windows Settings (ví dụ từ Desert sang Night Sky), giao diện MathNote sẽ không tự cập nhật theo thời gian thực.
  - Ngoài ra, các token `DangerBrush`, `WarningBrush`, `SuccessBrush` đều đang bị gán chung về `{x:Static SystemColors.WindowTextColor}`, làm mất hoàn toàn ý nghĩa cảnh báo ngữ nghĩa.
- **Yêu cầu khắc phục**:
  - Sử dụng dynamic system brush keys theo đúng chuẩn WPF High Contrast:
    `{DynamicResource {x:Static SystemColors.WindowBrushKey}}` và `{DynamicResource {x:Static SystemColors.HighlightBrushKey}}`.

---

## 5. P2 — Tinh Chỉnh Hiệu Năng & Chi Tiết Giao Diện (UI Polish)

### P2.1. `ContextualFloatingBar` không tự động bám theo khi người dùng cuộn Canvas
- Khi chọn một đối tượng, thanh Floating Bar được tính toán và đặt tọa độ cố định trên Canvas. Nếu người dùng lăn chuột cuộn trang xuống dưới, thanh này trôi theo Canvas và có thể bị che khuất hoặc bay ra khỏi khung nhìn màn hình.
- Cần: Trong sự kiện `BoardScroller_ScrollChanged`, nếu `_contextualFloatingBar` đang hiển thị, hãy cập nhật lại vị trí clamp của nó để nó luôn bám sát đối tượng trong khung nhìn hoặc ẩn đi một cách duyên dáng khi đối tượng trượt hoàn toàn ra ngoài viewport.

### P2.2. Hiển thị Focus Ring rõ ràng khi F6 điều hướng tới Canvas
- Khi bấm `F6` chuyển focus tới `Board` (`PressureAwareInkCanvas`), thanh trạng thái hiển thị *"Notebook canvas"* nhưng trên Canvas không có viền sáng thể hiện đang nhận focus (`FocusVisualStyle`). Người dùng chỉ dùng bàn phím sẽ khó nhận biết Canvas đã sẵn sàng nhận lệnh.

---

## 6. Prompt Hành Động Cụ Thể Giao Cho Codex (Actionable Prompt for Codex)

> **PROMPT ĐỂ GIAO CHO CODEX ĐỂ KHẮC PHỤC PHASE 9**:
>
> "Hãy đọc kỹ toàn bộ tài liệu phản biện tại `docs/feedback_phase_9.md` và giải quyết các vấn đề theo thứ tự ưu tiên:
>
> 1. **Khắc phục ngay P0.1 (Phím tắt nuốt chữ)**:
>    - Trong `MainWindow.xaml.cs` (hàm xử lý phím tắt `B`/`E`), đảm bảo nếu `Keyboard.FocusedElement is TextBoxBase` thì tuyệt đối không bắt phím `B` và `E` để đổi công cụ, tránh nuốt ký tự khi người dùng gõ chữ trong ô tìm kiếm hay công thức.
>
> 2. **Khắc phục ngay P0.2 (Xoay ảnh méo hình)**:
>    - Trong `ContextualToolbarInteraction.cs` (case `"rotate"`), khi xoay 90° hoặc 270°, phải hoán đổi `Width` và `Height` của `ImageWidget` và căn chỉnh lại tọa độ `X`, `Y` để ảnh xoay quanh tâm, loại bỏ hoàn toàn hiện tượng méo bẹp ảnh do `Stretch.Fill`.
>
> 3. **Khắc phục ngay P0.3 (Palm Rejection độc lập với Pressure)**:
>    - Trong `PressureAwareInkCanvas.cs`, bỏ điều kiện `_pressureEnabled` khỏi `OnPreviewTouchDown`. Đảm bảo tính năng chống chạm lòng bàn tay luôn hoạt động khi có thao tác bút, bất kể người dùng có bật tùy chọn lực nhấn hay không.
>
> 4. **Khắc phục P1.1 (Khôi phục vị trí trên đa màn hình)**:
>    - Trong `Phase9Interaction.cs` (`RestoreWindowPlacement`), đối chiếu tọa độ cửa sổ với toàn bộ `SystemParameters.VirtualScreenWidth/Height` thay vì chỉ `SystemParameters.WorkArea` của màn hình chính.
>
> 5. **Khắc phục P1.2 (Floating Bar Focus)**:
>    - Trong `ContextualFloatingBar.cs`, gán `Focusable = false` cho tất cả các nút bấm con để không cướp focus của ô nhập liệu khi bấm nút.
>
> 6. **Bổ sung Smoke Tests**:
>    - Thêm test case xác nhận xoay ảnh 90° bảo toàn tỷ lệ khung hình (hoán đổi $W$ và $H$).
>    - Chạy và đảm bảo smoke test vượt qua sạch sẽ."
