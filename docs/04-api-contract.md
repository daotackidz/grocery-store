# 04 - API Contract

Chủ sở hữu: backend-dev. Mỗi endpoint mới phải thêm vào mục 10 (method, path, quyền, request, response, mã lỗi).
Base URL local: `http://localhost:5080`. JSON camelCase. Đường dẫn nghiệp vụ có tiền tố `/api`.

## 1. Header

| Header | Chiều | Bắt buộc | Mô tả |
|---|---|---|---|
| `Authorization: Bearer <access_token>` | request | Mọi endpoint trừ mục "Công khai" | Access token JWT |
| `X-Client` | request | Có (trừ `/health`) | `Web` hoặc `App` (đúng giá trị `audit_logs.source`, phân biệt hoa thường). Dùng để ghi audit log nguồn thao tác. Thiếu/sai giá trị: 400, `code = INVALID_CLIENT` |
| `X-Correlation-Id` | request/response | Không (request), luôn có (response) | Client có thể gửi (tối đa 64 ký tự `[A-Za-z0-9-]`); thiếu hoặc không hợp lệ thì server sinh GUID mới. Server luôn trả lại trong response header và trong `traceId`/`correlationId` của ProblemDetails; ghi vào log và audit log |

Endpoint công khai: `GET /health`, `GET /api/auth/setup-status`, `POST /api/auth/setup`, `POST /api/auth/login`, `POST /api/auth/refresh`, `POST /api/auth/forgot-password`, `POST /api/auth/reset-password`.

## 2. Xác thực

- Access token: JWT ký HS256, sống ngắn (mặc định 15 phút, cấu hình `Jwt:AccessMinutes`; khóa `Jwt:Key` >= 32 ký tự). Claim: `sub` (user id), `role` (`SuperAdmin`/`Admin`/`Staff`), `username`, `store_id` (cửa hàng đang chọn; vắng khi chưa chọn cửa hàng), `ver` (= `users.token_version`), `jti`.
- Mỗi request có token, server kiểm tra DB: `ver` khớp và tài khoản không `Locked` (sai: 401 `TOKEN_VERSION_MISMATCH`); `store_id` phải thuộc người dùng (`user_stores` hoặc `users.store_id`) và tồn tại (sai: 403 `CROSS_STORE_ACCESS`, ghi audit nhóm Security); Staff của cửa hàng ngưng hoạt động: 403 `STORE_INACTIVE`.
- `X-Client` bắt buộc cho mọi đường dẫn `/api/*`; ngoài `/api` (`/health`, `/scalar`, `/openapi`) không kiểm tra. Thiếu/sai `X-Client` thì 400 và không có dòng audit (chưa biết nguồn).
- Refresh token: chuỗi ngẫu nhiên, sống 30 ngày (BR-39), DB chỉ lưu SHA-256. Xoay vòng: mỗi lần `refresh` cấp cặp token mới, token cũ bị thu hồi; dùng lại token cũ bị từ chối (401 `REFRESH_TOKEN_INVALID`).
- `ver` lệch `users.token_version` (khóa tài khoản, đổi mật khẩu, chuyển cửa hàng, gỡ gán) thì 401 `TOKEN_VERSION_MISMATCH`; client xóa phiên và về màn đăng nhập.
- Token chưa chọn cửa hàng (Admin nhiều cửa hàng) chỉ gọi được endpoint chọn cửa hàng/đăng xuất; gọi API nghiệp vụ trả 403 `STORE_NOT_SELECTED`.
- Không nhận `store_id` từ client cho dữ liệu nghiệp vụ; luôn lấy từ claim (BR-42).

## 3. Định dạng lỗi

Mọi lỗi trả `application/problem+json` (RFC 9457), thông báo tiếng Việt:

```json
{
  "type": "https://httpstatuses.io/422",
  "title": "Dữ liệu không hợp lệ",
  "status": 422,
  "detail": "Một hoặc nhiều trường không hợp lệ.",
  "instance": "/api/products",
  "code": "VALIDATION_FAILED",
  "traceId": "00-abc...",
  "correlationId": "3f2b...",
  "errors": { "name": ["Tên sản phẩm không được để trống."] }
}
```

- `code`: mã lỗi ổn định (mục 4), client dựa vào `code` để xử lý, không dựa vào `detail`.
- `errors`: chỉ có khi `VALIDATION_FAILED`; khóa là tên trường camelCase.
- Không bao giờ lộ stack trace/chi tiết nội bộ; lỗi không lường trước trả 500 `INTERNAL`, `detail` = "Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau." và ghi log kèm correlation id.

## 4. Danh sách mã lỗi

| HTTP | code | Khi nào | Thông báo mặc định |
|---|---|---|---|
| 400 | `BAD_REQUEST` | Body/tham số sai cú pháp (JSON hỏng, sai kiểu) | Yêu cầu không hợp lệ. |
| 400 | `INVALID_CLIENT` | Thiếu/sai `X-Client` | Thiếu hoặc sai thông tin ứng dụng gọi. |
| 401 | `UNAUTHENTICATED` | Thiếu/hết hạn/sai chữ ký access token | Vui lòng đăng nhập. |
| 401 | `TOKEN_VERSION_MISMATCH` | `ver` lệch token_version, hoặc tài khoản bị khóa | Phiên đăng nhập không còn hiệu lực. |
| 401 | `REFRESH_TOKEN_INVALID` | Refresh token sai, hết hạn, đã thu hồi/đã dùng | Phiên đăng nhập đã hết hạn. |
| 401 | `AUTH_INVALID` | Sai tên đăng nhập/mật khẩu (không phân biệt tên lạ) | Tên đăng nhập hoặc mật khẩu không đúng. |
| 403 | `FORBIDDEN` | Sai vai trò/thiếu quyền (vd. Staff gọi API Admin) | Bạn không có quyền thực hiện thao tác này. |
| 403 | `CROSS_STORE_ACCESS` | Token/cửa hàng không được gán cho người dùng, hoặc cố truy cập cửa hàng khác | Bạn không có quyền truy cập cửa hàng này. |
| 403 | `STORE_NOT_SELECTED` | Admin chưa chọn cửa hàng mà gọi API nghiệp vụ | Vui lòng chọn cửa hàng trước. |
| 403 | `STORE_INACTIVE` | Staff đăng nhập/gọi API khi cửa hàng ngưng hoạt động (BR-44); Admin/SuperAdmin chỉ xem được: mọi POST/PUT/PATCH/DELETE trên cửa hàng ngưng (trừ `/api/auth/**`, `/api/account/**`, `/api/admin/**`) cũng trả mã này, không ghi DB | Cửa hàng đã ngưng hoạt động. |
| 403 | `ACCOUNT_LOCKED` | Tài khoản bị khóa / khóa tạm do sai mật khẩu nhiều lần | Tài khoản đang bị khóa. |
| 403 | `PASSWORD_CHANGE_REQUIRED` | `mustChangePassword = true`: mọi API ngoài `POST /api/account/change-password`, `POST /api/auth/logout`, `POST /api/auth/refresh`, `GET /api/me` đều bị chặn cho đến khi đổi mật khẩu | Bạn phải đổi mật khẩu trước khi tiếp tục. |
| 404 | `NOT_FOUND` | Không có bản ghi, hoặc bản ghi thuộc cửa hàng khác (không phân biệt, tránh lộ tồn tại) | Không tìm thấy dữ liệu. |
| 405 | `METHOD_NOT_ALLOWED` | Sai HTTP method cho đường dẫn có tồn tại | Phương thức không được hỗ trợ. |
| 409 | `CONFLICT` | Trùng dữ liệu duy nhất (barcode, tên danh mục...) hoặc xung đột trạng thái | Dữ liệu bị trùng hoặc xung đột. |
| 409 | `USERNAME_DUPLICATED` | Tên đăng nhập đã tồn tại (không phân biệt hoa/thường, toàn hệ thống) | Tên đăng nhập đã tồn tại. |
| 409 | `EMAIL_DUPLICATED` | Email Admin/SuperAdmin đã được dùng (không phân biệt hoa/thường) | Email đã được dùng bởi tài khoản khác. |
| 409 | `STORE_CODE_DUPLICATED` | `storeCode` đã tồn tại | Mã cửa hàng đã tồn tại. |
| 409 | `LAST_ADMIN` | Gỡ gán hoặc khóa Admin hoạt động cuối của một cửa hàng (BR-40) | Cửa hàng phải còn ít nhất một quản trị viên hoạt động. |
| 409 | `VERSION_CONFLICT` | PUT sản phẩm với `version` đã cũ (hoặc 2 PUT song song) | Dữ liệu đã thay đổi, vui lòng tải lại. |
| 409 | `BARCODE_DUPLICATED` | Barcode trùng sản phẩm chưa xóa trong cửa hàng (BR-07); `detail` nêu tên sản phẩm | Mã vạch đã được dùng cho sản phẩm khác. |
| 409 | `PRODUCT_HAS_BARCODE` | POST /api/products/{id}/barcode trên sản phẩm đã có barcode (BR-05a) | Sản phẩm đã có mã vạch, sửa trong Sửa sản phẩm. |
| 409 | `NAME_DUPLICATED` | Tên danh mục/đơn vị trùng (không phân biệt hoa/thường) trong cửa hàng | Tên đã tồn tại trong cửa hàng. |
| 409 | `IN_USE` | Xóa danh mục/đơn vị còn sản phẩm đang dùng; `detail` nêu số lượng | Còn N sản phẩm đang dùng. |
| 409 | `LAST_SUPERADMIN` | Khóa hoặc hạ quyền SuperAdmin hoạt động cuối (BR-46) | Hệ thống phải còn ít nhất một SuperAdmin hoạt động. |
| 409 | `INVOICE_ALREADY_CANCELLED` | POST /api/invoices/{id}/cancel trên hóa đơn đã hủy (kể cả 2 yêu cầu song song: chỉ 1 thành công) | Hóa đơn này đã được hủy trước đó. |
| 409 | `SCALE_CODE_DUPLICATED` | `scaleCode` trùng sản phẩm chưa xóa/chưa bị từ chối khác của cửa hàng (BR-56); `detail` = "Mã hàng cân đã dùng cho sản phẩm X" | Mã hàng cân đã được dùng cho sản phẩm khác. |
| 409 | `SCALE_CONFIG_CHANGED` | POST /api/invoices có dòng `scaleBarcode` nhưng cửa hàng đã tắt mã cân hoặc đổi tiền tố từ lúc quét (Q-16): app báo quét lại | Cấu hình mã cân đã thay đổi, vui lòng quét lại tem. |
| 422 | `SCALE_INVALID` | Tem cân 13 số đúng tiền tố nhưng sai chữ số kiểm tra (lookup, hóa đơn) | Mã cân không hợp lệ |
| 422 | `SCALE_ZERO_PRICE` | Tem cân có giá trị 0 (BR-55) | Tem cân có giá 0 |
| 404/422 | `SCALE_PRODUCT_NOT_FOUND` | Không có sản phẩm hàng cân (chưa xóa, không Rejected) mang mã đó trong cửa hàng: lookup trả 404, POST /api/invoices trả 422; `detail` = "Không tìm thấy hàng cân mã NNNNN" | Không tìm thấy hàng cân. |
| 422 | `VALIDATION_FAILED` | FluentValidation không đạt | Dữ liệu không hợp lệ. |
| 422 | `LABEL_OTHER_STORE` | Tem QR thuộc cửa hàng khác (`errors.storeCode[0]` = mã cửa hàng của tem) | Tem này thuộc cửa hàng khác. |
| 422 | `LABEL_HAS_BARCODE` | POST /api/labels có sản phẩm đang có `barcode` (BR-06a); `errors.productId`, `errors.code` liệt kê sản phẩm bị chặn | Sản phẩm đã có mã vạch, không cần in tem |
| 409 | `PRICE_CHANGED` | POST /api/invoices có giá client khác giá hiện tại (`details.priceChanges`) | Giá một số sản phẩm đã thay đổi, vui lòng xác nhận giá mới. |
| 422 | `PRODUCT_NOT_APPROVED` | POST /api/labels có sản phẩm `Pending` (BR-06c); `errors.productId`, `errors.code` liệt kê sản phẩm bị chặn | Sản phẩm chưa được duyệt |
| 422 | `PRODUCT_UNAVAILABLE` | Hóa đơn có sản phẩm không tồn tại, đã xóa hoặc của cửa hàng khác (`errors.productId`) | Có sản phẩm không tồn tại hoặc đã bị xóa. |
| 422 | `RESET_TOKEN_INVALID` | Liên kết đặt lại mật khẩu sai, đã dùng hoặc quá 30 phút | Liên kết đặt lại mật khẩu không hợp lệ, đã được sử dụng hoặc đã hết hạn. |
| 503 | `IMAGE_STORAGE_UNAVAILABLE` | PUT ảnh sản phẩm: kho ảnh (Azure Blob) lỗi hoặc không kết nối được; sản phẩm không đổi, không để blob mồ côi (T-805) | Chưa tải được ảnh, vui lòng thử lại. |
| 500 | `INTERNAL` | Lỗi không lường trước | Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau. |

