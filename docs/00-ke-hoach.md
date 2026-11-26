# Kế hoạch tổng – Phần mềm quản lý cửa hàng tạp hóa

> Chủ sở hữu: pm. Cập nhật 2026-11-25 sau vòng 7-9 (thêm GĐ4b, mục 5 và 9), theo docs/01-nghiep-vu.md (32 UC, trả lời vòng 1-9), docs/02-thiet-ke-db.md, docs/03-thiet-ke-ui.md và canvas thiết kế https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm (mỗi màn một artboard, ví dụ `#artboard-W08-san-pham`; mockup HTML trong docs/mockups/ đã bỏ). Bảng task chi tiết: docs/tasks.md.

## 1. Mục tiêu
- **Web quản trị** (Angular): SuperAdmin quản lý cửa hàng và Admin; Admin quản lý nhân viên, danh mục, đơn vị, sản phẩm, in tem QR, hóa đơn, tồn kho, sổ tồn, nhật ký thao tác theo cửa hàng đang chọn.
- **App bán hàng** (Flutter): quét QR/barcode ra thông tin và giá, thêm vào giỏ, thanh toán, lưu hóa đơn; thêm/sửa sản phẩm theo quyền. Trước mắt code và test trên Android; iOS hoãn đến khi có máy Mac.
- **API** (.NET 10) + **PostgreSQL 16** dùng chung, dữ liệu nghiệp vụ tách theo cửa hàng (`store_id` lấy từ token).

## 2. Quyết định đã chốt
Nguồn: docs/01-nghiep-vu.md mục 9 và bốn mục "Trả lời của chủ dự án".
1. Đa cửa hàng. Vai trò `SuperAdmin` (tài khoản đầu tiên, tạo cửa hàng/Admin), `Admin` (1..n cửa hàng được gán), `Staff` (đúng 1 cửa hàng, Admin chuyển được). Cờ Staff `can_manage_products` cho thêm/sửa sản phẩm kể cả giá bán, không thấy giá nhập.
2. Đăng ký công khai chỉ mở khi chưa có tài khoản. Admin nhiều cửa hàng chọn cửa hàng mỗi lần đăng nhập (đánh dấu cửa hàng dùng gần nhất); token mang `store_id`.
3. QR `<store_code>:<code>`; `code` sinh riêng từng cửa hàng; `store_code`, `code` không sửa được; code/barcode chỉ duy nhất trong sản phẩm chưa xóa mềm.
4. Tiền mặt/chuyển khoản ghi tay; không in hóa đơn; số lượng nguyên; tồn không đủ chỉ cảnh báo (tồn có thể âm); số hóa đơn quá 9999/ngày tự dài thêm.
5. Sổ tồn đầy đủ (mọi biến động, chỉ thêm) và nhật ký thao tác (audit log, ghi cả thao tác lỗi/bị từ chối) thuộc MVP.
6. UI: thiết kế trên canvas (link ở đầu file), phong cách tông ấm kiểu Claude (đổi từ màu xanh `#2563EB` ban đầu; tokens mới do designer ghi ở 03 mục 2 và 8, task T-121); mỗi cửa hàng có màu nhận diện (`stores.color`) do SuperAdmin chọn; Tổng quan 3 thẻ số + lối tắt; chế độ Bán hàng quét xong hiện thẻ thông tin rồi mới bấm "Thêm vào giỏ"; công tắc tắt âm/rung khi quét ở màn Tài khoản.
7. iOS (Q-01): hoãn đến khi chủ dự án có máy Mac; task iOS giữ trong tasks.md với trạng thái `Hoãn`.
8. Vòng 7: hai luồng ưu tiên cao nhất là **nhập sản phẩm** (W09, A12) và **quét mã lấy thông tin** (A04-A07, ô tìm/quét W08). Thứ tự giao task, test và sửa lỗi ưu tiên hai luồng này.
9. Vòng 8-9: thêm vào MVP duyệt sản phẩm do Staff tạo (Chờ duyệt vẫn bán được, Staff sửa giá SP đã duyệt không cần duyệt lại), tra giá offline (chỉ đọc, không bán offline), 1 ảnh/sản phẩm, tem cân EAN-13 dạng thành tiền (`2x` + mã hàng 5 số + thành tiền 5 số + check), dán mã và tải ảnh lên ở màn quét.

