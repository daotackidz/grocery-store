# Nghiệp vụ – Phần mềm quản lý cửa hàng tạp hóa

Chủ sở hữu: ba. Người đọc: pm, db, designer, dev, tester. Mục "Tiêu chí chấp nhận" (TCCN) là căn cứ test trực tiếp.
Các giả định lấy từ docs/00-ke-hoach.md mục 2; chủ dự án đã trả lời (xem cuối file). Mục 9 ghi trạng thái từng câu hỏi: ĐÃ CHỐT hoặc mặc định đang áp dụng.
Thay đổi lớn so với bản đầu: hệ thống đa cửa hàng, nhiều Admin, dữ liệu tách theo cửa hàng, hỗ trợ cả Android và iOS.

## 1. Tham khảo thị trường (tóm tắt)
Nguồn: bài giới thiệu/so sánh công khai của KiotViet, Sapo, MISA eShop (phần lớn là tài liệu quảng bá của chính hãng, chỉ dùng để tham khảo phạm vi).
- Điểm chung: bán hàng tại quầy (POS) với máy quét mã vạch, quản lý hàng hóa/danh mục/đơn vị tính, tồn kho, in tem mã vạch, tự sinh mã hàng khi chưa có mã, hóa đơn, báo cáo doanh thu, phân quyền nhân viên.
- Thường có thêm: bán khi mất mạng (KiotViet), nhập hàng/nhà cung cấp, lô/hạn dùng, in hóa đơn nhiệt, ngăn kéo tiền, kênh online/Shopee (Sapo), đồng bộ kế toán (MISA), công nợ, khuyến mãi, khách hàng thân thiết.
- Kết luận cho MVP: giữ lõi "hàng hóa + mã + POS + hóa đơn + phân quyền". Cắt: online đa kênh, kế toán, công nợ, khuyến mãi, lô/hạn dùng, báo cáo gộp nhiều cửa hàng, máy in nhiệt, bán offline. (Nhiều cửa hàng độc lập nằm trong MVP, xem mục 2.)

## 2. Tác nhân và phân quyền
| Tác nhân | Mô tả |
|---|---|
| SuperAdmin (Admin tổng) | Chủ hệ thống. Tài khoản đầu tiên tự đăng ký chính là SuperAdmin. Duy nhất được tạo/sửa/ngưng cửa hàng và tạo/gán/gỡ Admin. Có thể có nhiều SuperAdmin (do SuperAdmin khác tạo). Có đủ quyền Admin ở các cửa hàng mà mình được gán; không tự động thấy dữ liệu nghiệp vụ của cửa hàng không được gán (CH-27). |
| Admin | Quản lý cửa hàng. Do SuperAdmin tạo và gán; một Admin quản lý một hoặc nhiều cửa hàng. Toàn quyền nghiệp vụ trong các cửa hàng được gán, kể cả tạo/khóa nhân viên, chuyển nhân viên giữa các cửa hàng mình quản lý. Không tạo được cửa hàng hay Admin khác. |
| Staff | Nhân viên bán hàng do Admin tạo, tại một thời điểm chỉ thuộc đúng 1 cửa hàng (Admin có thể chuyển sang cửa hàng khác mà Admin đó quản lý, UC-26). Dùng chủ yếu trên app. |
| Hệ thống | Sinh mã, trừ tồn, ghi nhật ký. |

Mô hình cửa hàng:
- Hệ thống có nhiều cửa hàng (`store`). Mọi dữ liệu nghiệp vụ (sản phẩm, danh mục, đơn vị tính, giá, tồn, mã sản phẩm, hóa đơn, nhân viên) thuộc đúng một cửa hàng và tách biệt hoàn toàn; không cửa hàng nào thấy hoặc dùng dữ liệu của cửa hàng khác.
- Mỗi cửa hàng có `store_code` (mã cửa hàng) ngắn, duy nhất toàn hệ thống, dùng trong nội dung QR (BR-02).
- Admin/SuperAdmin có danh sách cửa hàng được gán. Mọi thao tác nghiệp vụ diễn ra trong "cửa hàng đang chọn" (UC-24); API kiểm tra người dùng có thuộc cửa hàng đó, Staff chỉ làm việc trong cửa hàng của mình.
- Người dùng (mọi vai trò) có tên đăng nhập duy nhất toàn hệ thống. Email bắt buộc và duy nhất toàn hệ thống với Admin/SuperAdmin; Staff không cần email.

Cờ quyền riêng của Staff: `can_manage_products` (mặc định tắt, Admin bật/tắt từng nhân viên). Cờ bật cho phép thêm/sửa sản phẩm kể cả giá bán, không thấy/sửa giá nhập. Sản phẩm do Staff tạo ở trạng thái "Chờ duyệt" cho đến khi Admin duyệt (BR-58..BR-63, UC-29); bán được ngay.

Các hàng nghiệp vụ bên dưới (từ "Xem sản phẩm" trở đi): cột SuperAdmin giống cột Admin, áp dụng trong cửa hàng được gán và đang chọn.

| Chức năng | SuperAdmin | Admin | Staff (cờ tắt) | Staff (cờ bật) |
|---|---|---|---|---|
| Đăng nhập app | Có | Có | Có | Có |
| Đăng nhập web quản trị | Có | Có | Không | Không |
| Đổi mật khẩu của mình | Có | Có | Có | Có |
| Tạo/sửa/ngưng cửa hàng, đặt `store_code` | Có | Không | Không | Không |
| Tạo Admin/SuperAdmin, gán/gỡ Admin vào cửa hàng | Có | Không | Không | Không |
| Xem danh sách mọi cửa hàng/Admin | Có | Chỉ cửa hàng được gán | Không | Không |
| Chọn/đổi cửa hàng đang làm việc | Có (cửa hàng được gán) | Có (cửa hàng được gán) | Không (cố định 1 cửa hàng) | Không |
| Tạo/khóa/đặt lại mật khẩu nhân viên, bật cờ quyền | Có (cửa hàng đang chọn) | Có (cửa hàng đang chọn) | Không | Không |
| Chuyển nhân viên sang cửa hàng khác | Có (giữa cửa hàng mình được gán) | Có (giữa cửa hàng mình quản lý) | Không | Không |
| Truy cập dữ liệu cửa hàng khác | Chỉ cửa hàng được gán | Chỉ cửa hàng được gán | Không | Không |
| Xem sản phẩm, quét tra cứu giá | Có | Có | Có | Có |
| Xem giá nhập | Có | Có | Không | Không |
| Thêm/sửa sản phẩm, danh mục, đơn vị tính | Có (SP tạo xong là "Đã duyệt") | Có (SP tạo xong là "Đã duyệt") | Không | Có (không thấy/sửa giá nhập; SP mới tạo ở trạng thái "Chờ duyệt") |
| Duyệt/từ chối sản phẩm chờ duyệt (UC-29) | Có | Có | Không | Không |
| Xem trạng thái duyệt và lý do từ chối SP do mình tạo | Có | Có | Không | Có |
| Thêm/thay/xóa ảnh sản phẩm (UC-31) | Có | Có | Không | Có |
| Cấu hình mã cân của cửa hàng, gán mã hàng cân cho SP (UC-32) | Có | Có | Không | Không (xem, không sửa) |
| Tải danh mục để tra giá offline (UC-30) | Có | Có | Có | Có |
| Xóa (mềm) sản phẩm, danh mục, đơn vị | Có | Có | Không | Không |
| Sinh/in tem QR (chỉ SP không barcode, BR-06a) | Có | Có | Không | Có |
| Bán hàng, thanh toán, lưu hóa đơn | Có | Có | Có | Có |
| Xem hóa đơn | Tất cả (cửa hàng đang chọn) | Tất cả (cửa hàng đang chọn) | Chỉ của mình, trong ngày | Chỉ của mình, trong ngày |
| Hủy hóa đơn | Có | Có | Không | Không |
| Điều chỉnh tồn kho | Có | Có | Không | Không |
| Xem sổ tồn (lịch sử tồn) | Có | Có | Không | Không |
| Xem nhật ký thao tác | Có (cửa hàng đang chọn + sự kiện bảo mật/hệ thống toàn hệ thống, BR-52) | Có (cửa hàng đang chọn) | Không | Không |
| Báo cáo (Sau MVP) | Có | Có | Không | Không |

Quyền kiểm tra ở API (không chỉ ẩn nút trên giao diện). Sai quyền hoặc truy cập cửa hàng không thuộc mình trả 403; truy cập bản ghi của cửa hàng khác trả 404 (không lộ sự tồn tại).

## 3. Danh sách chức năng
| Mã | Chức năng | Web | App | Phạm vi |
|---|---|---|---|---|
| F01 | Đăng ký SuperAdmin lần đầu (kèm tạo cửa hàng đầu tiên) | X | | MVP |
| F02 | Đăng nhập / đăng xuất / giữ phiên; chọn cửa hàng khi đăng nhập | X | X | MVP |
| F28 | Quản lý cửa hàng và Admin (chỉ SuperAdmin): tạo, sửa, ngưng cửa hàng; tạo/gán/gỡ Admin | X | | MVP |
| F29 | Chọn/đổi cửa hàng đang làm việc | X | X | MVP |
| F30 | Chuyển nhân viên sang cửa hàng khác | X | | MVP |
| F03 | Đổi mật khẩu | X | X | MVP |
| F04 | Quên mật khẩu (Admin) qua email | X | | MVP (CH-03 đã chốt) |
| F05 | Quản lý nhân viên: tạo, khóa/mở, đặt lại mật khẩu, bật cờ quyền | X | | MVP |
| F06 | Danh mục sản phẩm CRUD (xóa mềm) | X | X (theo quyền) | MVP |
| F07 | Đơn vị tính CRUD (xóa mềm) | X | X (theo quyền) | MVP |
| F08 | Sản phẩm CRUD (xóa mềm), tìm theo tên/mã, lọc danh mục | X | X (theo quyền) | MVP |
| F09 | Sinh mã QR, in tem (một và hàng loạt) chỉ cho sản phẩm không có barcode | X | | MVP |
| F10 | In/chia sẻ tem từ app | | X | Sau MVP |
| F11 | Tra cứu theo mã QR/barcode | X (ô nhập, máy quét USB gõ phím) | X | MVP |
| F12 | Quét liên tục bằng camera, rung + âm báo | | X | MVP |
| F13 | Nhập mã thủ công | X | X | MVP |
| F14 | Quét mã từ ảnh tải lên (thư viện/tệp) | | X | MVP |
| F32 | Giải mã tem cân ký (EAN-13 tiền tố 2x): tách mã hàng cân + thành tiền; cấu hình mã cân theo cửa hàng | X (cấu hình) | X (quét) | MVP (vòng 8) |
| F33 | Duyệt/từ chối sản phẩm do Staff tạo | X (Admin) | X (Staff xem trạng thái) | MVP (vòng 8) |
| F34 | Tra giá offline (danh mục chỉ đọc lưu trên máy, đồng bộ gia tăng) | | X | MVP (vòng 8) |
| F35 | Dán mã từ bộ nhớ tạm ở màn quét | | X | MVP (vòng 8) |
| F15 | Giỏ hàng: thêm, sửa số lượng, xóa món, tổng tiền | | X | MVP |
| F16 | Thanh toán tiền mặt/chuyển khoản, tiền thừa, lưu hóa đơn | | X | MVP |
| F17 | Quét barcode bao bì để tạo sản phẩm mới | | X (theo quyền) | MVP |
| F18 | Danh sách/chi tiết hóa đơn; hủy hóa đơn | X (Admin) | X (xem của mình trong ngày) | MVP |
| F19 | Ảnh sản phẩm (1 ảnh/SP; chụp hoặc chọn từ app) | X | X | MVP (vòng 8) |
| F20 | Tồn kho: xem tồn, điều chỉnh thủ công (có lý do) | X | Xem | MVP |
| F31 | Sổ tồn: lịch sử mọi biến động tồn (bán, hủy hóa đơn, điều chỉnh, tồn ban đầu), lọc và xem theo sản phẩm | X (Admin) | | MVP |
| F21 | Nhập hàng (phiếu nhập), nhà cung cấp | X | | Sau MVP |
| F22 | Báo cáo doanh thu ngày/tháng, bán chạy, sắp hết | X | | Sau MVP |
| F23 | Hiển thị VietQR chuyển khoản theo tổng tiền | | X | Sau MVP |
| F24 | In hóa đơn nhiệt Bluetooth | | X | Sau MVP |
| F25 | Bán theo cân với số lượng thập phân (nhập/ghi khối lượng, đơn giá/kg); mã cân dạng khối lượng | | X | Sau MVP (MVP chỉ bán theo thành tiền in trên tem cân, F32) |
| F26 | Bán/tạo/sửa sản phẩm khi mất mạng, đồng bộ hàng đợi lại (MVP chỉ có tra giá offline, F34) | | X | Sau MVP |
| F27 | Nhật ký thao tác (audit log): tự ghi mọi thao tác ghi dữ liệu và mọi thao tác lỗi/bị từ chối; màn xem và lọc | X (Admin, SuperAdmin) | | MVP |

Ghi chú: MVP chỉ gồm F20 (tồn + điều chỉnh) để bán trừ tồn đúng; nhập hàng (F21) và báo cáo (F22) là Sau MVP. pm cần điều chỉnh GĐ5 trong docs/00-ke-hoach.md cho khớp.

## 4. Quy tắc nghiệp vụ
### 4.1 Mã sản phẩm và nội dung QR
- BR-01: Mỗi sản phẩm có `code` (mã nội bộ) duy nhất trong phạm vi một cửa hàng, định dạng `SP` + 6 chữ số, ví dụ `SP000123`. Hệ thống tự sinh tăng dần riêng cho từng cửa hàng (mỗi cửa hàng bắt đầu từ `SP000001`); không cho sửa sau khi tạo. Hai cửa hàng có thể cùng có `SP000001` cho hai sản phẩm khác nhau.
- BR-01a: Vì `code` chỉ duy nhất theo cửa hàng, nội dung QR phải kèm mã cửa hàng (BR-02) để phân biệt tem giữa các cửa hàng (CH-22 đã chốt).
- BR-02: Nội dung mã QR là văn bản thuần dạng `<store_code>:<code>`, không URL/JSON, không khoảng trắng. Ví dụ `TH01:SP000123`. `store_code` gồm 2-10 ký tự A-Z/0-9, duy nhất toàn hệ thống, do SuperAdmin đặt khi tạo cửa hàng và không sửa được sau đó (vì tem đã in). Barcode bao bì (BR-03) không chứa dấu `:`.
- BR-02a: Khi quét/nhập chuỗi có dấu `:`: tách `store_code` và `code`. Nếu `store_code` khác cửa hàng đang chọn thì báo lỗi "Tem này thuộc cửa hàng khác (TH02)", không tra cứu, không thêm giỏ. Nếu khớp thì tra `code` trong cửa hàng đang chọn. Chuỗi không có `:` (barcode bao bì, hoặc `code` gõ tay như `SP000123`) được tra theo BR-04 trong cửa hàng đang chọn.
- BR-03: Sản phẩm có thể có thêm `barcode` (EAN-13, EAN-8, UPC-A hoặc mã bất kỳ 6-14 ký tự chữ-số do nhà sản xuất in), tùy chọn, duy nhất trong cửa hàng (cùng barcode có thể xuất hiện ở cửa hàng khác).
- BR-04: Tra cứu (chỉ trong cửa hàng đang chọn), chuẩn hóa chuỗi quét (bỏ khoảng trắng đầu/cuối) rồi theo thứ tự: (1) so khớp `barcode`; (2) nếu không thấy và chuỗi có dạng `<store_code>:<code>` (nội dung tem cửa hàng) thì xử lý theo BR-02a rồi so `code`; (3) chuỗi không có `:` mà không khớp barcode thì so `code` (gõ tay, không phân biệt hoa/thường). Chỉ tìm sản phẩm chưa xóa mềm.
- BR-04a: Sản phẩm không có barcode và chưa in tem vẫn bán được: nhân viên tìm theo tên (không dấu, chứa chuỗi) hoặc nhập `code` ở màn "Nhập mã" trên app (UC-20), rồi thêm vào giỏ như UC-15.
- BR-04b (vòng 7): Chuẩn hóa barcode số: mã 12 số (UPC-A) và 13 số bắt đầu bằng `0` coi là cùng một mã (thử cả hai dạng khi so khớp; khi lưu giữ nguyên chuỗi quét). Tránh lỗi "quét ra không thấy" do thiết bị/thư viện trả 12 hay 13 số.
- BR-04c (vòng 8, thay vòng 7): Barcode cân ký (EAN-13 tiền tố `2x`) được giải mã theo BR-53..BR-57 khi cửa hàng bật mã cân; barcode khớp trực tiếp (BR-04 bước 1) luôn được thử trước. Cửa hàng chưa bật thì coi như barcode thường. Bán theo cân với số lượng thập phân vẫn là Sau MVP (CH-06).
- BR-04d (vòng 8): Sản phẩm `Rejected` (BR-61) không xuất hiện trong tra cứu (như xóa mềm); sản phẩm `Pending` (BR-58) tra cứu và bán bình thường, kèm nhãn "Chờ duyệt".
- BR-05: Mã quét có chuỗi không khớp định dạng nào hoặc không tìm thấy: báo "Không tìm thấy sản phẩm" kèm (nếu có quyền) hai nút: "Tạo sản phẩm mới" (mã quét điền sẵn vào `barcode`) và "Gắn vào sản phẩm có sẵn" (BR-05a).
- BR-05a (vòng 7): "Gắn vào sản phẩm có sẵn": nhân viên tìm sản phẩm theo tên rồi gán mã vừa quét làm `barcode` của sản phẩm đó. Chỉ áp cho sản phẩm hiện chưa có barcode (hàng đã tự tạo/in tem trước, hoặc trùng tên với hàng mới). Sản phẩm đã có barcode thì không cho ghi đè qua luồng này (đổi barcode làm bằng Sửa, UC-11). Mỗi sản phẩm một barcode trong MVP (CH-32).
- BR-05b (vòng 7; vòng 8: tạo/sửa vẫn cần mạng, chỉ tra giá có offline, BR-64): Mất mạng khi đang tạo/sửa sản phẩm: form giữ nguyên dữ liệu đã nhập, báo lỗi và cho "Thử lại"; không mất dữ liệu, không tạo hai bản ghi khi thử lại (gửi kèm `client_request_id` như BR-35 cho thao tác tạo sản phẩm).
- BR-06: Tem in ra gồm QR (nội dung theo BR-02), tên sản phẩm, giá bán, mã `code`. Mặc định A7/tem 50x30 mm, chỉnh sau (CH-08).
- BR-06a (vòng 6): Chỉ in tem cho sản phẩm KHÔNG có `barcode` (hàng lẻ, tự đóng gói). Sản phẩm có barcode: giao diện không hiện nút "In tem" và không cho chọn trong in hàng loạt; API in tem từ chối (HTTP 422, "Sản phẩm đã có mã vạch, không cần in tem"). Ở danh sách chọn in hàng loạt (W08), dòng có barcode vẫn hiện nhưng ô tích bị vô hiệu hóa kèm tooltip "Sản phẩm đã có mã vạch, không cần in tem". Nếu sau này sản phẩm được gắn barcode thì nút In tem biến mất; tem đã in trước đó vẫn quét ra sản phẩm (BR-04 bước 2).
- BR-06c (vòng 8): Sản phẩm `Pending` chưa được in tem (UI ẩn nút, API 422 "Sản phẩm chưa được duyệt"); in được sau khi duyệt. Sản phẩm có `scale_code` (hàng cân) không in tem cửa hàng (dùng tem của cân).
- BR-06b: Sau khi lưu sản phẩm mới không barcode, màn kết quả hiện thẻ QR xem trước và nút "In tem"; có barcode thì chỉ hiện thông tin sản phẩm, không có thẻ QR/nút In tem.

