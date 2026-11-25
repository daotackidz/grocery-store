import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableLazyLoadEvent, TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Breadcrumb } from '../../shared/breadcrumb';
import { RangePreset, RangeSelect } from '../../shared/range-select';
import { VnTimePipe } from '../../core/format';
import { toProblem } from '../../core/problem';
import { AuditDetail, AuditPage, AuditRow, GROUP_LABELS, changeLines, groupLabel, toLocalInput } from './audit.models';

/** W21: nhật ký thao tác (UC-28), chỉ xem */
@Component({
  selector: 'app-audit-log',
  imports: [FormsModule, ButtonModule, InputTextModule, MessageModule, SelectModule, TableModule, TagModule, VnTimePipe, Breadcrumb, RangeSelect],
  templateUrl: './audit-log.html',
  styleUrl: './audit-log.scss',
})
export class AuditLog {
  private http = inject(HttpClient);

  readonly groupLabel = groupLabel;
  readonly groupOptions = [{ label: 'Tất cả nhóm', value: null }, ...Object.entries(GROUP_LABELS).map(([value, label]) => ({ label, value }))];
  readonly resultOptions = [
    { label: 'Tất cả kết quả', value: null },
    { label: 'Thành công', value: 'Success' },
    { label: 'Thất bại', value: 'Failure' },
  ];
  readonly levelOptions = [
    { label: 'Tất cả mức', value: null },
    { label: 'Info', value: 'Info' },
    { label: 'Warning', value: 'Warning' },
    { label: 'Error', value: 'Error' },
  ];
  readonly sourceOptions = [
    { label: 'Tất cả nguồn', value: null },
    { label: 'Web', value: 'Web' },
    { label: 'App', value: 'App' },
  ];

  items = signal<AuditRow[]>([]);
  total = signal(0);
  loading = signal(true);
  loadError = signal<string | null>(null);

  readonly presets: RangePreset[] = [
    { key: '24h', label: '24 giờ gần nhất', hours: 24 },
    { key: '7d', label: '7 ngày gần nhất', hours: 7 * 24 },
    { key: '30d', label: '30 ngày gần nhất', hours: 30 * 24 },
  ];
  preset = signal('24h');
  from = signal(toLocalInput(new Date(Date.now() - 24 * 3600_000)));
  to = signal('');
  username = signal('');
  group = signal<string | null>(null);
  result = signal<string | null>(null);
  level = signal<string | null>(null);
  source = signal<string | null>(null);
  search = signal('');
  first = signal(0);
  rows = signal(20);
  dateInvalid = computed(() => !!this.from() && !!this.to() && this.to() < this.from());
  onlyErrors = computed(() => this.result() === 'Failure');
  private timer: ReturnType<typeof setTimeout> | undefined;

  selected = signal<AuditDetail | null>(null);
  selectedId = signal<number | null>(null);
  detailLoading = signal(false);
  detailError = signal<string | null>(null);
  changeRows = computed(() => changeLines(this.selected()?.changes ?? null));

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
    if (this.from()) params = params.set('from', new Date(this.from()).toISOString());
    if (this.to()) params = params.set('to', new Date(this.to()).toISOString());
    if (this.username().trim()) params = params.set('username', this.username().trim());
    if (this.group()) params = params.set('group', this.group()!);
    if (this.result()) params = params.set('result', this.result()!);
    if (this.level()) params = params.set('level', this.level()!);
    if (this.source()) params = params.set('source', this.source()!);
    if (this.search().trim()) params = params.set('search', this.search().trim());
    this.http.get<AuditPage>('/api/audit-logs', { params }).subscribe({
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
    this.preset.set('24h');
    this.from.set(toLocalInput(new Date(Date.now() - 24 * 3600_000)));
    this.to.set('');
    this.username.set('');
    this.group.set(null);
    this.result.set(null);
    this.level.set(null);
    this.source.set(null);
    this.search.set('');
    this.refilter();
  }

  toggleOnlyErrors(): void {
    this.result.set(this.onlyErrors() ? null : 'Failure');
    this.refilter();
  }

  onTextInput(field: 'username' | 'search', v: string): void {
    this[field].set(v);
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.refilter(), 300);
  }

  rowClass(r: AuditRow): string {
    if (r.result !== 'Failure') return '';
    return r.level === 'Error' ? 'fail err' : 'fail warn';
  }

  open(r: AuditRow): void {
    this.selectedId.set(r.id);
    this.selected.set(null);
    this.detailError.set(null);
    this.detailLoading.set(true);
    this.http.get<AuditDetail>(`/api/audit-logs/${r.id}`).subscribe({
      next: (d) => {
        if (this.selectedId() !== r.id) return;
        this.selected.set(d);
        this.detailLoading.set(false);
      },
      error: (e) => {
        this.detailLoading.set(false);
        this.detailError.set(toProblem(e).detail ?? null);
      },
    });
  }

  close(): void {
    this.selectedId.set(null);
    this.selected.set(null);
  }
}
