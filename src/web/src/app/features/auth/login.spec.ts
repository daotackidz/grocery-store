import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Login, REMEMBER_KEY } from './login';

function render() {
  TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
  const f = TestBed.createComponent(Login);
  const ctrl = TestBed.inject(HttpTestingController);
  f.detectChanges();
  ctrl.expectOne('/api/auth/setup-status').flush({ needsSetup: false });
  return { f, ctrl };
}

describe('Login ghi nhớ tài khoản', () => {
  beforeEach(() => localStorage.clear());

  it('tick: lưu username, không lưu mật khẩu', () => {
    const { f } = render();
    f.componentInstance.form.setValue({ username: ' an ', password: 'abcd1234', remember: true });
    f.componentInstance.submit();
    expect(localStorage.getItem(REMEMBER_KEY)).toBe('an');
    expect(JSON.stringify({ ...localStorage })).not.toContain('abcd1234');
  });

  it('bỏ tick: xóa username đã lưu', () => {
    localStorage.setItem(REMEMBER_KEY, 'an');
    const { f } = render();
    f.componentInstance.form.patchValue({ remember: false, password: 'x' });
    f.componentInstance.submit();
    expect(localStorage.getItem(REMEMBER_KEY)).toBeNull();
  });

  it('lần sau tự điền và tick sẵn', () => {
    localStorage.setItem(REMEMBER_KEY, 'an');
    const { f } = render();
    expect(f.componentInstance.form.getRawValue()).toEqual({ username: 'an', password: '', remember: true });
  });
});