Mã lỗi nghiệp vụ riêng từng endpoint (vd. `BARCODE_DUPLICATED`) bổ sung ở mục 10 khi viết endpoint, dùng HTTP 409/422 và phải thêm vào bảng trên.

## 5. Quy ước 401 / 403 / 404 / 405

- 401: chưa xác thực hoặc phiên không còn hiệu lực; client thử `refresh` một lần, thất bại thì về màn đăng nhập. Kèm header `WWW-Authenticate: Bearer`.
- 403: đã xác thực nhưng không đủ quyền: sai vai trò, cờ quyền Staff tắt, hoặc cửa hàng không thuộc người dùng (`CROSS_STORE_ACCESS`). Staff gọi API Admin là 403 chứ không 404.
- 404: id không tồn tại hoặc thuộc cửa hàng khác trong cùng token (global filter theo `store_id` nên không phân biệt). Bản ghi đã xóa mềm cũng 404.
- 405: đường dẫn có nhưng sai method; response có header `Allow`. Đường dẫn không tồn tại là 404 `NOT_FOUND`.
- Endpoint đóng sau khi hệ thống đã có tài khoản (`POST /api/auth/setup`, BR-37) trả 403 `FORBIDDEN`.

## 6. Phân trang, lọc, sắp xếp

- Query: `page` (từ 1, mặc định 1), `pageSize` (mặc định 20, tối đa 100; vượt thì 422), `sort` (vd. `name`, `-createdAt`; chỉ nhận các trường endpoint cho phép).
- Response danh sách:

```json
{ "items": [ ... ], "page": 1, "pageSize": 20, "totalItems": 135, "totalPages": 7 }
```

- Danh sách luôn sắp xếp ổn định (thêm `id` làm khóa phụ). Danh sách nhỏ không phân trang (danh mục, đơn vị tính) trả mảng trong `items`, nêu rõ ở endpoint.

## 7. Tiền và thời gian

- Tiền VND: số thập phân trong JSON (number), lưu `numeric(18,2)`, không gửi chuỗi đã định dạng; client tự hiển thị `1.234.000 đ`.
- Thời gian: ISO 8601 UTC có hậu tố `Z` (vd. `2026-11-23T03:15:00Z`); lưu `timestamptz`. Client đổi sang giờ Việt Nam (UTC+7) khi hiển thị.
- Ngày kinh doanh (`businessDate`) và tham số lọc theo ngày: `yyyy-MM-dd`, tính theo giờ Việt Nam.

## 8. Chung

- Content-Type request/response: `application/json; charset=utf-8`.
- Idempotency (tạo hóa đơn): header/trường `clientRequestId` (GUID) theo thiết kế DB; chi tiết ở endpoint.
- Swagger/Scalar: `/scalar`, OpenAPI JSON do ASP.NET Core sinh.

## 9. Mục lục quyền

`Public` = không cần token; `Auth` = mọi người dùng đã đăng nhập; `Admin` = Admin + SuperAdmin; `SuperAdmin`; `Staff*` = Staff theo cờ quyền (ghi rõ ở endpoint).

## 10. Endpoint

### 10.1 Health

#### GET /health
- Quyền: Public. Không cần `X-Client`.
- Request: không có.
- Response 200: `{ "status": "ok" }`.
- Lỗi: 405 `METHOD_NOT_ALLOWED` nếu dùng method khác.

### 10.2 Xác thực (UC-01..03)

Cấu trúc `AuthResponse` dùng chung cho setup, login, refresh, select-store:
```json
{ "accessToken": "...", "refreshToken": "...", "expiresIn": 900, "requiresStoreSelection": false,
  "user": { "id": 1, "username": "root", "fullName": "...", "email": "...", "role": "SuperAdmin", "canManageProducts": false, "mustChangePassword": false },
  "store": { "id": 1, "storeCode": "TH01", "name": "...", "color": "#D97757", "isActive": true } }
```
`store` = null và `requiresStoreSelection` = true khi Admin/SuperAdmin thuộc từ 2 cửa hàng trở lên (hoặc chưa được gán): token chưa có claim `store_id`, client gọi `GET /api/me` rồi `POST /api/auth/select-store`.

#### GET /api/auth/setup-status
- Quyền: Public. Response 200: `{ "needsSetup": true }` (true khi chưa có tài khoản nào).

#### POST /api/auth/setup
- Quyền: Public, chỉ khi chưa có tài khoản (BR-37). Tạo SuperAdmin + cửa hàng đầu tiên (được gán), đăng nhập luôn. Xếp hàng bằng khóa tư vấn: nhiều request song song chỉ 1 thành công.
- Request: `{ storeName, storeCode, fullName, username, email, password, confirmPassword }`. `storeCode` 2-10 ký tự `A-Z0-9`; mật khẩu >= 8 ký tự, có chữ và số (BR-38); email hợp lệ.
- Response 200: `AuthResponse` (đã chọn cửa hàng vừa tạo). Audit: `auth.setup` (Auth).
- Lỗi: 422 `VALIDATION_FAILED` (`errors` theo từng trường); 403 `FORBIDDEN` khi hệ thống đã có tài khoản.

#### POST /api/auth/login
- Quyền: Public. Request: `{ username, password }` (tên đăng nhập không phân biệt hoa/thường).
- Response 200: `AuthResponse`. Staff vào thẳng cửa hàng của mình; Admin/SuperAdmin thuộc đúng 1 cửa hàng vào thẳng, nhiều hơn thì `requiresStoreSelection = true`. Audit: `auth.login` (Auth), thất bại cũng ghi (tên gõ, không ghi mật khẩu).
- Lỗi: 422 thiếu trường; 401 `AUTH_INVALID` (sai mật khẩu hoặc tên lạ, cùng thông báo); 5 lần sai liên tiếp thì khóa tạm 15 phút, từ lần sau trả 403 `ACCOUNT_LOCKED` "Tài khoản bị khóa tạm thời 15 phút..." dù mật khẩu đúng; tài khoản `Locked`: 403 `ACCOUNT_LOCKED` "Tài khoản đã bị khóa, liên hệ chủ cửa hàng."; Staff với `X-Client: Web`: 403 `FORBIDDEN` "Tài khoản không có quyền truy cập web quản trị."; Staff của cửa hàng ngưng: 403 `STORE_INACTIVE`.

#### POST /api/auth/refresh
- Quyền: Public. Request: `{ refreshToken }`. Xoay vòng: token cũ bị thu hồi nguyên tử (hai request cùng token chỉ một thắng), cấp cặp mới giữ nguyên cửa hàng.
- Response 200: `AuthResponse`. Không ghi audit khi thành công.
- Lỗi: 401 `REFRESH_TOKEN_INVALID` (sai, hết hạn, đã thu hồi/đã dùng, tài khoản khóa, cửa hàng không còn được gán); 422 thiếu `refreshToken`.

#### POST /api/auth/logout
- Quyền: Auth (không cần chọn cửa hàng). Request: `{ refreshToken }`. Thu hồi refresh token của chính người dùng (token không tồn tại vẫn 204).
- Response 204. Audit: `auth.logout` (Auth). Lỗi: 401, 422.

### 10.3 Cửa hàng đang chọn (UC-24, BR-41..44)

#### GET /api/me
- Quyền: Auth (không cần chọn cửa hàng).
- Response 200: `{ "user": {...như AuthResponse.user}, "currentStoreId": 1|null, "lastStoreId": 2|null, "stores": [ { id, storeCode, name, color, isActive } ] }`. `stores`: Admin/SuperAdmin = các cửa hàng được gán (kể cả ngưng hoạt động, `isActive=false`), Staff = cửa hàng của mình. `lastStoreId` để đánh dấu sẵn ở màn chọn.
- Lỗi: 401, 403 `CROSS_STORE_ACCESS` (token mang cửa hàng chưa được gán) / `STORE_INACTIVE`.