## 3. Đội agent và model
| Agent | Vai trò | Model | Lý do chọn model |
|---|---|---|---|
| (phiên chính) | Điều phối, chạy /kickoff /sprint | sonnet | gọi nhiều, cần rẻ |
| pm | Kế hoạch, chia task, phân bug | opus | ít lần gọi, quyết định quan trọng |
| ba | Nghiệp vụ, thao tác, tiêu chí chấp nhận | sonnet | |
| designer | UI/UX, design tokens, artboard trên canvas | sonnet | |
| db | ERD Mermaid, đặc tả bảng PostgreSQL | sonnet | |
| backend-dev | .NET API | sonnet | |
| web-dev | Angular | sonnet | |
| mobile-dev | Flutter | sonnet | |
| tester | Chrome, emulator, psql | sonnet | thao tác UI nhiều bước, dễ hiểu sai nếu dùng haiku |

Muốn tiết kiệm hơn: đổi `pm` sang `sonnet`, hoặc `tester` sang `haiku` cho vòng test lại (retest) đơn giản.

## 4. Phạm vi MVP
**Trong MVP**: F01-F09, F11-F20, F27 (nhật ký thao tác), F28-F31 (đa cửa hàng, sổ tồn), F32-F35 (tem cân, duyệt sản phẩm, tra giá offline, dán mã); 32 use case UC-01..UC-32; màn Tổng quan W07. Bảng DB theo 02: stores, users, user_stores, refresh_tokens, password_reset_tokens, staff_transfers, categories, units, products, stock_movements, invoices, invoice_items, store_counters, audit_logs (partition theo tháng); migration đầu cho toàn bộ + migration vòng 8 `AddApprovalScaleImageSync` (02 mục 9b: thêm cột vào stores, products, invoice_items, không có bảng mới). Ảnh lưu tệp ngoài DB (02 mục 3.4).

**Sau MVP**: F21 nhập hàng, F22 báo cáo, F10 in tem từ app, F23 VietQR, F24 in nhiệt, F25 bán theo cân số lượng thập phân/mã cân dạng khối lượng, F26 bán/tạo/sửa khi offline, nhiều ảnh/sản phẩm, duyệt lại SP bị từ chối, xuất/tự dọn nhật ký, các mục ở 01 mục 8.

**Nền tảng**: web (Chrome, thiết kế chính 1280 px+, sidebar thu gọn dưới 1024 px, ẩn dưới 768 px), app Android (emulator, API `10.0.2.2:5080`). iOS: Hoãn.

