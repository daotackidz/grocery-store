import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, catchError, finalize, map, of, shareReplay, switchMap, tap } from 'rxjs';
import { AuthResponse, MeResponse, StoreInfo, UserInfo } from './models';

const KEY = 'grocery.session';

interface Session {
  accessToken: string;
  refreshToken: string;
  user: UserInfo;
  store: StoreInfo | null;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private http = inject(HttpClient);
  private router = inject(Router);

  private session = signal<Session | null>(this.load());
  private refreshing$: Observable<string> | null = null;

  readonly user = computed(() => this.session()?.user ?? null);
  readonly store = computed(() => this.session()?.store ?? null);
  readonly isLoggedIn = computed(() => this.session() !== null);
  readonly isSuperAdmin = computed(() => this.user()?.role === 'SuperAdmin');
  /** Danh sách cửa hàng được gán, nạp từ GET /api/me */
  readonly stores = signal<MeResponse['stores']>([]);

  accessToken(): string | null {
    return this.session()?.accessToken ?? null;
  }
  refreshToken(): string | null {
    return this.session()?.refreshToken ?? null;
  }

  setupStatus(): Observable<{ needsSetup: boolean }> {
    return this.http.get<{ needsSetup: boolean }>('/api/auth/setup-status');
  }

  setup(body: Record<string, string>): Observable<AuthResponse> {
    return this.http.post<AuthResponse>('/api/auth/setup', body).pipe(tap((r) => this.apply(r)));
  }

  login(username: string, password: string): Observable<AuthResponse> {
    return this.http.post<AuthResponse>('/api/auth/login', { username, password }).pipe(tap((r) => this.apply(r)));
  }

  loadMe(): Observable<MeResponse> {
    return this.http.get<MeResponse>('/api/me').pipe(tap((m) => this.stores.set(m.stores)));
  }

  selectStore(storeId: number): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>('/api/auth/select-store', { storeId, refreshToken: this.refreshToken() })
      .pipe(tap((r) => this.apply(r)));
  }

  /** Một lần refresh dùng chung cho mọi request 401 đồng thời */
  refresh(): Observable<string> {
    if (!this.refreshing$) {
      this.refreshing$ = this.http
        .post<AuthResponse>('/api/auth/refresh', { refreshToken: this.refreshToken() })
        .pipe(
          tap((r) => this.apply(r)),
          map((r) => r.accessToken),
          finalize(() => (this.refreshing$ = null)),
          shareReplay({ bufferSize: 1, refCount: false }),
        );
    }
    return this.refreshing$;
  }

  logout(): void {
    const token = this.refreshToken();
    const done = () => {
      this.clear();
      void this.router.navigate(['/dang-nhap']);
    };
    if (!token) return done();
    this.http
      .post('/api/auth/logout', { refreshToken: token })
      .pipe(catchError(() => of(null)))
      .subscribe(done);
  }

  /** Server báo PASSWORD_CHANGE_REQUIRED: bật chế độ bắt buộc và chuyển tới màn đổi mật khẩu */
  requirePasswordChange(): void {
    const s = this.session();
    if (s && !s.user.mustChangePassword) {
      this.session.set({ ...s, user: { ...s.user, mustChangePassword: true } });
      localStorage.setItem(KEY, JSON.stringify(this.session()));
    }
    void this.router.navigate(['/doi-mat-khau']);
  }

  /** Phiên không còn hiệu lực: xóa và về đăng nhập */
  expire(): void {
    this.clear();
    void this.router.navigate(['/dang-nhap'], { queryParams: { expired: 1 } });
  }

  /** Đường đi sau khi đăng nhập/thiết lập thành công */
  nextRoute(r: AuthResponse): string {
    // Bắt đổi mật khẩu trước, rồi mới chọn cửa hàng (BUG-004)
    if (r.user.mustChangePassword) return '/doi-mat-khau';
    return r.requiresStoreSelection ? '/chon-cua-hang' : '/';
  }

  /** Sau khi đổi mật khẩu bắt buộc: 1 cửa hàng thì vào thẳng, nhiều thì chọn cửa hàng */
  routeAfterPasswordChange(r: AuthResponse): Observable<string> {
    if (r.store) return of('/');
    return this.loadMe().pipe(
      switchMap((m) =>
        m.stores.length === 1 ? this.selectStore(m.stores[0].id).pipe(map(() => '/')) : of('/chon-cua-hang'),
      ),
      catchError(() => of('/chon-cua-hang')),
    );
  }

  apply(r: AuthResponse): void {
    const s: Session = { accessToken: r.accessToken, refreshToken: r.refreshToken, user: r.user, store: r.store };
    this.session.set(s);
    localStorage.setItem(KEY, JSON.stringify(s));
  }

  private clear(): void {
    this.session.set(null);
    this.stores.set([]);
    localStorage.removeItem(KEY);
  }

  private load(): Session | null {
    try {
      return JSON.parse(localStorage.getItem(KEY) ?? 'null');
    } catch {
      return null;
    }
  }
}