#### POST /api/auth/select-store
- Quyền: Auth (không cần chọn cửa hàng). Request: `{ storeId, refreshToken? }`; có `refreshToken` thì token đó bị thu hồi (thay bằng token mới của cửa hàng mới). Token cũ của cửa hàng trước vẫn dùng được đến khi hết hạn (UC24-6).
- Response 200: `AuthResponse` với claim `store_id` mới; cập nhật `users.last_store_id`. Audit: `auth.select_store` (Auth).
- Lỗi: 403 `CROSS_STORE_ACCESS` khi cửa hàng chưa được gán hoặc không tồn tại (không phân biệt; ghi audit nhóm Security); 403 `STORE_INACTIVE` với Staff; Admin chọn được cửa hàng ngưng (chỉ xem, UC24-5). 422 `storeId` thiếu.

### 10.4 Mật khẩu (UC-04, 05)

#### POST /api/account/change-password
- Quyền: Auth. Request: `{ currentPassword, newPassword, confirmPassword }`. Mật khẩu mới theo BR-38, khác mật khẩu cũ.
- Tác dụng: đổi mật khẩu, `mustChangePassword = false`, tăng `token_version` và thu hồi mọi refresh token (các thiết bị khác bị 401). **Có trả token mới** cho phiên hiện tại: response 200 là `AuthResponse` (cùng cửa hàng đang chọn); client phải thay token cũ bằng token mới (token cũ đã 401). Audit: `account.change_password` (Account).
- Lỗi: 401; 422 `VALIDATION_FAILED` (`currentPassword` sai: dùng 422 chứ không 401 để client không bị đăng xuất nhầm; `newPassword` yếu/trùng mật khẩu cũ; `confirmPassword` lệch).

#### POST /api/auth/forgot-password
- Quyền: Public. Request: `{ email }`. Response 200 luôn cùng nội dung `{ "message": "Nếu email tồn tại trong hệ thống, liên kết đặt lại mật khẩu đã được gửi." }` dù email có tồn tại hay không.
- Chỉ Admin/SuperAdmin đang hoạt động có email khớp (không phân biệt hoa/thường) mới có token. Token sống 30 phút, dùng một lần, yêu cầu mới vô hiệu liên kết cũ. Email giả: ghi log `[EMAIL GIẢ]` kèm liên kết `{App:WebBaseUrl}/dat-lai-mat-khau?token=<token>` (mặc định `http://localhost:4200`). Audit: `auth.forgot_password` (Auth).
- Lỗi: 422 email trống/sai định dạng.

#### POST /api/auth/reset-password
- Quyền: Public. Request: `{ token, newPassword, confirmPassword }`. Dùng token nguyên tử (hai request song song chỉ một thắng), đặt mật khẩu, tăng `token_version`, thu hồi mọi refresh token, xóa khóa tạm đăng nhập. Không tự đăng nhập; client chuyển về màn đăng nhập. Response 200 `{ "message": "..." }`. Audit: `auth.reset_password` (Auth).
- Lỗi: 422 `RESET_TOKEN_INVALID` (sai, đã dùng, quá 30 phút); 422 `VALIDATION_FAILED` (mật khẩu yếu/lệch; token chưa bị tiêu thụ trong trường hợp này).

### 10.5 Cửa hàng và Admin (UC-25, chỉ SuperAdmin)

Quyền cả mục: `SuperAdmin` (Admin/Staff: 403 `FORBIDDEN`), không cần chọn cửa hàng. Audit nhóm `Store`.
`StoreAdmin` = `{ id, storeCode, name, address, phone, color, isActive, adminCount, createdAt }`. `color` thuộc 6 màu `#D97757 #6A9BCC #788C5D #C46686 #2E9191 #6B4D9E` (không phân biệt hoa/thường khi gửi, lưu in hoa).

- `GET /api/admin/stores`: `{ "items": [StoreAdmin] }` tất cả cửa hàng (kể cả ngưng), sắp theo tên; không phân trang.
- `POST /api/admin/stores`: `{ storeCode, name, address?, phone?, color? }` -> 201 `StoreAdmin` (`color` mặc định `#D97757`, chưa có Admin). Lỗi: 422 (`storeCode` phải `^[A-Z0-9]{2,10}$`, tên bắt buộc <= 200, màu ngoài 6 màu), 409 `STORE_CODE_DUPLICATED`. Audit `store.create`.
- `PUT /api/admin/stores/{id}`: `{ name, address?, phone?, color?, storeCode? }` -> 200 `StoreAdmin`. `storeCode` nếu gửi phải trùng giá trị hiện tại, khác thì 422 (`errors.storeCode`). Lỗi: 404, 422. Audit `store.update` (có diff).
- `POST /api/admin/stores/{id}/deactivate` / `activate`: không body -> 200 `StoreAdmin`; đã ở trạng thái đó thì 409 `CONFLICT`; 404. Staff của cửa hàng ngưng bị 403 `STORE_INACTIVE` ở request kế tiếp (BR-44). Audit `store.deactivate`/`store.activate`.
- `GET /api/admin/stores/{id}/admins`: `{ "items": [ { userId, username, fullName, email, role, status, assignedAt } ], "activeSuperAdminCount": 1 }`; `activeSuperAdminCount` đếm toàn hệ thống (SuperAdmin `Active`, không chỉ trong cửa hàng) để client vô hiệu nút Khóa/Hạ quyền SuperAdmin duy nhất; 404.
- `POST /api/admin/stores/{id}/admins` -> 201 `{ userId, username, fullName, email, role, status, assignedAt }`. Hai dạng body:
  - Gán Admin có sẵn: `{ "username": "admin2" }` (không phân biệt hoa/thường; phải là Admin/SuperAdmin). Lỗi: 422 `errors.username` nếu không tìm thấy hoặc là Staff; 409 `CONFLICT` nếu đã thuộc cửa hàng.
  - Tạo mới: `{ username, fullName, email, password, role }` với `role` = `Admin` | `SuperAdmin`; tài khoản mới `mustChangePassword = true`. Lỗi: 422, 409 `USERNAME_DUPLICATED`, 409 `EMAIL_DUPLICATED`.
  - Dạng được nhận biết bằng việc có gửi `fullName`/`email`/`password`/`role` hay không. 404 nếu cửa hàng không tồn tại. Audit `store.admin_assign`.
- `DELETE /api/admin/stores/{id}/admins/{userId}` -> 204. Gỡ gán; tăng `token_version` của Admin bị gỡ (mọi access token đang dùng bị 401), thu hồi refresh token của cửa hàng đó. Xếp hàng theo khóa dòng cửa hàng: nếu sau khi gỡ không còn Admin `Active` nào thì 409 `LAST_ADMIN` (2 request gỡ song song 2 Admin cuối chỉ 1 thành công). 404 nếu không có gán. Audit `store.admin_remove`.

#### Tài khoản Admin/SuperAdmin: `/api/admin/users/{id}`

Khóa/mở khóa và đổi vai trò Admin/SuperAdmin (T-219, UC-25, BR-40, BR-46). Quyền: `SuperAdmin`, không cần chọn cửa hàng. Audit `admin_user.lock` / `admin_user.unlock` / `admin_user.change_role` (nhóm Store). `AdminAccount` = `{ id, username, fullName, email, role, status }`. Đích là Staff hoặc không tồn tại: 404.

- `POST /api/admin/users/{id}/lock` -> 200 `AdminAccount`. Tăng `token_version` (access token cũ 401), thu hồi mọi refresh token; đăng nhập báo 403 `ACCOUNT_LOCKED`. Lỗi: 409 `CONFLICT` (đã khóa), 409 `LAST_SUPERADMIN` (SuperAdmin hoạt động cuối), 409 `LAST_ADMIN` (là Admin hoạt động cuối của bất kỳ cửa hàng nào được gán; SuperAdmin được gán vào cửa hàng cũng tính là Admin).
- `POST /api/admin/users/{id}/unlock` -> 200 `AdminAccount` (xóa khóa tạm đăng nhập). 409 `CONFLICT` nếu không bị khóa.
- `PUT /api/admin/users/{id}/role`: `{ "role": "Admin" | "SuperAdmin" }` -> 200 `AdminAccount`; tăng `token_version`. Lỗi: 422 vai trò khác; 409 `CONFLICT` (không đổi), 409 `LAST_SUPERADMIN` (hạ quyền SuperAdmin hoạt động cuối).
- Đồng thời: các request xếp hàng bằng `pg_advisory_xact_lock(1)` và khóa dòng các cửa hàng của đích; request sau đếm lại. Hai request khóa song song 2 SuperAdmin cuối chỉ 1 thành công (request kia 409, hoặc 401 nếu người gọi vừa bị khóa).

### 10.6 Nhân viên của cửa hàng đang chọn (UC-06, 07, 26)

Quyền cả mục: Admin/SuperAdmin có cửa hàng đang chọn (Staff: 403 `FORBIDDEN`; chưa chọn: 403 `STORE_NOT_SELECTED`). Audit nhóm `Staff`.
`Staff` = `{ id, username, fullName, status: "Active"|"Locked", canManageProducts, mustChangePassword, createdAt }`. Staff thuộc cửa hàng khác: 404 (audit ghi `CROSS_STORE_ACCESS`).

- `GET /api/staff?q&status&page&pageSize`: `{ items, page, pageSize, totalItems, totalPages }`; `q` tìm theo tên đăng nhập/họ tên, `status` = `Active`|`Locked`; sắp theo họ tên, id; `pageSize` tối đa 100 (vượt: 422).
- `POST /api/staff`: `{ fullName, username, password, canManageProducts }` -> 201 `Staff` (thuộc cửa hàng đang chọn, `mustChangePassword = true`). Lỗi: 422, 409 `USERNAME_DUPLICATED`. Audit `staff.create`.
- `PUT /api/staff/{id}`: `{ fullName, canManageProducts }` -> 200 (tên đăng nhập không đổi). Audit `staff.update` (có diff).
- `POST /api/staff/{id}/lock` / `unlock` -> 200 `Staff`. Khóa: `Locked`, tăng `token_version`, thu hồi refresh token (access token cũ 401); đăng nhập báo 403 `ACCOUNT_LOCKED`. Đã ở trạng thái đó: 409 `CONFLICT`. Audit `staff.lock`/`staff.unlock`.
- `POST /api/staff/{id}/reset-password`: `{ password }` (BR-38) -> 200 `Staff`. Đặt `mustChangePassword = true`, tăng `token_version`, thu hồi refresh token. Audit `staff.reset_password` (không ghi mật khẩu).
- `POST /api/staff/{id}/transfer`: `{ targetStoreId }` -> 200 `Staff` (đã ở cửa hàng mới). Admin phải được gán cả cửa hàng đích (không thì 403 `CROSS_STORE_ACCESS`, kể cả cửa hàng không tồn tại); đích trùng cửa hàng hiện tại hoặc đang ngưng: 422 (`errors.targetStoreId`). Tác dụng: đổi `store_id`, `canManageProducts = false`, tăng `token_version`, thu hồi refresh token, ghi `staff_transfers`. Audit `staff.transfer`.
- Bắt đổi mật khẩu lần đầu: `user.mustChangePassword = true` trong `AuthResponse`/`GET /api/me`; client buộc chuyển tới màn đổi mật khẩu. Server chặn: khi cờ còn bật, mọi API trừ `change-password`, `logout`, `refresh`, `GET /api/me` trả 403 `PASSWORD_CHANGE_REQUIRED`.

