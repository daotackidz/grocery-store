---
description: Chạy một vòng phát triển - giao task, verify, test, sửa lỗi
argument-hint: "[giai đoạn hoặc danh sách task, ví dụ: GD2 hoặc T-201,T-202]"
---

Phạm vi: $ARGUMENTS (để trống = toàn bộ task "Sẵn sàng" của giai đoạn hiện tại trong docs/tasks.md).

1. Đọc docs/tasks.md, lấy các task trong phạm vi có phụ thuộc đã Xong.
2. Giao mỗi task cho đúng agent ghi ở cột Agent. Task khác agent và không phụ thuộc nhau thì gọi song song. Prompt giao việc chỉ gồm: ID task, mô tả, lệnh verify.
3. Agent báo lỗi verify hoặc vướng mắc → giao lại đúng agent đó tối đa 1 lần, vẫn lỗi thì dừng và báo chủ dự án.
4. Khi các task trong phạm vi đã Xong: gọi `tester` test phạm vi vừa làm.
5. Có bug mới → gọi `pm` phân công → giao `FIX-xxx` cho dev → gọi `tester` test lại các bug đó.
6. Lặp bước 5 tối đa 3 vòng. Còn Blocker/Major thì dừng và báo.
7. Báo cáo cuối (≤ 15 dòng): task xong, bug còn mở, đề xuất phạm vi sprint sau.
