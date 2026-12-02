# Thiết kế DB – PostgreSQL 16

Chủ sở hữu: db. Người đọc: backend-dev, tester. Nguồn: docs/01-nghiep-vu.md (BR-xx, UC-xx), docs/tasks.md (T-102; nội dung nhóm danh mục/sản phẩm T-103 và hóa đơn đã gộp ở đây để migration một lần).

## 0. Quy ước chung
- Bảng/cột snake_case, bảng số nhiều. PK `id bigint generated always as identity`. Mọi bảng có `created_at`, `updated_at timestamptz not null default now()` (UTC; `updated_at` do EF gán khi sửa).
- Tiền `numeric(18,2)` (luôn là số nguyên VND, check `= trunc(x)`); số lượng `integer` (MVP không bán theo cân, BR-36).
- Enum lưu `varchar` + check (EF `HasConversion<string>()`), không dùng kiểu enum của PG để migration dễ.
- Extension: `unaccent`, `pg_trgm`. Hàm bọc bất biến để đánh chỉ mục:
```sql
create extension if not exists unaccent;
create extension if not exists pg_trgm;
create function f_unaccent(text) returns text language sql immutable parallel safe strict
as $$ select public.unaccent('public.unaccent', $1) $$;
```
- Unique không phân biệt hoa/thường: dùng chỉ mục hàm `lower(col)` (không dùng citext). EF: `HasIndex(...).HasDatabaseName(...)` + `migrationBuilder.Sql` cho phần hàm.
- "Bảng nghiệp vụ" = có `store_id not null`: categories, units, products, stock_movements, invoices, invoice_items, store_counters. Nhóm tài khoản (stores, users, user_stores, tokens, staff_transfers) và audit_logs (mục 11) không áp bộ lọc `store_id` toàn cục, kiểm quyền tường minh ở service.

## 1. ERD
```mermaid
erDiagram
    stores ||--o{ user_stores : "Admin/SuperAdmin được gán"
    users  ||--o{ user_stores : ""
    stores ||--o{ users : "Staff thuộc 1 cửa hàng (store_id)"
    users  ||--o{ refresh_tokens : ""
    users  ||--o{ password_reset_tokens : ""
    users  ||--o{ staff_transfers : ""
    stores ||--o{ staff_transfers : "from/to"
    stores ||--o{ categories : ""
    stores ||--o{ units : ""
    stores ||--o{ products : ""
    stores ||--o{ store_counters : ""
    categories ||--o{ products : ""
    units ||--o{ products : ""
    products ||--o{ stock_movements : "sổ tồn"
    invoices ||--o{ stock_movements : "ref"
    stores ||--o{ invoices : ""
    users  ||--o{ invoices : "seller"
    invoices ||--|{ invoice_items : ""
    products ||--o{ invoice_items : "snapshot"
    stores {
        bigint id PK
        varchar store_code UK
        varchar name
        boolean is_active
        varchar color "#RRGGBB"
        boolean scale_enabled "mã cân"
        char scale_prefix "20..29"
        smallint scale_price_unit "1|10|100"
    }
    users {
        bigint id PK
        varchar username UK
        varchar email UK
        varchar role "SuperAdmin|Admin|Staff"
        bigint store_id FK "chỉ Staff"
        boolean can_manage_products
        varchar status "Active|Locked"
        int token_version
        bigint last_store_id FK
    }
    user_stores {
        bigint id PK
        bigint user_id FK
        bigint store_id FK
    }
    products {
        bigint id PK
        bigint store_id FK
        varchar code "SP000001"
        varchar barcode
        numeric sale_price
        int stock_qty
        boolean is_deleted
        int version
        varchar approval_status "Pending|Approved|Rejected"
        bigint reviewed_by FK
        timestamptz reviewed_at
        varchar reject_reason
        varchar scale_code "5 số, hàng cân"
        varchar image_path
        varchar image_thumb_path
        uuid client_request_id
        timestamptz catalog_updated_at "mốc đồng bộ gia tăng"
        date expiry_date "hạn sử dụng, null = không có hạn"
        boolean is_live "gen: chưa xóa và không Rejected"
    }
    invoices {
        bigint id PK
        bigint store_id FK
        varchar invoice_no
        uuid client_request_id
        numeric total_amount
        varchar status "Completed|Cancelled"
    }
    invoice_items {
        bigint id PK
        bigint invoice_id FK
        bigint product_id FK
        varchar product_name "snapshot"
        numeric unit_price "snapshot"
        int quantity
        boolean is_scale_item "dòng từ tem cân"
    }
    stock_movements {
        bigint id PK
        bigint store_id FK
        bigint product_id FK
        varchar movement_type "Initial|Sale|SaleCancel|Adjust"
        int quantity_delta
        int qty_before
        int qty_after
        bigint ref_id "invoice"
    }
    audit_logs {
        bigint id PK
        timestamptz created_at PK "partition"
        bigint user_id "không FK"
        bigint store_id "không FK"
        varchar action
        varchar result
        varchar error_code
        varchar correlation_id
    }
    store_counters {
        bigint id PK
        bigint store_id FK
        varchar counter_key
        int last_value
    }
```
Ghi chú: mọi FK từ bảng nghiệp vụ tới bảng nghiệp vụ khác là FK tổng hợp `(store_id, x_id)` (mục 4), ERD chỉ vẽ ở mức quan hệ.

## 2. Nhóm tài khoản và cửa hàng (T-102)

### 2.1 stores
| Cột | Kiểu | Null | Mặc định | Ghi chú |
|---|---|---|---|---|
| id | bigint identity | N | | PK |
| store_code | varchar(10) | N | | check `~ '^[A-Z0-9]{2,10}$'`; không sửa sau khi tạo (BR-02; chặn ở API, thêm trigger `before update` raise nếu đổi) |
| name | varchar(200) | N | | |
| address | varchar(300) | Y | | |
| phone | varchar(20) | Y | | |
| is_active | boolean | N | true | false = ngưng hoạt động (BR-44) |
| color | varchar(7) | N | '#D97757' | màu nhận diện cửa hàng (chấm màu + dải màu đầu trang, vòng 4); gợi ý 6 màu: #D97757 #6A9BCC #788C5D #C46686 #2E9191 #6B4D9E; check `~ '^#[0-9A-Fa-f]{6}$'`; SuperAdmin chọn khi tạo, sửa được |
| scale_enabled | boolean | N | false | bật giải mã tem cân (BR-57, UC-32) |
| scale_prefix | char(2) | N | '20' | tiền tố tem cân; check `~ '^2[0-9]$'` (BR-53) |
| scale_price_unit | smallint | N | 1 | đơn vị giá của giá trị 5 số trên tem; check in (1,10,100) |
| created_by_user_id | bigint | Y | | FK users(id); null cho cửa hàng đầu tiên/seed |
| created_at, updated_at | timestamptz | N | now() | |

Cấu hình mã cân nằm ngay trên `stores` (3 cột, 1 cửa hàng = 1 cấu hình, không cần bảng riêng). Quyền sửa 3 cột này khác quyền sửa tên/màu cửa hàng (SuperAdmin): Admin/SuperAdmin của cửa hàng đó đều sửa được (BR-57), nên API dùng endpoint riêng `PUT /stores/current/scale-settings` thay vì chung endpoint quản trị cửa hàng. Đổi cấu hình ghi audit (`store.scale_config`, có `changes` trước/sau). API trả cấu hình kèm gói đồng bộ offline (BR-65).

Index: `uq_stores_store_code` unique `(lower(store_code))`. Unique `(id)` có sẵn từ PK.

### 2.2 users
| Cột | Kiểu | Null | Mặc định | Ghi chú |
|---|---|---|---|---|
| id | bigint identity | N | | PK |
| username | varchar(50) | N | | duy nhất toàn hệ thống, không phân biệt hoa/thường (BR-09) |
| email | varchar(255) | Y | | bắt buộc với Admin/SuperAdmin, duy nhất không phân biệt hoa/thường (BR-46) |
| password_hash | varchar(255) | N | | băm (ASP.NET Identity PasswordHasher) |
| full_name | varchar(100) | N | | |
| role | varchar(20) | N | | check in ('SuperAdmin','Admin','Staff') |
| is_admin | boolean | N | generated always as (role <> 'Staff') stored | dùng cho FK ở user_stores |
| store_id | bigint | Y | | FK stores(id). Chỉ Staff có giá trị (cửa hàng hiện tại, BR-45) |
| can_manage_products | boolean | N | false | chỉ có nghĩa với Staff |
| status | varchar(10) | N | 'Active' | check in ('Active','Locked'); không xóa user (BR-26) |
| must_change_password | boolean | N | true | CH-11 |
| failed_login_count | int | N | 0 | BR-38 |
| lockout_until | timestamptz | Y | | khóa tạm 15 phút |
| token_version | int | N | 1 | tăng khi khóa, đổi/đặt lại mật khẩu, chuyển cửa hàng, gỡ gán; access token mang claim `ver`, lệch thì 401 (UC07-1, UC26-2) |
| last_store_id | bigint | Y | | FK stores(id); cửa hàng dùng gần nhất, đánh dấu ở màn chọn (CH-24) |
| created_by_user_id | bigint | Y | | FK users(id) |
| created_at, updated_at | timestamptz | N | now() | |

Ràng buộc:
- `ck_users_staff_store`: `(role = 'Staff' and store_id is not null) or (role <> 'Staff' and store_id is null)`.
- `ck_users_admin_email`: `role = 'Staff' or email is not null`.
- `ck_users_flag_staff`: `role = 'Staff' or can_manage_products = false`.
- Unique `(id, is_admin)` (đích FK của user_stores).
Index: `uq_users_username` unique `(lower(username))`; `uq_users_email` unique `(lower(email)) where email is not null`; `ix_users_store` `(store_id) where store_id is not null` (danh sách nhân viên).

### 2.3 user_stores (gán Admin/SuperAdmin – cửa hàng, N-N)
| Cột | Kiểu | Null | Mặc định | Ghi chú |
|---|---|---|---|---|
| id | bigint identity | N | | PK |
| user_id | bigint | N | | |
| is_admin | boolean | N | true | check `is_admin`; cùng FK `(user_id, is_admin)` -> users(id, is_admin) nên Staff không thể bị gán vào bảng này |
| store_id | bigint | N | | FK stores(id) |
| assigned_by_user_id | bigint | Y | | FK users(id) |
| created_at, updated_at | timestamptz | N | now() | |

Unique `(user_id, store_id)`; index `(store_id)`. Gỡ Admin = xóa dòng (vật lý) trong cùng transaction với tăng `users.token_version` và thu hồi refresh token cửa hàng đó. Kiểm tra BR-40/BR-46 (admin/superadmin cuối): trong transaction `select ... from stores where id=@s for update` rồi đếm Admin Active còn lại; SuperAdmin cuối thì khóa bằng `pg_advisory_xact_lock(1)`.