### 4.2 Mã trùng
- BR-07: `code` và `barcode` chỉ phải duy nhất trong các sản phẩm CHƯA xóa mềm của cùng cửa hàng. Trùng với sản phẩm chưa xóa bị từ chối: "Mã vạch đã được dùng cho sản phẩm X". Sản phẩm đã xóa mềm không chiếm mã: được tạo sản phẩm mới trùng barcode với sản phẩm đã xóa (vòng 3 đã chốt). `code` do hệ thống sinh tăng dần và không tái sử dụng, nên không bao giờ trùng thực tế.
- BR-07a: Sản phẩm đã xóa mềm mà barcode đã bị sản phẩm khác dùng thì không khôi phục được (báo "Mã vạch đã được dùng cho sản phẩm X"); khôi phục chỉ được khi không có sản phẩm chưa xóa nào trùng barcode.
- BR-08: Tên sản phẩm không bắt buộc duy nhất, nhưng cảnh báo (không chặn) khi trùng tên + đơn vị. Cảnh báo nêu rõ sản phẩm đã có (tên, giá, có/không barcode) và có nút "Vẫn tạo mới"; nếu sản phẩm trùng chưa có barcode và đang tạo từ mã quét thì gợi ý thêm "Gắn mã này vào sản phẩm đó" (BR-05a). So tên không phân biệt hoa/thường, không dấu, bỏ khoảng trắng thừa.
- BR-09: Tên danh mục duy nhất (không phân biệt hoa/thường) trong các danh mục chưa xóa của cùng cửa hàng; tên đơn vị tính tương tự. Tên đăng nhập (`username`) duy nhất toàn hệ thống, không phân biệt hoa/thường. Tên cửa hàng (do SuperAdmin tạo) trùng với cửa hàng khác thì cảnh báo, không chặn; `store_code` thì bắt buộc duy nhất (BR-02).
- BR-10: Khi hai người cùng tạo sản phẩm trùng barcode trong một cửa hàng, ràng buộc unique (store_id, barcode) chỉ áp cho bản ghi chưa xóa mềm ở DB là chốt cuối; API trả lỗi trùng như BR-07, không tạo bản ghi thứ hai.

### 4.3 Giá
- BR-11: Giá và tồn là riêng từng cửa hàng; cùng một mặt hàng ở hai cửa hàng là hai bản ghi sản phẩm độc lập (không đồng bộ giá/tồn giữa cửa hàng, sao chép sản phẩm sang cửa hàng khác là Sau MVP). `sale_price` (giá bán) bắt buộc, số nguyên VND >= 0. `cost_price` (giá nhập) tùy chọn, >= 0. Cho phép giá bán < giá nhập nhưng cảnh báo.
- BR-12: Hóa đơn lưu bản chụp (snapshot) tên, giá bán, đơn vị tại thời điểm bán. Đổi giá sau đó không ảnh hưởng hóa đơn cũ.
- BR-13: Giá bán áp dụng theo giá hiện tại của sản phẩm lúc thêm vào giỏ. Nếu giá đổi khi giỏ đang mở, giỏ giữ giá cũ cho đến khi lưu; API khi lưu hóa đơn dùng giá do server kiểm tra lại: nếu lệch, trả lỗi kèm giá mới để app hỏi xác nhận (mặc định, CH-09).
- BR-14: Giá nhập chỉ Admin (và API tương ứng) thấy; Staff không nhận trường này trong phản hồi.
- BR-15: Mỗi sản phẩm một đơn vị tính (ví dụ: gói, chai, kg). Quy đổi đơn vị (thùng/lốc) là Sau MVP.

### 4.4 Tồn kho khi bán
- BR-16: Mỗi sản phẩm có `stock_qty` số nguyên (MVP). Có cờ `track_stock` (mặc định TẮT khi thêm sản phẩm, đổi 2026-12-01; dữ liệu cũ đã chuyển sang tắt, người dùng tự bật cho sản phẩm cần theo dõi).
- BR-16a: Đổi cờ `track_stock` khi tồn khác 0 phải kèm một dòng sổ tồn loại `Adjust` để giữ BR-20a (tồn = tổng thay đổi trong sổ): tắt theo dõi thì hệ thống ghi dòng `Adjust` đưa tồn về 0 (lý do "Tắt theo dõi tồn", hiển thị cảnh báo trước khi lưu); bật lại thì người dùng nhập tồn hiện có, nếu > 0 ghi dòng `Adjust` tương ứng (lý do "Bật theo dõi tồn"). Khi tồn đang 0 thì không cần dòng sổ.
- BR-17: Lưu hóa đơn thành công thì trừ tồn các món `track_stock` trong cùng một giao dịch. Lưu lỗi thì không trừ.
- BR-18: Tồn không đủ: app cảnh báo "Tồn còn N" nhưng vẫn cho bán, tồn có thể âm (mặc định, CH-05). Báo cáo/tồn hiển thị màu cảnh báo khi <= 0.
- BR-19: Hủy hóa đơn (Admin, bắt buộc nhập lý do) cộng trả tồn và đổi trạng thái `Cancelled`; không xóa bản ghi. Hóa đơn đã hủy không tính vào doanh thu.
- BR-20: Sổ tồn (stock ledger): MỌI biến động của `stock_qty` đều ghi một dòng trong cùng giao dịch với thay đổi tồn. Dòng gồm: sản phẩm, loại (`Initial` tồn ban đầu khi tạo sản phẩm > 0, `Sale` bán, `SaleCancel` hủy hóa đơn, `Adjust` điều chỉnh thủ công), số thay đổi (có dấu, +/-), tồn trước, tồn sau, tham chiếu (mã hóa đơn hoặc lý do), người thực hiện, thời điểm. Loại mới (ví dụ nhập hàng) thêm sau.
- BR-20a: Sổ tồn chỉ thêm, không sửa/xóa qua ứng dụng; sửa sai bằng dòng điều chỉnh mới. Tồn hiện tại luôn bằng tổng số thay đổi của sản phẩm trong sổ (tester đối chiếu). Sản phẩm `track_stock` tắt thì không ghi sổ. Sổ giữ nguyên khi sản phẩm bị xóa mềm.
- BR-20b: Bán nhiều dòng cùng một sản phẩm trong một hóa đơn thì gộp thành một dòng sổ; hủy hóa đơn ghi dòng `SaleCancel` đối ứng cho từng sản phẩm.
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
- BR-32: Mã hóa đơn `HD` + `yyyyMMdd` + `-` + số thứ tự trong ngày tối thiểu 4 chữ số (giờ Việt Nam), ví dụ `HD20261123-0007`. Vượt 9999 hóa đơn/ngày thì số tự dài thêm (`HD20261123-10000`), không chặn bán. Số thứ tự đếm riêng từng cửa hàng; mã duy nhất trong cửa hàng.
- BR-33: Hóa đơn gồm: người bán, thời điểm, các dòng (sản phẩm snapshot, số lượng, đơn giá, thành tiền), tổng, phương thức (Cash/Transfer), tiền khách đưa, tiền thừa, trạng thái (Completed/Cancelled), ghi chú. Hóa đơn phải có >= 1 dòng.
- BR-34: Hóa đơn đã lưu không sửa. Sai thì hủy rồi bán lại.
- BR-35: Lưu hóa đơn idempotent: app gửi `client_request_id` (UUID); gửi lại cùng mã không tạo hóa đơn thứ hai (tránh bấm đúp/mạng chập chờn).
- BR-36: Số lượng mỗi dòng là số nguyên 1..9999.

### 4.8 Tài khoản
- BR-37: Đăng ký công khai chỉ mở khi hệ thống chưa có tài khoản nào (tạo SuperAdmin + cửa hàng đầu tiên). Sau đó endpoint đăng ký đóng (trả 403/404); Admin/SuperAdmin mới chỉ do SuperAdmin tạo (UC-25).
- BR-38: Mật khẩu >= 8 ký tự, gồm chữ và số; lưu băm (không lưu bản rõ). Sai mật khẩu 5 lần liên tiếp khóa tạm 15 phút.
- BR-39: Phiên: access token ngắn hạn + refresh token; app giữ phiên đến khi đăng xuất hoặc refresh hết hạn (30 ngày). Một tài khoản được đăng nhập đồng thời trên nhiều thiết bị (web và app): đăng nhập mới không đăng xuất phiên cũ, mỗi thiết bị có refresh token riêng (chốt 2026-12-01). Đăng xuất chỉ thu hồi refresh token của thiết bị đó. Tài khoản bị khóa hoặc đổi mật khẩu: thu hồi toàn bộ refresh token.
- BR-39a (2026-12-01): App có thanh điều hướng dưới theo thứ tự Sản phẩm, Bán hàng, Hóa đơn, Tài khoản; mở app, đăng nhập, đổi cửa hàng thì vào tab Sản phẩm (riêng mở app khi mất mạng vẫn vào màn Quét, BR-64). Màn Quét ở tab Bán hàng có 2 chế độ Tra giá | Bán hàng, mặc định Tra giá; thanh giỏ chỉ hiện ở chế độ Bán hàng.
- BR-40: Mỗi cửa hàng phải luôn còn ít nhất 1 Admin hoạt động: không cho khóa/gỡ Admin cuối cùng của một cửa hàng, và Admin không tự khóa mình nếu là Admin cuối.
- BR-41: Một Admin có thể thuộc nhiều cửa hàng. Sau đăng nhập: thuộc đúng 1 cửa hàng thì vào thẳng; thuộc nhiều thì bắt buộc chọn cửa hàng trước khi thao tác. Staff vào thẳng cửa hàng của mình.
- BR-42: Token phiên mang cửa hàng đang chọn (`store_id`); đổi cửa hàng cấp lại token. Mọi truy vấn API lọc theo `store_id` của token, không nhận `store_id` tùy ý từ client cho dữ liệu nghiệp vụ.
- BR-43: Giỏ hàng trên app gắn với cửa hàng; đổi cửa hàng khi giỏ còn món phải hỏi xác nhận và xóa giỏ (Admin dùng app).
- BR-44: Cửa hàng bị ngưng hoạt động (không xóa): Staff của cửa hàng đó không đăng nhập được, không bán; dữ liệu và hóa đơn giữ nguyên; Admin vẫn xem được.
- BR-45: Admin chuyển Staff sang cửa hàng khác với điều kiện Admin quản lý cả cửa hàng nguồn và đích (UC-26). Sau chuyển: Staff thuộc cửa hàng mới, giữ tên đăng nhập và mật khẩu, thu hồi toàn bộ phiên, cờ `can_manage_products` đặt lại về tắt. Hóa đơn cũ vẫn thuộc cửa hàng cũ và vẫn ghi tên Staff đó.
- BR-47: Nhật ký thao tác (audit log) tự động ghi, người dùng không phải làm gì. Mỗi bản ghi gồm: thời điểm, người dùng (hoặc tên đăng nhập đã gõ khi chưa xác thực), vai trò, cửa hàng (nếu có), nguồn (Web/App), địa chỉ IP, hành động (mã + mô tả tiếng Việt), đối tượng (loại + mã/ID), kết quả (`Success`/`Failure`), mức (`Info`/`Warning`/`Error`), mã lỗi và thông điệp nếu thất bại, chi tiết thay đổi (giá trị trước/sau của các trường đổi) cho thao tác sửa.
- BR-48: Thao tác THÀNH CÔNG phải ghi: đăng nhập, đăng xuất, đổi/đặt lại/quên mật khẩu, tạo/khóa/mở khóa/chuyển nhân viên, bật tắt cờ quyền, tạo/sửa/ngưng cửa hàng, gán/gỡ Admin, thêm/sửa/xóa mềm/khôi phục sản phẩm-danh mục-đơn vị, in tem, lưu hóa đơn, hủy hóa đơn, điều chỉnh tồn, đổi cửa hàng đang chọn. Thao tác chỉ đọc thông thường (xem danh sách, quét tra cứu thành công) không ghi.
- BR-49: Thao tác THẤT BẠI/BẤT THƯỜNG phải ghi (mức Warning hoặc Error): đăng nhập sai (kể cả tên đăng nhập không tồn tại) và bị khóa tạm (chưa xác định cửa hàng nên ghi cấp hệ thống, BR-52); đăng nhập tài khoản bị khóa; token sai/hết hạn bị từ chối (401); thiếu quyền (403); truy cập chéo cửa hàng (403/404 theo BR-42); lỗi dữ liệu nhập (validation) và lỗi nghiệp vụ (mã trùng, tồn/giá lệch, xóa danh mục đang dùng, hủy hóa đơn đã hủy, ...); lỗi hệ thống (500); tra cứu mã không thấy KHÔNG ghi (mặc định CH-29).
- BR-50: Không ghi vào nhật ký: mật khẩu (kể cả băm), token, liên kết đặt lại mật khẩu. Giá nhập chỉ nằm trong chi tiết bản ghi mà Staff không có quyền xem.
- BR-51: Nhật ký chỉ thêm, không sửa/xóa qua ứng dụng; giữ tối thiểu 12 tháng (CH-30). Việc ghi nhật ký lỗi không được làm hỏng thao tác chính (thao tác chính vẫn thành công/thất bại như bình thường); nếu không ghi được nhật ký thì ghi vào log máy chủ.
- BR-52: Quyền xem: Staff không xem. Admin xem nhật ký của cửa hàng đang chọn (bản ghi có `store_id` đó). SuperAdmin xem như Admin cho cửa hàng được gán, cộng thêm nhật ký cấp hệ thống (không gắn cửa hàng: MỌI lần đăng nhập sai/bị khóa vì chưa chọn cửa hàng nên chưa xác định cửa hàng, kể cả của tài khoản có thật; thao tác quản trị cửa hàng/Admin). Admin thường không xem được các bản ghi đăng nhập sai và mọi sự kiện bảo mật/lỗi hệ thống (mức Warning/Error loại Bảo mật hoặc Hệ thống) của toàn hệ thống, không kèm nội dung nghiệp vụ chi tiết của cửa hàng không được gán.
- BR-46: Hệ thống phải luôn còn ít nhất 1 SuperAdmin hoạt động; không khóa/hạ quyền SuperAdmin cuối cùng. Admin/SuperAdmin có email bắt buộc, duy nhất toàn hệ thống (không phân biệt hoa/thường).

