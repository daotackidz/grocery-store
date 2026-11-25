import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { AuthService } from './auth.service';
import { authGuard, chooseStoreGuard } from './guards';

const user = (must: boolean) => ({ id: 1, username: 'a', fullName: 'A', email: 'a@x.vn', role: 'Admin', canManageProducts: false, mustChangePassword: must });
const run = (g: typeof authGuard) =>
  TestBed.runInInjectionContext(() => g({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot));
const url = (r: unknown) => TestBed.inject(Router).serializeUrl(r as UrlTree);

function setup(must: boolean, store: unknown = null) {
  localStorage.setItem('grocery.session', JSON.stringify({ accessToken: 't', refreshToken: 'r', user: user(must), store }));
  TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
}

describe('guards bắt đổi mật khẩu', () => {
  afterEach(() => localStorage.clear());

  it('mustChangePassword + chưa chọn cửa hàng: về /doi-mat-khau, không phải /chon-cua-hang', () => {
    setup(true);
    expect(url(run(authGuard))).toBe('/doi-mat-khau');
    expect(url(run(chooseStoreGuard))).toBe('/doi-mat-khau');
  });

  it('không bắt đổi + chưa chọn cửa hàng: về /chon-cua-hang', () => {
    setup(false);
    expect(url(run(authGuard))).toBe('/chon-cua-hang');
    expect(run(chooseStoreGuard)).toBe(true);
  });

  it('đổi xong, nhiều cửa hàng: chuyển tới /chon-cua-hang', () => {
    setup(true);
    const auth = TestBed.inject(AuthService);
    const ctrl = TestBed.inject(HttpTestingController);
    let route = '';
    auth.routeAfterPasswordChange({ accessToken: 't', refreshToken: 'r', expiresIn: 900, requiresStoreSelection: true, user: user(false) as never, store: null })
      .subscribe((r) => (route = r));
    ctrl.expectOne('/api/me').flush({ user: user(false), currentStoreId: null, lastStoreId: 1, stores: [{ id: 1 }, { id: 2 }] });
    expect(route).toBe('/chon-cua-hang');
  });
});