### 2.4 refresh_tokens
id; `user_id` FK users (on delete cascade không dùng, user không bị xóa); `store_id` bigint null FK stores (cửa hàng đang chọn khi cấp; null trước khi chọn); `token_hash char(64)` N (SHA-256 hex, không lưu token rõ); `expires_at` timestamptz N (30 ngày, BR-39); `revoked_at` null; `replaced_by_id` null FK refresh_tokens(id) (xoay vòng); `created_at`, `updated_at`.
Unique `(token_hash)`; index `(user_id) where revoked_at is null`.

### 2.5 password_reset_tokens (UC-05)
id; `user_id` FK; `token_hash char(64)` N unique; `expires_at` N (now + 30 phút); `used_at` null (dùng một lần); `created_at`, `updated_at`. Index `(user_id)`.

### 2.6 staff_transfers (bản ghi chuyển Staff, BR-45)
id; `user_id` FK users N; `from_store_id` FK stores N; `to_store_id` FK stores N; `transferred_by_user_id` FK users N; `created_at`, `updated_at`. Check `from_store_id <> to_store_id`. Index `(user_id, created_at desc)`. Transaction chuyển: kiểm Admin có cả hai cửa hàng trong user_stores, đích `is_active`; `update users set store_id=@to, can_manage_products=false, token_version=token_version+1`; thu hồi refresh token; insert dòng này. Hóa đơn cũ không đổi (`invoices.seller_name` là snapshot).

## 3. Nhóm danh mục, sản phẩm, tồn

### 3.1 categories và units (cấu trúc giống nhau; units: `name varchar(30)`)
| Cột | Kiểu | Null | Mặc định | Ghi chú |
|---|---|---|---|---|
| id | bigint identity | N | | PK |
| store_id | bigint | N | | FK stores(id) |
| name | varchar(100) | N | | |
| note | varchar(300) | Y | | chỉ categories |
| is_deleted | boolean | N | false | BR-22 |
| deleted_at | timestamptz | Y | | |
| deleted_by | bigint | Y | | FK users(id) |
| created_at, updated_at | timestamptz | N | now() | |

Unique `(store_id, id)` (đích FK tổng hợp). Unique một phần `uq_categories_name` `(store_id, lower(btrim(name))) where not is_deleted` (BR-09; units tương tự). Check `is_deleted = (deleted_at is not null)`.

### 3.2 products
| Cột | Kiểu | Null | Mặc định | Ghi chú |
|---|---|---|---|---|
| id | bigint identity | N | | PK |
| store_id | bigint | N | | FK stores(id) |
| code | varchar(8) | N | | check `~ '^SP[0-9]{6}$'`, chữ hoa; sinh từ store_counters (mục 5.1); không sửa (trigger chặn update code) |
| barcode | varchar(14) | Y | | check `~ '^[A-Za-z0-9]{6,14}$'` (không có `:`, BR-03/UC19-7) |
| name | varchar(200) | N | | |
| category_id | bigint | N | | FK tổng hợp |
| unit_id | bigint | N | | FK tổng hợp |
| sale_price | numeric(18,2) | N | | check `>= 0 and = trunc(sale_price)` |
| cost_price | numeric(18,2) | Y | | check `>= 0 and = trunc(...)`; API không trả cho Staff (BR-14) |
| stock_qty | integer | N | 0 | được âm (BR-18), không check >= 0 |
| track_stock | boolean | N | true | BR-16 |
| version | integer | N | 1 | EF concurrency token, chỉ tăng khi sửa thông tin sản phẩm (UC11-4); trừ tồn bằng SQL không đụng `version` |
| created_by | bigint | Y | | FK users(id) |
| approval_status | varchar(10) | N | 'Approved' | check in ('Pending','Approved','Rejected') (BR-58). Dòng có sẵn trước vòng 8 tự thành Approved nhờ default. Admin/SuperAdmin tạo: Approved; Staff tạo: Pending (service gán, DB không biết vai trò) |
| reviewed_by | bigint | Y | | FK users(id): Admin duyệt/từ chối |
| reviewed_at | timestamptz | Y | | giờ duyệt/từ chối |
| reject_reason | varchar(300) | Y | | bắt buộc khi Rejected (BR-61) |
| scale_code | varchar(5) | Y | | mã hàng cân (PLU) 5 chữ số, check `~ '^[0-9]{5}$'` (BR-56) |
| image_path | varchar(300) | Y | | đường dẫn tương đối ảnh chuẩn hóa (mục 3.4) |
| image_thumb_path | varchar(300) | Y | | đường dẫn tương đối ảnh nhỏ 200 px |
| client_request_id | uuid | Y | | idempotency khi tạo SP (BR-05b); null với dòng cũ/seed |
| catalog_updated_at | timestamptz | N | clock_timestamp() | mốc đồng bộ gia tăng offline (mục 3.5), trigger tự đặt |
| expiry_date | date | Y | null | hạn sử dụng (GĐ11, BR-74): NGÀY LỊCH Việt Nam, null = không có hạn. Check `ck_products_expiry_range`: `expiry_date is null or expiry_date between date '2000-01-01' and date '2099-12-31'`. Không index. Lý do không dùng timestamptz: mục 9d |
| is_live | boolean | N | generated always as (`not is_deleted and approval_status <> 'Rejected'`) stored | "còn hiệu lực": tra cứu/bán/unique chỉ xét dòng này (BR-04d, BR-61). EF: `HasComputedColumnSql(..., stored: true)`, chỉ đọc |
| is_deleted, deleted_at, deleted_by | | | false | như categories |
| created_at, updated_at | timestamptz | N | now() | |

Check thêm:
- `ck_products_approval`: Pending thì `reviewed_by/reviewed_at/reject_reason` đều null; Approved thì `reject_reason` null và `(reviewed_by is null) = (reviewed_at is null)` (Admin tạo thẳng: cả hai null; Pending rồi duyệt: cả hai có); Rejected thì `reviewed_by`, `reviewed_at` not null và `btrim(reject_reason) <> ''`.
- `ck_products_scale_nostock`: `scale_code is null or not track_stock` (BR-56). Khi gán `scale_code` cho SP đang `track_stock` và tồn <> 0, service phải tắt `track_stock` kèm dòng sổ `Adjust` đưa tồn về 0 (BR-16a) trong cùng transaction.
- `ck_products_image`: `(image_path is null) = (image_thumb_path is null)`.
- Trigger `products_approval_guard` (before update of approval_status): chỉ `Pending` được chuyển trạng thái; Approved/Rejected là cuối (không "duyệt lại", BR-61). Service duyệt/từ chối bằng một lệnh nguyên tử `update products set approval_status=@x, reviewed_by=..., reviewed_at=now(), reject_reason=... where store_id=@s and id=@id and approval_status='Pending'`; 0 dòng bị sửa = "Sản phẩm không ở trạng thái chờ duyệt" (UC29-10, hai Admin đồng thời, không cần khóa thêm). Duyệt hàng loạt: lặp lệnh trên theo `id` tăng dần trong 1 transaction, báo riêng dòng thất bại.

Ràng buộc/index (vòng 8 đổi mọi điều kiện `not is_deleted` thành `is_live` để sản phẩm Rejected giải phóng mã như xóa mềm, BR-61; mọi truy vấn tra cứu phải viết `is_live`, đúng chữ này, thì planner mới dùng được index một phần):
- `uq_products_store_code` unique `(store_id, code) where is_live` (tra `code`).
- `uq_products_store_barcode` unique `(store_id, barcode) where barcode is not null and is_live` (chủ dự án vòng 3: sản phẩm đã xóa mềm được phép trùng mã/barcode với sản phẩm mới; vòng 8: Rejected cũng vậy, UC29-7).
- `uq_products_store_scale` unique `(store_id, scale_code) where scale_code is not null and is_live` (BR-56, UC32-2; cửa hàng khác dùng cùng mã được). Trùng 23505 -> "Mã hàng cân đã dùng cho sản phẩm X".
- `uq_products_store_request` unique `(store_id, client_request_id) where client_request_id is not null` (BR-05b). Cố ý KHÔNG lọc `is_live`: gửi lại cùng `client_request_id` luôn ra đúng sản phẩm đã tạo (kể cả khi nó vừa bị từ chối/xóa) thay vì tạo bản ghi thứ hai. Cách xử lý như hóa đơn (5.2): bắt 23505, đọc lại theo `client_request_id` và trả bản ghi cũ (HTTP 200/201 như lần đầu). Vì `code` cấp từ `store_counters` trong cùng transaction nên lần tạo trùng bị rollback, số được trả lại (không lỗ hổng).
- `ix_products_sync` `(store_id, catalog_updated_at, id)` KHÔNG partial (cần cả dòng xóa/từ chối làm "tombstone", mục 3.5).
- `ix_products_pending` `(store_id, created_at) where approval_status = 'Pending' and not is_deleted` (bộ lọc "Chờ duyệt" + số trên Tổng quan: `select count(*)` index-only).
- `ix_products_creator` `(store_id, created_by, created_at desc) where created_by is not null` (màn "Tôi đã tạo" của Staff, gồm cả Rejected).
- QR không trỏ nhầm khi mã bị dùng lại: (a) `code` sinh từ `store_counters` chỉ tăng, không bao giờ cấp lại cho cửa hàng đó (rollback mới trả số, và số đó chưa từng gắn với dòng nào đã commit); trigger chặn sửa `code` nên không có đường gán lại `code` cũ; (b) mọi tra cứu `code`/`barcode` đều có `not is_deleted` (BR-04) nên tem của sản phẩm đã xóa ra "Không tìm thấy sản phẩm", không bao giờ ra sản phẩm khác; (c) tem QR chỉ chứa `store_code:code` nên việc `barcode` bao bì bị dùng lại không ảnh hưởng tem; (d) khôi phục sản phẩm xóa mềm (BR-25) cập nhật `is_deleted=false` có thể vi phạm unique một phần nếu barcode đã gắn cho sản phẩm khác: bắt 23505, báo trùng; (e) hóa đơn/sổ tồn tham chiếu `product_id` (không phải `code`) nên không nhập nhằng.
- `uq_products_store_id_id` unique `(store_id, id)`.
- FK tổng hợp `(store_id, category_id) -> categories(store_id, id)`, `(store_id, unit_id) -> units(store_id, id)`, `on delete restrict`.
- `ix_products_list` `(store_id, category_id, name) where is_live` (danh sách/lọc danh mục; Pending hiện cùng danh sách thường với nhãn, BR-59; Rejected không hiện, Admin xem qua truy vấn riêng nếu cần).
- `ix_products_name_trgm` GIN `(f_unaccent(lower(name)) gin_trgm_ops) where is_live` (tìm không dấu, UC14-4; điều kiện tìm: `store_id = @s and is_live and f_unaccent(lower(name)) like '%' || f_unaccent(lower(@q)) || '%'`, planner kết hợp với `store_id` bằng filter).
- `ix_products_low_stock` `(store_id, stock_qty) where is_live and track_stock` (lọc hết/âm/sắp hết; hàng cân `track_stock=false` tự loại).
- EF: không đưa `stock_qty` vào lệnh UPDATE khi sửa sản phẩm (đặt `IsModified = false` hoặc dùng `ExecuteUpdate`), tránh ghi đè tồn đang bị trừ song song.