## 5. Giai đoạn
| GĐ | Nội dung | Agent chính | Đầu ra / tiêu chí xong |
|---|---|---|---|
| GĐ0 | Scaffold API, web, Flutter (Android; giữ thư mục iOS) | backend-dev, web-dev, mobile-dev | `dotnet build/test`, `npm run build`, `flutter analyze/test` pass |
| GĐ1 | Thiết kế (đã duyệt M1) + artboard trên canvas, khung API contract, test case, sửa 01 theo vòng 4; đổi tokens tông ấm (T-121) | ba, designer, backend-dev, tester | Xong và đã test (không có Blocker/Major), trừ T-121 đang làm |
| GĐ2 | Migration toàn bộ + seed, nền tảng API (cách ly cửa hàng, lỗi chung, audit ghi tự động), tài khoản, phiên, cửa hàng (gồm màu), nhân viên; shell web và app | 3 dev, db, tester | UC-01..07, UC-24..26 pass; test truy cập chéo và đồng thời pass; nhật ký được ghi |
| GĐ3 | Danh mục, đơn vị, sản phẩm, tra cứu, in tem; app quét + thêm/sửa sản phẩm | 3 dev, tester | UC-08..15, UC-18..21 pass trên web và Android |
| GĐ4 | Bán hàng: thẻ → giỏ → thanh toán → hóa đơn, trừ tồn + sổ tồn; xem/hủy hóa đơn; Tổng quan | 3 dev, tester | UC-16, 17, 22 pass end-to-end trên Android; sổ tồn khớp tồn trong DB |
| GĐ4b | Vòng 7-9, xếp theo ưu tiên: (1) quét + nhập SP: A04 vẽ lại 360 dp, đèn pin, phản hồi rung/âm 2 kiểu, Dán mã, Tải ảnh lên, tra UPC-A/EAN-13, tạo nhanh từ mã lạ, Gắn vào SP có sẵn, W09 "Lưu và thêm tiếp"; (2) duyệt SP; (3) ảnh SP; (4) tem cân; (5) tra giá offline; cuối cùng test. Task T-411..T-440 | 3 dev, db, tester | UC15-13..17, UC-19 (vòng 7-8), UC-20, 21 mở rộng, UC-29..32 pass trên web, API, Android |
| GĐ5 | Điều chỉnh tồn, sổ tồn, màn nhật ký thao tác; iOS (Hoãn) | 3 dev, tester | UC-23, 27, 28 pass |
| GĐ6 | Hồi quy, sửa lỗi, đóng gói (build web, API, APK) | tester, pm, dev | Không còn bug Blocker/Major |
| GĐ7 | Hoàn thiện sau MVP (từ mục 6a, chỉ việc làm được trên Windows + Android emulator + Docker PostgreSQL): bundle web < 500 kB, 0 warning build API, tên thao tác audit còn thiếu, `STORE_INACTIVE` theo 04 mục 11, test trên DB rỗng riêng, hồi quy nhanh. Task T-701..T-705 | web-dev, backend-dev, tester | Verify T-701..T-705 pass; không có bug Blocker/Major mới |

