import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { AuthService } from './auth.service';
import { authInterceptor } from './auth.interceptor';

const user = { id: 1, username: 'a', fullName: 'A', email: 'a@x.vn', role: 'Admin', canManageProducts: false, mustChangePassword: false };
const authRes = (t: string) => ({ accessToken: t, refreshToken: 'r-' + t, expiresIn: 900, requiresStoreSelection: false, user, store: null });

describe('authInterceptor', () => {
  let http: HttpClient;
  let ctrl: HttpTestingController;
  let auth: AuthService;
  const navigate = vi.fn().mockResolvedValue(true);

  beforeEach(() => {
    localStorage.clear();
    navigate.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: Router, useValue: { navigate } },
      ],
    });
    http = TestBed.inject(HttpClient);
    ctrl = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
    auth.login('a', 'x').subscribe();
    const l = ctrl.expectOne('/api/auth/login');
    expect(l.request.headers.get('X-Client')).toBe('Web');
    expect(l.request.headers.has('Authorization')).toBe(false);
    l.flush(authRes('old'));
  });

  afterEach(() => ctrl.verify());

  it('gắn Bearer và X-Client', () => {
    http.get('/api/me').subscribe();
    const r = ctrl.expectOne('/api/me');
    expect(r.request.headers.get('Authorization')).toBe('Bearer old');
    expect(r.request.headers.get('X-Client')).toBe('Web');
    r.flush({});
  });

  it('401 thì refresh một lần rồi gọi lại với token mới', () => {
    let result: unknown;
    http.get('/api/me').subscribe((v) => (result = v));
    ctrl.expectOne('/api/me').flush({ code: 'UNAUTHENTICATED' }, { status: 401, statusText: 'Unauthorized' });
    const rf = ctrl.expectOne('/api/auth/refresh');
    expect(rf.request.body).toEqual({ refreshToken: 'r-old' });
    rf.flush(authRes('new'));
    const retry = ctrl.expectOne('/api/me');
    expect(retry.request.headers.get('Authorization')).toBe('Bearer new');
    retry.flush({ ok: 1 });
    expect(result).toEqual({ ok: 1 });
  });

  it('hai request 401 đồng thời chỉ refresh một lần', () => {
    http.get('/api/a').subscribe();
    http.get('/api/b').subscribe();
    ctrl.expectOne('/api/a').flush({}, { status: 401, statusText: 'x' });
    ctrl.expectOne('/api/b').flush({}, { status: 401, statusText: 'x' });
    ctrl.expectOne('/api/auth/refresh').flush(authRes('new'));
    ctrl.expectOne('/api/a').flush({});
    ctrl.expectOne('/api/b').flush({});
  });

  it('refresh thất bại thì xóa phiên và về đăng nhập', () => {
    let failed = false;
    http.get('/api/me').subscribe({ error: () => (failed = true) });
    ctrl.expectOne('/api/me').flush({}, { status: 401, statusText: 'x' });
    ctrl.expectOne('/api/auth/refresh').flush({ code: 'REFRESH_TOKEN_INVALID' }, { status: 401, statusText: 'x' });
    expect(failed).toBe(true);
    expect(auth.isLoggedIn()).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/dang-nhap'], { queryParams: { expired: 1 } });
  });

  it('403 PASSWORD_CHANGE_REQUIRED thì chuyển sang màn đổi mật khẩu bắt buộc', () => {
    let failed = false;
    http.get('/api/staff').subscribe({ error: () => (failed = true) });
    ctrl.expectOne('/api/staff').flush({ code: 'PASSWORD_CHANGE_REQUIRED' }, { status: 403, statusText: 'x' });
    expect(failed).toBe(true);
    expect(navigate).toHaveBeenCalledWith(['/doi-mat-khau']);
    expect(auth.user()?.mustChangePassword).toBe(true);
    expect(auth.isLoggedIn()).toBe(true);
  });

  it('TOKEN_VERSION_MISMATCH thì không refresh, về đăng nhập', () => {
    http.get('/api/me').subscribe({ error: () => undefined });
    ctrl.expectOne('/api/me').flush({ code: 'TOKEN_VERSION_MISMATCH' }, { status: 401, statusText: 'x' });
    expect(auth.isLoggedIn()).toBe(false);
  });
});
