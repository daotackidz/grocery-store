---
description: Khởi động dự án - nghiệp vụ, kế hoạch, thiết kế DB và UI
---

Bạn là điều phối viên. Subagent không gọi được nhau, nên bạn giao việc theo thứ tự sau. Chỉ chuyển dữ liệu qua file trong docs/, không tóm tắt lại nội dung file.

1. Gọi agent `ba` viết docs/01-nghiep-vu.md.
   → Nếu có "Câu hỏi mở", hỏi chủ dự án ngay, ghi câu trả lời vào cuối file đó, gọi lại `ba` để cập nhật.
2. Gọi agent `pm` lập kế hoạch và chia task vào docs/tasks.md.
3. DỪNG: tóm tắt phạm vi MVP và số task, chờ chủ dự án duyệt.
4. Sau khi duyệt: gọi song song `db` (docs/02-thiet-ke-db.md) và `designer` (docs/03-thiet-ke-ui.md; màn hình dựng trên canvas artifact claude.ai).
5. DỪNG: báo đường dẫn ERD và mockup để chủ dự án xem, chờ duyệt.
6. Sau khi duyệt: gọi `pm` cập nhật tasks.md theo thiết kế đã chốt, rồi báo chạy `/sprint`.