### 10.7 Danh mục và đơn vị tính (UC-08, 09; T-301)

Quyền cả mục: cần cửa hàng đang chọn (`STORE_NOT_SELECTED`). GET: mọi vai trò. POST/PUT: Admin/SuperAdmin hoặc Staff có `canManageProducts` bật (cờ tắt: 403 `FORBIDDEN`). DELETE: chỉ Admin/SuperAdmin (Staff: 403). Cửa hàng ngưng: ghi bị 403 `STORE_INACTIVE`. Audit nhóm `Catalog`: `catalog.category_create|update|delete`, `catalog.unit_create|update|delete` (update có `changes`).
Tên: bắt buộc, cắt khoảng trắng, danh mục <= 100 ký tự (ghi chú <= 300), đơn vị <= 30; trùng tên chưa xóa trong cùng cửa hàng (không phân biệt hoa/thường) -> 409 `NAME_DUPLICATED`; cửa hàng khác trùng tên được. Id của cửa hàng khác hoặc đã xóa mềm: 404.

- `GET /api/categories` -> `{ "items": [ { id, name, note, productCount } ] }` sắp theo tên, không phân trang; `productCount` = số sản phẩm chưa xóa đang dùng.
- `POST /api/categories` `{ name, note? }` -> 201 như một phần tử `items`. 422 tên rỗng/quá dài; 409 `NAME_DUPLICATED`.
- `PUT /api/categories/{id}` `{ name, note? }` -> 200. 404, 422, 409.
- `DELETE /api/categories/{id}` -> 204 (xóa mềm: `deleted_at`, `deleted_by`). Còn sản phẩm chưa xóa đang dùng: 409 `IN_USE`, `detail` = "Còn N sản phẩm đang dùng danh mục này." Xóa xong thì tên được dùng lại.
- `GET|POST|PUT|DELETE /api/units`: như trên nhưng không có `note`; `detail` của `IN_USE` = "Còn N sản phẩm đang dùng đơn vị tính này."
- Đồng thời: hai POST cùng tên song song chỉ 1 thành công (409 cho request còn lại, chốt bởi unique index một phần).

### 10.8 Sản phẩm (UC-10, 18, 19; T-302)

Quyền cả mục: cần cửa hàng đang chọn. GET: mọi vai trò. POST: Admin/SuperAdmin hoặc Staff có `canManageProducts` bật (tắt: 403 `FORBIDDEN`). Cửa hàng ngưng: ghi bị 403 `STORE_INACTIVE`.
`Product` = `{ id, code, barcode, name, categoryId, categoryName, unitId, unitName, salePrice, stockQty, trackStock, version, createdAt, updatedAt, approvalStatus, expiryDate }` (`expiryDate`: chuỗi ngày thuần `yyyy-MM-dd` hoặc null = không có hạn, T-1104, BR-74; có ở danh sách, theo id, lookup, `/mine`, phản hồi POST/PUT/approve/attach barcode; không qua UTC/múi giờ; client cũ bỏ qua được) (`approvalStatus`: `Approved` | `Pending` | `Rejected`; API chỉ trả sản phẩm `is_live` nên thực tế `Approved`/`Pending`) và thêm `costPrice` (number|null) CHỈ khi người gọi là Admin/SuperAdmin; với Staff không có khóa `costPrice` trong JSON (BR-14).

- `GET /api/products?search&categoryId&stock&sort&page&pageSize` -> `{ items: [Product], page, pageSize, totalItems, totalPages }`. `stock`: `all` (mặc định) | `low` (đang theo dõi tồn và `stockQty <= 5`, gồm cả hết hàng) | `out` (đang theo dõi tồn và `stockQty <= 0`). `sort`: `name` (mặc định), `-name`, `code`, `-code`, `salePrice`, `-salePrice`, `stockQty`, `-stockQty`; khóa phụ luôn là `id`. `pageSize` tối đa 100. `search`: tìm chứa chuỗi trong tên không dấu và không phân biệt hoa/thường, `code`, `barcode` (UC-14). Chỉ sản phẩm chưa xóa của cửa hàng đang chọn. Lỗi: 422 (`stock`, `sort`, `page`, `pageSize`).
- `GET /api/products/{id}` -> `Product`. 404 nếu không có, đã xóa, hoặc của cửa hàng khác (audit ghi `CROSS_STORE_ACCESS`).
- `POST /api/products` `{ name, categoryId, unitId, salePrice, costPrice?, barcode?, stockQty?, trackStock?, clientRequestId?, expiryDate? }` -> 201 `{ "product": Product, "warnings": [ { code, message, productId?, hasBarcode? } ] }`.
  - `clientRequestId` (uuid, tùy chọn, T-414, BR-05b): idempotent theo cửa hàng. Gửi lại cùng giá trị (kể cả song song) trả 200 `{ product, warnings: [] }` của sản phẩm đã tạo, không cấp `code` mới, không ghi thêm dòng sổ tồn; chỉ lần đầu trả 201.
  - `DUPLICATE_NAME_UNIT` có thêm `productId` (sản phẩm đã có) và `hasBarcode` (true/false) để client gợi ý "Gắn mã này vào sản phẩm đó" khi sản phẩm trùng chưa có barcode; các cảnh báo khác không có hai khóa này.
  - `name` bắt buộc <= 200; `salePrice` số nguyên >= 0 (bắt buộc); `costPrice` số nguyên >= 0 (Staff: bị bỏ qua, không lưu); `barcode` 6-14 ký tự `[A-Za-z0-9]` (rỗng = không có); `stockQty` số nguyên >= 0 (mặc định 0); `trackStock` mặc định `false` (đổi 2026-12-01), khi `false` thì tồn lưu 0.
  - `expiryDate` (T-1104): `yyyy-MM-dd` hoặc null; không gửi/null = không có hạn. Ngày phải có thật, năm 2000..2099; không so với hôm nay (ngày đã qua vẫn lưu, không cảnh báo). Sai -> 422 `errors.expiryDate` "Hạn sử dụng không hợp lệ." và không tạo SP. Staff cờ bật tạo kèm hạn: SP vẫn `Pending`.
  - `code` do server cấp `SP` + 6 chữ số tăng dần riêng từng cửa hàng (`store_counters`, không lỗ hổng khi request lỗi), không sửa được. Tồn ban đầu > 0 và đang theo dõi: ghi đúng 1 dòng sổ tồn `Initial`.
  - `warnings`: `DUPLICATE_NAME_UNIT` (đã có sản phẩm cùng tên và đơn vị, BR-08), `PRICE_BELOW_COST` (giá bán < giá nhập, chỉ khi người gọi gửi được giá nhập). Không chặn.
  - Lỗi: 422 (từng trường; `categoryId`/`unitId` không thuộc cửa hàng hoặc đã xóa), 409 `BARCODE_DUPLICATED` ("Mã vạch đã được dùng cho sản phẩm X", chỉ tính sản phẩm chưa xóa; hai request song song cùng barcode chỉ 1 thành công). Audit `catalog.product_create` (nhóm Catalog).
- `PUT /api/products/{id}` `{ name, categoryId, unitId, salePrice, costPrice?, barcode?, trackStock?, stockQty?, version, code?, expiryDate? }` -> 200 `{ product, warnings }` (như POST). Quyền như POST (Staff cờ bật được; cờ tắt 403).
  - `version` bắt buộc (lấy từ `GET`); lệch -> 409 `VERSION_CONFLICT` ("Dữ liệu đã thay đổi, vui lòng tải lại."). Thành công thì `version` tăng 1. Hai PUT song song cùng version chỉ 1 thành công.
  - `code` không được đổi: nếu gửi khác giá trị hiện tại (không phân biệt hoa/thường) -> 422 `errors.code`. Không có `code` cũng được.
  - Tồn không đổi qua PUT (Q-07): `stockQty` chỉ được dùng khi BẬT lại `trackStock`. Tắt theo dõi khi tồn khác 0: tồn về 0 và ghi 1 dòng sổ `Adjust` (-tồn, lý do "Tắt theo dõi tồn"); bật lại với `stockQty` > 0: tồn = `stockQty` và ghi `Adjust` (+, lý do "Bật theo dõi tồn"); tồn 0 thì không ghi dòng sổ (BR-16a). PUT chạy song song với trừ tồn không ghi đè tồn.
  - Staff: `costPrice` gửi lên bị bỏ qua và giá nhập hiện có được giữ nguyên. Admin: không gửi trường `costPrice` = giữ nguyên giá nhập; gửi `null` tường minh = xóa; gửi số = thay thế.
  - `expiryDate` (T-1104, mọi vai trò được sửa SP): KHÔNG gửi khóa = giữ nguyên hạn (app/web bản cũ không xóa nhầm); gửi `null` = xóa hạn; gửi `yyyy-MM-dd` = đặt hạn (cùng kiểu với `costPrice`). Sai định dạng/ngày không có thật/ngoài 2000-01-01..2099-12-31 -> 422 `errors.expiryDate` "Hạn sử dụng không hợp lệ.", DB không đổi. Đổi hạn tăng `version`, đổi `catalog_updated_at` (trigger), không đổi `approvalStatus` của SP đã `Approved`; Staff cờ tắt vẫn 403.
  - Lỗi: 404 (không có/đã xóa/cửa hàng khác; audit `CROSS_STORE_ACCESS`), 422 (trường; `categoryId`/`unitId` không thuộc cửa hàng), 409 `BARCODE_DUPLICATED`, 409 `VERSION_CONFLICT`. Audit `catalog.product_update` có `changes` (`name`, `category_id`, `unit_id`, `sale_price`, `cost_price`, `barcode`, `track_stock`, `scale_code`, `expiry_date` dạng `{old,new}`; hạn là chuỗi `yyyy-MM-dd` hoặc null). POST có `changes.expiry_date` (chuỗi) khi tạo kèm hạn.
