# Thiết kế UI/UX – Quản lý cửa hàng tạp hóa

Chủ sở hữu: designer. Người đọc: web-dev, mobile-dev. Nguồn: docs/01-nghiep-vu.md (kể cả mục "Trả lời của chủ dự án" vòng 1, 2). Thiết kế hình ảnh nằm trên canvas https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm (trang "Tổng quan luồng", "Web quản trị", "App bán hàng"); bảng mã màn -> link artboard ở mục 9.
Phạm vi bản này (T-106): design system, shell web, màn đăng nhập/thiết lập/chọn cửa hàng/quên-đặt lại-đổi mật khẩu. Các mục 5, 6 mô tả luôn bố cục mức khung cho các màn còn lại để dev thấy tổng thể; hình ảnh chi tiết từng màn xem trên canvas (bảng ở mục 9).

## 1. Nguyên tắc chung
- Ngôn ngữ giao diện chỉ tiếng Việt. Tiền: `25.000 đ` (dấu chấm ngăn nghìn, hậu tố " đ"). Giờ: `dd/MM/yyyy HH:mm` theo giờ Việt Nam.
- **Cửa hàng đang chọn luôn hiện rõ** trên topbar web và AppBar app (tên + `store_code`, kèm chấm màu nhận diện). Không có màn nghiệp vụ nào thiếu thông tin này (trừ màn đăng nhập/chọn cửa hàng).
- Một hành động chính mỗi màn: nút chính lớn, đặt ở vị trí cố định (web: góc phải dưới form/đầu bảng; app: đáy màn, thumb zone).
- Ưu tiên tốc độ: app bán hàng không quá 2 chạm từ quét tới thanh toán; thao tác phá hủy (xóa, hủy hóa đơn, xóa giỏ, đăng xuất khi còn giỏ) luôn có xác nhận.
- Không dùng màu làm tín hiệu duy nhất: trạng thái luôn có nhãn chữ hoặc biểu tượng.
- Tương phản chữ >= 4.5:1; vùng chạm app >= 48dp (nút chính 56dp).

## 2. Design tokens

### 2.1 Màu (tông ấm kiểu Claude, chỉ giao diện sáng; không có dark mode)
Phong cách đã đổi từ xanh dương sang tông ấm (chủ dự án, sau vòng 4). Nguồn sự thật hình ảnh là canvas (mục 9); bảng dưới là giá trị chính xác để code.

| Token | Giá trị | Dùng cho |
|---|---|---|
| bg (nền trang) | `#FAF9F5` (Ivory) | Nền trang web/app |
| surface (thẻ, bảng, dialog) | `#FFFFFF` | Thẻ, bảng, ô nhập |
| sidebar | `#F5F4ED` | Nền sidebar web |
| border | `rgba(31,30,29,0.12)` | Viền thẻ, ô nhập, đường kẻ bảng |
| text | `#141413` | Chữ chính |
| text-secondary | `#5E5D59` | Chữ phụ, nhãn |
| text-muted | `#73726C` | Chú thích, placeholder (không dùng cho thông tin bắt buộc) |
| accent (Clay) | `#D97757` | Nhấn nhẹ, logo, chấm/biểu tượng nhấn, viền focus |
| primary (nút chính) | `#B85A3A` | Nút chính, mục menu đang chọn (chữ/icon) |
| primary-hover | `#A24E31` | Hover/pressed nút chính; màu liên kết |
| link | `#A24E31` | Liên kết |
| oat | `#E3DACC` (Oat) | Nền mục chọn, chip, badge trung tính |
| hover | `rgba(115,114,108,0.10)` | Nền hover dòng bảng/mục menu |
| on-primary | `#FFFFFF` | Chữ trên nút chính |
| success | chữ `#3F6B2E`, nền `#E6EEDC` | Hoàn tất, Hoạt động, quét thành công |
| warning | chữ `#8A6512`, nền `#F5ECD3` | Tồn thấp/âm, giá bán < giá nhập, cảnh báo |
| danger | chữ `#B23A2B`, nền `#F7E1DC` | Lỗi, hủy, xóa, Ngưng/Khóa |
| info | chữ `#2A6CB8`, nền `#E3ECF7` | Thông tin, ghi chú |

Thang xám ấm (chỉ dùng các giá trị này, không dùng xám lạnh): `#3D3D3A`, `#87867F`, `#B0AEA5`, `#D1CFC5`, `#E8E6DC`, `#F0EEE6`.
Thang Clay (cho primary của thư viện): 50 `#FBF1EC`, 100 `#F5DDD1`, 200 `#EEC4B0`, 300 `#E6A68A`, 400 `#E29274`, 500 `#D97757`, 600 `#B85A3A`, 700 `#A24E31`, 800 `#843F27`, 900 `#66311E`, 950 `#3D1C10`.
Badge/alert dùng cặp chữ + nền ở bảng trên (đã đủ tương phản >= 4.5:1), không tự pha độ mờ.

Màu nhận diện cửa hàng (ĐÃ CHỐT, vòng 4; bảng màu mới): SuperAdmin chọn khi tạo/sửa cửa hàng, 1 trong 6 màu `#D97757`, `#6A9BCC`, `#788C5D`, `#C46686`, `#2E9191`, `#6B4D9E` (API lưu mã màu; dữ liệu cũ dùng bảng màu xanh trước đó cần chuyển đổi, báo db/backend-dev); hiện ở chấm trong chip cửa hàng và dải 3px trên topbar/AppBar. Mục đích: nhìn là biết đang ở cửa hàng nào, tránh thao tác nhầm.

### 2.2 Font và cỡ chữ
- Font tiêu đề (tiêu đề trang, tiêu đề thẻ lớn, số tổng tiền hiển thị lớn nếu canvas dùng): **Source Serif 4** weight 500. Font nội dung, nhãn, nút, bảng: **Be Vietnam Pro** (đủ dấu tiếng Việt). Dự phòng: serif hệ thống / system-ui. Đóng gói file font trong ứng dụng (web: self-host; Flutter: asset, cả hai subset `latin`, `vietnamese`) để chạy không cần mạng. Kiểm tra Source Serif 4 hiển thị đủ dấu tiếng Việt trước khi chốt.
- Số tiền, cột số: `font-variant-numeric: tabular-nums`, căn phải, đậm 600.

| Vai trò | Web | App (M3) | Đậm |
|---|---|---|---|
| Hiển thị (tổng tiền lớn) | 32/40 (Be Vietnam Pro) | displaySmall 36/44 (Be Vietnam Pro) | 700 |
| Tiêu đề trang | 24/32 (Source Serif 4) | headlineSmall 24/32 (Source Serif 4) | 500 |
| Tiêu đề thẻ/mục | 18/28 (Source Serif 4) | titleMedium 16/24 (Be Vietnam Pro) | 500 / 600 |
| Nội dung | 14/22 | bodyLarge 16/24 | 400 |
| Nhãn, nút | 14/20 | labelLarge 14/20 (nút lớn 16) | 500 |
| Chú thích | 12/16 | bodySmall 12/16 | 400 |

### 2.3 Spacing, bo góc, bóng
- Spacing lưới 4/8: 4, 8, 12, 16, 24, 32, 48, 64. Khoảng cách trong form: 16; giữa các thẻ: 24; lề trang web 24; lề app 16.
- Bo góc: sm 6 (badge, ô nhỏ), md 8 (nút, ô nhập), lg 12 (thẻ, dialog), xl 16 (bottom sheet, khung quét), pill 999 (chip, chip cửa hàng).
- Đổ bóng: thẻ phẳng, ưu tiên viền `border`; `sh-1` 0 1px 2px rgba(31,30,29,.06) khi cần nổi nhẹ; `sh-2` 0 8px 24px rgba(31,30,29,.14) cho dialog/menu nổi.
- Độ cao điều khiển web: ô nhập/nút 40, nút trang đăng nhập 48. Dòng bảng 48.
- Chuyển động: 150-200 ms ease-out; tôn trọng `prefers-reduced-motion`.

### 2.4 Logo (app "Tạp Hoá VV")
- Ý tưởng: tiệm tạp hóa nhìn chính diện, chỉ hình, KHÔNG có chữ nào (chủ dự án yêu cầu): mái hiên 4 sọc viền dưới lượn sóng, bên dưới là thân tiệm nhỏ hơn với cửa ra vào vòm (cửa khoét thấy nền). Hình phẳng, chỉ dùng path; 2 khối lớn (mái hiên, thân tiệm) nên vẫn nhận ra ở 48px.
- Màu: nền `#B85A3A` (primary); sọc sáng và thân tiệm `#FAF9F5` (Ivory); sọc xen kẽ `#E6A68A` (Clay 300). Giữ nguyên màu primary, không thêm bóng/gradient.
- Vùng an toàn: lớp foreground (khung 1024) nằm trọn trong vòng tròn đường kính 620 ở tâm; không thêm inset hay phóng to khi xuất.
- File ở `src/mobile/assets/logo/`:
  - `logo.svg`: nền đặc phủ kín, không bo góc (hệ điều hành tự bo), hình phóng 1.3 lần; dùng cho icon iOS, icon Android cũ và logo trong app.
  - `logo_foreground.svg`: nền trong suốt; foreground của Android adaptive icon, nền adaptive `#B85A3A`.

## 3. Component dùng chung và trạng thái
Web = PrimeNG; app = widget Material 3. Mọi component có đủ trạng thái trong cột "Trạng thái".

