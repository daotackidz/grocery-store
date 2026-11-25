import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { InvoiceList } from './invoice-list';
import { vnToday } from './invoice.models';

describe('InvoiceList', () => {
  const resp = { items: [], page: 1, pageSize: 20, totalItems: 4, totalPages: 1, completedTotal: 300000, completedCount: 3, cancelledCount: 1 };

  it('thanh tóm tắt hiện 2 số đếm; Xóa lọc gọi lại với lọc mặc định', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    const f = TestBed.createComponent(InvoiceList);
    const ctrl = TestBed.inject(HttpTestingController);
    const c = f.componentInstance;
    ctrl.match((r) => r.url === '/api/staff').forEach((r) => r.flush([]));
    c.status.set('Cancelled');
    c.sellerId.set(3);
    c.search.set('HD1');
    c.load();
    ctrl.match((r) => r.url === '/api/invoices').forEach((r) => r.flush(resp));
    f.detectChanges();
    const t = (f.nativeElement as HTMLElement).querySelector('.summary')!.textContent!;
    expect(t).toContain('3 hóa đơn hoàn tất');
    expect(t).toContain('1 hóa đơn đã hủy');

    c.clearFilters();
    const rs = ctrl.match((q) => q.url === '/api/invoices');
    const r = rs[rs.length - 1];
    expect(r.request.params.get('dateFrom')).toBe(vnToday());
    expect(r.request.params.get('dateTo')).toBe(vnToday());
    expect(r.request.params.has('status')).toBe(false);
    expect(r.request.params.has('sellerId')).toBe(false);
    expect(r.request.params.has('search')).toBe(false);
    rs.forEach((x) => x.flush(resp));
  });
});