### 4.9 Mã cân, duyệt sản phẩm, tra giá offline, ảnh (vòng 8)
Mã cân (CH-33):
- BR-53: Định dạng tem cân (EAN-13, 13 chữ số): vị trí 1-2 tiền tố `2x` (cấu hình, mặc định `20`; chấp nhận `20`..`29`); vị trí 3-7 = mã hàng cân 5 chữ số (`scale_code`); vị trí 8-12 = giá trị 5 chữ số; vị trí 13 = chữ số kiểm tra EAN-13 (sai thì "Mã cân không hợp lệ"). MVP chỉ hỗ trợ giá trị là THÀNH TIỀN: thành tiền = giá trị x `scale_price_unit` (1, 10 hoặc 100 đ, mặc định 1; vì 5 chữ số chỉ tới 99.999). Chế độ giá trị là khối lượng (gram) là Sau MVP (F25).
- BR-54: Thứ tự tra khi chuỗi là 13 chữ số bắt đầu bằng tiền tố đã cấu hình và cửa hàng đã bật mã cân: (1) khớp barcode trực tiếp (BR-04 bước 1) nếu có; (2) không khớp thì giải mã, tìm sản phẩm chưa xóa, không `Rejected`, có `scale_code` đó trong cửa hàng đang chọn; không thấy thì "Không tìm thấy hàng cân mã NNNNN".
- BR-55: Dòng giỏ từ tem cân: số lượng cố định 1, đơn giá = thành tiền trên tem, thành tiền = đơn giá; mỗi lần quét một tem là một dòng riêng (không cộng dồn, vì mỗi gói một giá), xóa được từng dòng, không sửa số lượng. Giá trị 0 thì từ chối "Tem cân có giá 0". Hóa đơn lưu snapshot tên, đơn giá = thành tiền tem, đánh dấu `is_scale_item` để hiện "Hàng cân". Không kiểm tra giá bán sản phẩm (BR-13 không áp dụng cho dòng hàng cân).
- BR-56: Sản phẩm hàng cân: có `scale_code` (5 chữ số, duy nhất trong sản phẩm chưa xóa của cửa hàng, không sửa tùy tiện: đổi được nhưng ghi nhật ký); `track_stock` bắt buộc tắt (tồn nguyên không biểu diễn được kg, không ghi sổ tồn); `sale_price` là giá tham khảo/kg chỉ để hiển thị. Tìm theo tên ra sản phẩm hàng cân nhưng nút "Thêm vào giỏ" bị vô hiệu kèm "Quét tem cân"; chỉ bán qua tem cân.
- BR-57: Cấu hình mã cân theo cửa hàng (`scale_enabled` mặc định tắt, `scale_prefix`, `scale_price_unit`) do Admin/SuperAdmin đặt ở Web > Cài đặt cửa hàng (UC-32); đổi cấu hình ghi nhật ký; không ảnh hưởng hóa đơn cũ.
Duyệt sản phẩm (CH-34):
- BR-58: Sản phẩm có `approval_status`: `Approved` (mặc định), `Pending`, `Rejected`. Sản phẩm do Admin/SuperAdmin tạo là `Approved`; do Staff (cờ `can_manage_products`) tạo, ở bất kỳ màn nào trên app (UC-18, UC-19), là `Pending`. Dữ liệu có sẵn trước vòng 8 coi là `Approved`.
- BR-59: `Pending` bán được ngay (quét, tìm, giỏ, hóa đơn, tồn bình thường) để không chặn quầy; mọi người trong cửa hàng thấy sản phẩm kèm nhãn "Chờ duyệt" (web, app, thẻ quét, kết quả tìm). Admin thấy bộ lọc "Chờ duyệt" ở danh sách sản phẩm và số lượng chờ duyệt ở Tổng quan; Staff thấy mục "Tôi đã tạo" (trạng thái + lý do từ chối). Không đẩy thông báo.
- BR-60: Sửa sản phẩm: sản phẩm `Pending` sửa như thường (Admin/Staff cờ bật); sản phẩm `Approved` Staff cờ bật vẫn sửa giá bán tức thì như CH-19 (không cần duyệt lại; nhật ký ghi, xem CH-38). Staff không thấy giá nhập; Admin nhập giá nhập khi duyệt.
- BR-61: Admin "Duyệt" (có thể sửa tên/giá/giá nhập/danh mục ngay trong lúc duyệt) thì `Approved`. Admin "Từ chối" bắt buộc nhập lý do thì `Rejected`: sản phẩm không bán, không tra cứu, không hiện trong danh sách thường (xử lý như xóa mềm, BR-04d), barcode/`scale_code` được giải phóng (BR-07), hóa đơn cũ giữ snapshot, sổ tồn giữ nguyên; không có thao tác "duyệt lại" trong MVP (Staff tạo lại nếu cần). Chỉ thao tác được trên sản phẩm đang `Pending`; thao tác thứ hai (đồng thời) bị từ chối "Sản phẩm không ở trạng thái chờ duyệt".
- BR-62: Duyệt/từ chối ghi nhật ký (người tạo, người duyệt, giá lúc duyệt, lý do) và có thao tác hàng loạt (duyệt nhiều dòng).
- BR-63: Sản phẩm `Pending` đang nằm trong giỏ khi bị từ chối: thanh toán báo món không còn bán (UC12-4).
Tra giá offline (CH-35):
- BR-64: Offline chỉ để TRA GIÁ (đọc). Khi không có mạng, KHÔNG cho: thêm vào giỏ, thanh toán, tạo/sửa sản phẩm, đồng bộ tồn; các nút này vô hiệu kèm "Cần kết nối mạng". Giỏ đang có giữ nguyên. Bán/tạo/sửa offline là F26 Sau MVP. Đăng nhập cần mạng; mở app khi phiên còn hạn (BR-39) mà mất mạng thì vào thẳng màn Quét chế độ offline.
- BR-65: Danh mục offline (chỉ cửa hàng đang chọn, sản phẩm chưa xóa, không `Rejected`): `id`, `code`, `barcode`, `scale_code`, tên, đơn vị, giá bán, `approval_status`, đường dẫn ảnh nhỏ, hạn sử dụng (BR-74, có thể trống). KHÔNG có giá nhập, tồn, số liệu hóa đơn. Cấu hình mã cân của cửa hàng được tải kèm để giải mã tem cân offline. Lưu trong kho cục bộ của app, xóa khi: đăng xuất, đổi cửa hàng, Staff bị chuyển/khóa/đổi mật khẩu thu hồi phiên (xóa ở lần mở app có mạng kế tiếp).
- BR-66: Đồng bộ: lần đầu (hoặc sau khi xóa) tải toàn bộ; sau đó tải gia tăng theo mốc `updated_since` (API trả sản phẩm đổi và danh sách id bị xóa/từ chối). Chạy khi: đăng nhập/chọn cửa hàng, mở app có mạng, app trở lại foreground nếu lần đồng bộ cuối > 15 phút, kéo-để-làm-mới, và ngay sau khi chính app tạo/sửa sản phẩm. Áp dụng nguyên tử: lỗi giữa chừng thì giữ nguyên dữ liệu cũ.
- BR-67: Tuổi dữ liệu: luôn hiện "Cập nhật lúc HH:mm dd/MM" ở chế độ offline; quá 24 giờ hiện cảnh báo vàng "Giá có thể đã cũ"; quá 7 ngày không cho tra offline, báo "Dữ liệu offline đã quá 7 ngày, hãy kết nối mạng". Giá hiện offline có nhãn "Giá offline".
- BR-68: Coi là offline khi không có kết nối mạng hoặc API không trả lời trong 3 giây hoặc trả 5xx/lỗi kết nối; lỗi 4xx (401/403/404 nghiệp vụ) KHÔNG chuyển offline. Tra cứu offline dùng đúng logic BR-04, BR-02a, BR-04b, BR-53/54 trên dữ liệu cục bộ. Có mạng trở lại thì tự quay về online (không cần đăng nhập lại).
Ảnh sản phẩm (CH-36):
- BR-69: Mỗi sản phẩm tối đa 1 ảnh (MVP), tùy chọn. Định dạng nhận JPEG/PNG/WebP (app tự chuyển HEIC sang JPEG), tối đa 5 MB mỗi lần tải. App nén ảnh chụp (cạnh dài <= 1024 px, JPEG chất lượng ~80%) trước khi tải; server luôn chuẩn hóa (cạnh dài 1024 px) và tạo ảnh nhỏ (200 px). Ảnh lưu ngoài cột dữ liệu DB, DB chỉ giữ đường dẫn/khóa tệp (blob). Vòng 11: kho lưu ảnh chính thức là Azure Blob Storage (BR-72); truy cập ảnh phải xác thực và đúng cửa hàng (khác cửa hàng 404), không phụ thuộc kho lưu là Azure hay ổ đĩa.
- BR-70: Thêm/thay/xóa ảnh theo quyền thêm/sửa sản phẩm (Admin, Staff cờ bật). Tải ảnh là bước riêng sau khi lưu sản phẩm: lưu sản phẩm thành công dù tải ảnh lỗi; báo "Chưa tải được ảnh" kèm "Thử lại". Thay/xóa ảnh ghi nhật ký (không ghi nội dung ảnh).
- BR-72 (vòng 11): Kho lưu ảnh: Azure Blob Storage (chủ dự án đã có tài khoản Microsoft). Cấu hình qua chuỗi kết nối/khóa Azure ở máy chủ, không đưa vào mã nguồn hay app. Môi trường dev chưa có khóa Azure thì tự dùng ổ đĩa (`./storage/product-images`) như hiện tại; hành vi nghiệp vụ (BR-69..71) giống nhau ở cả hai. Ảnh đã có trên ổ đĩa KHÔNG được chuyển sang Azure (CH-43 đã chốt): khi bật Azure ở môi trường thật, sản phẩm đang có ảnh ổ đĩa coi như chưa có ảnh ("Không có ảnh") và cần chụp/tải lại. Container Azure riêng tư (CH-41 đã chốt): API kiểm quyền (xác thực, đúng cửa hàng) rồi cấp link SAS chỉ đọc có hạn khoảng 10 phút; người ngoài/không có link hợp lệ không xem được ảnh; không có link công khai. Thay hoặc xóa ảnh thì xóa ngay blob cũ (cả ảnh nhỏ) trên Azure (CH-42 đã chốt).
- BR-73 (vòng 11): Mất mạng trên app: tra được mọi thông tin sản phẩm từ danh mục offline (BR-65, UC-30) trừ ảnh; ô ảnh hiện "Không có ảnh", không báo lỗi, không hộp thoại, không lưu sẵn/đệm ảnh trên máy. Có mạng lại thì ảnh hiện bình thường.
- BR-71: Hiển thị: web (cột ảnh nhỏ ở danh sách, xem lớn ở form/chi tiết, ảnh giúp Admin duyệt); app (thẻ thông tin khi quét, kết quả tìm tên, dòng giỏ, form sản phẩm, danh sách duyệt). Chưa có ảnh thì hiện hình mẫu. Ảnh không nằm trong danh mục offline và app không lưu sẵn ảnh trên máy; khi mất mạng ô ảnh hiện "Không có ảnh", không báo lỗi (BR-73). Tem in và hóa đơn không in ảnh. Sản phẩm xóa mềm/`Rejected`: không hiện ảnh trong danh sách; hóa đơn cũ không cần ảnh.
- BR-74 (GĐ11, 2026-12-02; chủ dự án đã chốt Q-22..Q-27, đặc tả gốc 00 mục 10):
  - Dữ liệu: mỗi sản phẩm có 0 hoặc 1 "Hạn sử dụng" (HSD), tùy chọn ở mọi nơi tạo/sửa (W09, A12, tạo nhanh từ mã lạ). Là ngày lịch (không giờ, không múi giờ), lưu dạng ngày (ngoại lệ có chủ đích của quy tắc timestamptz); hiển thị `dd/MM/yyyy`, nhãn "HSD"; không có hạn thì không hiện gì (form: ô trống, chữ mờ "Không có hạn").
  - Kiểm tra: ngày phải có thật (31/02 bị từ chối), trong 01/01/2000..31/12/2099; sai thì báo "Hạn sử dụng không hợp lệ", không lưu (API 422 `errors.expiryDate`). Ngày đã qua: cho lưu, không cảnh báo, hiển thị như ngày thường (Q-22).
  - Không có nhãn/màu "Đã hết hạn" ở bất kỳ đâu (Q-23). Tem in (W11) không in hạn (Q-24).
  - Bao bì chỉ ghi tháng/năm: người nhập tự nhập ngày cuối tháng; không có kiểu nhập tháng/năm (Q-25).
  - Mỗi SP một hạn: hàng về lô mới thì sửa đè hạn mới nhất; không quản lý theo lô (Q-26, thuộc F21 Sau MVP).
  - Sửa/xóa: trong form Sửa, xóa hạn = về "không có hạn". PUT không có khóa `expiryDate` thì giữ nguyên hạn.
  - Quyền và duyệt: theo quyền thêm/sửa sản phẩm hiện có (Admin/SuperAdmin, Staff cờ `can_manage_products` bật; Staff cờ tắt chỉ xem, đổi hạn thì 403); mọi vai trò xem được hạn. Staff tạo SP kèm hạn vẫn `Pending` (BR-58); Staff sửa hạn SP `Approved` không cần duyệt lại (BR-60). W22 không có ô hạn.
  - Hiển thị: W08 cột "HSD"; A07 (online và offline) dòng "HSD: dd/MM/yyyy"; A11 dòng phụ "HSD dd/MM/yyyy"; A11b dòng "Hạn sử dụng"; chỉ hiện khi có hạn.
  - Offline: hạn nằm trong danh mục offline (BR-65); đổi/xóa hạn làm SP được đồng bộ gia tăng (BR-66).
  - Nhật ký: sửa hạn ghi trong `catalog.product_update`, `changes.expiry_date` = `{old,new}` (`yyyy-MM-dd` hoặc null); không thêm thao tác mới.
  - Không đổi: hóa đơn (không chụp hạn), sổ tồn, tồn, giá, tem in, tra cứu/tìm kiếm (không tìm theo hạn).
  - Ngoài phạm vi (Q-27): cảnh báo sắp hết hạn, lọc/sắp xếp theo hạn, chặn/cảnh báo khi bán hàng hết hạn, báo cáo hàng hết hạn.

## 5. Use case
Quy ước: mỗi use case có Tác nhân, Tiền điều kiện, Luồng chính (các bước), Luồng thay thế/ngoại lệ và TCCN dạng Given/When/Then. Mã TCCN: `UCxx-n`.

### Nhóm A: Tài khoản và phiên (Web, riêng UC-02/03/04 cả App)

#### UC-01 Đăng ký tài khoản SuperAdmin lần đầu (Web)
- Tác nhân: người cài đặt (sẽ thành SuperAdmin). Tiền: chưa có tài khoản nào.
- Luồng chính: 1) Mở web, hệ thống thấy chưa có tài khoản nên chuyển tới trang "Thiết lập hệ thống". 2) Nhập tên và mã cửa hàng đầu tiên (`store_code`), họ tên, tên đăng nhập, email, mật khẩu, nhập lại mật khẩu. 3) Bấm "Tạo tài khoản". 4) Hệ thống tạo SuperAdmin và cửa hàng đầu tiên (SuperAdmin được gán vào cửa hàng đó), đăng nhập luôn và vào trang tổng quan của cửa hàng này.
- Admin về sau và cửa hàng khác do SuperAdmin tạo, xem UC-25.
- Ngoại lệ: dữ liệu sai (mục TCCN); đã có tài khoản thì trang này không truy cập được.
- TCCN:
  - UC01-1: Given chưa có Admin, When mở web, Then thấy trang thiết lập thay vì trang đăng nhập.
  - UC01-2: Given trang thiết lập, When nhập đủ hợp lệ và bấm Tạo, Then tạo SuperAdmin và 1 cửa hàng, được gán vào cửa hàng đó, vào tổng quan; DB có đúng 1 user role SuperAdmin và 1 store có `store_code` đã nhập.
  - UC01-5: Given thiếu tên cửa hàng hoặc `store_code` không đúng 2-10 ký tự A-Z/0-9, When bấm Tạo, Then báo lỗi, không tạo.
  - UC01-3: Given trang thiết lập, When mật khẩu < 8 ký tự hoặc thiếu chữ/số hoặc nhập lại không khớp hoặc email sai định dạng, Then báo lỗi tiếng Việt ngay tại ô, không tạo tài khoản.
  - UC01-4: Given đã có tài khoản, When gọi API đăng ký hoặc mở trang thiết lập, Then bị từ chối (403/404) và web chuyển về đăng nhập.

#### UC-02 Đăng nhập (Web, App)
- Tác nhân: SuperAdmin, Admin, Staff. Tiền: tài khoản hoạt động.
- Luồng chính: 1) Mở web/app. 2) Nhập tên đăng nhập, mật khẩu. 3) Bấm Đăng nhập. 4) Staff: vào thẳng cửa hàng của mình. Admin thuộc 1 cửa hàng: vào thẳng. Admin thuộc nhiều cửa hàng: hiện màn "Chọn cửa hàng" (UC-24), chọn xong mới cấp token theo cửa hàng và vào màn hình chính (Web: tổng quan; App: tab Sản phẩm).
- Thay thế: Staff vào web bị từ chối "Tài khoản không có quyền truy cập web quản trị". Cửa hàng của Staff đang ngưng hoạt động thì từ chối (BR-44).
- TCCN:
  - UC02-1: Given tài khoản đúng, When đăng nhập, Then vào màn hình chính và lần mở app sau vẫn còn phiên.
  - UC02-2: Given sai mật khẩu, When đăng nhập, Then báo "Sai tên đăng nhập hoặc mật khẩu" (không tiết lộ cái nào sai).
  - UC02-3: Given sai 5 lần liên tiếp, When thử lần 6, Then báo khóa tạm 15 phút dù mật khẩu đúng.
  - UC02-4: Given tài khoản bị khóa, When đăng nhập, Then báo "Tài khoản đã bị khóa, liên hệ chủ cửa hàng".
  - UC02-5: Given Staff, When đăng nhập trên web, Then bị từ chối; trên app thì vào được.
  - UC02-6: Given chưa đăng nhập, When truy cập đường dẫn web bất kỳ hoặc gọi API cần quyền, Then chuyển về đăng nhập / 401.
  - UC02-7: Given Admin thuộc 1 cửa hàng, When đăng nhập, Then vào thẳng, không hiện màn chọn.
  - UC02-8: Given Admin thuộc 2 cửa hàng trở lên, When đăng nhập đúng, Then hiện danh sách cửa hàng được gán (chỉ các cửa hàng đó), chưa vào được màn nghiệp vụ cho đến khi chọn.
  - UC02-9: Given Staff của cửa hàng A, When đăng nhập, Then không thấy màn chọn, chỉ thấy dữ liệu cửa hàng A.
  - UC02-10: Given Staff của cửa hàng đang ngưng hoạt động, When đăng nhập, Then báo "Cửa hàng đã ngưng hoạt động".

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

#### UC-05 Quên mật khẩu (Web, Admin/SuperAdmin; email duy nhất theo BR-46) và đặt lại mật khẩu Staff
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
- Luồng: 1) Nhân viên > Thêm (trong cửa hàng đang chọn). 2) Nhập họ tên, tên đăng nhập, mật khẩu tạm, chọn cờ `can_manage_products`. 3) Lưu. 4) Danh sách nhân viên của cửa hàng này hiện nhân viên mới, trạng thái Hoạt động; nhân viên gắn cố định với cửa hàng đang chọn.
- Mặc định: nhân viên phải đổi mật khẩu ở lần đăng nhập đầu (CH-11).
- TCCN:
  - UC06-1: Given Admin, When tạo nhân viên hợp lệ, Then xuất hiện trong danh sách; nhân viên đăng nhập được trên app.
  - UC06-2: Given tên đăng nhập đã tồn tại ở bất kỳ cửa hàng nào (không phân biệt hoa/thường), When lưu, Then báo trùng.
  - UC06-5: Given Admin đang chọn cửa hàng A, When tạo nhân viên, Then nhân viên chỉ thuộc A, không xuất hiện trong danh sách nhân viên của cửa hàng B; Admin chưa chọn cửa hàng thì không tạo được.
  - UC06-6: Given Admin không được gán vào cửa hàng B, When gọi API tạo nhân viên cho B, Then 403.
  - UC06-3: Given Staff, When gọi API tạo nhân viên, Then 403.
  - UC06-4: Given nhân viên mới, When đăng nhập lần đầu, Then bị yêu cầu đổi mật khẩu trước khi vào màn quét.

#### UC-07 Khóa/mở khóa, đặt lại mật khẩu nhân viên (Web)
- Luồng khóa: 1) Chọn nhân viên > Khóa. 2) Xác nhận. 3) Hệ thống đặt trạng thái Locked, thu hồi mọi refresh token. Mở khóa tương tự. Đặt lại mật khẩu: nhập mật khẩu tạm mới, nhân viên phải đổi ở lần đăng nhập sau.
- TCCN:
  - UC07-1: Given nhân viên đang đăng nhập trên app, When Admin khóa, Then lần gọi API/refresh kế tiếp bị 401 và app về màn đăng nhập; đăng nhập lại báo tài khoản bị khóa.
  - UC07-2: Given nhân viên bị khóa, When Admin mở khóa, Then đăng nhập lại được.
  - UC07-3: Given hóa đơn cũ của nhân viên đã khóa, When xem hóa đơn, Then vẫn hiện tên nhân viên đó.
  - UC07-4: Given Admin là Admin hoạt động cuối cùng của một cửa hàng, When tự khóa mình hoặc bị gỡ khỏi cửa hàng đó, Then bị từ chối (BR-40).
  - UC07-6: Given Admin của cửa hàng A không được gán vào B, When khóa/đặt lại mật khẩu nhân viên của B, Then 403/404.
  - UC07-5: Given Admin đặt lại mật khẩu cho nhân viên, When nhân viên đăng nhập bằng mật khẩu mới, Then bị yêu cầu đổi mật khẩu; mật khẩu cũ vô hiệu.

### Nhóm B: Danh mục hàng hóa (Web; App theo quyền)

#### UC-08 Quản lý danh mục sản phẩm
- Luồng thêm: 1) Danh mục > Thêm. 2) Nhập tên (bắt buộc, <= 100 ký tự), ghi chú. 3) Lưu. Sửa: chọn dòng > Sửa > Lưu. Xóa: chọn dòng > Xóa > xác nhận (xóa mềm).
- TCCN:
  - UC08-1: Given Admin, When thêm danh mục tên hợp lệ, Then xuất hiện trong danh sách và trong bộ lọc/chọn ở form sản phẩm.
  - UC08-2: Given tên trùng danh mục chưa xóa (không phân biệt hoa/thường, bỏ khoảng trắng thừa), When lưu, Then báo trùng.
  - UC08-3: Given danh mục có sản phẩm, When xóa, Then bị chặn "Còn N sản phẩm đang dùng".
  - UC08-4: Given danh mục trống, When xóa và xác nhận, Then biến mất khỏi danh sách; DB còn bản ghi với `is_deleted = true`.
  - UC08-6: Given cửa hàng A và B, When A có danh mục "Đồ uống" và B thêm danh mục "Đồ uống", Then B lưu được (không coi là trùng); danh sách mỗi cửa hàng chỉ có danh mục của mình.
  - UC08-5: Given Staff cờ tắt, When gọi API thêm/sửa/xóa, Then 403. Given Staff cờ bật, When thêm/sửa, Then được; xóa vẫn 403.

#### UC-09 Quản lý đơn vị tính
- Luồng và quy tắc như UC-08 (tên <= 30 ký tự; dữ liệu mẫu: cái, gói, chai, lon, hộp, kg, lốc).
- TCCN:
  - UC09-1: Given Admin, When thêm/sửa đơn vị hợp lệ, Then lưu và chọn được trong form sản phẩm.
  - UC09-2: Given tên trùng, When lưu, Then báo trùng.
  - UC09-3: Given đơn vị đang được sản phẩm dùng, When xóa, Then bị chặn; chưa dùng thì xóa mềm thành công.
  - UC09-4: Given sửa tên đơn vị đang dùng, When lưu, Then sản phẩm hiển thị tên mới; hóa đơn cũ vẫn giữ tên cũ (snapshot).

