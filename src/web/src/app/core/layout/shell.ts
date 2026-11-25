import { Component, HostListener, computed, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { MessageService } from 'primeng/api';
import { AuthService } from '../auth.service';
import { PendingService } from '../../features/approvals/pending.service';
import { toProblem } from '../problem';

interface MenuItem {
  label: string;
  icon: string;
  link: string;
  superAdminOnly?: boolean;
  exact?: boolean;
  adminOnly?: boolean;
  pending?: boolean;
}

// Chỉ liệt kê màn đã có; thêm mục mới khi các task sau hoàn thành
const MENU: MenuItem[] = [
  { label: 'Tổng quan', icon: 'pi-home', link: '/', exact: true },
  { label: 'Sản phẩm', icon: 'pi-box', link: '/san-pham' },
  { label: 'Chờ duyệt', icon: 'pi-check-square', link: '/cho-duyet', adminOnly: true, pending: true },
  { label: 'Danh mục', icon: 'pi-tags', link: '/danh-muc' },
  { label: 'Đơn vị tính', icon: 'pi-sliders-h', link: '/don-vi-tinh' },
  { label: 'Hóa đơn', icon: 'pi-receipt', link: '/hoa-don' },
  { label: 'Nhân viên', icon: 'pi-users', link: '/nhan-vien' },
  { label: 'Cài đặt cửa hàng', icon: 'pi-cog', link: '/cai-dat', adminOnly: true },
  { label: 'Cửa hàng', icon: 'pi-shop', link: '/cua-hang', superAdminOnly: true },
];

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  readonly auth = inject(AuthService);
  private router = inject(Router);
  private toast = inject(MessageService);
  readonly pending = inject(PendingService);

  readonly navOpen = signal(false);
  readonly storeMenu = signal(false);
  readonly userMenu = signal(false);
  readonly store = this.auth.store;
  readonly user = this.auth.user;
  readonly canSwitch = computed(() => this.auth.stores().length > 1);
  readonly menu = computed(() => MENU.filter((m) => (!m.superAdminOnly || this.auth.isSuperAdmin()) && (!m.adminOnly || this.user()?.role !== 'Staff')));
  readonly roleLabel = computed(() => (this.user()?.role === 'SuperAdmin' ? 'Siêu quản trị' : 'Quản trị viên'));

  constructor() {
    this.auth.loadMe().subscribe({ error: () => undefined });
    if (this.user()?.role !== 'Staff') this.pending.refresh();
  }

  @HostListener('document:click')
  closeMenus(): void {
    this.storeMenu.set(false);
    this.userMenu.set(false);
  }

  toggle(menu: 'store' | 'user', e: Event): void {
    e.stopPropagation();
    const s = menu === 'store' ? this.storeMenu : this.userMenu;
    const next = !s();
    this.closeMenus();
    s.set(next);
  }

  switchStore(id: number): void {
    if (id === this.store()?.id) return;
    this.auth.selectStore(id).subscribe({
      // Tải lại để mọi dữ liệu theo cửa hàng mới (UC24-2)
      next: () => window.location.assign('/'),
      error: (e) => this.toast.add({ severity: 'error', summary: 'Không đổi được cửa hàng', detail: toProblem(e).detail }),
    });
  }

  goChangePassword(): void {
    void this.router.navigate(['/doi-mat-khau']);
  }
}
