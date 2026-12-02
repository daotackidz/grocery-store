# 06 – Kế hoạch triển khai (devops)

> Trạng thái: **kế hoạch; D-01, D-02, D-06, D-07 đã viết/kiểm thử cục bộ (mục 8-11)**. Ngày lập/tra cứu nguồn: 2026-11-26.
> Mục tiêu: chi phí 0 đồng/tháng, ưu tiên Android, iOS hoãn.
> Quyết định của chủ dự án (đã chốt): phương án A (Oracle Always Free, có thẻ quốc tế); không bắt buộc dữ liệu tại VN; đã có tài khoản Google Play nhưng tạm phát APK trực tiếp; chưa có domain nên dùng subdomain miễn phí + HTTPS (mục 3.1); dùng chung Storage Account `grocerystoreimg7k3` cho production.

## 1. Kiến trúc triển khai

```
 Điện thoại Android (APK)          Trình duyệt quản trị
          │ HTTPS                          │ HTTPS
          ▼                                ▼
   https://<tên>.duckdns.org  (DNS miễn phí DuckDNS -> IP công cộng của VM)
          │
   VM Oracle 1 máy (Docker Compose)
   ├─ caddy (reverse proxy, tự cấp/gia hạn Let's Encrypt qua HTTP-01; phục vụ web Angular tĩnh + /api cùng origin)
   ├─ api  (.NET 10, cổng nội bộ 8080)
   └─ postgres:16 (volume trên đĩa VM, không mở cổng ra ngoài)
          │
          └── Azure Blob (storage account `grocerystoreimg7k3` dùng chung, container ảnh riêng tư, SAS do API cấp)
   Sao lưu: pg_dump hằng ngày -> Azure Blob container `backups` (riêng) + giữ 7 bản trên VM
```

Ghi chú kỹ thuật (từ hiện trạng code):
- Web gọi API bằng đường dẫn tương đối `/api/...` (dev dùng `proxy.conf.json`). Production cần **cùng origin**: Caddy trên VM phục vụ luôn file tĩnh Angular + `/api` (không cần CORS, không cần Cloudflare).
- Migration: API đã có cờ `Database:Migrate` (DatabaseInitializer). Production bật `Database__Migrate=true`, `Seed__Dev=false`.
- Liên kết trong email/đặt lại mật khẩu dùng `App:WebBaseUrl` → đặt `https://<tên>.duckdns.org`.
- API đã có `/health` (trả 200) dùng cho giám sát.
- Ảnh: giữ Azure Blob hiện tại (đã chạy ở GĐ8), cấu hình `Storage:Azure:*` qua biến môi trường. Dùng chung storage account `grocerystoreimg7k3` cho dev và production (Q-D6); Azure Blob tính tiền theo dung lượng/giao dịch, quy mô một cửa hàng thường dưới 1 USD/tháng. Rủi ro: dev và prod chung dữ liệu/khóa; nên dùng container riêng cho prod nếu được (không bắt buộc).
- App Flutter: `config.dart` đọc `API_URL` qua `--dart-define`, mặc định `http://10.0.2.2:5080` → build release truyền `--dart-define=API_URL=https://<tên>.duckdns.org`.

## 2. So sánh nhà cung cấp (tra ngày 2026-11-26)

