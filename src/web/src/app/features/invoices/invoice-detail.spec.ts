import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { InvoiceDetail } from './invoice-detail';

const inv = (status: string) => ({ id: 7, invoiceNo: 'HD20261123-0007', businessDate: '2026-11-23', sellerId: 1, sellerName: 'A', paymentMethod: 'Cash',
  totalAmount: 10000, cashReceived: 10000, changeAmount: 0, status, note: null, createdAt: '2026-11-23T03:00:00Z', cancelledAt: null, cancelledBy: null, cancelledByName: null,
  cancelReason: null, items: [] });

function setup(role = 'Admin') {
  localStorage.setItem('grocery.session', JSON.stringify({ accessToken: 't', refreshToken: 'r', store: { id: 1, storeCode: 'TH01', name: 'A', color: '#D97757', isActive: true },
    user: { id: 1, username: 'a', fullName: 'A', email: 'e', role, canManageProducts: true, mustChangePassword: false } }));
  TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), MessageService,
    { provide: ActivatedRoute, useValue: { snapshot: { paramMap: new Map([['id', '7']]) } } }] });
  const f = TestBed.createComponent(InvoiceDetail);
  const ctrl = TestBed.inject(HttpTestingController);
  return { f, ctrl };
}

describe('InvoiceDetail', () => {
  afterEach(() => localStorage.clear());

  it('hủy cần lý do; 409 INVOICE_ALREADY_CANCELLED nạp lại hóa đơn', () => {
    const { f, ctrl } = setup();
    ctrl.expectOne('/api/invoices/7').flush(inv('Completed'));
    const c = f.componentInstance;
    expect(c.canCancel()).toBe(true);
    c.confirmCancel();
    expect(c.reasonError()).toBe('Vui lòng nhập lý do hủy.');
    c.reason.set(' nhập sai ');
    c.confirmCancel();
    const r = ctrl.expectOne('/api/invoices/7/cancel');
    expect(r.request.body).toEqual({ reason: 'nhập sai' });
    r.flush({ code: 'INVOICE_ALREADY_CANCELLED', detail: 'Hóa đơn này đã được hủy trước đó.' }, { status: 409, statusText: 'Conflict' });
    ctrl.expectOne('/api/invoices/7').flush(inv('Cancelled'));
    expect(c.canCancel()).toBe(false);
  });

  it('hủy thành công cập nhật trạng thái', () => {
    const { f, ctrl } = setup();
    ctrl.expectOne('/api/invoices/7').flush(inv('Completed'));
    f.componentInstance.reason.set('x');
    f.componentInstance.confirmCancel();
    ctrl.expectOne('/api/invoices/7/cancel').flush(inv('Cancelled'));
    expect(f.componentInstance.inv()?.status).toBe('Cancelled');
  });

  it('W15b hiện tên người hủy, không hiện id', () => {
    const { f, ctrl } = setup();
    ctrl.expectOne('/api/invoices/7').flush({ ...inv('Cancelled'), cancelledBy: '1', cancelledByName: 'Quản trị A', cancelReason: 'sai', cancelledAt: '2026-11-23T04:00:00Z' });
    f.detectChanges();
    const t = (f.nativeElement as HTMLElement).textContent!;
    expect(t).toContain('Người hủy: Quản trị A');
    expect(t).not.toContain('Người hủy: 1');
  });
});

describe('InvoiceDetail hàng cân (T-432)', () => {
  afterEach(() => localStorage.clear());

  it('dòng isScaleItem có nhãn "Hàng cân", dòng thường không có', () => {
    const { f, ctrl } = setup();
    f.detectChanges();
    const item = (id: number, isScaleItem: boolean) => ({ id, productId: id, productCode: `SP${id}`, productName: `SP ${id}`, unitName: 'kg', unitPrice: 45000, quantity: 1, lineTotal: 45000, isScaleItem });
    ctrl.expectOne('/api/invoices/7').flush({ ...inv('Completed'), items: [item(1, true), item(2, false)] });
    f.detectChanges();
    const rows = (f.nativeElement as HTMLElement).querySelectorAll('tbody tr');
    expect(rows[0].textContent).toContain('Hàng cân');
    expect(rows[1].textContent).not.toContain('Hàng cân');
  });
});
