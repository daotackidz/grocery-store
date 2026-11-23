# Nghiệp vụ – Phần mềm quản lý cửa hàng tạp hóa

Chủ sở hữu: ba. Người đọc: pm, db, designer, dev, tester. Mục "Tiêu chí chấp nhận" (TCCN) là căn cứ test trực tiếp.
Các giả định lấy từ docs/00-ke-hoach.md mục 2; điểm chưa chốt nằm ở mục 9 (mỗi câu có phương án mặc định, đang được áp dụng trong tài liệu này).

## 1. Tham khảo thị trường (tóm tắt)
Nguồn: bài giới thiệu/so sánh công khai của KiotViet, Sapo, MISA eShop (phần lớn là tài liệu quảng bá của chính hãng, chỉ dùng để tham khảo phạm vi).
- Điểm chung: bán hàng tại quầy (POS) với máy quét mã vạch, quản lý hàng hóa/danh mục/đơn vị tính, tồn kho, in tem mã vạch, tự sinh mã hàng khi chưa có mã, hóa đơn, báo cáo doanh thu, phân quyền nhân viên.
- Thường có thêm: bán khi mất mạng (KiotViet), nhập hàng/nhà cung cấp, lô/hạn dùng, in hóa đơn nhiệt, ngăn kéo tiền, kênh online/Shopee (Sapo), đồng bộ kế toán (MISA), công nợ, khuyến mãi, khách hàng thân thiết.
- Kết luận cho MVP: giữ lõi "hàng hóa + mã + POS + hóa đơn + phân quyền". Cắt: online đa kênh, kế toán, công nợ, khuyến mãi, lô/hạn dùng, nhiều chi nhánh, máy in nhiệt, bán offline.

## 2. Tác nhân và phân quyền
| Tác nhân | Mô tả |
|---|---|
| Admin | Chủ cửa hàng. Tài khoản đầu tiên tự đăng ký. Toàn quyền. |
| Staff | Nhân viên bán hàng do Admin tạo. Dùng chủ yếu trên app. |
| Hệ thống | Sinh mã, trừ tồn, ghi nhật ký. |

Cờ quyền riêng của Staff: `can_manage_products` (mặc định tắt, Admin bật/tắt từng nhân viên).

| Chức năng | Admin | Staff (cờ tắt) | Staff (cờ bật) |
|---|---|---|---|
| Đăng nhập app | Có | Có | Có |
| Đăng nhập web quản trị | Có | Không | Không |
| Đổi mật khẩu của mình | Có | Có | Có |
| Tạo/khóa/đặt lại mật khẩu nhân viên, bật cờ quyền | Có | Không | Không |
| Xem sản phẩm, quét tra cứu giá | Có | Có | Có |
| Xem giá nhập | Có | Không | Không |
| Thêm/sửa sản phẩm, danh mục, đơn vị tính | Có | Không | Có (không thấy/sửa giá nhập) |
| Xóa (mềm) sản phẩm, danh mục, đơn vị | Có | Không | Không |
| Sinh/in tem QR | Có | Không | Có |
| Bán hàng, thanh toán, lưu hóa đơn | Có | Có | Có |
| Xem hóa đơn | Tất cả | Chỉ của mình, trong ngày | Chỉ của mình, trong ngày |
| Hủy hóa đơn | Có | Không | Không |
| Điều chỉnh tồn kho | Có | Không | Không |
| Báo cáo (Sau MVP) | Có | Không | Không |

Quyền kiểm tra ở API (không chỉ ẩn nút trên giao diện). Sai quyền trả 403.

## 3. Danh sách chức năng
| Mã | Chức năng | Web | App | Phạm vi |
|---|---|---|---|---|
| F01 | Đăng ký admin lần đầu | X | | MVP |
| F02 | Đăng nhập / đăng xuất / giữ phiên | X | X | MVP |
| F03 | Đổi mật khẩu | X | X | MVP |
| F04 | Quên mật khẩu (Admin) qua email | X | | MVP (xem CH-03) |
| F05 | Quản lý nhân viên: tạo, khóa/mở, đặt lại mật khẩu, bật cờ quyền | X | | MVP |
| F06 | Danh mục sản phẩm CRUD (xóa mềm) | X | X (theo quyền) | MVP |
| F07 | Đơn vị tính CRUD (xóa mềm) | X | X (theo quyền) | MVP |
| F08 | Sản phẩm CRUD (xóa mềm), tìm theo tên/mã, lọc danh mục | X | X (theo quyền) | MVP |
| F09 | Sinh mã QR, in tem (một và hàng loạt) | X | | MVP |
| F10 | In/chia sẻ tem từ app | | X | Sau MVP |
| F11 | Tra cứu theo mã QR/barcode | X (ô nhập, máy quét USB gõ phím) | X | MVP |
| F12 | Quét liên tục bằng camera, rung + âm báo | | X | MVP |
| F13 | Nhập mã thủ công | X | X | MVP |
| F14 | Quét mã từ ảnh | | X | MVP |
| F15 | Giỏ hàng: thêm, sửa số lượng, xóa món, tổng tiền | | X | MVP |
| F16 | Thanh toán tiền mặt/chuyển khoản, tiền thừa, lưu hóa đơn | | X | MVP |
| F17 | Quét barcode bao bì để tạo sản phẩm mới | | X (theo quyền) | MVP |
| F18 | Danh sách/chi tiết hóa đơn; hủy hóa đơn | X (Admin) | X (xem của mình trong ngày) | MVP |
| F19 | Ảnh sản phẩm | X | X | Sau MVP |
| F20 | Tồn kho: xem tồn, điều chỉnh thủ công (có lý do) | X | Xem | MVP |
| F21 | Nhập hàng (phiếu nhập), nhà cung cấp | X | | Sau MVP |
| F22 | Báo cáo doanh thu ngày/tháng, bán chạy, sắp hết | X | | Sau MVP (GĐ5) |
| F23 | Hiển thị VietQR chuyển khoản theo tổng tiền | | X | Sau MVP |
| F24 | In hóa đơn nhiệt Bluetooth | | X | Sau MVP |
| F25 | Bán theo cân (số lượng thập phân) | | X | Sau MVP |
| F26 | Bán khi mất mạng, đồng bộ lại | | X | Sau MVP |
| F27 | Nhật ký thao tác (audit log) | X | | Sau MVP |

Ghi chú: GĐ5 trong kế hoạch gộp "nhập hàng/tồn kho + báo cáo". Đề xuất MVP chỉ gồm F20 (tồn + điều chỉnh) để bán trừ tồn đúng; F21, F22 làm sau.

