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
10. Vòng 11 (2026-11-26): ảnh sản phẩm lưu trên Azure Blob Storage, container riêng tư, API cấp link SAS chỉ đọc ~10 phút; thay/xóa ảnh xóa blob cũ ngay; không chuyển ảnh ổ đĩa cũ; không có khóa Azure (dev) thì lưu ổ đĩa như cũ; app offline hiện "Không có ảnh" (BR-72, BR-73, CH-41..43). Làm ở GĐ8.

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
| devops | Docker, Caddy, CI/CD, backup, triển khai (GĐ10); sở hữu docs/06-trien-khai.md và `deploy/`, người đọc: pm, backend-dev, web-dev, mobile-dev, tester | theo .claude/agents/devops.md | không được `git push`; push/Release do chủ dự án |

Muốn tiết kiệm hơn: đổi `pm` sang `sonnet`, hoặc `tester` sang `haiku` cho vòng test lại (retest) đơn giản.

## 4. Phạm vi MVP
**Trong MVP**: F01-F09, F11-F20, F27 (nhật ký thao tác), F28-F31 (đa cửa hàng, sổ tồn), F32-F35 (tem cân, duyệt sản phẩm, tra giá offline, dán mã); 32 use case UC-01..UC-32; màn Tổng quan W07. Bảng DB theo 02: stores, users, user_stores, refresh_tokens, password_reset_tokens, staff_transfers, categories, units, products, stock_movements, invoices, invoice_items, store_counters, audit_logs (partition theo tháng); migration đầu cho toàn bộ + migration vòng 8 `AddApprovalScaleImageSync` (02 mục 9b: thêm cột vào stores, products, invoice_items, không có bảng mới). Ảnh lưu tệp ngoài DB (02 mục 3.4); từ vòng 11 kho ảnh chính thức là Azure Blob (GĐ8, sau MVP).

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
| GĐ8 | Ảnh sản phẩm trên Azure Blob (vòng 11): cột khóa blob + đánh dấu ổ đĩa/Azure; lớp lưu trữ theo interface (ổ đĩa, Azure); ghi/xóa blob cũ, chịu lỗi Azure; link SAS ~10 phút cho chi tiết, danh sách, lookup, catalog sync; web/app dùng SAS, lấy link mới khi hết hạn, giảm lượt đọc; app offline "Không có ảnh". Dev và test dùng Azurite, không cần khóa thật. Task T-801..T-810 (T-810 Hoãn chờ chủ dự án). **Chờ chủ dự án duyệt trước khi giao** | db, designer, backend-dev, web-dev, mobile-dev, tester | UC31-12..19 và hồi quy UC31-1..11 pass trên Azurite và chế độ ổ đĩa (T-809); không commit khóa |
| GĐ10 | Triển khai thật theo docs/06 (phương án A: Oracle VM + DuckDNS + Caddy): Dockerfile API arm64, compose prod + Caddyfile, web prod, ký APK, backup → Azure, GitHub Actions, lên VM + HTTPS, hồi quy production, phát hành APK v1.0. Task D-01, D-02, D-04..D-10. Push/Secrets/Release do chủ dự án | devops, web-dev, mobile-dev, tester | D-01..D-10 pass; `https://<tên>.duckdns.org` chạy, APK thật dùng được |
| GĐ11 | Hạn sử dụng sản phẩm (2026-12-01): trường tùy chọn, chỉ ngày; nhập/sửa/xóa ở W09, A12; hiển thị ở W08, A07 (cả offline), A11, A11b. Đặc tả mục 10, task T-1101..T-1108 (mục 10.8). **Chờ chủ dự án trả lời Q-22..Q-27 trước khi giao** | ba, db, designer, backend-dev, web-dev, mobile-dev, tester | T-1108 pass trên web, API, Android; không Blocker/Major mở |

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
| M6 | GĐ8 xong trên Azurite: T-801..T-809 pass, không Blocker/Major mở | Chưa (T-801..T-808 Xong; T-809 xong phần API + web, phần app chuyển T-810; còn FIX-036, FIX-037 + T-811) |
| M6b | Ảnh chạy trên Azure thật: T-810 pass (gồm phần app của T-809) | Đạt (T-810 Xong 2026-11-26; BUG-047, BUG-048 Minor sửa ở FIX-036, test ở T-811) |
| M7a | GĐ10 local: D-01, D-02, D-04, D-05, D-06 pass trên máy local | Chưa |
| M7 | GĐ10 production: D-08, D-09 pass trên `https://<tên>.duckdns.org`; APK v1.0 phát hành (D-10) | Chưa (chờ chủ dự án: VM Oracle, tên DuckDNS Q-D7, push + Secrets, Release) |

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
- **GĐ8 – Azure Blob**: (1) hạn mức gói free (20.000 lượt đọc/tháng, chỉ 12 tháng đầu của tài khoản free) dễ vượt nếu danh sách tải nhiều ảnh nhỏ và link SAS đổi mỗi lần (mất cache): T-806 giữ link ổn định trong khung hạn, T-807/T-808 tải lười, lấy link mới chỉ khi lỗi, T-809 đo lượt đọc thực tế. Theo Q-18 (b) và Q-19 (a), ở chế độ Azure client không có cơ chế đệm ảnh riêng (chế độ ổ đĩa giữ đệm RAM cũ): web chỉ dựa cache mặc định của trình duyệt, app chỉ có mức mặc định của widget ảnh, nên app tốn lượt đọc hơn; nếu T-809 ước tính vượt hạn mức thì pm đưa lại cho chủ dự án quyết. (2) Chuỗi kết nối chứa khóa tài khoản (toàn quyền): chỉ qua user-secrets/biến môi trường, có lệnh grep chặn commit; lộ khóa thì chủ dự án xoay khóa trên portal. (3) Link SAS ai có cũng xem được tới khi hết hạn (đã chấp nhận ở CH-41). (4) Azurite có thể khác Azure thật ở chi tiết (SAS, public access): T-810 kiểm lại trên Azure thật. (5) Ảnh ổ đĩa cũ thành "Không có ảnh" khi bật Azure (CH-43): cửa hàng cần chụp lại.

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
  - [x] Q-14 (02 câu 8): ảnh lưu ở đâu khi triển khai thật? **Đã chốt vòng 11: Azure Blob Storage (GĐ8); phần địa chỉ máy chủ thật/phát hành APK vẫn mở ở 6a #2.** Lựa chọn cũ: MVP lưu đĩa cục bộ theo `Storage:RootPath` (dev: `./storage/product-images`, không commit); môi trường thật dùng thư mục mount bền vững cùng máy chủ API. S3/MinIO chỉ đổi lớp `IImageStorage`, quyết lại trước T-602 (đóng gói).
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
- GĐ8 (2026-11-26, vòng 11, ảnh trên Azure Blob). Kế hoạch T-801..T-810 ở tasks.md đã được chủ dự án duyệt (2026-11-26); T-801..T-804 Sẵn sàng.
  - [x] **Duyệt kế hoạch GĐ8** (00 mục 5, tasks.md GĐ8). Đã duyệt 2026-11-26.
  - [x] Q-18 (mâu thuẫn cần chủ dự án quyết, chặn T-808). **Đã chốt 2026-11-26: chọn (b).** Không lưu đệm ảnh ở client. Web không thêm cơ chế đệm riêng (không Service Worker/Cache API/IndexedDB/blob URL giữ ảnh, không nhớ link trong bộ nhớ), chỉ có hành vi mặc định của trình duyệt theo header `Cache-Control` của blob. App không đệm ảnh, kể cả trong RAM ngoài mức mặc định của widget ảnh (không `precacheImage`, không chỉnh `imageCache`, không giữ byte ảnh trong biến/Map, không gói đệm ra đĩa). BR-71/BR-73 giữ nguyên, ba không phải sửa 01. Đã sửa T-807, T-808, T-809 theo. Nội dung câu hỏi gốc: yêu cầu "giảm lượt đọc, ví dụ cache ảnh trên client" va với BR-71/BR-73 ("app không lưu sẵn/đệm ảnh trên máy"). **pm đề xuất:** web dùng cache trình duyệt theo URL (link SAS ổn định trong khung hạn); app chỉ giữ ảnh trong RAM khi app đang mở (cache mặc định của Flutter), không ghi xuống bộ nhớ máy, tắt app là mất, offline vẫn hiện "Không có ảnh". Nếu chủ dự án cho phép cache ra đĩa trên app thì ba phải sửa BR-71/BR-73 trước. Chọn: (a) theo đề xuất, (b) app không đệm gì kể cả RAM (tốn lượt đọc hơn), (c) cho phép cache ra đĩa (ba sửa 01).
  - [x] Q-19 (phạm vi Q-18). **Đã chốt 2026-11-26: chọn (a).** Q-18 (b) "không đệm ảnh ở client" chỉ áp cho chế độ Azure (link SAS). Chế độ ổ đĩa (dev, không chuỗi kết nối) giữ nguyên bộ đệm RAM hiện có: web `Map` trong `shared/product-image.ts`, app `ImageCache2` trong `product_image.dart`. Đã sửa T-807, T-808 theo; hai task chờ T-806. Nội dung câu hỏi gốc: code hiện có đã đệm ảnh trong RAM ở chế độ ổ đĩa (ảnh tải qua API kèm JWT): web `src/web/src/app/shared/product-image.ts` (`Map` URL → `blob:` URL), app `src/mobile/lib/features/products/product_image.dart` (`ImageCache2`, tối đa 200 ảnh). Chế độ này không tốn lượt đọc Azure. Q-18 (b) có áp cho chế độ ổ đĩa không? (a) chỉ áp chế độ Azure, giữ nguyên đệm cũ ở chế độ ổ đĩa (pm đề xuất: ít đổi code, đúng mục đích giảm lượt đọc Azure); (b) áp cả 2 chế độ: bỏ `Map`/`ImageCache2`, mỗi lần hiện ảnh gọi lại API.
  - pm quyết (2026-11-26), không cần chủ dự án quyết, chủ dự án chỉ trả lời nếu muốn khác:
    - Đề xuất của db (02 mục 9c, "Ảnh hưởng tới chỗ đã có"): bật Azure không chạm hàng loạt để đổi mốc catalog. **Chấp nhận.** Lý do: kết quả người dùng thấy giống hệt sau khi đồng bộ đầy đủ (ảnh ổ đĩa khi bật Azure đều là "Không có ảnh" theo CH-43/UC31-19); khác biệt chỉ là app gửi thêm 1 request bị 404 từ API, không tốn lượt đọc blob. T-808 phải xử lý 404 này thành "Không có ảnh", không lấy link mới, không lặp.
    - Designer (03 mục 3.3): chữ 10 trong ô 48x48 là ngoại lệ duy nhất dưới cỡ 12. **Chấp nhận** (đạt tiêu chí T-802 "biểu tượng + chữ ngắn", luôn có icon + nhãn trợ năng). Chạm vào ô lớn (W09, A07, A12) thử tải lại im lặng: **chấp nhận**, là thao tác do người dùng chủ động nên không trái Q-18 (b); mỗi lần chạm tối đa 1 lượt lấy link mới + 1 lần tải, app mất mạng thì không gửi request. Đã ghi vào T-807, T-808.
  - Ngữ cảnh Azure (chủ dự án báo 2026-11-26):
    - Đã tạo Storage Account `grocerystoreimg7k3` (Southeast Asia, LRS) và container riêng tư `product-images` (mục 1, 2 dưới đã xong).
    - Soft delete blob tắt (blob xóa là mất ngay, khớp CH-42); truy cập ẩn danh tắt.
    - Chuỗi kết nối: chủ dự án đã đặt `Storage:Azure:ConnectionString` bằng `dotnet user-secrets` trên máy dev (2026-11-26, mục 3 xong); link SAS Azure thật tải được trên emulator. Agent không hỏi, không ghi chuỗi kết nối. T-810 Sẵn sàng, chờ emulator chạy lại.
    - DB dev đã xóa đường dẫn ảnh của 7 sản phẩm (cột ảnh null): T-801 chạy thử DDL và T-803/T-809 lập dữ liệu test không dựa vào ảnh ổ đĩa sẵn có trên DB dev; ca UC31-19 (ảnh ổ đĩa khi bật Azure) phải tự tạo dữ liệu.
  - Việc của chủ dự án (không chặn T-801..T-809, chặn T-810):
    1. Tạo Storage Account (gợi ý: Standard, LRS, Hot, vùng Southeast Asia), tắt "Allow Blob anonymous access".
    2. Tạo container riêng tư (gợi ý tên `product-images`; tên khác thì báo pm).
    3. Đưa chuỗi kết nối cho người đặt cấu hình bằng kênh riêng (không dán vào chat, file docs hay commit); được đặt bằng `dotnet user-secrets` trên máy dev hoặc biến môi trường trên máy chủ.
    4. Biết trước: gói free chỉ miễn phí 12 tháng đầu và giới hạn ~20.000 lượt đọc/10.000 lượt ghi mỗi tháng; quá thì tính phí (nhỏ). Nên đặt cảnh báo chi phí (Budget alert) trên portal.
    5. Emulator `Pixel_7` treo (màn đen, Impeller "texture size (0,0)", adb không trả lời): chủ dự án khởi động lại emulator (cold boot) rồi báo; T-810 chờ việc này.
  - Sau T-809 (2026-11-26, phần API + web; phần app chuyển T-810). pm quyết, chủ dự án chỉ trả lời nếu muốn khác:
    - BUG-046 (Minor, W08 dòng cao 69 px thay vì 56): FIX-033 (web-dev), test lại ở T-811.
    - Rủi ro (a) xóa mềm SP có ảnh không xóa blob (TC-UC31-17c): **ghi tồn đọng, không sửa.** 01 không yêu cầu (CH-42 chỉ nói thay/xóa ảnh; BR-71 chỉ yêu cầu không hiện ảnh của SP xóa mềm); xóa mềm giữ dữ liệu để có thể khôi phục (BR-25, Sau MVP), xóa blob lúc đó sẽ làm mất ảnh. Blob còn dòng `products` tham chiếu không phải mồ côi; tốn dung lượng không đáng kể, không tốn lượt đọc. Tester sửa câu chữ TC-UC31-17 (c) ở T-810. Nếu sau này muốn dọn: thêm việc dọn blob của SP xóa mềm quá N ngày (cần ba thêm quy tắc vào 01).
    - Rủi ro (b) PUT ảnh khi Azure không kết nối được treo vài chục giây, W09 không có chỉ báo chờ: **tạo FIX.** Trái yêu cầu phi chức năng 01 (ảnh tải xong <= 10 giây) và 03 (nút loading, chặn bấm đúp BR-35). FIX-034 (backend-dev, 503 trong <= 10 s) và FIX-035 (web-dev, W09 chỉ báo chờ) chạy song song; A12 kiểm ở T-810, thiếu thì tester ghi bug. Test lại ở T-811.
    - Rủi ro (c) SP 92 xóa mềm giữ `image_path` trỏ tới blob đã bị dọn: **ghi tồn đọng, chỉ dọn dữ liệu dev.** Nguyên nhân là tester dọn blob thủ công trong T-809, không phải lỗi code (theo (a), blob lẽ ra còn). Tester đưa SP 92 về nhất quán ở T-810; từ nay không xóa blob thủ công của SP còn khóa trong DB.
  - Sau T-810 (2026-11-26). pm quyết, chủ dự án chỉ trả lời nếu muốn khác:
    - BUG-047 (A12 không có chỉ báo khi PUT ảnh) và BUG-048 (tệp `image_picker` còn trong `cache/`, trái BR-71/73 nghĩa "không để ảnh trên máy"): cùng màn A12, gộp FIX-036 (mobile-dev), test lại ở T-811.
    - `files/catalog.json` lưu `thumbUrl` (link SAS hạn 10 phút) cho danh mục offline: **chấp nhận, không phải bug.** Là đường dẫn, không phải ảnh (BR-73 chỉ cấm lưu ảnh); link hết hạn sau 10 phút như CH-41.
    - DELETE ảnh (backend báo sau FIX-034: DB đổi trước, blob dọn kiểu cố gắng, luôn 204 nên Azure lỗi để lại blob mồ côi): **đổi thứ tự**, xóa blob trước, lỗi thì 503 và DB không đổi. Lý do: CH-42 "xóa blob cũ ngay"; tiêu chí 0 mồ côi của T-809/T-810; thống nhất với PUT (UC31-16: kho lỗi thì báo lỗi, dữ liệu SP không đổi). Rủi ro ngược lại (blob đã xóa nhưng DB lỗi) chỉ làm ảnh hiện "Không có ảnh" và DELETE lại được 204, không tốn dung lượng, không lộ dữ liệu. PUT thay ảnh giữ nguyên thứ tự (tải mới trước để không mất ảnh). Giao FIX-037 (backend-dev), test ở T-811.
  - [x] Q-20 **Đã chốt (2026-11-26): tạm thời KHÔNG trả phí phần vượt.** Cách bảo vệ hạn mức pm đề xuất: (1) không đổi code, chủ dự án làm trên portal: Budget của subscription mức thấp (vd 1 USD, cảnh báo ở 50%/100%) và Azure Monitor metric alert trên Storage Account `Transactions` lọc `ApiName = GetBlob`, cảnh báo khi tổng tháng chạm 16.000 (80%). Lưu ý: Budget và alert chỉ cảnh báo, không tự chặn phí; khi nhận cảnh báo thì chủ dự án tự quyết (vd tạm gỡ chuỗi kết nối để API về chế độ ổ đĩa dự phòng). (2) Vì Q-21 đưa cả dev/test hằng ngày lên Azure (lượt đọc tăng thêm), đề xuất nới Q-18 cho app về (a) cũ: giữ ảnh trong RAM khi app đang mở (không ghi đĩa, không sửa 01 vì BR-71/73 chỉ cấm lưu ảnh trên máy), quét lại cùng SP trong phiên không tốn lượt. Cần đổi code app nên tạo T-901 (mobile-dev) + T-902 (tester) ở GĐ9, trạng thái **Chờ duyệt**, chưa giao. Web giữ nguyên (đã dùng đệm trình duyệt theo URL SAS). Nội dung cũ: **Số đo T-810 (Azure thật):** A1 = 10, A2 = 6-10 GET/10 SP; với N = 500 lượt quét/ngày tổng web + app ra 12.000-18.000 lượt đọc/tháng, bằng 60-90% hạn mức 20.000. **Kết luận đề xuất: giữ (a)** (không đổi code, không sửa 01): chưa vượt hạn mức; đặt Budget alert trên portal và cảnh báo khi lượt đọc tháng chạm 16.000 (80%); áp Q-21 (a) để lượt đọc của dev/test không ăn vào hạn mức. Chuyển (b) (giữ ảnh trong RAM khi app mở, chỉ đổi code app) khi một trong các điều kiện xảy ra: số đo thực tế vượt 80% hai tháng liền, lượt quét > ~550/ngày, thêm máy bán hoặc cửa hàng thứ hai dùng chung tài khoản. Sau 12 tháng đầu gói free hết hạn thì mọi lượt đọc tính phí (mức nhỏ), khi đó cân nhắc lại (b). Nội dung gốc: hạn mức 20.000 lượt đọc blob/tháng có thể bị vượt. Số đo T-809: web 19 GET khi mở W08 lần đầu, 0 khi mở lại/F5 trong khung hạn, mỗi khung hạn mới khoảng 1 GET/ảnh (ước tính 3.000/tháng nếu tải lại W08 5 lần/ngày; cận trên 28.800/tháng nếu 1 máy mở W08 liên tục 8 giờ). App chưa đo (T-810 đo A1, A2); theo Q-18 (b) mỗi lượt quét SP có ảnh có thể là 1 GET: 500 lượt/ngày khoảng 15.000/tháng chỉ riêng app. Phương án: (a) giữ nguyên Q-18 (b), đặt Budget alert, chấp nhận trả phí phần vượt (phí tính theo mỗi 10.000 lượt đọc, mức nhỏ; sau 12 tháng đầu gói free hết hạn thì mọi lượt đọc đều tính phí); (b) nới Q-18 cho app thành (a) cũ: giữ ảnh trong RAM khi app đang mở (cache mặc định của Flutter, không ghi đĩa, không phải sửa 01), quét lại cùng SP trong phiên không tốn lượt; (c) thẻ quét A07 chỉ hiện ảnh nhỏ hoặc chỉ tải ảnh khi chạm (ba sửa BR-71, designer sửa 03); (d) cho phép đệm ảnh ra đĩa trên app (ba sửa BR-71/BR-73). **Mặc định đề xuất: (a)** và quyết lại sau khi T-810 có A1, A2 và tổng ước tính; nếu tổng ước tính > 20.000/tháng thì pm đề xuất chuyển (b) (chỉ đổi code app, ít rủi ro).
  - [x] Q-21 **Đã chốt (2026-11-26): chọn Azure toàn bộ, kể cả dev và test hằng ngày.** API 5080 mặc định (Development, user-secrets) chạy Azure thật; bỏ quy định chạy chế độ ổ đĩa hằng ngày; "cấu hình mặc định" ở các task từ nay nghĩa là Azure. Chế độ ổ đĩa chỉ còn là dự phòng khi thiếu chuỗi kết nối (UC31-13). Kèm theo (2026-11-26): chủ dự án đồng ý giữ đơn vị "Kg"; thư mục `storage/product-images` cũ chủ dự án đã xóa. Nội dung cũ: user-secrets chỉ nạp ở môi trường Development, nên từ nay API 5080 chạy mặc định (Debug, Development) là chế độ Azure thật: mọi lần dev/test hằng ngày mở W08 hay quét trên app đều tốn lượt đọc của hạn mức Q-20 và ghi ảnh test lên container thật. Phương án: (a) API 5080 hằng ngày chạy chế độ ổ đĩa (đặt biến môi trường `Storage__Azure__ConnectionString` rỗng khi chạy), chỉ bật Azure thật khi test có chủ đích (T-810, T-811); user-secrets giữ nguyên; (b) để API 5080 dùng Azure thật mặc định. **Mặc định đề xuất: (a).** Quy định "cuối task chạy lại API 5080 ở cấu hình mặc định, ổ đĩa" ở GĐ8 tasks.md hiểu theo (a).
