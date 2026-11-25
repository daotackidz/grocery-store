import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { AuthService } from '../../core/auth.service';
import { MeResponse } from '../../core/models';
import { toProblem } from '../../core/problem';

@Component({
  selector: 'app-select-store',
  imports: [FormsModule, ButtonModule, InputTextModule, MessageModule],
  template: `
    <div class="auth-page">
      <div class="auth-card" style="max-width: 720px">
        <div class="brand"><i class="pi pi-shop" aria-hidden="true"></i> Quản lý cửa hàng tạp hóa</div>
        <h1>Chọn cửa hàng để làm việc</h1>
        @if (error()) { <p-message severity="error">{{ error() }}</p-message> }
        @if (stores().length > 8) {
          <input pInputText placeholder="Tìm cửa hàng" [ngModel]="query()" (ngModelChange)="query.set($event)" aria-label="Tìm cửa hàng" />
        }
        @if (loading()) {
          <p>Đang tải...</p>
        } @else if (!shown().length) {
          <div class="empty"><i class="pi pi-inbox" aria-hidden="true"></i>
            <span>{{ stores().length ? 'Không có kết quả' : 'Bạn chưa được gán cửa hàng nào. Liên hệ SuperAdmin.' }}</span></div>
        } @else {
          <div class="grid" role="listbox" aria-label="Danh sách cửa hàng">
            @for (s of shown(); track s.id) {
              <button type="button" class="store" role="option" [class.sel]="s.id === selected()"
                      [attr.aria-selected]="s.id === selected()" (click)="selected.set(s.id)" (dblclick)="enter()">
                <span class="dot" [style.background]="s.color"></span>
                <span class="info">
                  <strong>{{ s.name }}</strong>
                  <span class="muted">{{ s.storeCode }}@if (s.address) { · {{ s.address }} }</span>
                </span>
                @if (s.id === last()) { <span class="tag">Dùng gần nhất</span> }
                @if (!s.isActive) { <span class="tag off">Ngưng hoạt động</span> }
              </button>
            }
          </div>
        }
        <div class="form-actions" style="justify-content: space-between">
          <p-button label="Đăng xuất" icon="pi pi-sign-out" severity="secondary" [text]="true" (onClick)="auth.logout()" />
          <p-button label="Vào cửa hàng" [disabled]="!selected()" [loading]="entering()" (onClick)="enter()" />
        </div>
      </div>
    </div>
  `,
  styles: `
    .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(260px, 1fr)); gap: 12px; }
    .store { display: flex; align-items: center; gap: 12px; padding: 12px 16px; text-align: left; font: inherit; cursor: pointer;
      background: var(--app-surface); border: 1px solid var(--app-border); border-radius: 12px; flex-wrap: wrap; }
    .store:hover { background: var(--app-hover); }
    .store.sel { border: 2px solid var(--app-primary); padding: 11px 15px; }
    .info { display: flex; flex-direction: column; flex: 1; min-width: 0; }
    .muted { color: var(--app-text-secondary); font-size: 12px; }
    .tag { background: var(--app-oat); border-radius: 6px; padding: 0 8px; font-size: 12px; }
    .tag.off { background: #f7e1dc; color: #b23a2b; }
  `,
})
export class SelectStore {
  readonly auth = inject(AuthService);
  private router = inject(Router);

  stores = signal<MeResponse['stores']>([]);
  last = signal<number | null>(null);
  selected = signal<number | null>(null);
  query = signal('');
  loading = signal(true);
  entering = signal(false);
  error = signal<string | null>(null);
  shown = computed(() => {
    const q = this.query().trim().toLowerCase();
    return this.stores().filter((s) => !q || `${s.name} ${s.storeCode}`.toLowerCase().includes(q));
  });

  constructor() {
    this.auth.loadMe().subscribe({
      next: (m) => {
        this.stores.set(m.stores);
        this.last.set(m.lastStoreId);
        // Chọn sẵn cửa hàng dùng gần nhất, nếu còn được gán
        this.selected.set(m.stores.find((s) => s.id === m.lastStoreId)?.id ?? (m.stores.length === 1 ? m.stores[0].id : null));
        this.loading.set(false);
      },
      error: (e) => {
        this.loading.set(false);
        this.error.set(toProblem(e).detail ?? null);
      },
    });
  }

  enter(): void {
    const id = this.selected();
    if (!id || this.entering()) return;
    this.entering.set(true);
    this.auth.selectStore(id).subscribe({
      next: (r) => void this.router.navigateByUrl(r.user.mustChangePassword ? '/doi-mat-khau' : '/'),
      error: (e) => {
        this.entering.set(false);
        this.error.set(toProblem(e).detail ?? null);
      },
    });
  }
}
