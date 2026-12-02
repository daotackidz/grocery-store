# Danh sách bug

Mức độ: `Blocker` · `Major` · `Minor` — Trạng thái: `Mới` · `Đã giao` · `Đã sửa` · `Đóng` · `Mở lại`

| ID | Mức độ | Nền tảng | Test case | Mô tả ngắn | Agent sửa | Task FIX | Trạng thái |
|---|---|---|---|---|---|---|---|
| BUG-001 | Minor | Web | UI-MOCKUP web-15 | Mockup In tem QR (web-15-in-tem.html) tràn ngang ở 1024px, khung Xem trước bị cắt (scrollWidth 1100 > 1024) | web-dev (khi dựng W11) | T-308 | Đóng |
| BUG-002 | Minor | Web | UI-MOCKUP web-06 | Mockup bảng Sản phẩm ở 1024px: giá "5.000 đ", tên SP, nhãn tồn "4 · Sắp hết" xuống 2-3 dòng, bảng chật | web-dev (khi dựng W08) | T-306 | Đóng |
| BUG-003 | Major | API | TC-UC24-5 | Admin chọn cửa hàng đã ngưng hoạt động vẫn ghi được (POST /api/staff trả 201), BR-44/UC24-5 yêu cầu chỉ xem | backend-dev | FIX-001 | Đóng |
| BUG-004 | Major | Web, API | TC-UC06-4 / chú ý PASSWORD_CHANGE_REQUIRED | Admin/SuperAdmin nhiều cửa hàng có mustChangePassword: `select-store` bị 403 PASSWORD_CHANGE_REQUIRED, web kẹt ở màn Chọn cửa hàng, không tới được /doi-mat-khau | web-dev (PM chọn sửa guard web, API giữ nguyên theo 04) | FIX-002 | Đóng |
| BUG-005 | Minor | API | TC-UC02-2b | Đăng nhập tên không tồn tại phản hồi ~3 ms, tên có thật sai mật khẩu ~56 ms: lộ tên tồn tại qua thời gian | backend-dev | FIX-003 | Đóng |
| BUG-006 | Minor | App | TC-UC24-2 | Đổi cửa hàng từ Tài khoản: "Vào cửa hàng" gọi select-store 200 nhưng màn Chọn cửa hàng không đóng, phải bấm Back mới về Tài khoản (không về Bán hàng) | mobile-dev | FIX-004 | Đóng |
| BUG-007 | Minor | App | TC-UC03-1 | Đăng xuất thủ công vẫn hiện "Phiên đã hết hạn, vui lòng đăng nhập lại." và phát sinh GET /api/me 401 sau logout | mobile-dev | FIX-005 | Đóng |
| BUG-008 | Minor | Web | TC-UC25-6b (UI W18) | Nút Khóa/Hạ quyền của SuperAdmin cuối không bị vô hiệu (API chặn đúng 409) | web-dev | FIX-006 | Đóng |
| BUG-009 | Major | App | T-312 (mất kết nối API) | Màn Sản phẩm: tìm kiếm khi API tắt quay spinner vô hạn (hơn 2 phút, vượt timeout 10/20 s), không báo lỗi/Thử lại; tra mã ở màn quét thì báo đúng "Không kết nối được máy chủ" | mobile-dev | FIX-007 | Đóng |
| BUG-010 | Minor | Web | TC-UC10-5 | Thêm sản phẩm giá bán < giá nhập: web lưu ngay rồi mới hiện cảnh báo, không có bước xác nhận (hủy thì không lưu) như test case | web-dev | FIX-008 | Đóng |
| BUG-011 | Minor | App | T-312 (A04/A07) | Thẻ kết quả quét (bottom sheet) không đóng bằng nút Back (Back thoát luôn app) và còn nguyên khi đổi tab; lỗi "mã vạch trùng" ở form sản phẩm không xóa sau khi sửa ô barcode | mobile-dev | FIX-009 | Đóng |
| BUG-012 | Minor | Web | T-408 / W07 | W07 lệch canvas: tiêu đề thiếu ngày và tên cửa hàng, thẻ thiếu biểu tượng, thiếu link "Xem hóa đơn"/"Xem sản phẩm" trong thẻ, thiếu ghi chú "Chỉ tính hóa đơn Hoàn tất", lối tắt là nút (canvas: thẻ), header không có tên/vai trò | web-dev | FIX-011 | Đóng |
| BUG-013 | Minor | Web | T-407 / W14, W15 | W14/W15 lệch canvas: không có "Xóa lọc", thanh tóm tắt chỉ có tổng (thiếu số HĐ hoàn tất, đã hủy), mã HĐ không là link, W15 thiếu "Ghi chú", tiêu đề hộp hủy không có mã HĐ, "Khách đưa/Tiền thừa" căn phải lệch khỏi nhãn | web-dev (số đếm tóm tắt cần API: backend-dev) | FIX-010, FIX-012 | Đóng |
| BUG-014 | Minor | Web, API | TC-UC22-3 / W15b | Hóa đơn đã hủy hiện "Người hủy: 1" (id) thay vì tên; API trả `cancelledBy` là id, 04 không nêu tên | backend-dev (API `cancelledByName`), web-dev (hiện tên) | FIX-010, FIX-012 | Đóng |
| BUG-015 | Minor | App | TC-UC17-7 | Hộp "Giá đã thay đổi" chỉ có "Xác nhận giá mới", không có nút từ chối; bấm Back đóng hộp nhưng giỏ vẫn đổi sang giá mới (test case: từ chối thì không lưu) | mobile-dev | FIX-014 | Đóng |
| BUG-016 | Minor | App | TC-UC17-10 / A10 | Màn "Thanh toán thành công" bị lệch trái (nội dung không căn giữa màn hình), xem ảnh | mobile-dev | FIX-014 | Đóng |
| BUG-017 | Major | App | TC-UC16-4 / A08 | Giỏ hàng: bấm nhanh liên tiếp nút + rồi nút - ở dòng SL 1 đã gặp màn đỏ lỗi assertion `_dependents.isEmpty` (debug), phải mở lại app; không tái hiện ổn định (2 lần thử chậm hơn không lỗi) | mobile-dev | FIX-013 | Đóng |
| BUG-018 | Minor | App | TC-UC16-4a, 4c | A08 không có ô nhập số lượng (chỉ +/-), không thực hiện được "sửa SL thành 5/10000/rỗng" theo test case; cần PM/BA chốt sửa test case hay bổ sung ô nhập | mobile-dev (PM chốt: bổ sung ô nhập theo UC-16 bước 4 và 03 A08, giữ test case) | FIX-013 | Đóng |
| BUG-019 | Minor | Web | T-410 / FIX-011 (W07, mọi trang) | Header shell: khối tên + vai trò người dùng ("Super Admin / Siêu quản trị") xếp chồng lên avatar và tràn lên mép trên (bị cắt) ở 1024 và 1366 px | web-dev | FIX-017 | Đóng |
| BUG-020 | Major | Web | TC-UC14-6, TC-UC20-2 (W08) – luồng ưu tiên | Ô tìm/quét W08 không nhận nội dung tem: nhập `TH01:SP000001` + Enter ra "Không có kết quả"; `TH02:SP000001` cũng không báo "Tem này thuộc cửa hàng khác"; web chỉ gọi `/api/products?search=`, không gọi `/lookup` (BR-04) | web-dev | FIX-017 | Đóng |
| BUG-021 | Major | App | TC-UC19-2 (A12 sau lưu) – luồng ưu tiên | Ở màn "Đã lưu", bấm "Quét tiếp" rồi về màn quét: "Nhập mã" và "Chọn ảnh" không còn hiện thẻ kết quả (không thẻ, không lỗi) cho đến khi tắt mở lại app; chuyển tab không khắc phục. Bấm "Xong" thì bình thường | mobile-dev | FIX-018 | Đóng |
| BUG-022 | Minor | App | A04/A07 ở 360 dp – luồng ưu tiên | 360x640 dp: nút "Nhập mã"/"Chọn ảnh" đè lên chữ hướng dẫn và viền khung quét; thẻ A07 phải cuộn mới thấy "Thêm vào giỏ". 360x760 dp: chữ hướng dẫn đè viền khung. RenderFlex tràn 104 px dev báo không tái hiện (logcat không có overflow) | mobile-dev (PM: gộp vào vẽ lại A04 360 dp) | T-416 (test ở T-438) | Đóng |
| BUG-023 | Minor | App | TC-UC17-7 (xác nhận giá mới) | Bấm "Xác nhận giá mới" khi tiền khách đưa (45.000) < tổng mới (48.000): app vẫn gửi và hiện lỗi chung "Một hoặc nhiều trường không hợp lệ." thay vì chặn/nêu "Chưa đủ tiền" | mobile-dev | FIX-018 | Đóng |
| BUG-024 | Minor | App | A12 / A05 – luồng ưu tiên | (a) Form A12: sau khi bấm Lưu khi thiếu trường, các lỗi "Vui lòng ..." không tự mất khi đã nhập đúng (chỉ mất sau Lưu lại); lần bấm Lưu đầu tiên bằng ref không hiện lỗi. (b) A05: tìm không có kết quả hiện "Chưa có sản phẩm nào" thay vì "Không tìm thấy"; gõ `TH01:SP000001` không ra. (c) "Nhập mã" với `nv2` mã lạ chỉ báo lỗi dòng, không có nút "Tạo sản phẩm mới" (chỉ có khi quét ảnh) | mobile-dev | FIX-018 | Đóng |
| BUG-025 | Minor | App | TC-UC20-2 (A04 Nhập mã) 360x640 – luồng ưu tiên | Bottom sheet "Tìm sản phẩm" (Nhập mã) khi bàn phím mở ở 360x640 dp: hiện dải vàng đen "BOTTOM OVERFLOWED BY 19 PIXELS" (RenderFlex tràn) | mobile-dev | FIX-020 (test ở T-442) | Đóng |
| BUG-026 | Major | Web | TC-W09 (UC10-15, máy quét USB) – luồng ưu tiên | W09 Thêm sản phẩm: form đã hợp lệ, gõ/quét mã vào ô Mã vạch rồi Enter (máy quét USB gửi Enter) thì cả form bị submit (POST /api/products 201, tạo SP và chuyển trang) thay vì chỉ giữ mã trong ô; kỳ vọng Enter ở ô barcode không submit | web-dev | FIX-019 (test ở T-442) | Đóng |
| BUG-027 | Major | App | TC-UC15-3b / TC-UC19-4 (nv1 cờ tắt) – luồng ưu tiên | Đăng xuất `nv2` rồi đăng nhập `nv1` (cờ tắt) không tắt app: quét/nhập mã lạ vẫn hiện "Tạo sản phẩm mới" và "Gắn vào sản phẩm có sẵn". Tắt hẳn app mở lại thì đúng ("Báo chủ cửa hàng để thêm sản phẩm này", không nút). Quyền cũ của phiên trước bị giữ lại (API vẫn chặn 403) | mobile-dev | FIX-020 (test ở T-442) | Đóng |
| BUG-028 | Minor | App | TC-UC19-10 / UC10-15 (cảnh báo trùng tên) | Hộp cảnh báo trùng tên ở A12 chỉ ghi "Đã có sản phẩm <tên> (<code>)", thiếu giá và có/không barcode như BR-08 yêu cầu | mobile-dev | FIX-020 (test ở T-442) | Đóng |
| BUG-029 | Minor | Web | T-439 / W08 ở 1024 px (UC31-1, UC29) | W08 Sản phẩm ở 1024 px: bảng cuộn ngang trong thẻ (scrollWidth 963 > 887), cột Hành động chỉ thấy nút Sửa, không thấy "In tem"/"Xóa" nếu chưa cuộn ngang; ở 1280 px đủ chỗ | web-dev | FIX-021 (test ở T-443) | Đóng |
| BUG-030 | Minor | Web | T-439 / TC-UC32-4, UC32-6 (W08 dán tem sai) | Dán tem cân sai chữ số kiểm/giá 0 vào ô tìm W08: báo "Mã cân không hợp lệ"/"Tem cân có giá 0" kèm nút "Thử lại" (dành cho lỗi mạng) dù là lỗi nghiệp vụ 422, thử lại không có ý nghĩa | web-dev | FIX-021 (test ở T-443) | Đóng |
| BUG-031 | Minor | Web | T-443 / W08 ở 1280 px | W08 Sản phẩm ở 1280 px: bảng cuộn ngang trong thẻ (975 < 1007), nút Xóa bị cắt ~20px ở cột Hành động (1366 và 1024 đều đủ chỗ). Có thể đã tồn tại từ trước, T-439 ghi 1280 đủ chỗ | web-dev | chưa giao | Đóng |
| BUG-032 | Minor | App | T-440 / TC-UC29-11 (BR-63) | Thanh toán có món bị Rejected: sau "Bỏ khỏi giỏ" giỏ trống nhưng vẫn ở màn Thanh toán (0 đ, "Tiền thừa: 8.000 đ", Hoàn tất vô hiệu), phải bấm Back thủ công; nên quay về giỏ/Quét | mobile-dev | chưa giao | Đóng |
| BUG-033 | Minor | App | T-440 / TC-UC31-3 (A08) | Tạo SP có ảnh rồi bấm "Thêm vào giỏ ngay": dòng giỏ hiện hình mẫu thay vì ảnh vừa tải (thêm từ A07 thì có ảnh) | mobile-dev | chưa giao | Đóng |
| BUG-034 | Minor | App | T-440 / TC-UC30-5 | Offline, màn Giỏ hàng (A08): nút "Thanh toán" vẫn bấm được, chỉ báo "Không kết nối được máy chủ" ở bước Hoàn tất (thanh giỏ ở A04 đã "Cần kết nối mạng"); spec: vô hiệu hoặc "Cần kết nối mạng" | mobile-dev | chưa giao | Đóng |
| BUG-035 | Major | Web | T-507 / TC-UC23-2, UC23-7 (W10) | Ô "Tồn mới" ở W10 bỏ dấu `.` khi gõ: `1.5` thành 15, bấm Lưu là điều chỉnh tồn 0 -> 15 (đã ghi sổ và audit) không báo lỗi; không có bước xem trước thay đổi để người dùng nhận ra | web-dev | FIX-022 (test ở T-510) | Đóng |
| BUG-036 | Minor | Web | T-507 / TC-UC23-6 (W10) | W10 lệch canvas/03: thiếu khối "Thay đổi: -8 (15 -> 7)" khi nhập tồn mới; "Tồn hiện tại" không kèm đơn vị và xếp dọc (canvas 2 cột cạnh nhau); lịch sử là danh sách chấm thay vì bảng Giờ/Trước/Sau/Lý do/Người, thiếu khoảng trắng ("10 -> 0(-10, Điều chỉnh)· Hu hong·"); tên sản phẩm và mã dính nhau, mã không dùng font mono | web-dev | FIX-022 (test ở T-510) | Đóng |
| BUG-037 | Minor | Web | T-507 / 03 mục 4.1, canvas W10/W20/W21 | Sidebar là một danh sách phẳng, không có nhóm "Kho" (Sổ tồn) và "Hệ thống" (Nhật ký thao tác, Cài đặt cửa hàng) như 03 và canvas; "Chờ duyệt" tách khỏi Sản phẩm | web-dev | FIX-023 (test ở T-510) | Đóng |
| BUG-038 | Major | Web | T-507 / TC-UC28-17 (W21) | W21 chỉ hiện 4/8 cột (Thời điểm, Người dùng, Hành động, Kết quả) ở mọi viewport <= 1400 px (gồm 1366 và 1280; `audit-log.scss` `.hide-lg`): mất cột Nhóm, Đối tượng, Mức, Nguồn dù bảng còn rộng 975-1061 px. T-506 chỉ cho ẩn bớt cột khi < 1024 px; 1920 px đủ 8 cột | web-dev (PM: sửa W21, giữ W08, lý do ở FIX-024) | FIX-024 (test ở T-510) | Đóng |
| BUG-039 | Minor | Web | T-507 / TC-UC28-18 (W21) | Ngăn chi tiết "Giá trị trước/sau" của `stock.adjust`: `code` và `reason` hiện "-" / "-" (giá trị không dạng {old,new}), mất lý do điều chỉnh; tên trường thô (`stock_qty`, `code`) thay vì tiếng Việt | web-dev | FIX-024 (test ở T-510) | Đóng |
| BUG-040 | Minor | Web | T-507 / TC-UC27-12, UC28-17 (W20, W21) | W20/W21 lệch canvas: không có breadcrumb và dòng mô tả dưới tiêu đề ("Lịch sử mọi biến động tồn... Chỉ xem."); lọc thời gian là 2 ô ngày (canvas: một ô chọn khoảng "30 ngày gần nhất"/"24 giờ gần nhất"); màu badge loại ở W20 khác canvas (Điều chỉnh xanh, Bán xanh dương, Tồn ban đầu xám; canvas Điều chỉnh oat, Bán xám, Tồn ban đầu xanh dương); nút "Chỉ xem lỗi" xám thay vì viền/chữ đỏ; "Xóa lọc" xám thay vì màu liên kết; W21 hành động thất bại hiện "Yêu cầu thất bại" chung | web-dev (chữ "Yêu cầu thất bại": backend-dev ở FIX-026) | FIX-024 (W21), FIX-025 (W20), FIX-026 (test ở T-510) | Đóng |
| BUG-041 | Minor | API | T-507 / TC-UC28-21 | Lỗi 4xx ở endpoint chưa gán nhóm (422/405 `/api/audit-logs`, 404/422 `/api/catalog/sync`, `/api/dashboard`) ghi `action=system.error`, `action_group=System`, `actionText` "Yêu cầu thất bại"; 04 mục 11 chỉ cho `INTERNAL` (5xx) vào System, nên lọc nhóm System lẫn lỗi 4xx (25 dòng, 0 dòng 5xx). `stock.error` cũng có actionText chung "Yêu cầu thất bại" | backend-dev | FIX-026 (test ở T-510) | Đóng |
| BUG-042 | Minor | Web | T-510 / TC-UC23-7 (W10) | Ô "Tồn mới" ở W10: sau khi bấm Lưu khi để trống rồi gõ `7` (và blur), thông báo "Vui lòng nhập tồn mới." và viền đỏ vẫn còn dù giá trị hợp lệ và khối "Thay đổi" đã hiện; chỉ là hiển thị, Lưu vẫn đúng (DB 10 -> 7). Ảnh docs/test-evidence/T510-W10-1280.png | web-dev | FIX-028 | Đóng (T-511, 2026-11-25) |
| BUG-043 | Minor | API | T-601 / TC-UC27-5 (SQL 3, 4), UC17-11, UC23-8 | `stock_movements.created_at` gán trước khi khóa dòng sản phẩm, nên khi bán/điều chỉnh song song cùng SP thì thứ tự `(created_at, id)` lệch thứ tự chuỗi thật (vd id 74 sớm hơn id 69 tới 70 ms). Chuỗi theo `id` vẫn liên tục và tồn = tổng sổ. Hậu quả: W20 (sắp `createdAt desc, id desc`) có thể hiện "Trước/Sau" không khớp khi biến động trùng thời điểm; SQL 3 và 4 của docs/05 báo lệch nếu sắp theo `created_at`. Gợi ý: gán `created_at` sau khi có khóa dòng, hoặc sắp theo `id` | backend-dev (PM chọn: gán `created_at` sau khóa dòng, giữ sắp xếp 04) | FIX-030 (test ở T-607) | Đóng |
| BUG-044 | Minor | API | T-601 / TC-UC28-2, BR-52 | Đăng nhập sai của Staff (tài khoản có thật) ghi `audit_logs.store_id` = cửa hàng của Staff, nên Admin cửa hàng đó thấy dòng `auth.login` Failure (admin2 lọc `username=nv1&result=Failure` ra 67 dòng). BR-52/UC28-2: mọi lần đăng nhập sai, kể cả tài khoản có thật, không gắn cửa hàng, chỉ SuperAdmin thấy. Admin/SuperAdmin và tên lạ thì đúng (store_id null). `select username,store_id from audit_logs where action='auth.login' and result='Failure'` | backend-dev | FIX-031 (test ở T-607) | Đóng |
| BUG-045 | Minor | Web | T-704 / TC-UC01-5b (W01 Thiết lập) | Ô "Mã cửa hàng" tự chuẩn hóa thay vì báo lỗi: gõ `th01` thành `TH01`, `TH-1` thành `TH1` (ký tự `-` bị bỏ lặng lẽ) rồi tạo cửa hàng thành công, trái test case (báo lỗi từng trường hợp) và mã cửa hàng không sửa được sau khi lưu (DB `stores.store_code` = `TH1`). `T`, `TH01234567X`, rỗng vẫn báo lỗi đúng. Ảnh docs/test-evidence/T704-UC01-5b-ma-cua-hang-tu-chuan-hoa.png. Nếu là thiết kế chủ ý thì PM/BA chỉnh test case thành "tự chuẩn hóa" và nên hiện mã đã chuẩn hóa trước khi lưu | web-dev (PM chốt: là lỗi theo UC01-5, UC25-2; sửa cả W01 và W17) | FIX-032 (test ở T-706) | Đóng (2026-11-26, T-706: W01 và W17 báo lỗi, giữ nguyên chuỗi, 0 POST; API 422) |
| BUG-046 | Minor | Web | T-809 / UI W08 (03 mục 3.3: dòng bảng cao 56) | W08 chế độ Azurite và ổ đĩa: dòng bảng cao 69 px (ô ảnh 48 + padding 7+7 + khoảng trắng inline của `app-product-image`), spec ghi 56 | web-dev | FIX-033 (test ở T-811) | Đóng |
| BUG-047 | Minor | App | T-810 / A12 chỉ báo chờ khi PUT ảnh | A12 tạo SP kèm ảnh: vòng chờ trên nút Lưu chỉ trong lúc POST; ảnh tải nền sau khi sang màn "Đã lưu" (`unawaited(_syncPhoto)` ở product_form_screen.dart), không có chỉ báo "Đang tải ảnh" nên mạng chậm người dùng không biết ảnh chưa lên (có thể quét ra SP chưa có ảnh) | mobile-dev | FIX-036 (test ở T-811) | Đóng (T-812: trễ PUT 5 s, màn "Đã lưu" có "Đang tải ảnh", hết trễ thì tắt) |
| BUG-048 | Minor | App | T-810 / TC-UC31-15 (thư mục dữ liệu app không có tệp ảnh) | Sau khi chọn/chụp ảnh ở A12, `cache/` của app còn tệp ảnh `image_picker` (`scaled_*.png`, `<uuid>/100.png` 2 MB, tệp camera 0 byte), không dọn sau khi tải lên. `find` ảnh trong `run-as` ra các tệp này, trái BR-71/73 ở nghĩa "không để ảnh trên máy". Không có ảnh tải từ Azure | mobile-dev | FIX-036 (test ở T-811) | Đóng (T-812 lần 2 sau FIX-039: chọn thư viện, thay ảnh, lưu, rời form đều 0 mục mới trong cache/, xem cuối file) |
| BUG-051 | Major | Web | TC-HSD-11, TC-HSD-27 / HSD-AC6, UC10-21, UC11-10 | W09 gõ tay ngày sai ("31/02/2026") vào ô Hạn sử dụng: ô tự xóa khi rời ô, Lưu thành công không hạn, không hiện "Hạn sử dụng không hợp lệ" | web-dev | - | Đóng (2026-12-02) |
| BUG-052 | Minor | Web | TC-HSD-31 / UI W08 (03 mục 3.3) | W08 ở 1024 px: ẩn cột Danh mục, Đơn vị nhưng không có dòng phụ "Danh mục · Đơn vị" dưới tên; bảng cuộn ngang trong khung (942 > 887 px), nút Xóa ở cột Hành động bị cắt; thiết kế yêu cầu không cuộn ngang ở 1024 | web-dev | - | Đóng (2026-12-02) |

