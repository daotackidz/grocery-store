# CLAUDE.md

Behavioral guidelines to reduce common LLM coding mistakes. Merge with project-specific instructions as needed.

**Tradeoff:** These guidelines bias toward caution over speed. For trivial tasks, use judgment.

## 1. Think Before Coding

**Don't assume. Don't hide confusion. Surface tradeoffs.**

Before implementing:
- State your assumptions explicitly. If uncertain, ask.
- If multiple interpretations exist, present them - don't pick silently.
- If a simpler approach exists, say so. Push back when warranted.
- If something is unclear, stop. Name what's confusing. Ask.

## 2. Simplicity First

**Minimum code that solves the problem. Nothing speculative.**

- No features beyond what was asked.
- No abstractions for single-use code.
- No "flexibility" or "configurability" that wasn't requested.
- No error handling for impossible scenarios.
- If you write 200 lines and it could be 50, rewrite it.

Ask yourself: "Would a senior engineer say this is overcomplicated?" If yes, simplify.

## 3. Surgical Changes

**Touch only what you must. Clean up only your own mess.**

When editing existing code:
- Don't "improve" adjacent code, comments, or formatting.
- Don't refactor things that aren't broken.
- Match existing style, even if you'd do it differently.
- If you notice unrelated dead code, mention it - don't delete it.

When your changes create orphans:
- Remove imports/variables/functions that YOUR changes made unused.
- Don't remove pre-existing dead code unless asked.

The test: Every changed line should trace directly to the user's request.

## 4. Goal-Driven Execution

**Define success criteria. Loop until verified.**

Transform tasks into verifiable goals:
- "Add validation" → "Write tests for invalid inputs, then make them pass"
- "Fix the bug" → "Write a test that reproduces it, then make it pass"
- "Refactor X" → "Ensure tests pass before and after"

For multi-step tasks, state a brief plan:
```
1. [Step] → verify: [check]
2. [Step] → verify: [check]
3. [Step] → verify: [check]
```

Strong success criteria let you loop independently. Weak criteria ("make it work") require constant clarification.

---

**These guidelines are working if:** fewer unnecessary changes in diffs, fewer rewrites due to overcomplication, and clarifying questions come before implementation rather than after mistakes.

---

# Quy định riêng của dự án: Quản lý cửa hàng tạp hóa

## Phạm vi
- `src/api` – ASP.NET Core Web API (.NET 10 LTS), EF Core + Npgsql, PostgreSQL 16.
- `src/web` – Website quản trị Angular (bản ổn định mới nhất, standalone + signals), PrimeNG.
- `src/mobile` – App Flutter (stable), quét QR/barcode bằng `mobile_scanner`.
- `docs/` – Toàn bộ tài liệu, là nguồn sự thật duy nhất giữa các agent.

## Luồng tài liệu (agent chỉ trao đổi qua file)
| File | Chủ sở hữu | Người đọc |
|---|---|---|
| docs/00-ke-hoach.md | pm | tất cả |
| docs/01-nghiep-vu.md | ba | pm, db, designer, dev, tester |
| docs/02-thiet-ke-db.md | db | backend-dev, tester |
| docs/03-thiet-ke-ui.md + canvas https://claude.ai/artifact/4QmtCjJZfqxK69F9y9R5Cm | designer | web-dev, mobile-dev |
| docs/04-api-contract.md | backend-dev | web-dev, mobile-dev, tester |
| docs/05-test-cases.md | tester | pm |
| docs/tasks.md | pm | tất cả (dev chỉ sửa cột Trạng thái của task mình) |
| docs/bugs.md | tester ghi, pm phân công | dev |

Agent không tự sửa file của agent khác. Thấy sai thì ghi vào mục "Câu hỏi mở" trong file của mình hoặc báo trong kết quả trả về.

## Quy tắc code
- Comment bằng tiếng Việt, chỉ khi logic không tự giải thích được. Không comment mô tả lại code.
- Không giải thích code trong câu trả lời; chỉ báo: file đã đổi, kết quả verify, vấn đề còn tồn.
- Tên biến/hàm/bảng bằng tiếng Anh. Text hiển thị cho người dùng bằng tiếng Việt.
- Tiền tệ VND, lưu `numeric(18,2)`; thời gian lưu `timestamptz` (UTC), hiển thị giờ Việt Nam.
- Mỗi task chỉ xong khi lệnh verify trong docs/tasks.md chạy pass.

## Tiết kiệm token
- Đọc đúng file cần thiết, dùng Grep/Glob trước khi Read cả file lớn.
- Kết quả trả về của agent ≤ 15 dòng: đã làm gì, verify ra sao, việc tiếp theo.
- Không dán lại nội dung file vào câu trả lời; trỏ đường dẫn.

## Cổng/địa chỉ chạy local
- API: http://localhost:5080 (Swagger/Scalar: /scalar)
- Web: http://localhost:4200
- App trên Android emulator gọi API qua http://10.0.2.2:5080
- PostgreSQL: localhost:5435, db `grocery`, user `grocery`, pass `grocery_dev` (chỉ dùng dev)