### 3.3 stock_movements (sổ tồn, thay stock_adjustments; BR-20, BR-20a, BR-20b, UC-27)
Chỉ thêm: trigger `before update or delete` ném lỗi (dùng `trg_append_only()` ở mục 8b); khuyến nghị role app chỉ `select, insert`. Sửa sai bằng dòng Adjust mới. Lưu vĩnh viễn (CH-30). Mọi thay đổi `products.stock_qty` của sản phẩm `track_stock` phải kèm đúng 1 dòng ở đây, cùng transaction. Sản phẩm `track_stock` tắt: không ghi sổ. Dòng sổ giữ nguyên khi sản phẩm xóa mềm (FK không ràng buộc `is_deleted`).
| Cột | Kiểu | Null | Ghi chú |
|---|---|---|---|
| id | bigint identity | N | PK |
| store_id | bigint | N | |
| product_id | bigint | N | FK tổng hợp `(store_id, product_id) -> products(store_id, id)` |
| movement_type | varchar(20) | N | check in ('Initial','Sale','SaleCancel','Adjust') (khớp UC23-1/UC27) |
| quantity_delta | integer | N | âm khi bán, dương khi hủy/điều chỉnh tăng; check `<> 0` (UC23-5: tồn không đổi thì không ghi) |
| qty_before | integer | N | |
| qty_after | integer | N | check `qty_after = qty_before + quantity_delta` |
| ref_type | varchar(20) | Y | 'Invoice' hoặc null (Initial/Adjust) |
| ref_id | bigint | Y | `invoices.id` (Sale và SaleCancel đều trỏ hóa đơn gốc); check `(ref_type is null) = (ref_id is null)` |
| reason | varchar(300) | Y | bắt buộc khi Adjust (check `movement_type <> 'Adjust' or btrim(reason) <> ''`) |
| created_by | bigint | N | FK users(id): người thực hiện (người bán, Admin điều chỉnh/hủy) |
| created_at, updated_at | timestamptz | N | |
Ràng buộc thêm: `uq_sm_sale_once` unique `(store_id, ref_id, product_id, movement_type) where ref_type = 'Invoice'` bảo đảm BR-20b (một dòng Sale và một dòng SaleCancel cho mỗi sản phẩm trong một hóa đơn).
Index theo bộ lọc UC-27: `ix_sm_product` `(store_id, product_id, created_at desc, id desc)` (tab Lịch sử tồn của 1 sản phẩm); `ix_sm_time` `(store_id, created_at desc, id desc)` (sổ toàn cửa hàng, mặc định 30 ngày); `ix_sm_type` `(store_id, movement_type, created_at desc)`; `ix_sm_user` `(store_id, created_by, created_at desc)`; `ix_sm_ref` `(store_id, ref_type, ref_id)` (lọc/mở theo mã hóa đơn: tra `invoice_no` ra `invoices.id` qua `uq_invoices_store_no` rồi tìm ở đây). Màn hình join thêm `products` (kể cả đã xóa mềm, hiển thị nhãn "Đã xóa"), `invoices.invoice_no`, `users.full_name`.
Quyền: chỉ Admin/SuperAdmin (cửa hàng đang chọn); Staff 403 (UC27-8); lọc `store_id` bằng global filter như bảng nghiệp vụ khác.
Ghi sổ: Initial khi tạo sản phẩm có tồn > 0 (BR-21); Sale khi lưu hóa đơn (gộp theo sản phẩm, BR-20b); SaleCancel khi hủy (một dòng đối ứng cho từng sản phẩm); Adjust khi điều chỉnh thủ công (`select stock_qty ... for update`, bỏ qua nếu tồn mới = tồn cũ). `qty_after` lấy từ `returning stock_qty` của lệnh trừ tồn, `qty_before = qty_after - quantity_delta` (dòng sản phẩm đang bị khóa nên chính xác). Bất biến (UC27-5): với sản phẩm luôn `track_stock`, `stock_qty = sum(quantity_delta)` và bằng `qty_after` của dòng mới nhất; test đối chiếu sau mọi kịch bản ở 5.3.

### 3.4 Ảnh sản phẩm (UC-31, BR-69..71): lưu tệp ở đâu
Quyết định: ảnh KHÔNG vào DB (BR-69); mỗi sản phẩm tối đa 1 ảnh nên chỉ thêm 2 cột đường dẫn vào `products`, không tạo bảng `product_images`.
- Thư mục gốc cấu hình `Storage:RootPath`: dev/test `d:\Project\grocery-store\storage\product-images` (đường dẫn tương đối `./storage/product-images` so với thư mục chạy API; thêm `storage/` vào `.gitignore`; docker-compose gắn volume nếu API chạy trong container). Test dùng thư mục tạm riêng mỗi lần chạy.
- Đường dẫn lưu trong DB là TƯƠNG ĐỐI so với thư mục gốc, dùng dấu `/`, không chứa tên tệp người dùng: `{store_id}/{product_id}/{guid}.jpg` (chuẩn hóa, cạnh dài 1024 px) và `{store_id}/{product_id}/{guid}_t.jpg` (thumbnail 200 px). Cả hai luôn JPEG (server chuẩn hóa mọi PNG/WebP/HEIC-đã-đổi về JPEG chất lượng ~80%). `{guid}` mới sinh mỗi lần tải/thay ảnh nên URL/khóa đệm tự đổi (không cần cột version ảnh) và ghi tệp mới trước, đổi cột sau, xóa tệp cũ sau khi commit: lỗi giữa chừng chỉ để lại tệp mồ côi, không bao giờ để dòng DB trỏ tệp không tồn tại.
- Phục vụ qua API có xác thực, không cho web server tĩnh: `GET /api/products/{id}/image?size=thumb|full` đọc `store_id` từ token, tìm sản phẩm theo global filter cửa hàng (khác cửa hàng -> 404, UC31-8), rồi `File(stream)`. Tên thư mục `{store_id}` trong đường dẫn chỉ để dễ dọn dẹp, KHÔNG được dùng để cấp quyền. API không bao giờ nhận đường dẫn từ client (chống path traversal): chỉ đọc `image_path` từ DB.
- Tải ảnh là PATCH/PUT riêng sau khi lưu sản phẩm (BR-70): `update products set image_path=@p, image_thumb_path=@t, updated_at=now()`; KHÔNG tăng `version` (không phải thông tin sản phẩm cần chống ghi đè). Xóa ảnh = đặt cả hai cột null. Trigger `catalog_touch` bắt đổi `image_thumb_path` nên đồng bộ offline nhận được thumbnail mới (mục 3.5). Thay/xóa ghi audit `product.image.update|delete`, không ghi nội dung ảnh.
- Sản phẩm xóa mềm/Rejected: giữ nguyên tệp và cột (khôi phục/đối chiếu); dọn tệp mồ côi và tệp của SP đã xóa quá 12 tháng là việc thủ công sau MVP. Vòng 11: kho chính thức là Azure Blob Storage (BR-72), dev không có khóa Azure vẫn dùng ổ đĩa; hai nơi lưu dùng chung khóa `{store_id}/{product_id}/{guid}.jpg` qua lớp `IImageStorage`, DB thêm cột `image_storage` (mục 9c).

### 3.5 Đồng bộ gia tăng cho tra giá offline (UC-30, BR-65..68)
Vấn đề: `updated_at` đổi cả khi chỉ trừ tồn (EF/SQL bán hàng), nên dùng làm mốc sẽ kéo lại hàng loạt sản phẩm sau mỗi lần bán. Giải pháp: cột riêng `catalog_updated_at`, chỉ đặt lại khi thay đổi một trường nằm trong danh mục offline (BR-65), bằng trigger `products_catalog_touch` (before update, `clock_timestamp()`): `name`, `sale_price`, `barcode`, `scale_code`, `unit_id`, `approval_status`, `is_deleted`, `image_thumb_path`, `expiry_date` (GĐ11, mục 9d). Bán hàng (chỉ đổi `stock_qty`), đổi giá nhập, đổi tồn, `version` không làm đổi mốc. Đổi tên đơn vị: trigger `units_touch_products` (after update of name trên `units`) đặt lại mốc cho các sản phẩm dùng đơn vị đó. Danh mục (category) không có trong gói offline nên không cần.
- Tombstone: dòng xóa mềm/Rejected KHÔNG bị xóa vật lý nên tự có mốc khi đổi `is_deleted`/`approval_status`; API phân loại theo `is_live`: `true` -> mảng `upserts`, `false` -> mảng `removed_ids`. Khôi phục (BR-25) chuyển lại `is_live=true` nên quay về `upserts`. Dòng chưa từng live trước mốc (tạo rồi bị từ chối trước lần đồng bộ đầu) vô hại: nằm trong `removed_ids`, app bỏ qua id lạ. Vì dòng không bị xóa vật lý nên mọi `since` còn trong 7 ngày (BR-67) đều dùng được; quá 7 ngày app tải lại toàn bộ.
- Truy vấn gia tăng (mục 8, câu 7): `where store_id = @s and catalog_updated_at > @since order by catalog_updated_at, id limit @n` dùng `ix_products_sync`. Phân trang theo cặp `(catalog_updated_at, id)` để không mất dòng trùng mốc.
- Mốc `next_since` API trả cho app = `now() - 10 giây` tại lúc chạy truy vấn (KHÔNG phải `max(...)` của kết quả): transaction ghi đang chạy dở có thể commit sau khi truy vấn đọc xong dù mốc nhỏ hơn; lùi 10 giây tạo vùng chồng lấn, tải lại dòng cũ vô hại vì áp dụng theo id là idempotent. Lần đầu: `since` null -> tải mọi dòng `is_live` (dùng `ix_products_list`), `next_since` tính như trên.
- Gói trả về chỉ gồm cột trong BR-65 (không `cost_price`, `stock_qty`), kèm 3 cột cấu hình mã cân của `stores` (không cần mốc: nhỏ, luôn gửi).
- Global filter: named filter `"soft_delete"` chỉ loại `is_deleted`, KHÔNG loại Rejected (Staff cần thấy "Tôi đã tạo", Admin cần thấy bị từ chối). Mọi truy vấn tra cứu/bán/in tem/tìm tên/danh sách thường phải thêm `.Where(p => p.IsLive)`; test hạ tầng: Rejected không ra từ quét mã, tìm tên, thanh toán (BR-63), in tem.

## 4. Nhóm hóa đơn

