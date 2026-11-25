import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { forkJoin, of, catchError } from 'rxjs';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectButtonModule } from 'primeng/selectbutton';
import { AuthService } from '../../core/auth.service';
import { VndPipe } from '../../core/format';
import { toProblem } from '../../core/problem';
import { Paged, Product } from '../products/product.models';
import { A4_COLS, LABEL_SIZES, LabelData, LabelFormat, buildLabelPdf, renderLabelDataUrl } from './label-render';

interface Row {
  product: Product;
  copies: number;
}

export const MAX_COPIES = 200;

/** Dựng HTML in: mỗi tem 1 trang (50x30) hoặc lưới 3 cột trên A4 */
export function buildPrintHtml(urls: string[], format: LabelFormat): string {
  const { w, h } = LABEL_SIZES[format];
  const page = format === 'a4' ? 'A4' : `${w}mm ${h}mm`;
  const body =
    format === 'a4'
      ? `body{display:grid;grid-template-columns:repeat(${A4_COLS},${w}mm);grid-auto-rows:${h}mm}img{width:${w}mm;height:${h}mm}`
      : `img{display:block;width:${w}mm;height:${h}mm;break-after:page}`;
  return `<!doctype html><html><head><meta charset="utf-8"><title>In tem</title><style>@page{size:${page};margin:0}body{margin:0}${body}</style></head><body>${urls.map((u) => `<img src="${u}">`).join('')}</body></html>`;
}

@Component({
  selector: 'app-label-print',
  imports: [FormsModule, RouterLink, ButtonModule, InputNumberModule, InputTextModule, MessageModule, SelectButtonModule, VndPipe],
  templateUrl: './label-print.html',
  styleUrl: './label-print.scss',
})
export class LabelPrint {
  private http = inject(HttpClient);
  private toast = inject(MessageService);
  private auth = inject(AuthService);
  private route = inject(ActivatedRoute);

  readonly maxCopies = MAX_COPIES;
  readonly formats = [
    { label: '50 × 30 mm', value: '50x30' },
    { label: 'A4 lưới 3 × 8', value: 'a4' },
  ];
  rows = signal<Row[]>([]);
  format = signal<LabelFormat>('50x30');
  preview = signal<string | null>(null);
  search = signal('');
  results = signal<Product[]>([]);
  busy = signal<'print' | 'pdf' | null>(null);
  error = signal<string | null>(null);
  loading = signal(true);
  blocked = signal<Product[]>([]);

  total = computed(() => this.rows().reduce((s, r) => s + (r.copies || 0), 0));
  invalid = computed(() => this.rows().some((r) => !Number.isInteger(r.copies) || r.copies < 1 || r.copies > MAX_COPIES));
  first = computed(() => this.rows()[0]?.product ?? null);
  sizeText = computed(() => (this.format() === 'a4' ? '70 × 37,1 mm mỗi ô' : '50 × 30 mm'));
  private timer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    const ids = (this.route.snapshot.queryParamMap.get('ids') ?? '')
      .split(',').map((s) => Number(s)).filter((n) => Number.isInteger(n) && n > 0);
    if (!ids.length) {
      this.loading.set(false);
      return;
    }
    forkJoin(ids.map((id) => this.http.get<Product>(`/api/products/${id}`).pipe(catchError(() => of(null))))).subscribe((ps) => {
      const found = ps.filter((p): p is Product => !!p);
      this.blocked.set(found.filter((p) => !!p.barcode));
      this.rows.set(found.filter((p) => !p.barcode).map((product) => ({ product, copies: 1 })));
      this.loading.set(false);
      if (ps.some((p) => !p)) this.error.set('Một số sản phẩm không còn tồn tại nên đã bị bỏ qua.');
      this.updatePreview();
    });
  }

  private labelOf(p: Product): LabelData {
    return { qrContent: `${this.auth.store()?.storeCode}:${p.code}`, name: p.name, salePrice: p.salePrice, code: p.code };
  }

  updatePreview(): void {
    const p = this.first();
    if (!p) {
      this.preview.set(null);
      return;
    }
    const { w, h } = LABEL_SIZES[this.format()];
    renderLabelDataUrl(this.labelOf(p), w, h).then((u) => this.preview.set(u));
  }

  dismissBlocked(): void {
    this.blocked.set([]);
  }

  setFormat(f: LabelFormat): void {
    this.format.set(f);
    this.updatePreview();
  }

  setCopies(i: number, v: number | null): void {
    this.rows.update((rs) => rs.map((r, k) => (k === i ? { ...r, copies: v ?? 0 } : r)));
  }

  remove(i: number): void {
    this.rows.update((rs) => rs.filter((_, k) => k !== i));
    this.updatePreview();
  }

  onSearch(v: string): void {
    this.search.set(v);
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.runSearch(), 300);
  }

  private runSearch(): void {
    const q = this.search().trim();
    if (!q) return void this.results.set([]);
    this.http.get<Paged<Product>>('/api/products', { params: new HttpParams().set('search', q).set('pageSize', 8) }).subscribe({
      next: (r) => this.results.set(r.items),
      error: () => this.results.set([]),
    });
  }

  add(p: Product): void {
    if (p.barcode) {
      if (!this.blocked().some((b) => b.id === p.id)) this.blocked.update((bs) => [...bs, p]);
    } else if (!this.rows().some((r) => r.product.id === p.id)) this.rows.update((rs) => [...rs, { product: p, copies: 1 }]);
    this.search.set('');
    this.results.set([]);
    this.updatePreview();
  }

  /** Lấy dữ liệu tem từ server (ghi audit "In tem") rồi dựng ảnh */
  private fetchLabels(): Promise<LabelData[]> {
    const items = this.rows().map((r) => ({ productId: r.product.id, copies: r.copies }));
    return new Promise((resolve, reject) =>
      this.http.post<{ labels: LabelData[] }>('/api/labels', { items }).subscribe({ next: (r) => resolve(r.labels), error: reject }),
    );
  }

  async print(): Promise<void> {
    await this.run('print', async (labels, f) => {
      const { w, h } = LABEL_SIZES[f];
      const urls = await Promise.all(labels.map((l) => renderLabelDataUrl(l, w, h)));
      const frame = document.createElement('iframe');
      frame.style.cssText = 'position:fixed;width:0;height:0;border:0;right:0;bottom:0';
      document.body.appendChild(frame);
      const win = frame.contentWindow!;
      win.document.open();
      win.document.write(buildPrintHtml(urls, f));
      win.document.close();
      await new Promise((r) => setTimeout(r, 300));
      win.focus();
      win.print();
      setTimeout(() => frame.remove(), 60_000);
    });
  }

  async downloadPdf(): Promise<void> {
    await this.run('pdf', async (labels, f) => {
      const blob = await buildLabelPdf(labels, f);
      const a = document.createElement('a');
      a.href = URL.createObjectURL(blob);
      a.download = `tem-${this.auth.store()?.storeCode ?? 'qr'}-${f}.pdf`;
      a.click();
      URL.revokeObjectURL(a.href);
    });
  }

  private async run(kind: 'print' | 'pdf', fn: (labels: LabelData[], f: LabelFormat) => Promise<void>): Promise<void> {
    if (this.busy() || this.invalid() || !this.rows().length) return;
    this.busy.set(kind);
    this.error.set(null);
    try {
      await fn(await this.fetchLabels(), this.format());
    } catch (e) {
      const p = toProblem(e);
      this.error.set(p.detail ?? 'Không tạo được tem.');
      this.toast.add({ severity: 'error', summary: 'Không in được tem', detail: p.detail });
    } finally {
      this.busy.set(null);
    }
  }
}