- GĐ11 (2026-12-01), hạn sử dụng sản phẩm: câu hỏi Q-22..Q-27 ở mục 10.7.

## 10. Thiết kế nghiệp vụ: Hạn sử dụng sản phẩm (GĐ11, 2026-12-01)
Nguyên văn yêu cầu: "khi thêm sản phẩm mặc định là k có hạn, nếu nhập hạn sử dụng thì gắn hạn cho sản phẩm này, hiện thị hạn của sản phẩm nếu có hạn". Phạm vi chỉ đúng câu trên: lưu, sửa, xóa, hiển thị một ngày hạn trên mỗi sản phẩm. Không làm: quản lý theo lô, cảnh báo sắp/đã hết hạn, chặn bán, lọc/sắp xếp/báo cáo theo hạn, in hạn trên hóa đơn. Mục này là đặc tả tạm của pm; ba chuyển thành BR/TCCN chính thức trong 01 ở T-1101 (mã BR đề xuất: BR-74).

### 10.1 Quy tắc
- HSD-1 Dữ liệu: mỗi sản phẩm có 0 hoặc 1 hạn sử dụng. Hạn là **ngày lịch** (ngày/tháng/năm, không giờ, không múi giờ), hiểu theo lịch Việt Nam. Đây là ngoại lệ có chủ đích của quy định "thời gian lưu timestamptz UTC" trong CLAUDE.md: hạn ghi trên bao bì là một ngày, không phải một thời điểm; lưu dạng ngày để không bị lệch ngày khi đổi múi giờ.
- HSD-2 Mặc định: thêm sản phẩm không nhập hạn = "không có hạn" (null). Trường không bắt buộc ở mọi nơi tạo sản phẩm (W09, A12, tạo nhanh từ mã lạ).
- HSD-3 Sửa/xóa: người có quyền sửa sản phẩm đặt, đổi hoặc xóa hạn (xóa = về "không có hạn") trong form Sửa. Một sản phẩm chỉ một hạn: hàng về lô mới có hạn khác thì sửa đè (xem Q-26).
- HSD-4 Kiểm tra: ngày phải có thật (31/02 bị từ chối) và trong khoảng 01/01/2000..31/12/2099 (chặn gõ nhầm năm); sai thì báo tại ô "Hạn sử dụng không hợp lệ", không lưu. Ngày trong quá khứ: theo Q-22, mặc định cho lưu, không cảnh báo.
- HSD-5 Quyền: theo quyền thêm/sửa sản phẩm hiện có, không thêm cờ mới. Admin/SuperAdmin và Staff cờ `can_manage_products` bật: nhập/sửa/xóa. Staff cờ tắt: chỉ xem. Mọi vai trò xem được hạn (không phải thông tin ẩn như giá nhập).
- HSD-6 Duyệt (BR-58..60): Staff tạo SP kèm hạn thì SP vẫn `Pending` như thường; Staff sửa hạn của SP `Approved` không cần duyệt lại (như sửa giá bán, BR-60). Màn duyệt W22 và lệnh duyệt/duyệt hàng loạt không thêm ô hạn; Admin muốn sửa hạn thì vào W09.
- HSD-7 Hiển thị: định dạng `dd/MM/yyyy`, nhãn "HSD". Không có hạn: ở form hiện ô trống với chữ mờ "Không có hạn"; ở danh sách/thẻ thì không hiện gì (W08 ô trống). Không đổi màu, không nhãn "Đã hết hạn" (xem Q-23).
- HSD-8 Offline: hạn nằm trong danh mục offline (thêm vào danh sách trường của BR-65); đổi/xóa hạn làm SP được đồng bộ gia tăng lại (BR-66). Thẻ quét offline hiện hạn như online.
- HSD-9 Nhật ký: sửa hạn ghi trong dòng `catalog.product_update` hiện có, `changes.expiry_date` dạng `{old,new}` (chuỗi `yyyy-MM-dd` hoặc null). Không thêm tên thao tác mới. Tra cứu không ghi nhật ký (giữ CH-29).
- HSD-10 Không đổi: hóa đơn (không chụp hạn vào dòng hóa đơn), sổ tồn, tồn, giá, tem in (theo Q-24), tra cứu/tìm kiếm (không tìm theo hạn).

