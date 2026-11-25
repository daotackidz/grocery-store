import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { Shell } from './shell';

describe('Shell header', () => {
  afterEach(() => localStorage.clear());

  it('khối tên + vai trò và avatar nằm cùng hàng flex, không xếp chồng (BUG-019)', () => {
    localStorage.setItem('grocery.session', JSON.stringify({ accessToken: 't', refreshToken: 'r', store: { id: 1, storeCode: 'TH01', name: 'A', color: '#D97757', isActive: true },
      user: { id: 1, username: 'a', fullName: 'Quản trị viên cửa hàng A', email: 'e', role: 'SuperAdmin', canManageProducts: true, mustChangePassword: false } }));
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), MessageService] });
    const f = TestBed.createComponent(Shell);
    f.detectChanges();
    const el = f.nativeElement as HTMLElement;
    const anchor = el.querySelector('.user-anchor')!;
    expect(getComputedStyle(anchor).display).toBe('flex');
    const who = el.querySelector('.who')!.getBoundingClientRect();
    const av = el.querySelector('.avatar')!.getBoundingClientRect();
    expect(who.right <= av.left || who.bottom <= av.top || who.left >= av.right).toBe(true);
  });

  it('sidebar chia nhóm Sản phẩm / Kho / Hệ thống (BUG-037)', () => {
    localStorage.setItem('grocery.session', JSON.stringify({ accessToken: 't', refreshToken: 'r', store: { id: 1, storeCode: 'TH01', name: 'A', color: '#D97757', isActive: true },
      user: { id: 1, username: 'a', fullName: 'X', email: 'e', role: 'Admin', canManageProducts: true, mustChangePassword: false } }));
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), MessageService] });
    const f = TestBed.createComponent(Shell);
    f.detectChanges();
    const groups = Object.fromEntries(f.componentInstance.menuGroups().map((g) => [g.title, g.items.map((i) => i.label)]));
    expect(groups['Sản phẩm']).toContain('Chờ duyệt');
    expect(groups['Kho']).toEqual(['Sổ tồn']);
    expect(groups['Hệ thống']).toEqual(['Nhật ký thao tác', 'Cài đặt cửa hàng']);
    const titles = Array.from((f.nativeElement as HTMLElement).querySelectorAll('.nav-group')).map((e) => e.textContent?.trim());
    expect(titles).toEqual(['Sản phẩm', 'Kho', 'Hệ thống']);
  });

  it('SuperAdmin vẫn có mục Cửa hàng', () => {
    localStorage.setItem('grocery.session', JSON.stringify({ accessToken: 't', refreshToken: 'r', store: { id: 1, storeCode: 'TH01', name: 'A', color: '#D97757', isActive: true },
      user: { id: 1, username: 'a', fullName: 'X', email: 'e', role: 'SuperAdmin', canManageProducts: true, mustChangePassword: false } }));
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), MessageService] });
    const f = TestBed.createComponent(Shell);
    f.detectChanges();
    expect(f.componentInstance.menu().map((m) => m.label)).toContain('Cửa hàng');
  });
});
