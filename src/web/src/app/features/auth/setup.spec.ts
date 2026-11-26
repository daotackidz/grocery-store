import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Setup } from './setup';

function render() {
  TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
  const f = TestBed.createComponent(Setup);
  const ctrl = TestBed.inject(HttpTestingController);
  f.detectChanges();
  ctrl.expectOne('/api/auth/setup-status').flush({ needsSetup: true });
  const fill = (code: string) => {
    f.componentInstance.form.setValue({
      storeName: 'Tạp hóa', storeCode: code, fullName: 'An', username: 'an', email: 'a@b.vn', password: 'abcd1234', confirmPassword: 'abcd1234',
    });
    const input = (f.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#storeCode')!;
    input.value = code;
    input.dispatchEvent(new Event('input'));
    f.componentInstance.submit();
    f.detectChanges();
    return input;
  };
  return { f, ctrl, fill };
}

describe('W01 mã cửa hàng', () => {
  for (const code of ['th01', 'TH-1', 'T', 'TH01234567X']) {
    it(`"${code}" giữ nguyên, báo lỗi, không gửi POST`, () => {
      const { f, ctrl, fill } = render();
      const input = fill(code);
      expect(input.value).toBe(code);
      expect(f.componentInstance.form.controls.storeCode.value).toBe(code);
      expect((f.nativeElement as HTMLElement).textContent).toContain('Mã cửa hàng gồm 2-10 ký tự');
      ctrl.expectNone('/api/auth/setup');
    });
  }

  it('TH01 hợp lệ gửi đúng 1 POST', () => {
    const { ctrl, fill } = render();
    fill('TH01');
    const req = ctrl.expectOne('/api/auth/setup');
    expect(req.request.body.storeCode).toBe('TH01');
  });
});
