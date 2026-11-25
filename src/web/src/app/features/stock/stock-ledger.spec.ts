import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { vnToday } from '../invoices/invoice.models';
import { StockLedger } from './stock-ledger';
import { vnDaysAgo } from './stock.models';

describe('StockLedger', () => {
  const resp = {
    items: [
      { id: 1, createdAt: '2026-11-20T03:00:00Z', productId: 5, productCode: 'SP000005', productName: 'Mì', productDeleted: true, movementType: 'Sale', quantityDelta: -2, qtyBefore: 10, qtyAfter: 8, refType: 'Invoice', refId: 9, invoiceNo: 'HD20261120-0001', reason: null, createdBy: 2, createdByName: 'Lan' },
    ],
    page: 1, pageSize: 20, totalItems: 1, totalPages: 1,
  };

  it('mặc định 30 ngày, có liên kết hóa đơn và nhãn Đã xóa', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    const f = TestBed.createComponent(StockLedger);
    const ctrl = TestBed.inject(HttpTestingController);
    ctrl.match((r) => r.url === '/api/staff').forEach((r) => r.flush([]));
    f.detectChanges();
    const r = ctrl.match((q) => q.url === '/api/stock-movements');
    expect(r.length).toBeGreaterThan(0);
    expect(r[0].request.params.get('dateFrom')).toBe(vnDaysAgo(30));
    expect(r[0].request.params.get('dateTo')).toBe(vnToday());
    r.forEach((x) => x.flush(resp));
    f.detectChanges();
    const el = f.nativeElement as HTMLElement;
    expect(el.querySelector('a')!.getAttribute('href')).toBe('/hoa-don/9');
    expect(el.textContent).toContain('Đã xóa');
    expect(el.textContent).toContain('-2');
  });

  it('chọn 7 ngày gửi lại dateFrom; badge mỗi loại có class riêng', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    const f = TestBed.createComponent(StockLedger);
    const ctrl = TestBed.inject(HttpTestingController);
    ctrl.match((r) => r.url === '/api/staff').forEach((r) => r.flush([]));
    f.detectChanges();
    ctrl.match((q) => q.url === '/api/stock-movements').forEach((x) => x.flush(resp));
    f.componentInstance.items.set(['Adjust', 'Sale', 'Initial', 'SaleCancel'].map((m, i) => ({ ...resp.items[0], id: i + 10, movementType: m }) as never));
    f.detectChanges();
    const cls = Array.from((f.nativeElement as HTMLElement).querySelectorAll('.badge')).map((e) => e.className);
    expect(cls.some((c) => c.includes('mv-Adjust'))).toBe(true);
    expect(cls.some((c) => c.includes('mv-Sale'))).toBe(true);
    expect(cls.some((c) => c.includes('mv-Initial'))).toBe(true);

    f.componentInstance.preset.set('7d');
    f.componentInstance.dateFrom.set(vnDaysAgo(7));
    f.componentInstance.refilter();
    const r = ctrl.match((q) => q.url === '/api/stock-movements');
    expect(r[r.length - 1].request.params.get('dateFrom')).toBe(vnDaysAgo(7));
  });
});
