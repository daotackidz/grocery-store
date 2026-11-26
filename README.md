# Grocery Store – Hướng dẫn khởi chạy trên VS Code

## 1. Cài đặt một lần
| Công cụ | Kiểm tra |
|---|---|
| VS Code + extension **Claude Code** | biểu tượng Claude ở thanh bên |
| .NET 10 SDK + `dotnet tool install -g dotnet-ef` | `dotnet --version`, `dotnet ef --version` |
| Node.js LTS (≥ 22) + `npm i -g @angular/cli` | `node -v`, `ng version` |
| Flutter SDK (stable) + Android Studio (SDK, 1 AVD Android) | `flutter doctor` không lỗi mục Android |
| Docker Desktop | `docker compose version` |
| Google Chrome | – |
| psql (PostgreSQL client) | `psql --version` |

Extension nên có: C# Dev Kit, Angular Language Service, Flutter, Markdown Preview Mermaid Support (xem ERD).

## 2. Mở dự án
```bash
# giải nén, mở thư mục grocery-store bằng VS Code
docker compose up -d                      # PostgreSQL ở localhost:5435
git init && git add . && git commit -m "init"
```
Mở **Claude Code** trong VS Code. Lần đầu, Claude Code hỏi có bật MCP `chrome-devtools` và `mobile` trong `.mcp.json` không: chọn đồng ý.

**Windows**: nếu MCP không khởi động được, sửa `.mcp.json` thành `"command": "cmd", "args": ["/c", "npx", "-y", "..."]`.

Kiểm tra: gõ `/agents` để thấy 8 agent, gõ `/mcp` để thấy 2 MCP server.

## 3. Cấp quyền cho agent (bạn tự làm)
Tạo file `.claude/settings.json` với quyền bạn chấp nhận. Mẫu dưới đây cho agent tự chạy lệnh build/test, thao tác Chrome, emulator và psql mà không hỏi lại từng lần; chặn `git push` và `rm -rf`:
```json
{
  "model": "sonnet",
  "permissions": {
    "allow": [
      "Edit", "Write", "WebSearch", "WebFetch",
      "Bash(dotnet:*)", "Bash(npm:*)", "Bash(npx:*)", "Bash(ng:*)",
      "Bash(flutter:*)", "Bash(dart:*)", "Bash(adb:*)", "Bash(emulator:*)",
      "Bash(psql:*)", "Bash(docker compose:*)", "Bash(curl:*)",
      "Bash(git status:*)", "Bash(git diff:*)", "Bash(git add:*)", "Bash(git commit:*)",
      "mcp__chrome-devtools", "mcp__mobile"
    ],
    "deny": ["Bash(git push:*)", "Bash(rm -rf:*)", "Read(./.env)"]
  }
}
```
`"model": "sonnet"` giữ phiên điều phối ở model rẻ; mỗi agent đã tự khai báo model trong `.claude/agents/*.md`.

## 4. Quy trình làm việc
| Bước | Gõ trong Claude Code | Bạn làm gì |
|---|---|---|
| 1 | `/kickoff` | Trả lời câu hỏi nghiệp vụ, duyệt phạm vi MVP |
| 2 | (kickoff tiếp tục) | Xem ERD trong `docs/02-thiet-ke-db.md`, mở canvas thiết kế https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm, duyệt |
| 3 | `/sprint GD0` | Scaffold 3 dự án |
| 4 | `/sprint GD2` … `/sprint GD6` | Mỗi sprint tự giao task → verify → tester test → PM phân bug → dev sửa |
| 5 | `/test web`, `/test app` | Test lại riêng một phần khi cần |

Gọi lẻ một agent: `Dùng agent db thêm bảng nhà cung cấp theo task T-xxx`.

## 5. Chạy thủ công các thành phần
```bash
dotnet run --project src/api/GroceryStore.Api --urls http://localhost:5080
cd src/web && ng serve                        # http://localhost:4200
emulator -avd <ten_avd>                       # hoặc mở từ Android Studio
cd src/mobile && flutter run --dart-define=API_URL=http://10.0.2.2:5080
```

## 6. Cấu trúc
```
CLAUDE.md               quy tắc chung cho mọi agent
.claude/agents/         pm, ba, designer, db, backend-dev, web-dev, mobile-dev, tester
.claude/commands/       /kickoff, /sprint, /test
.mcp.json               chrome-devtools (test web), mobile (test emulator)
docs/                   kế hoạch, nghiệp vụ, DB, UI, API, test case, task, bug
src/api | src/web | src/mobile   (agent tạo ở GĐ0)
```

## 7. Lưu ý
- Subagent không gọi được nhau: phiên chính điều phối qua `/kickoff` và `/sprint`, agent trao đổi với nhau qua file trong `docs/`.
- Tester chỉ đọc và ghi bug, không sửa code; mật khẩu DB trong dự án chỉ dùng cho dev.
- Mỗi sprint giới hạn 3 vòng sửa lỗi để tránh tốn token. Còn Blocker thì Claude dừng lại hỏi bạn.

## 8. Lưu trữ ảnh sản phẩm
- Mặc định (không có chuỗi kết nối Azure): ảnh lưu ổ đĩa tại `Storage:RootPath` (mặc định `./storage/product-images`).
- Có `Storage:Azure:ConnectionString`: dùng Azure Blob, container `Storage:Azure:Container` (mặc định `product-images`), tự tạo nếu chưa có, luôn riêng tư.
- Không ghi chuỗi kết nối vào file trong repo. Dev: `dotnet user-secrets set "Storage:Azure:ConnectionString" "<chuỗi>" --project src/api/GroceryStore.Api`. Máy chủ: biến môi trường `Storage__Azure__ConnectionString`.
- Thử cục bộ bằng Azurite (không chạy mặc định): `docker compose --profile azurite up -d azurite`, rồi đặt chuỗi kết nối mặc định của Azurite là `UseDevelopmentStorage=true` qua user-secrets như trên.