### 4.1 invoices
| Cột | Kiểu | Null | Mặc định | Ghi chú |
|---|---|---|---|---|
| id | bigint identity | N | | PK |
| store_id | bigint | N | | FK stores(id) |
| invoice_no | varchar(20) | N | | check `~ '^HD[0-9]{8}-[0-9]{4,}$'` (BR-32; quá 9999/ngày thì tự dài ra) |
| business_date | date | N | | ngày giờ VN lúc bán: `(now() at time zone 'Asia/Ho_Chi_Minh')::date`, backend gán cùng giá trị dùng sinh số |
| seller_id | bigint | N | | FK users(id) (đơn, không tổng hợp: Staff có thể đã chuyển cửa hàng) |
| seller_name | varchar(100) | N | | snapshot họ tên người bán (UC26-4) |
| payment_method | varchar(10) | N | | check in ('Cash','Transfer') |
| total_amount | numeric(18,2) | N | | check `>= 0` và nguyên |
| cash_received | numeric(18,2) | N | | |
| change_amount | numeric(18,2) | N | | |
| status | varchar(10) | N | 'Completed' | check in ('Completed','Cancelled') |
| note | varchar(300) | Y | | |
| client_request_id | uuid | N | | BR-35 |
| cancelled_at | timestamptz | Y | | |
| cancelled_by | bigint | Y | | FK users(id) |
| cancel_reason | varchar(300) | Y | | |
| created_at, updated_at | timestamptz | N | now() | `created_at` = thời điểm bán |

Check:
- `ck_invoices_payment`: `(payment_method = 'Cash' and cash_received >= total_amount and change_amount = cash_received - total_amount) or (payment_method = 'Transfer' and cash_received = total_amount and change_amount = 0)` (BR-30).
- `ck_invoices_cancel`: `(status = 'Cancelled') = (cancelled_at is not null and cancelled_by is not null and btrim(cancel_reason) <> '')`.
Index:
- `uq_invoices_store_no` unique `(store_id, invoice_no)`; `uq_invoices_store_request` unique `(store_id, client_request_id)`; `uq_invoices_store_id_id` unique `(store_id, id)`.
- `ix_invoices_revenue` `(store_id, business_date) include (total_amount) where status = 'Completed'` (báo cáo doanh thu ngày; index-only).
- `ix_invoices_list` `(store_id, business_date desc, id desc)`; `ix_invoices_seller` `(store_id, seller_id, created_at desc)` (Staff xem của mình trong ngày).
Hóa đơn không sửa (BR-34): không có đường UPDATE ngoài hủy; có thể thêm trigger chặn đổi các cột tiền/dòng, không bắt buộc ở MVP.

### 4.2 invoice_items
| Cột | Kiểu | Null | Ghi chú |
|---|---|---|---|
| id | bigint identity | N | PK |
| store_id | bigint | N | |
| invoice_id | bigint | N | FK tổng hợp `(store_id, invoice_id) -> invoices(store_id, id)`, on delete restrict |
| product_id | bigint | N | FK tổng hợp `(store_id, product_id) -> products(store_id, id)` |
| product_code | varchar(8) | N | snapshot |
| product_name | varchar(200) | N | snapshot (BR-12) |
| unit_name | varchar(30) | N | snapshot |
| unit_price | numeric(18,2) | N | snapshot, check `>= 0` và nguyên |
| quantity | integer | N | check `between 1 and 9999` (BR-36) |
| line_total | numeric(18,2) | N | check `= quantity * unit_price` |
| is_scale_item | boolean | N | default false; dòng từ tem cân (BR-55): `unit_price` = thành tiền trên tem, check `ck_ii_scale_qty`: `not is_scale_item or quantity = 1`. Hóa đơn hiện nhãn "Hàng cân" theo cột này; dòng cũ mặc định false |
| created_at, updated_at | timestamptz | N | now() |

Index `(store_id, invoice_id)`; `(store_id, product_id)`. Tổng `invoices.total_amount = sum(line_total)` và >= 1 dòng do service bảo đảm trong transaction (DB không check được trực tiếp).

## 5. Bảng đếm và ghi đồng thời

### 5.1 store_counters
| Cột | Kiểu | Null | Ghi chú |
|---|---|---|---|
| id | bigint identity | N | PK |
| store_id | bigint | N | FK stores(id) |
| counter_key | varchar(30) | N | `product_code` hoặc `invoice:yyyyMMdd` (ngày VN) |
| last_value | integer | N | check `>= 0` |
| created_at, updated_at | timestamptz | N | |

Unique `(store_id, counter_key)`. Cấp số nguyên tử, một câu lệnh, không cần đọc trước:
```sql
insert into store_counters (store_id, counter_key, last_value)
values (@store, @key, 1)
on conflict (store_id, counter_key)
do update set last_value = store_counters.last_value + 1, updated_at = now()
returning last_value;
```
Dòng bị khóa đến hết transaction, nên các máy ghi cùng cửa hàng được xếp hàng, không trùng, và rollback thì số được trả lại (không lỗ hổng). Hệ quả: gọi bước này gần cuối transaction để giữ khóa ngắn. Khác cửa hàng không chặn nhau. `code = 'SP' || lpad(last_value::text, 6, '0')`; `invoice_no = 'HD' || yyyymmdd || '-' || lpad(last_value::text, 4, '0')`. Không dùng `max(code)+1` hay sequence (sequence có lỗ hổng và không theo cửa hàng).

### 5.2 Transaction thanh toán (UC-17), isolation READ COMMITTED
Mức isolation: READ COMMITTED (mặc định PG, EF Npgsql). Không cần SERIALIZABLE/REPEATABLE READ vì mọi điểm tranh chấp đã là một lệnh nguyên tử hoặc khóa dòng; tránh lỗi 40001 cần retry. Toàn bộ trong 1 transaction (`BeginTransactionAsync()`):
1. Sắp mục hàng theo `product_id` tăng dần (tránh deadlock khi hai giỏ trộn cùng sản phẩm).
2. Gộp các dòng giỏ cùng `product_id` thành một (cộng số lượng; `invoice_items` vẫn lưu từng dòng giỏ), rồi với từng sản phẩm, trừ tồn và đọc lại giá/tên trong cùng lệnh (kiểm BR-13, UC17-13: không có dòng trả về nghĩa là sản phẩm không thuộc cửa hàng, đã xóa hoặc bị Rejected -> lỗi "món không còn bán", rollback, BR-63). Sản phẩm `Pending` vẫn bán bình thường (BR-59). Dòng hàng cân (`is_scale_item`): giá do tem quyết định nên BỎ qua so `sale_price` (BR-55), `unit_price` = thành tiền tem, `quantity = 1`; sản phẩm hàng cân `track_stock=false` nên `case` giữ nguyên tồn và không ghi `stock_movements`; vẫn phải qua lệnh dưới để kiểm `is_live` và lấy snapshot tên/đơn vị:
```sql
update products
   set stock_qty = case when track_stock then stock_qty - @qty else stock_qty end
 where store_id = @store and id = @pid and is_live
returning code, name, sale_price, (select name from units u where u.store_id = products.store_id and u.id = unit_id);
```
   Không có điều kiện `stock_qty >= @qty` (BR-18 cho phép âm). Dòng bị khóa tới commit nên bán song song cộng dồn đúng. Giá lệch so với client thì rollback và trả giá mới (BR-13).
3. Cấp `invoice_no` (5.1, key `invoice:` + business_date).
4. Insert `invoices`, `invoice_items` (có snapshot) và `stock_movements` loại Sale, một dòng cho mỗi sản phẩm `track_stock` đã gộp (BR-20b; `ref_id` = id hóa đơn, `qty_after` lấy từ bước 2). Vi phạm `uq_invoices_store_request` (SQLSTATE 23505): rollback, đọc hóa đơn cũ theo `client_request_id` và trả lại (idempotent, BR-35; bấm đúp kể cả song song vẫn ra 1 hóa đơn vì bước 3 xếp hàng hai request).
5. Commit. Lỗi bất kỳ thì rollback: không trừ tồn, không tiêu số.
Hủy hóa đơn: transaction `select ... from invoices where store_id=@s and id=@id for update`, kiểm `status='Completed'`, cộng tồn lại (cùng thứ tự `product_id`, `case when track_stock`), ghi `stock_movements` loại SaleCancel (một dòng đối ứng cho mỗi sản phẩm, tính từ các dòng Sale của hóa đơn), đặt `Cancelled`.
Tạo sản phẩm: một transaction gồm cấp `code` (5.1) + insert (kèm `client_request_id`, `approval_status` theo vai trò, BR-58) + (nếu tồn > 0) movement Initial; 23505 trên `uq_products_store_barcode` -> lỗi BR-07, trên `uq_products_store_scale` -> "Mã hàng cân đã dùng", trên `uq_products_store_request` -> rollback rồi trả sản phẩm đã tạo theo `client_request_id` (idempotent, BR-05b).
Đăng ký SuperAdmin đầu tiên (BR-37): `pg_advisory_xact_lock(2)` rồi kiểm `not exists (select 1 from users)`.

### 5.3 Cách test đồng thời (Testcontainers PostgreSQL 16, không dùng InMemory)
- 20-50 task song song bán cùng 1 sản phẩm tồn 100: tồn cuối = 100 - tổng bán (có thể âm); mọi `invoice_no` khác nhau, liên tục 0001..N; không có lỗi 40001/deadlock.
- 2 task gửi cùng `client_request_id` song song và lặp lại: đúng 1 hóa đơn, cả hai nhận cùng `invoice_no`.
- 2 giỏ bán A+B và B+A song song: không deadlock.
- 20 task tạo sản phẩm song song trong cửa hàng A và B: `code` mỗi cửa hàng là SP000001..SP0000NN không trùng, không lỗ hổng; hai cửa hàng đếm độc lập.
- 2 task tạo cùng barcode: đúng 1 thành công, 1 lỗi trùng.
- Hủy hóa đơn song song 2 lần: tồn chỉ cộng 1 lần.
- Sau mọi kịch bản trên: với mỗi sản phẩm `stock_qty = tồn ban đầu + sum(quantity_delta)` và bằng `qty_after` của movement mới nhất; chuỗi movement liên tục (`qty_before` dòng sau = `qty_after` dòng trước).
- Giỏ có cùng sản phẩm ở 2 dòng (x2 và x1): đúng 1 dòng Sale -3 (BR-20b); hủy hóa đơn: đúng 1 dòng SaleCancel +3; `update`/`delete` trực tiếp trên stock_movements bị trigger chặn.
- Bán lỗi giữa chừng (vd sản phẩm thứ 2 không thuộc cửa hàng): không có movement, tồn không đổi.
- Xóa mềm sản phẩm rồi tạo mới trùng barcode: thành công; quét `store_code:code` cũ ra "Không tìm thấy", barcode ra sản phẩm mới; khôi phục sản phẩm cũ khi barcode đang bị dùng: lỗi trùng.

