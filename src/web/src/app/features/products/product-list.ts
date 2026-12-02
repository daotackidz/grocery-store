import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ProductImage } from '../../shared/product-image';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableLazyLoadEvent, TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { AuthService } from '../../core/auth.service';
import { VndPipe } from '../../core/format';
import { toList, toProblem } from '../../core/problem';
import { StockAdjustDialog } from '../stock/stock-adjust-dialog';
import { formatIsoDate, Paged, Product, stockStatus } from './product.models';

@Component({
  selector: 'app-product-list',
  imports: [FormsModule, RouterLink, ButtonModule, InputTextModule, MessageModule, SelectModule, TableModule, TagModule, VndPipe, ProductImage, StockAdjustDialog],
  templateUrl: './product-list.html',
  styleUrl: './product-list.scss',
})
export class ProductList {
  private http = inject(HttpClient);
  private router = inject(Router);
  private toast = inject(MessageService);
  private confirm = inject(ConfirmationService);
  private auth = inject(AuthService);
  private route = inject(ActivatedRoute);

  readonly stockStatus = stockStatus;
  readonly formatIsoDate = formatIsoDate;
  readonly noLabelHint = 'Sản phẩm đã có mã vạch, không cần in tem';
  // BR-06a: sản phẩm có barcode không được chọn để in tem
  readonly pendingHint = 'Sản phẩm chờ duyệt, chưa in tem được';
  // BR-06c: sản phẩm chờ duyệt không in tem
  isSelectable = (r: { data: Product }) => !r.data.barcode && r.data.approvalStatus !== 'Pending';
  labelable = computed(() => this.selected().filter((p) => !p.barcode && p.approvalStatus !== 'Pending'));
  selectedIds = () => this.labelable().map((p) => p.id);
  readonly showCost = computed(() => this.auth.user()?.role !== 'Staff');
  readonly stockOptions = [
    { label: 'Tất cả', value: 'all' },
    { label: 'Sắp hết', value: 'low' },
    { label: 'Hết hàng / âm', value: 'out' },
  ];
  readonly approvalOptions = [
    { label: 'Tất cả', value: 'all' },
    { label: 'Chờ duyệt', value: 'Pending' },
  ];
  approval = signal('all');
  adjusting = signal<Product | null>(null);

  /** Thành tiền theo tem khi tra bằng mã tem cân (UC32-14) */
  scaleAmount = signal<number | null>(null);
  items = signal<Product[]>([]);
  total = signal(0);
  loading = signal(true);
  loadError = signal<string | null>(null);
  // Chỉ lỗi mạng/timeout/5xx mới cho thử lại; lỗi nghiệp vụ 4xx thì không
  canRetry = signal(true);
  private lastAction: 'load' | 'lookup' = 'load';
  categories = signal<{ id: number; name: string }[]>([]);
  selected = signal<Product[]>([]);