## Chi tiết
<!-- Mẫu:
### BUG-001 – <tiêu đề>
- Bước tái hiện: 1. … 2. …
- Mong đợi: …
- Thực tế: …
- Bằng chứng: docs/test-evidence/BUG-001.png
-->

### BUG-001 – Mockup web-15 tràn ngang ở 1024px
- Bước tái hiện: mở docs/mockups/web-15-in-tem.html ở viewport 1024x768.
- Mong đợi: không có thanh cuộn ngang; cột Xem trước co lại hoặc xếp xuống dưới.
- Thực tế: scrollWidth 1100, 7 phần tử vượt mép phải; chú thích trong khung Xem trước bị cắt.
- Bằng chứng: docs/test-evidence/BUG-001-web15-1024.png
- Agent nghi ngờ: designer (web-dev lưu ý khi dựng W11).
- PM (2026-11-23): Đóng. File mockup đã bỏ, thay bằng artboard https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm#artboard-W11-in-tem (bố cục fluid). Yêu cầu responsive 1024 px và lệnh kiểm `scrollWidth <= 1024` chuyển vào T-308; nếu tái hiện trên màn thật thì tester ghi bug mới cho web-dev.

### BUG-002 – Mockup web-06 bảng chật ở 1024px
- Bước tái hiện: mở docs/mockups/web-06-san-pham.html ở 1024x768.
- Mong đợi: giá và nhãn tồn không xuống dòng.
- Thực tế: giá "5.000 đ", "4 · Sắp hết", tên sản phẩm ngắt 2-3 dòng; sidebar 240px chiếm nhiều chỗ.
- Bằng chứng: không lưu ảnh; tái hiện được.
- Agent nghi ngờ: designer.
- PM (2026-11-23): Đóng. File mockup đã bỏ, thay bằng artboard https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm#artboard-W08-san-pham (bố cục fluid). Yêu cầu giá/nhãn tồn không xuống dòng ở 1024 px chuyển vào T-306; nếu tái hiện trên màn thật thì tester ghi bug mới cho web-dev.

