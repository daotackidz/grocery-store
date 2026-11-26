import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { MessageModule } from 'primeng/message';
import { TableLazyLoadEvent, TableModule } from 'primeng/table';
import { VndPipe, VnTimePipe } from '../../core/format';
import { toProblem } from '../../core/problem';
import { ProductImage } from '../../shared/product-image';
import { Paged, Product } from '../products/product.models';
import { PendingService } from './pending.service';
import { RejectDialog, RejectTarget } from './reject-dialog';

export const CONFLICT_TEXT = 'Sản phẩm không ở trạng thái chờ duyệt';

@Component({
  selector: 'app-approval-list',
  imports: [RouterLink, ButtonModule, DialogModule, MessageModule, ProductImage, TableModule, VndPipe, VnTimePipe, RejectDialog],
  styles: `
    @media (max-width: 1100px) { :host ::ng-deep .hide-md { display: none; } }
    .thumb { padding: 0; border: 0; background: none; display: inline-flex; cursor: pointer; }
    .thumb:disabled { cursor: default; }
    .nw { white-space: nowrap; }
    .name { font-weight: 500; }
    .barcode { display: block; font-size: 12px; color: var(--app-text-muted); }
    .bulk { margin-bottom: 12px; }
    .empty { display: flex; flex-direction: column; align-items: center; gap: 8px; padding: 24px; color: var(--app-text-muted); }
  `,
  template: `
    <div class="page">
      <div class="page-head">
        <h1>Chờ duyệt ({{ total() }})</h1>
        <p-button label="Tất cả sản phẩm" severity="secondary" [outlined]="true" routerLink="/san-pham" />
      </div>

      @if (loadError()) {
        <p-message severity="error">{{ loadError() }} <a href="javascript:void(0)" (click)="load()">Thử lại</a></p-message>
      }
      @if (selected().length) {
        <div class="bulk">
          <p-button [label]="'Duyệt đã chọn (' + selected().length + ')'" icon="pi pi-check" [loading]="busy()" (onClick)="approveSelected()" />
        </div>
      }

      <div class="table-wrap">
        <p-table [value]="items()" [lazy]="true" (onLazyLoad)="onLazy($event)" [loading]="loading()" dataKey="id"
                 [paginator]="true" [rows]="rows()" [first]="first()" [totalRecords]="total()" [rowsPerPageOptions]="[10, 20, 50]"
                 [selection]="selected()" (selectionChange)="selected.set($event)" [tableStyle]="{ 'min-width': '40rem' }"
                 currentPageReportTemplate="{first}-{last} / {totalRecords}" [showCurrentPageReport]="true">
          <ng-template #header>
            <tr>
              <th style="width: 3rem"><p-tableHeaderCheckbox ariaLabel="Chọn tất cả" /></th>
              <th>Ảnh</th>
              <th>Tên</th>
              <th class="hide-md">Danh mục</th>
              <th class="tnum">Giá bán</th>
              <th>Người tạo</th>
              <th>Giờ tạo</th>
              <th>Hành động</th>
            </tr>
          </ng-template>
          <ng-template #body let-p>
            <tr>
              <td><p-tableCheckbox [value]="p" [ariaLabel]="'Chọn ' + p.name" /></td>
              <td><button type="button" class="thumb" [disabled]="!p.imageUrl" [attr.aria-label]="'Xem ảnh ' + p.name" (click)="viewing.set(p)"><app-product-image [url]="p.thumbUrl" [productId]="p.id" [unavailable]="p.imageUnavailable" [size]="48" [alt]="p.name" /></button></td>
              <td>
                <span class="name">{{ p.name }}</span>
                @if (p.barcode) { <span class="barcode">{{ p.barcode }}</span> }
              </td>
              <td class="hide-md">{{ p.categoryName }}</td>
              <td class="tnum nw">{{ p.salePrice | vnd }}</td>
              <td>{{ p.createdByName || '—' }}</td>
              <td class="nw">{{ p.createdAt ? (p.createdAt | vnTime) : '—' }}</td>
              <td class="nw">
                <p-button label="Duyệt" size="small" (onClick)="approve(p)" />
                <p-button label="Từ chối" size="small" severity="danger" [outlined]="true" (onClick)="rejecting.set({ id: p.id, name: p.name })" />
                <p-button icon="pi pi-pencil" [text]="true" severity="secondary" ariaLabel="Sửa" title="Sửa" [routerLink]="['/san-pham', p.id]" />
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="8"><div class="empty"><i class="pi pi-check-circle" aria-hidden="true"></i><span>Không có sản phẩm chờ duyệt</span></div></td></tr>
          </ng-template>
        </p-table>
      </div>
    </div>
    <p-dialog [visible]="!!viewing()" (visibleChange)="$event || viewing.set(null)" [modal]="true" [dismissableMask]="true" [header]="viewing()?.name ?? ''" [style]="{ width: '90vw', 'max-width': '520px' }">
      <app-product-image [url]="viewing()?.imageUrl" [productId]="viewing()?.id" [unavailable]="viewing()?.imageUnavailable" [full]="true" [size]="440" [alt]="viewing()?.name ?? ''" />
    </p-dialog>
    <app-reject-dialog [target]="rejecting()" (closed)="rejecting.set(null)" (done)="onRejected($event)" />
  `,
})
export class ApprovalList {
  private http = inject(HttpClient);
  private toast = inject(MessageService);
  private pending = inject(PendingService);