#### UC-10 Thêm sản phẩm (Web)
- Luồng: 1) Sản phẩm > Thêm. 2) Nhập tên*, danh mục*, đơn vị*, giá bán*, giá nhập, tồn ban đầu, barcode (tùy chọn), cờ theo dõi tồn, Hạn sử dụng (tùy chọn, BR-74). 3) Lưu. 4) Hệ thống sinh `code`. Nếu KHÔNG nhập barcode: hiển thị thẻ QR xem trước và nút "In tem"; nếu có barcode: không hiện thẻ QR/nút In tem (BR-06a, BR-06b).
- (*) bắt buộc.
- TCCN:
  - UC10-1: Given Admin, When nhập đủ trường bắt buộc, không barcode, và Lưu, Then sản phẩm có `code` dạng SPxxxxxx duy nhất, hiện trong danh sách, QR xem trước chứa đúng `<store_code>:<code>` (BR-02), ví dụ `TH01:SP000123`, có nút "In tem".
  - UC10-12: Given nhập barcode hợp lệ và Lưu, When lưu xong, Then không có thẻ QR xem trước và không có nút "In tem".
  - UC10-2: Given thiếu tên/danh mục/đơn vị/giá bán, When lưu, Then báo lỗi từng ô, không tạo.
  - UC10-3: Given giá bán âm hoặc có phần thập phân hoặc không phải số, When lưu, Then báo lỗi.
  - UC10-4: Given barcode đã dùng (BR-07), When lưu, Then báo "Mã vạch đã được dùng cho sản phẩm X", không tạo.
  - UC10-10: Given sản phẩm cũ có barcode X đã xóa mềm, When tạo sản phẩm mới với barcode X, Then tạo được (BR-07); quét X ra sản phẩm mới, không ra sản phẩm đã xóa.
  - UC10-11: Given hai sản phẩm chưa xóa, When sản phẩm thứ hai dùng barcode của sản phẩm thứ nhất, Then báo trùng.
  - UC10-5: Given giá bán < giá nhập, When lưu, Then hiện cảnh báo, vẫn lưu được sau khi xác nhận.
  - UC10-6: Given tạo 2 sản phẩm liên tiếp, When xem `code`, Then hai mã khác nhau, tăng dần.
  - UC10-7: Given cửa hàng A đã có SP000001 và cửa hàng B chưa có sản phẩm, When B tạo sản phẩm đầu tiên, Then `code` = SP000001 của B, không ảnh hưởng A.
  - UC10-8: Given barcode đã dùng ở cửa hàng A, When cửa hàng B tạo sản phẩm cùng barcode, Then B lưu được.
  - UC10-9: Given Admin đang chọn cửa hàng A, When tạo sản phẩm, Then bản ghi gắn `store_id` của A; đổi sang B thì không thấy sản phẩm này.
  - UC10-13 (vòng 7): Given form Thêm trên web, When tạo xong, Then có nút "Lưu và thêm tiếp" (form trống nhưng giữ danh mục và đơn vị vừa chọn, con trỏ về ô Tên); nút "Lưu" thường vẫn như UC10-1.
  - UC10-14 (vòng 7): Given con trỏ ở ô barcode, When dùng máy quét USB (gõ mã + Enter), Then mã điền vào ô, form KHÔNG bị gửi đi do Enter, con trỏ sang ô kế; mã đã trùng thì báo ngay tại ô (kiểm tra khi rời ô).
  - UC10-15 (vòng 7): Given tên + đơn vị trùng sản phẩm chưa xóa, When lưu, Then hiện cảnh báo BR-08 kèm sản phẩm trùng; chọn "Vẫn tạo mới" thì lưu, hủy thì ở lại form.
  - UC10-16 (vòng 7): Given giá bán = 0, When lưu, Then cảnh báo "Giá bán 0 đ" và lưu được sau xác nhận (tránh quên nhập giá).
  - UC10-17 (vòng 8): Given form Thêm/Sửa trên web, When xem, Then có khu "Ảnh sản phẩm" (UC-31) và ô tùy chọn "Mã hàng cân" (UC-32, chỉ hiện khi cửa hàng đã bật mã cân); Admin tạo xong thì trạng thái "Đã duyệt".
  - UC10-18 (GĐ11, không hạn): Given Admin tạo SP không nhập Hạn sử dụng, When Lưu, Then DB `expiry_date` null; W08 ô HSD trống; form mở lại hiện ô trống "Không có hạn".
  - UC10-19 (GĐ11, đặt hạn): Given Admin nhập HSD 01/12/2026, When Lưu, Then DB `2026-12-01`; mở lại form hiện `01/12/2026`; W08 hiện `01/12/2026`; không lệch ngày.
  - UC10-20 (GĐ11, ngày sai): Given HSD 31/02/2026, `abc`, năm 1999 hoặc 2100, When Lưu, Then báo "Hạn sử dụng không hợp lệ" tại ô, API 422 `errors.expiryDate`, không tạo.
  - UC10-21 (GĐ11, ngày đã qua): Given HSD là ngày trước hôm nay, When Lưu, Then lưu được, không cảnh báo, hiển thị như ngày thường, không nhãn "Đã hết hạn" (Q-22, Q-23).
  - UC10-22 (GĐ11, thêm tiếp): Given lưu SP có hạn bằng "Lưu và thêm tiếp", When form mới mở, Then ô hạn trống.
  - UC10-23 (GĐ11, tem): Given SP không barcode có hạn, When xem trước/in tem, Then tem không có hạn (Q-24).

#### UC-11 Sửa sản phẩm (Web)
- Luồng: 1) Danh sách > chọn sản phẩm > Sửa. 2) Đổi trường cho phép (mọi trường trừ `code`). 3) Lưu.
- TCCN:
  - UC11-1: Given sản phẩm tồn tại, When đổi giá bán và lưu, Then danh sách hiện giá mới; lần quét tiếp theo ra giá mới; hóa đơn cũ không đổi.
  - UC11-2: Given form sửa, When thử đổi `code`, Then trường bị khóa; gửi API cố đổi thì bị bỏ qua/từ chối.
  - UC11-3: Given đổi barcode thành mã của sản phẩm khác, When lưu, Then báo trùng.
  - UC11-4: Given hai người cùng sửa một sản phẩm, When người sau lưu bản cũ hơn, Then báo "Dữ liệu đã thay đổi, tải lại" (kiểm tra phiên bản) và không ghi đè.
  - UC11-5: Given sửa sản phẩm đã xóa mềm, When truy cập, Then không tìm thấy (404).
  - UC11-6: Given sản phẩm không barcode (có nút In tem), When thêm barcode và lưu, Then nút "In tem"/thẻ QR biến mất; xóa barcode và lưu thì nút hiện lại.
  - UC11-7 (GĐ11, đổi hạn): Given SP có hạn, When đổi sang ngày khác và Lưu, Then W08, W09, A07, A11, A11b hiện ngày mới; nhật ký `catalog.product_update` có `changes.expiry_date` `{old,new}`.
  - UC11-8 (GĐ11, xóa hạn): Given SP có hạn, When bấm nút x ở ô hạn và Lưu, Then DB null, không còn hiển thị hạn ở đâu; nhật ký có `{old: "yyyy-MM-dd", new: null}`.
  - UC11-9 (GĐ11, giữ nguyên): Given SP có hạn, When PUT không có khóa `expiryDate`, Then hạn giữ nguyên.
  - UC11-10 (GĐ11, ngày sai): Given sửa hạn thành ngày không hợp lệ, When Lưu, Then báo "Hạn sử dụng không hợp lệ", API 422, DB không đổi.
  - UC11-11 (GĐ11, lô mới): Given SP có hạn cũ, When nhập hạn lô mới và Lưu, Then hạn cũ bị ghi đè, không giữ nhiều hạn (Q-26).

#### UC-12 Xóa sản phẩm (xóa mềm) (Web)
- Luồng: 1) Chọn sản phẩm > Xóa. 2) Hộp xác nhận nêu tên + mã. 3) Đồng ý. 4) Sản phẩm biến mất khỏi danh sách và khỏi kết quả quét.
- TCCN:
  - UC12-1: Given sản phẩm bất kỳ (kể cả đã có hóa đơn), When Admin xóa và xác nhận, Then không còn trong danh sách/tìm kiếm; DB `is_deleted = true`.
  - UC12-2: Given sản phẩm đã xóa, When quét `code` của nó trên app, Then báo "Không tìm thấy sản phẩm".
  - UC12-3: Given sản phẩm đã xóa nằm trong hóa đơn cũ, When xem hóa đơn, Then vẫn thấy đầy đủ tên/giá.
  - UC12-4: Given sản phẩm đã xóa và đang nằm trong giỏ ở app, When bấm thanh toán, Then báo món không còn bán, yêu cầu bỏ khỏi giỏ.
  - UC12-5: Given Staff, When gọi API xóa, Then 403.

#### UC-13 Sinh và in tem mã QR (Web)
- Phạm vi: chỉ sản phẩm KHÔNG có barcode (BR-06a). Sản phẩm có barcode không hiện nút "In tem"; ở danh sách (W08), dòng có barcode vẫn hiển thị nhưng ô tích bị vô hiệu hóa, tooltip "Sản phẩm đã có mã vạch, không cần in tem".
- Luồng một tem: 1) Ở chi tiết sản phẩm không barcode (hoặc ngay sau khi lưu, UC-10) bấm "In tem". 2) Chọn số bản. 3) Xem trước. 4) In (hộp thoại in của trình duyệt; xuất PDF).
- Luồng hàng loạt: 1) Danh sách sản phẩm > tích nhiều dòng (chỉ dòng không barcode). 2) "In tem" > đặt số bản mỗi sản phẩm. 3) Xem trước lưới tem > In.
- QR sinh từ `<store_code>:<code>` (BR-02); tem có tên, giá, mã (BR-06). Tem được app quét ở UC-15 (tra theo BR-04 bước 2).
- TCCN:
  - UC13-1: Given sản phẩm SP000123 của cửa hàng có `store_code` TH01, When xem trước tem, Then QR giải mã ra đúng `TH01:SP000123`; có tên, giá, mã.
  - UC13-7: Given tem in ở cửa hàng TH01, When quét bằng app đang chọn cửa hàng TH02, Then báo "Tem này thuộc cửa hàng khác (TH01)", không thêm giỏ (BR-02a).
  - UC13-2: Given quét tem đã in bằng app, When quét, Then ra đúng sản phẩm đó (kiểm tra chéo với UC-15).
  - UC13-3: Given chọn 5 sản phẩm, mỗi cái 3 bản, When xem trước, Then có 15 tem, bố cục không tràn trang.
  - UC13-4: Given số bản <= 0 hoặc > 200, When in, Then báo lỗi.
  - UC13-5: Given sản phẩm đổi giá sau khi in, When in lại, Then tem mới hiện giá mới (tem cũ không tự đổi; giá chuẩn là giá trong hệ thống).
  - UC13-6: Given tên dài, When xem trước, Then tên được cắt gọn (tối đa 2 dòng), QR không bị che.
  - UC13-8: Given sản phẩm có barcode, When xem chi tiết/danh sách/màn sau khi lưu, Then không có nút "In tem".
  - UC13-9: Given sản phẩm có barcode, When gọi API in tem trực tiếp, Then bị từ chối 422 "Sản phẩm đã có mã vạch, không cần in tem".
  - UC13-10: Given danh sách W08 có cả sản phẩm có và không có barcode, When xem danh sách, Then dòng có barcode hiển thị, ô tích vô hiệu hóa, tooltip "Sản phẩm đã có mã vạch, không cần in tem"; chỉ sản phẩm không barcode chọn được và vào lưới xem trước; API nhận danh sách lẫn thì từ chối 422.
  - UC13-11: Given sản phẩm không barcode đã in tem, When sau đó được gắn barcode, Then tem cũ vẫn quét ra sản phẩm đó.

#### UC-14 Tra cứu sản phẩm theo mã QR/barcode (Web)
- Luồng: 1) Ô tìm kiếm ở danh sách sản phẩm. 2) Gõ/dán mã hoặc dùng máy quét USB (gõ như bàn phím + Enter). 3) Hệ thống áp dụng BR-04, hiện sản phẩm khớp. Ô này đồng thời tìm theo tên/mã chứa chuỗi.
- TCCN:
  - UC14-1: Given `code` hoặc `barcode` hợp lệ, When nhập + Enter, Then hiện đúng sản phẩm.
  - UC14-2: Given `code` nhập chữ thường `sp000123`, When tìm, Then vẫn ra.
  - UC14-6: Given nội dung tem `TH01:SP000123` (đúng cửa hàng), When nhập + Enter, Then ra đúng sản phẩm; barcode được thử trước (BR-04).
  - UC14-7: Given sản phẩm không barcode chưa in tem, When tìm theo tên hoặc `code`, Then ra sản phẩm.
  - UC14-5: Given mã chỉ tồn tại ở cửa hàng khác, When tìm trong cửa hàng đang chọn, Then "Không tìm thấy sản phẩm".
  - UC14-3: Given mã không tồn tại, When tìm, Then hiện "Không tìm thấy sản phẩm".
  - UC14-4: Given nhập một phần tên, When tìm, Then ra danh sách các sản phẩm chứa chuỗi đó (không phân biệt hoa/thường, hỗ trợ không dấu: "sua" ra "Sữa") (mặc định, CH-12).

### Nhóm C: Bán hàng trên App

#### UC-15 Quét QR/barcode, hiển thị thông tin và giá (App)
- Tác nhân: SuperAdmin, Admin, Staff. Tiền: đã đăng nhập, cấp quyền camera.
- Luồng chính: 1) Mở màn Quét (khung ngắm). 2) Hướng camera vào mã có sẵn trên sản phẩm: barcode/QR của nhà sản xuất, hoặc tem QR cửa hàng đã in (BR-06a). Hệ thống tra barcode trước, rồi nội dung tem `<store_code>:<code>` (BR-04), rồi giải mã tem cân nếu cửa hàng bật (BR-54, UC-32). Mất mạng thì tra trên danh mục offline (UC-30). Sản phẩm không có mã nào: bán bằng tìm tên hoặc "Nhập mã" (BR-04a, UC-20). 3) Quét được: rung + âm báo. 4) Hiện thẻ thông tin: ảnh (nếu có, BR-71), tên, giá bán, đơn vị, tồn, nhãn "Chờ duyệt" nếu `Pending`. 5) Chế độ mặc định "Bán hàng": thẻ thông tin có ô chọn số lượng (mặc định 1) và nút "Thêm vào giỏ"; chỉ khi bấm nút này món mới được đưa vào giỏ (UC-16), quét xong không tự thêm. Chế độ "Tra giá": chỉ hiển thị, không có nút thêm giỏ.
- Chống quét lặp: cùng một mã bị bỏ qua trong 1,5 giây sau lần quét thành công.
- Độ nhạy và tốc độ (vòng 7): chỉ bật các định dạng cần thiết (QR, EAN-13, EAN-8, UPC-A, UPC-E, Code 128) để đọc nhanh; có nút bật đèn pin và chạm để lấy nét; khi thẻ thông tin đang mở thì tạm dừng đọc mã mới (tránh nhảy thẻ khi tay còn hướng camera). Đóng thẻ hoặc bấm "Thêm vào giỏ" thì quét tiếp ngay, không cần thao tác thêm.
- Phản hồi (vòng 7): tìm thấy = rung ngắn + âm "bíp" thành công; không tìm thấy/lỗi = rung đôi + âm khác, để người bán nhận biết không cần nhìn màn hình. Tuân theo công tắc âm/rung ở màn Tài khoản.
- TCCN:
  - UC15-13 (vòng 7): Given quét barcode đúng nhưng thiết bị trả 12 số trong khi hệ thống lưu 13 số (thêm `0` đầu) hoặc ngược lại, When quét, Then vẫn ra đúng sản phẩm (BR-04b).
  - UC15-14 (vòng 7): Given thẻ thông tin đang mở, When camera vẫn thấy mã khác, Then không mở thẻ mới cho đến khi đóng thẻ hiện tại.
  - UC15-15 (vòng 7): Given quét thành công và quét không thấy, When so phản hồi, Then hai trường hợp có kiểu rung/âm khác nhau; tắt âm/rung ở Tài khoản thì không phát.
  - UC15-16 (vòng 7): Given đèn pin, When bấm nút đèn trong màn quét, Then đèn bật/tắt; thiết bị không có đèn thì ẩn nút.
  - UC15-9: Given tem của cửa hàng khác, When quét, Then báo lỗi nêu mã cửa hàng của tem; nhân viên không thể bán sản phẩm cửa hàng khác.
  - UC15-10: Given tem có `store_code` đúng nhưng `code` không tồn tại, When quét, Then "Không tìm thấy sản phẩm".
  - UC15-1: Given tem QR hợp lệ, When quét, Then trong <= 2 giây hiện đúng tên và giá, có rung + âm.
  - UC15-2: Given barcode EAN-13 đã gắn cho sản phẩm, When quét, Then ra đúng sản phẩm.
  - UC15-11: Given sản phẩm không barcode đã in tem, When quét tem, Then ra đúng sản phẩm (tra theo nội dung tem sau khi không khớp barcode).
  - UC15-12: Given sản phẩm không barcode chưa in tem, When nhân viên tìm theo tên hoặc nhập `code` ở "Nhập mã", Then ra sản phẩm và thêm giỏ được như khi quét.
  - UC15-3: Given mã không có trong hệ thống, When quét, Then báo "Không tìm thấy sản phẩm"; có quyền thì có nút "Tạo sản phẩm mới" (UC-19), không quyền thì không có nút.
  - UC15-4: Given giữ camera yên trên một tem, When quá 1,5 giây, Then mới tính lần quét kế (không nhân đôi do quét lặp trong 1,5 giây).
  - UC15-5: Given chế độ Tra giá, When quét, Then không thêm vào giỏ.
  - UC15-6 (vòng 8, thay đổi): Given mất mạng/API lỗi/quá 3 giây và đã có danh mục offline hợp lệ, When quét, Then chuyển sang tra offline (UC-30), không crash; chưa có danh mục offline hoặc quá 7 ngày thì báo "Không kết nối được máy chủ", quét lại được khi có mạng.
  - UC15-17 (vòng 8): Given sản phẩm có ảnh và nhãn Chờ duyệt, When quét, Then thẻ thông tin hiện ảnh và nhãn; thêm giỏ và bán được.
  - UC15-7: Given Staff, When xem thẻ thông tin, Then không thấy giá nhập.
  - UC15-8: Given cửa hàng A và B cùng có barcode `X` với giá khác nhau, When nhân viên A quét `X`, Then ra giá của A.

#### UC-16 Quét nhiều món vào giỏ hàng (App)
- Luồng chính: 1) Ở chế độ Bán hàng, quét mã món A; hiện thẻ thông tin (UC-15). 2) Chọn số lượng (mặc định 1), bấm "Thêm vào giỏ"; giỏ thêm dòng A, tổng tiền cập nhật. 3) Quét tiếp món B và bấm "Thêm vào giỏ"; quét lại món A đã có trong giỏ rồi bấm "Thêm vào giỏ" thì số lượng được cộng dồn vào dòng cũ. Không bấm nút thì giỏ không đổi. 4) Chạm dòng để sửa số lượng (nút +/-, nhập số) hoặc vuốt xóa. 5) Nút "Xóa giỏ" làm trống giỏ (có xác nhận). 6) Bấm "Thanh toán" (UC-17).
- Giỏ lưu cục bộ trên máy để không mất khi app bị đóng (mặc định, CH-13).
- TCCN:
  - UC16-1: Given giỏ trống, When quét A (giá 12.000), Then hiện thẻ thông tin A và giỏ vẫn trống; When giữ số lượng 1 và bấm "Thêm vào giỏ", Then giỏ có 1 dòng A x1 = 12.000, tổng 12.000.
  - UC16-2: Given giỏ có A x1, When quét A lần nữa, Then giỏ chưa đổi; When bấm "Thêm vào giỏ" (số lượng 1), Then A x2 = 24.000, không tạo dòng mới (chọn số lượng 3 thì cộng dồn thành x4).
  - UC16-3: Given giỏ có A x2 (12.000) và B x1 (5.000), When xem tổng, Then 29.000 đ.
  - UC16-4: Given dòng A, When sửa số lượng thành 5, Then thành tiền 60.000 và tổng cập nhật; số lượng 0 hoặc rỗng thì hỏi xóa dòng; > 9999 bị từ chối.
  - UC16-5: Given dòng A, When vuốt xóa, Then dòng biến mất và tổng giảm đúng.
  - UC16-6: Given tồn A = 1, When thêm A x2, Then hiện cảnh báo "Tồn còn 1" nhưng vẫn cho thêm (BR-18).
  - UC16-7: Given giỏ có món, When đóng hẳn và mở lại app, Then giỏ còn nguyên.
  - UC16-8: Given giỏ trống, When bấm Thanh toán, Then nút bị vô hiệu hoặc báo "Giỏ hàng trống".
  - UC16-9 (vòng 8): Given giỏ có dòng hàng cân (tem cân), When quét tem cân thứ hai cùng sản phẩm, Then thêm dòng riêng, không cộng dồn, số lượng cố định 1 (BR-55).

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
  - UC17-12: Given hóa đơn lưu ở cửa hàng A, When Admin chọn cửa hàng B, Then hóa đơn không hiện ở B; tồn sản phẩm của B không đổi; số thứ tự hóa đơn của B đếm độc lập.
  - UC17-13: Given gửi `product_id` thuộc cửa hàng khác trong yêu cầu lưu hóa đơn, When lưu, Then bị từ chối, không tạo hóa đơn.