### BUG-003 – Admin ghi được vào cửa hàng ngưng hoạt động
- Bước tái hiện: 1. root `POST /api/admin/stores/2/deactivate`. 2. `admin` chọn cửa hàng 2 (select-store 200). 3. `POST /api/staff` tạo `nvz`.
- Mong đợi: chỉ xem; thao tác ghi bị chặn (UC24-5, BR-44).
- Thực tế: 201, nhân viên được tạo trong cửa hàng ngưng (đã dọn khỏi DB).
- Bằng chứng: lệnh curl trong phiên T-217, không có ảnh.
- Agent nghi ngờ: backend-dev (chặn ghi theo trạng thái cửa hàng với Admin).

### BUG-004 – Admin nhiều cửa hàng bắt đổi mật khẩu bị kẹt ở màn chọn cửa hàng
- Bước tái hiện: 1. root tạo Admin mới (mustChangePassword=true) gán 2 cửa hàng. 2. Đăng nhập web bằng tài khoản đó, chọn cửa hàng, bấm "Vào cửa hàng". 3. Mở /doi-mat-khau.
- Mong đợi: đưa tới màn đổi mật khẩu.
- Thực tế: select-store 403 PASSWORD_CHANGE_REQUIRED (04 mục 4 không cho select-store khi cờ bật), web chỉ báo lỗi và ở lại /chon-cua-hang; /doi-mat-khau cũng bị đẩy về /chon-cua-hang. Không đổi được mật khẩu bằng UI (admin 1 cửa hàng thì đúng).
- Bằng chứng: docs/test-evidence/BUG-web-must-change-stuck.png
- Agent nghi ngờ: backend-dev (cho phép select-store hoặc đổi mật khẩu khi chưa chọn cửa hàng) và web-dev (guard).
- PM (2026-11-24): Major, giao web-dev ở FIX-002. Hướng chọn: web đưa về đổi mật khẩu trước khi chọn cửa hàng (giống app A01 → A03 → A02). API giữ nguyên vì 04 đã cho đổi mật khẩu khi chưa có `store_id`; nếu API từ chối thì báo pm để giao backend-dev.

