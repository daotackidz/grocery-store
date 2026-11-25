import { Routes } from '@angular/router';
import { adminGuard, authGuard, chooseStoreGuard, guestGuard, loggedInGuard, superAdminGuard } from './core/guards';

export const routes: Routes = [
  { path: 'thiet-lap', canActivate: [guestGuard], loadComponent: () => import('./features/auth/setup').then((m) => m.Setup) },
  { path: 'dang-nhap', canActivate: [guestGuard], loadComponent: () => import('./features/auth/login').then((m) => m.Login) },
  { path: 'quen-mat-khau', loadComponent: () => import('./features/auth/forgot-password').then((m) => m.ForgotPassword) },
  { path: 'dat-lai-mat-khau', loadComponent: () => import('./features/auth/reset-password').then((m) => m.ResetPassword) },
  { path: 'chon-cua-hang', canActivate: [chooseStoreGuard], loadComponent: () => import('./features/auth/select-store').then((m) => m.SelectStore) },
  {
    path: 'doi-mat-khau',
    canActivate: [loggedInGuard],
    loadComponent: () => import('./core/layout/shell').then((m) => m.Shell),
    children: [{ path: '', loadComponent: () => import('./features/auth/change-password').then((m) => m.ChangePassword) }],
  },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./core/layout/shell').then((m) => m.Shell),
    children: [
      { path: '', pathMatch: 'full', loadComponent: () => import('./features/errors/home').then((m) => m.Home) },
      { path: 'san-pham', loadComponent: () => import('./features/products/product-list').then((m) => m.ProductList) },
      { path: 'san-pham/them', loadComponent: () => import('./features/products/product-form').then((m) => m.ProductForm) },
      { path: 'san-pham/:id', loadComponent: () => import('./features/products/product-form').then((m) => m.ProductForm) },
      { path: 'cho-duyet', canActivate: [adminGuard], loadComponent: () => import('./features/approvals/approval-list').then((m) => m.ApprovalList) },
      { path: 'in-tem', loadComponent: () => import('./features/labels/label-print').then((m) => m.LabelPrint) },
      { path: 'danh-muc', data: { kind: 'categories' }, loadComponent: () => import('./features/catalog/catalog-list').then((m) => m.CatalogList) },
      { path: 'don-vi-tinh', data: { kind: 'units' }, loadComponent: () => import('./features/catalog/catalog-list').then((m) => m.CatalogList) },
      { path: 'hoa-don', loadComponent: () => import('./features/invoices/invoice-list').then((m) => m.InvoiceList) },
      { path: 'hoa-don/:id', loadComponent: () => import('./features/invoices/invoice-detail').then((m) => m.InvoiceDetail) },
      { path: 'so-ton', canActivate: [adminGuard], loadComponent: () => import('./features/stock/stock-ledger').then((m) => m.StockLedger) },
      { path: 'nhat-ky', canActivate: [adminGuard], loadComponent: () => import('./features/audit/audit-log').then((m) => m.AuditLog) },
      { path: 'cai-dat', canActivate: [adminGuard], loadComponent: () => import('./features/settings/scale-settings').then((m) => m.ScaleSettings) },
      { path: 'nhan-vien', loadComponent: () => import('./features/staff/staff').then((m) => m.Staff) },
      {
        path: 'cua-hang',
        canActivate: [superAdminGuard],
        children: [
          { path: '', loadComponent: () => import('./features/stores/stores').then((m) => m.Stores) },
          { path: ':id/quan-tri-vien', loadComponent: () => import('./features/stores/store-admins').then((m) => m.StoreAdmins) },
        ],
      },
      { path: '403', loadComponent: () => import('./features/errors/error-page').then((m) => m.ErrorPage), data: { kind: '403' } },
      { path: '**', loadComponent: () => import('./features/errors/error-page').then((m) => m.ErrorPage), data: { kind: '404' } },
    ],
  },
];