#### UC-18 Thêm/sửa sản phẩm trên App (theo quyền)
- Tác nhân: Admin hoặc Staff có `can_manage_products`. Quy tắc dữ liệu giống UC-10, UC-11; khác biệt giao diện: form một cột, chọn danh mục/đơn vị bằng danh sách tìm kiếm, nút "Quét barcode" cạnh ô barcode. Xóa sản phẩm, xóa danh mục/đơn vị chỉ có trên web (Admin) trong MVP; Staff không thấy trường giá nhập.
- Luồng thêm: 1) Menu Sản phẩm > Thêm (+). 2) Điền form. 3) Lưu. 4) Hệ thống sinh `code`; màn thành công có nút "Quét tiếp". In tem chỉ có trên web trong MVP (F10 sau MVP); app không hiện nút In tem.
- Luồng sửa: 1) Tìm hoặc quét sản phẩm. 2) Bấm Sửa. 3) Đổi, Lưu.
- TCCN:
  - UC18-1: Given Staff cờ tắt, When mở menu, Then không thấy nút Thêm/Sửa sản phẩm; gọi API thì 403.
  - UC18-6a (vòng 8, thay đổi): Given sản phẩm không barcode do Admin vừa thêm trên app, When xem trên web, Then có nút "In tem"; có barcode thì không; sản phẩm do Staff tạo (Chờ duyệt) chưa có nút "In tem" cho đến khi được duyệt (BR-06c).
  - UC18-2 (vòng 8, thay đổi): Given Staff cờ bật, When thêm sản phẩm đủ trường, Then sản phẩm xuất hiện trên web trong vòng 1 lần tải lại, `code` hợp lệ, trạng thái "Chờ duyệt" (BR-58), bán được ngay.
  - UC18-7 (vòng 8): Given form thêm/sửa trên app, When người dùng bấm "Chụp ảnh" hoặc "Chọn ảnh", Then đi theo UC-31.
  - UC18-3: Given Staff cờ bật, When xem form, Then không có trường giá nhập; sửa sản phẩm không làm mất giá nhập hiện có.
  - UC18-4: Given Admin sửa giá bán trên app, When quét lại sản phẩm đó, Then hiện giá mới.
  - UC18-5: Given Admin tắt cờ quyền của Staff khi Staff đang dùng app, When Staff thao tác kế tiếp, Then bị 403 và giao diện ẩn nút sau khi làm mới quyền.
  - UC18-6: Given barcode trùng hoặc thiếu trường bắt buộc, When lưu, Then báo lỗi như UC10-2, UC10-4.
  - UC18-8 (GĐ11, đặt hạn): Given form thêm/sửa trên app (Admin hoặc Staff cờ bật), When chọn HSD 31/12/2026 và Lưu, Then DB `2026-12-31`, không lệch ngày ở A07, A11, A11b và web.
  - UC18-9 (GĐ11, xóa hạn): Given sửa SP có hạn, When bấm "Xóa hạn" và Lưu, Then DB null, không còn dòng HSD.
  - UC18-10 (GĐ11, duyệt): Given Staff cờ bật, When tạo SP kèm hạn, Then `Pending` và có hạn; When sửa hạn SP `Approved`, Then vẫn `Approved`, không cần duyệt lại (BR-60).
  - UC18-11 (GĐ11, Staff cờ tắt): Given Staff cờ tắt, When xem A07/A11, Then thấy hạn nhưng không có nút sửa; PUT đổi hạn thì 403.
  - UC18-12 (GĐ11, offline): Given Admin đặt hạn cho SP X, app đã đồng bộ, When tắt mạng và quét X, Then A07 offline hiện "HSD: dd/MM/yyyy" đúng ngày (BR-65, BR-74).
  - UC18-13 (GĐ11, ngày sai): Given HSD không hợp lệ, When Lưu, Then báo "Hạn sử dụng không hợp lệ", không lưu.

#### UC-19 Quét mã có sẵn trên bao bì để tạo sản phẩm mới (App, theo quyền)
- Luồng chính: 1) Màn quét thấy mã không có trong hệ thống (UC15-3) > bấm "Tạo sản phẩm mới" (hoặc form Thêm > "Quét barcode"). 2) Form mở với `barcode` điền sẵn, chỉ đọc (sửa được bằng quét lại). 3) Nhập tên, danh mục, đơn vị, giá bán... 4) Lưu. 5) Hệ thống tạo sản phẩm với `code` mới và `barcode` đã quét. 6) Tùy chọn: "Thêm vào giỏ ngay" nếu đang ở chế độ bán.
- Không tra cứu thông tin sản phẩm từ nguồn bên ngoài trong MVP (CH-14).
- Tạo nhanh (vòng 7): form tạo từ mã quét chỉ cần Tên, Giá bán (danh mục và đơn vị tự điền theo sản phẩm tạo gần nhất của người dùng trên máy này, sửa được); các trường khác (giá nhập, tồn ban đầu, theo dõi tồn) thu gọn, để mặc định. Con trỏ vào ô Tên, bàn phím mở sẵn. Sau khi Lưu có 2 đường: "Thêm vào giỏ ngay" (chế độ Bán hàng; thêm 1 và quay lại quét) hoặc "Quét tiếp" (quay lại camera). Mục tiêu: từ lúc quét mã lạ đến lúc quét tiếp <= 4 thao tác.
- Nhập liên tục (vòng 7): từ form Thêm, chuỗi "Quét barcode > điền tên/giá > Lưu > Quét tiếp" lặp được không cần quay ra menu; mã quét đã có sản phẩm thì mở thông tin sản phẩm đó (UC19-3), không bắt nhập lại.
- Mất mạng (vòng 7, vòng 8): tạo/sửa không làm offline (BR-64). Quét khi mất mạng chỉ để tra giá (UC-30); nút Tạo sản phẩm mới bị vô hiệu "Cần kết nối mạng"; form đang nhập giữ nguyên dữ liệu (BR-05b).
- Duyệt (vòng 8): Staff cờ bật tạo xong thì sản phẩm "Chờ duyệt" và bán được ngay (BR-58, BR-59); màn thành công hiện "Đã gửi chủ cửa hàng duyệt". Admin tạo thì "Đã duyệt". Ảnh: ô "Chụp ảnh" tùy chọn trong form tạo nhanh (UC-31).
- TCCN:
  - UC19-8 (vòng 7): Given Staff cờ bật quét mã lạ, When bấm "Tạo sản phẩm mới", Then form chỉ bắt buộc Tên và Giá bán nhập tay; danh mục/đơn vị đã điền sẵn theo lần tạo gần nhất (lần đầu: trống, bắt buộc chọn).
  - UC19-9 (vòng 7): Given lưu xong, When bấm "Quét tiếp", Then về camera, quét mã lạ khác được ngay; When bấm "Thêm vào giỏ ngay", Then giỏ có sản phẩm x1.
  - UC19-10 (vòng 7): Given mã lạ và đã có sản phẩm tên giống chưa có barcode, When bấm "Gắn vào sản phẩm có sẵn" và chọn sản phẩm đó, Then sản phẩm có `barcode` = mã quét, không tạo sản phẩm mới, quét lại ra sản phẩm đó (BR-05a); chọn sản phẩm đã có barcode thì bị chặn, nêu "Sản phẩm đã có mã vạch, sửa trong Sửa sản phẩm".
  - UC19-11 (vòng 7): Given mất mạng khi bấm Lưu, When có lỗi, Then form giữ nguyên, bấm "Thử lại" khi có mạng tạo đúng 1 sản phẩm (BR-05b).
  - UC19-12 (vòng 7): Given mã quét đang tạo trùng với barcode vừa được người khác tạo, When lưu, Then báo trùng kèm nút mở sản phẩm đó (UC19-5).
  - UC19-13 (vòng 8, thay đổi): Given quét tem cân (EAN-13 tiền tố cấu hình) mà cửa hàng chưa có hàng cân đó, When quét, Then báo "Không tìm thấy hàng cân mã NNNNN" và KHÔNG mở form tạo với tem cân làm barcode (tem cân đổi theo từng gói); cửa hàng chưa bật mã cân thì xử lý như barcode thường.
  - UC19-14 (vòng 8): Given Staff cờ bật tạo sản phẩm từ mã lạ, When lưu, Then `approval_status` = Pending, hiện ở danh sách "Chờ duyệt" của Admin và "Tôi đã tạo" của Staff (UC-29).
  - UC19-15 (vòng 8): Given Admin tạo từ mã lạ, When lưu, Then `approval_status` = Approved.
  - UC19-1: Given quét EAN-13 chưa có trong hệ thống, When bấm Tạo sản phẩm mới, Then form mở với barcode điền sẵn đúng chuỗi quét.
  - UC19-2: Given lưu hợp lệ, When quét lại đúng mã bao bì đó, Then ra sản phẩm vừa tạo, có `code` SPxxxxxx riêng.
  - UC19-3: Given quét barcode đã gắn cho sản phẩm khác, When vào luồng này, Then không mở form tạo mà mở thông tin sản phẩm hiện có.
  - UC19-4: Given Staff cờ tắt, When quét mã lạ, Then không có nút tạo; chỉ thấy "Không tìm thấy sản phẩm, báo chủ cửa hàng".
  - UC19-16 (GĐ11): Given form tạo nhanh từ mã lạ, When xem, Then có ô "Hạn sử dụng" tùy chọn (thu gọn, mặc định trống, không bắt buộc); bỏ trống thì lưu được, `expiry_date` null; nhập 01/12/2026 thì lưu đúng ngày (BR-74). Bao bì chỉ ghi tháng/năm thì người nhập tự chọn ngày cuối tháng (Q-25).
  - UC19-5: Given hai nhân viên cùng tạo sản phẩm với một barcode, When cả hai lưu, Then người thứ hai nhận lỗi trùng; DB chỉ có 1 sản phẩm.
  - UC19-6: Given mã quét có ký tự không hợp lệ hoặc dài > 14 ký tự (mã QR lạ như URL), When lưu làm barcode, Then báo "Mã không hợp lệ làm barcode".
  - UC19-7: Given quét tem nội bộ dạng `TH01:SP...` không tồn tại, When vào luồng tạo, Then không cho dùng làm barcode (chứa dấu `:`).

#### UC-20 Nhập mã thủ công và dán mã (Web, App)
- Màn quét app (vòng 8) có ba nút phụ cạnh camera: "Nhập mã", "Dán mã", "Tải ảnh lên" (UC-21).
- Dán mã (F35): 1) Người dùng sao chép mã ở nơi khác (tin nhắn, ghi chú, bảng tính, trang web). 2) Màn quét > "Dán mã". 3) App đọc văn bản trong bộ nhớ tạm, chuẩn hóa (bỏ khoảng trắng đầu/cuối; nhiều dòng thì lấy dòng không rỗng đầu tiên), điền vào ô Nhập mã và tìm ngay như bước 4 bên dưới. Chỉ đọc khi người dùng bấm nút, không tự đọc nền. iOS có thể hiện hộp xin phép dán của hệ điều hành. Bộ nhớ tạm chứa ảnh (không phải văn bản) thì báo "Không có văn bản để dán, hãy dùng Tải ảnh lên". Trên web đã dán được vào ô tìm bằng Ctrl+V sẵn.
- Dùng khi camera hỏng, bị từ chối quyền hoặc mã mờ. Luồng: 1) Màn quét > "Nhập mã". 2) Gõ `code`, barcode, nội dung tem hoặc (trên app) một phần tên sản phẩm. 3) Bấm Tìm (hoặc Enter). 4) Kết quả xử lý như UC-15 (cùng đường vào giỏ/tạo mới).
- TCCN:
  - UC20-1: Given camera bị từ chối quyền, When mở màn quét, Then thấy hướng dẫn cấp quyền và nút "Nhập mã" dùng được ngay.
  - UC20-2: Given nhập `SP000123`, `TH01:SP000123` (đúng cửa hàng đang chọn) hoặc barcode đúng, When Tìm, Then ra như quét camera (và thêm giỏ nếu ở chế độ Bán hàng).
  - UC20-6: Given nhập `TH02:SP000001` khi đang chọn cửa hàng TH01, When Tìm, Then báo "Tem này thuộc cửa hàng khác (TH02)".
  - UC20-3: Given nhập chuỗi rỗng hoặc chỉ khoảng trắng, When Tìm, Then báo "Vui lòng nhập mã".
  - UC20-4: Given mã không tồn tại, When Tìm, Then "Không tìm thấy sản phẩm".
  - UC20-5: Given có khoảng trắng đầu/cuối hoặc chữ thường, When Tìm, Then vẫn khớp (BR-04).
  - UC20-7: Given sản phẩm không barcode chưa in tem, When nhập `code` hoặc gõ tên ở màn Nhập mã, Then ra sản phẩm (gõ tên hiện danh sách để chọn) và thêm giỏ được (BR-04a).
  - UC20-8 (vòng 8): Given bộ nhớ tạm chứa `8934563138164`, When bấm "Dán mã", Then mã điền vào ô và tự tra, ra đúng sản phẩm như quét.
  - UC20-9 (vòng 8): Given bộ nhớ tạm chứa `TH01:SP000001` (đúng cửa hàng đang chọn) hoặc tem cân hợp lệ, When Dán mã, Then xử lý như UC20-2 / UC-32; chứa `TH02:SP000001` thì báo "Tem này thuộc cửa hàng khác (TH02)".
  - UC20-10 (vòng 8): Given bộ nhớ tạm trống, When Dán mã, Then báo "Bộ nhớ tạm trống", không tra cứu, không crash.
  - UC20-11 (vòng 8): Given bộ nhớ tạm có chuỗi dài > 100 ký tự hoặc nhiều dòng, When Dán mã, Then dài quá 100 thì báo "Nội dung dán không phải mã"; nhiều dòng thì chỉ lấy dòng không rỗng đầu tiên.
  - UC20-12 (vòng 8): Given bộ nhớ tạm có khoảng trắng/chữ thường (`  sp000001 `), When Dán mã, Then vẫn khớp (BR-04).
  - UC20-13 (vòng 8): Given mất mạng và có danh mục offline hợp lệ, When Dán mã hoặc Nhập mã, Then tra trên danh mục offline (UC-30).
  - UC20-14 (vòng 8): Given bộ nhớ tạm chứa ảnh, When Dán mã, Then báo "Không có văn bản để dán, hãy dùng Tải ảnh lên".

#### UC-21 Quét mã từ ảnh tải lên (App)
- Vòng 8: nút đổi tên "Tải ảnh lên". Nhận ảnh JPEG/PNG/WebP/HEIC, tối đa 10 MB, từ thư viện ảnh hoặc từ trình chọn tệp (Android/iOS Tệp: ảnh lưu từ tin nhắn, tải về...). Giải mã ngay trên máy (không gửi ảnh lên máy chủ); ảnh lớn được thu nhỏ trước khi giải mã. Chỉ lấy ảnh, không nhận PDF.
- Dùng khi camera trực tiếp không đọc được. Luồng: 1) Màn quét > "Tải ảnh lên". 2) Chọn ảnh trong thư viện hoặc tệp (hoặc chụp bằng ứng dụng camera hệ thống). 3) App giải mã QR/barcode trong ảnh. 4) Một mã: xử lý như UC-15. Nhiều mã: hiện danh sách để chọn (mặc định chỉ lấy mã đầu tiên nếu một; CH-15).
- TCCN:
  - UC21-1: Given ảnh chứa rõ tem QR, When chọn ảnh, Then ra đúng sản phẩm.
  - UC21-2: Given ảnh chứa barcode EAN-13 rõ, When chọn ảnh, Then ra đúng sản phẩm.
  - UC21-3: Given ảnh không có mã, When chọn ảnh, Then báo "Không đọc được mã trong ảnh", ở lại màn quét.
  - UC21-4: Given ảnh có 2 mã, When chọn ảnh, Then hiện danh sách 2 mã để chọn.
  - UC21-5: Given từ chối quyền truy cập ảnh, When bấm Tải ảnh lên, Then báo cách cấp quyền hoặc cho chọn từ trình chọn tệp, không crash.
  - UC21-6 (vòng 8): Given ảnh > 10 MB hoặc định dạng không hỗ trợ (PDF), When chọn, Then báo "Ảnh quá lớn (tối đa 10 MB)" / "Chỉ hỗ trợ ảnh JPEG, PNG, WebP, HEIC", ở lại màn quét.
  - UC21-7 (vòng 8): Given ảnh chọn từ trình chọn tệp chứa tem QR hợp lệ, When chọn, Then ra đúng sản phẩm như UC21-1.
  - UC21-8 (vòng 8): Given ảnh chứa tem cân hợp lệ hoặc tem cửa hàng khác, When chọn, Then xử lý như quét (UC-32 / UC13-7).
  - UC21-9 (vòng 8): Given mất mạng và có danh mục offline, When tải ảnh chứa barcode, Then giải mã trên máy và tra offline (UC-30).

### Nhóm D: Hóa đơn và tồn (Web)

#### UC-22 Xem danh sách, chi tiết hóa đơn; hủy hóa đơn
- Luồng xem: 1) Hóa đơn > bộ lọc ngày, người bán, trạng thái, tìm theo mã. 2) Chọn dòng xem chi tiết. App: Staff xem hóa đơn của mình trong ngày.
- Luồng hủy (Admin): 1) Chi tiết > Hủy hóa đơn. 2) Nhập lý do (bắt buộc). 3) Xác nhận. 4) Trạng thái thành Cancelled, tồn được cộng lại.
- TCCN:
  - UC22-1: Given Admin, When lọc theo ngày/người bán, Then danh sách đúng và có tổng cộng của các hóa đơn Completed.
  - UC22-7: Given Admin quản lý cả A và B, When đang chọn A, Then danh sách hóa đơn chỉ gồm hóa đơn của A.
  - UC22-2: Given Staff trên app, When xem lịch sử, Then chỉ thấy hóa đơn của mình, trong ngày hiện tại (giờ VN).
  - UC22-3: Given hóa đơn Completed, When Admin hủy kèm lý do, Then trạng thái Cancelled, tồn mỗi món tăng đúng số lượng đã bán, hóa đơn không bị xóa.
  - UC22-4: Given hóa đơn đã hủy, When hủy lần nữa, Then bị từ chối.
  - UC22-5: Given thiếu lý do, When xác nhận hủy, Then báo lỗi, không hủy.
  - UC22-6: Given Staff, When gọi API hủy, Then 403.

#### UC-23 Xem và điều chỉnh tồn kho (Web)
- Luồng: 1) Sản phẩm > cột Tồn; lọc "Hết/âm/sắp hết" (ngưỡng mặc định <= 5, CH-16). 2) Chọn "Điều chỉnh tồn" > nhập số tồn mới + lý do. 3) Lưu, ghi lịch sử.
- TCCN:
  - UC23-1: Given Admin, When điều chỉnh tồn A từ 7 lên 10 với lý do, Then tồn = 10, sổ tồn có dòng `Adjust` (+3, trước 7, sau 10, lý do, người, giờ) và nhật ký có bản ghi thành công (BR-20, BR-48).
  - UC23-2: Given thiếu lý do hoặc tồn mới không phải số nguyên, When lưu, Then báo lỗi.
  - UC23-3: Given Staff, When gọi API, Then 403.
  - UC23-4: Given tồn âm do bán vượt (BR-18), When lọc "Hết/âm", Then sản phẩm xuất hiện, tô cảnh báo.
  - UC23-5: Given Admin điều chỉnh với tồn mới bằng tồn hiện tại, When lưu, Then báo "Tồn không thay đổi", không ghi dòng sổ.