| Component | Web (PrimeNG) | App (Flutter) | Trạng thái cần có |
|---|---|---|---|
| Nút (chính/phụ/chữ/nguy hiểm) | `p-button` (severity primary/secondary/danger) | `FilledButton`, `OutlinedButton`, `TextButton`; nút chính cao 56dp | mặc định, hover/pressed, disabled, loading (spinner, chặn bấm đúp - BR-35) |
| Ô nhập, ô mật khẩu, ô tiền | `pInputText`, `p-password`, `p-inputNumber` (locale vi, hậu tố đ) | `TextField` filled/outlined, `keyboardType` phù hợp | mặc định, focus, lỗi (viền + dòng lỗi dưới ô), disabled/chỉ đọc (vd `code`, `store_code` sau khi tạo) |
| Chọn (danh mục, đơn vị, cửa hàng) | `p-select` có `filter` | `SearchAnchor`/bottom sheet có ô tìm | rỗng ("Chưa có danh mục"), loading, lỗi |
| Bảng dữ liệu | `p-table` (lazy, phân trang, sắp xếp, chọn nhiều) | `ListView` dòng 2-3 tầng, vuốt để xóa | loading (skeleton 5 dòng), rỗng, lỗi + "Thử lại", không kết quả lọc |
| Thanh lọc/tìm | ô tìm + `p-select` lọc + nút "Xóa lọc" | thanh tìm + chip lọc | đang lọc (hiện số bộ lọc), debounce 300 ms |
| Dialog xác nhận | `p-confirmdialog`/`p-dialog` | `AlertDialog`/bottom sheet | thường, nguy hiểm (nút đỏ, nêu rõ đối tượng), loading khi gửi |
| Toast/Snackbar | `p-toast` góc phải trên | `SnackBar` | thành công, lỗi, cảnh báo, thông tin |
| Badge trạng thái | `p-tag` | `Chip` nhỏ | Hoạt động/Khóa, Hoàn tất/Đã hủy, Ngưng hoạt động, Tồn thấp/Âm |
| Chip cửa hàng | nút pill trên topbar, mở menu đổi cửa hàng | chip/tiêu đề AppBar, chạm mở màn đổi cửa hàng | 1 cửa hàng (không chạm), nhiều cửa hàng (có mũi tên), cửa hàng ngưng (nhãn đỏ) |
| Thẻ sản phẩm (quét) | không dùng | bottom sheet/thẻ nổi: tên, giá lớn, đơn vị, tồn, `code` | tìm thấy, không tìm thấy, tem cửa hàng khác, lỗi mạng, tồn <= 0 (cảnh báo) |
| Dòng giỏ hàng | không dùng | tên, đơn giá, bộ chỉnh -/+ (48dp), thành tiền, vuốt xóa | bình thường, tồn không đủ (cảnh báo vàng nhưng vẫn bán), giá đã đổi |
| Thanh tổng tiền (app) | không dùng | cố định ở đáy màn quét/giỏ: "N món" + tổng lớn + nút Thanh toán | giỏ trống (nút vô hiệu, tổng 0 đ), có món |
| Empty state | icon + tiêu đề + mô tả + nút hành động | như web, căn giữa | mỗi danh sách có câu riêng (mục 7) |
| Banner/Alert trong trang | `p-message` | `MaterialBanner`/khối trong form | lỗi, cảnh báo, thông tin, thành công |
| Màn "không quyền" | trang 403 | màn 403 | xem mục 7 |
| Phân trang | `p-paginator` (10/20/50, mặc định 20) | tải thêm khi cuộn (20/lần) | |
| Loading | `p-skeleton`, thanh tiến trình mỏng đầu trang | `CircularProgressIndicator`/shimmer | tải trang đầu, tải lại, gửi form |

### 3.1 Icon
Thư viện đi kèm framework, không dùng bộ icon khác: Web = **PrimeIcons 7.0.0** (`<i class="pi pi-xxx">`, kiểm tra tên theo đúng phiên bản `primeicons` đang cài); App = **Material Icons của Flutter** biến thể **rounded** (`Icons.xxx_rounded`) dùng thống nhất toàn app (không trộn outlined/sharp). Canvas dùng Material Symbols Rounded (cùng tên glyph) chỉ để minh họa; code Flutter dùng `Icons.xxx_rounded`.

Quy ước:
- Cỡ: web 16 px trong menu/bảng/nút, 20 px trong ô tìm/alert, 48 px trong empty state; app 24 dp mặc định, 20 dp trong chip, 32-48 dp trong empty state, 52 dp+ ở màn thành công.
- Màu: kế thừa màu chữ (`currentColor`/`IconTheme`); chỉ tô màu ngữ nghĩa cho trạng thái: success, warning, danger, primary cho mục đang chọn. Không dùng icon màu thay chữ cho thông tin quan trọng.
- Icon kèm chữ ở: menu điều hướng, nút chính ("Thêm sản phẩm", "Thanh toán", "In tem"), banner/alert, empty state. Chỉ icon ở nơi chật: hành động dòng bảng (Sửa, Xóa, ⋯), nút -/+ số lượng, đèn flash, đóng, hiện/ẩn mật khẩu.
- Nút chỉ icon bắt buộc có nhãn tiếng Việt: web `pTooltip` + `aria-label`; app `Tooltip`/`semanticLabel` (ví dụ "Sửa", "Xóa", "Bật đèn flash"). Vùng chạm app >= 48dp kể cả khi icon 24dp.
- Icon trang trí (đi kèm chữ) ẩn khỏi trình đọc màn hình (`aria-hidden`, `excludeFromSemantics`).
- Nút phá hủy (Xóa, Hủy hóa đơn): icon `trash`/`delete` chỉ hiện trong menu hoặc nút đỏ có chữ, có xác nhận.

| Chức năng | Web (PrimeIcons) | App (Flutter Icons) |
|---|---|---|
| Tổng quan | `pi-home` | `home_rounded` |
| Sản phẩm | `pi-box` | `inventory_2_rounded` |
| Danh mục | `pi-tags` | `sell_rounded` |
| Đơn vị tính | `pi-sliders-h` | `straighten_rounded` |
| Hóa đơn | `pi-receipt` | `receipt_long_rounded` |
| Nhân viên | `pi-users` | `group_rounded` |
| Sổ tồn (Kho) | `pi-warehouse` | `warehouse_rounded` |
| Nhật ký thao tác | `pi-history` | `history_rounded` |
| Cửa hàng (SuperAdmin) | `pi-shop` | `storefront_rounded` |
| Quản trị viên | `pi-shield` | `shield_rounded` |
| Bán hàng (tab app) | - | `point_of_sale_rounded` |
| Tài khoản / người dùng | `pi-user` | `person_rounded` |
| Thêm | `pi-plus` | `add_rounded` |
| Sửa | `pi-pencil` | `edit_rounded` |
| Xóa | `pi-trash` | `delete_rounded` |
| Thêm khác (menu dòng) | `pi-ellipsis-h` | `more_horiz_rounded` |
| In tem | `pi-print` | `print_rounded` (Sau MVP) |
| Mã QR / xem trước tem | `pi-qrcode` | `qr_code_2_rounded` |
| Tìm kiếm | `pi-search` | `search_rounded` |
| Lọc / Xóa lọc | `pi-filter` / `pi-filter-slash` | `filter_list_rounded` |
| Quét mã (màn quét, nút quét) | `pi-barcode` | `qr_code_scanner_rounded` |
| Nhập mã thủ công | `pi-pencil` | `keyboard_rounded` |
| Chọn ảnh | `pi-image` | `image_rounded` |
| Đèn flash | `pi-bolt` | `flashlight_on_rounded` |
| Âm báo khi quét | `pi-volume-up` | `volume_up_rounded` |
| Rung khi quét | - | `vibration_rounded` |
| Giỏ hàng / Thêm vào giỏ | - | `shopping_cart_rounded` |
| Tăng / giảm số lượng | - | `add_rounded` / `remove_rounded` |
| Thanh toán | - | `payments_rounded` |
| Tiền mặt | `pi-money-bill` | `payments_rounded` |
| Chuyển khoản | `pi-credit-card` | `account_balance_rounded` |
| Đăng xuất | `pi-sign-out` | `logout_rounded` |
| Đổi mật khẩu | `pi-key` | `key_rounded` |
| Mật khẩu / khóa | `pi-lock` | `lock_rounded` |
| Hiện / ẩn mật khẩu | `pi-eye` / `pi-eye-slash` | `visibility_rounded` / `visibility_off_rounded` |
| Đổi cửa hàng | `pi-arrow-right-arrow-left` | `swap_horiz_rounded` |
| Mở menu xổ (chip cửa hàng, select) | `pi-chevron-down` | `expand_more_rounded` |
| Quay lại | `pi-arrow-left` | `arrow_back_rounded` |
| Đóng | `pi-times` | `close_rounded` |
| Thành công | `pi-check-circle` | `check_circle_rounded` |
| Lỗi | `pi-times-circle` | `error_rounded` |
| Cảnh báo (tồn thấp, giá lệch) | `pi-exclamation-triangle` | `warning_amber_rounded` |
| Thông tin | `pi-info-circle` | `info_rounded` |
| Rỗng | `pi-inbox` | `inbox_rounded` |
| Mất kết nối | `pi-wifi` | `cloud_off_rounded` |
| Tải lại / Thử lại | `pi-refresh` | `refresh_rounded` |
| Chưa có quyền | `pi-lock` | `lock_rounded` |
| Khóa / mở khóa nhân viên | `pi-lock` / `pi-lock-open` | `lock_rounded` / `lock_open_rounded` |
| Chuyển nhân viên sang cửa hàng khác | `pi-arrow-right-arrow-left` | `swap_horiz_rounded` |
| Điều chỉnh tồn | `pi-sort-alt` | - |
| Tải PDF | `pi-download` | - |
| Gỡ / bỏ khỏi danh sách | `pi-times` | `close_rounded` |
| Không tìm thấy mã | - | `search_off_rounded` |
| Chưa cấp quyền camera | - | `no_photography_rounded` |
| Mở cài đặt hệ thống | - | `settings_rounded` |
| Thêm vào giỏ (nút thẻ quét) | - | `add_shopping_cart_rounded` |
| Chuyển trang con (dòng Tài khoản) | `pi-chevron-right` | `chevron_right_rounded` |

Tiêu chuẩn thông báo lỗi: dùng thông điệp tiếng Việt từ API (docs/04) nguyên văn; lỗi từng ô nằm dưới ô; lỗi chung (mạng, 500) ở banner đầu form/toast kèm "Thử lại".

### 3.2 Quy tắc placeholder cho ô bắt buộc
- Mọi ô nhập/chọn bắt buộc (nhãn có dấu `*`) phải có placeholder; ô tùy chọn nên có nếu giúp hiểu định dạng.
- Placeholder là ví dụ giá trị gợi ý, tiếng Việt, mở đầu "VD: ..." với ô nhập chữ/số; ô chọn dùng "Chọn ...". Không lặp lại nhãn, không thay nhãn (nhãn luôn hiện phía trên ô, vẫn có `*`).
- Màu chữ placeholder = token text phụ (`#5E5D59`, web `text.mutedColor`, app `onSurfaceVariant`), tỷ lệ tương phản >= 4.5:1 trên nền ô; phải nhìn khác chữ đã nhập (chữ nhập dùng `#141413`).
- Biến mất khi bắt đầu gõ; không dùng placeholder để hiển thị lỗi hay quy tắc (quy tắc để ở dòng gợi ý dưới ô). Ô mật khẩu dùng "Nhập mật khẩu" (không nêu mật khẩu ví dụ thật).
- Web: thuộc tính `placeholder` của `pInputText`/`p-inputNumber`/`p-select`/`p-password`; App: `InputDecoration.hintText` (+ `hintStyle` theo `onSurfaceVariant`).

