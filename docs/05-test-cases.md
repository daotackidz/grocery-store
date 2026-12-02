# Test case

Chủ sở hữu: tester. Người đọc: pm. Căn cứ: TCCN trong docs/01-nghiep-vu.md mục 5. Mã test case = `TC-` + mã TCCN (ví dụ TC-UC02-3 kiểm UC02-3). Kịch bản chéo cửa hàng mã `TC-XS-n`.
Trạng thái đợt này: chỉ mới viết, chưa chạy. Cột "KQ" để trống (Pass/Fail/Chặn) khi chạy, Fail ghi BUG-xxx vào docs/bugs.md.
Chưa có docs/04-api-contract.md nên bước API ghi theo chức năng; khi có contract tester bổ sung đường dẫn.

## Quy ước chung
- Nền tảng: W = Web (:4200), A = App emulator, API = gọi trực tiếp API :5080 (curl), DB = đối chiếu psql (chỉ SELECT).
- Dữ liệu mẫu (01-nghiep-vu mục 7): cửa hàng A `TH01` "Tạp hóa A", B `TH02` "Tạp hóa B"; `root` (SuperAdmin, gán A+B), `admin` (Admin, A+B), `admin2` (Admin, chỉ A); Staff `nv1` (cờ tắt, A), `nv2` (cờ bật, A), `nvb1` (cờ tắt, B). Mật khẩu mẫu lấy từ script seed.
- A có SP000001 "Nước suối 500ml" 5.000 đ, SP000002 "Mì gói" 4.500 đ barcode `8934563138164`, SP000003 "Nước ngọt lon" 12.000 đ. B có SP000001 "Mì gói" 5.000 đ cùng barcode.
- Mọi test case lỗi: kiểm thêm thông báo tiếng Việt, không có console error ngoài lỗi dự kiến, và bản ghi nhật ký tương ứng (BR-49) khi đã có UC-28.
- Test case cần DB sạch (UC-01) chạy trước, trên DB rỗng; sau đó nạp seed để chạy các nhóm còn lại.
- "Reset" = chạy lại script seed.

## Nhóm A: Tài khoản và phiên

### UC-01 Đăng ký SuperAdmin lần đầu (DB rỗng, chạy trước khi seed)
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC01-1 | W | Mở http://localhost:4200 khi chưa có user | DB không có user | Chuyển tới trang "Thiết lập hệ thống", không phải trang đăng nhập |
| TC-UC01-2 | W, DB | Nhập đủ hợp lệ, bấm "Tạo tài khoản" | Cửa hàng "Tạp hóa A", `TH01`; họ tên, user `root`, email hợp lệ, mật khẩu `Abcd1234`, nhập lại giống | Vào tổng quan cửa hàng TH01, đã đăng nhập. SELECT: đúng 1 user role SuperAdmin, 1 store `TH01`, user được gán store đó |
| TC-UC01-3a | W | Mật khẩu 7 ký tự | `Abc1234` | Lỗi tiếng Việt ngay tại ô, không tạo (DB không có user) |
| TC-UC01-3b | W | Mật khẩu chỉ chữ / chỉ số | `abcdefgh` / `12345678` | Lỗi thiếu chữ/số, không tạo |
| TC-UC01-3c | W | Nhập lại mật khẩu không khớp | `Abcd1234` vs `Abcd1235` | Lỗi tại ô nhập lại, không tạo |
| TC-UC01-3d | W | Email sai định dạng | `abc@`, `abc` | Lỗi email, không tạo |
| TC-UC01-5a | W | Bỏ trống tên cửa hàng | tên rỗng | Báo lỗi, không tạo |
| TC-UC01-5b | W | `store_code` sai | `T` (1 ký tự), `TH01234567X` (11), `th01`, `TH-1`, rỗng | Báo lỗi từng trường hợp, không tạo |
| TC-UC01-4a | API | Sau TC-UC01-2, gọi API đăng ký | Payload hợp lệ | 403 hoặc 404, DB vẫn 1 SuperAdmin |
| TC-UC01-4b | W | Sau khi có user, mở trực tiếp đường dẫn trang thiết lập (chưa đăng nhập) | - | Chuyển về đăng nhập, không hiện form thiết lập |

### UC-02 Đăng nhập
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC02-1 | W, A | Đăng nhập đúng; trên app tắt hẳn rồi mở lại | `nv1` (app), `admin2` (web) | Vào màn chính (Web: tổng quan; App: màn quét). Mở lại app vẫn còn phiên, không hỏi đăng nhập |
| TC-UC02-2a | W, A | Đăng nhập sai mật khẩu | `nv1` + mật khẩu sai | "Sai tên đăng nhập hoặc mật khẩu" |
| TC-UC02-2b | W, A | Đăng nhập tên không tồn tại | `khongco` + bất kỳ | Cùng thông báo như 2a (không lộ cái nào sai); thời gian phản hồi tương đương |
| TC-UC02-3 | API, W | Sai mật khẩu 5 lần liên tiếp rồi lần 6 bằng mật khẩu đúng | `nv1` | Lần 6 báo khóa tạm 15 phút dù đúng mật khẩu. DB: ghi nhận số lần sai/thời điểm khóa. Sau reset thì xóa khóa |
| TC-UC02-4 | W, A | Admin khóa `nv1`, `nv1` đăng nhập app | `nv1` bị khóa | "Tài khoản đã bị khóa, liên hệ chủ cửa hàng" |
| TC-UC02-5 | W, A | Staff đăng nhập web; Staff đăng nhập app | `nv1`/`nv2` | Web: "Tài khoản không có quyền truy cập web quản trị", không vào được. App: vào được |
| TC-UC02-6a | W | Chưa đăng nhập, mở thẳng `/products`, `/invoices`, `/staff`... | - | Chuyển về đăng nhập |
| TC-UC02-6b | API | Gọi API cần quyền không có token / token rác / token hết hạn | - | 401 định dạng lỗi thống nhất |
| TC-UC02-7 | W | `admin2` (chỉ A) đăng nhập | `admin2` | Vào thẳng tổng quan A, không có màn chọn cửa hàng |
| TC-UC02-8 | W, A | `admin` (A, B) đăng nhập đúng | `admin` | Hiện danh sách đúng A và B, không có cửa hàng khác; trước khi chọn, gọi API dữ liệu nghiệp vụ bị từ chối; chọn xong mới vào màn chính |
| TC-UC02-9 | W?, A | `nv1` đăng nhập app | `nv1` | Không có màn chọn; chỉ thấy sản phẩm cửa hàng A (không thấy SP của B) |
| TC-UC02-10 | A, API | Ngưng cửa hàng B (qua SuperAdmin), `nvb1` đăng nhập | `nvb1` | "Cửa hàng đã ngưng hoạt động". Sau test mở lại cửa hàng B |

### UC-03 Đăng xuất
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC03-1 | W, A | Đăng xuất, bấm Back (trình duyệt/nút Back Android) | - | Về màn đăng nhập; Back không quay lại màn trong, mở URL nội bộ thì về đăng nhập |
| TC-UC03-2 | API, DB | Lưu refresh token, đăng xuất, dùng refresh token cũ | - | Bị từ chối (401); DB refresh token đã thu hồi |
| TC-UC03-3 | A | Thêm 2 món vào giỏ, đăng xuất | giỏ 2 món | Cảnh báo "Giỏ hàng sẽ bị xóa". Đồng ý: đăng xuất và giỏ trống khi đăng nhập lại. Hủy: ở lại, giỏ còn |

### UC-04 Đổi mật khẩu
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC04-1 | W, A | Đổi mật khẩu đúng hiện tại, mới hợp lệ; đăng xuất, đăng nhập lại cả hai mật khẩu | `admin2`/`nv1` | Báo thành công; mật khẩu mới vào được, cũ bị từ chối. Phiên hiện tại giữ nguyên |
| TC-UC04-2 | W, A | Mật khẩu hiện tại sai | - | Báo lỗi, mật khẩu không đổi |
| TC-UC04-3a | W, A | Mật khẩu mới trùng cũ | - | Báo lỗi |
| TC-UC04-3b | W, A | Mật khẩu mới vi phạm BR-38 (ngắn, thiếu chữ/số), nhập lại không khớp | - | Báo lỗi từng trường hợp |
| TC-UC04-4 | W, A, API | Đăng nhập `nv1` ở app và API (2 phiên); đổi mật khẩu ở một nơi; refresh ở nơi còn lại | - | Phiên đổi giữ nguyên; phiên kia refresh bị 401 và buộc đăng nhập lại |

### UC-05 Quên mật khẩu
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC05-1 | W | "Quên mật khẩu", nhập email Admin | email `admin2` | Thông báo trung tính; email (hoặc log console dev) chứa liên kết đặt lại |
| TC-UC05-2 | W | Nhập email không tồn tại | `none@x.vn` | Cùng thông báo trung tính, không gửi email/không có liên kết trong log |
| TC-UC05-3 | W | Mở liên kết, đặt mật khẩu mới hợp lệ, đăng nhập; mở lại liên kết lần 2 | - | Đăng nhập được bằng mật khẩu mới; liên kết dùng lại bị từ chối; mật khẩu vi phạm BR-38 bị báo lỗi |
| TC-UC05-4 | DB, W | Sửa/chờ cho liên kết quá 30 phút (đổi hạn trong DB trên môi trường test hoặc chờ), mở liên kết | - | Báo hết hạn, không đổi được mật khẩu |
| TC-UC05-5 | A | Mở màn đăng nhập app | - | Có hướng dẫn "Liên hệ chủ cửa hàng để đặt lại mật khẩu", không có form email/nút quên mật khẩu bằng email |

### UC-06 Admin tạo nhân viên
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC06-1 | W, A | `admin2` thêm nhân viên, đăng nhập app bằng nhân viên đó | họ tên, user `nv3`, mật khẩu tạm hợp lệ, cờ tắt | Xuất hiện trong danh sách, trạng thái Hoạt động; đăng nhập app được |
| TC-UC06-2 | W, API | Tạo nhân viên trùng username: `nv1`, `NV1`, `root`, `nvb1` (ở cửa hàng khác) | - | Báo trùng cho cả 4 |
| TC-UC06-5a | W, DB | `admin` chọn A, tạo `nv4`; chọn B, xem danh sách nhân viên | `nv4` | DB `store_id` = A; không xuất hiện ở B |
| TC-UC06-5b | W, API | Admin nhiều cửa hàng chưa chọn cửa hàng gọi API tạo nhân viên | - | Bị từ chối (không có store trong token) |
| TC-UC06-6 | API | `admin2` (chỉ A) gọi API tạo nhân viên cho B | store B | 403, DB không có bản ghi |
| TC-UC06-3 | API | `nv1` gọi API tạo nhân viên | - | 403 |
| TC-UC06-4 | A | Nhân viên mới đăng nhập lần đầu | `nv3` | Bắt đổi mật khẩu trước khi vào màn quét; đổi xong mới vào |

### UC-07 Khóa/mở khóa, đặt lại mật khẩu
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC07-1 | W, A | `nv1` đang đăng nhập app; Admin khóa; app gọi API/refresh; đăng nhập lại | `nv1` | Lần gọi kế tiếp 401, app về đăng nhập; đăng nhập lại báo tài khoản bị khóa; DB refresh token thu hồi |
| TC-UC07-2 | W, A | Mở khóa `nv1`, đăng nhập | `nv1` | Đăng nhập được |
| TC-UC07-3 | W | Khóa `nv1` rồi xem hóa đơn cũ của `nv1` | hóa đơn có người bán `nv1` | Vẫn hiện tên `nv1` |
| TC-UC07-4a | W, API | `admin2` là Admin duy nhất của cửa hàng A khi tạm gỡ `admin`; `admin2` tự khóa | - | Bị từ chối (BR-40) |
| TC-UC07-4b | W, API | SuperAdmin gỡ Admin cuối cùng khỏi cửa hàng | - | Bị từ chối (BR-40) |
| TC-UC07-6 | API | `admin2` khóa / đặt lại mật khẩu `nvb1` (cửa hàng B) | `nvb1` | 403 hoặc 404, trạng thái `nvb1` không đổi (DB) |
| TC-UC07-5 | W, A | Đặt lại mật khẩu tạm cho `nv1`; đăng nhập bằng mật khẩu cũ và mới | - | Mật khẩu cũ bị từ chối; mới đăng nhập được nhưng bị buộc đổi mật khẩu; refresh token cũ bị thu hồi |

## Nhóm E: Đa cửa hàng

### UC-24 Chọn / đổi cửa hàng
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC24-1 | W, A | `admin` đăng nhập, chọn A rồi xem sản phẩm/danh mục/hóa đơn/nhân viên | A, B | Chỉ thấy A và B trong danh sách chọn; chọn A thì mọi danh sách là dữ liệu A, tên cửa hàng ở thanh tiêu đề |
| TC-UC24-7a | W | `admin` dùng B, đăng xuất, đăng nhập lại | - | Hiện màn chọn với B được đánh dấu |
| TC-UC24-7b | W, A | Đang dùng B, phiên còn hiệu lực, tải lại trang / mở lại app | - | Vào thẳng B, không hiện màn chọn |
| TC-UC24-2 | W, A | Đang ở A, đổi sang B | - | Dữ liệu chuyển sang B, không sót dữ liệu A trên màn; token mới có store B (DB/giải mã JWT) |
| TC-UC24-3 | A | Giỏ 2 món ở A, đổi sang B, thử "Hủy" rồi thử "Đồng ý" | giỏ 2 món | Cảnh báo; Hủy: ở lại A, giỏ giữ; Đồng ý: sang B, giỏ trống |
| TC-UC24-4 | API | `admin2` gọi API đổi sang B | store B | 403 |
| TC-UC24-5 | W, A | Ngưng cửa hàng B, `admin` xem danh sách chọn, chọn B, thử bán/ghi | - | Nhãn "Ngưng hoạt động"; vào chỉ xem; thao tác bán/ghi bị chặn |
| TC-UC24-6 | API | Lưu token A; đổi sang B lấy token B; dùng token A đọc dữ liệu A và dữ liệu B | - | Token A chỉ đọc được A (hoặc bị thu hồi); không đọc được dữ liệu B bằng cách nào |

### UC-25 Quản lý cửa hàng và Admin (SuperAdmin)
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC25-1 | W, DB | `root` tạo cửa hàng mới | "Tạp hóa C", `TH03` | Có trong danh sách; 0 sản phẩm/danh mục (DB); 0 Admin cho đến khi gán |
| TC-UC25-2 | W, API | Tạo cửa hàng thiếu tên; `store_code` sai: `t1`, `T`, `TH0123456789`, `TH-1` | - | Báo lỗi, không tạo |
| TC-UC25-10 | W, API | Tạo `store_code` trùng `TH01`, `th01` | - | Báo trùng |
| TC-UC25-11 | W, API | Sửa cửa hàng, thử đổi `store_code` | `TH01` | Ô bị khóa; API đổi bị từ chối, DB không đổi |
| TC-UC25-3 | W | Gán Admin có sẵn vào cửa hàng | `admin2` vào B | `admin2` đăng nhập thấy A, B trong danh sách chọn và đúng dữ liệu B |
| TC-UC25-4 | W | Tạo Admin mới cho A, đăng nhập bằng Admin đó | user `admin3`, email mới | Chỉ thấy A; không có menu Cửa hàng/Quản trị viên |
| TC-UC25-12 | W, API | Tạo Admin với email trùng `admin` (đổi hoa/thường) | - | Báo trùng |
| TC-UC25-5 | W, API | Gán `admin2` vào A, B, đang đăng nhập A; `root` gỡ khỏi A | `admin2` | Chỉ còn thấy B; token cho A bị thu hồi (gọi API A 401/403) |
| TC-UC25-6a | W, API | Cửa hàng chỉ còn 1 Admin: gỡ và khóa Admin đó | - | Bị từ chối (BR-40) |
| TC-UC25-6b | W, API | Chỉ còn 1 SuperAdmin hoạt động: khóa; hạ quyền | `root` | Bị từ chối (BR-46) |
| TC-UC25-7 | W, API | `admin` đăng nhập: tìm menu; gọi API tạo/sửa/ngưng cửa hàng và tạo/gán/gỡ Admin | - | Không có menu; API 403 |
| TC-UC25-8 | W, A, API | Ngưng A; `nv1` đăng nhập mới; `nv1` đang có phiên gọi API; `admin` xem hóa đơn A | - | Đăng nhập báo ngưng; phiên đang chạy 403 ở lần gọi kế; Admin vẫn xem được hóa đơn cũ |
| TC-UC25-9 | API | `nv1` gọi API tạo cửa hàng, gán Admin | - | 403 |
| TC-UC25-13 | W, API | `root` chỉ gán A, mở dữ liệu nghiệp vụ B (sản phẩm, hóa đơn) và màn quản trị B | B | Dữ liệu nghiệp vụ 403/404; màn quản trị chỉ thấy tên, mã, trạng thái, danh sách Admin |

### UC-26 Chuyển nhân viên sang cửa hàng khác
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC26-1 | W, A, DB | `admin` chuyển `nv1` từ A sang B; `nv1` đăng nhập lại | - | `nv1` hết ở danh sách A, có ở B (DB `store_id`); đăng nhập chỉ thấy dữ liệu B |
| TC-UC26-2 | A | `nv1` đang đăng nhập app khi bị chuyển | - | Lần gọi API/refresh kế tiếp 401, phải đăng nhập lại |
| TC-UC26-3 | W, DB | Chuyển `nv2` (cờ bật) | `nv2` | Cờ `can_manage_products` ở B = tắt |
| TC-UC26-4 | W | Sau khi chuyển, xem hóa đơn cũ của `nv1` ở A và ở B | - | A vẫn hiện hóa đơn với người bán `nv1`; B không có hóa đơn đó |
| TC-UC26-5 | W, API | `admin2` (chỉ A) chuyển nhân viên; kiểm danh sách cửa hàng đích; gọi API đích C | `nv1` -> B hoặc C | Cửa hàng không quản lý không có trong danh sách; API 403 |
| TC-UC26-6 | A | `nv1` có giỏ chưa lưu, bị chuyển, đăng nhập lại | giỏ 2 món | Giỏ cũ bị xóa |
| TC-UC26-7 | W, API | Ngưng B rồi chuyển nhân viên sang B | - | Bị từ chối |
| TC-UC26-8 | API | `nv1` gọi API chuyển cửa hàng | - | 403 |

## Kịch bản truy cập chéo cửa hàng (BR-42, 01-nghiep-vu mục 6)
Chuẩn bị: lấy ID bản ghi thật của B (sản phẩm, danh mục, đơn vị, hóa đơn, nhân viên `nvb1`) bằng SELECT; đăng nhập `admin2` (chỉ A) và `nv1` (A) lấy token. Kỳ vọng chung: ID thuộc B dùng bằng token A trả 404 (đọc/sửa/xóa theo ID) hoặc 403 (cửa hàng không được gán), không lộ dữ liệu, DB B không đổi.
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-XS-01 | API | GET chi tiết, PUT, DELETE sản phẩm B bằng token `admin2` | ID SP của B | 404 (không lộ tồn tại); DB B không đổi |
| TC-XS-02 | API | Tương tự với danh mục, đơn vị tính, hóa đơn, nhân viên của B | ID của B | 404/403; hủy hóa đơn B, điều chỉnh tồn SP B bị từ chối |
| TC-XS-03 | API | Gọi danh sách sản phẩm/danh mục/hóa đơn/nhân viên kèm `store_id`=B trong query/body/header | token `admin2` | Tham số bị bỏ qua; chỉ trả dữ liệu A (BR-42) |
| TC-XS-04 | API | Tạo sản phẩm có `categoryId`/`unitId` thuộc B bằng token A | ID của B | Từ chối (404/400); không tạo bản ghi liên kết chéo |
| TC-XS-05 | API | Lưu hóa đơn ở A với `productId` thuộc B | ID SP B | Từ chối; tồn B không đổi |
| TC-XS-06 | API | Đổi cửa hàng sang B bằng `admin2`; dùng refresh token của phiên A | - | 403; không cấp token B |
| TC-XS-07 | API | Sửa JWT (đổi claim `store_id`), dùng token giả | - | 401 |
| TC-XS-08 | A | App đăng nhập `nv1` (A), quét tem `TH02:SP000001`, nhập tay `TH02:SP000001` | - | "Tem này thuộc cửa hàng khác (TH02)", không tra cứu, không thêm giỏ |
| TC-XS-09 | A, W | `nv1` quét barcode `8934563138164` (trùng ở B); web tìm cùng mã | - | Ra "Mì gói" 4.500 đ của A, không phải 5.000 đ của B |
| TC-XS-10 | W | Chuyển cửa hàng A rồi B trong cùng phiên, xem sản phẩm/hóa đơn và nút Back | - | Không lẫn dữ liệu; mở lại URL chi tiết của bản ghi A khi đang ở B cho "Không tìm thấy" |
| TC-XS-11 | W, API | `root` (chỉ gán A) mở dữ liệu nghiệp vụ B | - | 403/404 (CH-27) |
| TC-XS-12 | DB | Sau toàn bộ XS, SELECT đếm sản phẩm/hóa đơn/tồn của B so với trước | - | Không thay đổi |
| TC-XS-13 | API | `nv1` (Staff) gọi API cửa hàng/nhân viên/quản trị bất kỳ | - | 403 |

