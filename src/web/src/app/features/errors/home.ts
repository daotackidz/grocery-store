import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MessageModule } from 'primeng/message';
import { AuthService } from '../../core/auth.service';
import { VndPipe } from '../../core/format';
import { toProblem } from '../../core/problem';
import { vnToday } from '../invoices/invoice.models';

interface Dashboard {
  businessDate: string;
  invoiceCount: number;
  revenue: number;
  lowStockCount: number;
  pendingCount?: number;
}

@Component({
  selector: 'app-home',
  imports: [RouterLink, MessageModule, VndPipe],
  styles: `
    .stats { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 16px; margin-bottom: 16px; }
    .stat-head { display: flex; align-items: center; gap: 8px; color: var(--app-text-muted, #6b6258); font-size: 14px; }
    .stat-value { font-size: 28px; font-weight: 600; margin-top: 8px; }
    .stat-note { color: var(--app-text-muted, #6b6258); font-size: 12px; margin-top: 4px; }
    .stat-link { display: inline-block; margin-top: 8px; font-size: 14px; }
    .pending-card { text-decoration: none; color: inherit; }
    .shortcuts { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 16px; }
    .shortcut { display: flex; align-items: center; gap: 12px; text-decoration: none; color: inherit; }
    .shortcut i { font-size: 20px; color: var(--store-accent, #D97757); }
    .sub { color: var(--app-text-muted, #6b6258); margin: 4px 0 0; font-size: 14px; }
  `,
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <h1>Tổng quan</h1>
          <p class="sub">{{ auth.store()?.name }} · {{ todayLabel }}</p>
        </div>
      </div>
      @if (showStats()) {
        @if (error()) {
          <p-message severity="error" [text]="error()!" styleClass="mb-3" />
        }
        <div class="stats">
          <div class="card">
            <div class="stat-head"><i class="pi pi-receipt" aria-hidden="true"></i>Hóa đơn hôm nay</div>
            <div class="stat-value">{{ data() ? data()!.invoiceCount : '–' }}</div>
            <a class="stat-link" routerLink="/hoa-don" [queryParams]="{ dateFrom: today, dateTo: today }">Xem hóa đơn</a>
          </div>
          <div class="card">
            <div class="stat-head"><i class="pi pi-wallet" aria-hidden="true"></i>Doanh thu hôm nay</div>
            <div class="stat-value">{{ data() ? (data()!.revenue | vnd) : '–' }}</div>
            <div class="stat-note">Chỉ tính hóa đơn Hoàn tất</div>
          </div>
          <div class="card">
            <div class="stat-head"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i>Sản phẩm sắp hết (≤ 5)</div>
            <div class="stat-value">{{ data() ? data()!.lowStockCount : '–' }}</div>
            <a class="stat-link" routerLink="/san-pham" [queryParams]="{ stock: 'low' }">Xem sản phẩm</a>
          </div>
          @if (data()?.pendingCount) {
            <a class="card pending-card" routerLink="/cho-duyet">
              <div class="stat-head"><i class="pi pi-check-square" aria-hidden="true"></i>Chờ duyệt: {{ data()!.pendingCount }}</div>
              <span class="stat-link">Duyệt sản phẩm</span>
            </a>
          }
        </div>
      }
      <div class="shortcuts">
        <a class="card shortcut" routerLink="/san-pham/them"><i class="pi pi-plus" aria-hidden="true"></i><span>Thêm sản phẩm</span></a>
        <a class="card shortcut" routerLink="/hoa-don" [queryParams]="{ dateFrom: today, dateTo: today }"><i class="pi pi-receipt" aria-hidden="true"></i><span>Xem hóa đơn</span></a>
      </div>
    </div>
  `,
})
export class Home {
  readonly auth = inject(AuthService);
  private http = inject(HttpClient);

  readonly data = signal<Dashboard | null>(null);
  readonly error = signal<string | null>(null);
  readonly showStats = computed(() => this.auth.user()?.role !== 'Staff');
  readonly today = vnToday();
  readonly todayLabel = this.today.split('-').reverse().join('/');

  constructor() {
    if (this.showStats()) {
      this.http.get<Dashboard>('/api/dashboard').subscribe({
        next: (d) => this.data.set(d),
        error: (e) => this.error.set(toProblem(e).detail ?? null),
      });
    }
  }
}