#### Bảng "Placeholder ô bắt buộc"
| Màn | Ô (bắt buộc *) | Placeholder |
|---|---|---|
| W01 | Tên cửa hàng | VD: Tạp hóa Bà Tư |
| W01 | Mã cửa hàng | VD: TH01 |
| W01 | Họ tên | VD: Nguyễn Văn An |
| W01 | Tên đăng nhập | VD: nguyenvanan |
| W01 | Email | VD: an@example.com |
| W01 | Mật khẩu / Nhập lại mật khẩu | Nhập mật khẩu / Nhập lại mật khẩu |
| W02, A01 | Tên đăng nhập | VD: nguyenvanan |
| W02, A01 | Mật khẩu | Nhập mật khẩu |
| W04 | Email | VD: an@example.com |
| W05 | Mật khẩu mới / Nhập lại | Nhập mật khẩu mới / Nhập lại mật khẩu mới |
| W06, A03, A03b | Mật khẩu hiện tại / mới / nhập lại | Nhập mật khẩu hiện tại / Nhập mật khẩu mới / Nhập lại mật khẩu mới |
| W09, A12 | Tên sản phẩm | VD: Mì Hảo Hảo tôm chua cay 75g |
| W09, A12 | Danh mục | Chọn danh mục |
| W09, A12 | Đơn vị | Chọn đơn vị tính |
| W09, A12 | Giá bán | VD: 5.000 |
| W09, A12 (tùy chọn) | Giá nhập / Tồn ban đầu / Barcode | VD: 3.500 / VD: 100 / VD: 8934563138165 |
| W10 | Tồn mới | VD: 48 |
| W10 | Lý do | VD: Kiểm kê thực tế lệch, hàng hư hỏng |
| W12 | Tên danh mục | VD: Mì, cháo, phở ăn liền |
| W13 | Tên đơn vị | VD: Gói |
| W15 (dialog Hủy hóa đơn) | Lý do hủy | VD: Khách trả hàng, nhập sai món |
| W16 (dialog thêm) | Họ tên / Tên đăng nhập / Mật khẩu tạm | VD: Trần Thị Bích / VD: tranthibich / Nhập mật khẩu tạm |
| W17 | Tên cửa hàng / Mã cửa hàng | VD: Tạp hóa Bà Tư / VD: TH02 |
| W17 | Màu nhận diện | Chọn màu (chấm màu, mặc định chưa chọn thì hiện nhãn này) |
| W18 | Chọn Admin hiện có | Tìm theo tên đăng nhập |
| W18 (tạo mới) | Họ tên / Tên đăng nhập / Email / Mật khẩu tạm | VD: Lê Văn Cường / VD: levancuong / VD: cuong@example.com / Nhập mật khẩu tạm |
| W18 (tạo mới) | Vai trò | Chọn vai trò |
| W22 (dialog Từ chối) | Lý do từ chối | VD: Sai giá, trùng sản phẩm |
| W23 | Tiền tố / Đơn vị giá | Chọn tiền tố (20-29) / Chọn đơn vị giá |
| W09, A12 (tùy chọn) | Mã hàng cân | VD: 00123 |
| W09, A12 (tùy chọn) | Hạn sử dụng | Không có hạn (chọn lịch hoặc gõ dd/MM/yyyy) |
| A16 | Tìm sản phẩm | VD: Mì Hảo Hảo |
| A05 | Tên hoặc mã sản phẩm | VD: Mì Hảo Hảo hoặc SP000123 |
| A09 | Khách đưa (Tiền mặt) | VD: 100.000 |

Ô tùy chọn (địa chỉ, SĐT, ghi chú, mô tả) cũng nên có placeholder gợi ý (VD: 0901 234 567) nhưng không bắt buộc. Màn mới có ô bắt buộc phải bổ sung dòng vào bảng này. Canvas cần cập nhật placeholder theo bảng (báo phiên điều phối).

### 3.3 Trạng thái ô ảnh sản phẩm (T-802; BR-71, BR-73, UC31-19)
Một component dùng chung "ô ảnh" (web `product-thumb`, app `ProductThumb`), bo góc sm 6 (ô nhỏ) hoặc lg 12 (ô lớn), tỷ lệ vuông, ảnh `object-fit: cover`. Chỉ giao diện; không đổi nghiệp vụ.

| Trạng thái | Khi nào | Nền / viền | Biểu tượng (web / app) | Chữ hiển thị (chính xác) | Màu chữ + icon |
|---|---|---|---|---|---|
| Có ảnh | Tải được ảnh | Không nền | - | - | - |
| Đang tải | Đang lấy ảnh (có mạng) | Skeleton `#F0EEE6` chạy shimmer 150-200 ms; tắt shimmer khi `prefers-reduced-motion` | - | Không chữ; nhãn đọc màn hình "Đang tải ảnh" | - |
| Hình mẫu | Sản phẩm chưa có ảnh (không phải lỗi) | Nền `#F0EEE6`, viền liền `border` | `pi-image` / `image_rounded` | "Chưa có ảnh" | `#5E5D59` (text-secondary) |
| Không có ảnh | (a) mất mạng trên app (BR-73); (b) ảnh chỉ nằm ổ đĩa khi bật Azure (UC31-19); (c) link/kho ảnh lỗi khi đang có mạng | Nền `#F0EEE6`, viền nét đứt 1px `#B0AEA5` (khác hình mẫu bằng viền đứt + icon) | `pi-wifi` / `cloud_off_rounded` | "Không có ảnh" | `#5E5D59` |

Quy tắc chung:
- Ba nguyên nhân (a), (b), (c) dùng cùng một trạng thái "Không có ảnh": không toast, không hộp thoại, không banner, không màu đỏ/vàng (BR-73). Có mạng lại thì ảnh tự hiện khi mở lại màn/cuộn tới; chạm vào ô lớn (W09, A07, A12) thử tải lại im lặng.
- Không lưu/đệm ảnh trên máy; trạng thái Đang tải chỉ có khi có mạng. Mất mạng thì bỏ qua Đang tải, hiện thẳng "Không có ảnh".
- Hình mẫu và "Không có ảnh" luôn có chữ, không chỉ màu. Nhãn trợ năng = đúng chữ hiển thị (web `aria-label`, app `Semantics`); web thêm `pTooltip`.
- Cỡ chữ theo ô: ô 48x48 xếp dọc: icon 16 + chữ 10 (ngoại lệ duy nhất dưới cỡ chú thích 12 vì ô chỉ 48), căn giữa, tối đa 2 dòng ("Chưa có / ảnh", "Không có / ảnh"), không cắt `...`, lề trong 2. Ô >= 96: icon 24-32 + chữ 12 một dòng. Ô lớn (form/chi tiết): icon 32-48 + chữ 14 một dòng.
- Dòng bảng web có cột ảnh cao 56 (thay 48) để chứa ô 48x48.

Áp dụng theo màn (mọi chỗ hiện ảnh ở BR-71):
| Màn | Vị trí ô ảnh | Kích thước | Trạng thái hiện được |
|---|---|---|---|
| W08 Sản phẩm | Cột ảnh đầu bảng | 48x48 | Đủ 4 trạng thái; skeleton dòng bảng gồm cả ô ảnh |
| W09 Form sản phẩm | Khu ảnh đầu form (xem lớn + Thêm/Thay/Xóa ảnh) | 160x160 | Đủ 4; Hình mẫu kèm nút "Chọn ảnh"; "Không có ảnh" không chặn Lưu; lỗi tải ảnh lên (BR-70) vẫn là banner riêng "Chưa tải được ảnh" + "Thử lại" (không đổi) |
| W22 Duyệt sản phẩm | Cột ảnh trong bảng, xem lớn trong chi tiết | 48x48; lớn 160x160 | Đủ 4; Admin duyệt được dù "Không có ảnh" |
| A05 Nhập mã (kết quả tìm tên) | Đầu dòng kết quả | 48x48 | Đủ 4 |
| A07 (a-g) Thẻ thông tin khi quét | Đầu thẻ nổi | 72x72 | Đủ 4; thẻ vẫn đủ tên, giá, tồn khi mất mạng; A07f (Chờ duyệt) cũng dùng |
| A08 Giỏ hàng | Đầu dòng giỏ | 48x48 | Đủ 4; mất mạng giữa chừng không báo lỗi, không chặn Thanh toán |
| A11 Sản phẩm (danh sách), A11b chi tiết | Đầu dòng; đầu thẻ chi tiết | 48x48; 160 rộng | Đủ 4 |
| A12 Form sản phẩm (A12b) | Khu ảnh đầu form | 160x160 | Như W09; nút "Chụp ảnh"/"Chọn ảnh" |
| A15 Sản phẩm tôi đã tạo (danh sách duyệt) | Đầu dòng | 48x48 | Đủ 4; badge trạng thái duyệt không phụ thuộc ảnh |
| A16 Gắn vào sản phẩm có sẵn | Đầu dòng trong sheet | 48x48 | Đủ 4 (ngoài danh sách task, cùng BR-71) |

Ánh xạ code: web `product-thumb` dùng `p-skeleton` cho Đang tải và token `#F0EEE6`/`#B0AEA5`/`#5E5D59`; app `ProductThumb` dùng `Image.network` với `loadingBuilder` (Đang tải) và `errorBuilder` (Không có ảnh), không dùng `cached_network_image`/cache đĩa (BR-73).

## 4. Layout và điều hướng nền tảng

### 4.1 Web admin
```
+------------------------------------------------------------------+
| Topbar 56: [logo] [Chip cửa hàng: ● Tạp hóa A · TH01 v]  ...  [avatar menu] |
+---------+--------------------------------------------------------+
| Sidebar | Breadcrumb / Tiêu đề trang          [Hành động chính]  |
| 240     | Thanh lọc: [Tìm...] [Danh mục v] [Xóa lọc]             |
|         | Bảng (header cố định, dòng 48, phân trang dưới)        |
+---------+--------------------------------------------------------+
```
- Sidebar thu gọn thành icon (72) dưới 1024 px; dưới 768 px ẩn, mở bằng nút menu. Thiết kế chính cho 1280 px+.
- Topbar: dải 3px màu cửa hàng ở mép trên; chip cửa hàng (tên + mã) mở menu liệt kê cửa hàng được gán, cửa hàng hiện tại có dấu tick, cửa hàng ngưng có nhãn; chọn cửa hàng khác thì tải lại dữ liệu (UC24-2). Admin chỉ 1 cửa hàng: chip hiển thị nhưng không mở menu. Avatar menu: họ tên, vai trò, Đổi mật khẩu, Đăng xuất.
- Menu theo vai trò:

| Mục | SuperAdmin | Admin |
|---|---|---|
| Tổng quan | Có | Có |
| Sản phẩm (cột Tồn, Điều chỉnh tồn, In tem) | Có | Có |
| Danh mục | Có | Có |
| Đơn vị tính | Có | Có |
| Hóa đơn | Có | Có |
| Nhân viên | Có | Có |
| Kho > Sổ tồn (UC-27) | Có | Có |
| Hệ thống > Nhật ký thao tác (UC-28) | Có (gồm bản ghi không gắn cửa hàng) | Có (chỉ phạm vi cửa hàng được gán, BR-52) |
| Sản phẩm > tab Chờ duyệt (W22) | Có | Có |
| Hệ thống > Cài đặt cửa hàng / mã cân (W23) | Có | Có |
| Hệ thống > Cửa hàng, Quản trị viên | Có | Ẩn |

  Staff không vào được web. Menu ẩn mục không có quyền, API vẫn kiểm tra (403).
- Mọi trang danh sách: tiêu đề + nút chính (Thêm) góc phải; thanh lọc/tìm; bảng; phân trang. Form thêm/sửa: dialog (form <= 6 trường) hoặc trang riêng (sản phẩm). Hành động dòng: nút icon "Sửa", menu "..." cho Xóa/khác.
- Chưa chọn cửa hàng (Admin nhiều cửa hàng) thì chặn mọi route nghiệp vụ, chuyển về màn Chọn cửa hàng.

### 4.2 App (Material 3, Android ưu tiên, iOS làm sau)
- `NavigationBar` đáy 4 đích: **Sản phẩm** (mặc định), **Bán hàng** (màn quét; 2 chế độ **Tra giá** (mặc định) | **Bán hàng**, thanh giỏ chỉ hiện ở chế độ Bán hàng; đổi 2026-12-01, thay mô tả A04 nếu khác), **Hóa đơn**, **Tài khoản**. Màn chi tiết đẩy lên bằng `Navigator` kèm nút Back trong AppBar (không phụ thuộc nút Back phần cứng của Android).
- AppBar nghiệp vụ: tiêu đề = tên cửa hàng (một dòng, cắt `...`), dòng phụ = `store_code` + tên màn; dải màu 3px. Admin nhiều cửa hàng chạm vào để đổi cửa hàng (cảnh báo xóa giỏ nếu còn món - BR-43). Staff: không chạm.
- Màn quét: camera full màn hình, không AppBar nền đặc, thanh điều khiển nổi.
- Tương thích iOS: chỉ dùng widget Material cross-platform; không dùng API chỉ Android (Back phần cứng, `Toast` native, `Intent`, quyền kiểu Android). Rung dùng `HapticFeedback`; âm báo bằng gói âm thanh đa nền tảng; xin quyền camera/thư viện ảnh kèm câu giải thích (Info.plist `NSCameraUsageDescription`, `NSPhotoLibraryUsageDescription`). Tôn trọng safe area (tai thỏ/home indicator).
- Chỉ giao diện sáng (tông ấm), không có dark mode.

## 5. Màn hình Web
Ký hiệu: UC = use case trong 01. Trạng thái mặc định mọi màn: loading, lỗi mạng (banner + Thử lại), không quyền (403) - chi tiết mục 7.