## 6. Cách ly dữ liệu giữa cửa hàng
Ba lớp phòng thủ:
1. DB: `store_id not null` trên mọi bảng nghiệp vụ; unique luôn dạng `(store_id, ...)` (code, barcode, invoice_no, client_request_id, tên danh mục/đơn vị); FK giữa bảng nghiệp vụ là FK tổng hợp `(store_id, id)` nên dòng của cửa hàng A không thể trỏ tới dòng của cửa hàng B (UC17-13 bị DB từ chối dù code API sót).
2. EF Core (backend-dev):
   - Interface `IStoreOwned { long StoreId }`, đặt cho mọi bảng nghiệp vụ. `ICurrentStore.StoreId` đọc từ claim `store_id` của token (BR-42), không bao giờ từ body/query/route.
   - Global query filter theo `StoreId == currentStore.StoreId`; EF Core 10 dùng named filter (`"tenant"` và `"soft_delete"` tách nhau) để chỉ bỏ filter xóa mềm khi cần mà không mất filter cửa hàng. Cấm `IgnoreQueryFilters()` không tên.
   - `SaveChanges` override: thực thể Added tự gán `StoreId` từ token; Modified/Deleted có `StoreId` khác token thì ném lỗi.
   - Khai báo FK tổng hợp: `HasForeignKey(x => new { x.StoreId, x.CategoryId }).HasPrincipalKey(c => new { c.StoreId, c.Id })`.
   - SQL thô (mục 5.2) luôn có `store_id = @store`. DTO nhận từ client không có trường `store_id`.
   - Người dùng nhóm tài khoản: endpoint kiểm tường minh `user_stores`/`users.store_id`; token cửa hàng đang chọn phải tồn tại trong `user_stores` (Admin) hoặc bằng `users.store_id` (Staff) và `stores.is_active` (BR-44).
3. Test (tester): với dữ liệu seed, dùng token Staff/Admin của A gọi mọi endpoint nghiệp vụ với id của bản ghi B: GET/PUT/DELETE theo id -> 404; danh sách không chứa dòng B; POST đổi trường tham chiếu (category_id, unit_id, product_id của B) -> 4xx, không tạo dòng; token gắn cửa hàng chưa được gán / đổi sang C không được gán -> 403. Thêm test hạ tầng: reflection kiểm mọi entity có `StoreId` đều có filter, và mọi FK nghiệp vụ là tổng hợp.
(Row-Level Security của PG là lớp thêm, chưa làm ở MVP.)

## 7. Dữ liệu seed (dev/test)
Chỉ dùng dev, nạp bằng `psql -v pwd_hash="'<hash>'" -f seed.sql` hoặc seeder C# (tạo hash bằng PasswordHasher, mật khẩu dev `Pass@1234`, `must_change_password=false`). Khớp mục 7 của 01.
```sql
insert into stores (store_code, name, color) values ('TH01','Tạp hóa A','#D97757'), ('TH02','Tạp hóa B','#6A9BCC');

insert into users (username, email, password_hash, full_name, role, store_id, can_manage_products, must_change_password) values
 ('root',  'root@example.test',   :pwd_hash, 'Super Admin', 'SuperAdmin', null, false, false),
 ('admin', 'admin@example.test',  :pwd_hash, 'Admin Chung', 'Admin',      null, false, false),
 ('admin2','admin2@example.test', :pwd_hash, 'Admin A',     'Admin',      null, false, false),
 ('nv1',  null, :pwd_hash, 'Nhân viên 1', 'Staff', (select id from stores where store_code='TH01'), false, false),
 ('nv2',  null, :pwd_hash, 'Nhân viên 2', 'Staff', (select id from stores where store_code='TH01'), true,  false),
 ('nvb1', null, :pwd_hash, 'Nhân viên B', 'Staff', (select id from stores where store_code='TH02'), false, false);

insert into user_stores (user_id, store_id)
select u.id, s.id from users u cross join stores s
where (u.username in ('root','admin')) or (u.username = 'admin2' and s.store_code = 'TH01');

insert into categories (store_id, name)
select s.id, n from stores s, unnest(array['Đồ uống','Bánh kẹo','Gia vị']) n where s.store_code = 'TH01';
insert into categories (store_id, name) select id, 'Đồ uống' from stores where store_code = 'TH02';
insert into units (store_id, name)
select s.id, n from stores s, unnest(array['chai','gói','lon','kg']) n;

-- Cửa hàng A: 3 sản phẩm theo 01 + 17 sản phẩm mẫu (tổng 20, mỗi sản phẩm có QR TH01:SPxxxxxx)
insert into products (store_id, code, name, category_id, unit_id, sale_price, cost_price, stock_qty, barcode)
select s.id, v.code, v.name,
  (select id from categories c where c.store_id = s.id and c.name = v.cat),
  (select id from units u where u.store_id = s.id and u.name = v.unit),
  v.price, v.cost, v.stock, v.barcode
from stores s, (values
 ('SP000001','Nước suối 500ml','Đồ uống','chai',5000,3500,100,null),
 ('SP000002','Mì gói','Bánh kẹo','gói',4500,3500,200,'8934563138164'),
 ('SP000003','Nước ngọt lon','Đồ uống','lon',12000,9000,50,null)) v(code,name,cat,unit,price,cost,stock,barcode)
where s.store_code = 'TH01';

insert into products (store_id, code, name, category_id, unit_id, sale_price, cost_price, stock_qty)
select s.id, 'SP' || lpad(g::text, 6, '0'), 'Sản phẩm mẫu ' || g,
  (select id from categories c where c.store_id = s.id order by c.id offset (g % 3) limit 1),
  (select id from units u where u.store_id = s.id and u.name = 'gói'),
  1000 * g, 700 * g, 10 * g
from stores s, generate_series(4, 20) g where s.store_code = 'TH01';

-- Cửa hàng B: cùng SP000001 và cùng barcode với A để test tách dữ liệu
insert into products (store_id, code, name, category_id, unit_id, sale_price, stock_qty, barcode)
select s.id, 'SP000001', 'Mì gói',
  (select id from categories where store_id = s.id and name = 'Đồ uống'),
  (select id from units where store_id = s.id and name = 'gói'), 5000, 50, '8934563138164'
from stores s where s.store_code = 'TH02';

-- Vòng 8: cấu hình mã cân (A bật, B tắt để test UC32-8). Không thêm sản phẩm mới: chuyển 3 sản phẩm mẫu SP000004..06 của A
-- (khớp DevSeeder.cs, chốt T-412; phải chạy TRƯỚC khối "Sổ tồn" vì sổ append-only): SP000004 Thịt heo (hàng cân, PLU 00123, track_stock tắt, giá/kg chỉ tham khảo, tồn 0 nên không có dòng Initial),
-- SP000005 Bánh quy (Pending, do nv2 tạo), SP000006 (Rejected, do nv2 tạo, admin từ chối, lý do 'Sai giá').
update stores set scale_enabled = true, scale_prefix = '20', scale_price_unit = 1 where store_code = 'TH01';
update products set name = 'Thịt heo', unit_id = (select id from units u where u.store_id = products.store_id and u.name = 'kg'),
  sale_price = 130000, cost_price = 100000, stock_qty = 0, track_stock = false, scale_code = '00123'
where code = 'SP000004' and store_id = (select id from stores where store_code = 'TH01');
update products set name = 'Bánh quy', created_by = (select id from users where username = 'nv2'), approval_status = 'Pending'
where code = 'SP000005' and store_id = (select id from stores where store_code = 'TH01');
update products set created_by = (select id from users where username = 'nv2'), approval_status = 'Rejected',
  reviewed_by = (select id from users where username = 'admin'), reviewed_at = now(), reject_reason = 'Sai giá'
where code = 'SP000006' and store_id = (select id from stores where store_code = 'TH01');

-- Sổ tồn: dòng Initial cho tồn đầu của seed
insert into stock_movements (store_id, product_id, movement_type, quantity_delta, qty_before, qty_after, created_by)
select p.store_id, p.id, 'Initial', p.stock_qty, 0, p.stock_qty, (select id from users where username = 'root')
from products p where p.stock_qty <> 0;

-- Đồng bộ bộ đếm với dữ liệu seed
insert into store_counters (store_id, counter_key, last_value)
select s.id, 'product_code', (select count(*) from products p where p.store_id = s.id)
from stores s;
```
Staff nv1 (cờ tắt), nv2 (cờ bật) thuộc A; nvb1 thuộc B; `root` và `admin` được gán A và B; `admin2` chỉ A. Tổng 20 sản phẩm của A (SP000001..SP000020) cho QR `TH01:SP0000nn`; vòng 8 không thêm sản phẩm mà chuyển SP000004 (Thịt heo, PLU 00123), SP000005 (Pending), SP000006 (Rejected, không còn tính live) nên A vẫn 20 dòng, 19 live, bộ đếm `product_code` = 20. Tem cân mẫu cho tester (A bật mã cân, B tắt): `2000123450001` = 45.000 đ Thịt heo; `2000123300009` = 30.000 đ; `2000123450009` sai check digit; `2000999450006` PLU chưa có; `2000123000008` giá 0. Mọi dòng seed trước đó tự là Approved. DB dev đang có sản phẩm test đã xóa mềm trùng `code` (SP000021..58, do test): truy vấn seed phải lọc `is_live` khi tìm theo `code`.