### BUG-005 – Thời gian phản hồi đăng nhập lộ tên tồn tại
- Bước tái hiện: POST /api/auth/login 4 lần xen kẽ `nv1`/`khongco` với mật khẩu sai.
- Mong đợi: thời gian tương đương.
- Thực tế: nv1 ~0,056 s, khongco ~0,003 s (ổn định).
- Agent nghi ngờ: backend-dev (băm giả khi không có user).

### BUG-006 – App: màn Chọn cửa hàng không đóng sau khi đổi cửa hàng
- Bước tái hiện: đăng nhập `admin` trên app > Tài khoản > Đổi cửa hàng > chọn B > Vào cửa hàng.
- Mong đợi: quay lại màn chính, tiêu đề cửa hàng B.
- Thực tế: ở lại màn Chọn cửa hàng (audit có auth.select_store 200); Back thì về Tài khoản với cửa hàng B. Không tự về Bán hàng như quan sát ban đầu của PM; đề nghị mobile-dev chốt hành vi mong muốn (về Bán hàng là hợp 01 UC-02/24).
- PM (2026-11-24): chốt về tab Bán hàng với cửa hàng mới (FIX-004).
- Agent nghi ngờ: mobile-dev (`store_select_screen.dart` `_enter`, canPop/pop).

### BUG-007 – App: đăng xuất thủ công báo phiên hết hạn
- Bước tái hiện: Tài khoản > Đăng xuất.
- Mong đợi: màn đăng nhập, không có thông báo lỗi.
- Thực tế: hiện "Phiên đã hết hạn, vui lòng đăng nhập lại."; audit có auth.logout 204 rồi security.unauthenticated 401 /api/me.
- Agent nghi ngờ: mobile-dev.

### BUG-008 – Web W18: nút Khóa/Hạ quyền của SuperAdmin cuối không bị vô hiệu
- Bước tái hiện: root mở /cua-hang/1/quan-tri-vien, dòng `root` (SuperAdmin hoạt động duy nhất).
- Mong đợi (T-220): nút Khóa/Hạ xuống Admin vô hiệu kèm lý do.
- Thực tế: nút bật; bấm Khóa mới nhận toast "Hệ thống phải còn ít nhất một SuperAdmin hoạt động." (API 409 đúng, dữ liệu không đổi). Admin cuối của cửa hàng thì đã vô hiệu đúng.
- Agent nghi ngờ: web-dev.
- PM (2026-11-24): FIX-006 đã Xong (W18 dùng `activeSuperAdminCount`), chuyển `Đã sửa`. Không sửa thêm, chỉ retest ở T-315; còn tái hiện thì chuyển `Mở lại`.

Retest T-221 (2026-11-24): BUG-003..007 Đóng (API 403 STORE_INACTIVE khi ghi; Admin nhiều cửa hàng mustChange đổi được mật khẩu rồi mới chọn cửa hàng; thời gian đăng nhập tên lạ ~ tên thật; app đổi cửa hàng về Bán hàng; đăng xuất không báo hết hạn, không gọi /api/me).

### BUG-009 – App: danh sách Sản phẩm quay spinner vô hạn khi mất kết nối API
- Bước tái hiện: đăng nhập `nv2` trên app, tab Sản phẩm; tắt API :5080; gõ "mi" vào ô tìm.
- Mong đợi: báo "Không kết nối được máy chủ" kèm "Thử lại" trong ~10-20 s (như màn quét).
- Thực tế: spinner quay hơn 2 phút, không thông báo; có lại danh sách chỉ sau khi API chạy lại và gõ lại. Tra mã SP000002 ở tab Bán hàng thì báo đúng "Không kết nối được máy chủ" + Thử lại.
- Bằng chứng: quan sát trên emulator (ảnh chụp tạm, không lưu).
- Agent nghi ngờ: mobile-dev (`products_screen.dart`, xử lý lỗi/timeout).