### Quy trình nghiệp vụ GĐ3 (thứ tự thực tế ở một cửa hàng)
Mọi bước diễn ra trong cửa hàng đang chọn; dữ liệu của cửa hàng khác không thấy và không tham chiếu được.
| Bước | Việc | Ai làm | Ở đâu | Dữ liệu sinh ra | Điểm kiểm soát |
|---|---|---|---|---|---|
| 1 | Thiết lập danh mục và đơn vị tính (UC-08, 09) | Admin/SuperAdmin; Staff cờ bật được thêm/sửa qua API nhưng app chỉ có chọn (Q-02) | Web W12, W13 | `categories`, `units`; audit Catalog | Tên duy nhất trong cửa hàng, không phân biệt hoa/thường, chỉ tính bản ghi chưa xóa (BR-09); xóa là xóa mềm (BR-22); không xóa khi còn sản phẩm chưa xóa đang dùng, báo "Còn N sản phẩm đang dùng" (BR-23); Staff không xóa |
| 2 | Tạo sản phẩm: tên, danh mục, đơn vị, giá bán, giá nhập, barcode bao bì (nếu có), tồn ban đầu, cờ theo dõi tồn (UC-10, 18, 19) | Admin (web/app); Staff cờ bật (app, không thấy/gửi giá nhập); Staff cờ tắt không được | Web W08/W09; App A11/A12 (có quét barcode bao bì) | `products` với `code` SPxxxxxx cấp từ `store_counters`; `stock_movements` loại `Initial` khi tồn > 0 và theo dõi tồn; audit Success | `code` tăng dần riêng từng cửa hàng, không lỗ hổng, không sửa được (BR-01, trigger); barcode 6-14 chữ-số, không có `:`, duy nhất trong sản phẩm chưa xóa của cửa hàng (BR-03, 07, 10); giá số nguyên >= 0, cảnh báo giá bán < giá nhập (BR-11) |
| 3 | Sửa sản phẩm (UC-11, 18) | Như bước 2 | Web W09; App A12 | audit Success có `changes`; `Adjust` khi bật/tắt theo dõi tồn lúc tồn khác 0 (BR-16a) | Mã không sửa được; kiểm `version` chống ghi đè (UC11-4); sửa không đổi tồn, tồn chỉ đổi qua điều chỉnh UC-23 ở GĐ5 (Q-07); Staff sửa không làm mất giá nhập |
| 4 | In tem QR nội dung `<store_code>:<code>` + tên, giá, mã; một hoặc hàng loạt, 1..200 bản (UC-13) | Admin (chỉ web trong MVP, Q-09) | Web W11 | audit "In tem" | Vòng 6: chỉ in cho sản phẩm KHÔNG có barcode (BR-06a); W08 dòng có barcode không tích được (tooltip "Sản phẩm đã có mã vạch, không cần in tem"), W09 không hiện QR/In tem, API trả 422 (T-316..T-319); QR là mã nội bộ `<store_code>:<code>`; giá trên tem là giá lúc in |
| 5 | Dán tem lên hàng/kệ | Nhân viên cửa hàng | Ngoài hệ thống | – | Chỉ hàng không barcode (hàng lẻ, tự đóng gói); hàng có barcode bao bì bỏ qua bước 4-5. Hàng không barcode chưa in tem vẫn bán được bằng tìm tên/nhập `code` ở A05 (BR-04a) |
| 6 | Tra cứu/quét: tem QR, barcode bao bì, gõ mã, quét từ ảnh (UC-14, 15, 20, 21) | Mọi vai trò | Web ô tìm W08 (máy quét USB); App A04-A07 | Không ghi audit khi tra cứu thành công hoặc không thấy (BR-48, CH-29) | Tem cửa hàng khác báo "Tem này thuộc cửa hàng khác (TH02)" (BR-02a); vòng 6: tra `barcode` trước, rồi nội dung tem `<store_code>:<code>`, rồi `code` gõ tay (không phân biệt hoa/thường), bỏ khoảng trắng; tem cũ vẫn quét được sau khi sản phẩm được gắn barcode (T-316), chỉ sản phẩm chưa xóa (BR-04); không thấy thì "Không tìm thấy sản phẩm" + nút tạo nếu có quyền (BR-05) |
| 7 | Xóa sản phẩm (UC-12) | Chỉ Admin | Web W08 | xóa mềm `is_deleted`, audit | Tem của sản phẩm đã xóa ra "Không tìm thấy"; barcode được dùng lại cho sản phẩm mới (vòng 3); hóa đơn và sổ tồn cũ giữ nguyên |

Thứ tự giao task theo đúng quy trình: API danh mục/đơn vị (T-301) → API tạo sản phẩm (T-302) → API sửa/xóa (T-313), tra cứu (T-303), dữ liệu tem (T-304); web và app dựng màn theo cùng thứ tự ngay khi API của bước đó xong.

## 6. Mốc
| Mốc | Điều kiện | Trạng thái |
|---|---|---|
| M0 | GĐ0 xong (3 dự án build pass) | Xong (2026-11-23): app debug cài và chạy được trên Android emulator, emulator gọi được API /health |
| M1 | Chủ dự án duyệt 02 và 03 + thiết kế màn hình | Xong (2026-11-23). GĐ1 đã test xong: không có Blocker/Major; BUG-001, BUG-002 (Minor) đã đóng, chuyển thành yêu cầu responsive ở T-306, T-308 |
| M2 | GĐ2 tester pass (đăng nhập, chọn cửa hàng, cách ly dữ liệu, audit) | Xong (2026-11-24, T-221): BUG-003..007 đã đóng; còn BUG-008 (Minor) giao ở FIX-006 |
| M3 | GĐ4 pass end-to-end Android | Xong: BUG-020, BUG-021 Đóng (FIX-017, FIX-018) |
| M3b | GĐ4b nhóm (1) quét + nhập SP pass (T-438) | Xong |
| M3c | GĐ4b đủ (duyệt, ảnh, tem cân, offline) pass (T-439, T-440) | Xong (BUG-029..034 Minor, đã Đóng) |
| M4 | GĐ6: 0 Blocker/Major, bản build đóng gói | Xong (2026-11-25, T-606): BUG-001..044 đều Đóng; T-602 (API publish, 286/286 test), T-603 (web prod), T-604 (APK release) Xong. iOS (T-508, T-509, T-605) Hoãn vì cần macOS. **MVP phát hành trên web + API + Android.** |
| M5 | GĐ7 xong: T-701..T-705 pass | Chưa (T-701..T-705 Xong 2026-11-26; còn FIX-032 + T-706 cho BUG-045) |