## 8. Truy vấn mẫu kiểm chứng index
Chạy `explain (analyze, buffers)` trên dữ liệu nhiều (vd 100k sản phẩm, 1 triệu dòng hóa đơn).
```sql
-- (1) Tra mã quét BR-04 (vòng 8): barcode trước (kèm biến thể UPC-A/EAN-13, BR-04b), không có thì code. Kỳ vọng: Index Scan uq_products_store_barcode / uq_products_store_code
-- @variants = text[] do app tính: {q}; q 12 số -> thêm '0'||q; q 13 số bắt đầu '0' -> thêm bỏ số 0 đầu
select id, code, name, sale_price, stock_qty, track_stock, version, approval_status, scale_code, image_thumb_path
from products where store_id = @store and is_live and barcode = any(@variants)
union all
select id, code, name, sale_price, stock_qty, track_stock, version, approval_status, scale_code, image_thumb_path
from products where store_id = @store and is_live and code = upper(btrim(@q))
  and not exists (select 1 from products where store_id = @store and is_live and barcode = any(@variants))
limit 1;

-- (2) Tìm theo tên không dấu. Kỳ vọng: Bitmap Index Scan ix_products_name_trgm
select id, code, name from products
where store_id = @store and is_live
  and f_unaccent(lower(name)) like '%' || f_unaccent(lower(@q)) || '%'
order by name limit 50;

-- (3) Doanh thu ngày. Kỳ vọng: Index Only Scan ix_invoices_revenue
select business_date, count(*) as invoice_count, sum(total_amount) as revenue
from invoices
where store_id = @store and status = 'Completed' and business_date between @from and @to
group by business_date order by business_date;

-- (4) Danh sách hóa đơn của Staff trong ngày. Kỳ vọng: Index Scan ix_invoices_seller
select id, invoice_no, total_amount, created_at from invoices
where store_id = @store and seller_id = @user and business_date = (now() at time zone 'Asia/Ho_Chi_Minh')::date
order by created_at desc;

-- (5) Sản phẩm hết/âm/sắp hết. Kỳ vọng: Index Scan ix_products_low_stock
select code, name, stock_qty from products
where store_id = @store and is_live and track_stock and stock_qty <= 5 order by stock_qty;

-- (6) Tem cân BR-54 (sau khi barcode trực tiếp không khớp). @plu = substr(q,3,5). Kỳ vọng: Index Scan uq_products_store_scale
select id, code, name, sale_price, approval_status from products
where store_id = @store and is_live and scale_code = @plu;

-- (7) Đồng bộ gia tăng offline (3.5). Kỳ vọng: Index Scan ix_products_sync (không Seq Scan, không Sort)
select id, code, barcode, scale_code, name, unit_id, sale_price, approval_status, image_thumb_path, is_live, catalog_updated_at
from products
where store_id = @store and (catalog_updated_at, id) > (@since, @last_id)
order by catalog_updated_at, id limit 500;
-- tải đầy đủ lần đầu: where store_id = @store and is_live (ix_products_list)

-- (8) Admin: số SP chờ duyệt (Tổng quan) và danh sách. Kỳ vọng: Index Only Scan / Index Scan ix_products_pending
select count(*) from products where store_id = @store and approval_status = 'Pending' and not is_deleted;
select id, code, name, sale_price, created_by, created_at from products
where store_id = @store and approval_status = 'Pending' and not is_deleted order by created_at;

-- (9) Staff "Tôi đã tạo". Kỳ vọng: Index Scan ix_products_creator
select code, name, approval_status, reject_reason from products
where store_id = @store and created_by = @user order by created_at desc limit 100;
```
Kiểm cách ly: cùng truy vấn (1) với `@store` = B và mã của A phải trả 0 dòng. Seed vòng 8: SP000006 Rejected không có trong (1)/(6); `2000123450001` không khớp barcode, (6) với `00123` trả "Thịt heo"; (7) với `@since` = thời điểm trước seed trả cả SP Rejected (`is_live=false`) làm tombstone.

## 8b. Nhật ký thao tác audit_logs (MVP; BR-47..52, UC-28)
Chỉ thêm. Ngoại lệ quy ước: không có `updated_at` (bất biến); PK `(id, created_at)` vì bảng partition theo `created_at`. Không có FK tới users/stores để ghi được cả khi user không tồn tại (đăng nhập sai tên) và để log sống lâu hơn dữ liệu; `username` lưu snapshot. Trigger `before update or delete` ném lỗi (BR-51: không sửa/xóa qua ứng dụng); dọn dữ liệu cũ bằng `detach/drop partition` (không kích hoạt trigger hàng). Khuyến nghị môi trường thật: role của app chỉ có `select, insert` trên bảng này.
| Cột | Kiểu | Null | Ghi chú |
|---|---|---|---|
| id | bigint identity | N | |
| created_at | timestamptz | N | default now(), UTC |
| user_id | bigint | Y | null khi chưa xác thực/không rõ |
| username | varchar(50) | Y | tên đăng nhập người thao tác hoặc tên đã gõ khi đăng nhập sai (không lưu mật khẩu) |
| user_role | varchar(20) | Y | vai trò tại thời điểm thao tác |
| store_id | bigint | Y | cửa hàng đang chọn trong token (hoặc cửa hàng của Staff). Với truy cập chéo (UC28-5): cửa hàng của NGƯỜI THỰC HIỆN, không phải cửa hàng bị truy cập, để Admin của cửa hàng kia không thấy. Null: sự kiện cấp hệ thống (tên đăng nhập lạ, quản trị cửa hàng/Admin, đăng nhập Admin chưa chọn cửa hàng) |
| source | varchar(5) | N | check in ('Web','App') (header `X-Client` do client gửi) |
| ip | inet | Y | |
| user_agent | varchar(300) | Y | cắt bớt |
| action | varchar(60) | N | mã, vd `auth.login`, `product.update`, `invoice.cancel`, `stock.adjust`, `staff.transfer`, `store.create`, `security.forbidden` |
| action_group | varchar(15) | N | check in ('Auth','Account','Staff','Store','Catalog','Invoice','Stock','Security','System') khớp bộ lọc UC-28 (System = lỗi 5xx; thêm so với 01, xem câu hỏi mở) |
| action_text | varchar(200) | N | mô tả tiếng Việt, vd "Sửa sản phẩm" |
| entity_type / entity_id | varchar(40) / varchar(40) | Y | đối tượng bị tác động (id/mã dạng chuỗi) |
| result | varchar(7) | N | check in ('Success','Failure') |
| level | varchar(7) | N | check in ('Info','Warning','Error'); check `result = 'Success' or level <> 'Info'` |
| http_status | smallint | Y | |
| error_code | varchar(60) | Y | mã lỗi theo docs/04 (vd `AUTH_INVALID`, `FORBIDDEN`, `CROSS_STORE_ACCESS`, `INTERNAL`) |
| message | varchar(500) | Y | thông điệp ngắn, không stack trace |
| changes | jsonb | Y | thao tác sửa: `{"sale_price":{"old":5000,"new":6000}}`; <= 4 KB; không mật khẩu/token/băm/liên kết đặt lại (BR-50). Có thể chứa `cost_price` nên chỉ Admin/SuperAdmin đọc |
| correlation_id | varchar(64) | N | trùng header `X-Correlation-Id` |
| http_method / path | varchar(10) / varchar(300) | Y | bỏ query string |
| duration_ms | integer | Y | |
Index (tạo trên bảng cha, tự áp cho partition), khớp bộ lọc UC-28:
- `ix_audit_store_time` `(store_id, created_at desc, id desc)`: màn mặc định của Admin (24 giờ gần nhất);
- `ix_audit_store_group` `(store_id, action_group, created_at desc)`: lọc nhóm hành động;
- `ix_audit_store_fail` `(store_id, created_at desc) where result = 'Failure'`: lọc thất bại/mức;
- `ix_audit_user` `(lower(username), created_at desc)`: lọc theo người dùng kể cả tên gõ sai;
- `ix_audit_entity` `(store_id, entity_type, entity_id, created_at desc)`: tìm theo mã đối tượng; mã lỗi tìm trong khoảng thời gian đã lọc;
- `ix_audit_sys` `(created_at desc) where store_id is null or action_group in ('Security','System')`: phạm vi hệ thống của SuperAdmin;
- `ix_audit_corr` `(correlation_id)`.
Quyền xem (BR-52), API thực hiện, không tin client: Staff -> 403. Admin: `store_id = @token_store` (và cửa hàng đó thuộc `user_stores`). SuperAdmin: như Admin cho cửa hàng được gán, cộng `store_id is null or (action_group in ('Security','System') and level in ('Warning','Error'))`; với dòng thuộc cửa hàng KHÔNG được gán thì trả `changes = null` và ẩn `entity_id` (chỉ giữ nhóm, hành động, kết quả, mã lỗi, người, IP, giờ).
Giữ dữ liệu (CH-30: tối thiểu 12 tháng, MVP chưa tự dọn): `partition by range (created_at)`, mỗi tháng một partition (`audit_logs_2026_11`), kèm partition `default`. Hosted service backend tạo trước partition 2 tháng tới mỗi ngày. Chưa xóa dữ liệu trong MVP; khi cần, script thủ công `detach partition` + `drop` các tháng > 12 tháng.
```sql
create table audit_logs (
  id bigint generated always as identity, created_at timestamptz not null default now(),
  user_id bigint, username varchar(50), user_role varchar(20), store_id bigint,
  source varchar(5) not null check (source in ('Web','App')), ip inet, user_agent varchar(300),
  action varchar(60) not null,
  action_group varchar(15) not null check (action_group in ('Auth','Account','Staff','Store','Catalog','Invoice','Stock','Security','System')),
  action_text varchar(200) not null, entity_type varchar(40), entity_id varchar(40),
  result varchar(7) not null check (result in ('Success','Failure')),
  level varchar(7) not null check (level in ('Info','Warning','Error')),
  http_status smallint, error_code varchar(60), message varchar(500), changes jsonb,
  correlation_id varchar(64) not null, http_method varchar(10), path varchar(300), duration_ms integer,
  check (result = 'Success' or level <> 'Info'),
  primary key (id, created_at)) partition by range (created_at);
create table audit_logs_default partition of audit_logs default;
create function trg_append_only() returns trigger language plpgsql as $$ begin
  raise exception '% is append-only', tg_table_name; end $$;
create trigger audit_logs_append_only before update or delete on audit_logs for each row execute function trg_append_only();
```
Hướng dẫn backend:
- Middleware đầu pipeline: lấy/sinh `X-Correlation-Id`, đưa vào `LogContext`, trả trong response header và body lỗi (docs/04).
- Ghi qua đường riêng, KHÔNG dùng DbContext/transaction của nghiệp vụ: `IAuditWriter` đẩy vào `Channel<AuditEntry>` (bounded), `BackgroundService` ghi theo lô bằng DbContext/connection riêng (không `TransactionScope` ambient), flush khi tắt app. Rollback giao dịch bán hàng không làm mất log lỗi, và lỗi ghi log không làm hỏng thao tác chính (BR-51); khi ghi audit thất bại thì ghi vào log ứng dụng, không ném lỗi.
- Thành công (BR-48): `[Audit("product.update", Group.Catalog)]` trên các endpoint ghi; thao tác sửa tính `changes` bằng so sánh giá trị cũ/mới của entity (bỏ `cost_price` khỏi bản ghi của Staff không có đường này vì Staff không sửa giá nhập). GET và tra cứu thành công không ghi (CH-29), tra mã không thấy không ghi.
- Thất bại (BR-49): middleware/`IExceptionHandler` sau `next` thấy status >= 400 thì ghi `result=Failure`: 401/403 và truy cập chéo -> group Security, level Warning; lỗi validation/nghiệp vụ -> group theo endpoint, Warning; 5xx -> group System, Error, `error_code = INTERNAL`, message là loại exception (stack trace chỉ vào log ứng dụng). Đăng nhập sai (kể cả tên lạ) và khóa tạm ghi trực tiếp trong handler đăng nhập (`auth.login`, group Auth/Security, Warning), `username` đã gõ, không bao giờ ghi mật khẩu. Đăng nhập sai với Staff đã biết: `store_id` = cửa hàng của Staff; tên lạ hoặc Admin: null.
- Truy cập chéo cửa hàng: global filter trả 404 cho bản ghi cửa hàng khác nên không phân biệt được "không tồn tại". Khi endpoint theo id trả 404, handler chạy truy vấn phụ `IgnoreQueryFilters("tenant")` kiểm tra tồn tại ở cửa hàng khác; nếu có thì ghi `error_code = CROSS_STORE_ACCESS`, group Security, `store_id` = cửa hàng của người thực hiện (client vẫn nhận 404). Token đổi sang cửa hàng chưa gán (403) cũng ghi như vậy.
- `changes`/message dựng từ danh sách trường cho phép theo từng action, không dump body; loại khóa chứa `password`, `token`, `secret`, `hash`, `authorization`, `reset`; cắt 4 KB.
- Test: đăng nhập sai -> dòng Failure/Warning, không chứa mật khẩu; tên lạ -> `store_id` null, Admin thường không thấy, SuperAdmin thấy; Staff gọi API Admin -> 403 và chính lần gọi API nhật ký của Staff cũng có dòng; truy cập chéo A->B -> dòng gắn A, Admin B không thấy; ép lỗi 500 -> dòng Error; giao dịch bán rollback -> dòng lỗi vẫn còn; sửa giá 5.000 -> 6.000 có `changes` đúng; `update`/`delete` trực tiếp trên audit_logs bị trigger chặn; đăng xuất/tạo nhân viên/hủy hóa đơn/điều chỉnh tồn/chuyển nhân viên mỗi thao tác đúng 1 dòng Success; GET danh sách không sinh dòng; mọi dòng có `correlation_id` khớp header phản hồi.

