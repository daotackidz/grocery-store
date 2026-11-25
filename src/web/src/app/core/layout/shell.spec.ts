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
});