### 6a. Tồn đọng sau MVP (ghi nhận ở T-606; 2026-11-26 đã chia vào GĐ7: #1 → T-701, #3 → T-702, #5 → T-703, #4 phần DB rỗng/mock → T-704; #2, #6 và phần #4 cần máy thật nằm ở mục "Hoãn" của GĐ7 trong tasks.md)
| # | Việc | Agent đề xuất |
|---|---|---|
| 1 | Bundle web initial 668 kB > budget warning 500 kB: lazy-load route/PrimeNG, rà import | web-dev |
| 2 | APK release mặc định `10.0.2.2:5080` (chỉ emulator); máy thật phải build `--dart-define=API_URL=...`. Cần chốt URL máy chủ thật và cách phát hành | mobile-dev (chờ chủ dự án chốt hạ tầng, Q-14) |
| 3 | 3 warning build API: CS8604 `AuditRecorder.cs:21`, `ProductApprovalController.cs:143`; CS0618 `ProductImageController.cs:139` | backend-dev |
| 4 | Chưa test được: camera/rung/đèn pin trên máy thật, offline thực tế, ảnh HEIC, UC28-12/14 (mock 500), UC01 giao diện (DB rỗng), BR-52 với SuperAdmin chưa gán cửa hàng | tester (cần máy Android thật, DB rỗng riêng) |
| 5 | Một số GET (`/api/admin/stores`, `/api/me`, tải ảnh) chưa có tên thao tác audit; mã `STORE_INACTIVE` còn trong `SecurityCodes` (rà còn dùng không) | backend-dev |
| 6 | iOS: T-508, T-509, T-605 | mobile-dev, tester (khi có macOS) |

Backend của mỗi nhóm chạy trước; web và mobile cùng nhóm chạy song song sau khi backend nhóm đó xong.

## 7. Rủi ro
- **Cách ly dữ liệu giữa cửa hàng**: lỗi lọc `store_id` là lỗi bảo mật. Mọi task backend có test truy cập chéo (404 theo id, 403 khi token cửa hàng không được gán) theo 02 mục 6.
- **Ghi đồng thời**: sinh `code`, số hóa đơn, trừ tồn, sổ tồn, admin cuối. Task backend phải có test đồng thời theo 02 mục 5.3, chạy trên Testcontainers PostgreSQL 16 (cần Docker chạy khi `dotnet test`).
- **Audit log**: ghi qua kênh riêng, không được làm hỏng thao tác chính; dễ lộ dữ liệu nhạy cảm (mật khẩu, token). Có test riêng ở T-203.
- **iOS hoãn**: code app chỉ được test trên Android; rủi ro lỗi riêng iOS phát hiện muộn. Giảm bằng quy định 03 mục 4.2 (chỉ dùng widget/API đa nền tảng).
- **Đổi phong cách UI giữa chừng**: T-210 (shell web) và T-215 (nền app) chờ designer chốt tokens tông ấm ở T-121; task backend GĐ2 không bị ảnh hưởng.
- **Responsive web ở 1024 px**: bản thiết kế cũ của W08, W11, W21 từng tràn hoặc bị bóp; yêu cầu và lệnh kiểm đã ghi vào T-306, T-308, T-506.
- **GĐ4b - canvas chưa có artboard mới** (W22, W23, A04c/d/e, A07f/g, A15, A16 ghi "chưa có" ở 03 mục 9): dev làm theo mô tả 03 mục 5, 6; khi artboard có thì đối chiếu lại, khác nhau thì báo designer.
- **GĐ4b - chuỗi mobile dài** (T-416 → T-436 nối tiếp vì cùng màn A04/A07/A12): mobile là đường găng; backend phải đi trước từng nhóm.
- **Tra giá offline**: dễ sai do đồng bộ gia tăng và phát hiện mất mạng (3 giây, 5xx, không áp 4xx). Logic tra cứu offline viết thuần Dart, có unit test dùng chung bộ ca với API (BR-04, 02a, 04b, 53/54).
- **Ảnh**: lộ ảnh chéo cửa hàng nếu phục vụ tĩnh; bắt buộc qua API có xác thực (02 mục 3.4), có test truy cập chéo.