## 4. Quy tắc nghiệp vụ
### 4.1 Mã sản phẩm và nội dung QR
- BR-01: Mỗi sản phẩm có `code` (mã nội bộ) duy nhất toàn cửa hàng, định dạng `SP` + 6 chữ số, ví dụ `SP000123`. Hệ thống tự sinh tăng dần; không cho sửa sau khi tạo.
- BR-02: Nội dung mã QR là đúng chuỗi `code`, văn bản thuần, không tiền tố/URL/JSON. Ví dụ `SP000123`.
- BR-03: Sản phẩm có thể có thêm `barcode` (EAN-13, EAN-8, UPC-A hoặc mã bất kỳ 6-14 ký tự chữ-số do nhà sản xuất in), tùy chọn, duy nhất.
- BR-04: Tra cứu: chuẩn hóa chuỗi quét (bỏ khoảng trắng đầu/cuối, chữ hoa cho `code`) rồi so khớp `code` trước, không thấy thì so `barcode`. Không phân biệt hoa/thường với `code`. Chỉ tìm sản phẩm chưa xóa mềm.
- BR-05: Mã quét có chuỗi không khớp định dạng nào hoặc không tìm thấy: báo "Không tìm thấy sản phẩm" kèm nút "Tạo sản phẩm mới" nếu có quyền (mã quét điền sẵn vào `barcode`).
- BR-06: Tem in ra gồm QR, tên sản phẩm, giá bán, mã `code`. Mặc định A7/tem 50x30 mm, chỉnh sau (CH-08).

### 4.2 Mã trùng
- BR-07: `code` và `barcode` trùng với sản phẩm khác (kể cả đã xóa mềm) bị từ chối: "Mã vạch đã được dùng cho sản phẩm X". Với sản phẩm đã xóa mềm, gợi ý khôi phục.
- BR-08: Tên sản phẩm không bắt buộc duy nhất, nhưng cảnh báo (không chặn) khi trùng tên + đơn vị.
- BR-09: Tên danh mục duy nhất (không phân biệt hoa/thường) trong các danh mục chưa xóa; tên đơn vị tính tương tự. Tên tài khoản (`username`) duy nhất, không phân biệt hoa/thường.
- BR-10: Khi hai người cùng tạo sản phẩm trùng barcode, ràng buộc unique ở DB là chốt cuối; API trả lỗi trùng như BR-07, không tạo bản ghi thứ hai.

### 4.3 Giá
- BR-11: `sale_price` (giá bán) bắt buộc, số nguyên VND >= 0. `cost_price` (giá nhập) tùy chọn, >= 0. Cho phép giá bán < giá nhập nhưng cảnh báo.
- BR-12: Hóa đơn lưu bản chụp (snapshot) tên, giá bán, đơn vị tại thời điểm bán. Đổi giá sau đó không ảnh hưởng hóa đơn cũ.
- BR-13: Giá bán áp dụng theo giá hiện tại của sản phẩm lúc thêm vào giỏ. Nếu giá đổi khi giỏ đang mở, giỏ giữ giá cũ cho đến khi lưu; API khi lưu hóa đơn dùng giá do server kiểm tra lại: nếu lệch, trả lỗi kèm giá mới để app hỏi xác nhận (mặc định, CH-09).
- BR-14: Giá nhập chỉ Admin (và API tương ứng) thấy; Staff không nhận trường này trong phản hồi.
- BR-15: Mỗi sản phẩm một đơn vị tính (ví dụ: gói, chai, kg). Quy đổi đơn vị (thùng/lốc) là Sau MVP.

### 4.4 Tồn kho khi bán
- BR-16: Mỗi sản phẩm có `stock_qty` số nguyên (MVP). Có cờ `track_stock` (mặc định bật).
- BR-17: Lưu hóa đơn thành công thì trừ tồn các món `track_stock` trong cùng một giao dịch. Lưu lỗi thì không trừ.
- BR-18: Tồn không đủ: app cảnh báo "Tồn còn N" nhưng vẫn cho bán, tồn có thể âm (mặc định, CH-05). Báo cáo/tồn hiển thị màu cảnh báo khi <= 0.
- BR-19: Hủy hóa đơn (Admin, bắt buộc nhập lý do) cộng trả tồn và đổi trạng thái `Cancelled`; không xóa bản ghi. Hóa đơn đã hủy không tính vào doanh thu.
- BR-20: Điều chỉnh tồn thủ công ghi lại: số trước, số sau, lý do, người làm, thời điểm.
- BR-21: Tồn ban đầu nhập khi tạo sản phẩm (mặc định 0).

### 4.5 Xóa mềm
- BR-22: Xóa sản phẩm, danh mục, đơn vị tính chỉ đặt cờ `is_deleted` + thời điểm + người xóa; không xóa vật lý. Dữ liệu xóa mềm không hiện ở danh sách, tìm kiếm, quét.
- BR-23: Không xóa danh mục/đơn vị đang được sản phẩm (chưa xóa) dùng; báo "Còn N sản phẩm đang dùng". 
- BR-24: Hóa đơn cũ vẫn hiển thị sản phẩm đã xóa mềm bằng snapshot.
- BR-25: Admin khôi phục được mục đã xóa mềm (Sau MVP trên giao diện; MVP chỉ cần trường dữ liệu). Hóa đơn không xóa, chỉ hủy.
- BR-26: Tài khoản nhân viên không xóa, chỉ khóa (để giữ hóa đơn gắn người bán).

### 4.6 Tiền và làm tròn
- BR-27: Tiền tệ VND, không có phần lẻ. Lưu `numeric(18,2)` nhưng giá trị luôn là số nguyên.
- BR-28: Thành tiền dòng = số lượng x đơn giá (số nguyên x số nguyên nên không lẻ). Tổng hóa đơn = tổng thành tiền dòng. Nếu sau này có số lượng thập phân hoặc giảm giá %, làm tròn từng dòng về số nguyên VND theo kiểu half away from zero (0,5 lên 1), rồi cộng.
- BR-29: Không làm tròn tổng đến 500/1.000 đ (có thể bổ sung, CH-10).
- BR-30: Tiền thừa = tiền khách đưa - tổng; tiền khách đưa phải >= tổng với tiền mặt. Chuyển khoản: tiền khách đưa = tổng.
- BR-31: Hiển thị dấu chấm ngăn nghìn và hậu tố "đ", ví dụ `25.000 đ`. Giờ hiển thị Việt Nam (UTC+7), lưu UTC.