  items = signal<Product[]>([]);
  total = signal(0);
  loading = signal(true);
  loadError = signal<string | null>(null);
  selected = signal<Product[]>([]);
  rejecting = signal<RejectTarget | null>(null);
  busy = signal(false);
  viewing = signal<Product | null>(null);
  first = signal(0);
  rows = signal(20);

  onLazy(e: TableLazyLoadEvent): void {
    this.first.set(e.first ?? 0);
    this.rows.set(e.rows ?? 20);
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadError.set(null);
    const params = new HttpParams()
      .set('approvalStatus', 'Pending')
      .set('page', Math.floor(this.first() / this.rows()) + 1)
      .set('pageSize', this.rows());
    this.http.get<Paged<Product>>('/api/products', { params }).subscribe({
      next: (r) => {
        this.items.set(r.items);
        this.total.set(r.totalItems);
        this.selected.set([]);
        this.loading.set(false);
        this.pending.count.set(r.totalItems);
      },
      error: (e) => {
        this.loading.set(false);
        this.loadError.set(toProblem(e).detail ?? null);
      },
    });
  }

  approve(p: Product): void {
    this.http.post(`/api/products/${p.id}/approve`, {}).subscribe({
      next: () => {
        this.toast.add({ severity: 'success', summary: `Đã duyệt ${p.name}` });
        this.load();
      },
      error: (e) => this.onError(e),
    });
  }

  approveSelected(): void {
    const ids = this.selected().map((p) => p.id);
    if (!ids.length || this.busy()) return;
    this.busy.set(true);
    this.http.post<{ approved: number[]; failed: { id: number; message: string }[] }>('/api/products/approve-batch', { ids }).subscribe({
      next: (r) => {
        this.busy.set(false);
        if (r.approved.length) this.toast.add({ severity: 'success', summary: `Đã duyệt ${r.approved.length} sản phẩm` });
        if (r.failed.length) this.toast.add({ severity: 'warn', summary: `${r.failed.length} sản phẩm không duyệt được`, detail: r.failed[0].message });
        this.load();
      },
      error: (e) => {
        this.busy.set(false);
        this.onError(e);
      },
    });
  }

  onRejected(r: { conflict: boolean }): void {
    this.rejecting.set(null);
    if (r.conflict) this.toast.add({ severity: 'warn', summary: CONFLICT_TEXT });
    else this.toast.add({ severity: 'success', summary: 'Đã từ chối sản phẩm' });
    this.load();
  }

  private onError(e: unknown): void {
    const p = toProblem(e);
    if (p.status === 409) this.toast.add({ severity: 'warn', summary: CONFLICT_TEXT });
    else this.toast.add({ severity: 'error', summary: 'Không duyệt được', detail: p.detail });
    this.load();
  }
}
