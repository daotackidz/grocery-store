import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AuditLog } from './audit-log';

describe('AuditLog', () => {
  const row = { id: 7, createdAt: '2026-11-20T03:00:00Z', userId: 1, username: 'admin', userRole: 'Admin', storeId: 1, source: 'Web', action: 'stock.adjust', actionGroup: 'Stock', actionText: 'Điều chỉnh tồn', entityType: 'Product', entityId: '5', result: 'Failure', level: 'Error', httpStatus: 500, errorCode: 'INTERNAL', message: null };

  it('Chỉ xem lỗi gửi result=Failure; mở dòng gọi chi tiết và hiện giá trị trước/sau', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const f = TestBed.createComponent(AuditLog);
    const ctrl = TestBed.inject(HttpTestingController);
    const c = f.componentInstance;
    f.detectChanges();
    ctrl.match((r) => r.url === '/api/audit-logs').forEach((r) => r.flush({ items: [row], page: 1, pageSize: 20, totalItems: 1, totalPages: 1 }));

    c.toggleOnlyErrors();
    const rs = ctrl.match((q) => q.url === '/api/audit-logs');
    expect(rs[rs.length - 1].request.params.get('result')).toBe('Failure');
    rs.forEach((x) => x.flush({ items: [row], page: 1, pageSize: 20, totalItems: 1, totalPages: 1 }));

    c.open(c.items()[0] as never);
    ctrl.expectOne('/api/audit-logs/7').flush({ ...row, ip: '1.2.3.4', userAgent: null, changes: { stock_qty: { old: 10, new: 8 } }, correlationId: null, httpMethod: 'POST', path: '/x', durationMs: 5 });
    f.detectChanges();
    const t = (f.nativeElement as HTMLElement).querySelector('.detail')!.textContent!;
    expect(t).toContain('Tồn kho: 10 → 8');
    expect(t).toContain('1.2.3.4');
  });

  it('mặc định 24 giờ gửi from; changes không dạng {old,new} hiện giá trị đơn tiếng Việt', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const f = TestBed.createComponent(AuditLog);
    const ctrl = TestBed.inject(HttpTestingController);
    const c = f.componentInstance;
    f.detectChanges();
    const rs = ctrl.match((r) => r.url === '/api/audit-logs');
    const from = new Date(rs[0].request.params.get('from')!).getTime();
    expect(Math.abs(Date.now() - 24 * 3600_000 - from)).toBeLessThan(120_000);
    rs.forEach((r) => r.flush({ items: [row], page: 1, pageSize: 20, totalItems: 1, totalPages: 1 }));
    expect(c.preset()).toBe('24h');

    c.open(c.items()[0] as never);
    ctrl.expectOne('/api/audit-logs/7').flush({ ...row, ip: null, userAgent: null, changes: { code: 'SP000052', reason: 'Kiểm kê', stock_qty: { old: 0, new: 15 } }, correlationId: null, httpMethod: null, path: null, durationMs: null });
    f.detectChanges();
    const t = (f.nativeElement as HTMLElement).querySelector('.detail')!.textContent!;
    expect(t).toContain('Mã SP: SP000052');
    expect(t).toContain('Lý do: Kiểm kê');
    expect(t).toContain('Tồn kho: 0 → 15');
    expect(t).not.toContain('Mã SP: -');
  });
});
