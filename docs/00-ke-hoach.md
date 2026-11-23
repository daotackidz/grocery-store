# Kế hoạch tổng – Phần mềm quản lý cửa hàng tạp hóa

> Bản khởi tạo. Agent `pm` cập nhật lại sau khi `ba` hoàn thành docs/01-nghiep-vu.md.

## 1. Mục tiêu
- **Web quản trị** (Angular): quản lý sản phẩm theo mã QR, danh mục, tài khoản, hóa đơn, báo cáo.
- **App bán hàng** (Flutter): quét QR/barcode ra thông tin và giá, cộng giỏ, thanh toán; quản lý sản phẩm như trên web theo quyền.
- **API** (.NET 10) + **PostgreSQL 16** dùng chung cho cả hai.

## 2. Giả định ban đầu (chờ chủ dự án xác nhận)
1. Một cửa hàng, nhiều tài khoản. Vai trò: `Admin` (chủ cửa hàng) và `Staff` (nhân viên bán hàng).
2. Chỉ đăng ký được tài khoản admin đầu tiên. Sau đó admin tạo tài khoản nhân viên.
3. Nội dung mã QR là mã sản phẩm (`product code`). App đọc cả barcode EAN-13 có sẵn trên bao bì.
4. "Quét ra số tiền" nghĩa là quét nhiều món, cộng dồn trong giỏ, ra tổng tiền, rồi lưu hóa đơn.
5. MVP thanh toán tiền mặt/chuyển khoản ghi nhận thủ công, chưa tích hợp cổng thanh toán.

## 3. Đội agent và model
| Agent | Vai trò | Model | Lý do chọn model |
|---|---|---|---|
| (phiên chính) | Điều phối, chạy /kickoff /sprint | sonnet | gọi nhiều, cần rẻ |
| pm | Kế hoạch, chia task, phân bug | opus | ít lần gọi, quyết định quan trọng |
| ba | Nghiệp vụ, thao tác, tiêu chí chấp nhận | sonnet | |
| designer | UI/UX, design tokens, mockup HTML | sonnet | |
| db | ERD Mermaid, đặc tả bảng PostgreSQL | sonnet | |
| backend-dev | .NET API | sonnet | |
| web-dev | Angular | sonnet | |
| mobile-dev | Flutter | sonnet | |
| tester | Chrome, emulator, psql | sonnet | thao tác UI nhiều bước, dễ hiểu sai nếu dùng haiku |

Muốn tiết kiệm hơn: đổi `pm` sang `sonnet`, hoặc `tester` sang `haiku` cho vòng test lại (retest) đơn giản.

## 4. Giai đoạn
| GĐ | Nội dung | Agent chính | Đầu ra / tiêu chí xong |
|---|---|---|---|
| GĐ0 | Khởi tạo: docker DB, scaffold 3 dự án, CI build local | backend-dev, web-dev, mobile-dev | `dotnet build`, `npm run build`, `flutter analyze` pass |
| GĐ1 | Nghiệp vụ → kế hoạch → DB + UI | ba, pm, db, designer | 01, 02, 03, mockups được chủ dự án duyệt |
| GĐ2 | Xác thực & phân quyền (API, web, app) | backend-dev, web-dev, mobile-dev | Đăng ký admin, đăng nhập, refresh token, guard theo role; tester pass |
| GĐ3 | Danh mục: sản phẩm, danh mục, đơn vị, sinh/in tem QR | 3 dev | CRUD trên web và app, tra theo mã QR; tester pass |
| GĐ4 | Bán hàng: quét → giỏ → thanh toán → hóa đơn, trừ tồn | backend-dev, mobile-dev, web-dev (xem hóa đơn) | Luồng bán hàng end-to-end trên emulator; dữ liệu đúng trong DB |
| GĐ5 | Nhập hàng/tồn kho, báo cáo doanh thu ngày/tháng | 3 dev | Báo cáo khớp truy vấn kiểm chứng của db |
| GĐ6 | Test hồi quy toàn bộ, sửa lỗi, đóng gói (APK, build web) | tester, pm, dev | Không còn bug Blocker/Major |

GĐ0 và GĐ1 chạy song song được: scaffold không phụ thuộc nghiệp vụ.

## 5. Chức năng dự kiến (ba sẽ chốt MVP)
**Web quản trị**: đăng ký admin lần đầu, đăng nhập/đăng xuất, đổi mật khẩu · quản lý nhân viên (tạo, khóa, đặt lại mật khẩu) · sản phẩm: thêm/sửa/xóa mềm, tìm theo tên/mã, lọc danh mục, ảnh sản phẩm, giá bán/giá nhập, tồn · sinh mã QR tự động, in tem hàng loạt · danh mục, đơn vị tính · hóa đơn: danh sách, chi tiết, hủy (admin) · báo cáo doanh thu, sản phẩm bán chạy, sắp hết hàng.

**App**: đăng nhập, nhớ phiên · quét QR/barcode liên tục, rung + âm báo · nhập mã thủ công, quét từ ảnh · giỏ hàng: sửa số lượng, xóa món, tổng tiền · thanh toán: tiền khách đưa, tiền thừa, lưu hóa đơn · quản lý sản phẩm theo quyền (quét mã bao bì để tạo nhanh sản phẩm mới) · lịch sử hóa đơn trong ngày.

## 6. Cách chạy (tóm tắt, chi tiết trong README.md)
`docker compose up -d` → mở Claude Code trong VS Code → `/kickoff` → duyệt → `/sprint GD0` … `/sprint GD6` → `/test` khi cần.

## 7. Câu hỏi mở cho chủ dự án
- [ ] Xác nhận các giả định ở mục 2.
- [ ] Có cần in hóa đơn qua máy in nhiệt Bluetooth không? (ảnh hưởng GĐ4)
- [ ] Có bán hàng theo cân (kg) không? (ảnh hưởng kiểu dữ liệu số lượng)
- [ ] Có cần hiển thị QR chuyển khoản VietQR theo tổng tiền hóa đơn không?
