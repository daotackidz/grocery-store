import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableLazyLoadEvent, TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Breadcrumb } from '../../shared/breadcrumb';
import { RangeSelect, RangePreset } from '../../shared/range-select';
import { VnTimePipe } from '../../core/format';
import { toList, toProblem } from '../../core/problem';
import { vnToday } from '../invoices/invoice.models';
import { MOVEMENT_LABELS, MovementPage, MovementType, StockMovement, deltaText, vnDaysAgo } from './stock.models';

interface Seller {
  id: number;
  fullName: string;
}

/** W20: sổ tồn toàn cửa hàng; có `productId` thì là tab "Lịch sử tồn" của sản phẩm */
@Component({
  selector: 'app-stock-ledger',
  imports: [FormsModule, RouterLink, ButtonModule, InputTextModule, MessageModule, SelectModule, TableModule, TagModule, VnTimePipe, Breadcrumb, RangeSelect],
  template: `
    <div [class.page]="!productId()">
      @if (!productId()) {
        <div class="page-head">
          <div>
            <app-breadcrumb [trail]="['Kho', 'Sổ tồn']" />
            <h1>Sổ tồn</h1>
            <p class="desc">Lịch sử mọi biến động tồn của cửa hàng: tồn ban đầu, bán, hủy hóa đơn, điều chỉnh. Chỉ xem.</p>
          </div>
        </div>
      }

      <div class="filters">
        @if (!productId()) {
          <span class="search">
            <i class="pi pi-search" aria-hidden="true"></i>
            <input pInputText type="search" placeholder="Tìm sản phẩm theo tên, mã hoặc barcode" aria-label="Tìm sản phẩm"
                   [ngModel]="search()" (ngModelChange)="onSearchInput($event)" />
          </span>
        }
        <p-select [options]="typeOptions" optionLabel="label" optionValue="value" [ngModel]="type()" (ngModelChange)="type.set($event); refilter()" ariaLabel="Lọc theo loại" />
        <app-range-select [presets]="presets" mode="date" [(preset)]="preset" [(from)]="dateFrom" [(to)]="dateTo" (changed)="refilter()" />
        <p-select [options]="users()" optionLabel="fullName" optionValue="id" [ngModel]="userId()" (ngModelChange)="userId.set($event); refilter()"
                  placeholder="Người thực hiện" [showClear]="true" emptyMessage="Chưa có nhân viên" ariaLabel="Lọc theo người thực hiện" />
        <span class="search invoice">
          <i class="pi pi-receipt" aria-hidden="true"></i>
          <input pInputText type="search" placeholder="Mã hóa đơn" aria-label="Lọc theo mã hóa đơn" [ngModel]="invoiceNo()" (ngModelChange)="onInvoiceInput($event)" />
        </span>
        <p-button label="Xóa lọc" icon="pi pi-filter-slash" styleClass="clear-link" [text]="true" (onClick)="clearFilters()" />
      </div>

      @if (dateInvalid()) {
        <p-message severity="error">Ngày kết thúc phải sau hoặc bằng ngày bắt đầu.</p-message>
      }
      @if (loadError()) {
        <p-message severity="error">{{ loadError() }} <a href="javascript:void(0)" (click)="load()">Thử lại</a></p-message>
      }

      <div class="table-wrap">
        <p-table [value]="items()" [lazy]="true" (onLazyLoad)="onLazy($event)" [loading]="loading()" dataKey="id"
                 [paginator]="true" [rows]="rows()" [first]="first()" [totalRecords]="total()" [rowsPerPageOptions]="[10, 20, 50]"
                 [tableStyle]="{ 'min-width': '56rem' }" currentPageReportTemplate="{first}-{last} / {totalRecords}" [showCurrentPageReport]="true">
          <ng-template #header>
            <tr>
              <th>Thời điểm</th>
              @if (!productId()) { <th>Sản phẩm</th> }
              <th>Loại</th>
              <th class="tnum">Thay đổi</th>
              <th class="tnum">Tồn trước</th>
              <th class="tnum">Tồn sau</th>
              <th>Tham chiếu</th>
              <th>Người</th>
            </tr>
          </ng-template>
          <ng-template #body let-m>
            <tr>
              <td class="nw">{{ m.createdAt | vnTime }}</td>
              @if (!productId()) {
                <td>
                  <span class="pname">{{ m.productName }}</span>
                  @if (m.productDeleted) { <p-tag severity="secondary" value="Đã xóa" /> }
                  <span class="code">{{ m.productCode }}</span>
                </td>
              }
              <td><span class="badge mv-{{ m.movementType }}">{{ label(m) }}</span></td>
              <td class="tnum nw" [class.pos]="m.quantityDelta > 0" [class.neg]="m.quantityDelta < 0">{{ delta(m.quantityDelta) }}</td>
              <td class="tnum">{{ m.qtyBefore }}</td>
              <td class="tnum">{{ m.qtyAfter }}</td>
              <td>
                @if (m.invoiceNo && m.refId) {
                  <a [routerLink]="['/hoa-don', m.refId]">{{ m.invoiceNo }}</a>
                }
                @if (m.reason) { <span class="reason">{{ m.reason }}</span> }
              </td>
              <td>{{ m.createdByName }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td [attr.colspan]="productId() ? 7 : 8"><div class="empty"><i class="pi pi-inbox" aria-hidden="true"></i><span>Không có biến động tồn trong bộ lọc này</span></div></td></tr>
          </ng-template>
        </p-table>
      </div>
    </div>
  `,
  styles: `
    .filters { display: flex; align-items: flex-end; gap: 12px; flex-wrap: wrap; margin-bottom: 16px; }
    :host ::ng-deep .clear-link, :host ::ng-deep .clear-link .p-button-icon { color: var(--app-link); }
    .desc { margin: 4px 0 0; color: var(--app-text-secondary); }
    .badge { display: inline-block; padding: 2px 10px; border-radius: 999px; font-size: 12px; font-weight: 600; white-space: nowrap; }
    .mv-Adjust { background: var(--app-oat); color: #4a3f2c; }
    .mv-Sale { background: #ebeae6; color: var(--app-text-secondary); }
    .mv-Initial { background: #dbe8f6; color: #1f4e79; }
    .mv-SaleCancel { background: #f7e1dc; color: #b23a2b; }
    .search { position: relative; flex: 1 1 240px; max-width: 340px; }
    .search.invoice { flex: 0 1 180px; }
    .search i { position: absolute; left: 12px; top: 50%; transform: translateY(-50%); color: var(--app-text-muted); }
    .search input { width: 100%; padding-left: 36px; }
    .nw { white-space: nowrap; }
    .pos { color: var(--app-success, #2e7d32); font-weight: 600; }
    .neg { color: var(--app-danger, #c62828); font-weight: 600; }
    .pname { font-weight: 500; margin-right: 6px; }
    .code, .reason { display: block; font-size: 12px; color: var(--app-text-muted); }
  `,
})
export class StockLedger {
  private http = inject(HttpClient);