## Nhóm B: Danh mục hàng hóa

### UC-08 Danh mục sản phẩm
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC08-1 | W | `admin2` thêm danh mục; mở form thêm sản phẩm và bộ lọc | "Sữa" | Có trong danh sách, trong bộ lọc và ô chọn danh mục ở form sản phẩm. Kiểm thêm: tên rỗng và > 100 ký tự bị báo lỗi |
| TC-UC08-2 | W, API | Thêm trùng | `Đồ uống`, `đồ uống`, ` Đồ uống ` (khoảng trắng thừa) | Báo trùng cả 3 |
| TC-UC08-3 | W, API | Xóa danh mục đang có sản phẩm | "Đồ uống" (có SP000001) | Chặn, "Còn N sản phẩm đang dùng" (N đúng); DB không đổi |
| TC-UC08-4 | W, DB | Xóa danh mục trống, xác nhận; thử hủy ở hộp xác nhận | "Sữa" | Biến mất khỏi danh sách; DB còn bản ghi `is_deleted = true` (+ người xóa, thời điểm). Hủy xác nhận thì không xóa. Sau xóa tạo lại cùng tên được (BR-09) |
| TC-UC08-6 | W, API | A có "Đồ uống"; B thêm "Đồ uống"; xem danh sách mỗi bên | - | B lưu được; danh sách mỗi cửa hàng chỉ có của mình |
| TC-UC08-5 | API | `nv1` (cờ tắt) thêm/sửa/xóa; `nv2` (cờ bật) thêm, sửa, xóa | - | `nv1`: 403 cả ba. `nv2`: thêm/sửa OK, xóa 403 |

### UC-09 Đơn vị tính
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC09-1 | W | Thêm và sửa đơn vị; chọn ở form sản phẩm | "hộp" -> "hộp lớn"; tên > 30 ký tự bị lỗi | Lưu được, xuất hiện trong ô chọn |
| TC-UC09-2 | W, API | Thêm trùng | `chai`, `CHAI` | Báo trùng |
| TC-UC09-3 | W, DB | Xóa đơn vị đang dùng; xóa đơn vị chưa dùng | `chai`; `kg` | Đang dùng: chặn. Chưa dùng: xóa mềm (`is_deleted = true`) |
| TC-UC09-4 | W, A | Sửa tên đơn vị đang dùng, xem sản phẩm và hóa đơn cũ | `gói` -> `gói nhỏ` | Sản phẩm hiện tên mới; hóa đơn cũ giữ tên cũ (snapshot). Hoàn tác sau test |

### UC-10 Thêm sản phẩm
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC10-1 | W, DB | `admin2` thêm sản phẩm đủ trường bắt buộc | "Bánh quy", Bánh kẹo, gói, giá 8.000 | `code` dạng SPxxxxxx, trong danh sách; QR xem trước giải mã ra `TH01:<code>` (ví dụ `TH01:SP000123`), có nút "In tem"; sản phẩm không barcode; DB `store_id` = A |
| TC-UC10-12 | W | `admin2` thêm sản phẩm có barcode hợp lệ, Lưu | "Bánh quy 2", barcode `8934588012099` | Lưu được; không có thẻ QR xem trước, không có nút "In tem" |
| TC-UC10-2 | W, API | Bỏ trống lần lượt tên, danh mục, đơn vị, giá bán | - | Lỗi từng ô, không tạo |
| TC-UC10-3 | W, API | Giá bán âm / thập phân / chữ | `-1`, `1000.5`, `abc` | Báo lỗi, không tạo |
| TC-UC10-4 | W, API | Tạo trùng barcode sản phẩm chưa xóa | `8934563138164` ở A | "Mã vạch đã được dùng cho sản phẩm Mì gói", không tạo |
| TC-UC10-10 | W, DB, A | Xóa mềm SP có barcode X, tạo SP mới cùng X, tìm/quét X | X | Tạo được; quét/tìm ra SP mới, không ra SP đã xóa |
| TC-UC10-11 | W | Tạo SP thứ hai dùng barcode SP thứ nhất (cả hai chưa xóa); thử đua hai request (BR-10) | - | Báo trùng; đua: chỉ 1 bản ghi được tạo |
| TC-UC10-5 | W | Giá bán < giá nhập | bán 4.000, nhập 5.000 | Cảnh báo, lưu được sau xác nhận; hủy xác nhận thì không lưu |
| TC-UC10-6 | W, DB | Tạo 2 sản phẩm liên tiếp | - | Hai `code` khác nhau, tăng dần |
| TC-UC10-7 | W, DB | `root` tạo cửa hàng mới `TH03`, thêm SP đầu tiên | - | `code` = SP000001 của TH03; A không bị ảnh hưởng |
| TC-UC10-8 | W | B tạo SP cùng barcode với SP của A | `8934563138164` | B lưu được |
| TC-UC10-9 | W, DB | `admin` chọn A tạo SP, đổi sang B | - | DB `store_id` = A; B không thấy SP |
| (bổ sung) TC-UC10-S1 | W, DB | Tạo SP tồn ban đầu > 0, track_stock bật | tồn 10 | DB có dòng sổ `Initial` +10, tồn = 10 (BR-20/21) |

### UC-11 Sửa sản phẩm
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC11-1 | W, A | Đổi giá bán, lưu; xem danh sách; quét lại trên app; xem hóa đơn cũ | SP000001 5.000 -> 6.000 | Danh sách và quét ra giá mới; hóa đơn cũ giữ giá cũ. Hoàn tác giá sau test |
| TC-UC11-2 | W, API | Mở form sửa; gọi API PUT kèm `code` khác | `SP000001` | Trường `code` bị khóa; API bỏ qua/từ chối, DB `code` không đổi |
| TC-UC11-3 | W | Đổi barcode thành barcode SP khác | barcode của SP000002 cho SP000003 | Báo trùng |
| TC-UC11-4 | W, API | Hai phiên mở cùng SP, phiên 1 lưu, phiên 2 lưu bản cũ | - | Phiên 2: "Dữ liệu đã thay đổi, tải lại", không ghi đè |
| TC-UC11-6 | W | Mở SP không barcode (có nút In tem/thẻ QR), thêm barcode, lưu; sau đó xóa barcode, lưu | SP000001 + `8934588012106` | Sau khi thêm: nút "In tem" và thẻ QR biến mất; sau khi xóa barcode: hiện lại. Hoàn tác dữ liệu sau test |
| TC-UC11-5 | API, W | Xóa mềm SP rồi mở URL sửa / PUT | SP đã xóa | 404 |

### UC-12 Xóa sản phẩm (xóa mềm)
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC12-1 | W, DB | Xóa SP đã có hóa đơn; hộp xác nhận có tên + mã; thử hủy | SP000003 | Hủy: không xóa. Đồng ý: biến mất khỏi danh sách/tìm kiếm; DB `is_deleted = true`, còn hóa đơn |
| TC-UC12-2 | A | Quét `TH01:SP000003` đã xóa | - | "Không tìm thấy sản phẩm" |
| TC-UC12-3 | W, A | Xem hóa đơn cũ chứa SP đã xóa | - | Đủ tên, giá (snapshot) |
| TC-UC12-4 | A | Giỏ đang có SP, Admin xóa SP trên web, bấm thanh toán | - | Báo món không còn bán, yêu cầu bỏ khỏi giỏ |
| TC-UC12-5 | API | `nv1`, `nv2` gọi API xóa | - | 403 |

### UC-13 Sinh và in tem QR
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC13-1 | W | Xem trước tem, giải mã QR từ ảnh chụp màn hình | SP000001 của TH01 | QR ra đúng `TH01:SP000001`; có tên, giá, mã |
| TC-UC13-7 | A | App chọn cửa hàng TH02 quét tem TH01 | `TH01:SP000001` | "Tem này thuộc cửa hàng khác (TH01)", không thêm giỏ |
| TC-UC13-2 | W, A | Sinh QR ảnh (adb push lên emulator), quét bằng app đúng cửa hàng | - | Ra đúng sản phẩm (đối chiếu UC-15) |
| TC-UC13-3 | W | Chọn 5 SP không barcode, mỗi cái 3 bản, xem trước ở 2 khổ (50x30 mm, A4 3x8) | 5 x 3 | 15 tem, không tràn trang |
| TC-UC13-4 | W | Số bản 0, -1, 201, chữ | - | Báo lỗi, không in |
| TC-UC13-5 | W | Đổi giá rồi xem trước lại | - | Tem mới giá mới |
| TC-UC13-6 | W | Xem trước tem có tên rất dài | tên 120 ký tự | Cắt tối đa 2 dòng, QR không bị che |
| TC-UC13-8 | W, A | Với SP có barcode (SP000002): xem danh sách, chi tiết, màn sau khi lưu (web); chi tiết SP trên app | SP000002 | Không có nút "In tem" ở mọi màn |
| TC-UC13-9 | API, DB | Gọi thẳng POST `/api/labels` với SP có barcode, token Admin | SP000002, copies 1 | 422 "Sản phẩm đã có mã vạch, không cần in tem"; không sinh tem; `audit_logs` ghi Failure |
| TC-UC13-10 | W, API | Mở W08 khi danh sách có cả SP có và không có barcode; thử chọn dòng có barcode; gọi API với danh sách lẫn | SP000001 + SP000002 | Dòng có barcode hiển thị nhưng ô tích vô hiệu, tooltip "Sản phẩm đã có mã vạch, không cần in tem"; chỉ SP không barcode vào lưới xem trước; API danh sách lẫn trả 422, không in SP nào |
| TC-UC13-11 | W, A, DB | In tem SP không barcode (lưu nội dung QR), sau đó gắn barcode cho SP; quét tem cũ bằng app (adb push ảnh QR) | `TH01:<code>` | Tem cũ vẫn quét ra đúng SP (BR-04 bước 2: barcode không khớp, rồi so `code`) |

### UC-14 Tra cứu theo mã QR/barcode (Web)
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC14-1 | W | Nhập `SP000002` + Enter; nhập barcode `8934563138164` + Enter | - | Hiện đúng SP |
| TC-UC14-2 | W | Nhập `sp000002` | - | Vẫn ra SP000002 |
| TC-UC14-6 | W | Nhập nội dung tem đúng cửa hàng + Enter | `TH01:SP000001`; SP có barcode: `TH01:SP000002` | Ra đúng SP; thứ tự tra: barcode trước, không khớp mới tách `store_code:code` (BR-04) |
| TC-UC14-7 | W | SP không barcode chưa in tem: tìm theo tên và theo `code` | `Nước suối`, `SP000001` | Ra SP |
| TC-UC14-5 | W | Trong B tìm mã chỉ có ở A (SP000003 hoặc `TH01:SP000003`) | - | "Không tìm thấy sản phẩm" |
| TC-UC14-3 | W | Mã không tồn tại | `ZZ999999` | "Không tìm thấy sản phẩm" |
| TC-UC14-4 | W | Tìm theo một phần tên, hoa/thường, không dấu | `nuoc`, `NƯỚC`, `sua` (có "Sữa") | Ra mọi SP chứa chuỗi; không dấu khớp có dấu |
| (bổ sung) TC-UC14-S1 | W | Phân trang và tìm kiếm | >= 30 SP, pageSize 10 | Số trang đúng, sang trang giữ bộ lọc tìm kiếm |

## Nhóm C: Bán hàng trên App
Chuẩn bị chung: emulator, app trỏ `http://10.0.2.2:5080`; ảnh QR sinh từ seed (`TH01:SP000001`...) đẩy bằng `adb push <file>.png /sdcard/Pictures/`; có thể nhập mã thủ công thay camera. Chế độ mặc định "Bán hàng" (T-120): quét chỉ hiện thẻ thông tin, món chỉ vào giỏ khi bấm "Thêm vào giỏ".

### UC-15 Quét hiển thị thông tin và giá
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC15-9 | A | `nv1` (A) quét/nhập tem cửa hàng khác | `TH02:SP000001` | Báo lỗi nêu `TH02`, không thẻ thông tin, không thêm giỏ |
| TC-UC15-11 | A | Quét tem đã in của SP không barcode (ảnh QR adb push) | `TH01:SP000001` | Ra đúng SP sau khi không khớp barcode (tra nội dung tem) |
| TC-UC15-12 | A | SP không barcode chưa in tem: ở "Nhập mã" nhập `code`, rồi gõ tên và chọn từ danh sách; chế độ Bán hàng bấm "Thêm vào giỏ" | `SP000003`, `nuoc ngot` | Ra SP (gõ tên hiện danh sách để chọn); thêm giỏ được như khi quét (BR-04a) |
| TC-UC15-10 | A | Tem đúng store, code không có | `TH01:SP999999` | "Không tìm thấy sản phẩm" |
| TC-UC15-1 | A | Quét tem hợp lệ, đo thời gian từ quét đến hiện thẻ | `TH01:SP000001` | <= 2 giây hiện "Nước suối 500ml", 5.000 đ, đơn vị, tồn; có rung + âm (kiểm bằng log/quan sát; emulator có thể không rung, ghi chú) |
| TC-UC15-2 | A | Quét barcode EAN-13 (ảnh hoặc nhập) | `8934563138164` | Ra "Mì gói" 4.500 đ |
| TC-UC15-3a | A | `nv2`/`admin` quét mã lạ | `9999999999994` | "Không tìm thấy sản phẩm" + nút "Tạo sản phẩm mới" |
| TC-UC15-3b | A | `nv1` (cờ tắt) quét mã lạ | như trên | Không có nút "Tạo sản phẩm mới" |
| TC-UC15-4 | A | Giữ camera trên 1 tem > 1,5 giây | - | Trong 1,5 giây không nhân đôi lần quét; sau 1,5 giây mới tính lần kế |
| TC-UC15-5 | A | Chuyển "Tra giá", quét | SP000001 | Chỉ hiện thông tin, không có nút thêm giỏ; giỏ không đổi |
| TC-UC15-6 | A | (vòng 8) Đã có danh mục offline hợp lệ: tắt API/máy bay hoặc API chậm > 3 giây, quét `8934563138164`. Chưa có danh mục hoặc danh mục > 7 ngày: quét tiếp; bật mạng, quét lại | - | Có danh mục hợp lệ: chuyển tra offline (UC-30), không crash. Chưa có/quá 7 ngày: "Không kết nối được máy chủ", quét lại được khi có mạng |
| TC-UC15-7 | A, API | `nv1` xem thẻ thông tin; gọi API chi tiết SP bằng token `nv1` | SP000002 có giá nhập | Thẻ không có giá nhập; JSON không có trường giá nhập (BR-14) |
| TC-UC15-8 | A | `nv1` (A) quét barcode trùng giữa A, B | `8934563138164` | Giá của A (4.500 đ), không phải 5.000 đ |
| TC-UC15-13 | A | (vòng 7) Quét/nhập barcode 12 số khi hệ thống lưu 13 số (thêm `0` đầu) và ngược lại | UPC-A và EAN-13 tương ứng, dựng từ barcode tự tạo hợp lệ | Cả hai chiều ra đúng một sản phẩm (BR-04b) |
| TC-UC15-14 | A | Thẻ thông tin đang mở, đưa camera vào mã khác | SP000001 mở, mã `TH01:SP000003` | Không mở thẻ mới; đóng thẻ thì quét mã khác được |
| TC-UC15-15 | A | So phản hồi quét thành công và quét không thấy; tắt âm/rung ở Tài khoản rồi quét lại | `TH01:SP000001`, `ZZ999999` | Hai trường hợp có kiểu rung/âm khác nhau (quan sát/log; emulator có thể không rung: ghi chú); tắt thì không phát |
| TC-UC15-16 | A | Bấm nút đèn pin trong màn quét; máy không có đèn | - | Đèn bật/tắt (nút đổi trạng thái); thiết bị không có đèn thì ẩn nút (emulator thường không có: ghi nhận) |
| TC-UC15-17 | A, DB | Quét SP000005 (Chờ duyệt, có ảnh), Thêm vào giỏ, thanh toán | SP000005 | Thẻ có ảnh và nhãn "Chờ duyệt"; thêm giỏ, bán được; DB hóa đơn có dòng SP000005 |
| TC-UC15-S1 | A | Quét ở chế độ Bán hàng, không bấm nút "Thêm vào giỏ", quay lại | SP000001 | Giỏ không đổi (bổ sung theo T-120) |

### UC-16 Giỏ hàng
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC16-1 | A | Giỏ trống, quét A; kiểm giỏ; giữ số lượng 1, bấm "Thêm vào giỏ" | SP000003 12.000 | Sau quét: thẻ thông tin, giỏ vẫn trống. Sau bấm: 1 dòng x1 = 12.000, tổng 12.000 |
| TC-UC16-2a | A | Giỏ có A x1; quét A lần nữa; kiểm giỏ; bấm nút (SL 1) | SP000003 | Sau quét giỏ chưa đổi; sau bấm A x2 = 24.000, không dòng mới |
| TC-UC16-2b | A | Giỏ có A x1; quét A, chọn số lượng 3, bấm nút | - | A x4, một dòng |
| TC-UC16-3 | A | Giỏ A x2 (12.000), B x1 (5.000) | SP000003 x2, SP000001 x1 | Tổng 29.000 đ (định dạng dấu chấm, "đ") |
| TC-UC16-4a | A | Sửa SL dòng A thành 5 | - | Thành tiền 60.000, tổng cập nhật |
| TC-UC16-4b | A | Sửa SL thành 0 và rỗng | - | Hỏi xóa dòng |
| TC-UC16-4c | A | Sửa SL thành 10000, và 9999 | - | 10000 bị từ chối; 9999 chấp nhận (BR-36) |
| TC-UC16-5 | A | Vuốt xóa một dòng | - | Dòng mất, tổng giảm đúng |
| TC-UC16-6 | A, DB | Đặt tồn SP = 1 (qua script/điều chỉnh), thêm x2 | tồn 1 | Cảnh báo "Tồn còn 1" nhưng vẫn thêm được |
| TC-UC16-7 | A | Có món trong giỏ, kill app, mở lại | - | Giỏ còn nguyên |
| TC-UC16-8 | A | Giỏ trống, bấm Thanh toán | - | Nút vô hiệu hoặc "Giỏ hàng trống" |
| TC-UC16-9 | A | (vòng 8) Giỏ có dòng "Thịt heo" từ tem `2000123450001`; quét tem thứ hai cùng SP | `2000123300009` | Thêm dòng riêng (không cộng dồn), mỗi dòng SL cố định 1 (không sửa được), tổng 75.000 (BR-55) |
| TC-UC16-S2 | A | Bấm "Xóa giỏ", thử Hủy rồi Đồng ý (bổ sung theo luồng bước 5; trước vòng 8 mang mã TC-UC16-9, đổi mã để nhường cho TCCN UC16-9 mới) | - | Có xác nhận; Hủy giữ giỏ, Đồng ý làm trống |

### UC-17 Thanh toán và lưu hóa đơn
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC17-1 | A, DB | Giỏ 29.000, Tiền mặt, nhập 50.000; các nút gợi ý (đúng số, 20k..500k); Hoàn tất | - | Tiền thừa 21.000; DB: hóa đơn Completed, tổng 29.000, đủ dòng, `created_by` đúng, mã `HDyyyyMMdd-NNNN` (ngày giờ VN) |
| TC-UC17-2 | A | Tiền mặt nhập 20.000 < tổng 29.000 | - | Hoàn tất vô hiệu, "Chưa đủ tiền" |
| TC-UC17-3 | A, DB | Chuyển khoản, Hoàn tất | - | DB method=Transfer, amount_paid = tổng, change = 0 |
| TC-UC17-4 | A, DB | Tồn A = 10, bán 3 | SP000001 | stock_qty = 7 |
| TC-UC17-5 | A, DB | Ngắt API ngay lúc Hoàn tất (hoặc mock 500), bấm thử lại khi có mạng | - | Giỏ còn nguyên; sau cùng tối đa 1 hóa đơn cho lần bán (SELECT theo `client_request_id`) |
| TC-UC17-6 | A, DB | Bấm Hoàn tất hai lần nhanh; thêm gọi API 2 lần cùng `client_request_id` song song (curl) | - | Chỉ 1 hóa đơn, tồn trừ 1 lần |
| TC-UC17-7 | W, A | Giữ giỏ mở, Admin đổi giá trên web, Hoàn tất | giá 12.000 -> 13.000 | App hiện giá mới để xác nhận; xác nhận thì hóa đơn dùng giá mới; từ chối thì không lưu |
| TC-UC17-8 | W, DB | Đổi giá SP sau khi có hóa đơn | - | Hóa đơn cũ (dòng snapshot) không đổi |
| TC-UC17-9 | W | Xem hóa đơn nhiều dòng trên web | - | Tổng = tổng thành tiền các dòng; không phần lẻ; DB numeric nguyên |
| TC-UC17-10 | A | Sau thành công bấm "Đơn mới" | - | Giỏ trống, về màn quét; màn thành công có mã HĐ, tổng, tiền thừa |
| TC-UC17-11 | API, DB | Hai token (`nv1`, `nv2`) bán đồng thời cùng SP (chạy song song, 20 vòng) | - | Tồn trừ đúng tổng, số thứ tự hóa đơn không trùng, không deadlock/500 |
| TC-UC17-12 | W, DB | `admin` bán/xem ở A, chọn B xem hóa đơn và tồn; bán ở B | - | Hóa đơn A không có ở B; tồn B không đổi; số thứ tự B đếm độc lập (bắt đầu 0001) |
| TC-UC17-13 | API | Lưu hóa đơn ở A với `product_id` của B | ID của B | Từ chối, DB không có hóa đơn mới, tồn B không đổi |
| TC-UC17-14 | A, API | Hóa đơn khi tồn không đủ (BR-18) và món track_stock tắt | tồn 1 bán 3 | Vẫn bán, tồn = -2; món track_stock tắt không đổi tồn |