#### UC-27 Xem sổ tồn (lịch sử biến động tồn) (Web, Admin)
- Luồng: 1) Sản phẩm > chi tiết sản phẩm > tab "Lịch sử tồn" (một sản phẩm), hoặc menu Kho > "Sổ tồn" (toàn cửa hàng đang chọn). 2) Lọc: sản phẩm (tên/mã/barcode), loại biến động (Tồn ban đầu, Bán, Hủy hóa đơn, Điều chỉnh), khoảng thời gian (mặc định 30 ngày), người thực hiện, mã hóa đơn. 3) Danh sách mới nhất trước, phân trang: thời điểm, sản phẩm, loại, thay đổi (+/-), tồn trước, tồn sau, tham chiếu (bấm mã hóa đơn mở chi tiết), người.
- Chỉ xem, không sửa/xóa. Staff không có màn này (chỉ xem tồn hiện tại trên app).
- TCCN:
  - UC27-1: Given sản phẩm A tạo với tồn 10, When xem tab Lịch sử tồn, Then có dòng `Initial` +10, trước 0, sau 10.
  - UC27-2: Given bán A x3 qua hóa đơn HD...-0001, When xem sổ, Then có dòng `Sale` -3, trước 10, sau 7, tham chiếu đúng mã hóa đơn và người bán.
  - UC27-3: Given hóa đơn đó bị hủy, When xem sổ, Then có thêm dòng `SaleCancel` +3, trước 7, sau 10; dòng `Sale` cũ vẫn còn.
  - UC27-4: Given hóa đơn có A ở hai dòng (x2 và x1), When lưu, Then sổ có một dòng `Sale` -3 (BR-20b).
  - UC27-5: Given nhiều biến động, When cộng số thay đổi của A, Then bằng tồn hiện tại của A, và mỗi dòng có tồn sau = tồn trước + thay đổi, dòng sau có tồn trước = tồn sau của dòng liền trước.
  - UC27-6: Given lọc loại "Bán" và khoảng thời gian, When áp dụng, Then chỉ hiện dòng khớp cả hai điều kiện; lọc theo người thực hiện cho đúng nhân viên.
  - UC27-7: Given sản phẩm đã xóa mềm, When xem sổ toàn cửa hàng, Then dòng sổ của nó vẫn hiện (kèm nhãn "Đã xóa").
  - UC27-8: Given Staff, When gọi API sổ tồn, Then 403. Given Admin cửa hàng A, When gọi API sổ tồn của cửa hàng B, Then 403/404.
  - UC27-9: Given bán lưu lỗi (rollback), When xem sổ, Then không có dòng sổ nào cho lần bán đó (cùng giao dịch).
  - UC27-10: Given sản phẩm `track_stock` tắt, When bán, Then không có dòng sổ.

#### UC-28 Xem nhật ký thao tác (Web, Admin/SuperAdmin)
- Luồng: 1) Menu Hệ thống > "Nhật ký thao tác". 2) Lọc: khoảng thời gian (mặc định 24 giờ gần nhất), người dùng (tên đăng nhập, kể cả tên gõ sai), nhóm hành động (Đăng nhập, Tài khoản, Nhân viên, Cửa hàng, Sản phẩm/danh mục/đơn vị, Hóa đơn, Tồn kho, Bảo mật, Hệ thống `System` cho lỗi 5xx; tổng 9 nhóm), kết quả (Thành công/Thất bại), mức (Info/Warning/Error), nguồn (Web/App), từ khóa (mã đối tượng, mã lỗi). 3) Danh sách mới nhất trước, phân trang. 4) Bấm một dòng xem chi tiết (giá trị trước/sau, mã lỗi, IP).
- Chỉ xem, không sửa/xóa. Phạm vi theo BR-52.
- TCCN:
  - UC28-1: Given Admin sửa giá sản phẩm A từ 5.000 lên 6.000, When xem nhật ký, Then có bản ghi Success "Sửa sản phẩm" với chi tiết giá 5.000 -> 6.000, người, giờ, nguồn.
  - UC28-2: Given đăng nhập sai mật khẩu (chưa chọn cửa hàng), When SuperAdmin xem nhật ký hệ thống, Then có bản ghi Failure nhóm Đăng nhập mức Warning, không gắn cửa hàng, tên đăng nhập đã gõ, IP; không chứa mật khẩu. Admin thường (kể cả Admin của cửa hàng mà tài khoản đó thuộc về) không thấy bản ghi này.
  - UC28-3: Given đăng nhập bằng tên đăng nhập không tồn tại, When SuperAdmin xem nhật ký hệ thống, Then có bản ghi Failure (không gắn cửa hàng); Admin thường không thấy bản ghi này.
  - UC28-14: Given lỗi 500 khi lưu hóa đơn, When xem nhật ký, Then bản ghi mức Error nhóm `System`; lọc nhóm `System` chỉ ra các lỗi 5xx.
  - UC28-15: Given Admin tắt theo dõi tồn của sản phẩm A đang tồn 7, When lưu, Then tồn A = 0, sổ tồn có dòng `Adjust` -7 (trước 7, sau 0, lý do "Tắt theo dõi tồn"); sổ vẫn thỏa BR-20a (xem BR-16a).
  - UC28-4: Given Staff gọi API cần quyền Admin (403), When xem nhật ký, Then có bản ghi Failure nhóm Bảo mật với người dùng, hành động bị từ chối, mã lỗi 403.
  - UC28-5: Given Staff cửa hàng A truy cập sản phẩm cửa hàng B, When xem nhật ký, Then có bản ghi nhóm Bảo mật mức Warning gắn cửa hàng A (cửa hàng của người thực hiện); Admin của A và SuperAdmin thấy; Admin của B không thấy.
  - UC28-6: Given lưu hóa đơn lỗi nghiệp vụ (giá lệch) hoặc lỗi 500, When xem nhật ký, Then có bản ghi Failure mức Warning/Error kèm mã lỗi; thao tác chính vẫn trả lỗi đúng như thiết kế.
  - UC28-7: Given đăng xuất, tạo nhân viên, hủy hóa đơn, điều chỉnh tồn, chuyển nhân viên, When xem nhật ký, Then mỗi thao tác có đúng 1 bản ghi Success.
  - UC28-8: Given tra cứu mã thành công hoặc xem danh sách, When xem nhật ký, Then không có bản ghi (BR-48).
  - UC28-9: Given lọc kết quả = Thất bại và khoảng thời gian, When áp dụng, Then chỉ hiện bản ghi khớp; lọc theo người dùng đúng.
  - UC28-10: Given Staff, When gọi API nhật ký, Then 403 (và chính lần gọi này được ghi nhật ký).
  - UC28-11: Given Admin của A, When xem nhật ký đang chọn A, Then không thấy bản ghi của cửa hàng B.
  - UC28-12: Given ghi nhật ký gặp lỗi (ví dụ DB nhật ký lỗi), When thao tác chính (bán hàng), Then vẫn hoàn tất bình thường.
  - UC28-13: Given bản ghi nhật ký, When tìm cách sửa/xóa qua API/giao diện, Then không có chức năng; gọi API sửa/xóa trả 405/403.

### Nhóm E: Đa cửa hàng (Web, App)

#### UC-24 Chọn / đổi cửa hàng đang làm việc (Web, App)
- Tác nhân: Admin/SuperAdmin thuộc nhiều cửa hàng. Tiền: đã xác thực mật khẩu.
- Luồng chính (sau đăng nhập): 1) Hiện danh sách cửa hàng được gán (tên, trạng thái). 2) Chọn một cửa hàng. 3) Hệ thống cấp token gắn `store_id`, vào màn hình chính; tên cửa hàng hiện trên thanh tiêu đề.
- Luồng đổi cửa hàng: 1) Bấm tên cửa hàng ở thanh tiêu đề > "Đổi cửa hàng". 2) Chọn cửa hàng khác. 3) Nếu app còn giỏ hàng chưa thanh toán thì hỏi xác nhận và xóa giỏ (BR-43). 4) Màn hình tải lại dữ liệu cửa hàng mới.
- Mỗi lần đăng nhập luôn hiện màn chọn khi thuộc nhiều cửa hàng, cửa hàng dùng gần nhất được đánh dấu/chọn sẵn (CH-24 đã chốt). Khi phiên còn hiệu lực (mở lại app, không đăng nhập lại) thì giữ nguyên cửa hàng đang chọn.
- TCCN:
  - UC24-1: Given Admin thuộc A, B, When đăng nhập, Then thấy đúng A và B; chọn A thì mọi danh sách (sản phẩm, danh mục, hóa đơn, nhân viên) là của A.
  - UC24-7: Given đã dùng cửa hàng B lần trước, When đăng nhập lại, Then vẫn hiện màn chọn với B được đánh dấu; Given phiên còn hiệu lực, When mở lại app, Then vào thẳng B không hiện màn chọn.
  - UC24-2: Given đang ở A, When đổi sang B, Then dữ liệu hiển thị chuyển sang B, không còn dữ liệu của A trên màn hình.
  - UC24-3: Given app có giỏ 2 món ở A, When đổi sang B, Then hiện cảnh báo; đồng ý thì giỏ trống, hủy thì ở lại A.
  - UC24-4: Given Admin không thuộc cửa hàng C, When gọi API đổi sang C, Then 403.
  - UC24-5: Given cửa hàng đang ngưng hoạt động, When Admin xem danh sách chọn, Then cửa hàng đó hiện nhãn "Ngưng hoạt động"; chọn vào chỉ xem được, không bán được.
  - UC24-6: Given đã đổi sang B, When dùng token cũ của A gọi API dữ liệu A, Then token cũ vẫn chỉ hợp lệ cho A cho đến khi hết hạn (hoặc bị thu hồi khi đổi); không có chuyện token A đọc được dữ liệu B.

#### UC-25 Quản lý cửa hàng và Admin (Web, chỉ SuperAdmin)
- Tác nhân: SuperAdmin.
- Luồng tạo cửa hàng: 1) Hệ thống > Cửa hàng > Thêm. 2) Nhập tên*, mã cửa hàng `store_code`* (duy nhất, 2-10 ký tự A-Z/0-9, không sửa sau khi lưu), địa chỉ, SĐT. 3) Lưu. Cửa hàng mới chưa có Admin nào cho đến khi gán.
- Luồng thêm Admin: 1) Cửa hàng > chọn cửa hàng > Quản trị viên > Thêm. 2) Chọn Admin hiện có theo tên đăng nhập (gán thêm cửa hàng) hoặc tạo Admin mới (họ tên, tên đăng nhập, email, mật khẩu tạm; chọn vai trò Admin hoặc SuperAdmin). 3) Lưu.
- Luồng gỡ Admin: chọn Admin > Gỡ khỏi cửa hàng (xác nhận).
- Luồng ngưng/mở lại cửa hàng: chọn cửa hàng > Ngưng hoạt động (BR-44).
- TCCN:
  - UC25-1: Given SuperAdmin, When tạo cửa hàng "Tạp hóa B" mã `TH02`, Then xuất hiện trong danh sách cửa hàng; rỗng dữ liệu (không có sản phẩm/danh mục); chưa có Admin cho đến khi gán.
  - UC25-2: Given thiếu tên hoặc `store_code` sai định dạng (ký tự thường/đặc biệt, < 2 hoặc > 10 ký tự), When lưu, Then báo lỗi.
  - UC25-10: Given `store_code` đã tồn tại (không phân biệt hoa/thường), When lưu, Then báo trùng.
  - UC25-11: Given cửa hàng đã tạo, When sửa, Then trường `store_code` bị khóa; gửi API đổi thì bị từ chối.
  - UC25-3: Given SuperAdmin, When gán Admin2 (đã tồn tại) vào A, Then Admin2 thấy A trong danh sách chọn cửa hàng và thấy đúng dữ liệu A.
  - UC25-4: Given SuperAdmin tạo Admin mới cho A, When Admin mới đăng nhập, Then chỉ thấy A và không có menu quản lý cửa hàng/Admin.
  - UC25-12: Given email đã dùng bởi Admin khác (không phân biệt hoa/thường), When tạo Admin, Then báo trùng.
  - UC25-5: Given Admin2 thuộc A, B, When SuperAdmin gỡ Admin2 khỏi A, Then Admin2 chỉ còn thấy B, token đang dùng cho A bị thu hồi.
  - UC25-6: Given A chỉ còn 1 Admin, When gỡ/khóa Admin đó, Then bị từ chối (BR-40). Given chỉ còn 1 SuperAdmin hoạt động, When khóa hoặc hạ quyền, Then bị từ chối (BR-46).
  - UC25-7: Given Admin thường, When mở menu hoặc gọi API tạo/sửa/ngưng cửa hàng, tạo/gán/gỡ Admin, Then không có menu trên web và API trả 403.
  - UC25-8: Given ngưng cửa hàng A, When Staff của A đăng nhập hoặc đang dùng, Then bị chặn (đăng nhập báo ngưng; phiên đang chạy bị 403 ở lần gọi kế tiếp); hóa đơn cũ của A vẫn xem được bởi Admin của A.
  - UC25-9: Given Staff, When gọi API tạo cửa hàng hoặc gán Admin, Then 403.
  - UC25-13: Given SuperAdmin không được gán vào cửa hàng B, When mở dữ liệu nghiệp vụ của B (sản phẩm, hóa đơn), Then 403/404; chỉ thấy thông tin quản trị của B (tên, mã, trạng thái, danh sách Admin).

#### UC-26 Chuyển nhân viên sang cửa hàng khác (Web)
- Tác nhân: Admin/SuperAdmin quản lý cả cửa hàng nguồn và cửa hàng đích.
- Luồng chính: 1) Chọn cửa hàng nguồn > Nhân viên > chọn nhân viên > "Chuyển cửa hàng". 2) Chọn cửa hàng đích (chỉ liệt kê cửa hàng mình quản lý, trừ cửa hàng hiện tại). 3) Xác nhận (hiện cảnh báo: phiên bị đăng xuất, cờ quyền đặt lại về tắt). 4) Hệ thống đổi cửa hàng của nhân viên (BR-45).
- TCCN:
  - UC26-1: Given Staff nv1 thuộc A, Admin quản lý A và B, When chuyển nv1 sang B, Then nv1 không còn trong danh sách nhân viên của A, xuất hiện trong B; lần đăng nhập sau chỉ thấy dữ liệu B.
  - UC26-2: Given nv1 đang đăng nhập trên app, When bị chuyển, Then lần gọi API/refresh kế tiếp bị 401 và phải đăng nhập lại.
  - UC26-3: Given nv2 có cờ `can_manage_products` bật, When chuyển sang B, Then cờ tắt ở B.
  - UC26-4: Given hóa đơn nv1 đã bán ở A, When xem hóa đơn ở A sau khi chuyển, Then vẫn ghi người bán nv1; hóa đơn không xuất hiện ở B.
  - UC26-5: Given Admin chỉ quản lý A, When chọn cửa hàng đích C không được gán, Then C không có trong danh sách; gọi API thì 403.
  - UC26-6: Given nv1 có giỏ hàng chưa lưu trên máy, When đăng nhập lại sau khi chuyển, Then giỏ cũ bị xóa (giỏ gắn cửa hàng cũ, BR-43).
  - UC26-7: Given cửa hàng đích đang ngưng hoạt động, When chuyển, Then bị từ chối.
  - UC26-8: Given Staff, When gọi API chuyển cửa hàng, Then 403.

### Nhóm F: Vòng 8 (duyệt sản phẩm, offline, ảnh, mã cân)

#### UC-29 Duyệt/từ chối sản phẩm do Staff tạo (Web Admin; App Staff xem trạng thái)
- Tác nhân: Admin/SuperAdmin (duyệt), Staff cờ bật (xem trạng thái). Quy tắc: BR-58..BR-63.
- Luồng duyệt: 1) Web > Sản phẩm > bộ lọc "Chờ duyệt" (hoặc bấm thẻ "Chờ duyệt: N" ở Tổng quan). 2) Mở dòng, xem tên, ảnh, giá, barcode, người tạo, giờ tạo. 3) Sửa nếu cần, nhập giá nhập. 4) "Duyệt" (hoặc tích nhiều dòng > "Duyệt đã chọn").
- Luồng từ chối: 1) Mở sản phẩm Chờ duyệt > "Từ chối". 2) Nhập lý do (bắt buộc). 3) Xác nhận.
- Luồng Staff: App > Sản phẩm > "Tôi đã tạo": mỗi dòng có trạng thái (Chờ duyệt / Đã duyệt / Bị từ chối + lý do).
- TCCN:
  - UC29-1: Given Staff cờ bật tạo sản phẩm trên app, When xem trên web, Then sản phẩm có trạng thái "Chờ duyệt" và xuất hiện ở bộ lọc "Chờ duyệt"; Tổng quan hiện đúng số lượng.
  - UC29-2: Given Admin tạo sản phẩm (web hoặc app), When lưu, Then trạng thái "Đã duyệt", không vào danh sách chờ.
  - UC29-3: Given sản phẩm Chờ duyệt, When Staff quét, thêm giỏ, thanh toán, Then bán bình thường, hóa đơn và tồn đúng; thẻ quét có nhãn "Chờ duyệt".
  - UC29-4: Given sản phẩm Chờ duyệt, When Admin sửa giá bán rồi Duyệt, Then trạng thái "Đã duyệt", giá mới áp dụng cho lần quét sau, hóa đơn đã bán giữ giá cũ, nhãn "Chờ duyệt" biến mất; nhật ký ghi người tạo, người duyệt, giá.
  - UC29-5: Given Admin Từ chối không nhập lý do, When xác nhận, Then báo lỗi, giữ Chờ duyệt.
  - UC29-6: Given Admin Từ chối kèm lý do, When xác nhận, Then trạng thái Rejected; quét mã của nó báo "Không tìm thấy sản phẩm"; không hiện trong danh sách thường; Staff thấy "Bị từ chối" kèm lý do ở "Tôi đã tạo"; hóa đơn cũ vẫn hiện tên/giá.
  - UC29-7: Given sản phẩm bị từ chối có barcode X, When Staff tạo sản phẩm mới cùng barcode X, Then tạo được (BR-07 giải phóng mã).
  - UC29-8: Given chọn 3 sản phẩm Chờ duyệt, When "Duyệt đã chọn", Then cả 3 thành Đã duyệt, có 3 bản ghi nhật ký.
  - UC29-9: Given Staff (cờ bật hoặc tắt), When gọi API duyệt/từ chối, Then 403 và có bản ghi nhật ký Bảo mật.
  - UC29-10: Given hai Admin cùng duyệt một sản phẩm, When cả hai xác nhận, Then một thành công, người kia nhận "Sản phẩm không ở trạng thái chờ duyệt".
  - UC29-11: Given sản phẩm Chờ duyệt nằm trong giỏ Staff, When Admin từ chối rồi Staff Thanh toán, Then báo món không còn bán, yêu cầu bỏ khỏi giỏ (BR-63).
  - UC29-12: Given Admin cửa hàng B, When gọi API duyệt sản phẩm Chờ duyệt của cửa hàng A, Then 404 (BR-42).
  - UC29-13: Given sản phẩm Chờ duyệt, When Staff mở form sửa, Then không thấy giá nhập; sửa tên/giá thì lưu được và vẫn Chờ duyệt.
  - UC29-14: Given sản phẩm Chờ duyệt, When Admin hoặc Staff thử In tem, Then UI ẩn nút, API 422 "Sản phẩm chưa được duyệt" (BR-06c); sau duyệt in được (nếu không có barcode).