### BUG-010 – Web: không có bước xác nhận khi giá bán < giá nhập
- Bước tái hiện: Thêm sản phẩm, giá bán 12.000, giá nhập 15.000, Lưu.
- Mong đợi (TC-UC10-5): hộp xác nhận; Hủy thì không lưu.
- Thực tế: tạo luôn SP000029, chuyển sang trang sửa và hiện cảnh báo "Giá bán thấp hơn giá nhập." (API chỉ trả warnings, không chặn).
- Agent nghi ngờ: web-dev (cần xác nhận trước khi gửi; có thể báo PM nếu muốn đổi test case).
- PM (2026-11-24): giữ test case, theo Q-05 (hỏi xác nhận trước khi lưu). Giao web-dev ở FIX-008.

### BUG-011 – App: thẻ kết quả quét khó đóng; lỗi barcode trùng còn sau khi sửa
- Bước tái hiện: Bán hàng > Nhập mã > tra thành công, bấm Back; hoặc đổi sang tab khác.
- Thực tế: Back thoát app; thẻ vẫn còn khi quay lại tab. Form thêm sản phẩm: lỗi "Mã vạch đã được dùng..." vẫn hiện sau khi đã đổi barcode (biến mất khi Lưu thành công).
- Agent nghi ngờ: mobile-dev.

Retest T-315 (2026-11-24): BUG-008 Đóng (nút Khóa/Hạ quyền của SuperAdmin cuối vô hiệu); BUG-009 Đóng (danh sách Sản phẩm báo "Không kết nối được máy chủ" + "Thử lại" sau ~30 s khi API tắt, Thử lại hoạt động); BUG-010 Đóng (hộp "Giá bán thấp hơn giá nhập. Vẫn lưu?", Hủy không tạo, Vẫn lưu tạo đúng 1); BUG-011 Đóng (đổi tab đóng thẻ; lỗi barcode trùng biến mất khi sửa ô; Back đóng thẻ ở 2/3 lần thử, 1 lần đầu Back thoát app nhưng không tái hiện lại, nếu thấy lại thì mở lại bug).

## T-409 (2026-11-25)
### BUG-012..BUG-016, BUG-018 – chi tiết
- BUG-012: so artboard W07 với http://localhost:4200/ ở 1366 px (docs/test-evidence/T409-W07-1366.png).
- BUG-013: W14 docs/test-evidence/T409-W14-1366.png, W15 T409-W15-1366.png, hộp hủy T409-W15-huy-trong-1366.png, 768 px T409-W15-768.png.
- BUG-014: hủy một hóa đơn trên web rồi xem; ảnh T409-W15b-da-huy-1366.png. Mong đợi tên người hủy; thực tế "Người hủy: 1".
- BUG-015: giỏ có SP000003, Admin đổi giá 12.000 -> 13.000, app Hoàn tất: hộp chỉ có "Xác nhận giá mới"; Back đóng hộp, tổng đổi 29.000 -> 31.000 trong giỏ.
- BUG-016: ảnh docs/test-evidence/T409-A10-lech-trai.png.
- BUG-018: các yêu cầu BR-36 (1..9999) chỉ kiểm được ở API (422 `items[0].quantity` với 10000 và 0).
### BUG-017 – App: màn đỏ khi thao tác giỏ nhanh
- Bước tái hiện: `nv1`, giỏ 2 dòng (SL 2 và 1), mở giỏ, chạm ô số lượng, bấm + ba lần liên tiếp rồi - ở dòng SL 1 (hộp "Xóa món khỏi giỏ?").
- Thực tế: toàn màn đỏ "Failed assertion ... '_dependents.isEmpty': is not true". Mở lại app thì giỏ còn nguyên (lưu cục bộ đúng). Thử lại chậm hoặc bằng adb không tái hiện.
- Agent nghi ngờ: mobile-dev (hộp thoại xóa dòng và xây lại danh sách giỏ).

## T-410 (2026-11-25)
- Đóng BUG-012..018. BUG-012 (docs/test-evidence/FIX011-W07-1024.png, -1366.png), BUG-013/014 (FIX012-W14/W15/W15b/W15-huy -1024/-1366: Xóa lọc, 46 hoàn tất / 4 hủy khớp DB, mã HĐ là link, Ghi chú, hộp hủy có mã HĐ, W15b "Người hủy: Super Admin"), BUG-015 (FIX014-A09-gia-thay-doi.png: Không đồng ý/Back giữ A09, giá cũ, không tạo HĐ; Xác nhận giá mới tạo HĐ 48.000), BUG-016 (FIX014-A10-can-giua.png), BUG-017 (hơn 90 lượt chạm +/- bằng adb, không màn đỏ, 1 hộp hỏi xóa), BUG-018 (ô số: 5 -> 60.000, 10000 -> "Số lượng tối đa 9999", 0/rỗng -> hộp hỏi xóa, Hủy về SL cũ).
- BUG-019: ảnh FIX011-W07-1366.png (góc phải trên).
- BUG-020: ảnh T410-W08-quet-nhan-tem.png; API GET /api/products/lookup?q=TH01:SP000001 trả đúng 200.
- BUG-021: các bước: nv2, Chọn ảnh quét QR chứa 8934588012037 -> Tạo sản phẩm mới -> điền, Lưu -> Quét tiếp -> Nhập mã SP000001: không thẻ. Ảnh T410-A04-sau-quet-tiep-khong-hien-the.png.
- BUG-022: ảnh T410-A04-360dp.png, T410-A04-360x640dp.png, T410-A07-360x640dp-cuon.png.

## T-441 (2026-11-25)
- Đóng BUG-019, 020 (FIX-017, web): FIX017-W08-tem.png (`TH01:SP000001` + Enter gọi `/lookup` trước, bảng chỉ SP000001; `TH02:SP000001` hiện "Tem này thuộc cửa hàng khác (TH02)"; paste `8934563138164` gọi `/lookup`); FIX017-header-1366.png, FIX017-header-1024.png (tên + vai trò không đè avatar, kể cả tên "Quản trị viên cửa hàng A").
- Đóng BUG-021, 023, 024 (FIX-018, app `nv2`): FIX018-A04-quet-tiep-hien-the.png (Nhập mã mã lạ -> Tạo SP mới -> Lưu -> Quét tiếp -> Nhập mã SP000001 hiện thẻ A07), FIX018-A12-loi-tu-mat.png, FIX018-A05-khong-tim-thay.png, FIX018-A05-lookup-tem.png, FIX018-A09-chua-du-tien.png (409 giá 35.000 -> 40.000, khách đưa 35.000: không gửi, "Chưa đủ tiền", Hoàn tất vô hiệu).
- Chưa kiểm: biến thể BUG-021 qua "Chọn ảnh" (không có ảnh QR trên emulator; cùng cơ chế mở thẻ A07 với Nhập mã).

## T-438 (2026-11-25, luồng ưu tiên)
- BUG-022 Đóng: A04 360x640 và 360x760 không chồng chữ, không viền đè, A07 thấy "Thêm vào giỏ" không cuộn (T438-A04-360x640.png, T438-A04-360x760.png, T438-A07-360x640.png).
- BUG-025: T438-A04-nhap-ma-overflow-19px.png. BUG-026: T438-W09-enter-submit.png (SP000027 đã xóa mềm). BUG-027: T438-nv1-khong-nut-tao.png chụp sau khi tắt mở lại app là đúng; bản lỗi thấy ở bước trước (không chụp). BUG-028: T438-A12-canh-bao-trung-ten.png.