- `POST /api/products/{id}/barcode` `{ barcode }` -> 200 `Product` (T-414, BR-05a "Gắn vào sản phẩm có sẵn"). Quyền như POST/PUT sản phẩm (Staff cờ tắt: 403).
  - `barcode` bắt buộc, 6-14 ký tự `[A-Za-z0-9]`. Chỉ khi sản phẩm chưa có barcode; thành công thì `version` tăng 1, tồn không đổi. Hai yêu cầu song song vào cùng sản phẩm: chỉ một thành công, yêu cầu còn lại 409 `PRODUCT_HAS_BARCODE`.
  - Lỗi: 404 (không có/đã xóa/cửa hàng khác; audit `CROSS_STORE_ACCESS`), 422 (`errors.barcode`), 409 `PRODUCT_HAS_BARCODE` ("Sản phẩm đã có mã vạch, sửa trong Sửa sản phẩm."), 409 `BARCODE_DUPLICATED` (đã dùng cho sản phẩm khác, so theo BR-04b). Audit `catalog.product_attach_barcode` (Success/Failure; `changes.barcode` dạng `{old,new}`).
- `DELETE /api/products/{id}` -> 204. Chỉ Admin/SuperAdmin (Staff 403). Xóa mềm (`deleted_at`, `deleted_by`); sau đó GET/PUT/DELETE id -> 404, không có trong danh sách và tra cứu, barcode dùng lại được; hóa đơn và sổ tồn cũ giữ nguyên. Audit `catalog.product_delete`.

**Duyệt sản phẩm (UC-29, BR-58..63; T-420, T-421)**
- `POST /api/products` (và tạo nhanh có `clientRequestId`): `approvalStatus` của sản phẩm mới theo vai trò: Admin/SuperAdmin `Approved`, Staff `Pending` (BR-58). `Pending` vẫn tra cứu/bán được, trừ tồn như thường (BR-59); `Rejected` coi như đã xóa ở danh sách, tìm, lookup, hóa đơn (422 `PRODUCT_UNAVAILABLE`, BR-63), in tem (404).
- `GET /api/products?approvalStatus=Pending|Approved` (T-421): chỉ Admin/SuperAdmin; Staff gửi tham số này -> 403 `FORBIDDEN` (audit Security); giá trị khác (kể cả `Rejected`) -> 422 `errors.approvalStatus`. Mỗi item có thêm `createdByName` (users.full_name người tạo, null nếu không rõ) bên cạnh `createdAt` đã có trong `Product`; `GET /api/products/{id}` cho Admin/SuperAdmin cũng trả `createdByName` (Staff không có khóa này). Các tham số/kết quả khác như danh sách thường.
- `GET /api/products/mine?page&pageSize` (T-421): mọi vai trò; sản phẩm do chính người gọi tạo trong cửa hàng đang chọn, gồm cả `Rejected` (chưa xóa), mới nhất trước. Item: các trường `Product` (không có `costPrice`) thêm `rejectReason` (null nếu không bị từ chối) và `createdByName` (họ tên người tạo). Phân trang như danh sách. Lỗi: 422 (`page`, `pageSize`).
- `POST /api/products/{id}/approve` `{ name?, salePrice?, costPrice?, categoryId? }` (body có thể `{}`; trường không gửi/null = giữ nguyên) -> 200 `Product` (có `costPrice`, `approvalStatus = Approved`, `version` +1). Chỉ Admin/SuperAdmin (Staff 403 kể cả cờ `canManageProducts` bật).
  - Một lệnh UPDATE nguyên tử `where approval_status = 'Pending'`: hai yêu cầu song song (approve/reject) chỉ một thành công, yêu cầu còn lại và sản phẩm đã `Approved`/`Rejected` -> 409 `CONFLICT` với `detail` "Sản phẩm không ở trạng thái chờ duyệt". Không duyệt lại (BR-61).
  - Lỗi: 404 (không có/đã xóa/cửa hàng khác; audit `CROSS_STORE_ACCESS`), 422 (`name` trống/>200, giá không phải số nguyên >= 0, `categoryId` không thuộc cửa hàng), 409, 403.
  - Audit `product.approve` ("Duyệt sản phẩm", nhóm Catalog), `entity` = `Product`; `changes`: `code`, `created_by`, `reviewed_by`, `sale_price` (giá lúc duyệt) và `{old,new}` cho `name`, `category_id`, `cost_price` nếu đổi (BR-62).
- `POST /api/products/{id}/reject` `{ reason }` -> 200 `{ id, code, approvalStatus: "Rejected", rejectReason }`. Chỉ Admin/SuperAdmin. `reason` bắt buộc (bỏ khoảng trắng đầu/cuối), <= 300 ký tự (thiếu/trống/quá dài -> 422 `errors.reason`, sản phẩm vẫn `Pending`). Sau khi từ chối `barcode`/`scale_code` dùng lại được (UC29-7). Lỗi 404/409/403 như approve. Audit `product.reject` ("Từ chối sản phẩm"); `changes` như approve thêm `reject_reason`.
- `POST /api/products/approve-batch` `{ ids: [long] }` -> 200 `{ approved: [id], failed: [ { id, message } ] }`. Chỉ Admin/SuperAdmin; `ids` 1..100 (rỗng/quá nhiều -> 422). Xử lý theo `id` tăng dần trong một transaction, không sửa giá trị; dòng không duyệt được (không thấy/cửa hàng khác: "Không tìm thấy sản phẩm."; không còn `Pending`: "Sản phẩm không ở trạng thái chờ duyệt") báo riêng trong `failed`, không làm hỏng các dòng khác. Audit: mỗi sản phẩm duyệt thành công có 1 dòng `product.approve` Success (n sản phẩm = n dòng); 403 ghi Failure/Security như thường.
- `POST /api/labels` với sản phẩm `Pending`: 422 `PRODUCT_NOT_APPROVED` (xem mục 10.9).

**Ảnh sản phẩm (UC-31, BR-69..71; T-425)**
- `Product`, item của `/mine`, item của `/api/catalog/sync` có `imageUrl` (không có ở sync), `thumbUrl`, `imageExpiresAt` (ISO 8601 UTC, null khi không dùng link có hạn), `imageUnavailable` (bool). Hai chế độ theo cấu hình lúc khởi động (nơi lưu đang bật):
  - Ổ đĩa (không có chuỗi kết nối Azure): `imageUrl`/`thumbUrl` là đường dẫn tương đối, ví dụ `/api/products/5/image?size=thumb&v=<guid>`; `v` đổi mỗi lần thay ảnh nên client đệm theo URL được. Ảnh tải qua HTTP có `Authorization` (không dùng `<img src>` trần). `imageExpiresAt` = null.
  - Azure: `imageUrl`/`thumbUrl` là link SAS tuyệt đối tới blob (riêng tư), chỉ quyền đọc `sp=r`, chỉ 1 blob, hạn `se` ~10 phút (9-11 phút), bắt đầu `st` lùi 5 phút chống lệch đồng hồ; `imageExpiresAt` = `se`. **Client dùng link thẳng cho `<img src>`/`Image.network`, KHÔNG gửi `Authorization`** (Azure từ chối header lạ) và không tự sửa/cắt query. API đã kiểm quyền (đăng nhập, đúng cửa hàng) trước khi cấp link. Link của cùng blob giữ nguyên trong cùng khung hạn (hạn làm tròn theo bội số 2 phút) nên trình duyệt đệm theo URL được; blob ghi kèm `Content-Type: image/jpeg` và `Cache-Control: private, max-age=31536000, immutable`. Link hết hạn/403: gọi `GET /api/products/{id}/image/link` đúng 1 lần rồi thử lại.
  - Có ảnh nhưng nằm ở kho không còn bật (ảnh ổ đĩa khi bật Azure, hoặc ngược lại; UC31-19): `imageUrl`/`thumbUrl` = null và `imageUnavailable` = true (client hiện "Không có ảnh"); SP chưa có ảnh: null và `imageUnavailable` = false (hình mẫu). `GET /api/products/{id}/image` cho dòng này 404.
  - Cấu hình (user-secrets/biến môi trường, không ghi khóa vào repo/docs): `Storage:Azure:ConnectionString` (có giá trị = bật Azure; trống/không có = ổ đĩa), `Storage:Azure:Container` (mặc định `product-images`; tạo nếu chưa có, luôn riêng tư), `Storage:RootPath` (ổ đĩa, mặc định `./storage/product-images`), `Storage:Azure:SasLifetimeSeconds` (mặc định 600), `Storage:Azure:SasRoundSeconds` (mặc định 120, bội số làm tròn hạn SAS). Biến môi trường dùng `__` thay `:` (vd `Storage__Azure__ConnectionString`). Azurite dev: `UseDevelopmentStorage=true`.
