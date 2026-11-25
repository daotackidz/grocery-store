import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ScaleSettings } from './scale-settings';
import { scaleExample } from './scale-settings.service';

function setup(enabled = true) {
  localStorage.setItem('grocery.session', JSON.stringify({ accessToken: 't', refreshToken: 'r', store: { id: 1, storeCode: 'TH01', name: 'A', color: '#D97757', isActive: true },
    user: { id: 1, username: 'a', fullName: 'A', email: 'e', role: 'Admin', canManageProducts: true, mustChangePassword: false } }));
  TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), MessageService] });
  const f = TestBed.createComponent(ScaleSettings);
  const ctrl = TestBed.inject(HttpTestingController);
  f.detectChanges();
  ctrl.expectOne('/api/stores/current/scale-settings').flush({ scaleEnabled: enabled, scalePrefix: '20', scalePriceUnit: 1 });
  f.detectChanges();
  return { f, ctrl, el: f.nativeElement as HTMLElement };
}

describe('ScaleSettings (W23)', () => {
  afterEach(() => localStorage.clear());

  it('ví dụ tem: đơn vị 1 -> 2000123450001; đơn vị 10 -> 5 số thành tiền chia 10', () => {
    expect(scaleExample('20', 1).barcode).toBe('2000123450001');
    const e = scaleExample('21', 10);
    expect(e.barcode.slice(0, 12)).toBe('210012304500');
    expect(e.barcode).toHaveLength(13);
  });

  it('đổi đơn vị giá 10: ví dụ hiện đúng thành tiền 45.000 đ và mã tem mới', () => {
    const { f, el } = setup();
    f.componentInstance.unit.set(10);
    f.detectChanges();
    expect(el.textContent).toContain(`${scaleExample('20', 10).barcode} = 45.000 đ`);
  });

  it('tắt công tắc: hiện cảnh báo đúng chữ, ẩn tiền tố', () => {
    const { f, el } = setup();
    f.componentInstance.enabled.set(false);
    f.detectChanges();
    expect(el.textContent).toContain('Tem cân sẽ được xử lý như mã vạch thường.');
    expect(el.textContent).not.toContain('Tiền tố');
  });

  it('Lưu gọi PUT đúng 1 lần (bấm đúp không gửi thêm) và toast', () => {
    const { f, ctrl } = setup();
    const add = vi.spyOn(TestBed.inject(MessageService), 'add');
    f.componentInstance.prefix.set('25');
    f.componentInstance.save();
    f.componentInstance.save();
    const r = ctrl.expectOne('/api/stores/current/scale-settings');
    expect(r.request.method).toBe('PUT');
    expect(r.request.body).toEqual({ scaleEnabled: true, scalePrefix: '25', scalePriceUnit: 1 });
    r.flush({ scaleEnabled: true, scalePrefix: '25', scalePriceUnit: 1 });
    expect(add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'success' }));
    ctrl.verify();
  });
});