### 4.7 Hóa đơn
- BR-32: Mã hóa đơn `HD` + `yyyyMMdd` + `-` + số thứ tự trong ngày 4 chữ số (giờ Việt Nam), ví dụ `HD20261123-0007`. Duy nhất.
- BR-33: Hóa đơn gồm: người bán, thời điểm, các dòng (sản phẩm snapshot, số lượng, đơn giá, thành tiền), tổng, phương thức (Cash/Transfer), tiền khách đưa, tiền thừa, trạng thái (Completed/Cancelled), ghi chú. Hóa đơn phải có >= 1 dòng.
- BR-34: Hóa đơn đã lưu không sửa. Sai thì hủy rồi bán lại.
- BR-35: Lưu hóa đơn idempotent: app gửi `client_request_id` (UUID); gửi lại cùng mã không tạo hóa đơn thứ hai (tránh bấm đúp/mạng chập chờn).
- BR-36: Số lượng mỗi dòng là số nguyên 1..9999.

### 4.8 Tài khoản
- BR-37: Chỉ đăng ký được khi hệ thống chưa có tài khoản Admin nào. Sau đó endpoint đăng ký đóng (trả 403/404).
- BR-38: Mật khẩu >= 8 ký tự, gồm chữ và số; lưu băm (không lưu bản rõ). Sai mật khẩu 5 lần liên tiếp khóa tạm 15 phút.
- BR-39: Phiên: access token ngắn hạn + refresh token; app giữ phiên đến khi đăng xuất hoặc refresh hết hạn (30 ngày). Đăng xuất thu hồi refresh token. Tài khoản bị khóa hoặc đổi mật khẩu: thu hồi toàn bộ refresh token.
- BR-40: Admin cuối cùng không thể tự khóa mình. Chỉ có một Admin trong MVP (CH-01).

## 5. Use case
Quy ước: mỗi use case có Tác nhân, Tiền điều kiện, Luồng chính (các bước), Luồng thay thế/ngoại lệ và TCCN dạng Given/When/Then. Mã TCCN: `UCxx-n`.

### Nhóm A: Tài khoản và phiên (Web, riêng UC-02/03/04 cả App)

#### UC-01 Đăng ký tài khoản Admin lần đầu (Web)
- Tác nhân: người cài đặt (sẽ thành Admin). Tiền: chưa có Admin nào.
- Luồng chính: 1) Mở web, hệ thống thấy chưa có Admin nên chuyển tới trang "Thiết lập cửa hàng". 2) Nhập tên cửa hàng, họ tên, tên đăng nhập, email, mật khẩu, nhập lại mật khẩu. 3) Bấm "Tạo tài khoản". 4) Hệ thống kiểm tra, tạo Admin, đăng nhập luôn và vào trang tổng quan.
- Ngoại lệ: dữ liệu sai (mục TCCN); đã có Admin thì trang này không truy cập được.
- TCCN:
  - UC01-1: Given chưa có Admin, When mở web, Then thấy trang thiết lập thay vì trang đăng nhập.
  - UC01-2: Given trang thiết lập, When nhập đủ hợp lệ và bấm Tạo, Then tạo Admin, vào tổng quan, DB có đúng 1 user role Admin.
  - UC01-3: Given trang thiết lập, When mật khẩu < 8 ký tự hoặc thiếu chữ/số hoặc nhập lại không khớp hoặc email sai định dạng, Then báo lỗi tiếng Việt ngay tại ô, không tạo tài khoản.
  - UC01-4: Given đã có Admin, When gọi API đăng ký hoặc mở trang thiết lập, Then bị từ chối (403/404) và web chuyển về đăng nhập.

#### UC-02 Đăng nhập (Web, App)
- Tác nhân: Admin, Staff. Tiền: tài khoản hoạt động.
- Luồng chính: 1) Mở web/app. 2) Nhập tên đăng nhập, mật khẩu. 3) Bấm Đăng nhập. 4) Hệ thống cấp token, vào màn hình theo vai trò (Web: tổng quan; App: màn quét).
- Thay thế: Staff vào web bị từ chối "Tài khoản không có quyền truy cập web quản trị".
- TCCN:
  - UC02-1: Given tài khoản đúng, When đăng nhập, Then vào màn hình chính và lần mở app sau vẫn còn phiên.
  - UC02-2: Given sai mật khẩu, When đăng nhập, Then báo "Sai tên đăng nhập hoặc mật khẩu" (không tiết lộ cái nào sai).
  - UC02-3: Given sai 5 lần liên tiếp, When thử lần 6, Then báo khóa tạm 15 phút dù mật khẩu đúng.
  - UC02-4: Given tài khoản bị khóa, When đăng nhập, Then báo "Tài khoản đã bị khóa, liên hệ chủ cửa hàng".
  - UC02-5: Given Staff, When đăng nhập trên web, Then bị từ chối; trên app thì vào được.
  - UC02-6: Given chưa đăng nhập, When truy cập đường dẫn web bất kỳ hoặc gọi API cần quyền, Then chuyển về đăng nhập / 401.

#### UC-03 Đăng xuất (Web, App)
- Luồng: 1) Bấm Đăng xuất (app: hỏi xác nhận nếu giỏ còn món). 2) Hệ thống thu hồi refresh token, xóa token cục bộ. 3) Về màn đăng nhập.
- TCCN:
  - UC03-1: Given đã đăng nhập, When đăng xuất, Then về màn đăng nhập; nút Back không quay lại màn trong.
  - UC03-2: Given đã đăng xuất, When dùng lại refresh token cũ, Then bị từ chối.
  - UC03-3: Given app có giỏ chưa thanh toán, When đăng xuất, Then hiện cảnh báo "Giỏ hàng sẽ bị xóa"; đồng ý thì xóa giỏ.

#### UC-04 Đổi mật khẩu (Web, App)
- Luồng: 1) Vào Tài khoản > Đổi mật khẩu. 2) Nhập mật khẩu hiện tại, mật khẩu mới, nhập lại. 3) Lưu. 4) Hệ thống thu hồi phiên các thiết bị khác, giữ phiên hiện tại.
- TCCN:
  - UC04-1: Given đăng nhập, When nhập đúng mật khẩu hiện tại và mật khẩu mới hợp lệ, Then báo thành công; đăng nhập lại bằng mật khẩu mới được, mật khẩu cũ không được.
  - UC04-2: Given mật khẩu hiện tại sai, When lưu, Then báo lỗi, không đổi.
  - UC04-3: Given mật khẩu mới trùng mật khẩu cũ hoặc không đạt BR-38, When lưu, Then báo lỗi.
  - UC04-4: Given đăng nhập trên 2 thiết bị, When đổi mật khẩu ở thiết bị A, Then thiết bị B bị buộc đăng nhập lại khi refresh.

