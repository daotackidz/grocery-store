# Bảng task

Trạng thái: `Chờ` · `Sẵn sàng` · `Đang làm` · `Xong` · `Lỗi`

| ID | GĐ | Mô tả | Agent | Phụ thuộc | Verify | Trạng thái |
|---|---|---|---|---|---|---|
| T-001 | GĐ1 | Viết docs/01-nghiep-vu.md | ba | – | File có ma trận quyền, use case, tiêu chí chấp nhận | Sẵn sàng |
| T-002 | GĐ1 | Cập nhật kế hoạch, chia task GĐ0–GĐ6 | pm | T-001 | tasks.md có task cho mọi use case MVP | Chờ |
| T-003 | GĐ0 | Scaffold API .NET 10 + project test, kết nối PostgreSQL, endpoint /health | backend-dev | – | `dotnet build src/api` và `dotnet test src/api` pass; GET /health trả 200 | Sẵn sàng |
| T-004 | GĐ0 | Scaffold Angular + PrimeNG, layout trống, proxy tới API | web-dev | – | `npm run build` pass | Sẵn sàng |
| T-005 | GĐ0 | Scaffold Flutter + cấu trúc thư mục + gói nền | mobile-dev | – | `flutter analyze` và `flutter test` pass | Sẵn sàng |