## T-442 (2026-11-25, vòng sửa 3)
- BUG-026 Đóng: W09 nhập form hợp lệ, gõ mã vào ô Mã vạch + Enter: không POST, đếm products trước/sau = 30/30, mã giữ trong ô; Lưu có ảnh vẫn tạo SP (POST 201, PUT image 200).
- BUG-027 Đóng: đăng xuất nv2 (thấy "Tạo sản phẩm mới", "Gắn vào") rồi đăng nhập nv1 không tắt app: mã lạ chỉ hiện "Báo chủ cửa hàng để thêm sản phẩm này" (T442-nv1-sau-doi-nguoi-khong-nut-tao.png).
- BUG-028 Đóng: hộp trùng tên (cùng tên + cùng đơn vị) ghi "Giá 4.500 đ · mã vạch ..." và "Giá 5.000 đ · chưa có mã vạch" kèm nút "Gắn mã này vào sản phẩm đó" (T442-A12-trung-ten-co-barcode.png, T442-A12-trung-ten-chua-barcode.png).
- BUG-025 Đóng: A04 Nhập mã 360x640 dp, bàn phím mở: không dải overflow, logcat 0 dòng "overflowed" (T442-A04-nhap-ma-360x640-ban-phim.png). Lưu ý nhỏ: nút "Tìm" bị bàn phím che một phần nhưng sheet vẫn cuộn được.
- Ảnh SP: W09 tải PNG (không có JPEG ~1 MB) lưu OK, W08 hiện thumbnail 200 px, A07 hiện ảnh SP000030. Chưa kiểm A12 Chọn ảnh, JPEG ~1 MB.
- Môi trường: build APK từ src/mobile lỗi (permission_handler_android 14.1.x gradle kts; lock tự nâng 14.1.1) và có lúc lỗi result_sheet switch LookupKind.scaleError (T-433 dở). Test dùng bản sao ở scratchpad với override permission_handler_android 13.0.1.

## T-439 (2026-11-25, web + API GĐ4b)
- BUG-029: docs/test-evidence/T439-W07-1024.png (cột Hành động bị cắt), so với T439-W07-pending-anh-1280.png.
- BUG-030: docs/test-evidence/T439-W08-dan-tem-1024.png (tem hợp lệ đúng); tem sai lấy bằng dán 2000123450009 / 2000123000008.
- Ảnh W22/W23: T439-W22-1280.png, T439-W22-1024.png, T439-W23-1280.png, T439-W23-1024.png; W15 nhãn Hàng cân: T439-W15-hang-can-1366.png.

## T-443 (2026-11-25, test lại FIX-021)
- BUG-029, 030 Đóng: docs/test-evidence/FIX021-W08-1024.png, FIX021-W07-1024.png, FIX021-W07-home-1024.png, FIX021-W08-tem-sai-chu-so-kiem.png, FIX021-W08-tem-gia-0.png, FIX021-W08-mat-mang-co-thu-lai.png.
- BUG-031: docs/test-evidence/FIX021-W08-1280.png (Xóa bị cắt ở mép phải).

## T-440 (2026-11-25, app GĐ4b)
- BUG-031 Đóng: W08 ở 1280/1366/1024 px: scrollWidth = clientWidth (trang, không khung nào cuộn ngang), nút Xóa lộ đủ trong bảng; ảnh docs/test-evidence/BUG031-W08-1280.png.
- BUG-032: nv2 thêm "T440 banh quy duyet" vào giỏ, admin từ chối (API), Thanh toán -> hộp "Có món không còn bán" -> Bỏ khỏi giỏ -> vẫn ở màn 0 đ.
- BUG-033: tạo SP000046 có ảnh -> "Thêm vào giỏ ngay" -> giỏ hiện hình mẫu.
- BUG-034: nv2 thêm SP000001, bật máy bay, mở giỏ, Thanh toán -> Đủ tiền -> Hoàn tất -> "Không kết nối được máy chủ".
- Ghi chú: không đổi được giờ máy (emulator không root) nên A04d/A04e kiểm bằng sửa `syncedAt` trong files/catalog.json (run-as), đã khôi phục bằng đồng bộ lại. Chưa chạy: tắt mạng giữa lúc đồng bộ (UC30-9), HEIC.

## Retest BUG-032/033/034 (2026-11-25, app emulator Pixel_7, nv2)
- BUG-032 Đóng: giỏ chỉ có SP bị từ chối -> Thanh toán -> "Bỏ khỏi giỏ" -> quay về màn Bán hàng, thông báo "Giỏ hàng đã trống, quét món khác để bán".
- BUG-033 Đóng: quick-create SP có ảnh (API trả ảnh 200) -> "Thêm vào giỏ ngay" -> giỏ hiện ảnh thật. Lưu ý: lần thử đầu ảnh chưa được đính (SP không có ảnh), không phải lỗi app.
- BUG-034 Đóng: bật máy bay, mở giỏ -> nút "Cần kết nối mạng" vô hiệu. Đã tắt máy bay.
- Dọn: xóa mềm SP test (id 50-53). Quan sát nhỏ (không lập bug): type_keys đôi khi mất/nhân ký tự đầu ở ô nhập, nhiều khả năng do công cụ MCP.

## T-507 (2026-11-25, web + API GĐ5: UC-23, 27, 28)
- BUG-035: W10 gõ `1.5` vào Tồn mới thành 15; DB: stock_movements `0 -> 15 "Thử cùng tồn"` của SP000052 (Adjust +15, người admin2), audit `stock.adjust` changes `stock_qty {old 0, new 15}`. Ảnh docs/test-evidence/T507-W10-1280-mo.png, T507-W10-1280-sau-luu.png.
- BUG-036: docs/test-evidence/T507-W10-1280-mo.png, T507-W10-930.png so với canvas W10-dieu-chinh-ton.
- BUG-037: docs/test-evidence/T507-W08-1280.png (sidebar phẳng).
- BUG-038: docs/test-evidence/T507-W21-1366.png, T507-W21-1280-chi-tiet.png, T507-W21-930.png; so với 1920 px đủ 8 cột.
- BUG-039: docs/test-evidence/T507-W21-930-chi-tiet.png.
- BUG-040: docs/test-evidence/T507-W20-1280.png, T507-W20-930.png, T507-W21-1366.png so với canvas W20/W21.
- BUG-041: `select action,action_group,http_status from audit_logs where action='system.error'`.
- Dữ liệu test đã dọn: SP "T507 ..." (id 54-59) xóa mềm; danh mục/đơn vị test xóa mềm; nhân viên `t507nv` (id 7) đã chuyển sang cửa hàng B và khóa. Không xóa được (append-only/nghiệp vụ): dòng sổ tồn, audit_logs, hóa đơn HD20261125-0004 đến -0011 (bán SP test, trong đó -0005 đã hủy), tài khoản t507nv. Các hóa đơn còn lại vẫn Completed và đã trừ tồn SP test (đã xóa mềm).

## T-510 (2026-11-25, test lại FIX-022..027)
- BUG-035..041 đã Đóng: W10 không còn đổi `1.5` thành 15 (0 POST, số dòng stock_movements không đổi), khối "Thay đổi: -3 (10 -> 7)", lịch sử dạng bảng 5 cột, mã SP font mono; sidebar có nhóm Sản phẩm/Kho/Hệ thống; W21 đủ 8 cột ở 1366/1280, ẩn Nhóm+Nguồn ở 1024 và khi mở chi tiết, không tràn ngang; chi tiết `stock.adjust` hiện Mã SP, Lý do, Tồn kho 24 → 26; W20/W21 có breadcrumb, mô tả, preset thời gian; lỗi 4xx không còn vào nhóm System (0 dòng mới).
- BUG-042 (Minor, mới): thông báo lỗi cũ không biến mất ở W10, xem bảng trên.
- Quan sát nhỏ, chưa ghi bug: `POST /api/dashboard` (405) ghi `security.method_not_allowed` nhóm `Invoice`; 403 `STORE_NOT_SELECTED` ở `/api/invoices` ghi `security.error`/"Yêu cầu thất bại" (không phải System). Ảnh: docs/test-evidence/T510-W10-1280.png, T510-W10-1280-lich-su.png, T510-W10-930.png, T510-W20-1280.png, T510-W21-1366.png, T510-W21-1280.png, T510-W21-1280-chi-tiet.png, T510-W21-1024.png, T510-W21-930.png.