#### UC-05 Quên mật khẩu (Web, Admin) và đặt lại mật khẩu Staff
- Luồng Admin quên: 1) Ở trang đăng nhập bấm "Quên mật khẩu". 2) Nhập email. 3) Hệ thống gửi liên kết đặt lại (hiệu lực 30 phút, dùng một lần). 4) Mở liên kết, nhập mật khẩu mới. 5) Về đăng nhập.
- Luồng Staff quên: nhờ Admin đặt lại (UC-07); Staff không tự khôi phục.
- Luôn trả cùng thông báo dù email có tồn tại hay không.
- TCCN:
  - UC05-1: Given email của Admin, When yêu cầu quên mật khẩu, Then nhận email chứa liên kết; thông báo trên màn hình trung tính.
  - UC05-2: Given email không tồn tại, When yêu cầu, Then cùng thông báo trung tính, không gửi email.
  - UC05-3: Given liên kết hợp lệ, When đặt mật khẩu mới đạt BR-38, Then đăng nhập được bằng mật khẩu mới; liên kết dùng lại bị từ chối.
  - UC05-4: Given liên kết quá 30 phút, When mở, Then báo hết hạn.
  - UC05-5: Given Staff, When mở trang đăng nhập app, Then thấy hướng dẫn "Liên hệ chủ cửa hàng để đặt lại mật khẩu", không có form email.

#### UC-06 Admin tạo tài khoản nhân viên (Web)
- Luồng: 1) Nhân viên > Thêm. 2) Nhập họ tên, tên đăng nhập, mật khẩu tạm, chọn cờ `can_manage_products`. 3) Lưu. 4) Danh sách hiện nhân viên mới, trạng thái Hoạt động.
- Mặc định: nhân viên phải đổi mật khẩu ở lần đăng nhập đầu (CH-11).
- TCCN:
  - UC06-1: Given Admin, When tạo nhân viên hợp lệ, Then xuất hiện trong danh sách; nhân viên đăng nhập được trên app.
  - UC06-2: Given tên đăng nhập đã tồn tại (không phân biệt hoa/thường), When lưu, Then báo trùng.
  - UC06-3: Given Staff, When gọi API tạo nhân viên, Then 403.
  - UC06-4: Given nhân viên mới, When đăng nhập lần đầu, Then bị yêu cầu đổi mật khẩu trước khi vào màn quét.

#### UC-07 Khóa/mở khóa, đặt lại mật khẩu nhân viên (Web)
- Luồng khóa: 1) Chọn nhân viên > Khóa. 2) Xác nhận. 3) Hệ thống đặt trạng thái Locked, thu hồi mọi refresh token. Mở khóa tương tự. Đặt lại mật khẩu: nhập mật khẩu tạm mới, nhân viên phải đổi ở lần đăng nhập sau.
- TCCN:
  - UC07-1: Given nhân viên đang đăng nhập trên app, When Admin khóa, Then lần gọi API/refresh kế tiếp bị 401 và app về màn đăng nhập; đăng nhập lại báo tài khoản bị khóa.
  - UC07-2: Given nhân viên bị khóa, When Admin mở khóa, Then đăng nhập lại được.
  - UC07-3: Given hóa đơn cũ của nhân viên đã khóa, When xem hóa đơn, Then vẫn hiện tên nhân viên đó.
  - UC07-4: Given Admin duy nhất, When tự khóa mình, Then bị từ chối.
  - UC07-5: Given Admin đặt lại mật khẩu cho nhân viên, When nhân viên đăng nhập bằng mật khẩu mới, Then bị yêu cầu đổi mật khẩu; mật khẩu cũ vô hiệu.

### Nhóm B: Danh mục hàng hóa (Web; App theo quyền)

#### UC-08 Quản lý danh mục sản phẩm
- Luồng thêm: 1) Danh mục > Thêm. 2) Nhập tên (bắt buộc, <= 100 ký tự), ghi chú. 3) Lưu. Sửa: chọn dòng > Sửa > Lưu. Xóa: chọn dòng > Xóa > xác nhận (xóa mềm).
- TCCN:
  - UC08-1: Given Admin, When thêm danh mục tên hợp lệ, Then xuất hiện trong danh sách và trong bộ lọc/chọn ở form sản phẩm.
  - UC08-2: Given tên trùng danh mục chưa xóa (không phân biệt hoa/thường, bỏ khoảng trắng thừa), When lưu, Then báo trùng.
  - UC08-3: Given danh mục có sản phẩm, When xóa, Then bị chặn "Còn N sản phẩm đang dùng".
  - UC08-4: Given danh mục trống, When xóa và xác nhận, Then biến mất khỏi danh sách; DB còn bản ghi với `is_deleted = true`.
  - UC08-5: Given Staff cờ tắt, When gọi API thêm/sửa/xóa, Then 403. Given Staff cờ bật, When thêm/sửa, Then được; xóa vẫn 403.

#### UC-09 Quản lý đơn vị tính
- Luồng và quy tắc như UC-08 (tên <= 30 ký tự; dữ liệu mẫu: cái, gói, chai, lon, hộp, kg, lốc).
- TCCN:
  - UC09-1: Given Admin, When thêm/sửa đơn vị hợp lệ, Then lưu và chọn được trong form sản phẩm.
  - UC09-2: Given tên trùng, When lưu, Then báo trùng.
  - UC09-3: Given đơn vị đang được sản phẩm dùng, When xóa, Then bị chặn; chưa dùng thì xóa mềm thành công.
  - UC09-4: Given sửa tên đơn vị đang dùng, When lưu, Then sản phẩm hiển thị tên mới; hóa đơn cũ vẫn giữ tên cũ (snapshot).

#### UC-10 Thêm sản phẩm (Web)
- Luồng: 1) Sản phẩm > Thêm. 2) Nhập tên*, danh mục*, đơn vị*, giá bán*, giá nhập, tồn ban đầu, barcode (tùy chọn), cờ theo dõi tồn. 3) Lưu. 4) Hệ thống sinh `code`, hiển thị mã QR xem trước và nút "In tem".
- (*) bắt buộc.
- TCCN:
  - UC10-1: Given Admin, When nhập đủ trường bắt buộc và Lưu, Then sản phẩm có `code` dạng SPxxxxxx duy nhất, hiện trong danh sách, QR xem trước chứa đúng `code`.
  - UC10-2: Given thiếu tên/danh mục/đơn vị/giá bán, When lưu, Then báo lỗi từng ô, không tạo.
  - UC10-3: Given giá bán âm hoặc có phần thập phân hoặc không phải số, When lưu, Then báo lỗi.
  - UC10-4: Given barcode đã dùng (BR-07), When lưu, Then báo "Mã vạch đã được dùng cho sản phẩm X", không tạo.
  - UC10-5: Given giá bán < giá nhập, When lưu, Then hiện cảnh báo, vẫn lưu được sau khi xác nhận.
  - UC10-6: Given tạo 2 sản phẩm liên tiếp, When xem `code`, Then hai mã khác nhau, tăng dần.