- `GET /api/products/{id}/image/link` -> 200 `{ imageUrl, thumbUrl, imageExpiresAt, imageUnavailable }` (cùng ý nghĩa như trên; chế độ ổ đĩa trả đường dẫn tương đối). Mọi vai trò đã chọn cửa hàng. Lỗi: 401; 404 không có SP/đã xóa hoặc thuộc cửa hàng khác (không lộ URL blob; audit `CROSS_STORE_ACCESS`). Audit thất bại `product.image.view`; thành công không ghi.
- `PUT /api/products/{id}/image` (multipart/form-data, trường `file`) -> 200 `{ imageUrl, thumbUrl, imageExpiresAt, imageUnavailable }`. Quyền như sửa sản phẩm (Admin/SuperAdmin, hoặc Staff có `canManageProducts`; Staff cờ tắt 403). JPEG/PNG/WebP, tối đa 5 MB (tối đa 50 triệu điểm ảnh); server xoay theo EXIF, chuẩn hóa JPEG chất lượng 80: ảnh chuẩn cạnh dài <= 1024 px và thumb cạnh dài <= 200 px (không phóng to), nền trắng cho ảnh trong suốt. Ghi 2 blob mới (khóa `{storeId}/{productId}/{guid}.jpg` và `{guid}_t.jpg`, guid mới mỗi lần) vào nơi lưu đang bật trước, rồi đổi cột (`image_path`, `image_thumb_path`, `image_storage`) trong transaction có khóa dòng, commit xong mới xóa cả 2 blob cũ (UC31-17); ảnh cũ nằm ở kho không còn bật thì không đụng tới. Hai PUT song song cùng SP: xử lý lần lượt, còn đúng 1 cặp blob khớp DB. Không tăng `version`; đổi `catalog_updated_at` (đồng bộ offline).
- `DELETE /api/products/{id}/image` -> 204 (kể cả khi chưa có ảnh); quyền như PUT; trong khóa dòng, xóa cả 2 blob trước (chỉ khi ảnh ở kho đang bật; blob không tồn tại tính là đã xóa), thành công mới đặt `image_path`/`image_thumb_path`/`image_storage` về null. Xóa blob lỗi/kho không kết nối được: 503 `IMAGE_STORAGE_UNAVAILABLE`, dòng `products` không đổi, audit `product.image.delete` Failure (FIX-037). Ảnh đánh dấu ổ đĩa khi bật Azure: không đụng tệp, vẫn 204.
- `GET /api/products/{id}/image?size=thumb|full` (mặc định `full`) -> 200 `image/jpeg` (`Cache-Control: private, max-age=31536000, immutable`), API đọc từ kho đang bật rồi trả (cần `Authorization`; ở chế độ Azure client nên dùng link SAS thay vì endpoint này). Mọi vai trò đã chọn cửa hàng; chỉ đọc khóa từ DB.
- Lỗi: 401 không token; 403 `FORBIDDEN` (PUT/DELETE, Staff cờ tắt); 404 sản phẩm không có/đã xóa/Rejected hoặc thuộc cửa hàng khác (audit `CROSS_STORE_ACCESS`), GET khi chưa có ảnh (hoặc ảnh ở kho không còn bật) cũng 404; 503 `IMAGE_STORAGE_UNAVAILABLE` (PUT và DELETE: Azure lỗi/không kết nối, `detail` "Chưa tải được ảnh, vui lòng thử lại."; client hiện "Chưa tải được ảnh" + "Thử lại"; dòng `products` không đổi, tạo/sửa SP vẫn dùng được; audit `product.image.update` Failure, `error_code` `IMAGE_STORAGE_UNAVAILABLE`); 422 `errors.file` "Ảnh tối đa 5 MB, chỉ JPEG/PNG/WebP." (thiếu tệp, quá 5 MB, sai định dạng, ảnh hỏng; sản phẩm không đổi), `errors.size` khi `size` khác thumb/full.
- Thời gian chờ kho Azure (FIX-034): chờ kết nối tối đa 3 s, thử lại 1 lần (delay 300 ms), timeout mạng mỗi thao tác 15 s (không ảnh hưởng ảnh 5 MB bình thường) nên kho không kết nối được ra 503 `IMAGE_STORAGE_UNAVAILABLE` sau ~6,3 s (< 10 s). Dọn blob thất bại bị giới hạn 3 s/blob và bỏ qua nếu blob đầu chưa ghi được. DELETE (FIX-037): xóa blob giới hạn 3 s/blob và dừng ở blob lỗi đầu tiên nên 503 ra trong < 10 s.
- Audit `product.image.update` ("Cập nhật ảnh sản phẩm") và `product.image.delete` ("Xóa ảnh sản phẩm"), nhóm Catalog, `entity` = `Product`, `changes` chỉ có `code`, không chứa nội dung ảnh.

- `GET /api/products/lookup?q=` (UC-14, 15, 20; BR-02a, 04, 05) -> 200 `Product` (không bọc `product`, giá nhập theo vai trò như GET id). Mọi vai trò, cần cửa hàng đang chọn.
  - `q` bỏ khoảng trắng đầu/cuối, rồi tra theo thứ tự (BR-04): (1) so `barcode` đúng từng ký tự (phân biệt hoa/thường), riêng chuỗi 12 chữ số (UPC-A) thử thêm dạng `0`+chuỗi và chuỗi 13 chữ số bắt đầu `0` thử thêm dạng bỏ `0` đầu (BR-04b; mã 13 số không đầu `0` không bị cắt; barcode lưu nguyên chuỗi). Cùng quy tắc cho kiểm trùng ở POST/PUT/attach (409 `BARCODE_DUPLICATED`); (2) không khớp và `q` có dấu `:` -> `<store_code>:<code>`: `store_code` (không phân biệt hoa/thường) khác cửa hàng đang chọn -> 422 `LABEL_OTHER_STORE`, `detail` = "Tem này thuộc cửa hàng khác (TH02).", `errors.storeCode[0]` = mã cửa hàng của tem (client hiện "Tem này thuộc cửa hàng khác (TH02)"), không tra cứu; khớp thì so `code` trong cửa hàng; (3) không khớp và không có `:` -> so `code` (không phân biệt hoa/thường). Tem đã in trước khi sản phẩm được gắn barcode vẫn tra ra như cũ.
  - Chỉ sản phẩm chưa xóa của cửa hàng đang chọn. Không thấy (kể cả mã của cửa hàng khác, sản phẩm đã xóa) -> 404 `NOT_FOUND` "Không tìm thấy sản phẩm."; `q` rỗng -> 422.
  - Ngoại lệ audit (CH-29): tra cứu thành công, 404 và 422 của endpoint này không ghi dòng audit nào (các lỗi 401/403 chung vẫn ghi như thường).
- Tìm kiếm (UC-14): `GET /api/products?search=` tìm chứa chuỗi trong tên không dấu và không phân biệt hoa/thường (`sua` ra "Sữa tươi"), `code`, `barcode` (không phân biệt hoa/thường; `%` và `_` được hiểu là ký tự thường).


### 10.9 Dữ liệu tem QR (UC-13; T-304)

#### POST /api/labels
- Quyền: Admin/SuperAdmin hoặc Staff có `canManageProducts` bật (Q-09); cần cửa hàng đang chọn; cửa hàng ngưng: 403 `STORE_INACTIVE`.
- Request: `{ "items": [ { "productId": 1, "copies": 3 } ] }`. `items` không rỗng; `copies` 1..200 mỗi sản phẩm (ngoài khoảng -> 422, UC13-4); tổng số tem mỗi lần tối đa 2000 (vượt -> 422).
- Response 200: `{ "labels": [ { "qrContent": "TH01:SP000001", "name": "...", "salePrice": 5000, "code": "SP000001" } ] }`, mỗi bản in là một phần tử (5 sản phẩm x 3 bản = 15 phần tử, theo thứ tự `items`), giá theo giá hiện tại. QR luôn là mã nội bộ `<store_code>:<code>` (BR-02), không dùng barcode. Không có `costPrice`. Ảnh QR do client dựng từ `qrContent`.
- Lỗi: 422 `PRODUCT_NOT_APPROVED` ("Sản phẩm chưa được duyệt", BR-06c) nếu có sản phẩm `Pending` (`errors.productId`, `errors.code`; xét trước `LABEL_HAS_BARCODE`; sản phẩm `Rejected` -> 404 như đã xóa); 422 `LABEL_HAS_BARCODE` nếu bất kỳ `productId` nào đang có `barcode` (từ chối cả request, không trả tem nào, audit 1 dòng Failure; kiểm cách ly cửa hàng/404 được xét trước); 422 khác; 404 nếu có `productId` không thuộc cửa hàng hoặc đã xóa (cả lần in thất bại, audit ghi `CROSS_STORE_ACCESS` khi thuộc cửa hàng khác); 403.
- Audit: `catalog.label_print` ("In tem", nhóm Catalog), đúng 1 dòng Success mỗi lần thành công, `changes` = số sản phẩm và số tem; thất bại chỉ có dòng Failure.

### 10.10 Hóa đơn (UC-17; T-401)

#### POST /api/invoices
- Quyền: mọi vai trò đã đăng nhập, cần cửa hàng đang chọn; cửa hàng ngưng: 403 `STORE_INACTIVE`.
- Request: `{ "clientRequestId": "guid", "paymentMethod": "Cash|Transfer", "cashReceived": 50000, "note": "...", "items": [ { "productId": 1, "quantity": 2, "unitPrice": 29000 } ] }`. `items` 1..200 dòng; `quantity` 1..9999 (BR-36); `unitPrice` là giá client đang giữ (số nguyên >= 0); `note` <= 300. `Cash`: `cashReceived` bắt buộc và >= tổng; `Transfer`: `cashReceived` bị bỏ qua, server lưu = tổng, tiền thừa 0. Cùng `productId` ở nhiều dòng vẫn lưu từng dòng nhưng sổ tồn chỉ ghi 1 dòng `Sale` gộp (BR-20b).
- Response 201: `{ id, invoiceNo, businessDate, sellerId, sellerName, paymentMethod, totalAmount, cashReceived, changeAmount, status, note, clientRequestId, createdAt, items: [ { id, productId, productCode, productName, unitName, unitPrice, quantity, lineTotal } ] }`. `invoiceNo` dạng `HDyyyyMMdd-NNNN` (ngày VN, đếm riêng từng cửa hàng, không lỗ hổng). Gửi lại cùng `clientRequestId` (kể cả song song): 200 và trả đúng hóa đơn đã tạo, không trừ tồn lần nữa (BR-35).
- Giá và tồn do server quyết định: đơn giá/tên/đơn vị snapshot theo giá hiện tại (BR-12, 13); trừ tồn các sản phẩm `trackStock` trong cùng transaction, cho phép tồn âm (BR-18).
- Lỗi: 409 `PRICE_CHANGED` (giá client khác giá hiện tại; `details.priceChanges = [ { productId, oldPrice, newPrice } ]`, không lưu gì, client hiện giá mới và gửi lại với cùng hoặc mới `clientRequestId`); 422 `PRODUCT_UNAVAILABLE` (`errors.productId` liệt kê sản phẩm không tồn tại/đã xóa/bị `Rejected`/thuộc cửa hàng khác; không lưu gì); 422 `VALIDATION_FAILED` (giỏ trống, số lượng, thiếu `clientRequestId`/`paymentMethod`, `errors.cashReceived` = "Chưa đủ tiền."); 401; 403.
- Audit: `invoice.create` ("Tạo hóa đơn", nhóm Invoice), `entity` = `Invoice`, `changes` = `invoice_no`, `total_amount`, `payment_method`.

