import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { LabelPrint } from './label-print';


const mk = (id: number, name: string, barcode: string | null) => ({ id, code: `SP${id}`, barcode, name, categoryId: 1, categoryName: 'A', unitId: 1,
  unitName: 'gói', salePrice: 5000, costPrice: 4000, stockQty: 10, trackStock: true, version: 1, createdAt: '', updatedAt: '' });

function setup(ids: number[], products: ReturnType<typeof mk>[]) {
  localStorage.setItem('grocery.session', JSON.stringify({ accessToken: 't', refreshToken: 'r', store: { id: 1, storeCode: 'TH01', name: 'A', color: '#D97757', isActive: true },
    user: { id: 1, username: 'a', fullName: 'A', email: 'e', role: 'Admin', canManageProducts: true, mustChangePassword: false } }));
  TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), MessageService,
    { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap({ ids: ids.join(',') }) } } }] });
  const f = TestBed.createComponent(LabelPrint);
  const ctrl = TestBed.inject(HttpTestingController);
  products.forEach((p) => ctrl.expectOne(`/api/products/${p.id}`).flush(p));
  f.detectChanges();
  return { f, c: f.componentInstance, ctrl, el: f.nativeElement as HTMLElement };
}

describe('LabelPrint chặn barcode (BR-06a)', () => {
  beforeEach(() => {
    const ctx = new Proxy({}, { get: () => () => ({ width: 0 }), set: () => true });
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(ctx as never);
    vi.spyOn(HTMLCanvasElement.prototype, 'toDataURL').mockReturnValue('data:image/png;base64,');
  });
  afterEach(() => localStorage.clear());

  it('2 sản phẩm (1 có barcode): danh sách và POST chỉ có sản phẩm không barcode, có thông báo', async () => {
    const { f, c, ctrl, el } = setup([1, 2], [mk(1, 'Kẹo', null), mk(2, 'Mì gói', '8934563138164')]);
    expect(c.rows().map((r) => r.product.id)).toEqual([1]);
    expect(el.textContent).toContain('Sản phẩm đã có mã vạch, không cần in tem');
    expect(el.textContent).toContain('Mì gói (SP2)');
    c.setCopies(0, 3);
    const p = c.downloadPdf();
    const req = ctrl.expectOne('/api/labels');
    expect(req.request.body).toEqual({ items: [{ productId: 1, copies: 3 }] });
    req.flush({ labels: [] });
    await p.catch(() => undefined);
    f.detectChanges();
  });

  it('chỉ có sản phẩm barcode: In và Tải PDF vô hiệu, không gọi POST', async () => {
    const { f, c, ctrl, el } = setup([2], [mk(2, 'Mì gói', 'ABC12345')]);
    f.detectChanges();
    const btns = Array.from(el.querySelectorAll('.head-actions button'));
    expect(btns.length).toBe(2);
    expect(btns.every((b) => b.hasAttribute('disabled'))).toBe(true);
    await c.print();
    await c.downloadPdf();
    ctrl.expectNone('/api/labels');
  });

  it('API trả 422 LABEL_HAS_BARCODE: hiện detail, không in', async () => {
    const { f, c, ctrl, el } = setup([1], [mk(1, 'Kẹo', null)]);
    const p = c.print();
    ctrl.expectOne('/api/labels').flush({ status: 422, code: 'LABEL_HAS_BARCODE', detail: 'Sản phẩm đã có mã vạch, không cần in tem' }, { status: 422, statusText: 'x' });
    await p;
    f.detectChanges();
    expect(c.error()).toBe('Sản phẩm đã có mã vạch, không cần in tem');
    expect(el.textContent).toContain('Sản phẩm đã có mã vạch, không cần in tem');
    expect(document.querySelector('iframe')).toBeNull();
  });
});