### UC-18 Thêm/sửa sản phẩm trên App
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC18-1 | A, API | `nv1` mở menu; gọi API tạo/sửa SP | - | Không thấy Thêm/Sửa; API 403 |
| TC-UC18-2 | A, W, DB | (vòng 8) `nv2` thêm SP đủ trường, tải lại web, bán thử ngay | "Kẹo dẻo", giá 3.000 | Hiện trên web trong 1 lần tải lại; `code` hợp lệ SPxxxxxx; `store_id` = A; trạng thái "Chờ duyệt" (SELECT `approval_status` = Pending); bán được ngay (BR-58) |
| TC-UC18-3 | A, DB | `nv2` mở form, sửa SP có giá nhập | SP000002 | Không có trường giá nhập; sau lưu DB `cost_price` không đổi/không bị null |
| TC-UC18-4 | A | `admin` sửa giá bán trên app, quét lại | SP000001 | Giá mới. Hoàn tác sau test |
| TC-UC18-5 | W, A, API | Admin tắt cờ `nv2` khi `nv2` đang dùng app, `nv2` thao tác tiếp, làm mới quyền | - | 403 ở thao tác; sau làm mới nút bị ẩn |
| TC-UC18-6a | A, W | (vòng 8) `admin` thêm SP không barcode trên app, xem web; `nv2` thêm SP không barcode (Chờ duyệt); SP có barcode | "Bánh test A", "Bánh test B" | Web: SP Admin tạo có nút "In tem"; SP có barcode không có; SP Staff (Chờ duyệt) chưa có "In tem" cho đến khi Admin duyệt (BR-06c) |
| TC-UC18-7 | A | (vòng 8) Mở form thêm/sửa trên app, bấm "Chụp ảnh" rồi "Chọn ảnh" (thư viện) | - | Đi theo UC-31 (xem TC-UC31-3, TC-UC31-4) |
| TC-UC18-6 | A | Lưu thiếu trường; barcode trùng | barcode `8934563138164` | Lỗi như UC10-2, UC10-4 |

### UC-19 Tạo sản phẩm từ barcode bao bì
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC19-1 | A | `nv2` quét EAN-13 lạ, "Tạo sản phẩm mới" | `8934588012013` | Form mở, barcode điền sẵn đúng, chỉ đọc |
| TC-UC19-2 | A, DB | Lưu hợp lệ, quét lại | - | Ra SP vừa tạo, `code` SPxxxxxx riêng, `barcode` đúng; tùy chọn "Thêm vào giỏ ngay" ở chế độ bán đưa vào giỏ |
| TC-UC19-3 | A | Quét barcode đã có | `8934563138164` | Mở thông tin SP hiện có, không mở form tạo |
| TC-UC19-4 | A | `nv1` quét mã lạ | - | Không nút tạo; "Không tìm thấy sản phẩm, báo chủ cửa hàng" |
| TC-UC19-5 | API, DB | Hai token cùng tạo SP cùng barcode song song | - | Một thành công, một lỗi trùng; DB 1 SP |
| TC-UC19-6 | A | Quét QR chứa URL / mã > 14 ký tự làm barcode, lưu | `https://example.com/abc` | "Mã không hợp lệ làm barcode", không tạo |
| TC-UC19-7 | A | Quét `TH01:SP999999` rồi vào luồng tạo | - | Không cho dùng làm barcode (có `:`) |
| TC-UC19-8 | A | (vòng 7) `nv2` quét mã lạ, "Tạo sản phẩm mới" lần đầu rồi lần hai | `8934588012013` | Chỉ bắt buộc Tên và Giá bán; danh mục/đơn vị lần đầu trống (bắt buộc chọn), lần hai điền sẵn theo lần tạo gần nhất. Đếm số thao tác từ quét đến lưu, ghi vào kết quả |
| TC-UC19-9 | A | (vòng 7) Lưu xong bấm "Quét tiếp"; tạo cái khác, bấm "Thêm vào giỏ ngay" | mã lạ thứ hai | "Quét tiếp" về camera, quét mã lạ khác được ngay; "Thêm vào giỏ ngay": giỏ có SP x1 |
| TC-UC19-10 | A, DB | (vòng 7) Mã lạ, SP chưa barcode có sẵn: "Gắn vào sản phẩm có sẵn", chọn nó; thử chọn SP đã có barcode | mã lạ; SP000002 | SP có `barcode` = mã quét, không tạo SP mới (đếm SELECT), quét lại ra SP đó (BR-05a); chọn SP có barcode bị chặn "Sản phẩm đã có mã vạch, sửa trong Sửa sản phẩm" |
| TC-UC19-11 | A, DB | (vòng 7) Tắt mạng khi bấm Lưu; bật mạng, "Thử lại" | - | Form giữ nguyên dữ liệu; thử lại tạo đúng 1 SP (BR-05b; SELECT theo `client_request_id`) |
| TC-UC19-12 | A, API | (vòng 7) Khi `nv2` đang tạo, tạo SP cùng barcode bằng token khác (curl), rồi `nv2` lưu | mã lạ | Báo trùng kèm nút mở SP đó (UC19-5) |
| TC-UC19-13 | A | (vòng 8) A bật mã cân: quét `2000999450006` (chưa có SP 00999); tắt mã cân rồi quét lại | `2000999450006` | "Không tìm thấy hàng cân mã 00999", KHÔNG mở form tạo; cửa hàng chưa bật mã cân xử lý như barcode thường (nv2 thấy nút Tạo sản phẩm mới) |
| TC-UC19-14 | A, DB | (vòng 8) `nv2` tạo SP từ mã lạ, lưu; xem màn thành công, danh sách Chờ duyệt (Admin web) và "Tôi đã tạo" (nv2) | `8934588012020` | DB `approval_status` = Pending; màn thành công "Đã gửi chủ cửa hàng duyệt"; hiện ở cả hai danh sách |
| TC-UC19-15 | A, DB | (vòng 8) `admin` tạo SP từ mã lạ, lưu | `8934588012037` | DB `approval_status` = Approved; không vào danh sách chờ |

### UC-20 Nhập mã thủ công
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC20-1 | A | Thu hồi quyền camera (`adb shell pm revoke`), mở màn quét | - | Hướng dẫn cấp quyền; nút "Nhập mã" dùng được ngay |
| TC-UC20-2 | A, W | Nhập `SP000001`, `TH01:SP000001`, barcode `8934563138164`, bấm Tìm và Enter | - | Ra như quét; chế độ Bán hàng hiện thẻ + "Thêm vào giỏ". Web (ô nhập) cũng ra kết quả |
| TC-UC20-6 | A | Nhập `TH02:SP000001` khi ở TH01 | - | "Tem này thuộc cửa hàng khác (TH02)" |
| TC-UC20-3 | A, W | Nhập rỗng / chỉ khoảng trắng | - | "Vui lòng nhập mã" |
| TC-UC20-4 | A | Nhập mã không tồn tại | `ZZ999999` | "Không tìm thấy sản phẩm" |
| TC-UC20-7 | A | Nhập `code` SP không barcode chưa in tem; gõ tên (không dấu, chứa chuỗi) | `sp000003`, `nuoc ngot` | Ra SP (gõ tên hiện danh sách để chọn) và thêm giỏ được (BR-04a) |
| TC-UC20-5 | A | Nhập có khoảng trắng đầu/cuối, chữ thường | ` sp000001 ` | Vẫn khớp |
| TC-UC20-8 | A | (vòng 8) Đặt clipboard `8934563138164` (adb), bấm "Dán mã" | - | Mã điền vào ô và tự tra, ra "Mì gói" như quét |
| TC-UC20-9 | A | (vòng 8) Clipboard lần lượt `TH01:SP000001`, tem cân `2000123450001`, `TH02:SP000001`; Dán mã | - | Hai mã đầu xử lý như UC20-2 / UC-32; mã TH02 báo "Tem này thuộc cửa hàng khác (TH02)" |
| TC-UC20-10 | A | (vòng 8) Clipboard trống, Dán mã | - | "Bộ nhớ tạm trống", không tra cứu, không crash |
| TC-UC20-11 | A | (vòng 8) Clipboard chuỗi 101 ký tự; clipboard nhiều dòng có dòng rỗng đầu | 101 chữ `a`; dòng rỗng + `SP000001` + `SP000002` | Dài quá 100: "Nội dung dán không phải mã"; nhiều dòng: lấy dòng không rỗng đầu (SP000001) |
| TC-UC20-12 | A | (vòng 8) Clipboard `  sp000001 `, Dán mã | - | Vẫn khớp SP000001 (BR-04) |
| TC-UC20-13 | A | (vòng 8) Có danh mục offline, tắt mạng; Dán mã và Nhập mã | `8934563138164` | Tra trên danh mục offline (UC-30), nhãn "Giá offline" |
| TC-UC20-14 | A | (vòng 8) Clipboard chứa ảnh, Dán mã | - | "Không có văn bản để dán, hãy dùng Tải ảnh lên" |

### UC-21 Quét mã từ ảnh
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC21-1 | A | `adb push` ảnh QR rồi "Tải ảnh lên" | ảnh `TH01:SP000001` | Ra đúng SP |
| TC-UC21-2 | A | Ảnh barcode EAN-13 | `8934563138164` | Ra đúng SP |
| TC-UC21-3 | A | Ảnh không có mã | ảnh trắng | "Không đọc được mã trong ảnh", ở lại màn quét |
| TC-UC21-4 | A | Ảnh có 2 mã | ghép 2 QR | Danh sách 2 mã để chọn; chọn 1 ra đúng SP |
| TC-UC21-5 | A | Từ chối quyền ảnh (`pm revoke`), bấm Tải ảnh lên | - | Báo cách cấp quyền, không crash |
| TC-UC21-6 | A | (vòng 8) Tải ảnh > 10 MB; tải tệp PDF | ảnh 11 MB, `a.pdf` | "Ảnh quá lớn (tối đa 10 MB)" / "Chỉ hỗ trợ ảnh JPEG, PNG, WebP, HEIC"; ở lại màn quét |
| TC-UC21-7 | A | (vòng 8) "Tải ảnh lên" mở trình chọn tệp, chọn ảnh tem hợp lệ (adb push vào Download) | ảnh `TH01:SP000001` | Ra đúng SP như TC-UC21-1 |
| TC-UC21-8 | A | (vòng 8) Ảnh chứa tem cân hợp lệ; ảnh tem cửa hàng khác | `2000123450001`; `TH02:SP000001` | Xử lý như quét: "Thịt heo" 45.000 đ (UC-32); báo cửa hàng khác (UC13-7) |
| TC-UC21-9 | A | (vòng 8) Có danh mục offline, tắt mạng, tải ảnh chứa barcode | ảnh `8930000000026` | Giải mã trên máy và tra offline (UC-30) |

## Nhóm D: Hóa đơn và tồn (Web)

### UC-22 Hóa đơn
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC22-1 | W, DB | Lọc theo ngày, người bán, trạng thái, tìm theo mã; so tổng | >= 5 HĐ nhiều người bán, 1 HĐ Cancelled | Danh sách đúng (đối chiếu SELECT); tổng cộng chỉ tính Completed |
| TC-UC22-7 | W | `admin` chọn A xem hóa đơn; đổi B | - | Chỉ HĐ của cửa hàng đang chọn |
| TC-UC22-2 | A | `nv1` xem lịch sử; có HĐ của `nv2` và HĐ hôm qua của `nv1` | - | Chỉ HĐ của `nv1` hôm nay (giờ VN, thử quanh 00:00-07:00 UTC) |
| TC-UC22-3 | W, DB | Admin hủy HĐ kèm lý do | HĐ bán 3 SP000001 | Cancelled, tồn +3, HĐ còn trong DB, có dòng sổ SaleCancel |
| TC-UC22-4 | W, API | Hủy HĐ đã hủy | - | Từ chối; tồn không cộng lần hai |
| TC-UC22-5 | W, API | Hủy thiếu lý do (rỗng, khoảng trắng) | - | Lỗi, không hủy |
| TC-UC22-6 | API | `nv1` gọi API hủy | - | 403 |

### UC-23 Tồn kho
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC23-1 | W, DB | Điều chỉnh tồn 7 -> 10 kèm lý do | SP000001 | stock_qty = 10; sổ có dòng `Adjust` +3, trước 7, sau 10, lý do, người, giờ; nhật ký Success |
| TC-UC23-2 | W, API | Thiếu lý do; tồn mới `1.5`, `abc`, rỗng | - | Báo lỗi, tồn không đổi |
| TC-UC23-3 | API | `nv1`, `nv2` gọi API điều chỉnh | - | 403 |
| TC-UC23-4 | W | Tạo SP tồn âm (bán vượt), lọc "Hết/âm/sắp hết"; kiểm ngưỡng <= 5 | tồn -2, 0, 5, 6 | Tồn <= 5 hiện, 6 không; tô cảnh báo |
| TC-UC23-5 | W, DB | Điều chỉnh bằng tồn hiện tại | - | "Tồn không thay đổi", không dòng sổ mới |
| TC-UC23-6 | W | Mở W10 (930 px, 1280 px), đối chiếu canvas W10: có "Tồn hiện tại" kèm đơn vị, khối "Thay đổi: x (a -> b)" khi nhập tồn mới, lịch sử dạng bảng Giờ/Trước/Sau/Lý do/Người, Esc đóng, không tràn ngang | SP000052 | Khớp canvas/03 mục W10; giờ hiển thị giờ VN |
| TC-UC23-7 | W | Gõ tồn mới bằng bàn phím `1.5`, `abc`, `-3`, `1000000`, bỏ trống, rồi Lưu | - | Mỗi trường hợp báo lỗi tiếng Việt hoặc ô không nhận ký tự; không có trường hợp nào tự đổi thành số khác rồi lưu |
| TC-UC23-8 | API, DB | `POST stock-adjustments` với SP không theo dõi tồn, SP cửa hàng khác, SP đã xóa; lý do 301 ký tự, có khoảng trắng 2 đầu; SuperAdmin chưa chọn cửa hàng; điều chỉnh song song với bán cùng SP (6 lần) | - | 422/404/403 đúng 04 mục 10.14; lý do được trim; chuỗi sổ liên tục, tồn = tổng sổ |

## Nhóm D (tiếp): Sổ tồn và nhật ký

### UC-27 Sổ tồn
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC27-1 | W, DB | Tạo SP tồn 10, xem tab "Lịch sử tồn" | - | Dòng `Initial` +10, trước 0, sau 10 |
| TC-UC27-2 | A, W | Bán x3, xem sổ | HD...-0001 | `Sale` -3, trước 10, sau 7; tham chiếu mã HĐ (bấm mở chi tiết) và người bán |
| TC-UC27-3 | W | Hủy HĐ đó | - | Thêm `SaleCancel` +3 (7 -> 10); dòng `Sale` còn |
| TC-UC27-4 | API, DB | Lưu HĐ có cùng SP ở 2 dòng (x2, x1) | - | Một dòng `Sale` -3 (BR-20b); hủy ra đúng 1 dòng SaleCancel +3 |
| TC-UC27-5 | DB | Chạy SQL đối chiếu BR-20a (mục dưới) sau chuỗi biến động | - | 3 truy vấn đều trả 0 dòng |
| TC-UC27-6 | W | Lọc loại "Bán" + khoảng thời gian; lọc người thực hiện, mã HĐ, sản phẩm | - | Chỉ dòng khớp mọi điều kiện (đối chiếu SELECT); mặc định 30 ngày; mới nhất trước; phân trang |
| TC-UC27-7 | W | Xóa mềm SP rồi xem sổ toàn cửa hàng | - | Dòng sổ vẫn hiện, nhãn "Đã xóa" |
| TC-UC27-8 | API | `nv1` gọi API sổ tồn; `admin2` gọi sổ tồn cửa hàng B | - | 403; 403/404 |
| TC-UC27-9 | API, DB | Gây lỗi giữa lúc lưu HĐ (giá lệch, SP B, hoặc mock 500) rồi đếm dòng sổ/tồn | - | Không dòng sổ nào, tồn không đổi |
| TC-UC27-10 | API, DB | Bán SP track_stock tắt | - | Không dòng sổ, tồn không đổi |
| TC-UC27-11 | DB | `update`/`delete` trực tiếp stock_movements (trong transaction rồi rollback) | - | Trigger chặn, lỗi (BR-20a). Lưu ý đây là ngoại lệ chỉ-SELECT, chạy trong `begin; ... rollback;` |
| TC-UC27-12 | W | Mở W20 ở 930 px và 1280 px, đối chiếu canvas W20 (tiêu đề phụ, bộ lọc, badge loại, cột, phân trang); bấm mã hóa đơn; tab "Lịch sử tồn" ở chi tiết sản phẩm | - | Khớp canvas/03; không tràn ngang trang; mã HĐ mở W15; tab chỉ có dòng của SP đó |
| TC-UC27-13 | API | Tham số sai: `type=Foo`, `dateFrom=2026-13-01`, `dateTo` < `dateFrom`, `pageSize=101`, `page=0` | - | 422 kèm thông báo tiếng Việt theo từng trường |
| TC-XS-02b | API | Admin B gọi sổ tồn với `productId` của SP A; Admin A điều chỉnh SP B (cả SP B đã xóa) | ID SP A, SP B | Sổ B không có dòng của A (rỗng); điều chỉnh: 404, có bản ghi `CROSS_STORE_ACCESS`, tồn B không đổi |

SQL đối chiếu tồn = tổng sổ (BR-20a, chạy bằng `psql postgresql://grocery:grocery_dev@localhost:5435/grocery`). Kỳ vọng mỗi truy vấn trả 0 dòng:
```sql
-- 1) stock_qty khác tổng quantity_delta của sổ (chỉ sản phẩm track_stock)
select p.store_id, p.code, p.stock_qty, coalesce(sum(m.quantity_delta),0) as ledger_sum
from products p left join stock_movements m on m.product_id = p.id
where p.track_stock
group by p.store_id, p.code, p.stock_qty
having p.stock_qty <> coalesce(sum(m.quantity_delta),0);

-- 2) qty_after <> qty_before + quantity_delta
select id, product_id, qty_before, quantity_delta, qty_after from stock_movements
where qty_after <> qty_before + quantity_delta;

-- 3) chuỗi không liên tục: qty_before dòng sau <> qty_after dòng liền trước
select product_id, id, qty_before, prev_after from (
  select product_id, id, qty_before,
         lag(qty_after) over (partition by product_id order by created_at, id) as prev_after
  from stock_movements) t
where prev_after is not null and qty_before <> prev_after;

-- 4) stock_qty khác qty_after của dòng sổ mới nhất
select p.code, p.stock_qty, m.qty_after from products p
join lateral (select qty_after from stock_movements where product_id = p.id
              order by created_at desc, id desc limit 1) m on true
where p.track_stock and p.stock_qty <> m.qty_after;

-- 5) movement lệch cửa hàng với sản phẩm (cách ly store)
select m.id from stock_movements m join products p on p.id = m.product_id
where m.store_id <> p.store_id;
```
Ghi chú: truy vấn 1 giả định seed ghi dòng `Initial` cho mọi SP có tồn (02-thiet-ke-db mục seed); thứ tự theo `created_at, id` có thể sai khi hai dòng cùng micro giây, khi đó đối chiếu theo `id` nếu là số tăng dần.

