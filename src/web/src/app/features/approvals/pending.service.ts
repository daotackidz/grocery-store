import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';

/** Số sản phẩm chờ duyệt của cửa hàng đang chọn (dùng ở menu, W07, W22) */
@Injectable({ providedIn: 'root' })
export class PendingService {
  private http = inject(HttpClient);
  readonly count = signal(0);

  refresh(): void {
    this.http.get<{ pendingCount?: number }>('/api/dashboard').subscribe({
      next: (d) => this.count.set(d.pendingCount ?? 0),
      error: () => undefined,
    });
  }
}