### 10.2 Nơi nhập và hiển thị
| Nơi | Thay đổi |
|---|---|
| W09 Form sản phẩm (thêm/sửa) | Ô "Hạn sử dụng" tùy chọn: chọn lịch hoặc gõ `dd/MM/yyyy`, chữ mờ "Không có hạn", nút xóa (x) khi có giá trị. "Lưu và thêm tiếp" (UC10-13) làm trống ô hạn (không giữ như danh mục/đơn vị) |
| W08 Danh sách sản phẩm | Cột "HSD" (`dd/MM/yyyy`, trống khi không có hạn). Ở 1024 px ẩn hay giữ cột do designer chốt cùng quy tắc ẩn cột hiện có (BUG-031/038) |
| W11 In tem, W14/W15 Hóa đơn, W22 Duyệt | Không đổi (W11 theo Q-24) |
| A12 Form sản phẩm (thêm, sửa, tạo nhanh từ mã lạ) | Ô "Hạn sử dụng" tùy chọn, chạm mở lịch (tiếng Việt), nút "Xóa hạn" khi có giá trị. Mất mạng: form vẫn vô hiệu lưu như BR-64 |
| A07 Thẻ thông tin khi quét (Tra giá và Bán hàng, online và offline) | Dòng "HSD: dd/MM/yyyy" khi có hạn; không có hạn thì không có dòng này |
| A11 Danh sách, A11b Chi tiết | A11: thêm "HSD dd/MM/yyyy" vào dòng phụ khi có hạn. A11b: dòng "Hạn sử dụng" khi có hạn |
| A08 Giỏ, A13 Hóa đơn của tôi, A15 | Không đổi |