### UC-28 Nhật ký thao tác
Truy vấn kiểm trong DB (cột theo 02 mục 8b; đã chạy thử cú pháp trong transaction rồi ROLLBACK): `select created_at, username, user_role, store_id, source, action, action_group, result, level, http_status, error_code, correlation_id from audit_logs order by created_at desc, id desc limit 20;`
Ánh xạ mã lỗi (04 mục 11): `error_code` = `code` lỗi API, `http_status` = mã HTTP; 4xx = Warning, 5xx (`INTERNAL`) = Error và nhóm `System`; `CROSS_STORE_ACCESS`, `FORBIDDEN`, `AUTH_INVALID`, `ACCOUNT_LOCKED` = nhóm `Security` (hoặc `Auth` với đăng nhập); `source` khớp header `X-Client` (`Web`/`App`); `correlation_id` khớp header `X-Correlation-Id` của response. Trigger chặn sửa/xóa báo lỗi `<tên partition> is append-only` (ví dụ `audit_logs_default`).
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC28-1 | W, DB | Admin sửa giá 5.000 -> 6.000, xem nhật ký | SP000001 | Success "Sửa sản phẩm", chi tiết giá 5.000 -> 6.000, người, giờ, nguồn Web |
| TC-UC28-2 | W, API, DB | Đăng nhập sai mật khẩu `nv1`; SuperAdmin `root` và Admin thường xem | `nv1` sai | `root`: Failure, nhóm Đăng nhập, Warning, không gắn cửa hàng, tên đã gõ, IP, không có mật khẩu (grep chuỗi mật khẩu trong DB). Admin (kể cả admin của cửa hàng của `nv1`): không thấy |
| TC-UC28-3 | W, API | Đăng nhập tên không tồn tại | `khongco` | `root` thấy Failure không gắn cửa hàng; `admin` không thấy |
| TC-UC28-14 | API, W | Gây 500 khi lưu hóa đơn (mock/sự cố dev), lọc nhóm System | - | Error nhóm `System`; lọc System chỉ ra lỗi 5xx; SuperAdmin thấy; Admin cùng cửa hàng thấy (dòng có `store_id`, BR-52); Admin cửa hàng khác không thấy |
| TC-UC28-15 | W, DB | Tắt `track_stock` SP tồn 7; bật lại với tồn 4 | SP000001 | Sổ: `Adjust` -7 (7 -> 0, "Tắt theo dõi tồn"); bật lại `Adjust` +4 ("Bật theo dõi tồn"); SQL BR-20a vẫn đạt; hộp cảnh báo hiện trước khi lưu |
| TC-UC28-4 | API, W | `nv1` gọi API cần Admin | - | Response 403; nhật ký Failure nhóm Bảo mật, người dùng `nv1`, hành động bị từ chối, mã lỗi 403 |
| TC-UC28-5 | API, W | `nv1` (A) truy cập SP của B | ID SP B | 404; bản ghi Bảo mật Warning gắn cửa hàng A; `admin2` (A) và `root` thấy; Admin chỉ quản lý B không thấy |
| TC-UC28-6 | A, API, W | Lưu HĐ giá lệch (nghiệp vụ) và lỗi 500 | - | Mỗi lần có bản ghi Failure Warning/Error kèm mã lỗi; API vẫn trả đúng lỗi thiết kế |
| TC-UC28-7 | W, A, DB | Thực hiện: đăng xuất, tạo nhân viên, hủy HĐ, điều chỉnh tồn, chuyển nhân viên; đếm bản ghi mỗi thao tác | - | Mỗi thao tác đúng 1 bản ghi Success, không trùng |
| TC-UC28-8 | A, W, DB | Quét/tra cứu thành công, xem danh sách, quét mã không thấy; so số bản ghi trước/sau | - | Không có bản ghi mới (BR-48, CH-29) |
| TC-UC28-9 | W | Lọc Thất bại + khoảng thời gian; lọc người dùng, nhóm, mức, nguồn, từ khóa | - | Chỉ bản ghi khớp (đối chiếu SELECT); mặc định 24 giờ; phân trang; bấm dòng xem chi tiết |
| TC-UC28-10 | API, DB | `nv1` gọi API nhật ký | - | 403; lần gọi này có bản ghi Failure |
| TC-UC28-11 | W, API | `admin` chọn A xem nhật ký, đổi B | - | Mỗi cửa hàng chỉ thấy bản ghi của mình |
| TC-UC28-12 | A, API | Làm lỗi ghi audit (đổi tên bảng `audit_logs` tạm trong DB test hoặc khóa bảng; cần xin PM/dev môi trường, không sửa code) rồi bán hàng | - | Bán hàng vẫn thành công; lỗi ghi vào log máy chủ. Dòng audit trong lúc lỗi bị mất là chấp nhận (BR-51). Khôi phục bảng sau test |
| TC-UC28-13 | API, W, DB | Gọi PUT/PATCH/DELETE vào API nhật ký; tìm nút sửa/xóa trên UI; `update/delete` trực tiếp trong `begin; rollback;` | - | 405/403/404; không có nút; trigger append-only chặn |
| TC-UC28-16 | DB | Grep nội dung `audit_logs` tìm mật khẩu, token, liên kết đặt lại, giá nhập trong bản ghi Staff-visible (BR-50) | - | Không có |
| TC-UC28-17 | W | Mở W21 ở 930 px, 1280 px, 1366 px và 1920 px, đối chiếu canvas W21 (cột, nút "Chỉ xem lỗi", ngăn chi tiết, nền dòng lỗi) | - | Đủ cột Thời điểm, Người dùng, Nhóm, Hành động, Đối tượng, Kết quả, Mức, Nguồn từ 1280 px (bảng cuộn ngang hoặc ẩn bớt cột chỉ khi < 1024 px, T-506); ngăn chi tiết phủ khi < 1024 px |
| TC-UC28-18 | W, API | Chi tiết bản ghi `stock.adjust` Success, `catalog.product_update` | - | Hiện đúng giá trị trước/sau của từng trường, gồm lý do điều chỉnh; tên trường tiếng Việt |
| TC-UC28-19 | API, DB | Thao tác GĐ2-GĐ4 qua API: danh mục (tạo/sửa/xóa), đơn vị (tạo/xóa), nhân viên (tạo/sửa/khóa/mở/đặt lại mật khẩu/chuyển), sản phẩm (sửa giá, xóa), hóa đơn (tạo/hủy), điều chỉnh tồn; đếm bản ghi mỗi thao tác | - | Đúng 1 bản ghi Success mỗi thao tác, `changes` có diff, không có mật khẩu |
| TC-UC28-20 | API | Lọc audit-logs theo `group`, `result`, `level`, `source`, `username`, `search`; tham số sai (`group=Foo`, `from=abc`, `to` < `from`, `page=0`, `pageSize=101`); POST/PUT/PATCH/DELETE; chi tiết ngoài phạm vi | - | Số bản ghi khớp SELECT; 422; 405 `Allow: GET`; 404 |
| TC-UC28-21 | API | Lỗi 4xx của endpoint chưa gán nhóm nghiệp vụ (vd 422 ở `/api/audit-logs`) | - | Nhóm theo 04 mục 11: chỉ lỗi 5xx vào `System` |

## Nhóm F: Vòng 8 (duyệt sản phẩm, tra giá offline, ảnh, mã cân)

Dữ liệu mẫu theo 01 mục 7 vòng 8: A bật mã cân (tiền tố `20`, đơn vị giá 1), SP000004 "Thịt heo" `scale_code` 00123, SP000005 "Bánh quy" do `nv2` tạo (Pending, có ảnh), SP000006 do `nv2` tạo bị từ chối ("Sai giá"). Ảnh mẫu: JPEG 1 MB, PNG 6 MB, PDF. Tem cân phải tính check digit EAN-13 trước khi dựng ảnh; nếu số ví dụ trong 01 sai check digit thì ghi vào "Câu hỏi mở".

Truy vấn psql đối chiếu (chỉ SELECT) dùng chung:
- `approval_status`: `SELECT code, name, approval_status, is_live FROM products WHERE store_id=(SELECT id FROM stores WHERE store_code='TH01') ORDER BY code;`
- `is_scale_item`: `SELECT i.invoice_no, ii.is_scale_item, ii.unit_price, ii.quantity FROM invoice_items ii JOIN invoices i ON i.id=ii.invoice_id WHERE ii.is_scale_item ORDER BY i.created_at DESC LIMIT 10;`
- `catalog_updated_at`: `SELECT code, price, approval_status, is_live, catalog_updated_at FROM products WHERE catalog_updated_at > now() - interval '1 hour' ORDER BY catalog_updated_at DESC;`
- Tồn = tổng sổ: so `products.stock_qty` với tổng `stock_movements` của SP `track_stock`; SP hàng cân không phát sinh dòng sổ khi bán.
- Nhật ký: `SELECT action, result, source, created_at FROM audit_logs ORDER BY created_at DESC LIMIT 20;`

Tên cột thật theo docs/02-thiet-ke-db.md; tester chỉnh truy vấn khi chạy nếu khác. docs/04-api-contract.md chưa có endpoint vòng 8 nên bước API ghi theo chức năng, bổ sung đường dẫn khi backend-dev cập nhật contract.

### UC-29 Duyệt/từ chối sản phẩm do Staff tạo
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC29-1 | A, W, DB | `nv2` tạo SP trên app; xem web, bộ lọc "Chờ duyệt", Tổng quan | "Bánh quy test" 8.000 | Web có nhãn "Chờ duyệt", lọc được; Tổng quan đúng số chờ duyệt; psql truy vấn `approval_status` ra Pending |
| TC-UC29-2 | W, A, DB | `admin` tạo SP trên web và trên app | - | `approval_status` = Approved, không vào danh sách chờ |
| TC-UC29-3 | A, DB | `nv1` quét SP000005 (Chờ duyệt), thêm giỏ, thanh toán | SP000005 | Bán bình thường, hóa đơn và tồn đúng (so `stock_movements`); thẻ quét có nhãn "Chờ duyệt" |
| TC-UC29-4 | W, A, DB | Admin sửa giá SP000005 từ 8.000 lên 9.000 rồi Duyệt; quét lại; xem HĐ cũ và nhật ký | SP000005 | Approved, giá mới ở lần quét sau, HĐ đã bán giữ giá cũ, nhãn biến mất; `audit_logs` ghi người tạo, người duyệt, giá |
| TC-UC29-5 | W | Admin bấm Từ chối, bỏ trống lý do (và chỉ khoảng trắng), xác nhận | - | Báo lỗi, vẫn Pending |
| TC-UC29-6 | W, A, DB | Admin Từ chối kèm lý do "Sai giá"; `nv2` quét mã; xem "Tôi đã tạo"; xem HĐ cũ | SP000006 | `approval_status` = Rejected; quét báo "Không tìm thấy sản phẩm"; không có ở danh sách thường; nv2 thấy "Bị từ chối" kèm lý do; HĐ cũ vẫn hiện tên/giá |
| TC-UC29-7 | A, DB | Staff tạo SP mới cùng barcode với SP đã Rejected | barcode của SP bị từ chối | Tạo được (BR-07 giải phóng mã; dòng cũ `is_live` = false) |
| TC-UC29-8 | W, DB | Chọn 3 SP Chờ duyệt, "Duyệt đã chọn" | 3 SP | Cả 3 Approved; `audit_logs` có 3 bản ghi duyệt |
| TC-UC29-9 | API, DB | Token `nv1` và `nv2` gọi API duyệt/từ chối | SP000005 | 403; `audit_logs` có bản ghi Bảo mật |
| TC-UC29-10 | API | Hai token Admin gọi duyệt cùng SP song song | SP Pending | Một thành công, một nhận "Sản phẩm không ở trạng thái chờ duyệt" |
| TC-UC29-11 | A, W | SP Pending trong giỏ Staff; Admin Từ chối; Staff Thanh toán | - | Báo món không còn bán, yêu cầu bỏ khỏi giỏ (BR-63) |
| TC-UC29-12 | API | Admin chỉ gán B gọi duyệt SP Pending của A | SP000005 (A) | 404 (BR-42) |
| TC-UC29-13 | A, API | Staff mở form sửa SP Pending, sửa tên/giá | SP000005 | Không có giá nhập (UI và JSON); lưu được; vẫn Pending |
| TC-UC29-14 | W, A, API | Thử In tem SP Pending (Admin, Staff); duyệt rồi in lại | SP000005 không barcode | UI ẩn nút; API 422 "Sản phẩm chưa được duyệt"; sau duyệt in được |

### UC-30 Tra giá offline (App)
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC30-1 | A, DB | Đăng nhập lần đầu có mạng, vào Quét, xem Tài khoản | `nv1` | Danh mục tải xong; Tài khoản hiện số SP và giờ cập nhật (đối chiếu đếm `is_live` của A bằng psql) |
| TC-UC30-2 | A | Tắt mạng, quét `8934563138164`, đo thời gian | - | <= 1 giây hiện tên, giá, đơn vị, nhãn "Giá offline"; không hiện tồn, giá nhập |
| TC-UC30-3 | A | Offline: quét `TH01:SP000001`, nhập `SP000001`, gõ "nuoc suoi"; quét `TH02:SP000001` | - | Ba cách đầu ra SP (BR-04); tem TH02 báo cửa hàng khác |
| TC-UC30-4 | A | Offline quét mã không có trong danh mục | `9999999999994` | "Không tìm thấy trong dữ liệu offline (cập nhật lúc ...)", không có nút Tạo sản phẩm |
| TC-UC30-5 | A | Offline: thử Thêm vào giỏ, Thanh toán, Thêm/Sửa SP, Điều chỉnh | - | Nút vô hiệu hoặc "Cần kết nối mạng"; giỏ có sẵn giữ nguyên |
| TC-UC30-6 | A | Chỉnh giờ máy +25 giờ, tra offline | - | Cảnh báo vàng "Giá có thể đã cũ", vẫn tra được |
| TC-UC30-7 | A | Chỉnh giờ máy +8 ngày, quét offline | - | Không tra, "Dữ liệu offline đã quá 7 ngày, hãy kết nối mạng" |
| TC-UC30-8 | A, W, DB | Offline, Admin web đổi giá SP000001 5.000 -> 6.000, xóa 1 SP, từ chối SP000005; app có mạng, đồng bộ (mở app, foreground > 15 phút, hoặc kéo-để-làm-mới) | - | Trong 1 lần đồng bộ giá = 6.000; SP xóa/từ chối biến mất khỏi tra offline; psql truy vấn `catalog_updated_at` thấy đúng các SP đổi. Hoàn tác giá sau test |
| TC-UC30-9 | A | Ngắt mạng/kill app giữa lúc đồng bộ; mở lại; đồng bộ lại | - | Danh mục cũ còn nguyên, không trống/hỏng; đồng bộ lại thành công |
| TC-UC30-10 | A | Đăng xuất; đăng nhập `nvb1` (B); tra thử SP chỉ có ở A | - | Danh mục phiên cũ đã xóa; chỉ chứa SP cửa hàng đang chọn |
| TC-UC30-11 | A | Phiên còn hạn, tắt mạng, mở app; trường hợp chưa có phiên | `nv1` | Vào thẳng màn Quét chế độ offline; chưa có phiên thì cần mạng để đăng nhập |
| TC-UC30-12 | A, API | Có mạng: API trả 403/404 nghiệp vụ; API trả 500 hoặc chậm > 3 giây | tem `TH02:SP000001`; mock lỗi | 403/404 báo lỗi như online, KHÔNG chuyển offline; 500 hoặc > 3 giây chuyển offline |
| TC-UC30-13 | A, API | Offline tra SP000005 (Pending) và SP000006 (Rejected); gọi API danh mục | - | SP000005 có nhãn "Chờ duyệt"; SP000006 không có trong danh mục |
| TC-UC30-14 | A | Cửa hàng bật mã cân, offline quét `2000123450001` | - | Giải mã, hiện "Thịt heo" + 45.000 đ trên tem; chỉ xem, không thêm giỏ |
| TC-UC30-15 | A, W | Admin khóa `nv1` (hoặc chuyển cửa hàng); app có mạng làm mới/mở lại | `nv1` | Đăng xuất, danh mục offline bị xóa (BR-65) |

### UC-31 Ảnh sản phẩm
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC31-1 | W | Admin tải JPEG 1 MB cho SP, lưu | JPEG mẫu 1 MB | Danh sách hiện ảnh nhỏ; form xem được ảnh lớn |
| TC-UC31-2 | W, API | Tải PNG 6 MB; tải PDF; tải GIF | PNG 6 MB, PDF, GIF | "Ảnh tối đa 5 MB, chỉ JPEG/PNG/WebP"; không lưu ảnh; SP vẫn lưu được không ảnh |
| TC-UC31-3 | A, DB | `nv2` bấm Chụp ảnh, chụp, lưu | - | Ảnh nén (cạnh dài <= 1024 px); hiện ở thẻ quét, kết quả tìm, giỏ, web; DB `image_path` và `image_thumb_path` cùng khác null |
| TC-UC31-4 | A | Chọn ảnh từ thư viện (JPEG; HEIC nếu có, iOS đang Hoãn: ghi chú) | - | Ảnh lưu và hiển thị (HEIC chuyển JPEG) |
| TC-UC31-5 | A | `pm revoke` quyền camera, bấm Chụp ảnh | - | Hướng dẫn cấp quyền; vẫn lưu được SP không ảnh; không crash |
| TC-UC31-6 | A, DB | Lưu SP, tắt mạng lúc tải ảnh; bật lại, "Thử lại" | - | SP đã lưu; "Chưa tải được ảnh" + "Thử lại"; thử lại xong ảnh hiện; không tạo SP thứ hai (SELECT đếm) |
| TC-UC31-7 | W, A, DB | Thay ảnh, rồi xóa ảnh; xem nhật ký (chạy ở D và Z; ở Z kiểm thêm blob theo TC-UC31-17, CH-42: blob cũ bị xóa ngay) | SP có ảnh | Mọi nơi hiện ảnh mới; xóa thì hình mẫu (DB hai cột ảnh null); blob/tệp của ảnh cũ không còn; `audit_logs` ghi "Thay/Xóa ảnh", không chứa nội dung ảnh |
| TC-UC31-8 | API | `nv1` (cờ tắt) tải ảnh; Admin B mở đường dẫn ảnh SP của A; không token | - | 403; 404; 401 |
| TC-UC31-9 | W | Admin mở danh sách Chờ duyệt có SP000005 | SP000005 | Thấy ảnh để đối chiếu |
| TC-UC31-10 | W | Tải ảnh 4000x3000 px; kiểm tệp trong `storage/` | 4000x3000 | Bản lưu cạnh dài <= 1024 px; có ảnh nhỏ 200 px dùng ở danh sách/giỏ |
| TC-UC31-11 | W, DB | Xóa mềm SP có ảnh; xem danh sách và HĐ cũ | - | Không có ảnh trong danh sách; HĐ cũ hiển thị bình thường |

#### UC-31 vòng 11: kho ảnh Azure Blob (TC-UC31-12..19)
Môi trường chạy (cột "MT"): **D** = ổ đĩa (không chuỗi kết nối, mặc định dev); **Z** = Azurite (`UseDevelopmentStorage=true`, blob :10000, đặt bằng user-secrets/biến môi trường, không ghi vào repo); **AZ** = Azure thật (chỉ chạy ở T-810, cần chủ dự án đưa chuỗi kết nối). Khóa cấu hình (theo 04 mục 10.8, ảnh sản phẩm): `Storage:Azure:ConnectionString` (có giá trị = bật Azure; biến môi trường `Storage__Azure__ConnectionString`), `Storage:Azure:Container` (mặc định `product-images`), `Storage:RootPath` (ổ đĩa), `Storage:Azure:SasLifetimeSeconds` (mặc định 600), `Storage:Azure:SasRoundSeconds` (mặc định 120). Mã lỗi tải lên Azure thất bại: 503 `IMAGE_STORAGE_UNAVAILABLE` ("Chưa tải được ảnh, vui lòng thử lại."). Lấy link mới: `GET /api/products/{id}/image/link`; link SAS có `sp=r`, `se` cách giờ cấp 9-11 phút, dùng không cần `Authorization`.
Công cụ đối chiếu blob (Z): `az storage blob list -c <container> --connection-string "UseDevelopmentStorage=true" --query "[].name" -o tsv` (hoặc GET `http://127.0.0.1:10000/devstoreaccount1/<container>?restype=container&comp=list` kèm SharedKey). Đếm tệp ổ đĩa: `find src/api/**/storage/product-images -type f | wc -l` trước/sau. DB: `select id, image_path, image_thumb_path from products where id=<id>`.