#### GET /api/invoices (UC-22; T-402)
- Quyền: mọi vai trò, cần cửa hàng đang chọn. Query: `dateFrom`, `dateTo` (`yyyy-MM-dd`, theo `businessDate` giờ VN, gồm cả hai đầu), `sellerId`, `status` (`Completed|Cancelled`), `search` (chứa chuỗi trong `invoiceNo`, không phân biệt hoa/thường), `page` (mặc định 1), `pageSize` (mặc định 20, tối đa 100). Sắp xếp mới nhất trước.
- Staff (BR-19): luôn chỉ hóa đơn của chính mình trong ngày VN hiện tại; `dateFrom`, `dateTo`, `sellerId` bị bỏ qua.
- Response 200: `{ items: [ { id, invoiceNo, businessDate, sellerId, sellerName, paymentMethod, totalAmount, status, createdAt } ], page, pageSize, totalItems, totalPages, completedTotal, completedCount, cancelledCount }`. `completedTotal` = tổng `totalAmount` của hóa đơn `Completed`, `completedCount`/`cancelledCount` = số hóa đơn `Completed`/`Cancelled`, đều tính trên toàn bộ kết quả lọc (không chỉ trang hiện tại).
- Lỗi: 422 (`page`, `pageSize`, `dateTo` < `dateFrom`); 401; 403.

#### GET /api/invoices/{id}
- Response 200: như response POST /api/invoices, thêm `cancelledAt`, `cancelledBy` (id), `cancelledByName` (`users.full_name` của người hủy, vẫn ra tên khi người đó đã bị khóa/chuyển cửa hàng), `cancelReason` (null khi chưa hủy).
- Lỗi: 404 nếu không có, thuộc cửa hàng khác (audit `CROSS_STORE_ACCESS`), hoặc Staff xem hóa đơn không phải của mình/không phải hôm nay; 401; 403.

#### POST /api/invoices/{id}/cancel
- Quyền: Admin/SuperAdmin (Staff: 403 `FORBIDDEN`); cần cửa hàng đang chọn; cửa hàng ngưng: 403 `STORE_INACTIVE`.
- Request: `{ "reason": "..." }`, bắt buộc (bỏ khoảng trắng đầu/cuối), <= 300 ký tự.
- Response 200: hóa đơn như GET `/{id}` (có `cancelledByName`) với `status = Cancelled`. Trong một transaction (khóa dòng hóa đơn): cộng lại tồn theo các dòng `Sale` đã ghi sổ (thứ tự `productId` tăng dần), ghi 1 dòng `SaleCancel` cho mỗi sản phẩm (`reason` = lý do hủy); sản phẩm đã tắt theo dõi tồn sau khi bán thì không đổi tồn và không ghi sổ.
- Lỗi: 409 `INVOICE_ALREADY_CANCELLED`; 422 `errors.reason` (thiếu/trống/quá dài); 404; 403.
- Audit: `invoice.cancel` ("Hủy hóa đơn", nhóm Invoice), `entity` = `Invoice`, `changes` = `invoice_no`, `cancel_reason`.

### 10.11 Tổng quan (W07; T-403)

#### GET /api/dashboard
- Quyền: Admin/SuperAdmin (Staff: 403 `FORBIDDEN`); cần cửa hàng đang chọn. Không có tham số.
- Response 200: `{ businessDate, invoiceCount, revenue, lowStockCount, pendingCount }`. `pendingCount` (T-421) = số sản phẩm `Pending` chưa xóa của cửa hàng đang chọn. `businessDate` = ngày VN hiện tại; `invoiceCount` = số hóa đơn hôm nay (cả Completed và Cancelled); `revenue` = tổng `totalAmount` hóa đơn `Completed` hôm nay; `lowStockCount` = số sản phẩm chưa xóa, đang theo dõi tồn, `stockQty <= 5` (gồm hết và âm).
- Lỗi: 401; 403.

### 10.12 Hàng cân (UC-32, BR-53..57; T-429, T-430)

#### GET /api/stores/current/scale-settings
- Quyền: Admin/SuperAdmin, cần cửa hàng đang chọn (Staff: 403 `FORBIDDEN`). Chỉ đọc/ghi cấu hình của cửa hàng trong token, không có id cửa hàng trên đường dẫn nên không đụng được cửa hàng khác.
- Response 200: `{ scaleEnabled: bool, scalePrefix: "20".."29", scalePriceUnit: 1|10|100 }`.

#### PUT /api/stores/current/scale-settings
- Quyền như GET; cửa hàng ngưng: 403 `STORE_INACTIVE`. Request: `{ scaleEnabled, scalePrefix, scalePriceUnit }`, cả ba bắt buộc. Response 200 như GET.
- Lỗi: 422 `errors.scaleEnabled` (thiếu), `errors.scalePrefix` ("Tiền tố phải từ 20 đến 29."), `errors.scalePriceUnit` ("Đơn vị giá phải là 1, 10 hoặc 100."); 403.
- Audit: `store.scale_config` ("Đổi cấu hình mã cân", nhóm Store), `entity` = `Store`, `changes` có `scale_enabled`, `scale_prefix`, `scale_price_unit` dạng `{old,new}` (chỉ trường đổi). Không ảnh hưởng hóa đơn cũ (BR-57).

#### Mã hàng cân trên sản phẩm (mục 10.8)
- `Product` có thêm `scaleCode` (string|null). `POST /api/products` nhận `scaleCode?`, `PUT /api/products/{id}` nhận `scaleCode?` (không gửi = giữ nguyên; `null` hoặc `""` = xóa mã). Chỉ Admin/SuperAdmin gán/đổi; Staff gửi thì bị bỏ qua.
- `scaleCode` đúng 5 chữ số (khác -> 422 `errors.scaleCode` "Mã hàng cân gồm đúng 5 chữ số."); duy nhất trong sản phẩm `is_live` của cửa hàng (trùng -> 409 `SCALE_CODE_DUPLICATED`; cửa hàng khác, sản phẩm đã xóa hoặc Rejected không tính).
- Có `scaleCode` thì `trackStock` luôn bị đặt `false` (BR-56) dù client gửi gì. PUT trên sản phẩm đang theo dõi tồn khác 0: cùng transaction tồn về 0 kèm 1 dòng sổ `Adjust` (-tồn, lý do "Tắt theo dõi tồn", BR-16a); POST: tồn ban đầu bị bỏ, không có dòng sổ. Audit sản phẩm có `scale_code` (`{old,new}` ở PUT; giá trị ở POST).

#### GET /api/products/lookup?q= (bổ sung BR-54)
- Sau khi barcode không khớp trực tiếp: nếu cửa hàng bật mã cân và `q` là 13 chữ số bắt đầu bằng `scalePrefix` thì giải mã (không chạy nhánh `code`/`store:code`). Thành công 200 `Product` có thêm `scaleAmount` = giá trị 5 số x `scalePriceUnit` (khóa này chỉ có ở kết quả giải mã tem). Cửa hàng tắt mã cân: xử lý như barcode thường.
- Lỗi theo thứ tự kiểm tra: 422 `SCALE_INVALID` ("Mã cân không hợp lệ"), 422 `SCALE_ZERO_PRICE` ("Tem cân có giá 0"), 404 `SCALE_PRODUCT_NOT_FOUND` ("Không tìm thấy hàng cân mã NNNNN"). Như phần còn lại của lookup: thành công/404/422 không ghi audit.

#### POST /api/invoices (bổ sung Q-16, BR-55)
- Dòng hàng cân: `{ "scaleBarcode": "2000123450001" }` (13 chữ số). `productId`, `quantity`, `unitPrice` gửi kèm bị bỏ qua. Server giải mã lại tem theo cấu hình hiện tại của cửa hàng, tìm sản phẩm theo mã hàng cân: dòng lưu `quantity` 1, `unitPrice` = `lineTotal` = thành tiền tem, `isScaleItem` true, snapshot tên/đơn vị. Mỗi tem một dòng riêng (không gộp); không trừ tồn, không ghi sổ tồn, không so giá bán (BR-13 không áp dụng). Chuỗi tem không được lưu. Có thể trộn dòng thường và dòng cân trong một hóa đơn.
- Lỗi riêng: 409 `SCALE_CONFIG_CHANGED` (cửa hàng tắt mã cân hoặc đổi tiền tố), 422 `SCALE_INVALID`, 422 `SCALE_ZERO_PRICE`, 422 `SCALE_PRODUCT_NOT_FOUND`, 422 `VALIDATION_FAILED` nếu `scaleBarcode` không đủ 13 chữ số. Không lưu gì khi có lỗi.
- `items[]` của response POST/GET `/api/invoices/{id}` có thêm `isScaleItem` (bool; dòng cũ false).


### 10.13 Đồng bộ danh mục offline (UC-30, BR-65..68; T-434)

#### GET /api/catalog/sync?since=&cursor=&limit=
- Quyền: mọi vai trò có cửa hàng đang chọn (Staff, Admin, SuperAdmin); chỉ trả dữ liệu cửa hàng trong token. Thành công không ghi audit.
- Query: `since` (ISO 8601, tùy chọn; bỏ trống = tải toàn bộ SP `is_live`), `cursor` (chuỗi từ `nextCursor` của trang trước, gửi kèm đúng `since` cũ), `limit` 1..1000 (mặc định 500).
- Response 200: `{ upserts: [{ id, code, barcode, scaleCode, name, unitId, unitName, salePrice, approvalStatus, thumbUrl, imageExpiresAt, imageUnavailable, expiryDate }], removedIds: [id], nextCursor: string|null, nextSince: ISO, scale: { scaleEnabled, scalePrefix, scalePriceUnit } }`. Không có `costPrice`, `stockQty` (BR-65). `expiryDate` (T-1104): `yyyy-MM-dd` hoặc null; đặt/đổi/xóa hạn đều đổi `catalog_updated_at` nên SP xuất hiện lại trong `upserts`; app cũ đã lưu thiếu trường = coi là null.
- Có `since`: `upserts` = SP `is_live` có `catalogUpdatedAt > since`; `removedIds` = SP đã xóa/Rejected có mốc > `since` (app bỏ qua id lạ). Phân trang theo `(catalog_updated_at, id)`; `nextCursor` null = trang cuối. Bán hàng/đổi tồn/giá nhập không làm SP xuất hiện lại; đổi giá, tên, barcode, mã cân, đơn vị (kể cả đổi tên đơn vị), ảnh thì có.
- `nextSince` = giờ DB lúc chạy lần đầu trừ 10 giây (giữ nguyên qua các trang cùng một lượt); app lưu giá trị này làm `since` cho lần sau. Quá 7 ngày app tải lại toàn bộ (BR-67).
- `scale` luôn kèm ở mọi trang để app giải mã tem cân offline (Staff không đọc được GET scale-settings).
- Lỗi: 401; 403 `STORE_NOT_SELECTED` khi chưa chọn cửa hàng; 422 `errors.limit` ("Số dòng mỗi trang từ 1 đến 1000."), `errors.since` ("Mốc đồng bộ không hợp lệ."), `errors.cursor` ("Con trỏ phân trang không hợp lệ.").
- Đo (Testcontainers): sync toàn bộ 20.019 SP, trang 1.000 SP: ~1,2 giây.

