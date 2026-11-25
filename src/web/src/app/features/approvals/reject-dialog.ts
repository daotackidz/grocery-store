import { HttpClient } from '@angular/common/http';
import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { toProblem } from '../../core/problem';

export interface RejectTarget {
  id: number;
  name: string;
}

/** Dialog "Từ chối" dùng chung W22 và W09 */
@Component({
  selector: 'app-reject-dialog',
  imports: [FormsModule, ButtonModule, DialogModule, InputTextModule],
  template: `
    <p-dialog header="Từ chối sản phẩm" [visible]="!!target()" (visibleChange)="!$event && closed.emit()" [modal]="true" [style]="{ width: '440px', maxWidth: '95vw' }">
      <div class="stack">
        <div><strong>{{ target()?.name }}</strong></div>
        <div class="field">
          <label for="rejreason">Lý do *</label>
          <input pInputText id="rejreason" maxlength="300" placeholder="VD: Sai giá, trùng sản phẩm" [ngModel]="reason()" (ngModelChange)="reason.set($event)" />
          @if (error()) { <span class="error" role="alert">{{ error() }}</span> }
        </div>
      </div>
      <ng-template #footer>
        <p-button label="Hủy" severity="secondary" [outlined]="true" (onClick)="closed.emit()" />
        <p-button label="Từ chối" severity="danger" [loading]="busy()" (onClick)="submit()" />
      </ng-template>
    </p-dialog>
  `,
})
export class RejectDialog {
  private http = inject(HttpClient);
  target = input<RejectTarget | null>(null);
  closed = output<void>();
  /** `conflict` = true khi API trả 409 */
  done = output<{ conflict: boolean }>();

  reason = signal('');
  error = signal<string | null>(null);
  busy = signal(false);

  constructor() {
    effect(() => {
      this.target();
      this.reason.set('');
      this.error.set(null);
    });
  }

  submit(): void {
    const t = this.target();
    const reason = this.reason().trim();
    if (!t || this.busy()) return;
    if (!reason) {
      this.error.set('Vui lòng nhập lý do từ chối');
      return;
    }
    this.busy.set(true);
    this.http.post(`/api/products/${t.id}/reject`, { reason }).subscribe({
      next: () => {
        this.busy.set(false);
        this.done.emit({ conflict: false });
      },
      error: (e) => {
        this.busy.set(false);
        const p = toProblem(e);
        if (p.status === 409) this.done.emit({ conflict: true });
        else this.error.set(p.errors?.['reason']?.[0] ?? p.detail ?? null);
      },
    });
  }
}
