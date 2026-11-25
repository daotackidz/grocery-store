import { HttpClient } from '@angular/common/http';
import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { VnTimePipe } from '../../core/format';
import { toProblem } from '../../core/problem';
import { Product } from '../products/product.models';
import { MovementPage, StockMovement, deltaText, movementLabel, parseQty } from './stock.models';

/** W10: dialog điều chỉnh tồn (UC-23), mở từ W08 */
@Component({
  selector: 'app-stock-adjust-dialog',
  imports: [FormsModule, ButtonModule, DialogModule, InputTextModule, VnTimePipe],
  template: `
    <p-dialog header="Điều chỉnh tồn" [visible]="!!product()" (visibleChange)="!$event && closed.emit()" [modal]="true" [style]="{ width: '520px', maxWidth: '95vw' }">
      @if (product(); as p) {
        <div class="stack">
          <div class="prod"><strong>{{ p.name }}</strong><span class="mono muted">{{ p.code }}</span></div>
          <div class="two">
            <div class="field">
              <label>Tồn hiện tại</label>
              <div class="cur"><strong class="tnum">{{ p.stockQty }}</strong> <span class="muted">{{ p.unitName }}</span></div>
            </div>
            <div class="field">
              <label for="adjqty">Tồn mới *</label>
              <input pInputText id="adjqty" inputmode="numeric" maxlength="7" placeholder="VD: 48" [class.invalid]="!!errQty()" [ngModel]="qtyText()" (ngModelChange)="qtyText.set($event); serverQty.set(null)" />
              @if (errQty()) { <span class="error" role="alert">{{ errQty() }}</span> }
            </div>
          </div>
          @if (changeText(); as c) { <div class="change" role="status">{{ c }}</div> }
          <div class="field">
            <label for="adjreason">Lý do *</label>
            <input pInputText id="adjreason" maxlength="300" placeholder="VD: Kiểm kê thực tế lệch, hàng hư hỏng" [class.invalid]="!!errReason()" [ngModel]="reason()" (ngModelChange)="reason.set($event); serverReason.set(null)" />
            @if (errReason()) { <span class="error" role="alert">{{ errReason() }}</span> }
          </div>
          @if (formError()) { <span class="error" role="alert">{{ formError() }}</span> }
          <div>
            <strong>Lịch sử gần đây</strong>
            @if (history().length) {
              <table class="hist">
                <thead><tr><th>Giờ</th><th>Trước</th><th>Sau</th><th>Lý do</th><th>Người</th></tr></thead>
                <tbody>
                  @for (m of history(); track m.id) {
                    <tr>
                      <td>{{ m.createdAt | vnTime }}</td>
                      <td class="tnum">{{ m.qtyBefore }}</td>
                      <td class="tnum">{{ m.qtyAfter }} ({{ delta(m.quantityDelta) }})</td>
                      <td>{{ m.reason ?? label(m.movementType) }}</td>
                      <td>{{ m.createdByName }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            } @else {
              <div class="muted">Chưa có lịch sử.</div>
            }
          </div>
        </div>
      }
      <ng-template #footer>
        <p-button label="Hủy" severity="secondary" [outlined]="true" (onClick)="closed.emit()" />
        <p-button label="Lưu điều chỉnh" [loading]="busy()" (onClick)="submit()" />
      </ng-template>
    </p-dialog>
  `,
  styles: `
    .muted { color: var(--app-text-muted); }
    .mono { font-family: ui-monospace, Consolas, monospace; font-size: 13px; }
    .prod { display: flex; flex-direction: column; gap: 2px; }
    .two { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; }
    .cur { padding: 8px 0; }
    .change { background: var(--app-surface-alt, #f5f4ed); border-radius: 8px; padding: 8px 12px; font-weight: 600; }
    .hist { width: 100%; margin-top: 4px; font-size: 13px; border-collapse: collapse; }
    .hist th { text-align: left; color: var(--app-text-muted); font-weight: 500; padding: 4px 8px 4px 0; }
    .hist td { padding: 4px 8px 4px 0; border-top: 1px solid var(--app-border); }
    .hist td.tnum { text-align: left; font-weight: 400; }
    input { width: 100%; }
    input.invalid { border-color: #b23a2b; }
  `,
})
export class StockAdjustDialog {
  private http = inject(HttpClient);
  private toast = inject(MessageService);

  product = input<Product | null>(null);
  closed = output<void>();
  saved = output<void>();

  readonly delta = deltaText;
  readonly label = movementLabel;
  qtyText = signal('');
  newQty = computed(() => parseQty(this.qtyText()));
  changeText = computed(() => {
    const p = this.product();
    const q = this.newQty();
    return p && q !== null ? `Thay đổi: ${deltaText(q - p.stockQty)} (${p.stockQty} -> ${q})` : null;
  });
  reason = signal('');
  submitted = signal(false);
  serverQty = signal<string | null>(null);
  serverReason = signal<string | null>(null);
  // Lỗi tính từ giá trị hiện tại của ô (sau lần Lưu đầu), không giữ lại từ lúc submit
  errQty = computed(() => {
    if (!this.submitted()) return null;
    const p = this.product();
    const qty = this.newQty();
    if (!this.qtyText().trim()) return 'Vui lòng nhập tồn mới.';
    if (qty === null) return 'Tồn mới phải là số nguyên từ 0 đến 999999.';
    if (p && qty === p.stockQty) return 'Tồn không thay đổi.';
    return this.serverQty();
  });
  errReason = computed(() => {
    if (!this.submitted()) return null;
    return this.reason().trim() ? this.serverReason() : 'Vui lòng nhập lý do điều chỉnh.';
  });
  formError = signal<string | null>(null);
  busy = signal(false);
  history = signal<StockMovement[]>([]);

  constructor() {
    effect(() => {
      const p = this.product();
      this.qtyText.set('');
      this.reason.set('');
      this.submitted.set(false);
      this.serverQty.set(null);
      this.serverReason.set(null);
      this.formError.set(null);
      this.history.set([]);
      if (!p) return;
      this.http.get<MovementPage>('/api/stock-movements', { params: { productId: p.id, pageSize: 5, type: 'Adjust' } }).subscribe({
        next: (r) => this.history.set(r.items),
        error: () => undefined,
      });
    });
  }

  submit(): void {
    const p = this.product();
    if (!p || this.busy()) return;
    const qty = this.newQty();
    const reason = this.reason().trim();
    this.submitted.set(true);
    this.formError.set(null);
    if (this.errQty() || this.errReason()) return;
    this.busy.set(true);
    this.http.post(`/api/products/${p.id}/stock-adjustments`, { newQty: qty, reason }).subscribe({
      next: () => {
        this.busy.set(false);
        this.toast.add({ severity: 'success', summary: 'Đã điều chỉnh tồn', detail: `${p.name}: ${p.stockQty} → ${qty}` });
        this.saved.emit();
      },
      error: (e) => {
        this.busy.set(false);
        const pr = toProblem(e);
        const q = pr.errors?.['newQty']?.[0];
        const r = pr.errors?.['reason']?.[0];
        if (q) this.serverQty.set(q);
        if (r) this.serverReason.set(r);
        if (!q && !r) this.formError.set(pr.detail ?? null);
      },
    });
  }
}