### 10.3 Tác động DB (chi tiết do db ghi ở 02, T-1102)
- `products` thêm 1 cột kiểu ngày (đề xuất `expiry_date date NULL`), không giá trị mặc định ngoài null, không index (không tra theo hạn). Không bảng mới. SP hiện có sau migration đều null (= không có hạn), không cần chuyển dữ liệu.
- Đổi hạn phải đổi `catalog_updated_at` (mốc đồng bộ offline, 04 mục 10.13); db ghi rõ do trigger hay do code.

### 10.4 Tác động API (chi tiết do backend-dev ghi ở 04 mục 10.8, 10.13, T-1104)
- `Product` (danh sách, theo id, lookup, `/mine`, phản hồi POST/PUT/approve/attach barcode) và item `upserts` của `/api/catalog/sync` thêm `expiryDate`: chuỗi `yyyy-MM-dd` hoặc null.
- POST `/api/products`: `expiryDate?` không gửi hoặc null = không có hạn.
- PUT `/api/products/{id}`: không gửi khóa `expiryDate` = giữ nguyên (để app cũ đã cài không vô tình xóa hạn); gửi null = xóa hạn; gửi ngày = đặt hạn. Cùng kiểu với `costPrice` của Admin. Đổi hạn đi theo `version` như các trường khác.
- Sai định dạng/ngày không có thật/ngoài 2000-01-01..2099-12-31: 422 `errors.expiryDate` "Hạn sử dụng không hợp lệ.". Quyền, 403, 404 truy cập chéo, `STORE_INACTIVE`, `VERSION_CONFLICT` giữ như hiện có. Không có endpoint mới.
- Server không so sánh hạn với "hôm nay" (không cảnh báo, không chặn), nên không phụ thuộc múi giờ máy chủ.