| ID | MT | Nền tảng | Bước | Kết quả mong đợi (kiểm bằng) |
|---|---|---|---|---|
| TC-UC31-12 | Z, AZ | W, API, DB | Chạy API có chuỗi kết nối; ghi số tệp ổ đĩa và số blob trước; Admin tải JPEG 1 MB cho SP; mở danh sách và form | Hiển thị đúng như UC31-1. Blob tăng đúng 2 (ảnh + ảnh nhỏ); DB `image_path`, `image_thumb_path` là khóa blob (không phải đường dẫn tuyệt đối ổ đĩa, không chứa chuỗi kết nối/SAS); số tệp ổ đĩa không đổi |
| TC-UC31-13 | D | W, API | Chạy API không chuỗi kết nối (không có cấu hình Azure); tải ảnh, xem danh sách, xóa ảnh | 200, ảnh hiển thị; tệp xuất hiện ở `./storage/product-images`; log khởi động không có lỗi/cảnh báo cấu hình thiếu khóa; xóa ảnh thì tệp mất |
| TC-UC31-14 | Z, AZ | API | Với SP có ảnh trên blob: (a) Admin cửa hàng khác GET `/api/products/{id}/image`; (b) không token; (c) GET trực tiếp URL blob không SAS (`curl -i`) ; (d) Admin đúng cửa hàng | (a) 404; (b) 401; (c) 404/409 (Azurite) hoặc 404 `PublicAccessNotPermitted`/ 409 (Azure) = bị từ chối, không trả ảnh; (d) 200 ảnh. Container không có truy cập công khai (AZ: `az storage container show` có `publicAccess` null) |
| TC-UC31-15 | Z hoặc D | A | Đăng nhập nv2, đồng bộ danh mục offline, tắt mạng emulator (`adb shell svc wifi disable; svc data disable`), quét/nhập mã SP có ảnh; bật lại mạng | Thẻ hiện đủ tên, giá, đơn vị; ô ảnh "Không có ảnh"; không toast/hộp thoại lỗi; app không có tệp ảnh trong thư mục dữ liệu (`adb shell run-as <pkg> find . -iname "*.jp*g" -o -iname "*.png"`: 0 dòng); có mạng lại thì ảnh hiện |
| TC-UC31-16 | Z | W, A, DB | Tạo SP kèm ảnh khi dừng Azurite (hoặc chặn cổng 10000); lưu; bật Azurite; "Thử lại" | SP đã lưu (DB đếm 1 dòng); báo "Chưa tải được ảnh" kèm "Thử lại"; API trả lỗi tải ảnh có mã rõ (không 500 lộ chuỗi kết nối); thử lại xong ảnh hiện, vẫn 1 SP (không trùng) |
| TC-UC31-17 | Z, AZ | W, API, DB | SP có ảnh (2 blob). (a) Thay ảnh mới: liệt kê blob; (b) xóa ảnh: liệt kê blob; (c) xóa mềm SP có ảnh: liệt kê blob | (a) vẫn đúng 2 blob, tên khác blob cũ (blob cũ không còn, ngay sau phản hồi); (b) 0 blob của SP; DB hai cột ảnh null; (c) theo 01 UC31-11 ảnh không hiện (danh sách, `/image` 404); theo pm (00 mục 9) blob của SP xóa mềm được giữ, không tính là mồ côi, DB vẫn giữ khóa ảnh. "Mồ côi" = blob không có dòng `products` nào (kể cả xóa mềm) tham chiếu. Cuối kịch bản: số blob container = số dòng `products` có `image_storage`=Azure và khóa ảnh khác null x 2 (0 mồ côi) |
| TC-UC31-18 | Z, AZ | API | SP có ảnh, Admin đúng cửa hàng lấy link ảnh (theo 04: SAS qua `imageUrl`/chuyển hướng); (a) mở link ngay; (b) kiểm tham số `se`/`sp=r` của SAS; (c) chờ quá hạn (hoặc dùng cấu hình hạn ngắn nếu 04 có) rồi mở lại; (d) mở URL blob bỏ phần SAS | (a) 200 ảnh; (b) hạn khoảng 10 phút (8 đến 12 phút từ lúc cấp), chỉ đọc (`sp=r`); (c) 403/ lỗi `AuthenticationFailed`; (d) bị từ chối. Ảnh chụp che SAS đầy đủ (chỉ giữ phần `se`, `sp`) |
| TC-UC31-19 | Z, D | W, A, DB | Chuẩn bị SP có ảnh lưu ở ổ đĩa (chế độ D); chuyển API sang Z; xem SP đó; rồi tải ảnh mới; sau đó đưa API về D | Ở Z: "Không có ảnh" (không lỗi, không 500); tải ảnh mới lưu lên blob và hiển thị; ảnh cũ ổ đĩa không bị chuyển/xóa tự động (CH-43). Về D: SP chưa thay vẫn hiện ảnh ổ đĩa như cũ |

#### Đo số lượt đọc blob (kịch bản chuẩn, dùng ở T-809; không chạy ở T-803)
Mục tiêu: có số liệu để ước tính so với hạn mức 20.000 lượt đọc/tháng. Môi trường Z, log Azurite bật (`azurite --debug <file>`), xóa log trước mỗi kịch bản. Đếm: `grep -c "GET /devstoreaccount1/<container>/" <log>` (chỉ GET blob, loại list/properties; ghi riêng HEAD nếu có).
| ID | Bối cảnh | Bước | Số liệu ghi | Kỳ vọng kiểm được |
|---|---|---|---|---|
| TC-UC31-20 | Web, trình duyệt sạch bộ nhớ đệm, 20 SP đều có ảnh | (1) Mở W08 trang 20 dòng; (2) mở lại W08 trong vòng 10 phút (không hard reload); (3) F5; (4) mở lại sau > 10 phút | Số GET blob sau từng bước: R1, R2, R3, R4 | R1 = 20 (ảnh nhỏ), R2 theo mức đệm mặc định của trình duyệt (ghi nhận, kỳ vọng thấp hơn R1 nếu URL/SAS giữ nguyên trong 10 phút); không có Service Worker, IndexedDB, Cache Storage chứa ảnh (DevTools Application) |
| TC-UC31-21 | App, nv2 có mạng, 10 SP có ảnh khác nhau | Quét (nhập mã) lần lượt 10 SP, mỗi SP 1 lần; sau đó quét lại cùng 10 SP | Số GET blob: A1 (lần 1), A2 (lần 2) | A1 = 10 hoặc 20 (tùy dùng ảnh nhỏ hay ảnh lớn ở thẻ, ghi rõ loại), A2 theo đệm mặc định của widget ảnh (Q-18 b: không đệm thêm); không có tệp ảnh trong thư mục dữ liệu app |
| TC-UC31-22 | Ước tính | Từ R1..R4, A1, A2 và giả định N lượt quét/ngày (ghi N, ví dụ 200 và 500) | Lượt/tháng = web + app x 30 ngày | Ghi bảng ước tính; vượt 20.000/tháng thì ghi rủi ro cho pm để báo chủ dự án |

Ghi chú: TC-UC31-12, 14, 17, 18 là ca tối thiểu phải chạy lại trên Azure thật ở T-810 (cột MT có AZ). TC-UC31-13 và 19 (nửa D) chỉ cần Z/D. Ca nào cần xác nhận hành vi quá hạn SAS thật thì ưu tiên AZ vì Azurite có thể kiểm SAS không chặt như Azure.

#### Kết quả T-809 (2026-11-26, Azurite + ổ đĩa; API 5081 Release + web 4201; app chưa chạy được)
| ID | Kết quả | Ghi chú đo được |
|---|---|---|
| TC-UC31-12 | Pass (Z) | PUT 1 tệp JPEG 1,9 MB: 2 blob (`1/1/<guid>.jpg` 366 KB, `_t.jpg` 4 KB), Content-Type image/jpeg, Cache-Control `private, max-age=31536000, immutable`; DB `image_path`/`image_thumb_path` là khóa blob, `image_storage`=Azure; tệp ổ đĩa 14 trước và sau |
| TC-UC31-13 | Pass (D) | API không chuỗi kết nối khởi động sạch (không warn/error); tải ảnh -> tệp ổ đĩa tăng 14 -> 18; xóa ảnh -> 16 |
| TC-UC31-14 | Pass (Z) | (a) 404 (cả `/image` và `/image/link`); (b) 401; (c) URL blob không SAS 403 `AuthorizationFailure`, liệt kê container ẩn danh 403, `publicAccess`=None; (d) 200 image/jpeg. AZ chưa chạy |
| TC-UC31-15 | Chưa chạy | Emulator treo (xem bug/ghi chú) |
| TC-UC31-16 | Pass (Z) | Dừng Azurite: PUT trả 503 `IMAGE_STORAGE_UNAVAILABLE`, không lộ chuỗi kết nối, `updated_at`/cột ảnh không đổi, audit `product.image.update` Failure 503. Web W09: SP lưu (SP000087), hiện "Chưa tải được ảnh. Sản phẩm đã được lưu. Thử lại"; bật Azurite, "Thử lại" -> ảnh lên, 1 SP, 2 blob. Lưu ý: PUT treo khá lâu (tới vài chục giây) mới ra 503 và W09 không có chỉ báo chờ |
| TC-UC31-17 | Pass (a, b); (c) ghi nhận | (a) thay ảnh: vẫn 2 blob, tên mới, blob cũ mất; (b) xóa ảnh: 0 blob, 2 cột null. (c) xóa mềm SP có ảnh: 2 blob còn lại, DB giữ khóa (rủi ro cho pm: blob mồ côi sau xóa mềm, tổng blob 38 so với 36 = SP còn ảnh x 2). Dọn 2 blob này thủ công cuối buổi |
| TC-UC31-18 | Pass (Z) | `sp=r`, `se` cách lúc cấp 9-11 phút (vd cấp 03:31:41, se 03:42:00), `st` lùi 5 phút; link mở không header 200; cùng khung hạn cùng URL; sửa `sp=w`, DELETE, đổi blob -> 403; sau hết hạn 403 `AuthorizationFailure`. Hạn SAS cấu hình ngắn không có nên (c) đo bằng chờ thật. AZ chưa chạy |
| TC-UC31-19 | Pass (Z, D) | SP ảnh ổ đĩa ở Z: `imageUrl` null, `imageUnavailable` true, `/image` 404; tải ảnh mới ở Z lên blob; tệp ổ đĩa cũ còn nguyên (18 tệp). Về D: SP chưa thay vẫn hiện ảnh ổ đĩa, SP đã thay `imageUnavailable` true |
| TC-UC31-20 | Pass (đo) | Web 4201, 19 SP có ảnh ở trang 20 dòng: R1 = 19 GET blob (ảnh nhỏ, 1 ảnh/dòng, `loading=lazy` 19/19); R2 (mở lại trong 10 phút) = 0; R3 (F5) = 0; R4 (sau hết hạn, link mới) = 18 (SP20 đã xóa ảnh). Service Worker 0, Cache Storage rỗng, IndexedDB rỗng, 0 ảnh `blob:`. Đếm bằng log Azurite |
| TC-UC31-21 | Chưa chạy | App/emulator |
| TC-UC31-22 | Ước tính (chỉ web) | Web: giả định mỗi lượt mở W08 trong cùng khung hạn = 0 GET, mỗi khung hạn mới 1 lượt/ảnh: 20 ảnh x tối đa 6 khung/giờ làm việc x 8 giờ = 960/ngày/máy, x 30 = 28.800/tháng nếu 1 máy mở liên tục (cận trên). Thực tế chỉ khi tải lại W08 sau hạn: 20 ảnh x 5 lần/ngày x 30 = 3.000/tháng. App: chưa đo. Số liệu app cần đo lại (A1, A2) rồi tổng kết; có nguy cơ vượt 20.000/tháng nếu app tính 1 GET/lượt quét với N=500/ngày (500 x 30 = 15.000 chỉ riêng app) |
| TC-UC31-7, 8, 9, 10 | Pass (API) | 7: ở Z đã chạy (a, b ở TC-17); 8: nv1 PUT 403, Admin B PUT/GET 404, không token 401, ở cả Z và D; 9: SP Chờ duyệt (nv2) có `thumbUrl` SAS trong `?approvalStatus=Pending`; 10: PNG 4000x3000 -> 1024x768 và 200x150 ở Z, D tương tự (tệp .jpg và _t.jpg). Phần web/app của 7, 9 chưa chạy lại |
| TC-UC31-1..6, 11 | Một phần | W08 (1366, 768) hiện ảnh nhỏ từ SAS, không cuộn ngang, console không lỗi; W09 sửa SP hiện ảnh bằng `<img src>` SAS trực tiếp, thay bằng ảnh thật banh-gau-vang (PNG) lưu được, 2 blob; 11: SP xóa mềm không còn trong danh sách, `/image` 404. Chưa chạy: W22, in tem, lỗi định dạng/dung lượng, app |
| Quy ước | Pass | `git grep` khóa Azurite/AccountKey: 0 dòng (chỉ dòng quy ước ở tasks.md). Chiều cao dòng W08 đo 69 px (xem BUG-046). `flutter test` 137 pass; `grep precacheImage|imageCache.|getTemporaryDirectory src/mobile/lib` 0 dòng |

#### Kết quả T-810 (2026-11-26, Azure thật `grocerystoreimg7k3`/`product-images` + app emulator Pixel_7, nv2; API 5080 Development, web 4200)
Nguồn đếm GET blob của app: VM service của Dart (`ext.dart.io.getHttpProfile`, debug build, lọc host `*.blob.core.windows.net`), không có quyền xem metric Storage Account. Không có khóa nên không liệt kê container: tồn tại blob kiểm bằng GET SAS (200/404), "0 mồ côi" kiểm bằng DB + SAS từng blob, không liệt kê được toàn container (hạn chế).
| ID | Kết quả | Ghi chú đo được |
|---|---|---|
| TC-UC31-12 (AZ) | Pass | PUT PNG 2 MB (SP10): 200 sau 0,67 s; DB `image_storage`=Azure, khóa dạng `1/10/<guid>.jpg` và `_t.jpg` (không đường dẫn tuyệt đối/SAS); `imageUrl` là `https://grocerystoreimg7k3.blob.core.windows.net/...`; W08 1366 px: 12 ảnh đều từ Azure, tải xong 12/12, 0 ảnh `blob:`, console không lỗi, không cuộn ngang (scrollWidth 1351), dòng cao 57 px. Ảnh T810-W08-azure-1366.png |
| TC-UC31-14 (AZ) | Pass | (a) Admin cửa hàng B (admin chọn cửa hàng 2) GET `/image`, `/image/link`, chi tiết, PUT SP của A: 404, blob không đổi; (b) không token: 401 (thiếu X-Client ra 400); (c) URL blob không SAS: 409 `PublicAccessNotPermitted`; liệt kê container ẩn danh: 409 (tài khoản không cho truy cập công khai, tức `publicAccess` không bật; không chạy `az` vì không có khóa); (d) 200 image/jpeg 153 KB |
| TC-UC31-17 (AZ) | Pass (a, b, c) | (a) SP10 thay ảnh: khóa mới, SAS blob cũ -> 404 (ảnh chính; ảnh nhỏ cũ không kiểm được riêng vì không ký được SAS); (b) DELETE ảnh: 204, 2 cột + `image_storage` null, SAS ảnh cũ 404; (c) SP97 xóa mềm: 204, SAS cũ vẫn 200, DB giữ khóa, `/image` 404, không có trong danh sách: theo pm là đúng. Cuối: 12 SP chưa xóa có ảnh, đủ 24 blob trả 200 qua SAS; `products` Azure = 13 dòng (12 + 1 xóa mềm) |
| TC-UC31-18 (AZ) | Pass | `sp=r`, `sr=b`, `spr=https`, `st` lùi 5 phút, `se` cách lúc cấp 9-11 phút (cấp 04:02:46, se 04:12:00); mở không header 200; `sp=w` hoặc sig của blob khác: 403; sau hạn: 403 `AuthenticationFailed` (đo thật, cả blob còn tồn tại SP97). Lưu ý: 2 lần xin link cách nhau 23 s ra se khác nhau (04:12 và 04:14) vì khung làm tròn 2 phút theo mốc gần nhất; link chỉ giữ nguyên trong cùng khung, không phải bug |
| TC-UC31-15 | Pass | Tắt wifi + data: quét SP11 -> thẻ "Sản phẩm mẫu 11", 11.000 đ, gói, ô "Không có ảnh", banner "Đang offline", nút "Cần kết nối mạng", không toast/hộp thoại; GET blob 26 -> 26 (0 request ảnh). Bật lại: ảnh hiện (+1 GET). Ảnh T810-A07-offline.png, T810-A07-online-lai.png |
| TC-UC31-21 | Pass (đo) | **A1 = 10 GET** cho 10 SP quét lần 1 (chỉ ảnh nhỏ 200 px, 7,7 KB đến 11 KB mỗi ảnh, 1 GET/lần quét, không GET ảnh lớn ở thẻ). **A2** (quét lại đúng 10 SP): lần 1 = 6 GET (4 ảnh dùng lại `imageCache` mặc định vì cùng URL SAS trong cùng khung 2 phút), lần 2 = 10 GET (đã sang khung SAS mới nên URL khác); lấy A2 = 6 đến 10, tính cận trên 10. Cùng URL thì widget không tải lại (SP5 quét lại trong cùng URL: 0 GET) |
| TC-UC31-22 | Ước tính | Giả định 30 ngày; web = 3.000/tháng (kịch bản thực tế T-809: 20 ảnh x 5 lần tải sau hạn/ngày), cận trên 1 máy mở liên tục 28.800; app = N x 30 x (A2/10 đến 1) với A cận trên 1 GET/lượt quét. **N=200: app 3.600 đến 6.000; tổng với web thực tế 6.600 đến 9.000/tháng (33% đến 45% hạn mức 20.000)**. **N=500: app 9.000 đến 15.000; tổng 12.000 đến 18.000 (60% đến 90%)**. Vượt 20.000 nếu thêm cận trên web (28.800) hoặc N >= 560 lượt quét/ngày với web 3.000 và A=1/lượt; rủi ro nằm sát hạn mức khi N=500, báo pm đưa chủ dự án (liên quan Q-20) |
| App: A05, A07, A08, A11, A12 | Pass | A05 danh sách Sản phẩm: ảnh nhỏ hoặc ô "Chưa có ảnh"; A07 có ảnh; A08 giỏ có ảnh nhỏ cạnh tên; A11 "Sản phẩm tôi đã tạo" (cũng là danh sách duyệt của Staff) có ảnh và ô "Chưa có ảnh"; A12 sửa SP hiện ảnh + Chụp lại/Chọn ảnh/Xóa ảnh. Ảnh T810-A05-san-pham.png, T810-A07-san-pham.png, T810-A08-gio.png, T810-A11-toi-da-tao.png |
| Luồng ưu tiên (A12 -> A07) | Pass | nv2 tạo "T810 co anh" (SP000092, id 98) chọn ảnh bánh gấu từ thư viện, Lưu: nút Lưu hiện vòng chờ, màn "Đã lưu"; DB `image_storage`=Azure, 2 khóa; quét/nhập SP000092 ra thẻ đủ ảnh, "Chờ duyệt", 9.000 đ. Ảnh T810-A12-form-co-anh.png, T810-A12-A07-quet-ra-anh.png |
| A12 chỉ báo chờ khi PUT ảnh | Fail (Minor) | Vòng chờ chỉ có trong lúc POST tạo SP; PUT ảnh chạy nền sau khi sang màn "Đã lưu" (`unawaited(_syncPhoto)`), không có chỉ báo "đang tải ảnh" ở màn đó. Xem BUG-047 |
| Thư mục dữ liệu app | Fail (Minor) | `cache/` có tệp ảnh: `scaled_*.png`/`.jpg` và `<uuid>/*.png` của `image_picker` (ảnh người dùng chọn, tồn tại sau khi tải lên, vài trăm KB đến 2 MB) và tệp 0 byte từ camera. Không có ảnh tải từ Azure (`find` ảnh ngoài `cache/` = 0; `app_flutter`/`files` không có ảnh). Ghi nhận thêm: `files/catalog.json` lưu `thumbUrl` (link SAS đầy đủ, hạn 10 phút) cho danh mục offline. Xem BUG-048 |
| Quy ước | Pass | `git grep` khóa/chuỗi kết nối: không có; ảnh T810 chỉ chứa giao diện, không có SAS. SP 92 (T-809) đã đưa về nhất quán: `image_path`, `image_thumb_path`, `image_storage` null (ràng buộc `ck_products_image_storage` bắt buộc đặt cả 3 cùng null), còn 0 dòng khóa mồ côi |
Dọn: xóa ảnh qua API cho SP 5, 10..19, 98 (204) rồi xóa mềm SP 98; còn lại trên Azure 2 blob của SP 97 (xóa mềm, ảnh không xóa được qua API vì 404, theo pm là giữ). Giỏ của nv2 trên emulator còn 1 dòng SP11 x2 (chưa thanh toán).