| Mã | Màn | Mục đích / Bố cục / Thành phần | Hành động chính | Điều hướng |
|---|---|---|---|---|
| W01 | Thiết lập lần đầu (UC-01) | Trang auth, thẻ giữa 480 px, 2 nhóm: "Cửa hàng đầu tiên" (tên*, mã cửa hàng* 2-10 A-Z/0-9, tự viết hoa, gợi ý "Không sửa được sau khi lưu") và "Tài khoản SuperAdmin" (họ tên*, tên đăng nhập*, email*, mật khẩu*, nhập lại*). Quy tắc mật khẩu hiển thị dưới ô. Lỗi theo ô. | "Tạo tài khoản" | Thành công -> Tổng quan. Đã có tài khoản -> chuyển Đăng nhập |
| W02 | Đăng nhập (UC-02) | Trang auth: logo, tên đăng nhập, mật khẩu (nút hiện/ẩn), liên kết "Quên mật khẩu?". Lỗi: sai thông tin, khóa tạm 15 phút, tài khoản khóa, Staff không có quyền web, cửa hàng ngưng. | "Đăng nhập" | 1 cửa hàng -> Tổng quan; nhiều -> W03 |
| W03 | Chọn cửa hàng (UC-24) | Sau đăng nhập, khi thuộc nhiều cửa hàng; tiêu đề "Chọn cửa hàng để làm việc"; lưới/danh sách thẻ: chấm màu, tên, `store_code`, địa chỉ, nhãn "Dùng gần nhất" (chọn sẵn, viền primary), nhãn "Ngưng hoạt động" (chọn được, chỉ xem). Ô tìm hiện khi > 8 cửa hàng. Nút "Đăng xuất" ở góc. | Chạm thẻ hoặc "Vào cửa hàng" (Enter vào cửa hàng được chọn sẵn) | -> Tổng quan của cửa hàng. Hiển thị cả khi đổi cửa hàng từ chip (dạng menu nhanh) |
| W04 | Quên mật khẩu (UC-05) | Trang auth: ô email; sau gửi hiện thông báo trung tính ("Nếu email tồn tại, chúng tôi đã gửi liên kết...") + nút quay lại. | "Gửi liên kết" | <-> W02 |
| W05 | Đặt lại mật khẩu (từ liên kết) | Trang auth: mật khẩu mới, nhập lại. Trạng thái: liên kết hết hạn/đã dùng (khối lỗi + nút "Yêu cầu liên kết mới"). | "Đặt mật khẩu" | -> W02 kèm toast thành công |
| W06 | Đổi mật khẩu (UC-04) | Trong shell, trang hẹp 480 px: hiện tại, mới, nhập lại; thanh kiểm tra quy tắc (>= 8 ký tự, có chữ, có số). Ghi chú "Các thiết bị khác sẽ bị đăng xuất". | "Lưu mật khẩu" | Avatar menu -> trang này |
| W07 | Tổng quan | Shell + 3 thẻ số cho cửa hàng đang chọn: hóa đơn hôm nay, doanh thu hôm nay (hóa đơn Completed), sản phẩm sắp hết (<= 5), thẻ "Chờ duyệt: N" (chỉ khi N > 0, bấm -> W22) + lối tắt "Thêm sản phẩm", "Xem hóa đơn". Báo cáo đầy đủ là Sau MVP. | Lối tắt | |
| W08 | Sản phẩm (UC-10..14, 23) | Bảng: [chọn], **Ảnh nhỏ 40x40 (hình mẫu nếu chưa có)**, Mã (`SP000123`), Tên + barcode + nhãn "Chờ duyệt" vàng nếu có, Danh mục, Đơn vị, Giá bán, Giá nhập (ẩn nếu không quyền), Tồn (tô vàng khi <= 5, đỏ khi <= 0), **HSD** (sau cột Tồn, rộng 104, `dd/MM/yyyy`, chữ thường màu text, ô trống khi không có hạn; không tô màu, không nhãn "Đã hết hạn", không lọc/sắp xếp theo hạn; GĐ11), Hành động. **Quy tắc ẩn cột:** từ 1280 px hiện đủ; dưới 1280 px (gồm 1024, sidebar 72) ẩn cột Danh mục và Đơn vị, hiện chúng ở dòng phụ dưới tên ("Danh mục · Đơn vị", cạnh barcode); cột HSD luôn giữ; không cuộn ngang ở 1024 và 1280. Lọc: ô tìm (tên/mã/barcode, Enter nhận cả máy quét USB), danh mục, tồn (Tất cả/Sắp hết/Hết/âm), trạng thái duyệt (Tất cả/Chờ duyệt) - Dán mã vạch dài vào ô tìm thì tra như quét; dán mã tem cân (cửa hàng đã bật) hiện thêm "Thành tiền theo tem 45.000 đ". Thanh chọn nhiều: "In tem (N)". Dòng có barcode: ô tích vô hiệu (mờ), tooltip "Sản phẩm đã có mã vạch, không cần in tem", không có nút "In tem" ở cột Hành động; "Chọn tất cả" bỏ qua dòng có barcode (BR-06a). | "Thêm sản phẩm" | Sửa -> W09; "Điều chỉnh tồn" -> dialog; "In tem" (chỉ dòng không barcode) -> W11 |
| W09 | Form sản phẩm | Trang riêng 2 cột: trái thông tin (tên*, danh mục*, đơn vị*, barcode), phải giá & tồn (giá bán*, giá nhập, tồn ban đầu, theo dõi tồn). `code` chỉ đọc khi sửa. **Khu "Ảnh sản phẩm"** (đầu cột trái, khung 160x160): hình mẫu, "Tải ảnh lên" hoặc kéo-thả, xem trước, "Thay ảnh", "Xóa ảnh"; lỗi "Ảnh tối đa 5 MB, chỉ JPEG/PNG/WebP". **Ô "Mã hàng cân"** (tùy chọn, 5 chữ số, chỉ hiện khi cửa hàng đã bật mã cân; gợi ý "Trùng mã hàng (PLU) đã cài trên cân"; lỗi "Mã hàng cân đã dùng cho sản phẩm X"; có giá trị thì tự tắt theo dõi tồn kèm ghi chú). **Ô "Hạn sử dụng"** (tùy chọn, cột phải dưới "Tồn ban đầu"; GĐ11): ô ngày PrimeNG `p-datepicker` định dạng `dd/MM/yyyy`, chọn lịch (lịch tiếng Việt: thứ T2..CN, tháng "Tháng 12") hoặc gõ tay; placeholder "Không có hạn" (chữ mờ); nút xóa (x) hiện khi có giá trị, xóa = về không có hạn. Lỗi dưới ô "Hạn sử dụng không hợp lệ." (31/02, ngoài 01/01/2000..31/12/2099). Ngày đã qua: lưu bình thường, không cảnh báo, không đổi màu. "Lưu và thêm tiếp" làm trống ô này. Staff không có quyền: không vào form. Admin tạo: "Đã duyệt"; SP Chờ duyệt: banner vàng đầu trang "Sản phẩm do <người tạo> tạo lúc ..., chờ duyệt" + nút "Duyệt" / "Từ chối" (mở dialog lý do, xem W22). Sau lưu: **thêm nút "Lưu và thêm tiếp"** (chỉ khi tạo mới; form trống nhưng giữ danh mục + đơn vị vừa chọn, con trỏ về ô Tên, toast "Đã lưu <tên>"). Sau lưu: nếu KHÔNG có barcode thì hiện thẻ QR xem trước `TH01:SP000123` + "In tem"; nếu có barcode thì chỉ hiện thông tin sản phẩm, không có thẻ QR/nút In tem (BR-06a, BR-06b). Cảnh báo vàng khi giá bán < giá nhập; lỗi barcode trùng "Mã vạch đã được dùng cho sản phẩm X" (+ gợi ý khôi phục nếu đã xóa mềm). Lỗi phiên bản "Dữ liệu đã thay đổi, tải lại". | "Lưu", "Lưu và thêm tiếp" | Hủy -> W08 |
| W10 | Điều chỉnh tồn | Dialog: tên + tồn hiện tại, tồn mới (số nguyên), lý do* (bắt buộc), lịch sử gần đây (trước -> sau, lý do, người, giờ). | "Lưu điều chỉnh" | |
| W11 | In tem QR (UC-13) | Trang/dialog lớn: trái danh sách sản phẩm + số bản (1-200), phải xem trước; chọn khổ: 50x30 mm hoặc A4 lưới 3x8. Tem: QR, tên (tối đa 2 dòng), giá, `code`. Nút in mở hộp thoại trình duyệt, "Tải PDF". Sản phẩm có barcode (từ W08, W09 hoặc URL) bị loại khỏi danh sách và lưới xem trước; hiện banner vàng "Sản phẩm đã có mã vạch, không cần in tem" kèm tên/mã sản phẩm bị loại. Không còn sản phẩm nào: vô hiệu "In"/"Tải PDF". API trả 422 `LABEL_HAS_BARCODE`: hiện `detail`, không in. | "In" | |
| W12 | Danh mục (UC-08) | Bảng Tên, Ghi chú, Số sản phẩm, Hành động; thêm/sửa bằng dialog; xóa bị chặn nếu còn sản phẩm ("Còn N sản phẩm đang dùng"). | "Thêm danh mục" | |
| W13 | Đơn vị tính (UC-09) | Giống W12 (tên <= 30 ký tự). | "Thêm đơn vị" | |
| W14 | Hóa đơn (UC-22) | Bảng: Mã (`HD20261123-0007`), Thời gian, Người bán, Phương thức, Tổng, Trạng thái. Lọc: khoảng ngày (mặc định hôm nay), người bán, trạng thái, tìm theo mã. Dòng tổng cộng hóa đơn Completed phía trên bảng. | Chọn dòng | -> W15 |
| W15 | Chi tiết hóa đơn | Trang: đầu (mã, trạng thái, người bán, giờ, phương thức, khách đưa, tiền thừa, ghi chú), bảng dòng (snapshot tên, SL, đơn giá, thành tiền), tổng. Đã hủy: khối đỏ nêu lý do, người hủy, giờ. | "Hủy hóa đơn" (dialog nguy hiểm, lý do bắt buộc) | Quay lại W14 |
| W16 | Nhân viên (UC-06, 07, 26) | Bảng của cửa hàng đang chọn: Họ tên, Tên đăng nhập, Trạng thái, Quyền quản lý sản phẩm (công tắc). Menu dòng: Sửa, Đặt lại mật khẩu, Khóa/Mở khóa, Chuyển cửa hàng. Dialog thêm: họ tên, tên đăng nhập, mật khẩu tạm, cờ quyền, ghi chú "Nhân viên phải đổi mật khẩu lần đầu". Dialog chuyển: chọn cửa hàng đích (chỉ cửa hàng mình quản lý, trừ hiện tại; cửa hàng ngưng bị mờ) + cảnh báo phiên bị đăng xuất, cờ đặt lại về tắt. | "Thêm nhân viên" | |
| W17 | Cửa hàng (UC-25, SuperAdmin) | Bảng mọi cửa hàng: Tên, Mã, Địa chỉ, SĐT, Số Admin, Trạng thái, Hành động. Form: tên*, mã* (khóa sau khi lưu), màu nhận diện* (chọn 1 trong 6 chấm màu), địa chỉ, SĐT. Menu: Sửa, Quản trị viên, Ngưng/Mở lại hoạt động (xác nhận nêu hậu quả BR-44). Cửa hàng chưa có Admin: nhãn cảnh báo vàng "Chưa có Admin". | "Thêm cửa hàng" | Quản trị viên -> W18 |
| W18 | Quản trị viên của cửa hàng | Tab/trang trong W17: danh sách Admin (họ tên, tên đăng nhập, email, vai trò). "Thêm": chọn Admin hiện có (tìm theo tên đăng nhập) hoặc tạo mới (họ tên, tên đăng nhập, email, mật khẩu tạm, vai trò Admin/SuperAdmin). Gỡ: xác nhận; chặn khi là Admin cuối (BR-40/46) bằng thông báo rõ lý do, nút gỡ bị vô hiệu. Thông tin quản trị hiển thị được, dữ liệu nghiệp vụ cửa hàng không được gán thì không hiện (UC25-13). | "Thêm quản trị viên" | |
| W20 | Sổ tồn (UC-27) | Menu Kho > Sổ tồn (toàn cửa hàng) và tab "Lịch sử tồn" trong chi tiết sản phẩm (cùng bảng, đã lọc theo sản phẩm). Lọc: sản phẩm (tên/mã/barcode), loại (Tồn ban đầu, Bán, Hủy hóa đơn, Điều chỉnh), khoảng thời gian (mặc định 30 ngày), người thực hiện, mã hóa đơn. Bảng mới nhất trước: Thời điểm, Sản phẩm (nhãn "Đã xóa" nếu xóa mềm), Loại (badge), Thay đổi (+xanh/-đỏ), Tồn trước, Tồn sau, Tham chiếu (mã hóa đơn là liên kết), Người. Chỉ xem. | Lọc | Mã hóa đơn -> W15 |
| W21 | Nhật ký thao tác (UC-28) | Menu Hệ thống > Nhật ký thao tác. Lọc: khoảng thời gian (mặc định 24 giờ), người dùng (tên đăng nhập), nhóm hành động, kết quả (Thành công/Thất bại), mức (Info/Warning/Error), nguồn (Web/App), từ khóa (mã đối tượng, mã lỗi). Bảng: Thời điểm, Người dùng, Nhóm, Hành động, Đối tượng, Kết quả, Mức, Nguồn. Dòng thất bại: nền đỏ nhạt + viền trái đỏ (Error) hoặc vàng (Warning) + badge "Thất bại"; có nút nhanh "Chỉ xem lỗi". Chạm dòng mở ngăn chi tiết bên phải: giá trị trước/sau, mã lỗi, IP, nguồn. Chỉ xem, không có nút sửa/xóa. | Lọc, mở chi tiết | |
| W22 | Duyệt sản phẩm (UC-29) | Trang trong menu Sản phẩm > tab "Chờ duyệt" (kèm số lượng) hoặc từ thẻ ở W07; Admin/SuperAdmin. Bảng: [chọn], Ảnh 56x56 (bấm xem lớn), Tên + barcode, Danh mục, Giá bán, Người tạo, Giờ tạo, Hành động ("Duyệt", "Từ chối", "Sửa" -> W09). Thanh chọn nhiều: "Duyệt đã chọn (N)". Dialog "Từ chối": tên SP, lý do* (placeholder "VD: Sai giá, trùng sản phẩm"), nút nguy hiểm "Từ chối"; trống -> lỗi dưới ô, giữ Chờ duyệt. Xung đột 2 Admin: toast "Sản phẩm không ở trạng thái chờ duyệt" + làm mới. Rỗng: "Không có sản phẩm chờ duyệt". Staff không thấy trang (ẩn menu, 403). | "Duyệt", "Duyệt đã chọn" | Sửa -> W09; Duyệt xong toast xanh, dòng biến mất |
| W23 | Cài đặt mã cân (UC-32) | Menu Hệ thống > Cài đặt cửa hàng (hoặc tab trong W17 theo cửa hàng đang chọn); Admin/SuperAdmin sửa, Staff không vào. Thẻ 640 px: công tắc "Bật mã cân" (mặc định tắt), khi bật: "Tiền tố" (chọn 20-29, mặc định 20), "Đơn vị giá" (1 / 10 / 100 đ), khối giải thích cấu trúc tem (2x + mã hàng 5 số + thành tiền 5 số + kiểm tra), ví dụ động `2000123450001` = 45.000 đ theo cấu hình, ghi chú "Nhập Mã hàng cân cho sản phẩm ở form Sản phẩm". Tắt: cảnh báo "Tem cân sẽ được xử lý như mã vạch thường". Đổi có ghi nhật ký. | "Lưu cài đặt" | Lưu -> toast; liên kết "Gán mã hàng cân cho sản phẩm" -> W08 |
| W19 | 403 / 404 | Trang giữa: icon, "Bạn không có quyền truy cập trang này" / "Không tìm thấy trang", nút "Về trang chính". | | |

Cột "Giá nhập" và nút/menu không có quyền được ẩn hẳn (không làm mờ), trừ mục cần giải thích (nút xóa vô hiệu có tooltip lý do).

