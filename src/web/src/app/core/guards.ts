import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Đã đăng nhập và đã chọn cửa hàng; còn bắt đổi mật khẩu thì đổi trước */
export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.isLoggedIn()) return router.createUrlTree(['/dang-nhap']);
  if (auth.user()?.mustChangePassword) return router.createUrlTree(['/doi-mat-khau']);
  if (!auth.store()) return router.createUrlTree(['/chon-cua-hang']);
  return true;
};

/** Màn chọn cửa hàng: cần đăng nhập, và phải đổi mật khẩu xong (nếu bị bắt) */
export const chooseStoreGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.isLoggedIn()) return router.createUrlTree(['/dang-nhap']);
  return auth.user()?.mustChangePassword ? router.createUrlTree(['/doi-mat-khau']) : true;
};

/** Chỉ cần đăng nhập (đổi mật khẩu, không đòi cửa hàng) */
export const loggedInGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isLoggedIn() ? true : inject(Router).createUrlTree(['/dang-nhap']);
};

/** Trang dành cho khách: đã đăng nhập thì về trang chính */
export const guestGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isLoggedIn() ? inject(Router).createUrlTree(['/']) : true;
};

export const adminGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.user()?.role !== 'Staff' ? true : inject(Router).createUrlTree(['/403']);
};

export const superAdminGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isSuperAdmin() ? true : inject(Router).createUrlTree(['/403']);
};