#### UC-11 Sửa sản phẩm (Web)
- Luồng: 1) Danh sách > chọn sản phẩm > Sửa. 2) Đổi trường cho phép (mọi trường trừ `code`). 3) Lưu.
- TCCN:
  - UC11-1: Given sản phẩm tồn tại, When đổi giá bán và lưu, Then danh sách hiện giá mới; lần quét tiếp theo ra giá mới; hóa đơn cũ không đổi.
  - UC11-2: Given form sửa, When thử đổi `code`, Then trường bị khóa; gửi API cố đổi thì bị bỏ qua/từ chối.
  - UC11-3: Given đổi barcode thành mã của sản phẩm khác, When lưu, Then báo trùng.
  - UC11-4: Given hai người cùng sửa một sản phẩm, When người sau lưu bản cũ hơn, Then báo "Dữ liệu đã thay đổi, tải lại" (kiểm tra phiên bản) và không ghi đè.
  - UC11-5: Given sửa sản phẩm đã xóa mềm, When truy cập, Then không tìm thấy (404).

#### UC-12 Xóa sản phẩm (xóa mềm) (Web)
- Luồng: 1) Chọn sản phẩm > Xóa. 2) Hộp xác nhận nêu tên + mã. 3) Đồng ý. 4) Sản phẩm biến mất khỏi danh sách và khỏi kết quả quét.
- TCCN:
  - UC12-1: Given sản phẩm bất kỳ (kể cả đã có hóa đơn), When Admin xóa và xác nhận, Then không còn trong danh sách/tìm kiếm; DB `is_deleted = true`.
  - UC12-2: Given sản phẩm đã xóa, When quét `code` của nó trên app, Then báo "Không tìm thấy sản phẩm".
  - UC12-3: Given sản phẩm đã xóa nằm trong hóa đơn cũ, When xem hóa đơn, Then vẫn thấy đầy đủ tên/giá.
  - UC12-4: Given sản phẩm đã xóa và đang nằm trong giỏ ở app, When bấm thanh toán, Then báo món không còn bán, yêu cầu bỏ khỏi giỏ.
  - UC12-5: Given Staff, When gọi API xóa, Then 403.

#### UC-13 Sinh và in tem mã QR (Web)
- Luồng một tem: 1) Ở chi tiết sản phẩm bấm "In tem". 2) Chọn số bản. 3) Xem trước. 4) In (hộp thoại in của trình duyệt; xuất PDF).
- Luồng hàng loạt: 1) Danh sách sản phẩm > tích nhiều dòng. 2) "In tem" > đặt số bản mỗi sản phẩm. 3) Xem trước lưới tem > In.
- QR luôn sinh từ `code` (BR-02); tem có tên, giá, mã (BR-06). Sản phẩm có barcode vẫn dùng QR nội bộ; không sinh lại barcode.
- TCCN:
  - UC13-1: Given sản phẩm SP000123, When xem trước tem, Then QR giải mã ra đúng `SP000123`; có tên, giá, mã.
  - UC13-2: Given quét tem đã in bằng app, When quét, Then ra đúng sản phẩm đó (kiểm tra chéo với UC-15).
  - UC13-3: Given chọn 5 sản phẩm, mỗi cái 3 bản, When xem trước, Then có 15 tem, bố cục không tràn trang.
  - UC13-4: Given số bản <= 0 hoặc > 200, When in, Then báo lỗi.
  - UC13-5: Given sản phẩm đổi giá sau khi in, When in lại, Then tem mới hiện giá mới (tem cũ không tự đổi; giá chuẩn là giá trong hệ thống).
  - UC13-6: Given tên dài, When xem trước, Then tên được cắt gọn (tối đa 2 dòng), QR không bị che.

#### UC-14 Tra cứu sản phẩm theo mã QR/barcode (Web)
- Luồng: 1) Ô tìm kiếm ở danh sách sản phẩm. 2) Gõ/dán mã hoặc dùng máy quét USB (gõ như bàn phím + Enter). 3) Hệ thống áp dụng BR-04, hiện sản phẩm khớp. Ô này đồng thời tìm theo tên/mã chứa chuỗi.
- TCCN:
  - UC14-1: Given `code` hoặc `barcode` hợp lệ, When nhập + Enter, Then hiện đúng sản phẩm.
  - UC14-2: Given `code` nhập chữ thường `sp000123`, When tìm, Then vẫn ra.
  - UC14-3: Given mã không tồn tại, When tìm, Then hiện "Không tìm thấy sản phẩm".
  - UC14-4: Given nhập một phần tên, When tìm, Then ra danh sách các sản phẩm chứa chuỗi đó (không phân biệt hoa/thường, hỗ trợ không dấu: "sua" ra "Sữa") (mặc định, CH-12).

### Nhóm C: Bán hàng trên App

#### UC-15 Quét QR/barcode, hiển thị thông tin và giá (App)
- Tác nhân: Admin, Staff. Tiền: đã đăng nhập, cấp quyền camera.
- Luồng chính: 1) Mở màn Quét (khung ngắm). 2) Hướng camera vào tem QR hoặc barcode bao bì. 3) Quét được: rung + âm báo. 4) Hiện thẻ thông tin: tên, giá bán, đơn vị, tồn. 5) Chế độ mặc định "Bán hàng": thêm món vào giỏ (UC-16). Chế độ "Tra giá": chỉ hiển thị, không thêm giỏ.
- Chống quét lặp: cùng một mã bị bỏ qua trong 1,5 giây sau lần quét thành công.
- TCCN:
  - UC15-1: Given tem QR hợp lệ, When quét, Then trong <= 2 giây hiện đúng tên và giá, có rung + âm.
  - UC15-2: Given barcode EAN-13 đã gắn cho sản phẩm, When quét, Then ra đúng sản phẩm.
  - UC15-3: Given mã không có trong hệ thống, When quét, Then báo "Không tìm thấy sản phẩm"; có quyền thì có nút "Tạo sản phẩm mới" (UC-19), không quyền thì không có nút.
  - UC15-4: Given giữ camera yên trên một tem, When quá 1,5 giây, Then mới tính lần quét kế (không nhân đôi do quét lặp trong 1,5 giây).
  - UC15-5: Given chế độ Tra giá, When quét, Then không thêm vào giỏ.
  - UC15-6: Given mất mạng/API lỗi, When quét, Then báo "Không kết nối được máy chủ", không crash, quét lại được khi có mạng.
  - UC15-7: Given Staff, When xem thẻ thông tin, Then không thấy giá nhập.