## 6. Màn hình App
| Mã | Màn | Bố cục / Thành phần | Hành động chính | Điều hướng |
|---|---|---|---|---|
| A01 | Đăng nhập (UC-02, 05-5) | Logo, tên đăng nhập, mật khẩu (hiện/ẩn), nút lớn. Dòng nhỏ dưới: "Quên mật khẩu? Liên hệ chủ cửa hàng để đặt lại mật khẩu." (không có form email). Lỗi dạng khối đỏ trên nút. | "Đăng nhập" (56dp) | Staff/Admin 1 cửa hàng -> A04 (hoặc A03 nếu bắt buộc đổi mật khẩu); nhiều cửa hàng -> A02 |
| A02 | Chọn cửa hàng (UC-24) | Danh sách thẻ lớn (chấm màu, tên, mã, nhãn "Dùng gần nhất" chọn sẵn, nhãn "Ngưng hoạt động" -> vào chỉ xem). Cũng dùng khi đổi cửa hàng từ AppBar (kèm hộp thoại cảnh báo xóa giỏ nếu còn món). | "Vào cửa hàng" | -> A04 |
| A03 | Đổi mật khẩu | 3 ô + quy tắc. Chế độ bắt buộc (lần đăng nhập đầu, sau khi được đặt lại): không có nút Back/bỏ qua, tiêu đề "Đặt mật khẩu mới". | "Lưu mật khẩu" | -> A04 |
| A04 | Quét / Bán hàng (UC-15, 16, 20, 21, 30) | **Camera full màn hình**, khung ngắm vuông bo góc (4 góc dày, đường quét chạy), gợi ý "Đưa tem QR hoặc mã vạch vào khung". Bố cục dọc, thiết kế chuẩn ở **360 x 640 dp** (không tràn ngang/dọc, không cuộn; mọi vùng nằm trong SafeArea): (1) **Hàng trên** (cao 48, lề 16): chip cửa hàng co giãn `Expanded` (tên cắt `...`, chiều rộng tối thiểu 0) + nút **Đèn pin** icon 48x48 (ẩn nếu máy không có đèn; bật = nền primary-container). (2) **Hàng 2** (cao 40): SegmentedButton "Bán hàng / Tra giá" chiếm trọn chiều ngang (2 phân đoạn bằng nhau, chữ 14). (3) **Dải trạng thái dữ liệu** (khi cần, cao 36, ngay dưới hàng 2): offline/cũ (xem A04c..A04e). (4) **Khung ngắm** vuông cạnh = min(rộng - 96, 240) dp, căn giữa vùng còn lại, gợi ý 1 dòng ngay dưới khung (chữ 14, nền đen mờ 55% để đọc trên camera). (5) **Hàng nút phụ** ngay trên thanh tổng tiền: 3 nút ô vuông bo 12, cao 56, mỗi nút rộng (360 - 32 - 16) / 3 = 104 dp, icon 24 trên nhãn 12 một dòng: **Nhập mã**, **Dán mã**, **Tải ảnh lên** (nhãn không xuống dòng; cỡ chữ hệ thống lớn thì nút cao lên, nhãn tối đa 2 dòng, không đẩy nút ra ngoài). (6) Sát đáy: **thanh tổng tiền luôn hiển thị** cao 72 (N món, tổng lớn tabular, nút "Thanh toán" 56dp co theo nội dung, tối thiểu 120 dp); kéo/chạm thanh mở giỏ (A08) bottom sheet. Tổng chiều cao cố định ≈ 48 + 40 + 56 + 72 + khung 240 + gợi ý 32 = 488 dp, dư cho dải 36 và NavigationBar 80 trên màn 640 (khung ngắm tự co xuống 200 dp khi chiều cao còn lại < 120 dp). Quét được: phản hồi thành công + khung chớp xanh + thẻ A07 trượt lên và giữ đến khi người dùng thao tác; tạm dừng đọc mã mới khi thẻ mở. Chế độ Bán hàng: món CHƯA vào giỏ; phải bấm "Thêm vào giỏ" (bộ chọn số lượng, mặc định 1) hoặc đóng thẻ. Bỏ qua mã trùng 1,5 giây. **Phản hồi 3 kiểu khác nhau** (nhận biết không cần nhìn): tìm thấy = rung 1 nhịp ngắn + bíp cao, khung chớp xanh; không tìm thấy/lỗi mã (tem sai, giá 0, mã cân không hợp lệ) = rung 2 nhịp + âm trầm khác, khung chớp đỏ; tem cửa hàng khác = như lỗi. Dán mã: đọc bộ nhớ tạm rồi tra như quét; trống -> snackbar "Bộ nhớ tạm trống"; dài quá 100 ký tự -> "Nội dung dán không phải mã"; ảnh -> "Không có văn bản để dán, hãy dùng Tải ảnh lên". Tải ảnh lên mở thư viện (A06). Nhập mã mở A05. | Quét; Nhập mã; Dán mã; Tải ảnh lên; Đèn pin; "Thanh toán" | -> A05, A06, A07, A08, A09 |
| A04c | Quét: offline, dữ liệu mới (UC-30) | Biến thể A04: dải xám-cam nhạt "Đang offline, giá cập nhật lúc HH:mm" (icon đám mây gạch). Nút "Thêm vào giỏ" ở thẻ vô hiệu "Cần kết nối mạng"; "Thanh toán" vô hiệu nếu cần mạng; giỏ có sẵn giữ nguyên. | | |
| A04d | Quét: offline, dữ liệu cũ > 24 giờ | Dải vàng "Giá có thể đã cũ (cập nhật lúc ...)". Vẫn tra được; thẻ có nhãn "Giá offline". | | |
| A04e | Quét: offline > 7 ngày (chặn) | Camera mờ, khối giữa: "Dữ liệu offline đã quá 7 ngày, hãy kết nối mạng" + nút "Thử lại" 56dp; không đọc mã. Nhập/Dán/Tải ảnh vô hiệu. | "Thử lại" | |
| A05 | Nhập mã | Bottom sheet: ô nhập tên hoặc mã (giữ nguyên chữ gõ, KHÔNG tự viết hoa, chỉ trim), nút "Tìm"; trống -> "Vui lòng nhập mã hoặc tên". Tìm: tra chính xác trước (BR-04), không thấy thì tìm theo tên/mã (Q-10): 1 kết quả -> A07; nhiều -> danh sách trong sheet, mỗi dòng **ảnh nhỏ 48x48 (hình mẫu nếu chưa có ảnh)**, tên, giá, `code`, nhãn "Chờ duyệt" nếu có, chạm dòng -> A07; 0 -> "Không tìm thấy sản phẩm". Offline: tra trên danh mục offline (nhãn "Giá offline"). Dùng khi camera bị từ chối quyền (màn quét hiện hướng dẫn cấp quyền + nút "Nhập mã" + "Mở cài đặt"). | "Tìm" | Kết quả như A07 |
| A06 | Tải ảnh lên / chọn mã từ ảnh (UC-21) | Nút "Tải ảnh lên" ở A04; mở thư viện ảnh; nhiều mã trong ảnh -> bottom sheet danh sách mã để chọn; không có mã -> snackbar "Không đọc được mã trong ảnh". | Chọn mã | Như A07 |
| A07 | Kết quả quét (bottom sheet/thẻ) | 4 biến thể: (1) Tìm thấy: **ảnh sản phẩm bên trái (72x72, bo 8; chưa có ảnh thì hình mẫu icon hộp)**, tên, giá lớn, đơn vị, `code`, nhãn "Chờ duyệt" (badge vàng cạnh tên, vẫn bán được), **dòng "HSD: dd/MM/yyyy"** (chữ 14, màu text phụ, dưới `code`; chỉ khi có hạn, không có hạn thì không có dòng; không đổi màu, không nhãn "Đã hết hạn"; hiện cả Tra giá, Bán hàng, thẻ "Giá offline"; GĐ11), tồn, cảnh báo tồn (vàng "Tồn còn N", đỏ khi <= 0, vẫn cho bán), bộ chọn số lượng -/+ (48dp, 1..9999) và nút "Thêm vào giỏ" (56dp) hiện thành tiền dòng; thêm xong thẻ đóng, quét tiếp được (chế độ Tra giá: chỉ xem, không có bộ chọn và nút). (2) Không tìm thấy: "Không tìm thấy sản phẩm" + mã vừa quét; nếu có quyền: nút chính "Tạo sản phẩm mới" (56dp, mở A12 tạo nhanh, barcode điền sẵn) và nút phụ "Gắn vào sản phẩm có sẵn" (-> A16); ngược lại "Báo chủ cửa hàng". Offline: "Không tìm thấy trong dữ liệu offline (cập nhật lúc ...)", không có nút tạo/gắn. (5) Hàng cân (UC-32): tên SP + dòng "Thành tiền theo tem: 45.000 đ" lớn, nhãn "Hàng cân"; Bán hàng: "Thêm vào giỏ" thêm x1 = thành tiền tem (không có bộ chọn số lượng); tìm theo tên: nút vô hiệu "Quét tem cân"; offline: chỉ xem. (6) Lỗi tem cân: "Mã cân không hợp lệ" / "Không tìm thấy hàng cân mã 00999" (không có nút tạo) / "Tem cân có giá 0"; khối đỏ, không thêm giỏ. (7) Giá offline: thêm nhãn "Giá offline", ẩn tồn. (3) Tem cửa hàng khác: khối đỏ "Tem này thuộc cửa hàng khác (TH02)", không thêm giỏ, tự quay lại quét. (4) Lỗi mạng: "Không kết nối được máy chủ" + "Thử lại". Staff không thấy giá nhập. | Thêm vào giỏ / Tạo mới | A12 (tạo mới, barcode điền sẵn) |
| A08 | Giỏ hàng | Màn đầy đủ hoặc sheet: danh sách dòng (ảnh nhỏ 48x48, tên, nhãn "Hàng cân" nếu có, đơn giá, -/số/+ 48dp, thành tiền, vuốt xóa), cảnh báo tồn không đủ ("Tồn còn 1" vàng), nút "Xóa giỏ" (xác nhận), thanh tổng tiền + "Thanh toán". Giỏ trống: empty state "Chưa có món nào. Quét mã để thêm.", nút Thanh toán vô hiệu. Số lượng nhập tay 1..9999; 0 thì hỏi xóa dòng. | "Thanh toán" | -> A09 |
| A09 | Thanh toán (UC-17) | Tổng tiền hiển thị rất lớn trên cùng; chọn Tiền mặt / Chuyển khoản (SegmentedButton). Tiền mặt: ô "Khách đưa" (bàn phím số), hàng nút gợi ý (Đủ tiền, 20k, 50k, 100k, 200k, 500k), dòng "Tiền thừa" lớn xanh, hoặc "Chưa đủ tiền" đỏ + nút vô hiệu. Chuyển khoản: ghi chú "Đã nhận tiền trong tài khoản?" (khách đưa = tổng). Lỗi lưu: banner + "Thử lại" (giữ giỏ, cùng `client_request_id`). Giá đổi: hộp thoại liệt kê món + giá mới để xác nhận. Món đã xóa: hộp thoại yêu cầu bỏ khỏi giỏ. | "Hoàn tất" (56dp, loading chống bấm đúp) | -> A10 |
| A10 | Thanh toán thành công | Icon dấu tick xanh, "Thanh toán thành công", mã hóa đơn, tổng, phương thức, tiền thừa lớn. | "Đơn mới" (xóa giỏ, về A04) | Link nhỏ "Xem hóa đơn" |
| A11 | Sản phẩm | Ô tìm + nút quét; danh sách (tên, giá, tồn, `code`); lọc danh mục. Dòng có ảnh nhỏ 48x48 bên trái. **Dòng phụ thêm "HSD dd/MM/yyyy" (chữ 12, màu text phụ) khi có hạn** (GĐ11). **A11b (chi tiết, mã `A11b-san-pham-chi-tiet-staff`): thêm dòng "Hạn sử dụng: dd/MM/yyyy" sau Đơn vị khi có hạn, chỉ xem.** Nút FAB "Thêm" chỉ hiện khi có quyền. Staff cờ bật có chip lọc "Tôi đã tạo" -> A15. Chạm dòng -> thẻ chi tiết (Sửa nếu có quyền). Staff không thấy giá nhập; tồn chỉ xem. | Tìm/quét | A12 |
| A12 | Form sản phẩm (UC-18, 19) | Form 1 cột: tên*, danh mục* và đơn vị* (chọn bằng danh sách có tìm), giá bán*, tồn, **"Hạn sử dụng" (tùy chọn, GĐ11: ô cao 56 sau Tồn, placeholder "Không có hạn", chạm mở `showDatePicker` tiếng Việt (locale vi), hiển thị `dd/MM/yyyy`, nút "Xóa hạn" (icon x, 48dp) khi có giá trị; lỗi "Hạn sử dụng không hợp lệ."; ngày đã qua lưu bình thường không cảnh báo; có cả ở tạo nhanh từ mã lạ; offline: ô giữ nguyên nhưng "Lưu" vô hiệu như BR-64)**, barcode (chỉ đọc khi điền từ quét + nút "Quét lại"/"Quét barcode"), giá nhập (chỉ Admin), theo dõi tồn. Lỗi barcode trùng, mã không hợp lệ (có `:` hoặc > 14 ký tự). **Khu "Ảnh sản phẩm"** đầu form (khung 120x120, bo 12): hình mẫu + 2 nút "Chụp ảnh" (camera) và "Chọn ảnh" (thư viện), 48dp; sau chọn: xem trước + "Chụp lại"/"Xóa ảnh"; lỗi "Ảnh tối đa 5 MB, chỉ JPEG/PNG/WebP"; từ chối quyền camera: khối hướng dẫn cấp quyền + "Mở cài đặt", form vẫn lưu được. Tạo nhanh từ mã lạ (A04/A07): barcode điền sẵn chỉ đọc, form gọn (tên, danh mục, đơn vị, giá bán, ảnh tùy chọn). Offline: nút "Lưu" vô hiệu "Cần kết nối mạng", dữ liệu đang nhập giữ nguyên. Ảnh tải sau khi lưu SP; lỗi tải ảnh: snackbar "Chưa tải được ảnh" + "Thử lại" (SP đã lưu). Sau lưu: màn thành công có "Quét tiếp" và, nếu đang ở chế độ bán, "Thêm vào giỏ ngay"; Staff cờ bật thấy thêm dòng "Đã gửi chủ cửa hàng duyệt" (SP bán được ngay, nhãn "Chờ duyệt"); Admin: "Đã duyệt". | "Lưu" | |
| A15 | Sản phẩm tôi đã tạo (UC-29, Staff cờ bật) | Từ A11 chip "Tôi đã tạo". Danh sách: ảnh nhỏ, tên, giá, `code`, badge trạng thái: "Chờ duyệt" (vàng), "Đã duyệt" (xanh), "Bị từ chối" (đỏ) kèm dòng lý do của Admin ngay dưới. Lọc nhanh theo trạng thái (chip). Chỉ xem; chạm dòng Chờ duyệt -> A12 sửa (không thấy giá nhập). Rỗng: "Bạn chưa tạo sản phẩm nào". | Xem trạng thái | A12 |
| A16 | Gắn vào sản phẩm có sẵn (BR-05a) | Bottom sheet từ A07(2): tiêu đề "Gắn mã vừa quét vào sản phẩm", chip mã quét; ô tìm theo tên (placeholder "VD: Mì Hảo Hảo"); danh sách có ảnh nhỏ, tên, `code`. Sản phẩm đã có barcode: dòng mờ, không chạm được, ghi "Đã có mã vạch, sửa trong Sửa sản phẩm". Chọn xong: hộp xác nhận "Gắn mã ... vào ...?"; thành công: snackbar + mở thẻ A07 của sản phẩm. Offline: vô hiệu. | "Gắn mã" | A07 |
| A13 | Hóa đơn của tôi (UC-22) | Danh sách hóa đơn trong ngày của mình (mã, giờ, tổng, trạng thái); chi tiết chỉ xem (không có nút hủy). Rỗng: "Hôm nay chưa có hóa đơn". Admin dùng app xem toàn bộ cửa hàng. | | |
| A14 | Tài khoản | Họ tên, vai trò, cửa hàng hiện tại (+ "Đổi cửa hàng" cho Admin), dòng "Dữ liệu offline: Đã tải N sản phẩm, cập nhật HH:mm" + nút "Đồng bộ ngay", Đổi mật khẩu, công tắc "Âm báo khi quét" và "Rung khi quét", Đăng xuất (còn giỏ: cảnh báo "Giỏ hàng sẽ bị xóa"). | | |