### 10.5 Rủi ro kỹ thuật cần dev chú ý
- Lệch 1 ngày do múi giờ: web không dùng `toISOString()`/`new Date('yyyy-MM-dd')` để gửi/hiện hạn (đổi qua UTC làm lùi ngày); app không chuyển `DateTime` sang UTC. Gửi và hiện từ ngày/tháng/năm thuần.
- Danh mục offline đã lưu trên máy từ trước không có trường hạn: đọc thiếu trường = null. Không cần ép tải lại toàn bộ vì mọi SP bắt đầu null và đổi hạn làm SP đồng bộ lại.

### 10.6 Tiêu chí nghiệm thu (tester chuyển thành test case trong 05 ở T-1107)
- HSD-AC1: Admin tạo SP không nhập hạn → DB `expiry_date` null; W08 ô HSD trống; A07, A11, A11b không có dòng HSD.
- HSD-AC2: Admin tạo SP trên web với hạn 01/12/2026 → DB `2026-12-01`; mở lại W09 hiện `01/12/2026`; W08 hiện `01/12/2026`; quét trên app A07 hiện "HSD: 01/12/2026". Lặp trên A12 với 31/12/2026: không lệch ngày ở mọi nơi.
- HSD-AC3: sửa hạn sang ngày khác → mọi nơi hiện ngày mới; nhật ký `catalog.product_update` có `changes.expiry_date` `{old,new}`.
- HSD-AC4: xóa hạn (nút x trên W09, "Xóa hạn" trên A12) → DB null, không còn hiển thị; nhật ký có `{old: "...", new: null}`.
- HSD-AC5: PUT không có khóa `expiryDate` → hạn giữ nguyên (API test).
- HSD-AC6: nhập 31/02/2026, `abc`, năm 1999 hoặc 2100 → báo "Hạn sử dụng không hợp lệ", API 422 `errors.expiryDate`, DB không đổi.
- HSD-AC7: ngày quá khứ (theo Q-22 mặc định) lưu được, hiển thị như ngày thường.
- HSD-AC8: Staff cờ bật tạo SP kèm hạn trên A12 → `Pending`, có hạn; sửa hạn SP `Approved` → vẫn `Approved`. Staff cờ tắt thấy hạn ở A07/A11 nhưng PUT đổi hạn → 403.
- HSD-AC9: Admin đặt hạn cho SP X trên web, app đồng bộ, tắt mạng, quét X → A07 offline hiện "HSD: dd/MM/yyyy" đúng ngày.
- HSD-AC10: token cửa hàng A PUT hạn vào SP của cửa hàng B → 404, SP B không đổi.
- HSD-AC11: "Lưu và thêm tiếp" trên W09 sau khi lưu SP có hạn → ô hạn của form mới trống.
- HSD-AC12: hóa đơn, tem in (W11), sổ tồn không đổi so với trước GĐ11 (hồi quy nhanh tạo hóa đơn và in tem cho SP có hạn).

