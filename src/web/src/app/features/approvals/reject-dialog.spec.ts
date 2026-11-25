import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RejectDialog } from './reject-dialog';

describe('RejectDialog', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] }));

  it('lý do trống: hiện lỗi dưới ô, không gọi API', () => {
    const f = TestBed.createComponent(RejectDialog);
    f.componentRef.setInput('target', { id: 5, name: 'Sữa' });
    f.detectChanges();
    f.componentInstance.reason.set('   ');
    f.componentInstance.submit();
    expect(f.componentInstance.error()).toBe('Vui lòng nhập lý do từ chối');
    TestBed.inject(HttpTestingController).expectNone('/api/products/5/reject');
  });

  it('có lý do: POST reject với lý do đã trim', () => {
    const f = TestBed.createComponent(RejectDialog);
    f.componentRef.setInput('target', { id: 5, name: 'Sữa' });
    f.detectChanges();
    f.componentInstance.reason.set(' Sai giá ');
    f.componentInstance.submit();
    const r = TestBed.inject(HttpTestingController).expectOne('/api/products/5/reject');
    expect(r.request.body).toEqual({ reason: 'Sai giá' });
  });
});
