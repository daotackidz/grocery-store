---
description: Gọi tester kiểm thử một phạm vi rồi để PM phân công sửa lỗi
argument-hint: "[web | app | api | tên chức năng]"
---

1. Gọi agent `tester` kiểm thử phạm vi: $ARGUMENTS (trống = toàn bộ chức năng đã Xong).
2. Có bug mới → gọi `pm` phân loại và tạo task FIX trong docs/tasks.md.
3. Báo số pass/fail và danh sách FIX cần chạy bằng `/sprint FIX-...`.