#### UC-30 Tra giá offline (App)
- Tác nhân: Staff, Admin, SuperAdmin trên app. Quy tắc: BR-64..BR-68. Không bán/tạo/sửa offline.
- Luồng chuẩn bị (tự động): 1) Đăng nhập/chọn cửa hàng khi có mạng. 2) App tải danh mục offline (lần đầu toàn bộ, sau đó gia tăng, BR-66). 3) Hiển thị "Đã tải N sản phẩm, cập nhật HH:mm" ở màn Tài khoản.
- Luồng tra: 1) Mất mạng (hoặc API > 3 giây). 2) Màn quét hiện dải "Đang offline, giá cập nhật lúc ...". 3) Quét/nhập/dán/tải ảnh/tìm tên như online. 4) Thẻ thông tin hiện tên, giá, đơn vị, nhãn "Giá offline"; không có tồn; nút "Thêm vào giỏ" vô hiệu "Cần kết nối mạng".
- TCCN:
  - UC30-1: Given lần đầu đăng nhập có mạng, When vào màn Quét, Then danh mục được tải, Tài khoản hiện số sản phẩm và giờ cập nhật.
  - UC30-2: Given đã tải danh mục, When tắt mạng và quét barcode `8934563138164`, Then trong <= 1 giây hiện tên, giá, đơn vị, nhãn "Giá offline", không hiện tồn, không hiện giá nhập.
  - UC30-3: Given offline, When quét tem `TH01:SP000001`, nhập `SP000001`, gõ tên "nuoc suoi", Then đều ra sản phẩm (BR-04); tem `TH02:...` báo cửa hàng khác.
  - UC30-4: Given offline, When quét mã không có trong danh mục, Then "Không tìm thấy trong dữ liệu offline (cập nhật lúc ...)", không có nút Tạo sản phẩm.
  - UC30-5: Given offline, When bấm Thêm vào giỏ, Thanh toán, Thêm/Sửa sản phẩm, Điều chỉnh, Then các nút vô hiệu hoặc báo "Cần kết nối mạng"; giỏ có sẵn giữ nguyên.
  - UC30-6: Given danh mục cập nhật lần cuối > 24 giờ, When tra offline, Then hiện cảnh báo vàng "Giá có thể đã cũ" nhưng vẫn tra được.
  - UC30-7: Given danh mục cập nhật lần cuối > 7 ngày, When quét offline, Then không tra, báo "Dữ liệu offline đã quá 7 ngày, hãy kết nối mạng".
  - UC30-8: Given offline, Admin ở nơi khác đổi giá A từ 5.000 lên 6.000, When app có mạng lại, Then trong vòng 1 lần đồng bộ (mở app, foreground > 15 phút, hoặc kéo-để-làm-mới) giá hiển thị 6.000; sản phẩm bị xóa/từ chối biến mất khỏi tra offline.
  - UC30-9: Given đồng bộ bị ngắt giữa chừng (mất mạng/đóng app), When mở lại, Then danh mục cũ còn nguyên, không hỏng/trống; đồng bộ lại thành công sau đó.
  - UC30-10: Given đăng xuất hoặc đổi cửa hàng, When kiểm tra kho cục bộ, Then danh mục của phiên cũ đã xóa; danh mục chỉ chứa cửa hàng đang chọn (không có sản phẩm cửa hàng khác).
  - UC30-11: Given phiên còn hạn và mất mạng, When mở app, Then vào thẳng màn Quét chế độ offline; chưa có phiên thì cần mạng để đăng nhập.
  - UC30-12: Given API trả 403/404 nghiệp vụ (có mạng), When quét, Then báo lỗi như online, KHÔNG chuyển offline; API trả 500 hoặc quá 3 giây thì chuyển offline.
  - UC30-13: Given sản phẩm Chờ duyệt, When tra offline, Then hiện kèm nhãn "Chờ duyệt"; sản phẩm Rejected không có trong danh mục.
  - UC30-14: Given cửa hàng bật mã cân, When offline quét tem cân hợp lệ, Then giải mã và hiện sản phẩm + thành tiền trên tem (chỉ xem, không thêm giỏ).
  - UC30-15: Given Staff bị khóa hoặc chuyển cửa hàng, When mở app có mạng, Then đăng xuất và xóa danh mục offline (BR-65).

#### UC-31 Ảnh sản phẩm (Web, App)
- Tác nhân: Admin, Staff cờ bật. Quy tắc: BR-69..BR-71.
- Luồng web: 1) Form Thêm/Sửa > khu "Ảnh sản phẩm" > "Tải ảnh lên" hoặc kéo-thả. 2) Xem trước. 3) Lưu sản phẩm; ảnh được tải lên. Thay ảnh: chọn ảnh mới. Xóa: nút "Xóa ảnh".
- Luồng app: 1) Form tạo/sửa > "Chụp ảnh" (camera) hoặc "Chọn ảnh" (thư viện). 2) Xem trước, "Chụp lại" được. 3) Lưu: sản phẩm lưu trước, ảnh tải sau (BR-70).
- TCCN:
  - UC31-1: Given Admin web, When tải ảnh JPEG 1 MB cho sản phẩm và lưu, Then danh sách hiện ảnh nhỏ, form xem được ảnh lớn.
  - UC31-2: Given tệp > 5 MB hoặc định dạng không hỗ trợ (PDF, GIF), When tải, Then báo "Ảnh tối đa 5 MB, chỉ JPEG/PNG/WebP", không lưu ảnh; sản phẩm vẫn lưu được không ảnh.
  - UC31-3: Given Staff cờ bật trên app, When bấm Chụp ảnh, chụp và lưu, Then ảnh được nén (cạnh dài <= 1024 px) và tải lên; thẻ quét, kết quả tìm, dòng giỏ, web đều hiện ảnh.
  - UC31-4: Given Staff chọn ảnh từ thư viện (kể cả HEIC trên iOS), When lưu, Then ảnh lưu và hiển thị (HEIC được chuyển JPEG).
  - UC31-5: Given từ chối quyền camera, When bấm Chụp ảnh, Then hiện hướng dẫn cấp quyền, vẫn lưu được sản phẩm không ảnh, không crash.
  - UC31-6: Given mất mạng khi tải ảnh sau khi lưu sản phẩm, When lỗi, Then sản phẩm đã lưu; báo "Chưa tải được ảnh" kèm "Thử lại"; thử lại thành công thì ảnh hiện; không tạo sản phẩm thứ hai.
  - UC31-7: Given sản phẩm có ảnh, When thay ảnh mới, Then mọi nơi hiện ảnh mới; xóa ảnh thì hiện hình mẫu; nhật ký ghi "Thay/Xóa ảnh" không chứa nội dung ảnh.
  - UC31-8: Given Staff cờ tắt, When gọi API tải ảnh, Then 403. Given sản phẩm cửa hàng A, When người dùng cửa hàng B mở đường dẫn ảnh, Then 404; chưa đăng nhập thì 401.
  - UC31-9: Given sản phẩm Chờ duyệt có ảnh, When Admin mở danh sách chờ duyệt, Then thấy ảnh để đối chiếu.
  - UC31-10: Given ảnh gốc 4000x3000 px, When tải lên, Then bản lưu có cạnh dài <= 1024 px và có ảnh nhỏ 200 px dùng ở danh sách/giỏ.
  - UC31-12 (vòng 11): Given máy chủ cấu hình Azure Blob Storage, When tải ảnh sản phẩm, Then ảnh và ảnh nhỏ lưu trên Azure, DB chỉ giữ khóa tệp, ổ đĩa máy chủ không phát sinh tệp mới; hiển thị đúng như UC31-1.
  - UC31-13 (vòng 11): Given môi trường dev chưa có khóa Azure, When tải ảnh, Then ảnh lưu trên ổ đĩa (`./storage/product-images`) và hiển thị bình thường, không báo lỗi cấu hình.
  - UC31-14 (vòng 11): Given ảnh lưu ở Azure, When người dùng cửa hàng khác hoặc chưa đăng nhập mở ảnh, Then 404 / 401 (không truy cập trực tiếp được bằng địa chỉ Azure).
  - UC31-15 (vòng 11): Given app mất mạng và có danh mục offline, When quét/tìm sản phẩm có ảnh, Then thẻ thông tin hiện đủ tên, giá, đơn vị; ô ảnh hiện "Không có ảnh", không báo lỗi; có mạng lại thì ảnh hiện.
  - UC31-17 (vòng 11): Given sản phẩm có ảnh trên Azure, When Admin/Staff thay ảnh mới hoặc xóa ảnh, Then blob cũ (ảnh và ảnh nhỏ) bị xóa ngay khỏi Azure; thay thì chỉ còn ảnh mới, xóa thì không còn blob nào.
  - UC31-18 (vòng 11): Given người dùng đúng cửa hàng, When mở sản phẩm có ảnh, Then API trả link SAS chỉ đọc hết hạn khoảng 10 phút; Given link đã quá hạn hoặc truy cập trực tiếp địa chỉ blob không kèm SAS, Then bị từ chối, không xem được ảnh.
  - UC31-19 (vòng 11): Given sản phẩm có ảnh chỉ nằm trên ổ đĩa và môi trường đã bật Azure, When xem, Then hiện "Không có ảnh"; chụp/tải ảnh mới thì lưu lên Azure và hiển thị bình thường. Given môi trường dev không có khóa Azure, Then ảnh ổ đĩa vẫn hiển thị như cũ.
  - UC31-16 (vòng 11): Given Azure tạm không truy cập được khi tải ảnh, When lưu sản phẩm, Then sản phẩm vẫn lưu; báo "Chưa tải được ảnh" kèm "Thử lại" (như UC31-6).
  - UC31-11: Given sản phẩm xóa mềm, When xem danh sách và hóa đơn cũ, Then không có ảnh trong danh sách; hóa đơn cũ hiển thị bình thường.

#### UC-32 Cấu hình và quét tem cân (Web cấu hình, App quét)
- Tác nhân: Admin/SuperAdmin (cấu hình, gán mã hàng cân), mọi người dùng app (quét). Quy tắc: BR-53..BR-57. Giả định: cửa hàng dùng cân điện tử in tem EAN-13 có giá tiền; layout chốt ở CH-37.
- Luồng cấu hình: 1) Web > Cửa hàng > Cài đặt mã cân. 2) Bật; chọn tiền tố (20-29, mặc định 20) và đơn vị giá (1/10/100 đ, mặc định 1). 3) Lưu. 4) Mở sản phẩm (ví dụ "Thịt heo") > nhập "Mã hàng cân" 5 chữ số trùng mã hàng (PLU) đã cài trên cân > Lưu.
- Luồng quét: 1) App màn Quét > hướng camera vào tem cân (hoặc Nhập/Dán/Tải ảnh). 2) App tra barcode trực tiếp, không có thì giải mã (BR-54). 3) Thẻ thông tin: tên sản phẩm, "Thành tiền theo tem: 45.000 đ". 4) Chế độ Bán hàng: "Thêm vào giỏ" thêm dòng x1 = 45.000 (BR-55).
- Dữ liệu mẫu (mã hàng 00123 "Thịt heo", tiền tố 20, đơn vị giá 1): `2000123450001` = 45.000 đ; `2000123450009` sai chữ số kiểm tra; `2000999450006` mã hàng 00999 chưa có; `2000123000008` giá 0.
- TCCN:
  - UC32-1: Given Admin, When bật mã cân, đặt mã hàng cân 00123 cho "Thịt heo" và lưu, Then lưu được; sản phẩm tự tắt theo dõi tồn (BR-56); thay đổi cấu hình có trong nhật ký.
  - UC32-2: Given mã hàng cân không đủ 5 chữ số, có chữ cái, hoặc trùng sản phẩm chưa xóa khác của cửa hàng, When lưu, Then báo lỗi từng trường hợp (trùng: "Mã hàng cân đã dùng cho sản phẩm X"); cửa hàng khác dùng cùng 00123 thì được.
  - UC32-3: Given cửa hàng bật mã cân, When quét `2000123450001`, Then thẻ hiện "Thịt heo", thành tiền theo tem 45.000 đ; Thêm vào giỏ ra dòng "Thịt heo" x1 = 45.000, tổng cập nhật.
  - UC32-4: Given quét `2000123450009`, When quét, Then báo "Mã cân không hợp lệ", không thêm giỏ.
  - UC32-5: Given quét `2000999450006` (chưa có sản phẩm 00999), When quét, Then "Không tìm thấy hàng cân mã 00999", không mở form tạo (UC19-13).
  - UC32-6: Given quét `2000123000008`, When quét, Then báo "Tem cân có giá 0", không thêm giỏ.
  - UC32-7: Given giỏ đã có tem 45.000, When quét tem thứ hai cùng sản phẩm (ví dụ `2000123300009` = 30.000 đ), Then giỏ có hai dòng riêng, tổng 75.000 (UC16-9).
  - UC32-8: Given cửa hàng chưa bật (hoặc đã tắt) mã cân, When quét `2000123450001`, Then xử lý như barcode thường: không khớp thì "Không tìm thấy sản phẩm".
  - UC32-9: Given sản phẩm khác có barcode đúng bằng `2000123450001`, When quét, Then ra sản phẩm có barcode đó (ưu tiên khớp trực tiếp, BR-54).
  - UC32-10: Given đơn vị giá = 10 và tem giá trị 04500, When quét, Then thành tiền 45.000 đ.
  - UC32-11: Given hóa đơn có dòng hàng cân, When lưu và xem, Then dòng có tên, đơn giá = thành tiền tem, x1, nhãn "Hàng cân"; tổng đúng; tồn và sổ tồn không đổi; đổi giá bán tham khảo hoặc cấu hình sau đó không đổi hóa đơn cũ.
  - UC32-12: Given Staff, When gọi API đổi cấu hình mã cân, Then 403. Admin B không đổi cấu hình/mã hàng cân của cửa hàng A (404).
  - UC32-13: Given tìm sản phẩm hàng cân theo tên, When xem thẻ, Then "Thêm vào giỏ" vô hiệu kèm "Quét tem cân".
  - UC32-14: Given web ô tìm sản phẩm, When dán `2000123450001` (cửa hàng đã bật), Then ra sản phẩm "Thịt heo" kèm "Thành tiền theo tem 45.000 đ"; không có thao tác bán trên web.

Tổng: 32 use case, đều thuộc MVP (F21-F26 là Sau MVP, chưa viết use case). UC-24, 25, 26 thêm do đa cửa hàng; UC-27, 28 thêm do vòng 3 (sổ tồn, nhật ký thao tác); UC-29..32 thêm do vòng 8 (duyệt sản phẩm, tra giá offline, ảnh, mã cân). F19 và F27 đã chuyển vào MVP; UC-20, 21 mở rộng (dán mã, tải ảnh lên).

## 6. Yêu cầu phi chức năng tối thiểu (để tester/dev dùng)
- Thao tác quét trả kết quả <= 2 giây trên mạng LAN/4G thông thường; API tra cứu theo mã dùng chỉ mục.
- Mọi thông báo, nhãn, lỗi hiển thị bằng tiếng Việt.
- App chạy trên cả Android (emulator gọi API qua `10.0.2.2:5080`) và iOS (CH-17 đã chốt); quét bằng camera, xin quyền camera/thư viện ảnh đúng cách trên cả hai nền tảng. Tiêu chí chấp nhận ở UC-15..21 áp dụng cho cả hai.
- Cách ly dữ liệu giữa cửa hàng là yêu cầu bảo mật: mọi truy vấn lọc theo `store_id` từ token; tester phải kiểm tra truy cập chéo cửa hàng (403/404).
- Tra offline (UC-30) <= 1 giây; danh mục offline hỗ trợ tối thiểu 20.000 sản phẩm/cửa hàng; đồng bộ gia tăng ở mạng 4G < 5 giây cho 500 thay đổi; ảnh tải lên <= 5 MB, tải xong trong <= 10 giây trên 4G.
- Mọi lỗi API trả định dạng thống nhất (mã lỗi + thông điệp) do backend-dev định nghĩa trong docs/04-api-contract.md.

## 7. Dữ liệu mẫu cho test
Cửa hàng A "Tạp hóa A" (`store_code` `TH01`) và B "Tạp hóa B" (`TH02`). SuperAdmin `root` được gán cả A và B; Admin `admin` quản lý cả A và B; Admin `admin2` chỉ quản lý A. QR mẫu: `TH01:SP000001`.
Cửa hàng A: danh mục Đồ uống, Bánh kẹo, Gia vị; đơn vị chai, gói, lon, kg; sản phẩm SP000001 "Nước suối 500ml" 5.000 đ (chai), SP000002 "Mì gói" 4.500 đ (gói) có barcode `8934563138164`, SP000003 "Nước ngọt lon" 12.000 đ (lon). Staff `nv1` (cờ tắt), `nv2` (cờ bật).
Cửa hàng B: sản phẩm SP000001 "Mì gói" 5.000 đ cùng barcode `8934563138164` (để test tách dữ liệu). Staff `nvb1` (cờ tắt).
Vòng 8: cửa hàng A bật mã cân (tiền tố `20`, đơn vị giá 1), SP000004 "Thịt heo" hàng cân, mã hàng cân `00123`, giá tham khảo 130.000 đ/kg (tem mẫu ở UC-32); SP000005 "Bánh quy" do `nv2` tạo, trạng thái Chờ duyệt, có ảnh mẫu; SP000006 do `nv2` tạo và đã bị Admin từ chối (lý do "Sai giá"). Ảnh mẫu: JPEG 1 MB, PNG 6 MB (để test vượt 5 MB), tệp PDF (để test sai định dạng).

## 8. Sau MVP (không làm trong giai đoạn đầu)
Phiếu nhập/nhà cung cấp, báo cáo doanh thu/bán chạy/sắp hết, VietQR, in nhiệt Bluetooth, bán theo cân với số lượng thập phân và mã cân dạng khối lượng (MVP chỉ có mã cân dạng thành tiền), bán/tạo/sửa khi offline và đồng bộ hàng đợi (MVP chỉ có tra giá offline), nhiều ảnh/mỗi sản phẩm, "duyệt lại" sản phẩm bị từ chối, duyệt thay đổi giá do Staff sửa, xuất/lưu trữ nhật ký ra file, cảnh báo tự động từ nhật ký, quy đổi đơn vị, khuyến mãi/giảm giá, khách hàng/công nợ, báo cáo gộp nhiều cửa hàng, sao chép/đồng bộ sản phẩm giữa cửa hàng, chuyển kho, lô/hạn dùng, khôi phục mục xóa mềm trên giao diện, in tem từ app.

## 9. Câu hỏi mở
Câu có tiền tố "ĐÃ CHỐT" trong cột 3 đã được chủ dự án trả lời (xem mục "Trả lời của chủ dự án" cuối file); cột 3 ghi quyết định cuối. Các câu còn lại đang áp dụng phương án mặc định, chủ dự án chỉ cần trả lời nếu muốn khác.

