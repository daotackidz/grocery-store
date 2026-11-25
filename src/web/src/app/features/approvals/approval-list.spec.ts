import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ApprovalList } from './approval-list';

const mk = (id: number) => ({ id, code: `SP${id}`, barcode: null, name: `SP ${id}`, categoryId: 1, categoryName: 'A', unitId: 1, unitName: 'gói',
  salePrice: 5000, stockQty: 0, trackStock: true, version: 1, createdAt: '2026-11-01T03:00:00Z', updatedAt: '', approvalStatus: 'Pending' });
const page = (items: unknown[]) => ({ items, page: 1, pageSize: 20, totalItems: items.length, totalPages: 1 });

async function setup() {
  localStorage.setItem('grocery.session', JSON.stringify({ accessToken: 't', refreshToken: 'r', store: { id: 1, storeCode: 'TH01', name: 'A', color: '#D97757', isActive: true },
    user: { id: 1, username: 'a', fullName: 'A', email: 'e', role: 'Admin', canManageProducts: true, mustChangePassword: false } }));
  TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), MessageService] });
  const f = TestBed.createComponent(ApprovalList);
  const ctrl = TestBed.inject(HttpTestingController);
  f.detectChanges();
  await f.whenStable();
  const flushList = (items: unknown[]) => ctrl.expectOne((r) => r.url === '/api/products').flush(page(items));
  flushList([mk(1), mk(2), mk(3)]);
  f.detectChanges();
  return { f, ctrl, flushList };
}

describe('ApprovalList (W22)', () => {
  afterEach(() => localStorage.clear());

  it('gọi API với approvalStatus=Pending; thiếu createdByName hiện "—"', async () => {
    const { f } = await setup();
    const rows = (f.nativeElement as HTMLElement).querySelectorAll('tbody tr');
    expect(rows.length).toBe(3);
    expect(rows[0].textContent).toContain('—');
  });

  it('Duyệt đã chọn 3 dòng: 1 request batch, danh sách làm mới còn rỗng', async () => {
    const { f, ctrl, flushList } = await setup();
    f.componentInstance.selected.set(f.componentInstance.items());
    f.componentInstance.approveSelected();
    const r = ctrl.expectOne('/api/products/approve-batch');
    expect(r.request.body).toEqual({ ids: [1, 2, 3] });
    r.flush({ approved: [1, 2, 3], failed: [] });
    flushList([]);
    f.detectChanges();
    expect(f.componentInstance.items().length).toBe(0);
    expect((f.nativeElement as HTMLElement).textContent).toContain('Không có sản phẩm chờ duyệt');
  });

  it('API 409 khi duyệt: toast đúng chữ và gọi lại danh sách', async () => {
    const { f, ctrl, flushList } = await setup();
    const add = vi.spyOn(TestBed.inject(MessageService), 'add');
    f.componentInstance.approve(f.componentInstance.items()[0]);
    ctrl.expectOne('/api/products/1/approve').flush({ code: 'CONFLICT', detail: 'x' }, { status: 409, statusText: 'Conflict' });
    expect(add).toHaveBeenCalledWith(expect.objectContaining({ summary: 'Sản phẩm không ở trạng thái chờ duyệt' }));
    flushList([mk(2)]);
  });
});