### UC-32 Cấu hình và quét tem cân
| ID | Nền tảng | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|
| TC-UC32-1 | W, DB | Admin bật mã cân (tiền tố 20, đơn vị giá 1), gán `00123` cho "Thịt heo", lưu; xem nhật ký | SP000004 | Lưu được; SP tự tắt theo dõi tồn (`track_stock` = false, `scale_code` = 00123, `stores.scale_enabled` = true); cấu hình có trong `audit_logs` |
| TC-UC32-2 | W, API | Gán mã hàng cân 4 số, có chữ, trùng SP khác của A; cửa hàng B dùng `00123` | `0123`, `0012A`, `00123` | Lỗi từng trường hợp (trùng: "Mã hàng cân đã dùng cho sản phẩm X"); B dùng cùng 00123 được |
| TC-UC32-3 | A | Quét `2000123450001`, Thêm vào giỏ | - | Thẻ "Thịt heo", thành tiền 45.000 đ; giỏ dòng x1 = 45.000, tổng cập nhật |
| TC-UC32-4 | A | Quét tem sai chữ số kiểm | `2000123450009` | "Mã cân không hợp lệ", không thêm giỏ |
| TC-UC32-5 | A | Quét tem hàng chưa có | `2000999450006` | "Không tìm thấy hàng cân mã 00999", không mở form tạo |
| TC-UC32-6 | A | Quét tem giá 0 | `2000123000008` | "Tem cân có giá 0", không thêm giỏ |
| TC-UC32-7 | A | Giỏ có tem 45.000, quét tem thứ hai | `2000123300009` | Hai dòng riêng, tổng 75.000 |
| TC-UC32-8 | A | Tắt mã cân của A, quét `2000123450001` | - | Xử lý như barcode thường: "Không tìm thấy sản phẩm" |
| TC-UC32-9 | A, API | Tạo SP khác có barcode đúng `2000123450001` (A bật mã cân), quét | barcode đó | Ra SP có barcode đó (ưu tiên khớp trực tiếp, BR-54). Dọn SP sau test |
| TC-UC32-10 | A, W | Đặt đơn vị giá = 10, quét tem giá trị 04500 (tính check digit EAN-13) | tem `2000123` + `04500` + check | Thành tiền 45.000 đ. Hoàn tác đơn vị giá = 1 |
| TC-UC32-11 | A, DB | Thanh toán giỏ có dòng hàng cân; đổi giá tham khảo và cấu hình sau đó; xem HĐ | - | psql truy vấn `is_scale_item`: true, đơn giá = thành tiền tem, SL 1, nhãn "Hàng cân"; tổng đúng; `stock_movements` không có dòng cho SP; HĐ cũ không đổi |
| TC-UC32-12 | API | `nv1`/`nv2` gọi API đổi cấu hình mã cân; Admin B đổi cấu hình/mã hàng cân của A | - | 403 (có bản ghi Bảo mật trong `audit_logs`); 404 |
| TC-UC32-13 | A | Tìm "thit heo" theo tên, xem thẻ | - | "Thêm vào giỏ" vô hiệu kèm "Quét tem cân" |
| TC-UC32-14 | W | Dán `2000123450001` vào ô tìm SP web (A bật mã cân) | - | Ra "Thịt heo" kèm "Thành tiền theo tem 45.000 đ"; không có thao tác bán |

## Ma trận phủ TCCN
## Ma trận phủ TCCN
- Nhóm A: UC01-1..5, UC02-1..10, UC03-1..3, UC04-1..4, UC05-1..5, UC06-1..6, UC07-1..6.
- Nhóm E: UC24-1..7, UC25-1..13, UC26-1..8; cộng TC-XS-01..13.
- Nhóm B: UC08-1..6, UC09-1..4, UC10-1..12, UC11-1..6, UC12-1..5, UC13-1..11, UC14-1..7.
- Nhóm C: UC15-1..12, UC16-1..8, UC17-1..13, UC18-1..6, UC19-1..7, UC20-1..7, UC21-1..5.
- Nhóm D: UC22-1..7, UC23-1..5, UC27-1..10, UC28-1..15.
- Nhóm F (vòng 8, T-437): UC29-1..14, UC30-1..15, UC31-1..11, UC32-1..14; bổ sung nhóm C: UC15-13..17, UC16-9, UC18-6a, UC18-7, UC19-8..15, UC20-8..14, UC21-6..9. Mã cũ TC-UC16-9 (Xóa giỏ) đổi thành TC-UC16-S2; các mục "Kết quả chạy" cũ nhắc TC-UC16-9 là ca Xóa giỏ.
- Mọi TCCN trên đều có test case (cộng test case bổ sung mã vượt TCCN như TC-UC10-S1, TC-UC14-S1, TC-UC15-S1). Vòng 6 (T-322) đổi mã 3 ca bổ sung cũ (trước là TC-UC10-12, TC-UC14-6, TC-UC15-11) để nhường mã cho TCCN mới; các mục "Kết quả chạy" bên dưới nhắc 3 mã cũ này là ca S1 tương ứng.

## Kết quả chạy T-217/T-218 (2026-11-24, tester)
- Pass (API/Web): UC01-4a/4b, UC02-1..9, UC02-10, UC03-1/2, UC04-1..4, UC05-1..4, UC06-1..6, UC07-1..7, UC24-1..2/4/6/7, UC25-1..13 (trừ 25-8 phần Admin xem hóa đơn: chưa có endpoint hóa đơn), UC26-1..8, TC-XS-03 (staff), XS-06, XS-07, XS-11, XS-13. Fail: UC24-5 (BUG-003), UC02-2b (BUG-005), UC06-4 web admin nhiều cửa hàng (BUG-004).
- Pass (App): UC02-4, UC04 (đổi bắt buộc), UC05-5, UC06-4, UC02-1 (phiên giữ sau mở lại), UC07-1 (khóa -> về đăng nhập); `flutter test integration_test` 1/1 pass. Fail: UC24-2 (BUG-006), UC03-1 (BUG-007).
- Chặn (chưa có API/màn): XS-01, 02, 04, 05, 08, 09, 10 (sản phẩm/danh mục/hóa đơn chưa có), UC03-3, UC24-3, UC26-6 (giỏ hàng chưa có), UC07-3, UC26-4 (hóa đơn), UC25-6b (BR-46 chưa có endpoint).
- Đã khôi phục dữ liệu seed (mật khẩu Pass@1234, mở khóa, xóa user/cửa hàng thử nghiệm).

## Kết quả chạy T-311/T-312 (2026-11-24, tester)
- Pass (API): UC08-1..6, UC09-1..3, UC10-1..4, 6, 10, 11, 12, UC11-1..5, UC12-1, 5, UC13 (API labels: copies 0/-1/201, B 404, nv1 403), UC14-1..5, TC-XS-01/02 (danh mục, đơn vị, sản phẩm, nhãn)/03/04, XS-12 (B giữ nguyên: 1 SP, 0 hóa đơn, 1 dòng sổ); tồn = tổng sổ khớp; nv1 không thấy `costPrice`; `stock_movements` có Initial/Adjust; audit tra cứu không ghi (CH-29).
- Pass (Web 1024/1440): W08 (không tràn ngang, không ô xuống dòng: BUG-001/002 cũ ổn), W09 tạo/sửa, VERSION_CONFLICT, barcode trùng, W11 xem trước tem 1024, W12 xóa có xác nhận/hủy, nút Xóa vô hiệu khi còn SP (IN_USE do API).
- Pass (App): XS-08, XS-09, UC13-2 (QR in từ web, chọn từ ảnh -> đúng SP000029), UC20 nhập mã, UC15 (không giá nhập với nv1), UC18 (nv1 không có Thêm/Sửa, nv2 có; không có ô giá nhập), UC19/UC18 tạo + barcode trùng + Initial, sửa xung đột phiên báo "Dữ liệu đã thay đổi", mất kết nối khi tra mã.
- Fail: UC10-5 (BUG-010), mất kết nối ở danh sách Sản phẩm (BUG-009), BUG-011.
- Ghi chú dữ liệu test: TC-UC08-6 và TC-UC10-8 không thực hiện được nguyên văn vì seed B đã có "Đồ uống" và barcode 8934563138164 (trùng báo đúng 409). Chưa chạy: UC13-3 (15 tem A4), UC13-6 (tên 120 ký tự), UC14-6 phân trang trên UI, XS-10 chuyển cửa hàng trên UI, đăng nhập `admin` trên app xem giá nhập, UC12-2/3/4 (cần giỏ/hóa đơn GĐ4).

## Kết quả chạy T-315 (2026-11-24, tester)
- Pass: UC13-3 (15 tem A4 3x8 -> PDF 1 trang A4), UC13-6 (tên 120 ký tự cắt 2 dòng, QR không bị che; ảnh docs/test-evidence/T315-tem-ten-dai.png), UC14-6 (pageSize 10, sang trang giữ tìm kiếm), TC-XS-10 (chuyển A -> B, URL /san-pham/{id của A} cho "Không tìm thấy sản phẩm."), TC-UC08-6 và TC-UC10-8 với dữ liệu tự tạo (danh mục "Cat T315", barcode T315BAR001: B lưu được, A trùng lần 2 báo 409), `admin` trên app thấy "Giá nhập 3.500 đ" và có ô Giá nhập khi thêm.
- Đã dọn: sản phẩm/danh mục thử xóa mềm; A còn 20 SP, B 1 SP, tồn = tổng sổ.

## Kết quả chạy T-323 (vòng 6, 2026-11-24)
- Pass (API): UC13-9 (POST /api/labels SP000002 -> 422 `LABEL_HAS_BARCODE`, audit Failure 422), UC13-10 phần API (danh sách lẫn -> 422, không in), in 5 SP x 3 bản = 15 tem (audit labels 15/products 5), lookup barcode/`TH01:code`/`TH02:` -> `LABEL_OTHER_STORE`/code không phân biệt hoa thường.
- Pass (Web 1024): W08 dòng "Mì gói" ô tích vô hiệu, tooltip (thuộc tính `title` của ô) đúng chữ, chọn tất cả -> "In tem (19)" với 19/20 dòng, không có nút In tem ở dòng có barcode, không cuộn ngang (scrollWidth = clientWidth); W09 tạo SP có barcode không có thẻ QR/In tem, xóa barcode + lưu -> hiện QR `TH01:SP000046` + In tem, thêm barcode lại -> ẩn; sửa "Mì gói" không có In tem; W11 `?ids=2,1,3,4,5,6` loại SP000002 kèm thông báo, `?ids=2` vô hiệu In và Tải PDF, 5 SP x 3 = "Tổng cộng 15 tem" và POST 200. Console không lỗi (UC13-8, 10, UC10-1/12, UC11-6, UC13-9 phía W11).
- Pass (App emulator): A05 gõ "nuoc" -> danh sách 2 dòng (tên, code, giá) -> chạm mở A07; "nuoc suoi" -> 1 kết quả mở thẳng A07; "q" -> "Không tìm thấy sản phẩm"; ô nhập giữ chữ thường; `TH01:SP000003` ra SP; `TH02:SP000001` -> "Tem này thuộc cửa hàng khác (TH02)"; barcode gõ tay 8934563138164 -> Mì gói; quét ảnh EAN-13 hợp lệ của SP gắn barcode -> ra SP; quét ảnh tem cũ `TH01:SP000046` sau khi SP đã gắn barcode (UC13-11) và `TH01:SP000001` -> ra đúng SP (UC15-11). `flutter test integration_test`: scan_test và login_test pass.
- Ghi chú: barcode seed 8934563138164 sai chữ số kiểm EAN-13 nên không dựng được ảnh EAN-13 hợp lệ từ seed (dùng barcode tự tạo 8930000000026); ảnh QR chỉ chứa số 8934563138164 báo "Không đọc được mã trong ảnh" (hạn chế ML Kit trên emulator với ảnh nhỏ, không coi là bug). login_test fail lần chạy đầu khi app còn phiên đăng nhập, pass khi chạy lại sau khi xóa dữ liệu app (test giả định trạng thái đăng xuất).
- Dữ liệu test đã dọn: SP000046 xóa mềm; dữ liệu app xóa; API và web đã dừng.

## Kết quả chạy T-409 (2026-11-25, tester)
- Pass (API): UC17-1 (29.000, thừa 21.000, mã HDyyyyMMdd-NNNN theo ngày VN), 17-2, 17-3 (Transfer: amount_paid = tổng, thừa 0), 17-4/17-14 (tồn âm -3; `trackStock=false` không đổi tồn), 17-6 (4 lệnh song song cùng `clientRequestId`: 1 x 201 + 3 x 200, 1 hóa đơn), 17-8, 17-9, 17-11 (40 lệnh `nv1`/`nv2` song song: 40 x 201, không trùng số, tồn 197 -> 157), 17-12/17-13, XS-05 (SP của B: 422 `PRODUCT_UNAVAILABLE`, tồn B không đổi), UC22-1/3/4/5/6, hủy song song 3 lệnh (1 x 200, 2 x 409, tồn chỉ +3 một lần, 1 dòng `SaleCancel`), UC12-2/3 (API), UC12-4 (API 422), UC07-3, UC26-4, UC25-8 (Admin xem hóa đơn khi cửa hàng ngưng 200; `nv1` phiên chạy/đăng nhập 403 `STORE_INACTIVE`; hủy bị chặn 403), XS-02 (hóa đơn B: GET/cancel bằng `admin2` 404, audit Security), XS-03 (hóa đơn), dashboard (đúng DB: 50 hóa đơn, doanh thu 445.500, sắp hết 1; Staff 403).
- Pass (Web): W07 số liệu; W14 lọc trạng thái/người bán/tìm mã (không phân biệt hoa thường)/phân trang, tổng hoàn tất khớp DB; W15 hủy: lý do trống hoặc khoảng trắng bị chặn, hủy hợp lệ -> W15b, sổ `SaleCancel` +3; không cuộn ngang ở 768 px; XS-10/UC22-7 (đổi sang B: danh sách và dashboard chỉ của B, URL hóa đơn A -> "Không tìm thấy dữ liệu"); console không có lỗi ngoài 404 dự kiến.
- Pass (App): UC12-2 ("Không tìm thấy sản phẩm"), UC12-3 (hóa đơn cũ có SP đã xóa đủ tên/giá), UC12-4 ("Có món không còn bán" -> "Bỏ khỏi giỏ"), UC16-1/2a/3/4b/5(phần xóa)/7 (kill app giỏ còn)/8/9, UC17-1/2/3/5 (tắt mạng -> "Không kết nối được máy chủ" + "Thử lại", bật lại: đúng 1 hóa đơn)/7/10, UC22-2 (chỉ HĐ của `nv1` hôm nay, chi tiết chỉ xem), TC-UC03-3 phần Hủy, UC24-3 (Hủy: ở A, giỏ giữ; Đồng ý: sang B, giỏ trống), UC26-6, UC26-2, XS-08. `flutter test integration_test`: 5/5 pass.
- Chưa chạy hoặc chạy một phần: TC-UC03-3 nhánh "Đồng ý"; UC16-4a/4c (app không có ô nhập số lượng, chỉ nút +/-; BUG-018); UC16-6 (cảnh báo tồn); UC22-2 mốc 17:00-24:00 UTC (không dựng được vì không sửa DB; mã dùng `Asia/Ho_Chi_Minh` đúng); UC17-7 nhánh "từ chối" (BUG-015).
- Đối chiếu DB: tồn = tổng `stock_movements` khớp 100% sản phẩm theo dõi tồn; 51 hóa đơn, `invoice_no` không trùng/không hở (A 0001-0050, B 0001); tổng dòng = tổng hóa đơn; mỗi HĐ hủy có `SaleCancel`; `audit_logs` có `invoice.create`/`invoice.cancel` đủ Success/Failure đúng mã.
- Dọn dữ liệu: SP test T409 xóa mềm, `nv1` về A, giá SP000003 về 12.000, cửa hàng A hoạt động; hóa đơn test giữ lại (không xóa được qua API); API/web đã dừng; app đã xóa dữ liệu.

## Kết quả chạy T-410 (2026-11-25, tester)
- Pass retest: TC-UC16-4 (hơn 90 lượt +/- bằng adb, không màn đỏ), TC-UC16-4a, 4c (ô số: 5, 10000 bị từ chối "Số lượng tối đa 9999", 0/rỗng hỏi xóa, Hủy về SL cũ), TC-UC17-7 nhánh từ chối (nút "Không đồng ý" và Back: ở A09, giá cũ, DB không thêm HĐ) và nhánh xác nhận, TC-UC17-10 (Đơn mới -> giỏ trống), TC-UC22-3 (W15b "Người hủy: Super Admin", tên thay id), TC-UC16-6 (huy hiệu "Tồn còn 1", vẫn thêm SL 2), TC-UC03-3 nhánh Đồng ý (đăng nhập lại giỏ trống). BUG-012..018 Đóng. Ảnh: FIX011-W07-*, FIX012-W14/W15/W15b-*, FIX014-A09/A10 trong docs/test-evidence.
- Hồi quy luồng ưu tiên Pass: API lookup (code, hoa/thường, tem đúng/khác cửa hàng, barcode, trắng, 404), tìm kiếm không dấu; W09 validate rỗng, trùng barcode (UI + API, đua 4 request chỉ 1 thành công), barcode sai định dạng, giá âm/thập phân, phiên bản cũ 409; A04 quét ảnh (barcode -> thẻ, tem cửa hàng khác, mã lạ), A05 tìm tên không dấu, A07 nv1 không giá nhập, A12 tạo từ mã lạ (barcode điền sẵn, lưu, quét lại), tốc độ quét: thẻ hiện trong < 2 s (API 3-25 ms).
- Fail: W08 nhận nội dung tem (BUG-020), A04 sau "Quét tiếp" (BUG-021), 360 dp (BUG-022), BUG-019, 023, 024.
- Không chạy: quét camera thật (camera ảo emulator không có QR), âm/rung thực tế (chỉ thấy công tắc "Âm báo/Rung khi quét" ở Tài khoản), `flutter test integration_test` (cần cài lại app, sẽ xóa dữ liệu app theo yêu cầu chủ dự án giữ nguyên); `flutter test` (widget/unit) 56 ca Pass. Ca UC11-4 chỉ kiểm bằng API (409 VERSION_CONFLICT), chưa kiểm giao diện hai phiên.
- Ghi chú: APK debug cũ trong build/ treo ở màn splash (không có khung hình), build lại `flutter build apk --debug` thì chạy; hóa đơn test HD20261125-0051 (48.000) và HD...-0050 (hủy) giữ lại, SP000003 về 12.000.

## Kết quả chạy T-438 (2026-11-25, tester, DB reset seed mới, app `nv2`/`nv1` emulator 360x640 và 360x760)
- Pass: UC15-13 (UPC-A 12 số <-> EAN-13 cả hai chiều), UC15-16 (emulator không có đèn: nút ẩn), UC19-8 (lần 1 danh mục/đơn vị trống, lần 2 điền sẵn; 8 chạm lần đầu, 8 chạm khi đã điền sẵn gồm "Thêm vào giỏ ngay"), UC19-9 (Quét tiếp, Thêm vào giỏ ngay), UC19-10 (A16 gắn mã, SP có barcode mờ/chặn, DB không tạo SP mới), UC19-11 (mất mạng giữ form, Thử lại đúng 1 SP), UC20-8, 9, 10, 11, 12 (Dán mã), UC21-6 phần ảnh > 10 MB, UC21-7 (ảnh thật banh-gau-vang-8935009922225.png tạo SP mới), BUG-021 nhánh Tải ảnh lên, cảnh báo trùng tên trước khi lưu (Gắn mã / Vẫn tạo mới / Hủy; DB không tạo SP khi chưa chọn), A11 Thêm -> Quét barcode (Dán mã điền; mã trùng báo "Mã vạch đã được dùng cho sản phẩm Keo test"), W09 "Lưu và thêm tiếp" (form reset, giữ danh mục/đơn vị, focus ô Tên, toast, 409 giữ form).
- Fail: W09 Enter ở ô barcode submit form (BUG-026); nv1 sau đổi tài khoản vẫn thấy nút tạo (BUG-027); Nhập mã tràn 19 px (BUG-025); cảnh báo trùng thiếu giá/barcode (BUG-028).
- Không kiểm được: UC15-14 (camera ảo không có QR, chỉ thấy lớp mờ khi thẻ mở), UC15-15 rung/âm thực tế (code dùng HapticFeedback/SystemSound, công tắc có ở Tài khoản), UC20-14 (clipboard ảnh), UC21-6 PDF (trình chọn trên emulator là photo picker, không chọn được PDF), `flutter test integration_test`.