#### UC-16 Quét nhiều món vào giỏ hàng (App)
- Luồng chính: 1) Ở chế độ Bán hàng, quét mã món A. 2) Món vào giỏ số lượng 1; tổng tiền cập nhật. 3) Quét tiếp món B, hoặc quét lại món A thì số lượng +1. 4) Chạm dòng để sửa số lượng (nút +/-, nhập số) hoặc vuốt xóa. 5) Nút "Xóa giỏ" làm trống giỏ (có xác nhận). 6) Bấm "Thanh toán" (UC-17).
- Giỏ lưu cục bộ trên máy để không mất khi app bị đóng (mặc định, CH-13).
- TCCN:
  - UC16-1: Given giỏ trống, When quét A (giá 12.000), Then giỏ có 1 dòng A x1 = 12.000, tổng 12.000.
  - UC16-2: Given giỏ có A x1, When quét A lần nữa, Then A x2 = 24.000, không tạo dòng mới.
  - UC16-3: Given giỏ có A x2 (12.000) và B x1 (5.000), When xem tổng, Then 29.000 đ.
  - UC16-4: Given dòng A, When sửa số lượng thành 5, Then thành tiền 60.000 và tổng cập nhật; số lượng 0 hoặc rỗng thì hỏi xóa dòng; > 9999 bị từ chối.
  - UC16-5: Given dòng A, When vuốt xóa, Then dòng biến mất và tổng giảm đúng.
  - UC16-6: Given tồn A = 1, When thêm A x2, Then hiện cảnh báo "Tồn còn 1" nhưng vẫn cho thêm (BR-18).
  - UC16-7: Given giỏ có món, When đóng hẳn và mở lại app, Then giỏ còn nguyên.
  - UC16-8: Given giỏ trống, When bấm Thanh toán, Then nút bị vô hiệu hoặc báo "Giỏ hàng trống".

#### UC-17 Thanh toán và lưu hóa đơn (App)
- Luồng chính: 1) Từ giỏ bấm Thanh toán. 2) Hiện tổng tiền. 3) Chọn phương thức: Tiền mặt hoặc Chuyển khoản. 4) Tiền mặt: nhập tiền khách đưa (có nút gợi ý số tiền chẵn: đúng số, 20k, 50k, 100k, 200k, 500k), hiện tiền thừa. 5) Bấm "Hoàn tất". 6) Hệ thống tạo hóa đơn, trừ tồn, trả mã hóa đơn. 7) Hiện màn thành công (mã hóa đơn, tổng, tiền thừa) và nút "Đơn mới" (xóa giỏ).
- Ngoại lệ: lỗi mạng khi lưu: giữ giỏ, cho thử lại với cùng `client_request_id` (BR-35); giá đã đổi (BR-13); món bị xóa (UC12-4).
- TCCN:
  - UC17-1: Given giỏ tổng 29.000, When chọn Tiền mặt, nhập 50.000, Then tiền thừa hiện 21.000; Hoàn tất tạo hóa đơn Completed, tổng 29.000, đủ dòng, đúng người bán, mã dạng HDyyyyMMdd-NNNN.
  - UC17-2: Given tiền mặt, When tiền khách đưa < tổng, Then nút Hoàn tất bị vô hiệu, báo "Chưa đủ tiền".
  - UC17-3: Given chọn Chuyển khoản, When Hoàn tất, Then hóa đơn lưu phương thức Transfer, tiền khách đưa = tổng, tiền thừa 0.
  - UC17-4: Given món A tồn 10, When bán 3 và lưu thành công, Then tồn A = 7.
  - UC17-5: Given lưu hóa đơn lỗi (mất mạng/500), When bấm thử lại, Then giỏ còn nguyên; chỉ có tối đa 1 hóa đơn được tạo cho lần bán đó (kiểm tra DB).
  - UC17-6: Given bấm Hoàn tất hai lần nhanh, When kiểm tra DB, Then chỉ 1 hóa đơn.
  - UC17-7: Given giá một món đổi giữa lúc quét và lúc lưu, When Hoàn tất, Then app hiện giá mới để xác nhận; xác nhận thì hóa đơn dùng giá mới.
  - UC17-8: Given hóa đơn đã lưu, When đổi giá sản phẩm, Then hóa đơn cũ không đổi (BR-12).
  - UC17-9: Given tổng và các phép tính, When xem hóa đơn trên web, Then tổng = tổng các thành tiền dòng; không có phần lẻ.
  - UC17-10: Given thanh toán xong, When bấm "Đơn mới", Then giỏ trống, sẵn sàng quét.
  - UC17-11: Given 2 nhân viên bán đồng thời cùng sản phẩm, When cả hai lưu, Then tồn bị trừ đúng tổng cả hai (không mất cập nhật) và số thứ tự hóa đơn không trùng.

#### UC-18 Thêm/sửa sản phẩm trên App (theo quyền)
- Tác nhân: Admin hoặc Staff có `can_manage_products`. Quy tắc dữ liệu giống UC-10, UC-11; khác biệt giao diện: form một cột, chọn danh mục/đơn vị bằng danh sách tìm kiếm, nút "Quét barcode" cạnh ô barcode. Xóa sản phẩm, xóa danh mục/đơn vị chỉ có trên web (Admin) trong MVP; Staff không thấy trường giá nhập.
- Luồng thêm: 1) Menu Sản phẩm > Thêm (+). 2) Điền form. 3) Lưu. 4) Hệ thống sinh `code`; màn thành công có nút "Quét tiếp".
- Luồng sửa: 1) Tìm hoặc quét sản phẩm. 2) Bấm Sửa. 3) Đổi, Lưu.
- TCCN:
  - UC18-1: Given Staff cờ tắt, When mở menu, Then không thấy nút Thêm/Sửa sản phẩm; gọi API thì 403.
  - UC18-2: Given Staff cờ bật, When thêm sản phẩm đủ trường, Then sản phẩm xuất hiện trên web trong vòng 1 lần tải lại, `code` hợp lệ.
  - UC18-3: Given Staff cờ bật, When xem form, Then không có trường giá nhập; sửa sản phẩm không làm mất giá nhập hiện có.
  - UC18-4: Given Admin sửa giá bán trên app, When quét lại sản phẩm đó, Then hiện giá mới.
  - UC18-5: Given Admin tắt cờ quyền của Staff khi Staff đang dùng app, When Staff thao tác kế tiếp, Then bị 403 và giao diện ẩn nút sau khi làm mới quyền.
  - UC18-6: Given barcode trùng hoặc thiếu trường bắt buộc, When lưu, Then báo lỗi như UC10-2, UC10-4.