| # | Câu hỏi | Mặc định đang áp dụng | Ảnh hưởng |
|---|---|---|---|
| CH-01 | Một cửa hàng hay nhiều? Có nhiều Admin không? | ĐÃ CHỐT: nhiều cửa hàng, nhiều Admin; Admin quản lý nhiều cửa hàng và chọn cửa hàng khi đăng nhập; dữ liệu tách theo cửa hàng; Staff thuộc 1 cửa hàng | DB (`store_id` mọi bảng nghiệp vụ, bảng gán user-store), phân quyền, UC-24..26, BR-41..46 |
| CH-02 | Phương thức thanh toán? | ĐÃ CHỐT: tiền mặt + chuyển khoản ghi nhận thủ công | UC-17 |
| CH-03 | Quên mật khẩu Admin: có cấu hình được SMTP/email gửi liên kết không? | ĐÃ CHỐT: gửi liên kết qua email (dev dùng mail giả/log ra console) | UC-05, hạ tầng |
| CH-04 | In hóa đơn (máy in nhiệt Bluetooth, hoặc chỉ xem trên màn hình/chia sẻ PDF)? | ĐÃ CHỐT: không in trong MVP, chỉ hiển thị màn thành công | UC-17, GĐ4 |
| CH-05 | Bán khi tồn không đủ: chặn, cảnh báo cho bán, hay cho bán tự do? | ĐÃ CHỐT: cảnh báo, vẫn cho bán, tồn có thể âm | BR-18 |
| CH-06 | Bán theo cân (kg, số lượng thập phân)? | ĐÃ CHỐT: không; số lượng nguyên | BR-27/28/36, kiểu dữ liệu |
| CH-07 | Có VietQR theo tổng tiền? | Không trong MVP | F23 |
| CH-08 | Khổ tem in (50x30 mm cuộn, hay A4 nhiều tem)? Loại máy in tem? | Xem trước dạng lưới, in qua hộp thoại trình duyệt, chọn được 2 khổ: 50x30 mm và A4 lưới 3x8. Vòng 6: chỉ in tem cho sản phẩm không barcode | UC-13, BR-06a |
| CH-09 | Giá thay đổi khi giỏ đang mở: dùng giá cũ hay hỏi xác nhận giá mới? | Hỏi xác nhận giá mới | BR-13, UC17-7 |
| CH-10 | Có làm tròn tổng tiền đến 500/1.000 đ không? | Không | BR-29 |
| CH-11 | Nhân viên có phải đổi mật khẩu lần đăng nhập đầu? | Có | UC-06 |
| CH-12 | Tìm theo tên có cần không dấu không? | Có (PostgreSQL `unaccent`) | UC14-4, DB |
| CH-13 | Giỏ hàng lưu cục bộ khi tắt app? Có hỗ trợ nhiều giỏ treo (giữ đơn) không? | Lưu cục bộ, 1 giỏ, không treo đơn | UC-16 |
| CH-14 | Khi quét barcode lạ, có tra tên/ảnh từ nguồn dữ liệu ngoài (API barcode công cộng) không? | Không, nhập tay | UC-19 |
| CH-15 | Ảnh có nhiều mã: chọn tay hay lấy mã đầu? | Hiện danh sách để chọn | UC-21 |
| CH-16 | Ngưỡng "sắp hết hàng"? Ngưỡng riêng từng sản phẩm hay chung? | Chung, <= 5 | UC-23 |
| CH-17 | Có cần bản iOS không? Máy bán hàng cụ thể (điện thoại/máy POS Android, có máy quét Bluetooth không)? | ĐÃ CHỐT: cả Android và iOS, quét bằng camera | Phạm vi mobile (Flutter build 2 nền tảng, test iOS cần máy Mac/simulator) |
| CH-18 | Staff có được xem hóa đơn của người khác/hóa đơn ngày trước không? | Chỉ của mình, trong ngày | Phân quyền |
| CH-19 | Staff cờ `can_manage_products` có được sửa giá bán không? Hay chỉ Admin sửa giá? | ĐÃ CHỐT: được sửa giá bán (cờ bật = thêm/sửa sản phẩm trừ giá nhập) | Phân quyền |
| CH-22 | Nội dung QR có định danh cửa hàng? | ĐÃ CHỐT: `<store_code>:<code>`, ví dụ `TH01:SP000123`; tem cửa hàng khác thì báo lỗi | BR-02, BR-02a, UC13-7, UC15-9 |
| CH-23 | Staff có chuyển cửa hàng không? | ĐÃ CHỐT: Admin chuyển Staff sang cửa hàng khác mà Admin đó quản lý | BR-45, UC-26 |
| CH-24 | Admin nhiều cửa hàng: đăng nhập có chọn lại cửa hàng? | ĐÃ CHỐT: luôn hiện màn chọn khi đăng nhập, đánh dấu cửa hàng gần nhất; còn phiên thì giữ cửa hàng cũ | UC-24 |
| CH-25 | Ai tạo cửa hàng và Admin? | ĐÃ CHỐT: có SuperAdmin (Admin tổng); chỉ SuperAdmin tạo cửa hàng và tạo/gán Admin | Mục 2, UC-25 |
| CH-26 | Email Admin duy nhất? Staff có email? | ĐÃ CHỐT: email Admin duy nhất toàn hệ thống; Staff không cần email | BR-46, UC-05, UC-25 |
| CH-27 | Mới: SuperAdmin có tự thấy dữ liệu nghiệp vụ (sản phẩm, hóa đơn) của mọi cửa hàng không? | Không; chỉ thấy dữ liệu các cửa hàng được gán, nhưng quản trị được thông tin cửa hàng và gán chính mình vào bất kỳ cửa hàng nào | Mục 2, UC25-13 |
| CH-29 | Mới: nhật ký có ghi cả lượt quét/tra cứu mã không tìm thấy và thao tác chỉ đọc không? | Không ghi (chỉ ghi thao tác ghi dữ liệu và mọi thao tác lỗi/bị từ chối), vì quá nhiều bản ghi | BR-48, BR-49 |
| CH-30 | Mới: thời gian lưu nhật ký và sổ tồn? | Nhật ký tối thiểu 12 tháng; sổ tồn lưu vĩnh viễn; chưa làm tự dọn dẹp trong MVP | BR-51 |
| CH-31 | Mới: SuperAdmin có được xem sự kiện bảo mật/lỗi hệ thống của mọi cửa hàng không (khác CH-27 vốn giới hạn dữ liệu nghiệp vụ)? | Có, chỉ nhật ký bảo mật/hệ thống, không kèm dữ liệu nghiệp vụ chi tiết | BR-52 |
| CH-28 | Mới: `store_code` do SuperAdmin tự đặt hay hệ thống tự sinh? | SuperAdmin tự đặt (2-10 ký tự A-Z/0-9), không sửa được sau khi tạo | BR-02, UC-25 |
| CH-20 | Thông tin cửa hàng in trên tem/hóa đơn (tên, địa chỉ, SĐT, logo)? Có cần hóa đơn VAT/hóa đơn điện tử không? | Chỉ tên cửa hàng; không VAT/HĐĐT (đây là phiếu bán hàng nội bộ) | Pháp lý, F24 |
| CH-21 | Ngôn ngữ giao diện: chỉ tiếng Việt? | Chỉ tiếng Việt | UI |
| CH-32 | (vòng 7) Một sản phẩm nhiều barcode (hãng đổi bao bì, hàng cũ/mới cùng tồn) và nhiều quy cách (lẻ/lốc/thùng, mỗi quy cách một barcode và giá)? | MVP: 1 barcode/sản phẩm; đổi bao bì thì Sửa barcode; lốc/thùng tạo thành sản phẩm riêng (ví dụ "Mì gói - thùng 30") có barcode riêng, tồn tách. Nhiều barcode + quy đổi tồn là Sau MVP (cùng BR-15) | BR-03, BR-05a, DB |
| CH-33 | (vòng 7) Bán hàng tươi sống/cân ký có barcode nội bộ (EAN-13 bắt đầu 2)? | ĐÃ CHỐT (vòng 8): có giải mã. Đặc tả: BR-53..57, UC-32 (MVP chỉ dạng thành tiền, layout `2x` + mã hàng 5 số + giá trị 5 số + check; cấu hình theo cửa hàng ở web) | BR-04c, F32, UC-32 |
| CH-34 | (vòng 7) Staff cờ bật tạo sản phẩm nhanh từ mã lạ có cần Admin duyệt không? | ĐÃ CHỐT (vòng 8): có duyệt. Đặc tả: BR-58..63, UC-29 (Chờ duyệt vẫn bán được; từ chối bắt buộc lý do) | UC-19, UC-29 |
| CH-35 | (vòng 7) Tra giá offline khi mất mạng? | ĐÃ CHỐT (vòng 8): có, chỉ tra giá (không bán/tạo/sửa offline). Đặc tả: BR-64..68, UC-30 | UC15-6, F34 |
| CH-36 | (vòng 7) Ảnh sản phẩm trong MVP? | ĐÃ CHỐT (vòng 8): có. Đặc tả: BR-69..71, UC-31 (1 ảnh/SP, <= 5 MB, chụp từ app) | F19, UC-31 |
| CH-37 | (vòng 8, CẦN CHỦ DỰ ÁN) Cân điện tử đang/sẽ dùng là hãng/đời nào, tem in dạng nào? Đặc tả BR-53 giả định `2x` + PLU 5 số + thành tiền 5 số + check; nhiều cân VN dùng PLU 4-6 số hoặc ghi KHỐI LƯỢNG thay vì giá | Đề xuất: chủ dự án gửi 2-3 ảnh/số tem cân thật + cho biết giá trị là tiền hay gram; nếu khác giả định thì BA cập nhật BR-53 (chỉ đổi số chữ số/vị trí, không đổi UC). Trong lúc chờ dùng đặc tả hiện tại, đơn vị giá cấu hình 1/10/100 đ | BR-53, UC-32 |
| CH-38 | (vòng 8, CẦN CHỦ DỰ ÁN) Staff cờ bật SỬA giá bán sản phẩm đã duyệt có cần Admin duyệt không? | Đề xuất: không (giữ CH-19: sửa tức thì, ghi nhật ký có giá trước/sau; Admin xem được); chỉ sản phẩm TẠO MỚI cần duyệt | BR-60, UC-29 |
| CH-39 | (vòng 8, CẦN CHỦ DỰ ÁN) Có cần BÁN khi mất mạng (giỏ + lưu hóa đơn đồng bộ lại) hay chỉ tra giá? | Đề xuất: chỉ tra giá trong MVP (bán offline kéo theo xung đột tồn, trùng mã hóa đơn, hóa đơn chưa đồng bộ nên là F26 Sau MVP). Nếu tiệm hay mất sóng khi tính tiền, nên đưa F26 vào vòng sau | BR-64, F26 |
| CH-41 | (vòng 11) Ảnh trên Azure để công khai hay cấp link có hạn? | ĐÃ CHỐT: container riêng tư, API cấp link SAS có hạn ~10 phút sau khi kiểm quyền; người ngoài không xem được | BR-72, UC31-14 |
| CH-42 | (vòng 11) Khi thay/xóa ảnh, giữ hay xóa ảnh cũ trên Azure? | ĐÃ CHỐT: xóa blob cũ ngay (cả ảnh nhỏ); nhật ký chỉ ghi "Thay/Xóa ảnh" | BR-70, UC31-7 |
| CH-43 | (vòng 11) Ảnh đã lưu trên ổ đĩa có chuyển lên Azure không? | ĐÃ CHỐT: không chuyển; sản phẩm có ảnh ổ đĩa cần chụp lại khi bật Azure; dev không có khóa Azure vẫn dùng ổ đĩa | BR-72 |
| CH-40 | (vòng 8, CẦN CHỦ DỰ ÁN) Sản phẩm CHỜ DUYỆT có được bán ngay không? | Đề xuất: được bán (không chặn quầy), có nhãn "Chờ duyệt"; Admin duyệt/sửa giá sau. Phương án khác: chặn bán đến khi duyệt (an toàn giá hơn nhưng khách phải chờ) | BR-59, UC29-3 |

## Trả lời của chủ dự án (2026-11-23)
- CH-01: Nhiều cửa hàng và nhiều Admin. Một Admin có thể quản lý nhiều cửa hàng; khi đăng nhập, nếu Admin thuộc nhiều cửa hàng thì đầu tiên phải chọn cửa hàng để thao tác.
  - Bổ sung: sản phẩm, danh mục, giá, tồn và mã sản phẩm riêng theo từng cửa hàng (dữ liệu tách biệt).
  - Bổ sung: mỗi Staff chỉ thuộc 1 cửa hàng.
- CH-02: Tiền mặt + chuyển khoản ghi nhận thủ công.
- CH-03: Gửi liên kết đặt lại mật khẩu qua email (dev dùng mail giả/log).
- CH-04: Không in hóa đơn trong MVP, chỉ hiển thị màn thành công.
- CH-05: Cảnh báo, vẫn cho bán, tồn có thể âm.
- CH-06: Số lượng nguyên, không bán theo cân.
- CH-17: Cần cả Android và iOS, quét bằng camera.
- CH-19: Staff có cờ `can_manage_products` được sửa giá bán.
- Các câu hỏi mở còn lại: áp dụng phương án mặc định đã ghi.

## Trả lời của chủ dự án – vòng 2 (2026-11-23)
- CH-22: Thêm mã cửa hàng vào QR (dạng `<mã cửa hàng>:SP000123`); quét tem của cửa hàng khác thì báo lỗi.
- CH-23: Cho phép Admin chuyển Staff sang cửa hàng khác mà Admin đó quản lý.
- CH-24: Luôn hiện màn chọn cửa hàng khi đăng nhập, đánh dấu cửa hàng dùng gần nhất; còn phiên thì giữ cửa hàng cũ.
- CH-25: Có Admin tổng (chủ hệ thống); chỉ Admin tổng tạo cửa hàng và tạo/gán Admin.
- CH-26: Email Admin duy nhất toàn hệ thống; Staff không cần email.

## Trả lời của chủ dự án – vòng 3, sau khi xem thiết kế DB (2026-11-23)
- Mã sản phẩm/barcode: chỉ duy nhất trong các sản phẩm chưa xóa; sản phẩm đã xóa mềm thì cho phép thêm mới trùng mã/barcode (thay BR-07).
- Sổ tồn đầy đủ: ghi lịch sử mọi biến động tồn (bán, hủy hóa đơn, điều chỉnh thủ công, ...).
- Số hóa đơn vượt 9999/ngày: cho tự dài thêm, không chặn.
- `store_code` và `products.code` không sửa được sau khi tạo.
- Nhật ký thao tác (audit log) đưa vào MVP: ghi lại mọi thao tác của người dùng, đặc biệt thao tác lỗi (đăng nhập sai, bị từ chối quyền, truy cập chéo cửa hàng, lỗi nghiệp vụ, lỗi hệ thống).

## Trả lời của chủ dự án – vòng 4, sau khi xem thiết kế UI (2026-11-23)
- Màu chủ đạo `#2563EB`, font Be Vietnam Pro: đồng ý.
- Mỗi cửa hàng có màu nhận diện riêng (chấm màu + dải màu trên đầu trang), SuperAdmin chọn khi tạo cửa hàng: đồng ý.
- Chế độ Bán hàng: quét xong hiện thông tin sản phẩm (tên, giá bán, đơn vị, tồn, ...) rồi mới có nút "Thêm vào giỏ"; không tự thêm vào giỏ (giữ UC-15).
- Trang Tổng quan: 3 thẻ số liệu + lối tắt: đồng ý.
- Công tắc tắt âm/rung khi quét trong màn Tài khoản: đồng ý.

## Trả lời của chủ dự án – vòng 5 (2026-11-24)
- Thay quyết định màu ở vòng 4: giao diện theo tông ấm kiểu Claude (nền Ivory #FAF9F5, nhấn Clay #D97757), chi tiết tokens ở docs/03-thiet-ke-ui.md mục 2.
- Thiết kế màn hình chuyển lên canvas https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm; bỏ mockup HTML.

## Trả lời của chủ dự án – vòng 6, đổi nghiệp vụ in tem (2026-11-24)
- App quét mã QR/mã vạch có sẵn trên sản phẩm (của nhà sản xuất, hoặc tem cửa hàng đã in trước đó).
- Không in tem cho sản phẩm đã có mã vạch. Chức năng in tem chỉ dành cho sản phẩm chưa có mã vạch (hàng lẻ, hàng tự đóng gói); sản phẩm có barcode bị chặn/ẩn khỏi danh sách in.
- Sản phẩm không có mã và chưa in tem: bán bằng cách tìm theo tên hoặc nhập mã sản phẩm trên app (màn nhập mã đã có).

## Trả lời của chủ dự án – vòng 7, ưu tiên (2026-11-25)
- Hai chức năng quan trọng nhất của ứng dụng: (1) nhập thông tin sản phẩm (web W09, app A12) và (2) quét mã để lấy thông tin sản phẩm (app A04–A07, ô tìm/quét ở web W08). Mọi quyết định thiết kế, test và sửa lỗi ưu tiên hai luồng này.

## Trả lời của chủ dự án – vòng 8, chốt câu hỏi vòng 7 (2026-11-25)
- CH-32: theo đề xuất. Mỗi sản phẩm 1 barcode; đổi bao bì thì sửa barcode; lốc/thùng là sản phẩm riêng có barcode và tồn riêng.
- CH-33: KHÁC đề xuất. Có giải mã mã cân ký (EAN-13 bắt đầu bằng 2): tách mã hàng và giá/khối lượng để bán.
- CH-34: KHÁC đề xuất. Staff tạo nhanh sản phẩm từ mã lạ cần Admin duyệt.
- CH-35: KHÁC đề xuất. Có tra giá offline khi mất mạng.
- CH-36: KHÁC đề xuất. Có ảnh sản phẩm trong MVP.
- Mới: màn quét app cho phép dán mã (từ clipboard) và tải ảnh lên để đọc mã, bên cạnh quét camera.

## Đặc tả của BA cho vòng 8 (2026-11-25)
- Đã viết: UC-29 (duyệt SP), UC-30 (tra giá offline), UC-31 (ảnh), UC-32 (mã cân); mở rộng UC-20 (dán mã), UC-21 (tải ảnh lên), UC-15/16/18/19; BR-04c/04d/06c và mục 4.9 (BR-53..71); ma trận quyền, F19/F32..F35, mục Sau MVP, dữ liệu mẫu.
- BA tự chọn: mã cân chỉ dạng thành tiền, quét một tem = một dòng x1; Chờ duyệt bán được; Staff sửa giá SP đã duyệt không cần duyệt; từ chối thì ẩn như xóa mềm, không "duyệt lại"; offline chỉ đọc, tối đa 7 ngày (cảnh báo sau 24 giờ), đồng bộ gia tăng; 1 ảnh/SP <= 5 MB; dán mã chỉ văn bản.
- Còn chờ chủ dự án: CH-37, CH-38, CH-39, CH-40 (mục 9). Tester/dev dùng mặc định đề xuất cho đến khi có trả lời.

## Trả lời của chủ dự án – vòng 9 (2026-11-25)
- CH-37: tem cân dạng chứa THÀNH TIỀN (2x + mã hàng 5 số + thành tiền 5 số + check EAN-13), như đặc tả UC-32.
- CH-38: Staff có quyền sửa giá SP đã duyệt KHÔNG cần duyệt lại; Admin xem qua nhật ký.
- CH-39: offline CHỈ tra giá, không bán offline.
- CH-40: SP chờ duyệt bán được ngay, có nhãn "Chờ duyệt".

## Trả lời của chủ dự án – vòng 10 (2026-11-25)
- Duyệt vị trí menu: W23 Cài đặt mã cân ở Hệ thống > Cài đặt cửa hàng; W22 Duyệt sản phẩm là mục con "Chờ duyệt" trong menu Sản phẩm.

## Trả lời của chủ dự án – vòng 11, ảnh lên cloud (2026-11-26)
- Ảnh sản phẩm chuyển từ ổ đĩa máy chủ (`./storage/product-images`) sang Azure Blob Storage; chủ dự án đã có tài khoản Microsoft.
- Khi app mất mạng: vẫn tra được mọi thông tin sản phẩm từ danh mục offline, trừ ảnh; ô ảnh hiện "Không có ảnh", không báo lỗi, không lưu sẵn ảnh trên máy.
- Môi trường dev chưa có khóa Azure thì vẫn lưu ảnh trên ổ đĩa (giữ cách hiện tại).
- CH-41: container riêng tư, API cấp link SAS có hạn (~10 phút); người ngoài không xem được ảnh.
- CH-42: thay hoặc xóa ảnh thì xóa blob cũ ngay.
- CH-43: không chuyển ảnh cũ; sản phẩm có ảnh trên ổ đĩa cần chụp lại khi bật Azure; dev không có khóa Azure vẫn dùng ổ đĩa.
- BA đã cập nhật: BR-69, BR-71, BR-72, BR-73, UC31-12..19; CH-41..43 đã đóng.