## Kết quả chạy T-507 (2026-11-25, tester; web Chrome 930/1280/1366/1920 px, API curl, DB docker exec psql)
- Pass: TC-UC23-1, 23-3, 23-4, 23-5, 23-8; TC-UC27-1, 27-2, 27-3, 27-4 (API), 27-5, 27-6, 27-7, 27-8, 27-9, 27-10, 27-11, 27-13; TC-UC28-1, 28-4, 28-5, 28-8, 28-9, 28-10, 28-11, 28-13, 28-15 (phần ghi sổ), 28-16, 28-19, 28-20; TC-XS-02 (phần điều chỉnh tồn) và TC-XS-02b. SQL BR-20a (5 truy vấn) đều 0 dòng sau chuỗi biến động và sau 6 lần điều chỉnh song song với bán. Trigger append-only chặn update/delete trên stock_movements và audit_logs. Điều chỉnh tồn có audit `stock.adjust` (changes code, reason, stock_qty old/new).
- Fail: TC-UC23-2/23-7 (gõ `1.5` thành 15 rồi lưu, BUG-035); TC-UC23-6 (W10 lệch canvas, BUG-036); TC-UC27-12 và TC-UC28-17 (menu thiếu nhóm Kho/Hệ thống BUG-037, W21 ẩn 4 cột <= 1400 px BUG-038, W20/W21 lệch canvas BUG-040); TC-UC28-18 (chi tiết mất lý do, BUG-039); TC-UC28-21 (nhóm System lẫn 4xx, BUG-041).
- Chưa chạy: TC-UC28-2/3 (đăng nhập sai qua giao diện root, đã có ở vòng trước), 28-6, 28-7 (đăng xuất/đổi nhân viên qua UI), 28-12, 28-14 (cần mock 500/khóa bảng, xin PM/dev), SuperAdmin chưa được gán cửa hàng (BR-52 che `entityId`/`changes`): môi trường seed gán root cả hai cửa hàng; UC27-9 phần mock 500; UC23-4 phần UI lọc "Hết/âm" đã kiểm (tồn -2/0/5 hiện, 6 không).
- Môi trường: không có `psql` trên máy, dùng `docker exec -i grocery-db psql -U grocery -d grocery`. Staff đăng nhập API cần `X-Client: App` (web trả 403 đúng thiết kế).
- Ảnh: docs/test-evidence/T507-W10-1280-mo.png, T507-W10-1280-sau-luu.png, T507-W10-930.png, T507-W20-1280.png, T507-W20-930.png, T507-W21-930.png, T507-W21-930-chi-tiet.png, T507-W21-1280-chi-tiet.png, T507-W21-1366.png, T507-W09-lich-su-ton-1366.png, T507-W08-1280.png.

## Kết quả chạy T-510 (2026-11-25, tester; web Chrome 930/1024/1280/1366 px, API curl, DB docker exec psql)
- Pass: TC-UC23-2, 23-6, 23-7 (gõ `1.5`, `abc`, `-3`, `1000000`, rỗng đều báo lỗi tiếng Việt, 0 POST, stock_movements giữ nguyên; 7 hợp lệ lưu 10 -> 7); TC-UC27-12; TC-UC28-17 (scrollWidth = clientWidth ở 1366/1280/1024/930); TC-UC28-18; TC-UC28-21 (0 dòng System < 500 từ 14:47 UTC). Hồi quy: W09 Tồn ban đầu `1.5` báo lỗi, `10` lưu đúng; W08 danh sách và nút Điều chỉnh tồn; W14 tìm `0004`; invoices search `%`, `_` = 0 dòng, `HD2026` = 11.
- Bug mới: BUG-042 (Minor, thông báo lỗi cũ ở W10). Dữ liệu test: SP000058 đã xóa mềm.

## Kết quả chạy T-511 (2026-11-25, tester; web Chrome 930/1280 px, API curl, DB docker exec psql)
- Pass: TC-UC23-7 (BUG-042 đóng: lỗi mất ngay khi gõ 7, hiện lại khi xóa trống, 1 POST), TC-UC23-2 (1.5, abc, -3, 1000000 báo lỗi, 0 POST), TC-UC23-6 (930 px không tràn ngang); W09 Tồn ban đầu `1.5` báo lỗi, gõ `10` lỗi mất; W21 lọc nhóm "Bảo mật" đúng; console không lỗi.
- Pass FIX-029: 405 -> Security; STORE_NOT_SELECTED -> Invoice/Stock với action_text theo thao tác; Staff FORBIDDEN -> Security; SQL 'Yêu cầu thất bại' = 0, System < 500 = 0.
- Môi trường: login API cần header `X-Client: Web` (Admin) hoặc `App` (Staff); body điều chỉnh tồn dùng `newQty`.

## Kết quả chạy T-601 (2026-11-25, hồi quy toàn bộ; API :5080 bằng script Node, web Chrome 1366/768 px, app Pixel_7 emulator, DB docker exec psql)
- Tổng hợp: khoảng 390 kiểm tra API tự động, lỗi thật chỉ BUG-043 và BUG-044 (Minor); vài ca fail do dữ liệu test của chính script (vd B đã có SP000003 do script tạo, admin2 bị gỡ khỏi cửa hàng test) đã kiểm lại Pass.
- Pass (API): UC01-4a; UC02-2a/2b (thông báo và thời gian tương đương), 2-3 (khóa tạm lần 6), 2-4, 2-5, 2-6b, 2-7, 2-8, 2-9, 2-10; UC03-2; UC04-1..4; UC05-1/2/3/4 (token sai); UC06-1..6; UC07-1, 2, 5, 6; UC24-4/6; UC25-1..13; UC26-1, 5, 8; UC08-1..6; UC09-1..3; UC10-1..6, 8, 10, 11, 12, S1; UC11-1..6; UC12-1, 5; UC13-3, 4, 9, 10; UC14-1..7; UC15-7/8; UC16-4c; UC17-1..4, 6..9, 11..14; UC18-1, 3; UC19-5, 19-11 (clientRequestId); UC22-1..6; UC23-1..3, 5, 8; UC27-1..11, 13; UC28-1, 4, 5, 8, 10, 11, 13, 16, 20, 21; UC29-1..14; UC30-1, 8, 13; UC31-1, 2, 7, 8; UC32-1..12; TC-XS-01..07, 09, 12, 13, XS-02b.
- Pass (Web): UC02-5 (Staff bị chặn "Tài khoản không có quyền truy cập web quản trị"); W09 tạo SP với mã mẫu 8935009922225 (Enter ở ô barcode không submit, BUG-026 không tái phát; có barcode thì không thẻ QR/In tem; DB SP000082 Approved, store A); W08 ô tìm nhận `TH01:SP000001`, `TH01:SP000002`, `sp000002`, barcode, tên không dấu `nuoc`, tem cân `2000123450001` (Thịt heo, thành tiền 45.000), `TH02:SP000001` báo tem cửa hàng khác, `ZZ999999` không kết quả; W11 xem trước tem (ảnh docs/test-evidence/T601-W11-1366.png, cảnh báo SP đã có mã vạch). 768 px: không tràn ngang ở W07, W08, W09, W11, W14, W20, W21, danh mục, nhân viên, chờ duyệt, cài đặt. Console chỉ có 401/403/404/422 dự kiến.
- Pass (App, nv2 rồi nv1): A04/A07 Tải ảnh lên ảnh mẫu 8935009922225 -> thẻ "T601 Bánh gấu vàng" 15.000 đ, SP000082, "Hết hàng (tồn 0)" (ảnh docs/test-evidence/T601-A07-quet-8935009922225.png); Nhập mã `sp000003` -> Nước ngọt lon 12.000 đ; barcode `8934563138164` -> Mì gói 4.500 đ; `TH02:SP000001` -> "Tem này thuộc cửa hàng khác (TH02)", giỏ không đổi (XS-08); tem cân `2000123450001` -> Thịt heo, nhãn Hàng cân, "Thành tiền theo tem: 45.000 đ"; giỏ 3 dòng 72.000 đ; thanh toán: "Chưa đủ tiền" làm Hoàn tất vô hiệu, 100.000 đ -> HD20261125-0062 thừa 28.000, DB 3 dòng, dòng cân `is_scale_item` = true, tồn SP000082 0 -> -1 (sổ `Sale`); A12: nv2 nhập mã lạ -> "Không tìm thấy sản phẩm" + "Tạo sản phẩm mới" + "Gắn vào sản phẩm có sẵn", lưu -> "Đã gửi chủ cửa hàng duyệt", DB Pending, store A, created_by nv2 (UC19-1/2/14); Tài khoản: offline 33 SP = DB is_live (UC30-1), Đồng bộ ngay chạy; đăng xuất về màn đăng nhập có "Liên hệ chủ cửa hàng" (UC05-5); đăng nhập nv1 không tắt app: mã lạ chỉ "Báo chủ cửa hàng để thêm sản phẩm này", không nút tạo (BUG-027 không tái phát, UC15-3b/UC19-4).
- Đối chiếu DB cuối: tồn = tổng sổ 0 dòng lệch; qty_after = before + delta 0 dòng; chuỗi liên tục theo `id` 0 dòng; lệch cửa hàng sổ-sản phẩm 0 dòng; theo `created_at` lệch khi song song (BUG-043).
- Fail: TC-UC28-2 (BUG-044); TC-UC27-5 SQL 3/4 khi sắp theo `created_at` (BUG-043).
- Chưa chạy lần này (đã Pass ở T-409/T-410/T-438/T-440/T-507/T-510/T-511, không đổi code liên quan): UC01 giao diện (cần DB rỗng), UC05-3 liên kết thật, chế độ offline thực tế (UC30-2..7, 9..12, 14, 15), camera/rung/âm/đèn pin (emulator), UC31-3..6 (chụp/chọn ảnh app), UC20-1/14, UC21-3..6, UC28-6/7/12/14 (cần mock 500/khóa bảng), TC-UC17-5, UC24-3 nhánh Đồng ý.
- Không chạy `flutter test integration_test` vì yêu cầu giữ dữ liệu app (cài APK kiểm thử xóa dữ liệu). `flutter test` (widget/unit) 130/130 Pass.
- Môi trường: type_keys của MCP mobile đôi khi mất ký tự đầu (barcode `8934588012020` lưu thành `934588012020` ở A12); nhập bằng `adb shell input text` thì đúng. Không coi là bug app.

### Test lại T-607 (2026-11-25, API + DB)
- BUG-043 (FIX-030): 28 lệnh bán (nv1, nv2) + 12 điều chỉnh (admin2) song song cùng SP2; SQL 1, 2, 5 = 0 dòng; SQL 3 và 4 giới hạn `id > 125` = 0 dòng (dòng cũ 74/75 là dữ liệu trước fix, không xét). Pass, bug Đóng.
- BUG-044 (FIX-031): đăng nhập sai nv1, nvb1, khongco, admin: mọi dòng `auth.login` Failure mới `store_id` null; admin2 lọc `username=nv1&result=Failure` không có dòng mới; root thấy. Pass, bug Đóng.

## Kết quả chạy T-705 (2026-11-26, hồi quy nhanh sau T-701..T-703; API :5080, web :4200 dev server, app Pixel_7 nv2, DB docker exec psql)
- Pass: mở và F5 từng route Admin (/, /san-pham, /san-pham/them, /cho-duyet, /danh-muc, /don-vi-tinh, /hoa-don, /nhan-vien, /so-ton, /nhat-ky, /cai-dat) và SuperAdmin (thêm /cua-hang): tiêu đề đúng, không lỗi tải chunk, console không error. W09 thêm SP có barcode `T705BAR0001` (SP000084): toast "Đã tạo sản phẩm" hiện; W08 Xóa: hộp xác nhận hiện đúng nội dung, Xóa -> toast "Đã xóa sản phẩm" (ảnh docs/test-evidence/T705-W09-toast.png, T705-W08-confirm.png).
- Pass (app nv2): Nhập mã barcode `8934563138164` -> thẻ A07 Mì gói 4.500 đ -> giỏ -> Thanh toán Tiền mặt 20.000 -> HD20261126-0001, thừa 15.500; mã lạ `T705UNK0002` -> "Tạo sản phẩm mới" -> SP000085 "Đã gửi chủ cửa hàng duyệt" (DB Pending, store 1).
- Pass (API + W21): audit mới: `store.admin_list` "Xem quản trị viên cửa hàng thất bại" (404), `product.image.view` "Tải ảnh sản phẩm thất bại" (404), `auth.me` "Xem thông tin phiên thất bại" (403 STORE_INACTIVE); GET /api/admin/stores bằng Admin trả 403 FORBIDDEN và ghi nhóm Security `security.forbidden` (đúng 04, bị chặn ở tầng quyền nên không mang action `store.list`). W21 lọc nhóm "Cửa hàng" thấy các dòng mới (ảnh T705-W21-nhom-cua-hang.png).
- Pass (cửa hàng ngưng, root deactivate cửa hàng 2 rồi activate lại): Staff nvb1 GET /api/products, /api/me, ảnh SP, đăng nhập -> 403 STORE_INACTIVE (nhóm Catalog/Auth/Catalog/Auth, không Security); Admin GET /api/products 200, POST /api/categories 403 STORE_INACTIVE (Catalog). Sau activate Staff gọi lại 200.
- SQL trên `grocery` (id > 1032): `Yêu cầu thất bại` / System < 500 / STORE_INACTIVE+Security = 0 dòng. Số `users` trước/sau = 10.
- Giới hạn: web 4200 đang chạy bản dev (HMR) nên `@defer` tải sớm; lazy-load thật được kiểm trên bản production ở T-704 (4201): toast, hộp xác nhận, route F5 không lỗi console.
- Dọn dữ liệu: SP000084/SP000085 xóa mềm; SP000002 tồn 199 -> 200 bằng điều chỉnh (sổ append-only giữ dòng); hóa đơn HD20261126-0001 giữ lại; cửa hàng 2 đã kích hoạt lại. App đang đăng nhập nv2 (trước đó nv1), API 5080, web 4200 vẫn chạy.

## Kết quả chạy T-704 (2026-11-26, DB rỗng `grocery_t7`, API Release publish :5081 qua `Seed__Dev=false`, web `ng serve --configuration production` :4201 proxy 5081; mọi SQL xác nhận `current_database() = grocery_t7`)
- Pass: TC-UC01-1 (DB rỗng -> /thiet-lap, cả /dang-nhap cũng chuyển về đó); UC01-2 (đủ hợp lệ -> tổng quan TH01; 1 user SuperAdmin, 1 store TH01, đã gán; ảnh T704-UC01-2-tong-quan.png); UC01-3a/3b (chữ, số)/3c/3d (`abc@`, `abc`) báo lỗi tiếng Việt, 0 user (ảnh T704-UC01-3c-mat-khau-khong-khop.png); UC01-5a; UC01-5b với `T`, `TH01234567X`, rỗng; UC01-4a (POST /api/auth/setup -> 403 FORBIDDEN, vẫn 1 SuperAdmin); UC01-4b (đăng xuất rồi mở /thiet-lap -> /dang-nhap).
- Fail: UC01-5b với `th01` và `TH-1`: ô tự chuẩn hóa thành `TH01`/`TH1` và tạo được cửa hàng, không báo lỗi (BUG-045 Minor).
- Pass BR-52 (SuperAdmin chưa gán cửa hàng 2): root tạo cửa hàng TH02 + Admin adminb, adminb ghi (tạo danh mục) và bị 403 ở /api/admin/stores. root (chỉ gán TH01) xem W21/API: thấy dòng Security Warning của adminb (id 13) nhưng `entityId`, `message`, `path`, `changes` = null; không thấy dòng Catalog/Auth/Account thành công hay Warning của cửa hàng 2 (GET /api/audit-logs/12 -> 404); adminb thấy đủ dòng cửa hàng 2 kèm message (ảnh T704-W21-superadmin-chua-gan.png).
- Pass TC-UC28-12 (đổi tên `audit_logs` tạm): POST /api/invoices 201 HD20261126-0001, tồn 10 -> 8, stock_movements 2 dòng; log máy chủ có `Không ghi được 1 dòng audit ... 42P01`; khôi phục tên bảng; dòng audit trong thời gian lỗi bị mất (đúng thiết kế best-effort).
- Pass TC-UC28-14 (đổi tên `invoice_items` tạm): POST /api/invoices 500 `INTERNAL`; DB không có hóa đơn mới, tồn giữ 8; audit `invoice.create` nhóm System, Error, HTTP 500; lọc System: root thấy 1 dòng, adminb (cửa hàng 2) không. Ghi chú: Admin của cùng cửa hàng (adminc, TH01) cũng thấy dòng System này vì dòng có `store_id`; test case ghi "chỉ SuperAdmin", xin BA/PM chốt (xem bugs.md). Ảnh T704-W21-UC28-14-system-500.png.
- Bản production: toast/hộp xác nhận (Xóa SP) hoạt động, console không error/warn.
- Dọn: dừng API 5081 và web 4201 do tester mở, DROP DATABASE `grocery_t7`; `select count(*) from users` trên `grocery` = 10 trước và sau; API 5080 và web 4200 vẫn chạy.

## Kết quả chạy T-706 (2026-11-26, test lại BUG-045 sau FIX-032)
- Pass TC-UC01-5b (W01, DB rỗng `grocery_t7`, web 4201 proxy 5081): `th01`, `TH-1`, `T`, `TH01234567X`, rỗng đều báo lỗi tiếng Việt, ô giữ nguyên chuỗi gõ, 0 POST. Ảnh T706-W01-th01.png.
- Pass TC-UC25-2 (W17, web 4200): cùng 5 giá trị, lỗi dưới ô, ô giữ nguyên, 0 POST, console không error. Ảnh T706-W17-th01.png, T706-W17-rong.png.
- Pass API POST /api/admin/stores (root): 5 giá trị trên đều 422 `VALIDATION_FAILED` (`errors.storeCode`); `select count(*) from stores` = 3 trước và sau.
- BUG-045 Đóng. Dọn: dừng API 5081, web 4201, DROP `grocery_t7`; API 5080, web 4200 vẫn chạy.

## Kết quả chạy T-902 (2026-11-26, app nv2 trên emulator, API 5080 Azure thật, bản T-901)
Nguồn đếm: không có az/khóa Azure và không bắt được HTTPS của app, nên đo gián tiếp bằng byte nhận của `wlan0` (`/proc/net/dev` trong emulator) quanh mỗi lần tra mã; ảnh nhỏ blob khoảng 4 KB, JSON tra mã khoảng 1,6 KB. Đây là số xấp xỉ, không phải số GET blob chính xác.
| Ca | Kết quả | Chi tiết |
|---|---|---|
| TC-UC31-21 | Pass (đo gián tiếp) | Khởi động sạch (force-stop). A1: SP000099 lần 1 nhận +23,9 KB (có tải ảnh, hiện ảnh). A2: cùng SP lần 2 trong phiên +1,6 KB (chỉ JSON, ảnh hiện, không tải lại blob). SP000100 lần 1 sau đăng nhập +5,3 KB (ảnh nhỏ) |
| Thay ảnh | Pass | PUT ảnh mới (khóa blob guid mới) cho SP000099 khi app đang mở: tra lại hiện ảnh mới (bánh gấu nâu), +19 KB. Ảnh T902-replaced-image.png |
| Đăng xuất | Pass | Đăng xuất rồi đăng nhập nv2 (không tắt tiến trình), tra lại SP000099 (từng đệm): +20 KB, tải lại ảnh, tức đệm đã xóa |
| Offline | Pass | Tắt wifi/data: SP000100 hiện ô "Không có ảnh", không toast, wlan0 rx +0 B; bật mạng lại thì ảnh hiện. Ảnh T902-offline-no-image.png |
| Thư mục dữ liệu app | Lưu ý | `find` ảnh trong thư mục dữ liệu ra 8 tệp, đều trong `cache/` của image_picker/scaled (`100.png`, `99.png`, `scaled_*.jpg`, thư mục uuid), có từ các buổi test cũ (đều trước 13:46 hôm nay); trước và sau phiên đo danh sách y hệt, 4 lượt tải ảnh không sinh thêm tệp. Không phải đệm ảnh tải về |
| TC-UC31-22 (app) | Ước tính | Quét lần đầu mỗi SP 1 lượt GET blob (ảnh nhỏ ở thẻ), quét lại trong phiên 0. Với 500 lượt quét/ngày: cận trên 500 x 30 = 15.000 lượt/tháng nếu mọi lượt là SP chưa đệm; thực tế thấp hơn nhiều vì SP bán chạy lặp lại (đệm 200 SP theo khóa blob, mất khi tắt app/đăng xuất). Cộng web 3.000 xem TC-UC31-22 trên: dưới 20.000 nếu đa số lượt quét trùng SP, có thể vượt ở cận trên |
Ghi chú: PUT ảnh đầu tiên trong phiên trả 503 một lần (khởi động nguội kho Azure), thử lại 200 sau 0,24 s; chưa tái hiện, không ghi bug. Đã dọn: xóa ảnh và xóa mềm 2 SP test (SP000099, SP000100) qua API.

