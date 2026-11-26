import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { Stores } from './stores';

function render() {
  TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), MessageService, ConfirmationService] });
  const f = TestBed.createComponent(Stores);
  const ctrl = TestBed.inject(HttpTestingController);
  f.detectChanges();
  ctrl.expectOne('/api/admin/stores').flush({ items: [] });
  f.componentInstance.open(null);
  f.detectChanges();
  const submit = (code: string) => {
    f.componentInstance.form.patchValue({ name: 'Cửa hàng 2', storeCode: code });
    f.componentInstance.save();
    f.detectChanges();
  };
  return { f, ctrl, submit };
}

describe('W17 mã cửa hàng', () => {
  for (const code of ['th01', 'TH-1', 'T', 'TH01234567X']) {
    it(`"${code}" giữ nguyên, báo lỗi, không gửi POST`, () => {
      const { f, ctrl, submit } = render();
      submit(code);
      expect(f.componentInstance.form.controls.storeCode.value).toBe(code);
      expect(f.componentInstance.err('storeCode')).toContain('Mã cửa hàng gồm 2-10 ký tự');
      ctrl.expectNone('/api/admin/stores');
    });
  }

  it('TH01 hợp lệ gửi đúng 1 POST', () => {
    const { ctrl, submit } = render();
    submit('TH01');
    const req = ctrl.expectOne('/api/admin/stores');
    expect(req.request.method).toBe('POST');
    expect(req.request.body.storeCode).toBe('TH01');
  });
});