## 8. Cách chạy (tóm tắt, chi tiết trong README.md)
`docker compose up -d` → mở Claude Code trong VS Code → `/kickoff` → duyệt → `/sprint GD0` … `/sprint GD6` → `/test` khi cần.

## 9. Câu hỏi mở cho chủ dự án
- [x] Giả định ban đầu: thay bằng mục 2.
- [x] In nhiệt, bán theo cân, VietQR: không trong MVP.
- [x] Q-01 iOS: hoãn đến khi có máy Mac; trước mắt code và test trên Android emulator.
- Các câu GĐ3 dưới đây (2026-11-24) đã được pm tự chọn để không chặn tiến độ. Chủ dự án chỉ cần trả lời nếu muốn khác:
  - [ ] Q-02: Staff có cờ `can_manage_products` có màn thêm/sửa danh mục, đơn vị trên app không? **Đang chọn:** API cho phép (đúng ma trận quyền 01 mục 2), nhưng app MVP chỉ chọn danh mục/đơn vị có sẵn; Admin thiết lập trên web.
  - [ ] Q-03: Staff gửi kèm `costPrice` khi tạo/sửa sản phẩm thì sao? **Đang chọn:** API bỏ qua trường này và giữ giá nhập hiện có (BR-14, UC18-3).
  - [ ] Q-04: Cửa hàng mới có tự tạo sẵn đơn vị mẫu (cái, gói, chai, lon, hộp, kg, lốc) không? **Đang chọn:** không, cửa hàng mới rỗng theo UC25-1; Admin tạo ở W13. Seed dev đã có đơn vị.
  - [ ] Q-05: Cảnh báo không chặn (giá bán < giá nhập, trùng tên + đơn vị theo BR-08) hiện lúc nào? **Đang chọn:** giá bán < giá nhập thì client kiểm tra và hỏi xác nhận trước khi lưu; trùng tên thì API vẫn lưu, trả `warnings` trong phản hồi để client hiện thông báo.
  - [ ] Q-06: W09 có "gợi ý khôi phục" sản phẩm đã xóa khi trùng barcode không? **Đang chọn:** bỏ, vì vòng 3 đã cho phép trùng barcode với sản phẩm đã xóa và giao diện khôi phục là Sau MVP (BR-25).
  - [ ] Q-07: Form sửa sản phẩm có sửa được tồn không? **Đang chọn:** không; tồn chỉ đổi qua "Điều chỉnh tồn" (UC-23, GĐ5) để luôn có lý do trong sổ. Ngoại lệ: bật lại theo dõi tồn thì nhập tồn hiện có theo BR-16a.
  - [ ] Q-08: Ô tìm ở W08 xử lý thế nào? **Đang chọn:** gõ chữ thì tìm chứa chuỗi (tên không dấu, mã, barcode); bấm Enter (gồm máy quét USB) thì tra chính xác theo BR-04 trước, khớp đúng 1 sản phẩm thì chỉ hiện sản phẩm đó, không khớp thì giữ kết quả tìm chứa chuỗi.
  - [ ] Q-09: Staff cờ bật có in tem không? **Đang chọn:** trong MVP chỉ in trên web, mà Staff không vào web, nên thực tế chỉ Admin in tem; API dữ liệu tem vẫn cho Staff cờ bật, để dùng khi làm in tem từ app (F10, Sau MVP).