## D-09 Hồi quy production local (2026-11-27, https://taphoavuive.basa-pauling.ts.net, DB prod, dữ liệu tiền tố TEST-)
| ID | Nội dung | Kết quả |
|---|---|---|
| D09-01 | HTTPS hợp lệ, /health 200; http:// cổng 80 trả 404 | Pass |
| D09-02 | /scalar, /scalar/v1, /openapi/v1.json trả 404 (swagger trả index.html của SPA) | Pass |
| D09-03 | Vào thẳng/F5 route SPA (/san-pham, /nhat-ky, /so-ton, /hoa-don, /nhan-vien, /cai-dat, /cho-duyet) không 404 | Pass |
| D09-04 | Staff đăng nhập với X-Client Web: 403 "Tài khoản không có quyền truy cập web quản trị"; X-Client App: 200 | Pass (API; chưa thử qua form web) |
| D09-05 | Root tạo Admin (mustChangePassword), Admin bị chặn 403 PASSWORD_CHANGE_REQUIRED đến khi đổi mật khẩu; Staff tương tự | Pass |
| D09-06 | Phân quyền Staff: dashboard, audit, sổ tồn, admin/stores, staff, tạo SP, điều chỉnh tồn, xóa SP, hủy hóa đơn đều 403; Admin gọi admin/stores 403; không token 401 | Pass |
| D09-07 | Danh mục, đơn vị (Chai/Gói/Lon/Kg), 5 sản phẩm; Staff không thấy giá nhập; trùng đơn vị bị chặn | Pass |
| D09-08 | Điều chỉnh tồn (+30, -2), trùng tồn cũ 422; sổ tồn đủ Initial/Sale/SaleCancel/Adjust, qtyBefore/After khớp | Pass |
| D09-09 | Hóa đơn (Staff, tiền mặt + chuyển khoản), gửi lại cùng clientRequestId trả 200 cùng hóa đơn, lệch giá 409 PRICE_CHANGED, hủy (Admin) hoàn tồn, hủy lần 2 409 | Pass |
| D09-10 | Tra cứu theo barcode, TVV:code, 404; tìm kiếm không dấu; phân trang (5 SP, pageSize 2: 3 trang); in tem (QR TVV:SP...), SP có barcode 422 | Pass |
| D09-11 | Nhật ký: ghi đủ success/failure/security.forbidden, staff.create, store.admin_assign... | Pass |
| D09-12 | Ảnh (Azure ĐÃ cấu hình trên prod): PUT 200 link SAS hạn ~15 phút (st lùi 5), blob GET 200; thay ảnh xóa blob cũ (404); DELETE 204 xóa blob; file không phải ảnh / 6 MB ngẫu nhiên 422; không token 401; Staff cờ tắt 403 | Pass |
| D09-13 | Web 1366 và 768: danh sách SP, sửa SP, tải ảnh lên rồi Lưu (PUT product + PUT image 200), ảnh hiện từ Azure, không tràn ngang, console không lỗi, không request 4xx/5xx | Pass |
| D09-14 | App release (root): nhập mã barcode và TVV:SP000004, thẻ SP có ảnh Azure, giỏ, thanh toán tiền mặt (HD...0003, tiền thừa 13.000), tồn trừ đúng (47, 49) | Pass |
| D09-15 | App thêm SP kèm ảnh từ thư viện: SP000006 Approved, ảnh lên Azure | Pass |
| D09-16 | Web: đăng nhập Staff qua form, đăng nhập root qua form | Chưa chạy (xem ghi chú) |
| D09-17 | flutter test integration_test | Không chạy (sẽ cài đè app release/xóa dữ liệu app đang đăng nhập) |
Ghi chú: web đăng nhập bằng token phiên của test_admin1 (do mật khẩu không được đưa vào lệnh trình duyệt). Quét QR bằng camera/ảnh chưa chạy trên prod, chỉ nhập mã.

## D-10 hồi quy production (2026-11-27)
| ID | Mô tả | Kết quả |
|---|---|---|
| D10-01 | App: tick Ghi nhớ, đăng nhập, đăng xuất: tên + mật khẩu tự điền, tick sẵn | Pass |
| D10-02 | App: bỏ tick, đăng nhập, đăng xuất: trống | Pass |
| D10-03 | App: force-stop mở lại vẫn giữ phiên | Pass |
| D10-04 | Web: tick, đăng xuất: tên tự điền, mật khẩu trống; bỏ tick: trống | Pass |
| D10-05 | Web: mật khẩu không có trong localStorage/sessionStorage/cookie | Pass |
| D10-06 | Header bảo mật đủ trên `/` | Pass |
| D10-07 | Trang sản phẩm: không lỗi CSP, ảnh SAS Azure hiển thị | Fail (BUG-050) |
| D10-08 | In tem QR: xem trước, nút In | Pass |
| D10-09 | Admin buộc đổi mật khẩu lần đầu qua web | Pass |

## GĐ11 Hạn sử dụng (T-1107; BR-74, 00 mục 10.6, chủ dự án đã chốt Q-22..Q-27)
Nền tảng: W = Web, A = App, API = curl, DB = psql. `$PSQL` = `psql postgresql://grocery:grocery_dev@localhost:5435/grocery`. SP thử đặt tên tiền tố `HSD-`. Ngày hiển thị `dd/MM/yyyy`; DB và API `yyyy-MM-dd`. Ngoài phạm vi (Q-27): cảnh báo sắp hết hạn, lọc/sắp xếp theo hạn, chặn bán hàng hết hạn, báo cáo; chỉ có ca kiểm "không có" (TC-HSD-30).

Câu psql dùng chung:
- Q1 hạn SP: `$PSQL -c "select id,code,name,expiry_date,approval_status,version,catalog_updated_at from products where name like 'HSD-%' order by id"`
- Q2 nhật ký đổi hạn: `$PSQL -c "select created_at,username,action,changes->'expiry_date' from audit_logs where action='catalog.product_update' and entity_id='<id>' order by id desc limit 3"`
- Q3 kiểu cột và ràng buộc: `$PSQL -c "select data_type,is_nullable from information_schema.columns where table_name='products' and column_name='expiry_date'"` (kỳ vọng `date`, YES); `$PSQL -c "select conname from pg_constraint where conname='ck_products_expiry_range'"`.

### Nhóm nghiệm thu HSD-AC1..AC12
| ID | Nền tảng | Tiêu chí | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|---|
| TC-HSD-01 | W, DB | HSD-AC1, UC10-18 | `admin2` W09 tạo SP, bỏ trống ô HSD, Lưu; Q1; mở lại form; xem W08 | `HSD-KhongHan` | DB `expiry_date` null; ô HSD trống chữ mờ "Không có hạn"; cột HSD W08 trống |
| TC-HSD-02 | A | HSD-AC1 | `nv1` quét/nhập mã SP `HSD-KhongHan`; mở A11, A11b | như trên | A07, A11, A11b không có dòng HSD |
| TC-HSD-03 | W, DB | HSD-AC2, UC10-19 | Tạo SP đặt HSD bằng lịch, rồi lặp bằng gõ tay; Q1 | `01/12/2026` | DB `2026-12-01`; mở lại W09 `01/12/2026`; W08 `01/12/2026`; không lệch ngày |
| TC-HSD-04 | A | HSD-AC2 | Quét SP của TC-HSD-03 (chế độ Tra giá và Bán hàng); xem A11, A11b | - | A07 "HSD: 01/12/2026"; A11 dòng phụ "HSD 01/12/2026"; A11b dòng "Hạn sử dụng" `01/12/2026` |
| TC-HSD-05 | A, DB | HSD-AC2, UC18-8 | `admin` trên A12 thêm SP, chọn HSD qua lịch tiếng Việt, Lưu | `31/12/2026` | DB `2026-12-31`; A07, A11, A11b, W08, W09 cùng `31/12/2026`; biên cuối năm không lệch |
| TC-HSD-06 | W, A, DB | HSD-AC3, UC11-7 | Sửa hạn SP có hạn sang ngày khác, Lưu; Q1, Q2; xem W08, W09, A07, A11, A11b | `01/12/2026` thành `15/01/2027` | Mọi nơi hiện ngày mới; audit `changes.expiry_date` = `{old:"2026-12-01",new:"2027-01-15"}`; `catalog_updated_at` đổi |
| TC-HSD-07 | W, DB | HSD-AC4, UC11-8 | W09 bấm nút x ở ô HSD, Lưu; Q1, Q2 | SP có hạn | DB null; hết hiển thị ở W08/W09; audit `{old:"yyyy-MM-dd",new:null}` |
| TC-HSD-08 | A, DB | HSD-AC4, UC18-9 | A12 sửa SP có hạn, bấm "Xóa hạn", Lưu; Q1, Q2 | SP có hạn | DB null; A07/A11/A11b không còn dòng HSD; audit như TC-HSD-07 |
| TC-HSD-09 | API, DB | HSD-AC5, UC11-9 | PUT `/api/products/{id}` đúng `version`, body không có khóa `expiryDate` (chỉ đổi tên); Q1 | SP có hạn | 200; `expiryDate` phản hồi và DB giữ nguyên; audit không có `changes.expiry_date` |
| TC-HSD-10 | API, DB | HSD-AC4 | PUT body có `"expiryDate": null` | SP có hạn | 200, DB null |
| TC-HSD-11 | W, API, DB | HSD-AC6, UC10-20 | Tạo SP với từng giá trị sai (W gõ tay; API gửi `expiryDate`) | `31/02/2026` (`2026-02-31`), `abc`, `1999-12-31`, `2100-01-01`, `2026-13-01`, `2026-2-1`, `""` | W: "Hạn sử dụng không hợp lệ" tại ô, không lưu; API 422 `errors.expiryDate`; DB không có SP mới |
| TC-HSD-12 | API, DB | UC11-10 | PUT hạn sai như TC-HSD-11 vào SP có hạn | SP hạn `2026-12-01` | 422 `errors.expiryDate`; DB giữ `2026-12-01`, `version` không tăng |
| TC-HSD-13 | API, DB | BR-74 biên | POST hạn đúng biên | `2000-01-01`, `2099-12-31`, `2028-02-29` | 201, DB lưu đúng ngày; Q3 có `ck_products_expiry_range` |
| TC-HSD-14 | W, DB | HSD-AC7, UC10-21, Q-22 | Tạo SP với hạn đã qua | `01/01/2020` | Lưu được, không cảnh báo/hộp xác nhận; hiển thị như ngày thường ở W08, W09 |
| TC-HSD-15 | A | HSD-AC7, Q-23 | Quét SP hạn đã qua: A07, A11, A11b; thêm vào giỏ, thanh toán | `01/01/2020` | Hiện "HSD: 01/01/2020" như ngày thường, không nhãn/màu "Đã hết hạn", vẫn bán được |
| TC-HSD-16 | A, DB | HSD-AC8, UC18-10 | `nv2` (cờ bật) A12 tạo SP kèm hạn; Q1 | `31/12/2026` | `approval_status` Pending, có hạn |
| TC-HSD-17 | A, DB | HSD-AC8, UC18-10 | `nv2` sửa hạn SP `Approved`; Q1 | SP Approved | Vẫn `Approved`, hạn mới lưu, không cần duyệt lại (BR-60) |
| TC-HSD-18 | A, API | HSD-AC8, UC18-11 | `nv1` (cờ tắt) xem A07/A11/A11b; PUT đổi hạn bằng token `nv1` | SP có hạn | Thấy hạn, không có nút sửa; PUT 403; DB không đổi |
| TC-HSD-19 | A, W, DB | HSD-AC9, UC18-12 | `admin2` đặt hạn cho SP X trên web; app `nv1` đồng bộ; tắt mạng (adb `svc wifi disable`, `svc data disable`); quét X. Sau đó xóa hạn trên web, đồng bộ, tắt mạng, quét lại | X hạn `20/06/2027` | A07 offline "HSD: 20/06/2027" đúng ngày; sau khi xóa hạn và đồng bộ không còn dòng HSD |
| TC-HSD-20 | A | BR-65 tương thích | Máy đã có danh mục offline cũ chưa có trường hạn (cập nhật lên bản GĐ11, giữ dữ liệu), tắt mạng, quét SP chưa đặt hạn | - | Không lỗi/crash; không có dòng HSD (thiếu trường = null) |
| TC-HSD-21 | API, DB | HSD-AC10 | Token cửa hàng A (`admin2`) PUT hạn vào id SP của cửa hàng B (`TH02`); Q1 trên SP B | `expiryDate` bất kỳ | 404; hạn SP B không đổi |
| TC-HSD-22 | W | HSD-AC11, UC10-22 | Tạo SP có hạn bằng "Lưu và thêm tiếp" | `01/12/2026` | Form mới mở, ô HSD trống |
| TC-HSD-23 | W | UC10-23, Q-24 | Tạo SP không barcode có hạn; xem trước và in tem W11 | SP không barcode có hạn | Tem không in HSD; tem giữ nguyên tên, giá `đ`, QR |
| TC-HSD-24 | W, A, DB | HSD-AC12, HSD-10 | Bán SP có hạn trên app (1 món, thanh toán); xem hóa đơn W14/W15, A13, sổ tồn; so với SP không hạn; `\d invoice_items` | SP có hạn | Hóa đơn không có hạn; tồn, sổ tồn, giá đúng như thường; `invoice_items` không có cột hạn |
| TC-HSD-25 | W | HSD-AC12 | Tạo hóa đơn từ web (nếu có) hoặc xem W14/W15 hóa đơn cũ sau migration | - | Hóa đơn cũ hiển thị như trước GĐ11, không lỗi |

### Nhóm bổ sung từ TCCN và rủi ro
| ID | Nền tảng | TCCN | Bước | Dữ liệu | Kết quả mong đợi |
|---|---|---|---|---|---|
| TC-HSD-26 | W, DB | UC11-11, Q-26 | Sửa SP có hạn cũ sang hạn lô mới, Lưu | `01/12/2026` thành `01/06/2027` | Hạn cũ bị ghi đè; DB chỉ 1 giá trị; không có UI nhiều hạn |
| TC-HSD-27 | W | UC11-10 | W09 sửa hạn thành ngày sai, Lưu | `31/02/2026` | "Hạn sử dụng không hợp lệ", API 422, DB không đổi |
| TC-HSD-28 | A | UC18-13 | A12 (thêm và sửa): ngày sai nếu có ô gõ; ngày chọn qua lịch | ngày sai / hợp lệ | Ngày sai: "Hạn sử dụng không hợp lệ", không lưu; ngày hợp lệ lưu đúng |
| TC-HSD-29 | A, DB | UC19-16, Q-25 | Quét mã lạ, form tạo nhanh: (a) bỏ trống HSD; (b) nhập `01/12/2026`; (c) bao bì "12/2026" nhập `31/12/2026` | mỗi lần một mã lạ mới | Ô "Hạn sử dụng" tùy chọn, thu gọn, mặc định trống, không bắt buộc; (a) null; (b) `2026-12-01`; (c) `2026-12-31`; không có kiểu nhập tháng/năm |
| TC-HSD-30 | W, A | Q-23, Q-27 | Rà W07, W08, W09, A07, A11, A11b với SP hạn đã qua và hạn gần | - | Không nhãn/màu "Đã hết hạn", không cảnh báo sắp hết hạn, không lọc/sắp xếp theo hạn, không báo cáo hạn |
| TC-HSD-31 | W | 00 mục 10.2 | Cột HSD W08 ở 1366, 1280, 1024 px | SP có hạn và không hạn | Hiện/ẩn cột theo quy tắc designer chốt, không vỡ bố cục, không cuộn ngang trang; trống khi không hạn |
| TC-HSD-32 | W, DB | 00 mục 10.5 | Đổi múi giờ trình duyệt (DevTools Sensors) sang UTC-8 rồi UTC+9, tạo SP hạn `01/12/2026`, mở lại; Q1 | `01/12/2026` | Luôn `2026-12-01`, không lùi/tiến 1 ngày |
| TC-HSD-33 | API | 04 mục 10.8 | GET danh sách, theo id, lookup, `/mine`; phản hồi POST/PUT/approve/attach barcode | SP có hạn và không hạn | Có khóa `expiryDate`: chuỗi `yyyy-MM-dd` hoặc null |
| TC-HSD-34 | API, DB | 00 mục 10.3 | Ghi mốc; đổi hạn SP; GET `/api/catalog/sync?since=<mốc>`; sau đó chỉ bán SP khác và sync lại | - | SP đổi hạn nằm trong `upserts` kèm `expiryDate` mới; bán hàng (đổi tồn) không đưa SP vào upserts |
| TC-HSD-35 | DB | 00 mục 10.3 | Q3; `select count(*) from products where expiry_date is not null` ngay sau migration, trước khi thử | - | Cột `date`, nullable, có `ck_products_expiry_range`; SP có sẵn đều null |
| TC-HSD-36 | API, DB | 00 mục 10.4 | PUT đổi hạn với `version` cũ | - | 409 `VERSION_CONFLICT`; DB không đổi |
| TC-HSD-37 | W, A | Hồi quy nhanh | Tạo SP không hạn, quét, thanh toán, in tem; xem console và request | - | Luồng cũ không đổi; không console error, không 4xx/5xx ngoài dự kiến |

Kết quả chạy T-1108 (2026-12-02, DEV: API 5080 bản mới, web ng serve 4200 Chrome 1280 và 1024, app emulator Pixel_7 bản debug applicationId .dev, DB qua docker exec grocery-db psql vì máy không có psql; bằng chứng docs/test-evidence/T1108-*):
- Pass: TC-HSD-03 (gõ tay và lịch, W), 05 (nv A12 lịch 31/12/2026 -> DB 2026-12-31), 06, 07 (audit {old,new}), 09, 10, 12, 13, 14, 15 (A11, A11b hiện như thường), 17 (API), 18 (API 403), 19 (A07 offline HSD 20/06/2027, xóa hạn rồi đồng bộ không còn dòng), 21, 22, 23, 24 (hóa đơn không có cột/khóa hạn; sync không đưa SP bán vào upserts), 25, 26, 30 (không nhãn hết hạn/lọc/sắp xếp), 33 (list, id, /mine, sync, POST, PUT có khóa expiryDate; lookup theo mã SP cần tham số khác, xem ghi chú), 34, 35 (104 SP cũ đều null; cột date YES; ck_products_expiry_range), 36, 01 (W: ô trống "Không có hạn"; W08 cột HSD trống), 02, 04 (A07 online chưa chụp riêng, A11 dòng "HSD dd/MM/yyyy", A11b "Hạn sử dụng: dd/MM/yyyy"), 37 (web: không console error, không 4xx/5xx; app quét và hóa đơn qua API).
- Fail: TC-HSD-11 (W), TC-HSD-27 (BUG-051: gõ tay ngày sai bị ô xóa im lặng, lưu thành không hạn, không có lỗi "Hạn sử dụng không hợp lệ"; phía API 422 đạt), TC-HSD-31 (BUG-052: 1024 px bảng cuộn ngang trong khung, thiếu dòng phụ "Danh mục · Đơn vị"; 1280 đạt).
- Không chạy / chưa đủ: TC-HSD-08 (A12 nút "Xóa hạn" chỉ có widget test expiry_test.dart 8/8 pass), 16 (nv2 tạo SP), 20 (offline cũ không có trường hạn), 28, 29 (form tạo nhanh), 32 (Chrome MCP không có đổi múi giờ; chỉ rà code dateToIso dùng thành phần ngày cục bộ), 12/18 giao diện nv1; app sau khi emulator treo và khởi động lại kẹt ở splash (xem docs/bugs.md T-1108).
- flutter test integration_test: không Pass (lần 1: 2 pass, 3 fail vì không thấy key manual_entry trên màn quét sau cài mới; lần 2 các tệp "Connection closed before test suite loaded"; nghi môi trường emulator/quyền camera, chưa xác định lỗi app).

Retest T-1108 (2026-12-02, sau sửa BUG-051, BUG-052; DEV, Chrome 1024/1280, emulator Pixel_7 app .dev; bằng chứng T1108-*-retest.png):
- Pass: TC-HSD-11 (W gõ 31/02/2026 tạo SP: lỗi tại ô, DB không có SP), 27 (W09 sửa SP id 118: lỗi, không lưu, DB 2026-12-31 version 1), 31 (1024: container 887/887 không cuộn ngang, nút Xóa trong khung, có dòng phụ "Danh mục · Đơn vị"; 1280: cột HSD hiện, nút không bị cắt, scroll dư 9 px), 08 (nv2 A12 bấm x rồi Lưu: DB null, audit {old:"2026-12-01",new:null}, version 2, vẫn Approved), 16 (nv2 tạo SP SP000115 hạn 2026-12-31: Pending), 28 (A12 lịch chế độ nhập: 31/02/2026 báo "Định dạng không hợp lệ." không đóng; 31/12/2026 lưu đúng), 29 ("Hạn sử dụng" trong "Thêm chi tiết", mặc định trống; (a) null, (b) 2026-12-01; (c) 31/12 đã chứng minh ở TC-HSD-05/16), 12 và 18 giao diện nv1 (A11/A11b thấy HSD, không có nút Sửa), 37 hồi quy (tạo SP web, quét TH01:SP000112 A07 "HSD: 31/12/2026", mã lạ -> form tạo nhanh -> lưu, in tem W11 không HSD, console không lỗi).
- Chỉ rà code (chưa chạy thật): TC-HSD-20 (models.dart, catalog_store.dart đọc `as String?`, thiếu trường là null), TC-HSD-32 (Chrome MCP không đổi múi giờ).
- Fail: không. Không chạy flutter test integration_test theo chỉ đạo.