Phản hồi quét (A04): thành công = rung 1 nhịp (`HapticFeedback.mediumImpact`) + bíp cao + khung chớp success 200 ms; không tìm thấy/mã không hợp lệ = rung 2 nhịp + âm trầm khác + khung chớp danger (hai kiểu phải phân biệt được không cần nhìn). Phản hồi tắt được bằng công tắc ở A14 (đã chốt).

## 7. Trạng thái chuẩn
| Trạng thái | Web | App |
|---|---|---|
| Loading | Skeleton đúng hình bảng/thẻ; nút gửi có spinner và bị khóa | Shimmer/spinner giữa màn; nút "Hoàn tất" có spinner |
| Rỗng | Danh sách: icon + "Chưa có sản phẩm nào" + nút "Thêm sản phẩm". Sau lọc: "Không có kết quả, thử bỏ bớt bộ lọc" + "Xóa lọc" | "Chưa có món nào. Quét mã để thêm."; Hóa đơn "Hôm nay chưa có hóa đơn" |
| Lỗi | Banner đỏ trên bảng/form: thông điệp + "Thử lại"; lỗi từng ô dưới ô | Snackbar/banner + "Thử lại"; mất mạng: "Không kết nối được máy chủ" |
| Thành công | Toast xanh góc phải trên, tự tắt 4 s | Màn thành công (thanh toán, tạo sản phẩm) hoặc snackbar |
| Không quyền | Trang 403 "Bạn không có quyền truy cập trang này"; bản ghi cửa hàng khác = 404 "Không tìm thấy" (không lộ sự tồn tại) | Màn 403 giữa màn + "Về màn chính"; quyền bị thu hồi giữa phiên: làm mới quyền và ẩn nút (UC18-5); 401 -> về đăng nhập kèm thông báo |
| Cửa hàng ngưng | Banner vàng cố định dưới topbar: "Cửa hàng đã ngưng hoạt động, chỉ xem" | Banner dưới AppBar, nút Bán hàng/Thanh toán vô hiệu |
| Phiên hết hạn | Chuyển Đăng nhập kèm "Phiên đã hết hạn" | Như web |

## 8. Ánh xạ token sang công nghệ

### 8.1 PrimeNG (web)
Dùng theme preset kế thừa Aura (cú pháp `definePreset`, kiểm tra tên token theo đúng phiên bản PrimeNG đang cài). Không có dark mode: đặt `darkModeSelector: false` (hoặc selector không bao giờ được gán) để PrimeNG không đổi theo hệ điều hành.
| Token thiết kế | PrimeNG |
|---|---|
| primary 50..950 | `semantic.primary.50..950` = thang Clay ở 2.1; `colorScheme.light.primary.color` = 600 (`#B85A3A`), `hoverColor` = 700 (`#A24E31`), `activeColor` = 800, `contrastColor` `#FFFFFF`; `highlight.background` = Oat `#E3DACC`, `highlight.color` = text |
| neutral | `semantic.colorScheme.light.surface.0..950` = `#FFFFFF`, `#FAF9F5`, `#F5F4ED`, `#F0EEE6`, `#E8E6DC`, `#D1CFC5`, `#B0AEA5`, `#87867F`, `#73726C`, `#5E5D59`, `#3D3D3A`, `#141413` (ánh xạ bậc cho khớp thang token của phiên bản đang cài); `content.background` `#FFFFFF`, `content.borderColor` `rgba(31,30,29,0.12)`, `text.color` `#141413`, `text.mutedColor` `#5E5D59`, `text.hoverColor` `#141413`; nền trang `#FAF9F5`, sidebar `#F5F4ED`; hover `rgba(115,114,108,0.10)` |
| success / warning / danger / info | Dùng `severity` của `p-tag`/`p-button`/`p-message`: `success`, `warn`, `danger`, `info`; ghi đè cặp chữ/nền ở 2.1 (success `#3F6B2E`/`#E6EEDC`, warn `#8A6512`/`#F5ECD3`, danger `#B23A2B`/`#F7E1DC`, info `#2A6CB8`/`#E3ECF7`) |
| bo góc | `primitive.borderRadius`: sm 6, md 8, lg 12, xl 16; `formField.borderRadius` = md |
| chiều cao ô/nút | `formField.paddingX/Y` để đạt 40px (trang auth: size lớn 48) |
| font | `body { font-family: 'Be Vietnam Pro', system-ui, sans-serif }`; tiêu đề (`h1..h3`, tiêu đề dialog/thẻ) `font-family: 'Source Serif 4', Georgia, serif; font-weight: 500`; font self-host `@font-face` có subset `latin`, `vietnamese` |
| bóng | `overlay.modal.shadow` = sh-2; thẻ phẳng, viền thay bóng |
| bảng | `datatable`: header nền `#F5F4ED`, hàng 48px, viền `rgba(31,30,29,0.12)`, hover `rgba(115,114,108,0.10)` |
| locale | `primeng.config` locale vi (tháng/thứ, "Không có kết quả"), `p-inputNumber` locale `vi-VN`, hậu tố " đ" |
Biến CSS tùy biến thêm (ngoài PrimeNG): `--store-accent` (màu cửa hàng), `--space-1..` (4/8), `--tabular-nums`.

