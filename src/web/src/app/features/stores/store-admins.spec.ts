import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { StoreAdmins } from './store-admins';

const REASON = 'Hệ thống phải còn ít nhất một SuperAdmin hoạt động.';
const admin = (userId: number, role: string, status = 'Active') => ({ userId, username: 'u' + userId, fullName: 'N' + userId, email: 'e', role, status });

function render(items: unknown[], superCount: number) {
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]), provideHttpClient(), provideHttpClientTesting(), MessageService, ConfirmationService,
      { provide: ActivatedRoute, useValue: { snapshot: { paramMap: new Map([['id', '1']]) } } },
    ],
  });
  const f = TestBed.createComponent(StoreAdmins);
  const ctrl = TestBed.inject(HttpTestingController);
  f.detectChanges();
  ctrl.expectOne('/api/admin/stores').flush({ items: [] });
  ctrl.expectOne('/api/admin/stores/1/admins').flush({ items, activeSuperAdminCount: superCount });
  f.detectChanges();
  return f.nativeElement as HTMLElement;
}
const btn = (el: HTMLElement, label: string) => el.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)!;

describe('W18 SuperAdmin cuối', () => {
  it('chỉ 1 SuperAdmin Active: Khóa và Hạ xuống Admin bị vô hiệu kèm lý do', () => {
    const el = render([admin(1, 'SuperAdmin'), admin(2, 'Admin'), admin(3, 'Admin')], 1);
    const lock = btn(el, 'Khóa');
    expect(el.querySelectorAll('button[aria-label="Khóa"]')[0].hasAttribute('disabled')).toBe(true);
    expect(btn(el, 'Hạ xuống Admin').disabled).toBe(true);
    expect(lock.closest('p-button')!.getAttribute('title')).toBe(REASON);
    expect(btn(el, 'Hạ xuống Admin').closest('p-button')!.getAttribute('title')).toBe(REASON);
  });

  it('có 2 SuperAdmin Active: các nút bật', () => {
    const el = render([admin(1, 'SuperAdmin'), admin(2, 'SuperAdmin')], 2);
    el.querySelectorAll<HTMLButtonElement>('button[aria-label="Khóa"]').forEach((b) => expect(b.disabled).toBe(false));
    el.querySelectorAll<HTMLButtonElement>('button[aria-label="Hạ xuống Admin"]').forEach((b) => expect(b.disabled).toBe(false));
  });
});