- Vòng 6 (2026-11-24), đổi nghiệp vụ in tem: chủ dự án đã chốt W08 vẫn hiện dòng có barcode, ô tích vô hiệu + tooltip; tem cũ đã in vẫn quét được. Task T-316..T-323. Câu pm tự chọn:
  - [ ] Q-10: A05 "Nhập mã" phân biệt gõ tên và gõ mã thế nào (UC20-7)? **Đang chọn:** bấm Tìm luôn gọi tra cứu chính xác (BR-04) trước; không thấy thì tìm chứa chuỗi theo tên/mã (giống Q-08 ở W08): 1 kết quả mở thẻ A07, nhiều kết quả hiện danh sách để chọn, 0 kết quả "Không tìm thấy sản phẩm". Ô nhập bỏ tự viết hoa.
- GĐ4 sửa lỗi (2026-11-25, sau T-409): BUG-012..018 giao ở FIX-010..FIX-014, test lại ở T-410. BUG-018 đã chốt theo UC-16 bước 4 và 03 A08: app bổ sung ô nhập số lượng, giữ test case.
  - [x] Q-11 (Chủ dự án chốt 2026-11-25: GIỮ "đ", không đổi code): hậu tố tiền là "đ" hay "₫"? Có yêu cầu đổi `core/format.ts` của web sang `1.234.000 ₫`, nhưng CLAUDE.md không quy định ký hiệu; 01 BR-31 và 03 mục 1 ghi `25.000 đ`, test case 05 (TC-UC16-3) kiểm "đ"; chỉ 04 (dòng quy ước tiền) ghi `1.234.000 ₫`. Web và app hiện theo "đ" là đúng 01. Nếu chọn "₫": ba sửa BR-31, designer sửa 03, tester sửa 05, rồi pm tạo FIX cho web và app cùng lúc. Nếu giữ "đ": backend-dev sửa dòng quy ước tiền ở 04 cho khớp.
- GĐ4b (2026-11-25): câu hỏi mở của db (02 mục 10 câu 6-9) và câu pm phát sinh khi chia task. pm đã chọn mặc định để không chặn tiến độ; chủ dự án chỉ cần trả lời nếu muốn khác:
  - [ ] Q-12 (02 câu 6): dòng hóa đơn hàng cân có lưu chuỗi tem EAN-13 gốc không? **Đang chọn:** không lưu (chỉ lưu thành tiền + `is_scale_item`, đúng 02 mục 4.2); nếu sau này cần truy vết thì thêm cột `scale_barcode varchar(13)`.
  - [x] Q-13 (02 câu 7): độ dài mã hàng cân. **Đã chốt** bởi CH-37 vòng 9: 5 chữ số, giữ check/varchar/unique như 02.
  - [ ] Q-14 (02 câu 8): ảnh lưu ở đâu khi triển khai thật? **Đang chọn:** MVP lưu đĩa cục bộ theo `Storage:RootPath` (dev: `./storage/product-images`, không commit); môi trường thật dùng thư mục mount bền vững cùng máy chủ API. S3/MinIO chỉ đổi lớp `IImageStorage`, quyết lại trước T-602 (đóng gói).
  - [ ] Q-15 (02 câu 9): Admin có cần màn danh sách "Bị từ chối" không? **Đang chọn:** không có màn riêng trong MVP; W22 chỉ hiện Chờ duyệt; tra lại SP bị từ chối qua Nhật ký (UC-28, `product.reject`). Lỗ hổng mã `code` do SP bị từ chối: chấp nhận.
  - [ ] Q-16 (pm): dòng hàng cân khi lưu hóa đơn, server lấy thành tiền từ đâu? **Đang chọn:** app gửi chuỗi tem cân (`scaleBarcode`) trong dòng hóa đơn; server tự giải mã lại theo cấu hình hiện tại của cửa hàng để ra sản phẩm và thành tiền, không tin giá do client gửi (cùng tinh thần BR-13). Chuỗi tem chỉ dùng để kiểm, không lưu (Q-12). Đổi cấu hình giữa lúc quét và lúc lưu thì trả lỗi để app báo quét lại.
  - [ ] Q-17 (pm): BR-04b (12 số ↔ 13 số đầu `0`) có áp cho kiểm trùng barcode khi tạo/gắn không? **Đang chọn:** có. API kiểm trùng theo cả hai dạng trước khi lưu và báo 409 "Mã vạch đã được dùng cho sản phẩm X" như BR-07; unique ở DB vẫn chỉ trên chuỗi nguyên văn (không đổi 02).
