import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { AuthService } from '../../core/auth.service';
import { VndPipe, VnTimePipe } from '../../core/format';
import { toProblem } from '../../core/problem';
import { InvoiceDetail as Invoice, paymentLabel, statusLabel } from './invoice.models';

@Component({
  selector: 'app-invoice-detail',
  imports: [FormsModule, RouterLink, ButtonModule, DialogModule, MessageModule, TableModule, TagModule, TextareaModule, VndPipe, VnTimePipe],
  templateUrl: './invoice-detail.html',
  styleUrl: './invoice-detail.scss',
})
export class InvoiceDetail {
  private http = inject(HttpClient);
  private toast = inject(MessageService);
  private auth = inject(AuthService);
  private id = inject(ActivatedRoute).snapshot.paramMap.get('id');

  readonly paymentLabel = paymentLabel;
  readonly statusLabel = statusLabel;
  inv = signal<Invoice | null>(null);
  loadError = signal<string | null>(null);
  readOnly = computed(() => this.auth.store()?.isActive === false);
  canCancel = computed(() => this.auth.user()?.role !== 'Staff' && !this.readOnly() && this.inv()?.status === 'Completed');

  dialog = signal(false);
  reason = signal('');
  reasonError = signal<string | null>(null);
  saving = signal(false);

  constructor() {
    this.load();
  }

  load(): void {
    this.loadError.set(null);
    this.http.get<Invoice>(`/api/invoices/${this.id}`).subscribe({
      next: (r) => this.inv.set(r),
      error: (e) => this.loadError.set(toProblem(e).detail ?? 'Không tìm thấy hóa đơn.'),
    });
  }

  openCancel(): void {
    this.reason.set('');
    this.reasonError.set(null);
    this.dialog.set(true);
  }

  confirmCancel(): void {
    const reason = this.reason().trim();
    if (!reason) return void this.reasonError.set('Vui lòng nhập lý do hủy.');
    if (reason.length > 300) return void this.reasonError.set('Lý do tối đa 300 ký tự.');
    if (this.saving()) return;
    this.saving.set(true);
    this.http.post<Invoice>(`/api/invoices/${this.id}/cancel`, { reason }).subscribe({
      next: (r) => {
        this.saving.set(false);
        this.dialog.set(false);
        this.inv.set(r);
        this.toast.add({ severity: 'success', summary: 'Đã hủy hóa đơn' });
      },
      error: (e) => {
        this.saving.set(false);
        const p = toProblem(e);
        if (p.code === 'INVOICE_ALREADY_CANCELLED') {
          this.dialog.set(false);
          this.toast.add({ severity: 'warn', summary: p.detail ?? 'Hóa đơn này đã được hủy trước đó.' });
          this.load();
        } else {
          this.reasonError.set(p.errors?.['reason']?.[0] ?? p.detail ?? null);
        }
      },
    });
  }
}