  productId = input<number | null>(null);

  readonly delta = deltaText;
  readonly typeOptions = [
    { label: 'Tất cả loại', value: null },
    ...(Object.keys(MOVEMENT_LABELS) as MovementType[]).map((t) => ({ label: MOVEMENT_LABELS[t], value: t })),
  ];

  items = signal<StockMovement[]>([]);
  total = signal(0);
  loading = signal(true);
  loadError = signal<string | null>(null);
  users = signal<Seller[]>([]);

  search = signal('');
  type = signal<MovementType | null>(null);
  readonly presets: RangePreset[] = [
    { key: '30d', label: '30 ngày gần nhất', hours: 30 * 24 },
    { key: '7d', label: '7 ngày gần nhất', hours: 7 * 24 },
  ];
  preset = signal('30d');
  dateFrom = signal(vnDaysAgo(30));
  dateTo = signal(vnToday());
  userId = signal<number | null>(null);
  invoiceNo = signal('');
  first = signal(0);
  rows = signal(20);
  dateInvalid = computed(() => !!this.dateFrom() && !!this.dateTo() && this.dateTo() < this.dateFrom());
  private timer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.http.get<Seller[] | { items: Seller[] }>('/api/staff?pageSize=100').subscribe({
      next: (r) => this.users.set(toList(r)),
      error: () => undefined,
    });
  }

  label = (m: StockMovement) => MOVEMENT_LABELS[m.movementType] ?? m.movementType;

  onLazy(e: TableLazyLoadEvent): void {
    this.first.set(e.first ?? 0);
    this.rows.set(e.rows ?? 20);
    this.load();
  }

  load(): void {
    if (this.dateInvalid()) return;
    this.loading.set(true);
    this.loadError.set(null);
    let params = new HttpParams().set('page', Math.floor(this.first() / this.rows()) + 1).set('pageSize', this.rows());
    if (this.productId()) params = params.set('productId', this.productId()!);
    if (this.search().trim()) params = params.set('search', this.search().trim());
    if (this.type()) params = params.set('type', this.type()!);
    if (this.dateFrom()) params = params.set('dateFrom', this.dateFrom());
    if (this.dateTo()) params = params.set('dateTo', this.dateTo());
    if (this.userId()) params = params.set('userId', this.userId()!);
    if (this.invoiceNo().trim()) params = params.set('invoiceNo', this.invoiceNo().trim());
    this.http.get<MovementPage>('/api/stock-movements', { params }).subscribe({
      next: (r) => {
        this.items.set(r.items);
        this.total.set(r.totalItems);
        this.loading.set(false);
      },
      error: (e) => {
        this.loading.set(false);
        this.loadError.set(toProblem(e).detail ?? null);
      },
    });
  }

  refilter(): void {
    this.first.set(0);
    this.load();
  }

  clearFilters(): void {
    this.search.set('');
    this.type.set(null);
    this.preset.set('30d');
    this.dateFrom.set(vnDaysAgo(30));
    this.dateTo.set(vnToday());
    this.userId.set(null);
    this.invoiceNo.set('');
    this.refilter();
  }

  onSearchInput(v: string): void {
    this.search.set(v);
    this.debounce();
  }

  onInvoiceInput(v: string): void {
    this.invoiceNo.set(v);
    this.debounce();
  }

  private debounce(): void {
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.refilter(), 300);
  }
}