Kiểm cú pháp (2026-11-23, chạy lại sau khi thêm sổ tồn, audit, `stores.color`): toàn bộ DDL các bảng ở mục 2-5, 8b + seed mục 7 đã chạy trên PostgreSQL 16 local (container grocery-db) trong một transaction rồi ROLLBACK: không lỗi; 21 sản phẩm (20 A + 1 B), 21 dòng Initial; tra mã A/B ra đúng; FK tổng hợp chặn hóa đơn A trỏ sản phẩm B (SQLSTATE 23503); trigger append-only chặn UPDATE stock_movements; `ix_invoices_revenue` ra Index Only Scan. Chưa kiểm plan trên dữ liệu lớn (bảng test quá nhỏ nên planner chọn `ix_products_list` cho tra code, cần `explain` lại với 100k dòng).

## 9. Review migration
Review T-209 (2026-11-24): `dotnet ef migrations script` (409 dòng, SQL thô ở `Data/Migrations/InitialCreate.Sql.cs`) đối chiếu với schema thật trong container `grocery-db` (đã migrate + seed, 21 sản phẩm) qua `information_schema`, `pg_indexes`, `pg_constraint`, `pg_trigger`.

Kết quả: KHỚP đặc tả mục 2-5, 8b. Không có khác biệt cần sửa.
- 15 bảng nghiệp vụ + `__EFMigrationsHistory`; mọi `id` là `bigint generated always as identity`; kiểu, độ dài, null, mặc định, `numeric(18,2)`, `timestamptz` đúng.
- `users.is_admin` generated stored; FK `(user_id, is_admin)` ở `user_stores` + `ck_user_stores_is_admin` đúng.
- Toàn bộ check, FK tổng hợp `(store_id, x_id)`, unique một phần (`uq_products_store_code`, `uq_products_store_barcode`, `uq_categories_name`, `uq_units_name`, `uq_users_email`, `uq_sm_sale_once`), `ix_invoices_revenue` (include + where Completed), `ix_products_name_trgm` (GIN, `f_unaccent`), 7 index `audit_logs` đều có đúng như thiết kế.
- Trigger: `products_code_immutable`, `stores_store_code_immutable`, `stock_movements_append_only`, `audit_logs_append_only`; extension `unaccent`, `pg_trgm`; `audit_logs` partition by range + `audit_logs_default`.

Khác biệt không ảnh hưởng (chỉ ghi nhận):
1. Tên ràng buộc do EF đặt: PK `pk_<bảng>`, FK `fk_<bảng>_<bảng ref>_<cột>`, check ngắn (`ck_invoices_method`, `ck_sm_*`), `uq_user_stores_user_store`, `uq_store_counters_key`; check enum của `audit_logs` có tên PostgreSQL tự sinh (`audit_logs_*_check`).
2. Mọi FK `on delete restrict` (phù hợp quy ước không xóa cứng).
3. Chưa có partition tháng của `audit_logs`: dữ liệu vào `audit_logs_default` cho đến khi hosted service tạo partition. Tạo partition tháng sau khi default đã có dòng của tháng đó sẽ lỗi; hosted service phải tạo trước khi tháng bắt đầu.
4. Chưa kiểm plan trên dữ liệu lớn (xem ghi chú ở trên), việc riêng.

## 9b. Migration vòng 8 (UC-29..32; AddApprovalScaleImageSync, đã tạo và review)
Tên gợi ý `AddApprovalScaleImageSync`, một migration, SQL thô qua `migrationBuilder.Sql` cho phần trigger/hàm. Đã chạy thử toàn bộ DDL dưới đây trên PG16 (container grocery-db, dữ liệu dev, transaction rồi ROLLBACK): không lỗi; seed bổ sung chạy được; trigger chặn "duyệt lại" hoạt động.
1. `stores`: thêm `scale_enabled`, `scale_prefix`, `scale_price_unit` (+ 2 check). Mặc định điền sẵn cho dòng cũ, không cần backfill.
2. `products`: thêm `approval_status` (default 'Approved'), `reviewed_by` (FK users), `reviewed_at`, `reject_reason`, `scale_code`, `image_path`, `image_thumb_path`, `client_request_id`, `catalog_updated_at` (default `clock_timestamp()`; dòng cũ nhận giờ chạy migration, nên app lần đầu tải toàn bộ vẫn đúng), `is_live` (generated stored) + các check ở 3.2.
3. `invoice_items`: thêm `is_scale_item` default false + `ck_ii_scale_qty`.
4. Index products: DROP rồi CREATE lại `uq_products_store_code`, `uq_products_store_barcode`, `ix_products_list`, `ix_products_name_trgm`, `ix_products_low_stock` với điều kiện `is_live`; thêm mới `uq_products_store_scale`, `uq_products_store_request`, `ix_products_sync`, `ix_products_pending`, `ix_products_creator`. Thứ tự: thêm cột `is_live` trước, tạo index mới sau, bảng nhỏ nên không cần `CONCURRENTLY`.
5. Trigger/hàm: `trg_products_catalog_touch` + `products_catalog_touch`; `trg_products_approval_guard` + `products_approval_guard`; `trg_units_touch_products` + `units_touch_products`. (Hàm `trg_append_only` đã có, không đụng.)
6. EF: `is_live` map `HasComputedColumnSql("not is_deleted and approval_status <> 'Rejected'", stored: true)` và `ValueGeneratedOnAddOrUpdate`, không đưa vào UPDATE; `catalog_updated_at` `ValueGeneratedOnAddOrUpdate` (trigger đặt); `approval_status` lưu chuỗi (`HasConversion<string>()`); không có migration dữ liệu nào khác. Down: drop theo thứ tự ngược (trigger, index mới, cột, tạo lại index cũ với `not is_deleted`).
7. Audit (không đổi cấu trúc `audit_logs`): thêm mã hành động `product.approve`, `product.reject`, `product.image.update`, `product.image.delete`, `store.scale_config`; `changes` chứa giá lúc duyệt, người tạo/người duyệt (BR-62). Nhóm `Catalog`/`Store` có sẵn.
8. Test migration: dữ liệu cũ sau migrate đều `Approved`, `is_live=true`; 23505 khi tạo hai SP cùng `scale_code` live nhưng được phép khi một SP Rejected/xóa; UPDATE `approval_status` từ Approved/Rejected bị trigger chặn; UPDATE `stock_qty` không đổi `catalog_updated_at`, UPDATE `sale_price` thì đổi; đổi tên đơn vị đổi mốc các SP của đơn vị đó; SP `scale_code` + `track_stock=true` vi phạm check.

Review T-411 (2026-11-25): đối chiếu `20261125024054_AddApprovalScaleImageSync.cs` + `AddApprovalScaleImageSync.Sql.cs` với mục 2.1, 3.2, 3.5, 4.2 và schema thật trong `grocery-db` (đã apply; `has-pending-model-changes`: không lệch snapshot). Kết quả: KHỚP, không có khác biệt cần sửa code.
- Cột `stores` (3), `products` (9 + `is_live` generated stored), `invoice_items.is_scale_item`: kiểu, null, default đúng (`catalog_updated_at` default `clock_timestamp()`); 8 check (stores 2, products 5, invoice_items 1) + FK `fk_products_users_reviewed_by` (restrict) đúng chữ.
- Index: 5 cái cũ tạo lại với `is_live` (kể cả `ix_products_name_trgm` GIN qua SQL thô); 5 index mới `uq_products_store_scale`, `uq_products_store_request`, `ix_products_sync`, `ix_products_pending`, `ix_products_creator` (store_id, created_by, created_at desc) đúng; `pg_indexes` không còn điều kiện `not is_deleted` nào ở các index live.
- Trigger: `trg_products_catalog_touch`, `trg_products_approval_guard` (before update of approval_status), `trg_units_touch_products` có đủ. Down đảo ngược đúng thứ tự, tạo lại index cũ `not is_deleted` và trgm.
- `explain` mục 8 trên 100k SP thêm tạm (rollback): (1) Index Scan `uq_products_store_barcode` 0,06 ms; code -> `uq_products_store_code`; (6) -> `uq_products_store_scale`; (7) Index Scan `ix_products_sync` không Sort; (8) Index Only Scan / Index Scan `ix_products_pending`; (9) `ix_products_creator`; (2) Bitmap `ix_products_name_trgm`; (5) Bitmap `ix_products_low_stock` + Sort (dữ liệu giả có 12% SP tồn thấp, không phải lỗi index).
- Chốt seed (đã sửa mục 7 theo `DevSeeder.cs`): dùng SP000004/05/06, không thêm SP000021..24. Ghi nhận: Rejected seed không có barcode, Pending không có barcode, lý do 'Sai giá'. DB dev hiện chưa được seed lại theo bản này (còn dữ liệu cũ).
- Chỉ ghi nhận: tên ràng buộc do EF đặt như mục 9; DB dev có thêm partition `audit_logs_2026_11/12`, `2027_01` (hosted service đã tạo).

## 9c. Vòng 11 - ảnh trên Azure Blob (T-801; BR-72, CH-41, CH-43, UC31-16..19)
Quyết định: GIỮ hai cột `image_path`/`image_thumb_path` (kiểu không đổi) nhưng đổi nghĩa: là KHÓA blob khi `image_storage='Azure'`, hoặc đường dẫn tương đối ổ đĩa khi `'Disk'` (cùng định dạng chuỗi). Thêm đúng 1 cột đánh dấu nơi lưu. Không chuyển dữ liệu cũ (CH-43).