  search = signal('');
  categoryId = signal<number | null>(null);
  stock = signal('all');
  first = signal(0);
  rows = signal(20);
  sort = signal('name');
  filterCount = computed(() => (this.search().trim() ? 1 : 0) + (this.categoryId() ? 1 : 0) + (this.stock() !== 'all' ? 1 : 0) + (this.approval() !== 'all' ? 1 : 0));
  private timer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    const st = this.route.snapshot.queryParamMap.get('stock');
    if (st === 'low' || st === 'out') this.stock.set(st);
    this.http.get<{ items: { id: number; name: string }[] }>('/api/categories').subscribe({
      next: (r) => this.categories.set(toList(r)),
      error: () => undefined,
    });
  }

  // Bảng lazy tự gọi onLazyLoad lần đầu và khi đổi trang/sắp xếp
  onLazy(e: TableLazyLoadEvent): void {
    this.first.set(e.first ?? 0);
    this.rows.set(e.rows ?? 20);
    const f = typeof e.sortField === 'string' ? e.sortField : 'name';
    this.sort.set((e.sortOrder ?? 1) < 0 ? `-${f}` : f);
    this.load();
  }

  load(): void {
    this.scaleAmount.set(null);
    this.loading.set(true);
    this.loadError.set(null);
    this.canRetry.set(true);
    this.lastAction = 'load';
    let params = new HttpParams()
      .set('page', Math.floor(this.first() / this.rows()) + 1)
      .set('pageSize', this.rows())
      .set('sort', this.sort())
      .set('stock', this.stock());
    if (this.search().trim()) params = params.set('search', this.search().trim());
    if (this.categoryId()) params = params.set('categoryId', this.categoryId()!);
    if (this.approval() !== 'all') params = params.set('approvalStatus', this.approval());
    this.http.get<Paged<Product>>('/api/products', { params }).subscribe({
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

  onAdjusted(): void {
    this.adjusting.set(null);
    this.load();
  }

  retry(): void {
    if (this.lastAction === 'lookup') this.onSearchEnter();
    else this.load();
  }

  private showLookupError(status: number, msg: string | null): void {
    this.loadError.set(msg);
    this.canRetry.set(status === 0 || status >= 500);
  }

  refilter(): void {
    this.first.set(0);
    this.selected.set([]);
    this.load();
  }

  /** Gõ tay: debounce 300 ms. Enter (cả máy quét USB) tìm ngay */
  onSearchInput(v: string): void {
    this.search.set(v);
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.refilter(), 300);
  }
  /** Enter hoặc dán: tra /lookup trước (BR-04), 404 thì rơi về tìm theo search */
  onSearchEnter(): void {
    clearTimeout(this.timer);
    const q = this.search().trim();
    if (!q) {
      this.refilter();
      return;
    }
    this.lastAction = 'lookup';
    this.http.get<Product>('/api/products/lookup', { params: { q } }).subscribe({
      next: (p) => {
        this.first.set(0);
        this.selected.set([]);
        this.loadError.set(null);
        this.items.set([p]);
        this.total.set(1);
        this.scaleAmount.set(p.scaleAmount ?? null);
      },
      error: (e) => {
        const pr = toProblem(e);
        if (pr.code?.startsWith('SCALE_')) {
          this.items.set([]);
          this.total.set(0);
          this.scaleAmount.set(null);
          this.showLookupError(pr.status, pr.detail ?? null);
        } else if (pr.code === 'LABEL_OTHER_STORE') {
          const sc = pr.errors?.['storeCode']?.[0];
          this.items.set([]);
          this.total.set(0);
          this.showLookupError(pr.status, sc ? `Tem này thuộc cửa hàng khác (${sc})` : 'Tem này thuộc cửa hàng khác');
        } else if (pr.status === 404) this.refilter();
        else this.showLookupError(pr.status, pr.detail ?? null);
      },
    });
  }

  onSearchPaste(e: ClipboardEvent): void {
    const t = (e.clipboardData?.getData('text') ?? '').trim();
    if (!t || /\s/.test(t)) return;
    e.preventDefault();
    this.search.set(t);
    this.onSearchEnter();
  }

  clearFilters(): void {
    this.search.set('');
    this.categoryId.set(null);
    this.stock.set('all');
    this.approval.set('all');
    this.refilter();
  }

  printLabels(ids: number[]): void {
    void this.router.navigate(['/in-tem'], { queryParams: { ids: ids.join(',') } });
  }

  remove(p: Product): void {
    this.confirm.confirm({
      header: 'Xóa sản phẩm',
      message: `Xóa "${p.name}" (${p.code})? Hóa đơn và sổ tồn cũ vẫn được giữ.`,
      acceptLabel: 'Xóa',
      rejectLabel: 'Hủy',
      acceptButtonProps: { severity: 'danger' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () =>
        this.http.delete(`/api/products/${p.id}`).subscribe({
          next: () => {
            this.toast.add({ severity: 'success', summary: 'Đã xóa sản phẩm' });
            this.selected.update((s) => s.filter((x) => x.id !== p.id));
            this.load();
          },
          error: (e) => this.toast.add({ severity: 'error', summary: 'Không xóa được', detail: toProblem(e).detail }),
        }),
    });
  }
}