| Nhà cung cấp | Hạn mức free | Thời hạn | Điều kiện | Vị trí | Rủi ro | Nguồn |
|---|---|---|---|---|---|---|
| **Oracle Cloud Always Free** | VM Ampere A1 ARM tổng 4 OCPU/24 GB RAM, 200 GB block storage | Vĩnh viễn | Thẻ quốc tế để xác minh (không trừ tiền); chọn home region không đổi được | Singapore/Tokyo… (không có VN) | Thiếu capacity A1 khi tạo; có bài báo nói đã giảm còn 2 OCPU/12 GB (chưa xác nhận); VM rảnh có thể bị thu hồi; vượt free → bị tắt | [docs Oracle](https://docs.oracle.com/iaas/Content/FreeTier/freetier.htm), [resourceref](https://docs.oracle.com/iaas/Content/FreeTier/resourceref.htm), [korben.info](https://korben.info/en/oracle-quietly-cuts-free-arm-offer-in-half.html) |
| Render | Web service free (ngủ sau 15 phút, khởi động ~1 phút); Postgres free 1 GB | Postgres **hết hạn sau 30 ngày**, không backup | Tài khoản GitHub | Singapore | Không dùng được cho DB thật; cold start làm app quét chậm | [render.com/docs/free](https://render.com/docs/free) |
| Fly.io | Không còn free cho tài khoản mới (chỉ trial ~2 giờ/7 ngày) | – | Thẻ | Singapore | Phát sinh phí | [discontinued plans](https://fly.io/docs/about/discontinued-plans/), [costbench](https://costbench.com/software/cloud-infrastructure/fly-io/free-plan/) |
| **Neon** (Postgres) | 1 GB/project, 100 CU-giờ/tháng, 5 GB transfer | Vĩnh viễn | Không cần thẻ | Singapore (AWS) | Hết 1 GB → ghi bị chặn; scale-to-zero gây trễ lần đầu | [neon.com FAQ](https://neon.com/faqs/free-plan-limits-and-quotas) |
| Supabase (Postgres) | 500 MB/project, 2 project | Vĩnh viễn | Không cần thẻ | Singapore | **Tự pause sau ~1 tuần ít hoạt động** | [supabase pausing](https://supabase.com/docs/guides/platform/free-project-pausing) |
| Cloudflare Pages + DNS | Static không giới hạn băng thông, 500 build/tháng | Vĩnh viễn | Email, cần domain riêng để dùng DNS | Edge toàn cầu | Không dùng trong kế hoạch này (chưa có domain) | [pages limits](https://developers.cloudflare.com/pages/platform/limits) |
| VNG Cloud | Credit trial 150 USD | **30 ngày**, chỉ vServer/vStorage | Khách mới, email doanh nghiệp, có thể cần thông tin thanh toán | Việt Nam | Hết trial phải trả; điều kiện DN | [VNG trial](https://vngcloud.vn/promotions/chinh-sach-chuong-trinh-uu-dai-danh-cho-tat-ca-dich-vu-cua-vng-cloud) |
| BizFly Cloud | Dùng thử Cloud Server (~2 vCPU/2 GB) | Vài ngày (≥3 ngày) | Đăng ký, xác minh SĐT | Việt Nam | Chỉ thử, không free lâu dài | [bizflycloud.vn](https://bizflycloud.vn/en/cloud-server) |
| Viettel IDC Cloud | Không thấy free; KM tặng tới 6 tháng khi mua gói 12 tháng (trang không ghi ngày) | – | Hợp đồng trả phí | Việt Nam | Trả phí; gói rẻ ~299.000đ/tháng | [datacentermap](https://www.datacentermap.com/promotions/viettel-idc-cloud-infrastructure-promotion-get-up-to-6-months-free-on-cloud-server-subscriptions), [whtop](https://www.whtop.com/plans/viettelidc.com.vn/147274) |
| VNPT / FPT / CMC Cloud | Không tìm thấy gói free/trial công khai (tra 2026-11-26) | – | Thường qua sales, ưu tiên DN | Việt Nam | Cần liên hệ trực tiếp | – |

Kết luận: **cloud Việt Nam không có gói miễn phí lâu dài**; chỉ trial 3–30 ngày. Vì chủ dự án không bắt buộc dữ liệu tại VN, chọn Oracle Always Free (Singapore).

## 3. Phương án

### Phương án chọn (A): Oracle Always Free + Caddy/DuckDNS — 0đ/tháng
- 1 VM Ampere A1 (đề xuất 2 OCPU/12 GB để an toàn nếu hạn mức bị giảm), Ubuntu 24.04 ARM, region **Singapore** (độ trễ VN ~30–50 ms).
- Docker Compose: `caddy` + `api` + `postgres:16` + `backup` (cron pg_dump).
- Caddy phục vụ web Angular tĩnh + `/api` cùng origin, tự cấp HTTPS (mục 3.1). Không dùng Cloudflare.
- Ảnh: Azure Blob hiện có (storage account `grocerystoreimg7k3`).
- Giảm rủi ro thu hồi VM rảnh: có tải thật hằng ngày; nâng cấp lên Pay-As-You-Go (vẫn 0đ nếu trong hạn mức) để tránh bị reclaim — chủ dự án quyết khi tạo tài khoản.

### Dự phòng (B): Render (API, Docker) + Neon (Postgres) — 0đ/tháng
- Không cần thẻ. Nhược: API ngủ sau 15 phút (lần quét đầu chờ ~1 phút), Neon 1 GB; web phải host riêng (Cloudflare Pages cần domain) hoặc để API phục vụ file tĩnh (việc của backend-dev).
- Chỉ dùng khi Oracle không cấp được A1 hoặc bị khóa.

### Dự phòng (C): VPS Việt Nam trả phí (BizFly/Viettel/VNG) ~150–300k đ/tháng
- Chỉ khi Oracle bị khóa (dữ liệu tại VN không còn bắt buộc). Kiến trúc giống A (cùng Docker Compose), chỉ đổi máy.

### 3.1 HTTPS khi chưa có domain (tra 2026-11-26)

Chọn: **DuckDNS (subdomain miễn phí) + Caddy tự cấp Let's Encrypt (HTTP-01)**. Bỏ Cloudflare.
- DuckDNS: miễn phí, tạo `<tên>.duckdns.org` trỏ về IP VM; cập nhật IP bằng GET `https://www.duckdns.org/update?domains=<tên>&token=<token>&ip=`. Trang FAQ không nêu số subdomain tối đa hay hạn hết hạn khi không dùng, nên chưa xác nhận. Nguồn: [duckdns.org/faqs](https://www.duckdns.org/faqs.jsp).
- Caddy tự cấp/gia hạn chứng chỉ cho tên công cộng bằng HTTP (cổng 80) và TLS-ALPN (cổng 443); chỉ cần mở 80/443 ra internet, không cần plugin DNS. Nguồn: [caddy automatic-https](https://caddyserver.com/docs/automatic-https).
- Cấu hình: `Caddyfile` site `<tên>.duckdns.org`; dùng Reserved Public IP của Oracle (free) nên IP không đổi; vẫn giữ token DuckDNS để đổi IP khi cần.
- Dự phòng: `<IP-viết-bằng-dấu-gạch>.sslip.io` (vd `1-2-3-4.sslip.io`), Let's Encrypt cấp qua HTTP-01, không hỗ trợ wildcard. Rủi ro: chung hạn mức Let's Encrypt với mọi người dùng nip.io/sslip.io nên có thể bị chặn cấp; đổi IP là đổi tên. Nguồn: [nip.io](https://nip.io/), [Let's Encrypt community](https://community.letsencrypt.org/t/certbot-with-nip-io-or-xip-io/142262/14).
- Rủi ro chung: tên phụ thuộc dịch vụ miễn phí bên thứ ba; URL API bị đóng cứng trong APK nên đổi tên là phải phát hành APK mới. Nếu sau này mua domain, chỉ đổi `Caddyfile`, `App__WebBaseUrl` và `API_URL`.

## 4. Các bước triển khai (phương án A)

1. **Docker**
   - `src/api/Dockerfile` multi-stage: `mcr.microsoft.com/dotnet/sdk:10.0` build → `aspnet:10.0` runtime, build đa kiến trúc `linux/arm64`.
   - Web: `ng build --configuration production` → copy `dist/` vào image Caddy (hoặc mount).
   - `deploy/docker-compose.prod.yml`: services `caddy`, `api`, `db` (postgres:16, volume `pgdata`, không publish cổng), `backup`.
   - `deploy/Caddyfile`: `<tên>.duckdns.org` → file tĩnh + `try_files` cho SPA; `handle /api/*` → `api:8080`; chặn `/scalar` ở production.
2. **Biến môi trường** (file `deploy/.env` chỉ nằm trên VM, có `.env.example` trong repo không chứa giá trị thật)
   - `ConnectionStrings__Default`, `POSTGRES_PASSWORD`
   - `Jwt__Key` (≥ 32 byte ngẫu nhiên), `Jwt__Issuer`, `Jwt__Audience` (theo tên khóa trong appsettings)
   - `Storage__Azure__*` (connection string/container, `SasLifetimeSeconds`)
   - `App__WebBaseUrl=https://<tên>.duckdns.org`, `ASPNETCORE_ENVIRONMENT=Production`
   - `Database__Migrate=true`, `Seed__Dev=false`
3. **Migration**: API tự `MigrateAsync` khi khởi động (cờ trên). Trước mỗi lần deploy có migration: chạy backup thủ công trước. Tạo tài khoản chủ cửa hàng đầu tiên qua `/api/auth/setup`.
4. **Sao lưu DB**: container `backup` chạy `pg_dump -Fc` 02:00 giờ VN hằng ngày, giữ 7 bản cục bộ + upload lên container Azure `backups` (riêng, lifecycle xóa sau 30 ngày). Diễn tập khôi phục `pg_restore` vào DB tạm 1 lần/tháng. Snapshot boot volume Oracle (nằm trong free) hằng tuần.
5. **CI/CD (GitHub Actions, free cho repo)**
   - `ci.yml` (mỗi PR/push): `dotnet test`, `ng build`, `flutter analyze/test`.
   - `deploy.yml` (tag `v*`/thủ công): build image arm64 → đẩy GHCR → SSH vào VM `docker compose pull && up -d`. Secret: `SSH_HOST`, `SSH_KEY`, (env app nằm trên VM, không qua Actions).
   - `android.yml` (tag): build APK release với keystore từ secret base64, đính vào GitHub Release.
6. **Bảo mật**: firewall Oracle chỉ mở 80/443 (+22 giới hạn IP); SSH bằng key; HTTPS do Caddy/Let's Encrypt; cập nhật OS tự động (unattended-upgrades).
7. **Giám sát**: UptimeRobot free ping `/health` (API đã có, trả 200); log `docker logs` giới hạn dung lượng.

## 5. Phát hành Android

- Build: `flutter build apk --release --dart-define=API_URL=https://<tên>.duckdns.org`; `flutter build appbundle` khi lên Play sau này.
- Ký app: tạo keystore `upload-keystore.jks` (keytool), `android/key.properties` **không commit**; cấu hình `signingConfigs.release` trong `android/app/build.gradle(.kts)` (việc của mobile-dev). Sao lưu keystore + mật khẩu ở 2 nơi an toàn — mất là không cập nhật được app.
- Kiểm tra trước phát hành: `applicationId` thật (không phải `com.example.*`), `versionCode/versionName`, quyền CAMERA, tắt cleartext HTTP (API đã HTTPS), icon/tên app tiếng Việt.
- Phân phối:
  | Cách | Chi phí | Ưu | Nhược |
  |---|---|---|---|
  | **APK trực tiếp** (GitHub Release/Drive/Zalo) — **chọn** | 0đ | Nhanh, phù hợp nội bộ vài nhân viên | Phải bật "cài từ nguồn không xác định", cập nhật thủ công, Play Protect có thể cảnh báo |
  | Google Play (sau này) | Đã có tài khoản | Cập nhật tự động, tin cậy | Tài khoản cá nhân mới phải **closed test ≥12 tester trong 14 ngày liên tục** trước khi lên production; Internal testing (tối đa 100 tester) không bị yêu cầu này |
  Nguồn: [Google Play help](https://support.google.com/googleplay/android-developer/answer/14151465), [testerscommunity](https://www.testerscommunity.com/blog/google-play-developer-account-guide) (tra 2026-11-26).
- Quyết định: **APK trực tiếp** (GitHub Release) trước; chủ dự án đã có tài khoản Google Play nên có thể chuyển sang Play Internal testing khi muốn cập nhật tự động.
- iOS: hoãn đến khi có Mac (và 99 USD/năm Apple Developer).

## 6. Việc chủ dự án phải tự làm

1. Tạo tài khoản Oracle Cloud (thẻ quốc tế, home region Singapore), tạo VM A1 + Reserved Public IP theo hướng dẫn devops; tạo SSH key; mở ingress 80/443.
2. Tạo tài khoản DuckDNS (đăng nhập GitHub/Google), đăng ký `<tên>.duckdns.org` trỏ về IP VM; cất token.
3. Tạo secret và cất giữ (trình quản lý mật khẩu): mật khẩu Postgres, `Jwt__Key`, connection string Azure của `grocerystoreimg7k3`, mật khẩu keystore Android.
4. Tạo container Azure `backups` trong `grocerystoreimg7k3`; đặt cảnh báo ngân sách Azure (ví dụ 2 USD).
5. GitHub: thêm repository secrets (`SSH_HOST`, `SSH_KEY`, `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEY_PASSWORD`…), bật GHCR.
6. Tạo UptimeRobot (free) nhận cảnh báo `/health`.
7. (Sau này, tùy chọn) Phát hành qua Google Play bằng tài khoản đã có; mua domain riêng nếu muốn.

## 7. Ước tính chi phí theo tháng

| Hạng mục | Phương án A | Phương án B | Phương án C |
|---|---|---|---|
| Máy chủ API + DB | 0đ (Oracle Always Free) | 0đ (Render + Neon) | ~150–300k đ |
| Web tĩnh, DNS, TLS | 0đ (Caddy + DuckDNS) | 0đ | 0đ |
| Ảnh + backup Azure Blob | ~0–25k đ (<1 USD) | ~0–25k đ | ~0–25k đ |
| CI/CD GitHub Actions | 0đ | 0đ | 0đ |
| Google Play | đã có tài khoản, chưa dùng | như A | như A |
| **Tổng/tháng** | **~0–25k đ** | ~0–25k đ | ~150–325k đ |

## Đề xuất task (GĐ10) – pm xem xét đưa vào docs/tasks.md

| ID | Việc | Agent | Verify |
|---|---|---|---|
| D-01 | Dockerfile API (multi-stage, arm64) + `.dockerignore` | devops | `docker build --platform linux/arm64` thành công; container lên, `/health` trả 200 |
| D-02 | `deploy/docker-compose.prod.yml` + `Caddyfile` (DuckDNS, web tĩnh + `/api` cùng origin, chặn `/scalar`) + `.env.example` | devops | `docker compose -f deploy/docker-compose.prod.yml up` local (HTTP); web mở được, đăng nhập được |
| D-04 | Cấu hình production web (`ng build --configuration production`, không phụ thuộc proxy dev) | web-dev | Build pass, chạy sau Caddy gọi API OK |
| D-05 | Ký release Android, `applicationId` thật, đọc `key.properties`, tắt cleartext | mobile-dev | `flutter build apk --release --dart-define=API_URL=...` tạo APK đã ký (`apksigner verify`) |
| D-06 | Script backup/restore pg_dump → Azure `backups` + hướng dẫn khôi phục | devops | Backup tạo file; restore vào DB tạm, đếm bản ghi khớp |
| D-07 | GitHub Actions: `ci.yml`, `deploy.yml`, `android.yml` | devops | Workflow chạy xanh trên nhánh (sau khi chủ dự án cho phép push) |
| D-08 | Triển khai lên Oracle VM, gắn DuckDNS, HTTPS Let's Encrypt | devops + chủ dự án | `https://<tên>.duckdns.org` mở web, chứng chỉ hợp lệ; APK thật đăng nhập, quét, thanh toán OK |
| D-09 | Hồi quy trên môi trường thật (luồng nhập SP + quét ưu tiên) | tester | Test case ưu tiên trong 05 pass trên production |
| D-10 | Phát hành APK v1.0 (GitHub Release), tài liệu cài đặt cho nhân viên | devops + mobile-dev | Cài APK trên máy thật thành công |

Ghi chú: đã bỏ D-03 (API có sẵn `/health`); chặn `/scalar` do Caddy làm trong D-02, không đổi code.

## 8. Sao lưu và khôi phục (D-06, đã kiểm thử 2026-11-26)

Tệp: `deploy/backup/` (`Dockerfile`, `backup.sh`, `restore.sh`, `entrypoint.sh`). Image dựa trên `postgres:16` (Debian), KHÔNG dùng bản Alpine: pg_dump Alpine tạo tệp dump mà restore vào postgres:16 lỗi `unrecognized parameter "pg_attver"` (đã gặp khi thử).

**Sao lưu** (`backup.sh`): `pg_dump -Fc` -> kiểm tra bằng `pg_restore -l` -> upload lên container Azure `backups` bằng `PUT` tới SAS URL -> giữ `KEEP_LOCAL` (mặc định 7) bản cục bộ. Biến: `PGHOST PGUSER PGPASSWORD PGDATABASE`, `BACKUP_DIR` (mặc định `/backups`), `BACKUP_SAS_URL` (bỏ trống = chỉ lưu cục bộ). Service `backup` (D-02) chạy `entrypoint.sh`: vòng lặp 02:00 giờ VN hằng ngày.
- Dùng SAS thay connection string để container backup chỉ có quyền ghi vào `backups`: chủ dự án tạo SAS cho container `backups` (quyền `c`,`w`; thêm `r`,`l` chỉ khi cần tải về; hạn tối đa 1 năm, ghi lịch gia hạn) và đặt vào `.env` trên VM: `BACKUP_SAS_URL=https://grocerystoreimg7k3.blob.core.windows.net/backups?<sas>`. Không commit.
- Xóa bản cũ trên Azure: lifecycle rule 30 ngày trên container `backups` (việc của chủ dự án, mục 6.4).

**Khôi phục** (`restore.sh <file.dump> <tên_db_đích>`): luôn vào DB MỚI; từ chối nếu DB đích đã tồn tại hoặc trùng `PGDATABASE`; lỗi giữa chừng thì tự xóa DB đích; cuối cùng in số bản ghi `products`, `invoices`, `audit_logs`.
Quy trình khôi phục thật trên VM:
1. Tải bản mới nhất từ Azure (portal, hoặc `curl` với SAS có quyền `r`) hoặc lấy từ `/backups` trên VM.
2. `docker compose stop api`
3. `docker compose run --rm --entrypoint restore.sh -v <thư_mục_chứa_dump>:/in backup /in/<file>.dump grocery_restored`
4. Đối chiếu số bản ghi in ra; trỏ chuỗi kết nối sang `grocery_restored` (hoặc đổi tên DB bằng `ALTER DATABASE`) rồi `docker compose up -d api`.

Kết quả kiểm thử (không động tới DB `grocery`): dump từ container `grocery-db` (chỉ đọc) -> upload Azurite tạm -> tải lại -> restore vào PostgreSQL 16 tạm: `products=104 invoices=92 audit_logs=1373`, khớp DB gốc. Đã kiểm tra: từ chối DB đích tồn tại/trùng tên, tự dọn khi tệp hỏng, xoay vòng bản cục bộ. Chưa kiểm thử với Azure thật (ngoài phạm vi) và vòng lặp 02:00 của `entrypoint.sh` (chờ D-02/D-08).

## 9. Docker API (D-01, đã kiểm thử 2026-11-26)

`src/api/Dockerfile` (multi-stage sdk:10.0 -> aspnet:10.0, chạy non-root, cổng 8080) + `src/api/.dockerignore`. `docker build --platform linux/arm64 -t grocery-api src/api` thành công (build trên máy amd64 qua QEMU). Chạy thử container arm64 trỏ PostgreSQL local 5435 (`host.docker.internal`): `/health` trả 200. Chạy thử ở cổng 5081 vì 5080 đang có API dev chạy; container thử đã xóa. Biến tối thiểu: `ConnectionStrings__Default`, `Jwt__Key`.

## 10. Compose production và Caddy (D-02, đã kiểm thử 2026-11-26)

Tệp: `deploy/docker-compose.prod.yml`, `deploy/Caddyfile`, `deploy/.env.example` (sao chép thành `deploy/.env`, đã gitignore). Dịch vụ: `db` (postgres:16, không publish cổng), `api` (image `API_IMAGE`, mặc định build từ `src/api`), `caddy` (web tĩnh từ `WEB_DIST_DIR`, mặc định `src/web/dist/web/browser`; `/api/*` và `/health` chuyển tới `api:8080`; `/scalar*` và `/openapi*` trả 404; index.html `no-cache`; SPA fallback). Domain lấy từ biến `SITE_ADDRESS` (production: `taphoavuive.duckdns.org`, Caddy tự cấp Let's Encrypt; local: `http://:80` hoặc `localhost` tự ký).
- Chạy: `docker compose -f deploy/docker-compose.prod.yml --env-file deploy/.env up -d`.
- Service `backup` tắt mặc định (profile `backup`; chủ dự án tạm chưa cần sao lưu lên Azure). Bật: thêm `--profile backup` (không cần `BACKUP_SAS_URL`; bỏ trống thì chỉ lưu cục bộ trong volume `backups`).
- Ảnh: nếu `AZURE_STORAGE_CONNECTION_STRING` để trống, API lưu ảnh ra đĩa trong container (mất khi tạo lại container) — production bắt buộc đặt chuỗi Azure.
- Lưu ý: API yêu cầu header `X-Client: Web|App` trên mọi `/api` (web tự gắn).
- Kết quả thử (cổng 8088/8443, project `grocery-d02test`, đã dọn container/volume/image): `/` 200, `/dashboard` (SPA) 200, `/health` 200, `/scalar` `/scalar/v1` `/openapi/v1.json` 404, `/api/auth/setup` rồi `/api/auth/login` 200 qua Caddy; `https://localhost:8443` (chứng chỉ tự ký) `/health` 200, `/scalar` 404. `git grep` không thấy khóa thật. Chưa thử cấp Let's Encrypt thật và `backup` (chờ D-08).

## 11. GitHub Actions (D-07, đã viết, chưa chạy)

Tệp: `.github/workflows/ci.yml`, `deploy.yml`, `android.yml`; `actionlint` (docker `rhysd/actionlint`) pass. Chủ dự án push, thêm Secrets/Variables, bật Actions.
- `ci.yml` (PR, push `main`/`hoannm1-dev`): `dotnet test` (Testcontainers, cần Docker có sẵn trên runner), `ng build` production + kiểm `dist/` không có `localhost:5080`, `flutter analyze` + `flutter test`.
- `deploy.yml` (tag `v*` hoặc bấm tay): build image arm64 -> `ghcr.io/<owner>/grocery-api`, build web, rsync `deploy/` (trừ `.env`, `web/`) và web tĩnh lên `/opt/grocery/deploy/` trên VM, `docker compose pull/up -d`, kiểm `/health`. VM cần sẵn Docker, thư mục `/opt/grocery/deploy/.env` và quyền ghi cho `SSH_USER`.
- `android.yml` (tag `v*` hoặc bấm tay): giải mã keystore, `flutter build apk --release --dart-define=API_URL=...`, đính APK vào GitHub Release (tag) hoặc artifact (bấm tay). Ký đọc biến `ANDROID_KEYSTORE_FILE`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD`; tạo keystore và mẫu cấu hình local xem `src/mobile/android/key.properties.example`.

| Loại | Tên | Nội dung |
|---|---|---|
| Secret | `SSH_HOST`, `SSH_USER`, `SSH_KEY` | IP/user VM Oracle và khóa riêng SSH dùng cho deploy |
| Secret | `ANDROID_KEYSTORE_BASE64` | `base64 -w0 upload-keystore.jks` |
| Secret | `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD` | theo keystore |
| Variable (tùy chọn) | `API_URL`, `HEALTH_URL` | mặc định `https://taphoavuive.duckdns.org` và `.../health` |

GHCR dùng `GITHUB_TOKEN` có sẵn (không cần secret riêng); bí mật ứng dụng (JWT, DB, Azure) chỉ nằm trong `.env` trên VM.

## 12. Runbook D-08: triển khai lên Oracle VM (chuẩn bị 2026-11-26, chờ tài khoản Oracle)

Gói sẵn sàng: `deploy/oracle/setup-vm.sh` (Docker + compose, swap 4G, iptables 80/443, `/opt/grocery`, user `deploy`; idempotent; shellcheck pass), `deploy/oracle/duckdns-update.sh` (token từ env hoặc `/etc/duckdns.env`, cron 5 phút; shellcheck pass), `src/api/Dockerfile` (build arm64 pass), compose, Caddyfile, `.env.example`, workflows. Backup tắt mặc định. Chưa chạy thử script trên VM thật.

**Checklist chủ dự án**

- [ ] 1. Tạo VM: Compute > Instances > Create; image Ubuntu 24.04 (aarch64); shape `VM.Standard.A1.Flex` 4 OCPU / 24 GB; boot volume 100-200 GB (free tổng tới 200 GB); gán Public IPv4. Nên chuyển sang Reserved Public IP (Networking > Reserved public IPs, gắn vào VNIC) để IP không đổi.
- [ ] 2. SSH key: để Oracle tạo và tải về file `.key`, hoặc dán public key của mình (`ssh-keygen -t ed25519`). Cất khóa riêng an toàn.
- [ ] 3. Security List (VCN > Subnet > Security List > Add Ingress Rules): source `0.0.0.0/0`, TCP, cổng đích `80`; thêm một luật nữa cho `443`. Cổng 22 có sẵn (nên giới hạn theo IP nhà).
- [ ] 4. DuckDNS (duckdns.org, đăng nhập GitHub/Google): thêm domain `taphoavuive`, current ip = IP VM; cất token (không dán vào chat/repo).
- [ ] 5. Dựng VM: `scp -r deploy ubuntu@<IP>:~/` rồi `ssh ubuntu@<IP> "sudo bash ~/deploy/oracle/setup-vm.sh"`. Cuối script in phiên bản docker/compose, swap, luật 80/443.
- [ ] 6. Cron DuckDNS: `ssh ubuntu@<IP>`, `export DUCKDNS_TOKEN=... DUCKDNS_DOMAIN=taphoavuive; sudo -E bash ~/deploy/oracle/duckdns-update.sh --install-cron`; thử `sudo /usr/local/bin/duckdns-update.sh` phải in `OK`.
- [ ] 7. Copy cấu hình: `scp -r deploy/* deploy@<IP>:/opt/grocery/deploy/`.
- [ ] 8. Tạo `.env` trên VM: `cp /opt/grocery/deploy/.env.example /opt/grocery/deploy/.env && chmod 600` rồi điền `POSTGRES_PASSWORD`, `JWT_KEY` (`openssl rand -base64 48`), `AZURE_STORAGE_CONNECTION_STRING`; giữ `SITE_ADDRESS=taphoavuive.duckdns.org`, `WEB_BASE_URL=https://taphoavuive.duckdns.org`. Hoặc `scp` file `.env` đã chuẩn bị ở máy mình rồi `chmod 600`.
- [ ] 9. Web tĩnh: chạy workflow `deploy.yml` (bấm tay), hoặc build local `ng build` rồi `scp -r src/web/dist/web/browser/* deploy@<IP>:/opt/grocery/deploy/web/` và đặt `WEB_DIST_DIR=./web` trong `.env`.
- [ ] 10. Chạy: `cd /opt/grocery/deploy && docker compose -f docker-compose.prod.yml --env-file .env up -d --build` (build API trên VM mất vài phút; hoặc đặt `API_IMAGE` trỏ GHCR rồi `pull`). Lưu ý compose build từ `../src/api`: nếu chưa copy mã nguồn thì dùng `API_IMAGE` từ GHCR.
- [ ] 11. Kiểm: `curl -i https://taphoavuive.duckdns.org/health` trả 200 (chờ 1-2 phút để Caddy xin chứng chỉ); mở web; `/scalar` phải 404; `docker compose ps` đều chạy; `docker compose logs caddy` không lỗi ACME.
- [ ] 12. Tạo tài khoản chủ qua `/api/auth/setup`, báo pm để chạy D-09/D-10.

**Xử lý "Out of capacity" khi tạo A1** (Singapore hay hết chỗ)
1. Thử lại giờ khác (sáng sớm/đêm), đổi Availability Domain nếu region có nhiều AD.
2. Tạo tạm shape nhỏ hơn (2 OCPU/12 GB hoặc 1 OCPU/6 GB), sau đó Edit shape tăng dần (tổng free 4 OCPU/24 GB).
3. Tự thử lại bằng OCI CLI/Terraform (cần API key của chủ dự án; agent không làm).
4. Nâng tài khoản Pay As You Go (vẫn 0đ nếu chỉ dùng tài nguyên Always Free, cần thẻ), thường dễ có chỗ hơn Free Tier thuần.
5. Dự phòng: `VM.Standard.E2.1.Micro` (AMD, 1 GB) chỉ đủ DB + Caddy, không đủ API .NET; nếu kẹt lâu chuyển phương án B hoặc C (mục 3).

## 13. Phương án D: chạy production trên máy Windows + Tailscale Funnel (D-11, tạm thay Oracle)

Đã chạy thử 2026-11-27: `docker compose ps` db healthy, api Up, `http://127.0.0.1:8088/health` = 200, `setup-status` = `needsSetup: true`. File: `deploy/local/docker-compose.local.yml` (override: image amd64, Caddy bind `127.0.0.1:8088` phục vụ web tĩnh `src/web/dist/web/browser` + proxy `/api`, `/health` tới `api:8080`, chặn `/scalar` `/openapi`, API không công bố cổng ra host, project `grocery-prod`, volume riêng `grocery_prod_pgdata`, DB không công bố cổng; không đụng `grocery-db` 5435 hay Postgres Windows), `deploy/local/start.ps1`, `stop.ps1`, `.env.example`.

**Việc của chủ dự án**
1. Cài Tailscale (tailscale.com/download/windows), đăng nhập (gói Personal miễn phí).
2. Admin console > DNS: bật MagicDNS và HTTPS Certificates; chủ tailnet mặc định có quyền bật Funnel (nếu không, thêm thuộc tính `funnel` trong Access controls).
3. Chạy `powershell -File deploy\local\start.ps1` (đã chạy sẵn lần đầu: `deploy/local/.env` có JWT_KEY và mật khẩu DB ngẫu nhiên, đã gitignore). Script gọi `tailscale funnel --bg 8088` nếu có Tailscale; xem URL bằng `tailscale funnel status` (dạng `https://<máy>.<tailnet>.ts.net`).
4. Sửa `deploy/local/.env`: `WEB_BASE_URL=<URL funnel>`; điền `AZURE_STORAGE_CONNECTION_STRING` (để trống thì ảnh lưu đĩa container); chạy lại `start.ps1`.
5. Tạo tài khoản chủ (compose prod không seed): `POST <URL>/api/auth/setup` với header `X-Client: Web`, body theo `docs/04-api-contract.md`; chỉ chạy được một lần.
6. Build APK: `flutter build apk --release --dart-define=API_URL=<URL funnel>`.
7. Dừng: `deploy\local\stop.ps1` (`-Down` xóa container, dữ liệu vẫn nằm trong volume).

**Cảnh báo**: máy phải bật, Docker Desktop chạy và có mạng; sleep/hibernate thì app mất kết nối. Tắt sleep khi cắm điện: Settings > System > Power > "When plugged in, put my device to sleep after" = Never (hoặc `powercfg /change standby-timeout-ac 0`). Container `restart: unless-stopped` tự lên khi Docker Desktop khởi động. Funnel chỉ dùng cổng 443/8443/10000 và có giới hạn băng thông; URL gắn với tên máy/tailnet (đổi là phải build lại APK). Web (D-12): `start.ps1` chạy `npm run build` trước compose; web gọi API cùng origin (URL tương đối `/api`, không cần đổi code); đã verify qua Funnel: `/`, `/health`, `/dang-nhap`, `/api/auth/setup-status` = 200, `/scalar` và `/openapi` = 404.

## 14. Tự phục hồi production local (D-13, đã thực thi 2026-11-27)

Hiện trạng: `deploy/docker-compose.prod.yml` có `restart: unless-stopped` cho cả 4 service nên container chết hoặc Docker khởi động lại sẽ tự lên (trừ khi đã `docker stop`/`stop.ps1` thủ công). Docker Desktop và Tailscale đã được chủ dự án cài và bật tự chạy. Phạm vi: không đụng BIOS và cài đặt máy.

**Script (deploy/local/)**
- `start.ps1 [-NoBuild]`: `-NoBuild` bỏ `npm ci`/`npm run build` (dùng lại `dist`); chờ `docker info` tối đa 5 phút; `compose up -d`; chờ `/health`; `tailscale funnel --bg 8088` (tự tìm `C:\Program Files\Tailscale` nếu chưa có trong PATH); xóa biến môi trường máy `AZURE_*` để dùng `.env`; ghi log `logs/start-YYYYMMDD.log`. Chạy lại nhiều lần an toàn.
- `healthcheck.ps1`: GET `http://127.0.0.1:8088/health`, lấy URL công khai từ `tailscale funnel status` rồi GET `<URL>/health`. Lỗi local thì `compose up -d`; lỗi chỉ ở Funnel thì `funnel --bg 8088`. Tối đa 3 lần sửa liên tiếp (đếm trong `logs/health-state.txt`, về 0 khi OK), sau đó chỉ ghi log. Log `logs/health-YYYYMMDD.log`: xoay vòng khi >512 KB (`.old`), xóa sau 14 ngày; chỉ ghi trạng thái, không ghi bí mật.
- `install-autorecover.ps1 [-Uninstall]`: tạo 2 Scheduled Task chạy dưới user hiện tại, không cần Admin: `GroceryProd-Start` (khi đăng nhập, trễ 1 phút, `start.ps1 -NoBuild`) và `GroceryProd-Health` (mỗi 5 phút, `MultipleInstances=IgnoreNew`, `StartWhenAvailable`, chạy khi dùng pin). `-Uninstall` gỡ cả hai. Chưa chạy; do chủ dự án chạy.
- `deploy/local/logs/` đã thêm vào `.gitignore`.

**Việc của chủ dự án**
- [ ] Chạy `powershell -File deploy\local\install-autorecover.ps1` (PowerShell thường); kiểm tra bằng Task Scheduler.
- [ ] Tự quyết (ngoài phạm vi kỹ sư, không script nào đụng tới): Restore on AC Power Loss trong BIOS, tắt sleep/hibernate khi cắm điện, Active hours của Windows Update, tự đăng nhập Windows (task chạy khi đăng nhập nên cần phiên đăng nhập; không đăng nhập thì không tự lên), Docker Desktop autostart (đã bật), UPS, BitLocker.
- [ ] Tùy chọn: giám sát ngoài (healthchecks.io hoặc UptimeRobot, gói miễn phí, tra lại giá/hạn mức trước khi đăng ký) để được báo khi cả máy sập.

**Đã verify 2026-11-27**: PowerShell parse sạch cả 3 file; `start.ps1 -NoBuild` chạy lặp, `/health` = 200 (local và qua Funnel); `healthcheck.ps1` khi ổn ghi `OK local=200 funnel=200`; `docker stop grocery-prod-caddy-1` rồi `healthcheck.ps1` ghi `LOI local=False` > `compose up -d` > local = 200, Funnel = 200. Chưa verify (cần chủ dự án): Scheduled Task thật, Docker crash, khởi động lại máy.

**Hướng dẫn vận hành (chủ dự án)** – chạy trong PowerShell tại `d:\Project\grocery-store`:

1. Cài tự phục hồi (một lần):
   `powershell -ExecutionPolicy Bypass -File deploy\local\install-autorecover.ps1`
2. Kiểm tra đã cài: `Get-ScheduledTask -TaskName 'GroceryProd-*' | Select TaskName, State` → 2 dòng `Ready`.
3. Thử ngay không cần khởi động lại: `Start-ScheduledTask -TaskName GroceryProd-Health`, rồi xem log mới nhất trong `deploy\local\logs\health-*.log` có dòng `OK local=200 funnel=200`.
4. Thử thật: khởi động lại máy, đăng nhập Windows, đợi khoảng 2–3 phút, mở `https://taphoavuive.basa-pauling.ts.net/health` → `{"status":"ok"}` hoặc 200; log khởi động ở `deploy\local\logs\start-*.log`.
5. Bật tay khi cần: `powershell -ExecutionPolicy Bypass -File deploy\local\start.ps1 -NoBuild` (sau khi đổi code web thì bỏ `-NoBuild` để build lại).
6. Dừng bảo trì: tạm tắt kiểm tra `Disable-ScheduledTask -TaskName GroceryProd-Health`, rồi `deploy\local\stop.ps1`; xong thì `start.ps1 -NoBuild` và `Enable-ScheduledTask -TaskName GroceryProd-Health` (nếu không tắt, healthcheck sẽ tự bật lại server trong 5 phút).
7. Gỡ: `powershell -ExecutionPolicy Bypass -File deploy\local\install-autorecover.ps1 -Uninstall`.

| Hiện tượng | Xem | Cách xử lý |
|---|---|---|
| App/web báo mất kết nối | `health-*.log` | Máy có ngủ/tắt không; chạy `start.ps1 -NoBuild` |
| Log ghi lỗi liên tục, không tự sửa | `logs\health-state.txt` (đã quá 3 lần) | Mở Docker Desktop xem container; sửa xong chạy `start.ps1 -NoBuild` (bộ đếm tự về 0 khi OK) |
| `local=200` nhưng `funnel` lỗi | `tailscale status` | Tailscale đã đăng nhập chưa; `tailscale funnel --bg 8088` |
| Docker chưa chạy sau khi bật máy | `start-*.log` ("chờ docker") | Mở Docker Desktop, chờ xong rồi chạy `start.ps1 -NoBuild` |
| Ảnh sản phẩm lỗi | API log: `docker logs grocery-prod-api-1` | Kiểm tra `AZURE_STORAGE_CONNECTION_STRING` trong `deploy\local\.env`; luôn khởi động bằng `start.ps1` (script bỏ biến môi trường máy trùng tên) |

**Rủi ro còn lại**: mất điện/tắt máy tay thì không tự lên; chưa đăng nhập Windows thì task không chạy (container `unless-stopped` vẫn tự lên nếu Docker engine chạy); mất mạng nhà; hỏng ổ đĩa (sao lưu volume `grocery_prod_pgdata`, mục 8); URL Funnel đổi nếu đổi tên máy/tailnet; Funnel giới hạn băng thông.

## 15. Quy trình build và phát hành APK Android (chuẩn, đã kiểm chứng 2026-12-02)

1. Tăng `version` trong `src/mobile/pubspec.yaml`, dạng `1.1.0+2`: số sau dấu `+` là build number, PHẢI tăng mỗi lần phát hành để cài đè bản cũ (versionCode thực tế ra 2002).
2. Build: `cd src/mobile && flutter build apk --release --split-per-abi --dart-define=API_URL=https://taphoavuive.basa-pauling.ts.net`. Dùng `app-arm64-v8a-release.apk` (~27 MB, chạy mọi điện thoại 64-bit). Không dùng bản gộp `flutter build apk --release` (~75 MB). `app-armeabi-v7a` (~24 MB) chỉ cho máy 32-bit rất cũ; `app-x86_64` chỉ cho emulator.
3. Ký bằng `android/key.properties` (không commit). Kiểm `apksigner verify --print-certs`: SHA-256 phải là `28baf473d415fcb278a81844b1ecaf97714025ca7221bdb5deee171007f42a7b` (trùng bản 1.0.0; khác thì máy không cài đè được). Kiểm `aapt dump badging`: package `vn.grocerystore.app`, versionName đúng.
4. Đặt file vào `release/` (đã gitignore) với tên `TapHoaVV-<version>-arm64.apk`.
5. Thứ tự: triển khai API + web production TRƯỚC bằng `deploy/local/start.ps1`; sao lưu DB trước: `docker exec grocery-prod-db-1 sh -c 'pg_dump -U "$POSTGRES_USER" -Fc "$POSTGRES_DB"' > deploy/local/logs/<tên>.dump`; nếu có migration mới thì thử trên bản sao ở DB dev trước. Sau đó mới phát APK.
6. Lưu ý: KHÔNG sửa applicationId trong `build.gradle.kts` khi build release. Bản test emulator dùng id tạm `.dev` phải khôi phục file (git diff sạch). Không chạy `flutter test integration_test` trên emulator đã cài app test (làm gỡ/hỏng app).

## Câu hỏi mở

Đã chốt: Q-D7, Q-D1 (phương án A), Q-D3 (không bắt buộc dữ liệu tại VN), Q-D4 (APK trực tiếp, đã có tài khoản Play), Q-D5 (DuckDNS + Caddy, mục 3.1), Q-D6 (dùng chung `grocerystoreimg7k3`). Q-D2 đã bỏ (API có `/health`).

- Q-D7 đã chốt: tên miền `taphoavuive.duckdns.org` (đổi tên sau này buộc phát hành APK mới); `API_URL` APK release là `https://taphoavuive.duckdns.org`. Chủ dự án đang tạo tài khoản Oracle Cloud. Sao lưu lên Azure tạm chưa cần (service `backup` tắt mặc định, mục 10).