DDL (một migration; bảng nhỏ nên không cần `CONCURRENTLY`):
```sql
alter table products add column image_storage varchar(10);
update products set image_storage = 'Disk' where image_path is not null;   -- dòng cũ = ảnh ổ đĩa
alter table products add constraint ck_products_image_storage check (
  (image_storage in ('Disk','Azure') and image_path is not null)
  or (image_storage is null and image_path is null));
```
- `image_storage` varchar(10) null, không default: null khi không có ảnh; `'Disk'`/`'Azure'` khi có. Dòng cũ có ảnh backfill `'Disk'` bằng câu `update` trên (không chạm `image_thumb_path` nên `catalog_touch` không đổi mốc). `ck_products_image` (path và thumb cùng null) giữ nguyên. Không cần index (không lọc theo cột này).
- EF: `ImageStorage` string `HasMaxLength(10)`. Down: drop constraint rồi drop column.

Khóa blob: container riêng tư (CH-41), tên cấu hình (gợi ý `product-images`); blob `{store_id}/{product_id}/{guid}.jpg` (chuẩn hóa) và `{store_id}/{product_id}/{guid}_t.jpg` (ảnh nhỏ), giống mẫu ổ đĩa ở 3.4. `{guid}` sinh mới mỗi lần tải (không đè; SAS/đệm tự đổi). `{store_id}` chỉ để dọn dẹp, không dùng cấp quyền. Luôn JPEG, ghi kèm `Content-Type: image/jpeg` và `Cache-Control`. API không nhận khóa từ client, chỉ đọc từ DB.

Cách API xử lý (`active` = nơi lưu đang bật: `'Azure'` nếu có khóa Azure, ngược lại `'Disk'`):
1. Có ảnh khi và chỉ khi `image_thumb_path is not null and image_storage = @active` (UC31-19). Dòng `image_storage <> active` coi như chưa có ảnh: GET ảnh 404, không cấp SAS, `has_image=false`.
2. PUT ảnh: tải 2 blob mới (active) trước; trong transaction `select image_path, image_thumb_path, image_storage ... for update` (giá trị cũ) rồi `update products set image_path=@p, image_thumb_path=@t, image_storage=@active, updated_at=now()`; commit xong mới xóa 2 blob cũ (UC31-17). Nếu `image_storage` cũ <> active thì KHÔNG xóa gì (tệp ổ đĩa còn nguyên khi bật Azure). Lỗi DB: xóa 2 blob vừa tải (không mồ côi). Azure lỗi lúc tải: không chạy `update`, sản phẩm không đổi (UC31-16).
3. DELETE ảnh: đặt cả 3 cột null; xóa blob cũ chỉ khi `image_storage` cũ = active (lỗi xóa blob chỉ ghi log).
4. Service luôn ghi 3 cột trong cùng một lệnh (check chặn lệch null, không check được lệch giá trị).

Ảnh hưởng tới chỗ đã có:
- Trigger `catalog_touch` (3.5): không đổi. Mọi đường đổi nơi lưu đều kèm `{guid}` mới nên `image_thumb_path` đổi và mốc tự cập nhật. Bật Azure (đổi cấu hình) không sửa dòng nào nên mốc không đổi: app đã tải trước đó giữ tham chiếu ảnh ổ đĩa sẽ nhận 404 khi xem và hiện "Không có ảnh"; tải lại toàn bộ thì đúng. Chấp nhận, không chạm hàng loạt.
- Truy vấn mục 8 chọn `image_thumb_path` (tra mã, danh sách, đồng bộ): thêm `image_storage` vào select, API quy về `has_image`/ảnh nhỏ theo quy tắc 1; gói đồng bộ offline chỉ gửi ảnh nhỏ khi `image_storage = @active`. WHERE không đổi nên index không đổi.
- Sản phẩm xóa mềm/Rejected giữ nguyên blob và cột (dọn mồ côi vẫn thủ công).

Chạy thử (2026-11-26, container grocery-db, 89 sản phẩm dev, transaction rồi ROLLBACK, đã kiểm cột không còn): DDL không lỗi; backfill dòng có ảnh giả thành `'Disk'`; đặt ảnh `'Azure'` được; đặt `image_path=null` khi còn `image_storage` bị `ck_products_image_storage` chặn; đặt cả ba null được.

## 9d. GĐ11 - hạn sử dụng sản phẩm (T-1102; BR-74, HSD-1..10; Q-22..Q-27 đã được chủ dự án đồng ý theo đề xuất)
Migration đề xuất: `AddProductExpiryDate`.
```sql
alter table products add column expiry_date date;   -- null = không có hạn
alter table products add constraint ck_products_expiry_range
  check (expiry_date is null or expiry_date between date '2000-01-01' and date '2099-12-31');
create or replace function products_catalog_touch() ... -- thêm điều kiện: or new.expiry_date is distinct from old.expiry_date
```
- Cột: `expiry_date date NULL`, không default (ngoài null). Dòng có sẵn đều null, không backfill. Không bảng mới, không index mới (không tra/lọc/sắp theo hạn, Q-27); thêm cột nullable không default nên không viết lại bảng, lock ngắn. Check khoảng 2000..2099 là lớp phòng thủ thứ hai sau validate API (HSD-4); "ngày có thật" do kiểu `date` bảo đảm. Không check so với hôm nay (Q-22: cho lưu ngày quá khứ).
- Vì sao `date`, không `timestamptz`: hạn trên bao bì là ngày lịch, không phải một thời điểm. timestamptz (UTC) làm "31/12/2026" lệch thành 30/12 hoặc 01/01 khi đổi múi giờ/ép UTC; `date` không có múi giờ, đọc ra đúng ngày đã nhập. Đây là ngoại lệ có chủ đích của quy ước "thời gian là timestamptz" (HSD-1). Q-25: chỉ ngày đầy đủ, không kiểu tháng/năm.
- `catalog_updated_at` đổi do TRIGGER, không do code: `products_catalog_touch` (3.5) được `create or replace` thêm `new.expiry_date is distinct from old.expiry_date` vào điều kiện (đặt/đổi/xóa hạn đều đổi mốc; lưu lại cùng giá trị thì không). Phải làm trong migration bằng SQL thô (như `AddApprovalScaleImageSync.Sql.cs`), vì EF không sinh trigger; quên bước này thì app offline không nhận hạn mới.
- `version`: sửa hạn là sửa thông tin SP nên EF tăng `version` như các trường khác (HSD-3, 04 mục 10). Không đụng `stock_qty`. Duyệt (`approval_status`) không liên quan hạn (HSD-6).
- EF: `DateOnly? ExpiryDate`, cột `date` (Npgsql map `DateOnly` sang `date` mặc định); API chuyển `yyyy-MM-dd`; tránh `DateTime`/UTC (HSD rủi ro 10.5). Down: drop trigger function về bản cũ (không có `expiry_date`), drop constraint, drop column.
- Nhật ký: `changes.expiry_date` `{old,new}` do service ghi (HSD-9), không ảnh hưởng DB.
- Truy vấn mục 8 (tra mã, danh sách, đồng bộ): thêm `expiry_date` vào select; WHERE không đổi nên index không đổi. Gói đồng bộ offline thêm `expiry_date` (BR-65). Hóa đơn/`invoice_items` không chụp hạn (HSD-10).
- Test migration đề xuất: SP cũ sau migrate `expiry_date is null` và `catalog_updated_at` không đổi; UPDATE đặt hạn/đổi hạn/xóa hạn đều đổi `catalog_updated_at`, UPDATE cùng giá trị thì không; chèn `1999-12-31`, `2100-01-01` bị `ck_products_expiry_range` chặn (23514), `2000-01-01` và `2099-12-31` được; ngày quá khứ được; UPDATE `stock_qty` vẫn không đổi mốc.
- Chưa chạy migration thật (chưa có code); mục Review migration sẽ bổ sung khi backend-dev tạo `AddProductExpiryDate`.

## 10. Câu hỏi mở
Đã chốt vòng 3: unique code/barcode chỉ trên sản phẩm chưa xóa; sổ tồn đầy đủ; số hóa đơn tự dài; `store_code`/`code` bất biến (trigger); audit log vào MVP. Còn lại:
1. BA cần sửa 01: BR-07 (đổi sang chỉ chưa xóa).
1a. 01 liệt kê 8 nhóm hành động cho bộ lọc UC-28 nhưng BR-49 cũng ghi lỗi 5xx; DB thêm nhóm `System` (9 nhóm). BA xác nhận hoặc gộp vào Bảo mật.
1b. BR-20a nói tồn luôn bằng tổng sổ, nhưng bật/tắt `track_stock` khi `stock_qty` khác 0 làm lệch bất biến (tắt thì không ghi sổ, bật lại thì tồn đã đổi không có dòng). Đề xuất: đổi `track_stock` phải kèm dòng Adjust (BA/PM quyết).
1c. Đăng nhập sai của Admin chưa chọn cửa hàng có `store_id` null nên chỉ SuperAdmin thấy; UC28-2 viết "Admin xem nhật ký" (hợp lý với Staff của cửa hàng đó). BA xác nhận.
2. SuperAdmin được "gán chính mình vào bất kỳ cửa hàng" (CH-27): thực hiện bằng thêm dòng `user_stores`, không có quyền ngầm; backend phải tuân theo.
3. Audit chưa theo dõi đăng nhập sai theo IP (BR-38 chỉ khóa theo tài khoản); có thể truy vấn từ audit_logs sau.
4. Audit chỉ ghi thao tác ghi (POST/PUT/PATCH/DELETE) thành công và mọi thao tác thất bại; GET thành công (xem sản phẩm, xem hóa đơn) không ghi cho đỡ phình. BA xác nhận có cần ghi cả việc xem dữ liệu nhạy cảm (vd xem giá nhập) không.
5. Audit giữ tối thiểu 12 tháng, MVP chưa tự xóa (CH-30); sổ tồn giữ vĩnh viễn.
6. (vòng 8) Hàng cân chỉ lưu thành tiền trên dòng hóa đơn; chuỗi tem EAN-13 gốc không được lưu (không cần cho báo cáo). BA/PM xác nhận không cần truy vết tem (nếu cần: thêm `scale_barcode varchar(13)` vào `invoice_items`).
7. (vòng 8) `scale_code` chỉ 5 chữ số đúng BR-53; nếu CH-37 sau này đổi độ dài PLU thì phải đổi check, varchar và unique cùng lúc (đã gom ở một chỗ).
8. (vòng 8) Ảnh đặt ở đĩa cục bộ trong dev. Đã chốt vòng 11: môi trường thật dùng Azure Blob (BR-72), xem mục 9c.
9. (vòng 8) Sản phẩm Rejected vẫn chiếm một số `code` trong bộ đếm (không tái sử dụng), nên Staff thấy lỗ hổng mã; chấp nhận được. BA xác nhận Admin có cần màn xem danh sách "Bị từ chối" (hiện chỉ truy vấn theo `created_by`/Admin lọc riêng, chưa có index riêng vì ít).
