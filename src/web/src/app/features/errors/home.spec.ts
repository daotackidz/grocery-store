import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Home } from './home';

describe('Home (W07)', () => {
  beforeEach(() => {
    localStorage.setItem('grocery.session', JSON.stringify({ accessToken: 't', refreshToken: 'r', store: { id: 1, storeCode: 'TH01', name: 'Tạp hóa An', color: '#D97757', isActive: true },
      user: { id: 1, username: 'a', fullName: 'Nguyễn An', email: 'e', role: 'Admin', canManageProducts: true, mustChangePassword: false } }));
    TestBed.configureTestingModule({ providers: [provideRouter([{ path: 'hoa-don', children: [] }, { path: 'san-pham', children: [] }]), provideHttpClient(), provideHttpClientTesting()] });
  });
  afterEach(() => localStorage.clear());

  it('tiêu đề có tên cửa hàng và ngày dd/MM/yyyy; link Xem hóa đơn lọc hôm nay', async () => {
    const f = TestBed.createComponent(Home);
    TestBed.inject(HttpTestingController).expectOne('/api/dashboard').flush({ businessDate: '', invoiceCount: 2, revenue: 5000, lowStockCount: 1 });
    f.detectChanges();
    const el: HTMLElement = f.nativeElement;
    expect(el.querySelector('.sub')!.textContent).toMatch(/Tạp hóa An · \d{2}\/\d{2}\/\d{4}/);
    expect(el.textContent).toContain('Chỉ tính hóa đơn Hoàn tất');
    const spy = vi.spyOn(TestBed.inject(Router), 'navigateByUrl');
    (el.querySelector('a.stat-link') as HTMLElement).click();
    const url = String(spy.mock.calls[0][0]);
    expect(url).toContain('/hoa-don?dateFrom=' + f.componentInstance.today);
  });

  it('thẻ Chờ duyệt chỉ hiện khi pendingCount > 0', () => {
    const f = TestBed.createComponent(Home);
    const ctrl = TestBed.inject(HttpTestingController);
    ctrl.expectOne('/api/dashboard').flush({ businessDate: '', invoiceCount: 0, revenue: 0, lowStockCount: 0, pendingCount: 0 });
    f.detectChanges();
    expect((f.nativeElement as HTMLElement).textContent).not.toContain('Chờ duyệt');
    f.componentInstance.data.set({ businessDate: '', invoiceCount: 0, revenue: 0, lowStockCount: 0, pendingCount: 4 });
    f.detectChanges();
    expect((f.nativeElement as HTMLElement).textContent).toContain('Chờ duyệt: 4');
  });
});