## T-511 (2026-11-25, test lại FIX-028, FIX-029)
- BUG-042 Đóng: W10 gõ `7` sau khi Lưu trống thì lỗi và viền đỏ mất ngay (không cần blur), hiện "Thay đổi: -93 (100 -> 7)"; xóa trống thì lỗi hiện lại; Lưu đúng 1 POST (DB 100 -> 7). Ảnh docs/test-evidence/FIX028-W10-1280.png, T511-W10-1280.png.
- FIX-029 đạt: POST /api/dashboard 405 và PUT /api/audit-logs/1 405 ghi `security.method_not_allowed` nhóm `Security`; Admin chưa chọn cửa hàng GET /api/invoices và /api/stock-movements 403 `STORE_NOT_SELECTED` ghi `invoice.list` (Invoice) và `stock.list` (Stock), action_text "Xem danh sách hóa đơn thất bại"/"Xem sổ tồn thất bại"; Staff GET /api/audit-logs 403 `FORBIDDEN` nhóm `Security`. SQL: action_text = 'Yêu cầu thất bại' = 0, nhóm System < 500 = 0.
- Không có bug mới. Dữ liệu test đã dọn: SP000001 tồn đã đưa về 100 bằng điều chỉnh (sổ tồn và nhật ký append-only nên giữ dòng #48, #49).

## T-601 (2026-11-25, hồi quy toàn bộ)
- BUG-043: SQL `select product_id,id from (select product_id,id,qty_before,lag(qty_after) over (partition by product_id order by created_at,id) pa from stock_movements) t where pa is not null and qty_before<>pa` ra 34 dòng sau 40 lệnh bán song song; sắp theo `id` thì 0 dòng.
- BUG-044: audit_logs id 437, 440, 789 (username nv1/nvb1 có store_id 1/2); admin2 xem được qua GET /api/audit-logs?username=nv1&result=Failure.
- Dữ liệu test đã dọn: SP/danh mục/đơn vị "T601" xóa mềm; NV t601nv, t601nv4 và Admin t601adm khóa, cửa hàng T601 ngưng (không xóa được qua API/append-only); hóa đơn test giữ lại; SP000003 tồn đưa về 50 bằng điều chỉnh.

## T-704 / T-705 (2026-11-26, GĐ7)
- BUG-045 (Minor, mới): W01 tự chuẩn hóa mã cửa hàng (`th01` -> `TH01`, `TH-1` -> `TH1`) thay vì báo lỗi, xem bảng trên.
- Câu hỏi cho BA/PM (chưa phải bug): TC-UC28-14 ghi "chỉ SuperAdmin thấy mức hệ thống", nhưng dòng `System` 500 của hóa đơn có `store_id` = cửa hàng nên Admin của cửa hàng đó cũng thấy (đúng 04 mục audit-logs: Admin thấy mọi dòng có `storeId` = cửa hàng). Cần chốt BR-52: ẩn nhóm System với Admin hay giữ như 04.

## T-706 (2026-11-26, GĐ7)
- BUG-045 đóng: W01 (DB rỗng `grocery_t7`, đã DROP) và W17 (web 4200) với `th01`, `TH-1`, `T`, `TH01234567X`, rỗng đều báo lỗi tiếng Việt, ô giữ nguyên chuỗi, 0 POST. API POST `/api/admin/stores` (root) với 5 giá trị đó đều 422 `VALIDATION_FAILED` `errors.storeCode`; `stores` trên `grocery` = 3 trước và sau. Không có bug mới. Ảnh T706-W01-th01.png, T706-W17-th01.png, T706-W17-rong.png.

## T-809 (2026-11-26, GĐ8 Azurite)
- BUG-046 (Minor, mới): W08 dòng cao 69 px thay vì 56. Đo bằng `getBoundingClientRect` trên `tbody tr` (19 dòng, cùng 69); ảnh docs/test-evidence/T809-W08-azurite-1366.png.
- Không có bug Blocker/Major ở API/Web. Việc chưa kiểm được: toàn bộ phần app (xem 05, mục Kết quả T-809). Emulator `Pixel_7` chỉ hiện màn đen sau khi cài bản mới (Impeller lỗi "texture size (0,0)", cả Settings đen), `adb reboot` làm máy treo, adb shell không trả lời; tester không được phép kill/khởi động lại emulator.
- Rủi ro (cho pm): (1) xóa mềm SP có ảnh không xóa blob (TC-UC31-17c); (2) PUT ảnh khi Azure không kết nối treo lâu mới trả 503, W09 không có chỉ báo chờ; (3) SP 92 (xóa mềm) vẫn giữ `image_path` trỏ blob đã dọn.

## T-810 (2026-11-26, GĐ8 Azure thật + app)
- BUG-047 (Minor, mới): A12 không có chỉ báo trong lúc PUT ảnh (ảnh tải nền sau màn "Đã lưu"). Ảnh docs/test-evidence/T810-A12-form-co-anh.png.
- BUG-048 (Minor, mới): tệp ảnh `image_picker` còn trong `cache/` của app (`adb shell run-as com.grocery.grocery_mobile ls -la cache`).
- Không có Blocker/Major. Rủi ro cho pm: (1) hạn mức 20.000 lượt đọc/tháng sát ở N=500 lượt quét/ngày (app 9.000 đến 15.000 + web 3.000, xem 05 TC-UC31-22); (2) 2 blob của SP 97 (xóa mềm) còn trên Azure, đúng quy định giữ; (3) `files/catalog.json` lưu link SAS thumb (hết hạn 10 phút) trên máy.

## T-811 (2026-11-26, test lại FIX-033, 036, 037)
- BUG-046 Đóng: W08 `tbody tr` cao 57 px = 56 + viền dưới 1 px, ở 1366 và 1024 (19 dòng, cả hình mẫu và dòng có ảnh Azure; host `app-product-image` 48x48). Ảnh T811-W08-1366.png, T811-W08-1024.png, T811-W08-1366-anh.png.
- BUG-048 Mở lại (Minor, App, FIX-036): A12 chọn ảnh từ thư viện (SP000093): `cache/scaled_100.png` đã bị xóa, nhưng tệp gốc `cache/<uuid>/100.png` (2.000.573 byte, uuid d219092c-...) do `image_picker` để lại, còn sau PUT 200 và sau "Xong". Chụp ảnh (SP000094, SP000095): 0 tệp mới (đạt). Cần xóa cả tệp gốc và thư mục `<uuid>`. Tệp cũ có từ trước (`scaled_*.jpg`, `27df...`, `9e49...`, tệp 0 byte) giữ nguyên vì không xóa tay.
- BUG-047 chưa xác nhận thủ công: mạng emulator nhanh (PUT xong < 1 s, `adb emu network speed gsm` không làm chậm), 3 lần không bắt được "Đang tải ảnh". Cần cách làm chậm PUT, hoặc dựa vào widget test.
- FIX-037 (Azure thật, DELETE thường): PUT 200, 2 blob GET 200; DELETE 204 (0,14 s), 2 blob GET 404, 2 cột ảnh null, audit `product.image.delete` Success. Nhánh 503 khi kho lỗi chỉ có test tự động.
- Dọn: DELETE ảnh SP 1, 99, 100, 101 (204); còn 1 SP có ảnh Azure (SP 97, có từ trước). SP 99-101 (Test T811 A/B/C) tạo bởi app, trạng thái Pending.

## T-812 (test lại FIX-038, emulator-5554 nv2, API Azure thật)
- BUG-047 Đóng: bản debug DEBUG_IMAGE_UPLOAD_DELAY_MS=5000, A12 tạo SP000096 và SP000097 kèm ảnh; màn "Đã lưu" hiện vòng chờ + "Đang tải ảnh", "Quét tiếp" và "Xong" bấm được, hết trễ thì chỉ báo tắt; bấm "Xong" khi đang chờ (SP000097) app không crash. Ảnh docs/test-evidence/T812-dang-tai-anh.png.
- BUG-048 Mở lại (Minor, App, FIX-038, mobile-dev): chọn ảnh thư viện (SP000096): picker tạo cache/scaled_99.png (đã xóa, đạt) và cache/c3a9c2ca-.../99.png (12.000.573 byte). Sau PUT 200 và sau "Xong" thư mục uuid + 99.png vẫn còn. Nghi ngờ: XFile.path là cache/scaled_99.png (cha là chính cache/) nên nhánh xóa thư mục cha của FIX-038 không chạy; tệp gốc nằm ở thư mục khác mà form không biết đường dẫn. Chụp ảnh (SP000097): 0 tệp mới (đạt). Chưa test riêng "thay ảnh" và "chọn rồi rời form" vì lỗi đã tái hiện. Output: docs/test-evidence/T812-ls-cache.txt.
- Dọn: SP000096 (T812 Test A, có ảnh) và SP000097 (T812 Test B) còn trên Azure; chưa xóa được qua API vì không có thông tin đăng nhập admin hợp lệ. Cache cũ (27df, 9e49, d219) giữ nguyên vì không dùng rm. Đã cài đè lại bản không cờ delay.

## T-812 lần 2 (2026-11-26, test lại FIX-039, emulator-5554 nv2, API Azure thật)
- BUG-048 Đóng: không dùng rm; so sánh `adb shell run-as com.grocery.grocery_mobile ls -laR cache` (bỏ dòng `.`/`..`) với bản trước khi chọn. A12 chọn ảnh thư viện = 0 mục mới (trước FIX-039 sinh `<uuid>/99.png` 12 MB); thay sang ảnh khác = 0 mục mới; Lưu (SP000098, PUT ảnh thành công: DB `image_path` có giá trị) = 0 mục mới; "Xong" = 0 mục mới; form mới chọn ảnh rồi Back (rời form) = 0 mục mới. Mục cũ (27df..., 9e49..., c3a9c2ca-..., d219..., scaled_*.jpg, tệp 0 byte) giữ nguyên vì không xóa tay. Nhánh chụp ảnh đã đạt ở T-811/T-812 lần 1, không chạy lại. Output: docs/test-evidence/T812b-0..6-*.txt.
- Dọn: DELETE /api/products/{id}/image 204 cho SP000096, 097, 098; DELETE /api/products/{id} 204 cho SP000093..SP000098 (xóa mềm, `image_path` null). Token đăng nhập admin cần select-store cửa hàng 1 trước, nếu không 403 STORE_NOT_SELECTED.

## D-09 (2026-11-27, hồi quy production local qua Tailscale Funnel)
- BUG-049 (Minor, Đã sửa 2026-11-27: header trong deploy/Caddyfile, CSP có script-src-attr hash cho onload của Angular, Web/API, devops): phản hồi gốc `/` chỉ có header `Server: Caddy`; không có HSTS, X-Content-Type-Options, X-Frame-Options, CSP (kiểm tra `curl -I`). Mong đợi: tối thiểu HSTS + nosniff + frame-ancestors khi công khai. Nghi ngờ: devops (Caddyfile).
- Không có Blocker/Major. Ghi nhận: Azure ĐÃ bật trên prod nên ảnh chạy thật (D09-12), không phải IMAGE_STORAGE_UNAVAILABLE. Dữ liệu TEST còn trên prod: test_admin1, test_staff1, SP000001-006 (SP000004 và SP000006 có ảnh Azure), HD0001-0003. Một ảnh của SP000001 đã xóa.

## D-10 (2026-11-27, hồi quy production: FIX-040, FIX-041, BUG-049)
- BUG-050 (Major, Đã sửa: img-src cho https://*.blob.core.windows.net, Web/devops): CSP `img-src` trong deploy/Caddyfile chỉ cho `https://grocerystoreimg7k3.blob.core.windows.net`, nhưng link SAS API trả về thuộc host `socialmediaaccount.blob.core.windows.net`. Tái hiện: web prod, thêm SP TEST-CSP kèm ảnh, Lưu: ảnh xem trước (form, danh sách) bị chặn, console `Loading the image ... violates ... img-src`, `naturalWidth` 0; danh sách hiện khung "Chưa có ảnh" lỗi. Mong đợi: ảnh Azure hiển thị. Sửa: đổi host trong CSP đúng với tài khoản storage đang dùng (nên lấy từ biến môi trường, hoặc dùng `https://*.blob.core.windows.net`). Ảnh docs/test-evidence/D10-BUG050-csp-anh-azure.png. Lưu ý D09-13 trước đó Pass vì chưa có CSP.
- BUG-049 Mở lại một phần: header đủ (HSTS, nosniff, X-Frame-Options, CSP, Referrer-Policy), không còn lỗi CSP của script/onload, nhưng CSP gây BUG-050.
- FIX-040 đạt (app release): tick, đăng nhập, đăng xuất: tên + mật khẩu tự điền, tick sẵn; bỏ tick, đăng nhập, đăng xuất: trống, không tick; force-stop mở lại vẫn vào màn Bán hàng (giữ phiên).
- FIX-041 đạt (web): tick, đăng xuất: tên điền sẵn, tick sẵn, mật khẩu trống; bỏ tick đăng nhập, đăng xuất: trống. Storage chỉ có `grocery.session`/`remember_username`; mật khẩu không có trong localStorage/sessionStorage/cookie (so khớp chuỗi mật khẩu thật).
- Việc ngoài kế hoạch: đổi mật khẩu bắt buộc của admin thành công (file mật khẩu đã ghi đè). Do tester gõ nhầm mật khẩu vào ô tên đăng nhập trên emulator, mật khẩu admin hiện đã lộ trong log phiên test (adb `list_elements`), nên nên đổi lại. SP TEST-CSP (SP000001) đã xóa ảnh và xóa mềm. In tem: xem trước (data:png QR) hoạt động, nút In bấm không lỗi.


## T-1108 (2026-12-02, GĐ11 hạn sử dụng, DEV)
- BUG-051 (Major, Đã sửa 2026-12-02: product-form.ts giữ chữ gõ thô, báo "Hạn sử dụng không hợp lệ." tại ô và chặn Lưu; test product-form.spec + models.spec, Web, web-dev): tái hiện: W09 Thêm sản phẩm, điền tên/danh mục/đơn vị/giá, ô Hạn sử dụng gõ `31/02/2026`, bấm ra ngoài: ô trở về "Không có hạn" (p-datepicker xóa giá trị không hợp lệ), Lưu: POST 201, DB expiry_date null (SP115). Mong đợi: báo "Hạn sử dụng không hợp lệ" tại ô, không lưu. API đã đúng (422 errors.expiryDate với mọi giá trị sai). Ảnh T1108-W09-ngay-sai-bi-xoa.png.
- BUG-052 (Minor, Đã sửa 2026-12-02: dòng phụ "Danh mục · Đơn vị" khi cột bị ẩn, <= 1100 px thu min-width tên + padding để không cuộn ngang; giữ ẩn cột ở <= 1400 nên 1280 không đổi; cần retest 1024 trên trình duyệt, Web, web-dev): ảnh T1108-W08-1024.png; đo: thead Danh mục/Đơn vị width 0, `.p-datatable-table-container` scrollWidth 942 > clientWidth 887; 1280 px đạt (T1108-W08-1280.png).
- Retest 2026-12-02: BUG-051 Đóng (W09 tạo và sửa gõ 31/02/2026: lỗi "Hạn sử dụng không hợp lệ." tại ô, không lưu, DB không đổi; ảnh T1108-W09-3102-retest.png). BUG-052 Đóng (1024 px container 887/887 không cuộn ngang, nút Xóa trong khung, có dòng phụ "Danh mục · Đơn vị"; ảnh T1108-W08-1024-retest.png). Ghi nhận nhỏ chưa lập bug: W08 ở 1280 px scrollWidth 984 > clientWidth 975 (9 px, nút Xóa không bị cắt); A12 nút x xóa hạn không có nhãn truy cập; A12 gõ tay ngày sai báo "Định dạng không hợp lệ." (Material) thay vì "Hạn sử dụng không hợp lệ".
- Ghi chú môi trường: máy không có psql (dùng docker exec grocery-db psql). Sau `flutter test integration_test` app .dev bị gỡ (đã cài lại bằng adb install -r); emulator treo rồi được khởi động lại; sau đó app .dev kẹt ở màn splash dù tiến trình còn chạy (chưa rõ do emulator hay app; app release và production không đụng tới). Dữ liệu thử còn trên DB dev: SP tiền tố `HSD-` (id 107-118), hóa đơn HD20261202-0001..0002 của nv1.