### 10.14 Tồn kho, sổ tồn và nhật ký thao tác (UC-23, 27, 28; T-501..T-503)

#### POST /api/products/{id}/stock-adjustments (UC-23, BR-20)
- Quyền: Admin/SuperAdmin (Staff, kể cả cờ quản lý sản phẩm bật: 403 `FORBIDDEN`); cần cửa hàng đang chọn; cửa hàng ngưng: 403 `STORE_INACTIVE`.
- Request: `{ "newQty": 10, "reason": "Kiểm kê" }`. `newQty` bắt buộc, số nguyên 0..999999; `reason` bắt buộc, bỏ khoảng trắng đầu/cuối, <= 300 ký tự.
- Response 200: `{ movementId, productId, qtyBefore, qtyAfter, quantityDelta, reason, createdAt }`. Trong một transaction, khóa dòng sản phẩm (cùng cơ chế bán/hủy hóa đơn) rồi đặt `stockQty = newQty` và ghi 1 dòng sổ `Adjust` (`quantityDelta = newQty - qtyBefore`); bán song song xếp hàng nên chuỗi sổ luôn liên tục. Không đổi `version` của sản phẩm.
- Lỗi: 404 (không có/đã xóa/Rejected/cửa hàng khác; audit `CROSS_STORE_ACCESS`); 422 `errors.newQty` ("Vui lòng nhập tồn mới.", "Tồn mới phải là số nguyên từ 0 đến 999999.", "Tồn không thay đổi." khi bằng tồn hiện tại, "Sản phẩm không theo dõi tồn nên không điều chỉnh được."), 422 `errors.reason`; 400 `BAD_REQUEST` nếu `newQty` không phải số nguyên (JSON sai kiểu); 401; 403. Lỗi thì không ghi sổ.
- Audit: `stock.adjust` ("Điều chỉnh tồn", nhóm Stock), `entity` = `Product`, `changes` = `code`, `reason`, `stock_qty` dạng `{old,new}`.

#### GET /api/stock-movements (UC-27)
- Quyền: Admin/SuperAdmin (Staff: 403 `FORBIDDEN`); cần cửa hàng đang chọn, chỉ trả sổ của cửa hàng trong token. Thành công không ghi audit.
- Query (đều tùy chọn): `productId`; `search` (tên không dấu/mã/barcode chứa chuỗi, kể cả sản phẩm đã xóa); `type` (`Initial|Sale|SaleCancel|Adjust`); `dateFrom`, `dateTo` (`yyyy-MM-dd`, theo ngày giờ VN, gồm cả hai đầu; không gửi `dateFrom` = 30 ngày gần nhất); `userId` (người thực hiện); `invoiceNo` (chứa chuỗi trong mã hóa đơn tham chiếu); `page` (mặc định 1), `pageSize` (mặc định 20, tối đa 100). Sắp xếp mới nhất trước (`createdAt`, `id` giảm dần).
- Response 200: `{ items: [ { id, createdAt, productId, productCode, productName, productDeleted, movementType, quantityDelta, qtyBefore, qtyAfter, refType, refId, invoiceNo, reason, createdBy, createdByName } ], page, pageSize, totalItems, totalPages }`. `productDeleted` true = sản phẩm đã xóa mềm (client hiện nhãn "Đã xóa"); `invoiceNo` có khi `refType = "Invoice"` (null nếu không); `reason` là lý do điều chỉnh/hủy hóa đơn.
- Lỗi: 422 (`page`, `pageSize`, `type` ngoài danh sách, `dateFrom`/`dateTo` sai định dạng, `dateTo` < `dateFrom`); 401; 403 (`FORBIDDEN` Staff, `STORE_NOT_SELECTED`).

#### GET /api/audit-logs, GET /api/audit-logs/{id} (UC-28, BR-47..52)
- Quyền: Admin/SuperAdmin; Staff: 403 `FORBIDDEN` (chính lần gọi được ghi audit nhóm Security). Không ghi audit khi thành công.
- Phạm vi (BR-52, do server quyết định): Admin cần cửa hàng đang chọn (`STORE_NOT_SELECTED` nếu chưa) và chỉ thấy dòng có `storeId` = cửa hàng của token. SuperAdmin thấy dòng của cửa hàng đang chọn (nếu có), cộng dòng `storeId = null` và dòng nhóm `Security`/`System` mức `Warning`/`Error` của mọi cửa hàng; không cần chọn cửa hàng. Với dòng thuộc cửa hàng SuperAdmin không được gán (`user_stores`): `entityId`, `message`, `changes`, `path` trả null và `search` không khớp `entityId` của dòng đó. Dòng ngoài phạm vi: danh sách không có, chi tiết 404.
- Query GET danh sách (tùy chọn): `from`, `to` (ISO 8601, gồm cả hai đầu; không gửi `from` = 24 giờ gần nhất); `username` (chứa chuỗi, không phân biệt hoa/thường, kể cả tên gõ sai khi đăng nhập); `group` (`Auth|Account|Staff|Store|Catalog|Invoice|Stock|Security|System`); `result` (`Success|Failure`); `level` (`Info|Warning|Error`); `source` (`Web|App`); `search` (chứa chuỗi trong `errorCode` hoặc `entityId`); `page`, `pageSize` (mặc định 20, tối đa 100). Sắp xếp mới nhất trước.
- Response 200 danh sách: `{ items: [ { id, createdAt, userId, username, userRole, storeId, source, action, actionGroup, actionText, entityType, entityId, result, level, httpStatus, errorCode, message } ], page, pageSize, totalItems, totalPages }`.
- Response 200 chi tiết: các trường trên cộng `ip`, `userAgent`, `changes` (object, vd `{"sale_price":{"old":5000,"new":6000}}`, hoặc null), `correlationId`, `httpMethod`, `path`, `durationMs`.
- Lỗi: 422 (`page`, `pageSize`, `group`/`result`/`level`/`source` ngoài danh sách, `from`/`to` sai định dạng, `to` < `from`); 404 (chi tiết ngoài phạm vi); 401; 403.
- `POST|PUT|PATCH|DELETE` trên `/api/audit-logs` và `/api/audit-logs/{id}` trả 405 `METHOD_NOT_ALLOWED` (kèm header `Allow: GET`); nhật ký không sửa/xóa qua API (BR-51).

## 11. Liên hệ với audit_logs (02 mục 8b)

- `audit_logs.error_code` lưu đúng `code` ở mục 4; `http_status` lưu mã HTTP.
- `level`: 4xx = `Warning`, 5xx (`INTERNAL`) = `Error`; thành công = `Info`.
- `action_group`: `CROSS_STORE_ACCESS`, `FORBIDDEN`, `AUTH_INVALID`, `ACCOUNT_LOCKED` = `Security` (hoặc `Auth` cho đăng nhập); `UNAUTHENTICATED`, `TOKEN_VERSION_MISMATCH` (action `security.unauthenticated`) = `Security`; `INTERNAL` = `System`; các lỗi khác theo nhóm nghiệp vụ của endpoint. `STORE_INACTIVE` không thuộc `Security`: ghi theo nhóm và tên thao tác của endpoint (Staff đăng nhập cửa hàng ngưng: `Auth`; ghi trên `/api/products`, `/api/categories`: `Catalog`).
- Nhóm `System` chỉ dành cho 5xx (`INTERNAL`). Mọi GET đọc có tên thao tác để dòng lỗi 4xx ghi `<tên> thất bại`: `/api/audit-logs` (`audit.list` "Xem nhật ký thao tác", `audit.detail`, nhóm `Security`), `/api/stock-movements` (`stock.list` "Xem sổ tồn", `Stock`), `/api/catalog/sync` (`catalog.sync`, `Catalog`), `/api/dashboard` (`dashboard.view`, `Invoice`), `/api/invoices` (`invoice.list` "Xem danh sách hóa đơn", `invoice.detail`, `Invoice`), `/api/products` (`product.list`, `product.mine`, `product.detail`, `Catalog`), `/api/categories` (`catalog.category_list`), `/api/units` (`catalog.unit_list`), `/api/staff` (`staff.list`, `Staff`), cấu hình cân (`store.scale_view`, `Store`), `/api/admin/stores` (`store.list` "Xem danh sách cửa hàng", `store.admin_list` "Xem quản trị viên cửa hàng", `Store`), `/api/me` (`auth.me` "Xem thông tin phiên", `Auth`), GET tải ảnh sản phẩm (`product.image.view` "Tải ảnh sản phẩm", `Catalog`). 403 `STORE_NOT_SELECTED` ghi theo nhóm và tên thao tác của endpoint, không vào `Security`. Request 405 hoặc không khớp route (404) ghi nhóm `Security`, action `security.method_not_allowed` / `security.route_not_found`.

## Câu hỏi mở

- T-403 (tự chọn): dashboard chỉ cho Admin/SuperAdmin (có doanh thu); `invoiceCount` tính cả hóa đơn đã hủy.

- `PUT /api/admin/stores/{id}` nhận `storeCode` tùy chọn và trả 422 nếu khác giá trị hiện tại (thay vì bỏ qua).
- T-301..T-304 (tự chọn khi chủ dự án vắng, cần xác nhận): (1) `stock=low` gồm cả hết hàng (`<= 5` bao hàm `<= 0`), chỉ tính sản phẩm đang theo dõi tồn. (2) Tạo sản phẩm với `trackStock=false` thì tồn lưu 0 dù gửi `stockQty`. (3) PUT của Admin: không gửi `costPrice` thì giữ nguyên, gửi `null` tường minh thì xóa (tránh mất dữ liệu). (4) Tra cứu `barcode` so khớp đúng từng ký tự (chỉ `code` không phân biệt hoa/thường); tìm kiếm `search` thì không phân biệt. (5) Tổng số tem mỗi lần in tối đa 2000. (6) Tra cứu: chỉ 404/422 của endpoint lookup bỏ qua audit Failure; 401/403 vẫn ghi. (7) Tem của cửa hàng khác trả 422 `LABEL_OTHER_STORE` với `errors.storeCode`.