- GĐ5 sửa lỗi (2026-11-25, sau T-507): BUG-035..041 giao ở FIX-022..FIX-026, thêm FIX-027 (ILike thiếu escape ở tìm hóa đơn), test lại ở T-510. BUG-038: pm chốt W21 đủ 8 cột từ 1280 px, W08 giữ cách ẩn cột của BUG-031 (lý do ở FIX-024). Các điểm backend-dev tự chọn ở 04 mục 10.14 (Staff không điều chỉnh tồn; `newQty` 0..999999, không cho đặt tồn âm; "Tồn không thay đổi" là lỗi 422; SuperAdmin xem dòng của cửa hàng không được gán nhưng ẩn `entityId`/`changes`/`message`/`path`) đã đối chiếu, khớp ma trận quyền 01 mục 2, UC23-2, BR-52, CH-31: không cần chủ dự án quyết.
- GĐ5 vòng 2 (2026-11-25, sau T-510): BUG-035..041 Đóng. BUG-042 (Minor, W10) giao FIX-028 (web-dev). Hai quan sát audit của tester (405 `/api/dashboard` ghi nhóm `Invoice`; 403 `STORE_NOT_SELECTED` ghi `security.error`/"Yêu cầu thất bại") pm quyết làm ngay ở FIX-029 (backend-dev) vì trái 04 mục 11 đã chốt ở FIX-026, sửa ở tầng chung, rẻ hơn để tới hồi quy T-601. Test lại ở T-511.
- GĐ6 (2026-11-25, sau T-601): BUG-043 (sổ tồn, `created_at` gán trước khóa dòng) giao FIX-030, BUG-044 (đăng nhập sai của Staff gắn `store_id`, trái BR-52/UC28-2) giao FIX-031, cả hai backend-dev, test lại ở T-607. T-602 (build API) chờ FIX-030, FIX-031; T-603, T-604 chạy ngay. T-606 chờ thêm T-607. Không cần chủ dự án quyết.
- GĐ7 (2026-11-26, sau T-704/T-705), pm quyết theo 01, không cần chủ dự án quyết:
  - BUG-045 là lỗi (không phải test case sai): UC01-5 và UC25-2 ghi rõ `store_code` có chữ thường/ký tự đặc biệt thì báo lỗi; tự bỏ `-` lặng lẽ tạo ra mã khác ý người nhập mà mã không sửa được sau khi lưu (BR-02). Cùng cách tự chuẩn hóa có ở cả W01 (`setup.ts`) và W17 (`stores.ts`). Giao FIX-032 (web-dev), test lại ở T-706.
  - TC-UC28-14: giữ như 04 và 02. BR-52 câu đầu: Admin xem mọi bản ghi có `store_id` = cửa hàng đang chọn, gồm cả dòng `System`/`Security` của chính cửa hàng đó; vế "Admin thường không xem ... sự kiện bảo mật/lỗi hệ thống của toàn hệ thống" chỉ nói dòng không gắn cửa hàng hoặc của cửa hàng khác. Kỳ vọng đúng: SuperAdmin thấy, Admin cùng cửa hàng thấy, Admin cửa hàng khác không thấy. Tester sửa câu chữ TC-UC28-14 ở T-706.
  - TC-UC28-12: đúng nghiệp vụ. BR-51 chỉ yêu cầu thao tác chính không hỏng và lỗi ghi nhật ký vào log máy chủ; không yêu cầu đệm/ghi bù, nên dòng audit trong lúc bảng lỗi bị mất là chấp nhận được (log máy chủ là dấu vết thay thế).