### 10.7 Câu hỏi mở cho chủ dự án (chặn giao GĐ11; trả lời theo số, không trả lời = dùng mặc định đề xuất)
- [ ] Q-22 Hạn đã qua (ngày trước hôm nay) khi nhập: (a) cho lưu, không cảnh báo; (b) cho lưu sau hộp xác nhận "Hạn sử dụng đã qua. Vẫn lưu?"; (c) chặn. **Đề xuất: (a)**, đơn giản nhất, không chặn việc ghi lại hạn của hàng đã có trên kệ.
- [ ] Q-23 Hàng đã hết hạn có cần đánh dấu khi hiển thị (vd chữ đỏ "Đã hết hạn" ở A07, W08; chỉ hiển thị, vẫn bán được)? **Đề xuất: không**, chỉ hiện ngày đúng như yêu cầu. Nếu cần thì là vòng sau (so với ngày hôm nay giờ Việt Nam).
- [ ] Q-24 Tem in (W11, chỉ SP không barcode) có in "HSD: dd/MM/yyyy" khi SP có hạn không? **Đề xuất: không** (tem dán kệ dùng lâu, hạn đổi theo lô thì tem sai).
- [ ] Q-25 Bao bì chỉ ghi tháng/năm (vd "HSD 12/2026"): **Đề xuất:** chỉ nhập ngày đủ, người nhập tự chọn ngày cuối tháng; không thêm kiểu nhập tháng/năm.
- [ ] Q-26 Xác nhận một SP chỉ một hạn: hàng cùng mã nhưng khác lô/khác hạn thì sửa đè hạn mới nhất. **Đề xuất: đúng như vậy**; quản lý theo lô (nhiều hạn, tồn theo lô) là tính năng lớn, gắn với F21 nhập hàng Sau MVP.
- [ ] Q-27 Các tính năng liên quan KHÔNG làm lần này, cần thì đặt vòng sau: cảnh báo sắp hết hạn (thẻ ở W07, thông báo), lọc/sắp xếp danh sách theo hạn, chặn hoặc cảnh báo khi bán hàng hết hạn, báo cáo hàng hết hạn. **Đề xuất: giữ ngoài phạm vi.**

### 10.8 Task GĐ11
Xem docs/tasks.md mục GĐ11 (T-1101..T-1108).
