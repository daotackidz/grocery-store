import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableLazyLoadEvent, TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { VndPipe, VnTimePipe } from '../../core/format';
import { toList, toProblem } from '../../core/problem';
import { InvoiceListResponse, InvoiceRow, paymentLabel, statusLabel, vnToday } from './invoice.models';

interface Seller {
  id: number;
  fullName: string;
}

@Component({
  selector: 'app-invoice-list',
  imports: [FormsModule, RouterLink, ButtonModule, InputTextModule, MessageModule, SelectModule, TableModule, TagModule, VndPipe, VnTimePipe],
  templateUrl: './invoice-list.html',
  styleUrl: './invoice-list.scss',
})
export class InvoiceList {
  private http = inject(HttpClient);
  private router = inject(Router);
  private route = inject(ActivatedRoute);

  readonly paymentLabel = paymentLabel;
  readonly statusLabel = statusLabel;
  readonly statusOptions = [
    { label: 'Tất cả trạng thái', value: null },
    { label: 'Hoàn tất', value: 'Completed' },
    { label: 'Đã hủy', value: 'Cancelled' },
  ];

  items = signal<InvoiceRow[]>([]);
  total = signal(0);
  completedTotal = signal(0);
  completedCount = signal(0);
  cancelledCount = signal(0);
  loading = signal(true);
  loadError = signal<string | null>(null);
  sellers = signal<Seller[]>([]);

  dateFrom = signal(vnToday());
  dateTo = signal(vnToday());
  sellerId = signal<number | null>(null);
  status = signal<string | null>(null);
  search = signal('');
  first = signal(0);
  rows = signal(20);
  dateInvalid = computed(() => !!this.dateFrom() && !!this.dateTo() && this.dateTo() < this.dateFrom());
  private timer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    const q = this.route.snapshot.queryParamMap;
    if (q.get('dateFrom')) this.dateFrom.set(q.get('dateFrom')!);
    if (q.get('dateTo')) this.dateTo.set(q.get('dateTo')!);
    this.http.get<Seller[] | { items: Seller[] }>('/api/staff?pageSize=100').subscribe({
      next: (r) => this.sellers.set(toList(r)),
      error: () => undefined,
    });
  }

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
    if (this.dateFrom()) params = params.set('dateFrom', this.dateFrom());
    if (this.dateTo()) params = params.set('dateTo', this.dateTo());
    if (this.sellerId()) params = params.set('sellerId', this.sellerId()!);
    if (this.status()) params = params.set('status', this.status()!);
    if (this.search().trim()) params = params.set('search', this.search().trim());
    this.http.get<InvoiceListResponse>('/api/invoices', { params }).subscribe({
      next: (r) => {
        this.items.set(r.items);
        this.total.set(r.totalItems);
        this.completedTotal.set(r.completedTotal);
        this.completedCount.set(r.completedCount);
        this.cancelledCount.set(r.cancelledCount);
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
    this.dateFrom.set(vnToday());
    this.dateTo.set(vnToday());
    this.sellerId.set(null);
    this.status.set(null);
    this.search.set('');
    this.refilter();
  }

  onSearchInput(v: string): void {
    this.search.set(v);
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.refilter(), 300);
  }

  open(r: InvoiceRow): void {
    void this.router.navigate(['/hoa-don', r.id]);
  }
}