### 8.2 Flutter Material 3
| Token | Flutter |
|---|---|
| Khởi tạo | `ThemeData(useMaterial3: true, colorScheme: ColorScheme.fromSeed(seedColor: Color(0xFFD97757)))` rồi ghi đè: `primary` 0xFFB85A3A, `onPrimary` 0xFFFFFFFF, `primaryContainer` Oat 0xFFE3DACC, `onPrimaryContainer` 0xFF141413, `secondary` Clay 0xFFD97757, `error` 0xFFB23A2B, `errorContainer` 0xFFF7E1DC, `surface` 0xFFFAF9F5 (nền trang), `surfaceContainerLowest` 0xFFFFFFFF (thẻ), `surfaceContainer` 0xFFF5F4ED, `onSurface` 0xFF141413, `onSurfaceVariant` 0xFF5E5D59, `outline` 0xFF73726C, `outlineVariant` viền (31,30,29 alpha 0.12). Vì `fromSeed` sinh màu lạ, đặt từng màu bằng `copyWith` thay vì tin vào palette tự sinh |
| success, warning, info | Không có trong `ColorScheme`: dùng `ThemeExtension` `AppSemanticColors{success, successBg, warning, warningBg, info, infoBg}` (giá trị ở 2.1) |
| Màu cửa hàng | Đọc từ dữ liệu cửa hàng (SuperAdmin chọn), áp vào chấm + dải AppBar |
| Font | Asset Be Vietnam Pro (400/500/600/700) và Source Serif 4 (500) khai báo trong `pubspec`; `textTheme` theo bảng 2.2 (headline/title lớn dùng Source Serif 4 500, còn lại Be Vietnam Pro); tổng tiền dùng `FontFeature.tabularFigures()` |
| Bo góc | `shapeSmall` 6/`shapeMedium` 8/`shapeLarge` 12/`shapeExtraLarge` 16 qua theme của `FilledButton`, `Card`, `InputDecorationTheme`, `BottomSheetThemeData` |
| Nút | `FilledButtonThemeData(style: minimumSize Size(88, 48))`; nút chính lớn `Size.fromHeight(56)` |
| Vùng chạm | `materialTapTargetSize: padded`; bộ -/+ trong giỏ 48x48 |
| Spacing | Hằng số `AppSpacing` 4/8/12/16/24/32 |
| Chế độ | Chỉ `ThemeMode.light` (không có dark mode, không cần `darkTheme`) |
| Thanh hệ thống | `SafeArea`, `NavigationBarThemeData` indicator = primary-container |

## 9. Mã màn và liên kết canvas
Canvas: https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm (đặt `CANVAS`). Liên kết màn = `CANVAS#artboard-<mã-màn>`, mã artboard lấy theo tên file nguồn của canvas (`.design-canvas/project/<mã-màn>.dc.html`). Ví dụ: `CANVAS#artboard-W08-san-pham`, `CANVAS#artboard-A04-quet`. Canvas là nguồn sự thật hình ảnh; nếu mô tả ở mục 5, 6 và canvas khác nhau, báo designer.
### Web quản trị (trang canvas "Web quản trị")
| Mã | Màn | Artboard (`CANVAS#artboard-...`) |
|---|---|---|
| W01 | Thiết lập lần đầu | `W01-thiet-lap` |
| W02 | Đăng nhập | `W02-dang-nhap` |
| W03 | Chọn cửa hàng | `W03-chon-cua-hang` |
| W04 | Quên mật khẩu | `W04-quen-mat-khau` |
| W05 | Đặt lại mật khẩu | `W05-dat-lai-mat-khau` |
| W06 | Đổi mật khẩu | `W06-doi-mat-khau` |
| W07 | Tổng quan | `W07-tong-quan` |
| W08 | Sản phẩm (mẫu bảng lọc/tìm/phân trang) | `W08-san-pham` |
| W09 | Form sản phẩm | `W09-form-san-pham` |
| W10 | Điều chỉnh tồn | `W10-dieu-chinh-ton` |
| W11 | In tem QR | `W11-in-tem` |
| W12 | Danh mục | `W12-danh-muc` |
| W13 | Đơn vị tính | `W13-don-vi-tinh` |
| W14 | Hóa đơn | `W14-hoa-don` |
| W15 | Chi tiết hóa đơn | `W15-chi-tiet-hoa-don` |
| W15b | Chi tiết hóa đơn đã hủy | `W15b-hoa-don-da-huy` |
| W16 | Nhân viên | `W16-nhan-vien` |
| W17 | Cửa hàng (SuperAdmin) | `W17-cua-hang` |
| W18 | Quản trị viên | `W18-quan-tri-vien` |
| W19a | Lỗi 403 | `W19a-loi-403` |
| W19b | Lỗi 404 | `W19b-loi-404` |
| W20 | Sổ tồn | `W20-so-ton` |
| W21 | Nhật ký thao tác | `W21-nhat-ky` |
| W22 | Duyệt sản phẩm (+ dialog Từ chối) - MỚI | https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm#artboard-W22-duyet-san-pham |
| W23 | Cài đặt mã cân - MỚI | https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm#artboard-W23-cai-dat-ma-can |
| W08, W09, W07 | SỬA: cột ảnh/lọc Chờ duyệt; khu ảnh + Mã hàng cân + Lưu và thêm tiếp; thẻ Chờ duyệt | (cập nhật artboard hiện có) |

### App bán hàng (trang canvas "App bán hàng")
| Mã | Màn | Artboard (`CANVAS#artboard-...`) |
|---|---|---|
| A01 | Đăng nhập | `A01-dang-nhap` |
| A02 | Chọn cửa hàng | `A02-chon-cua-hang` |
| A03 | Đổi mật khẩu | `A03-doi-mat-khau` |
| A03b | Đổi mật khẩu bắt buộc (lần đầu) | `A03b-doi-mat-khau-bat-buoc` |
| A04 | Quét / Bán hàng + thẻ sản phẩm tìm thấy | `A04-quet` |
| A04b | Quét: tem cửa hàng khác | `A04b-quet-tem-cua-hang-khac` |
| A05 | Nhập mã | `A05-nhap-ma` |
| A05b | Camera bị từ chối quyền | `A05b-camera-bi-tu-choi` |
| A06 | Chọn mã từ ảnh | `A06-chon-ma-tu-anh` |
| A06b | Không đọc được mã trong ảnh | `A06b-khong-doc-duoc-anh` |
| A07a | Kết quả quét: tồn âm/hết | `A07a-ket-qua-quet-ton-am` |
| A07b | Kết quả quét: chế độ Tra giá | `A07b-ket-qua-quet-tra-gia` |
| A07c | Không tìm thấy (có quyền tạo) | `A07c-khong-tim-thay-san-pham` |
| A07d | Không tìm thấy (Staff không quyền) | `A07d-khong-tim-thay-staff` |
| A07e | Lỗi mạng | `A07e-loi-mang` |
| A08 | Giỏ hàng | `A08-gio-hang` |
| A09 | Thanh toán | `A09-thanh-toan` |
| A10 | Thanh toán thành công | `A10-thanh-cong` |
| A11 | Sản phẩm | `A11-san-pham` |
| A11b | Chi tiết sản phẩm (Staff) | `A11b-san-pham-chi-tiet-staff` |
| A11c | Sản phẩm rỗng | `A11c-san-pham-rong` |
| A12 | Form sản phẩm | `A12-form-san-pham` |
| A12b | Sửa sản phẩm (Staff, ẩn giá nhập) | `A12b-form-san-pham-sua-staff` |
| A12c | Lưu sản phẩm thành công | `A12c-form-san-pham-thanh-cong` |
| A13 | Hóa đơn của tôi | `A13-hoa-don` |
| A13b | Chi tiết hóa đơn | `A13b-hoa-don-chi-tiet` |
| A13c | Hóa đơn rỗng | `A13c-hoa-don-rong` |
| A14 | Tài khoản (Admin) | `A14-tai-khoan` |
| A14b | Tài khoản (Staff) | `A14b-tai-khoan-staff` |
| A14c | Hộp thoại đăng xuất khi còn giỏ | `A14c-dang-xuat-con-gio` |
| A04c | Quét offline, dữ liệu mới - MỚI | https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm#artboard-A04c-quet-offline (biến thể: https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm#artboard-A04d-quet-offline-cu, https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm#artboard-A04e-quet-offline-chan; thẻ: https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm#artboard-A07f-ket-qua-cho-duyet, https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm#artboard-A07g-ket-qua-hang-can; https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm#artboard-A15-toi-da-tao, https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm#artboard-A16-gan-vao-san-pham) |
| A04d | Quét offline, cũ > 24 giờ - MỚI | (chưa có) |
| A04e | Quét offline > 7 ngày, chặn - MỚI | (chưa có) |
| A07f | Kết quả quét: SP Chờ duyệt + ảnh - MỚI | (chưa có) |
| A07g | Kết quả quét: hàng cân (thành tiền tem) và các lỗi tem cân - MỚI | (chưa có) |
| A15 | Sản phẩm tôi đã tạo - MỚI | (chưa có) |
| A16 | Gắn vào sản phẩm có sẵn - MỚI | (chưa có) |
| A04, A05, A06, A07, A07c, A08, A11, A12, A12c, A14 | SỬA: A04 vẽ lại ở 360 dp (Nhập mã/Dán mã/Tải ảnh lên/Đèn pin, không tràn); ảnh SP; nút Gắn vào SP có sẵn; ô ảnh + tạo nhanh; "Đã gửi chủ cửa hàng duyệt"; dòng dữ liệu offline | (cập nhật artboard hiện có) |

Trạng thái ô ảnh (T-802, mục 3.3): không đổi canvas. Lý do: chưa có chủ dự án cho phép đăng lại canvas; mục 3.3 là nguồn sự thật. Artboard cần cập nhật khi được phép: W08-san-pham, W09-form-san-pham, W22-duyet-san-pham, A05-nhap-ma, A04-quet và A07f (thẻ), A08-gio-hang, A11-san-pham, A12-form-san-pham, A15-toi-da-tao, A16-gan-vao-san-pham (thêm biến thể Hình mẫu / Không có ảnh / Đang tải).

Trang "Tổng quan luồng" của canvas là sơ đồ điều hướng (artboard `Main`). Ghi chú: A13 không có bộ chọn ngày (đúng nghiệp vụ "hóa đơn trong ngày"); W11 mô phỏng tem, QR thật do web-dev sinh.

## 10. Quyết định đã chốt (chủ dự án, vòng 4) và việc còn mở
Đã chốt:
1. Phong cách tông ấm kiểu Claude (Clay/Ivory, mục 2.1) thay màu xanh đã duyệt trước đó; font tiêu đề Source Serif 4, nội dung Be Vietnam Pro; bỏ dark mode.
2. Màu nhận diện riêng từng cửa hàng (chấm + dải màu đầu trang), SuperAdmin chọn khi tạo cửa hàng (cần trường màu ở DB/API: báo db, backend-dev).
3. Trang Tổng quan: 3 thẻ số + lối tắt.
4. Công tắc tắt âm/rung khi quét trong màn Tài khoản (lưu cục bộ trên máy).
5. Chế độ Bán hàng: quét xong hiện thẻ thông tin rồi mới "Thêm vào giỏ" (có chọn số lượng), không tự thêm (UC-15).
Còn mở: màn Chọn cửa hàng web dùng lưới thẻ, thêm ô tìm khi > 8 cửa hàng (đề xuất, không cần quyết định gấp).