#### UC-19 Quét mã có sẵn trên bao bì để tạo sản phẩm mới (App, theo quyền)
- Luồng chính: 1) Màn quét thấy mã không có trong hệ thống (UC15-3) > bấm "Tạo sản phẩm mới" (hoặc form Thêm > "Quét barcode"). 2) Form mở với `barcode` điền sẵn, chỉ đọc (sửa được bằng quét lại). 3) Nhập tên, danh mục, đơn vị, giá bán... 4) Lưu. 5) Hệ thống tạo sản phẩm với `code` mới và `barcode` đã quét. 6) Tùy chọn: "Thêm vào giỏ ngay" nếu đang ở chế độ bán.
- Không tra cứu thông tin sản phẩm từ nguồn bên ngoài trong MVP (CH-14).
- TCCN:
  - UC19-1: Given quét EAN-13 chưa có trong hệ thống, When bấm Tạo sản phẩm mới, Then form mở với barcode điền sẵn đúng chuỗi quét.
  - UC19-2: Given lưu hợp lệ, When quét lại đúng mã bao bì đó, Then ra sản phẩm vừa tạo, có `code` SPxxxxxx riêng.
  - UC19-3: Given quét barcode đã gắn cho sản phẩm khác, When vào luồng này, Then không mở form tạo mà mở thông tin sản phẩm hiện có.
  - UC19-4: Given Staff cờ tắt, When quét mã lạ, Then không có nút tạo; chỉ thấy "Không tìm thấy sản phẩm, báo chủ cửa hàng".
  - UC19-5: Given hai nhân viên cùng tạo sản phẩm với một barcode, When cả hai lưu, Then người thứ hai nhận lỗi trùng; DB chỉ có 1 sản phẩm.
  - UC19-6: Given mã quét có ký tự không hợp lệ hoặc dài > 14 ký tự (mã QR lạ như URL), When lưu làm barcode, Then báo "Mã không hợp lệ làm barcode".

#### UC-20 Nhập mã thủ công (Web, App)
- Dùng khi camera hỏng, bị từ chối quyền hoặc mã mờ. Luồng: 1) Màn quét > "Nhập mã". 2) Gõ `code` hoặc barcode. 3) Bấm Tìm (hoặc Enter). 4) Kết quả xử lý như UC-15 (cùng đường vào giỏ/tạo mới).
- TCCN:
  - UC20-1: Given camera bị từ chối quyền, When mở màn quét, Then thấy hướng dẫn cấp quyền và nút "Nhập mã" dùng được ngay.
  - UC20-2: Given nhập `SP000123` hoặc barcode đúng, When Tìm, Then ra như quét camera (và thêm giỏ nếu ở chế độ Bán hàng).
  - UC20-3: Given nhập chuỗi rỗng hoặc chỉ khoảng trắng, When Tìm, Then báo "Vui lòng nhập mã".
  - UC20-4: Given mã không tồn tại, When Tìm, Then "Không tìm thấy sản phẩm".
  - UC20-5: Given có khoảng trắng đầu/cuối hoặc chữ thường, When Tìm, Then vẫn khớp (BR-04).

#### UC-21 Quét mã từ ảnh (App)
- Dùng khi camera trực tiếp không đọc được. Luồng: 1) Màn quét > "Chọn ảnh". 2) Chọn ảnh trong thư viện (hoặc chụp bằng ứng dụng camera hệ thống). 3) App giải mã QR/barcode trong ảnh. 4) Một mã: xử lý như UC-15. Nhiều mã: hiện danh sách để chọn (mặc định chỉ lấy mã đầu tiên nếu một; CH-15).
- TCCN:
  - UC21-1: Given ảnh chứa rõ tem QR, When chọn ảnh, Then ra đúng sản phẩm.
  - UC21-2: Given ảnh chứa barcode EAN-13 rõ, When chọn ảnh, Then ra đúng sản phẩm.
  - UC21-3: Given ảnh không có mã, When chọn ảnh, Then báo "Không đọc được mã trong ảnh", ở lại màn quét.
  - UC21-4: Given ảnh có 2 mã, When chọn ảnh, Then hiện danh sách 2 mã để chọn.
  - UC21-5: Given từ chối quyền truy cập ảnh, When bấm Chọn ảnh, Then báo cách cấp quyền, không crash.

### Nhóm D: Hóa đơn và tồn (Web)

#### UC-22 Xem danh sách, chi tiết hóa đơn; hủy hóa đơn
- Luồng xem: 1) Hóa đơn > bộ lọc ngày, người bán, trạng thái, tìm theo mã. 2) Chọn dòng xem chi tiết. App: Staff xem hóa đơn của mình trong ngày.
- Luồng hủy (Admin): 1) Chi tiết > Hủy hóa đơn. 2) Nhập lý do (bắt buộc). 3) Xác nhận. 4) Trạng thái thành Cancelled, tồn được cộng lại.
- TCCN:
  - UC22-1: Given Admin, When lọc theo ngày/người bán, Then danh sách đúng và có tổng cộng của các hóa đơn Completed.
  - UC22-2: Given Staff trên app, When xem lịch sử, Then chỉ thấy hóa đơn của mình, trong ngày hiện tại (giờ VN).
  - UC22-3: Given hóa đơn Completed, When Admin hủy kèm lý do, Then trạng thái Cancelled, tồn mỗi món tăng đúng số lượng đã bán, hóa đơn không bị xóa.
  - UC22-4: Given hóa đơn đã hủy, When hủy lần nữa, Then bị từ chối.
  - UC22-5: Given thiếu lý do, When xác nhận hủy, Then báo lỗi, không hủy.
  - UC22-6: Given Staff, When gọi API hủy, Then 403.

#### UC-23 Xem và điều chỉnh tồn kho (Web)
- Luồng: 1) Sản phẩm > cột Tồn; lọc "Hết/âm/sắp hết" (ngưỡng mặc định <= 5, CH-16). 2) Chọn "Điều chỉnh tồn" > nhập số tồn mới + lý do. 3) Lưu, ghi lịch sử.
- TCCN:
  - UC23-1: Given Admin, When điều chỉnh tồn A từ 7 lên 10 với lý do, Then tồn = 10, có bản ghi lịch sử (7 -> 10, lý do, người, giờ).
  - UC23-2: Given thiếu lý do hoặc tồn mới không phải số nguyên, When lưu, Then báo lỗi.
  - UC23-3: Given Staff, When gọi API, Then 403.
  - UC23-4: Given tồn âm do bán vượt (BR-18), When lọc "Hết/âm", Then sản phẩm xuất hiện, tô cảnh báo.

Tổng: 23 use case, trong đó 23 thuộc MVP (F19, F21-F27 là Sau MVP, chưa viết use case).

## 6. Yêu cầu phi chức năng tối thiểu (để tester/dev dùng)
- Thao tác quét trả kết quả <= 2 giây trên mạng LAN/4G thông thường; API tra cứu theo mã dùng chỉ mục.
- Mọi thông báo, nhãn, lỗi hiển thị bằng tiếng Việt.
- App Android là mục tiêu chính (emulator `10.0.2.2:5080`); iOS không nằm trong MVP (CH-17).
- Mọi lỗi API trả định dạng thống nhất (mã lỗi + thông điệp) do backend-dev định nghĩa trong docs/04-api-contract.md.

## 7. Dữ liệu mẫu cho test
Danh mục: Đồ uống, Bánh kẹo, Gia vị. Đơn vị: chai, gói, lon, kg. Sản phẩm: SP000001 "Nước suối 500ml" 5.000 đ (chai), SP000002 "Mì gói" 4.500 đ (gói) có barcode `8934563138164`, SP000003 "Nước ngọt lon" 12.000 đ (lon). Admin `admin`, Staff `nv1` (cờ tắt), `nv2` (cờ bật).

## 8. Sau MVP (không làm trong giai đoạn đầu)
Ảnh sản phẩm, phiếu nhập/nhà cung cấp, báo cáo doanh thu/bán chạy/sắp hết, VietQR, in nhiệt Bluetooth, bán theo cân, offline, audit log, quy đổi đơn vị, khuyến mãi/giảm giá, khách hàng/công nợ, nhiều cửa hàng/chi nhánh, lô/hạn dùng, khôi phục mục xóa mềm trên giao diện, in tem từ app.

## 9. Câu hỏi mở
Mỗi câu kèm phương án mặc định đang áp dụng trong tài liệu. Chủ dự án chỉ cần trả lời nếu muốn khác mặc định.

| # | Câu hỏi | Mặc định đang áp dụng | Ảnh hưởng |
|---|---|---|---|
| CH-01 | Một cửa hàng hay nhiều? Có nhiều Admin không? | 1 cửa hàng, 1 Admin, nhiều Staff | DB (thêm `store_id`), phân quyền |
| CH-02 | Phương thức thanh toán? | Tiền mặt + chuyển khoản ghi nhận thủ công | UC-17 |
| CH-03 | Quên mật khẩu Admin: có cấu hình được SMTP/email gửi liên kết không? | Có, gửi liên kết qua email (dev dùng mail giả như MailHog/log ra console) | UC-05, hạ tầng |
| CH-04 | In hóa đơn (máy in nhiệt Bluetooth, hoặc chỉ xem trên màn hình/chia sẻ PDF)? | Không in trong MVP, chỉ hiển thị màn thành công | UC-17, GĐ4 |
| CH-05 | Bán khi tồn không đủ: chặn, cảnh báo cho bán, hay cho bán tự do? | Cảnh báo, vẫn cho bán, tồn có thể âm | BR-18 |
| CH-06 | Bán theo cân (kg, số lượng thập phân)? | Không; số lượng nguyên | BR-27/28/36, kiểu dữ liệu |
| CH-07 | Có VietQR theo tổng tiền? | Không trong MVP | F23 |
| CH-08 | Khổ tem in (50x30 mm cuộn, hay A4 nhiều tem)? Loại máy in tem? | Xem trước dạng lưới, in qua hộp thoại trình duyệt, chọn được 2 khổ: 50x30 mm và A4 lưới 3x8 | UC-13 |
| CH-09 | Giá thay đổi khi giỏ đang mở: dùng giá cũ hay hỏi xác nhận giá mới? | Hỏi xác nhận giá mới | BR-13, UC17-7 |
| CH-10 | Có làm tròn tổng tiền đến 500/1.000 đ không? | Không | BR-29 |
| CH-11 | Nhân viên có phải đổi mật khẩu lần đăng nhập đầu? | Có | UC-06 |
| CH-12 | Tìm theo tên có cần không dấu không? | Có (PostgreSQL `unaccent`) | UC14-4, DB |
| CH-13 | Giỏ hàng lưu cục bộ khi tắt app? Có hỗ trợ nhiều giỏ treo (giữ đơn) không? | Lưu cục bộ, 1 giỏ, không treo đơn | UC-16 |
| CH-14 | Khi quét barcode lạ, có tra tên/ảnh từ nguồn dữ liệu ngoài (API barcode công cộng) không? | Không, nhập tay | UC-19 |
| CH-15 | Ảnh có nhiều mã: chọn tay hay lấy mã đầu? | Hiện danh sách để chọn | UC-21 |
| CH-16 | Ngưỡng "sắp hết hàng"? Ngưỡng riêng từng sản phẩm hay chung? | Chung, <= 5 | UC-23 |
| CH-17 | Có cần bản iOS không? Máy bán hàng cụ thể (điện thoại/máy POS Android, có máy quét Bluetooth không)? | Chỉ Android, quét bằng camera | Phạm vi mobile |
| CH-18 | Staff có được xem hóa đơn của người khác/hóa đơn ngày trước không? | Chỉ của mình, trong ngày | Phân quyền |
| CH-19 | Staff cờ `can_manage_products` có được sửa giá bán không? Hay chỉ Admin sửa giá? | Được sửa (cờ bật = toàn quyền thêm/sửa trừ giá nhập) | Phân quyền |
| CH-20 | Thông tin cửa hàng in trên tem/hóa đơn (tên, địa chỉ, SĐT, logo)? Có cần hóa đơn VAT/hóa đơn điện tử không? | Chỉ tên cửa hàng; không VAT/HĐĐT (đây là phiếu bán hàng nội bộ) | Pháp lý, F24 |
| CH-21 | Ngôn ngữ giao diện: chỉ tiếng Việt? | Chỉ tiếng Việt | UI |
