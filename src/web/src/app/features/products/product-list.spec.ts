import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ProductList } from './product-list';

const mk = (id: number, barcode: string | null) => ({ id, code: `SP${id}`, barcode, name: `SP ${id}`, categoryId: 1, categoryName: 'A', unitId: 1,
  unitName: 'gói', salePrice: 5000, costPrice: 4000, stockQty: 10, trackStock: true, version: 1, createdAt: '', updatedAt: '' });

async function setup(items = [mk(1, null), mk(2, null), mk(3, null), mk(4, '8934563138164'), mk(5, 'ABC12345')]) {
  localStorage.setItem('grocery.session', JSON.stringify({ accessToken: 't', refreshToken: 'r', store: { id: 1, storeCode: 'TH01', name: 'A', color: '#D97757', isActive: true },
    user: { id: 1, username: 'a', fullName: 'A', email: 'e', role: 'Admin', canManageProducts: true, mustChangePassword: false } }));
  TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), MessageService, ConfirmationService] });
  const f = TestBed.createComponent(ProductList);
  const ctrl = TestBed.inject(HttpTestingController);
  f.detectChanges();
  ctrl.expectOne('/api/categories').flush({ items: [] });
  await f.whenStable();
  f.detectChanges();
  ctrl.match((r) => r.url === '/api/products').forEach((r) => r.flush({ items, page: 1, pageSize: 20, totalItems: items.length, totalPages: 1 }));
  f.detectChanges();
  await f.whenStable();
  f.detectChanges();
  return f;
}

describe('ProductList in tem (BR-06a)', () => {
  afterEach(() => localStorage.clear());

  it('dòng có barcode: checkbox disabled, có tooltip đúng chữ, không có nút In tem', async () => {
    const f = await setup();
    const rows = Array.from((f.nativeElement as HTMLElement).querySelectorAll('tbody tr'));
    expect(rows.length).toBe(5);
    const withBarcode = rows[3];
    expect(withBarcode.querySelector('td')!.getAttribute('title')).toBe('Sản phẩm đã có mã vạch, không cần in tem');
    expect(withBarcode.querySelector('input[type=checkbox]')!.hasAttribute('disabled')).toBe(true);
    expect(withBarcode.querySelector('[aria-label="In tem"]')).toBeNull();
    expect(rows[0].querySelector('[aria-label="In tem"]')).not.toBeNull();
    expect(rows[0].querySelector('input[type=checkbox]')!.hasAttribute('disabled')).toBe(false);
  });

  it('dòng Chờ duyệt: có nhãn, checkbox vô hiệu, không có nút In tem', async () => {
    const f = await setup([{ ...mk(1, null), approvalStatus: 'Pending' }, mk(2, null)] as never);
    const rows = Array.from((f.nativeElement as HTMLElement).querySelectorAll('tbody tr'));
    expect(rows[0].textContent).toContain('Chờ duyệt');
    expect(rows[0].querySelector('input[type=checkbox]')!.hasAttribute('disabled')).toBe(true);
    expect(rows[0].querySelector('[aria-label="In tem"]')).toBeNull();
    expect(rows[1].textContent).not.toContain('Chờ duyệt');
    expect(rows[1].querySelector('[aria-label="In tem"]')).not.toBeNull();
  });

  it('chọn tất cả: N chỉ đếm sản phẩm không barcode', async () => {
    const f = await setup();
    const c = f.componentInstance;
    c.selected.set([mk(1, null), mk(2, null), mk(3, null), mk(4, 'X12345')]);
    expect(c.labelable().length).toBe(3);
    expect(c.selectedIds()).toEqual([1, 2, 3]);
    expect(c.isSelectable({ data: mk(4, 'X12345') })).toBe(false);
    expect(c.isSelectable({ data: mk(1, null) })).toBe(true);
  });
});

describe('ProductList ô ảnh (FIX-033)', () => {
  afterEach(() => localStorage.clear());

  it('dòng có ảnh và dòng hình mẫu: ô ảnh 48x48, phần tử chứa là khối flex (không khoảng trắng dòng)', async () => {
    const f = await setup([{ ...mk(1, null), thumbUrl: 'http://x/a.jpg' }, mk(2, null)] as never);
    const rows = Array.from((f.nativeElement as HTMLElement).querySelectorAll('tbody tr'));
    expect(rows.length).toBe(2);
    for (const r of rows) {
      const host = r.querySelector('td.img-cell app-product-image') as HTMLElement;
      expect(host).not.toBeNull();
      const cs = getComputedStyle(host);
      expect(cs.display).toBe('flex');
      expect(cs.width).toBe('48px');
      expect(cs.height).toBe('48px');
    }
  });
});

describe('ProductList dòng phụ Danh mục · Đơn vị (BUG-052)', () => {
  afterEach(() => localStorage.clear());

  it('dưới tên có dòng phụ "Danh mục · Đơn vị" (hiện khi hai cột bị ẩn)', async () => {
    const f = await setup([mk(1, null)]);
    const sub = (f.nativeElement as HTMLElement).querySelector('tbody td.name-cell .meta-sub');
    expect(sub?.textContent?.trim()).toBe('A · gói');
  });
});

describe('ProductList tra cứu tem (BR-04)', () => {
  afterEach(() => localStorage.clear());

  const enter = (f: Awaited<ReturnType<typeof setup>>, v: string) => {
    f.componentInstance.search.set(v);
    f.componentInstance.onSearchEnter();
  };

  it('Enter gọi lookup trước, bảng chỉ có SP khớp, không gọi search', async () => {
    const f = await setup();
    const ctrl = TestBed.inject(HttpTestingController);
    enter(f, ' TH01:SP000001 ');
    const r = ctrl.expectOne((x) => x.url === '/api/products/lookup');
    expect(r.request.params.get('q')).toBe('TH01:SP000001');
    r.flush(mk(1, null));
    ctrl.expectNone((x) => x.url === '/api/products');
    f.detectChanges();
    await f.whenStable();
    f.detectChanges();
    expect(f.componentInstance.items().map((p) => p.id)).toEqual([1]);
    expect((f.nativeElement as HTMLElement).querySelectorAll('tbody tr').length).toBe(1);
  });

  it('LABEL_OTHER_STORE hiện đúng thông báo', async () => {
    const f = await setup();
    const ctrl = TestBed.inject(HttpTestingController);
    enter(f, 'TH02:SP000001');
    ctrl.expectOne((x) => x.url === '/api/products/lookup').flush(
      { code: 'LABEL_OTHER_STORE', detail: 'Tem này thuộc cửa hàng khác (TH02).', errors: { storeCode: ['TH02'] } }, { status: 422, statusText: 'x' });
    f.detectChanges();
    expect((f.nativeElement as HTMLElement).textContent).toContain('Tem này thuộc cửa hàng khác (TH02)');
  });

  it('404 rơi về search', async () => {
    const f = await setup();
    const ctrl = TestBed.inject(HttpTestingController);
    enter(f, 'mì');
    ctrl.expectOne((x) => x.url === '/api/products/lookup').flush({ code: 'NOT_FOUND' }, { status: 404, statusText: 'x' });
    expect(ctrl.expectOne((x) => x.url === '/api/products').request.params.get('search')).toBe('mì');
  });

  it('dán chuỗi không có khoảng trắng xử lý như Enter', async () => {
    const f = await setup();
    const ctrl = TestBed.inject(HttpTestingController);
    const ev = new Event('paste', { cancelable: true }) as ClipboardEvent;
    Object.defineProperty(ev, 'clipboardData', { value: { getData: () => '8934563138164' } });
    f.componentInstance.onSearchPaste(ev);
    expect(ev.defaultPrevented).toBe(true);
    expect(ctrl.expectOne((x) => x.url === '/api/products/lookup').request.params.get('q')).toBe('8934563138164');
  });
});

describe('ProductList tem cân (T-432)', () => {
  afterEach(() => localStorage.clear());

  it('lookup trả scaleAmount: hiện "Thành tiền theo tem 45.000 đ"; lỗi SCALE_* hiện detail', async () => {
    const f = await setup([mk(1, null)]);
    const ctrl = TestBed.inject(HttpTestingController);
    f.componentInstance.search.set('2000123450001');
    f.componentInstance.onSearchEnter();
    ctrl.expectOne((r) => r.url === '/api/products/lookup').flush({ ...mk(9, null), name: 'Thịt heo', scaleAmount: 45000 });
    f.detectChanges();
    expect((f.nativeElement as HTMLElement).textContent).toContain('Thành tiền theo tem 45.000 đ');
    f.componentInstance.onSearchEnter();
    ctrl.expectOne((r) => r.url === '/api/products/lookup').flush({ code: 'SCALE_PRODUCT_NOT_FOUND', detail: 'Không tìm thấy hàng cân mã 00999' }, { status: 404, statusText: 'Not Found' });
    f.detectChanges();
    const t = (f.nativeElement as HTMLElement).textContent;
    expect(t).toContain('Không tìm thấy hàng cân mã 00999');
    expect(t).not.toContain('Thành tiền theo tem');
  });

  it('BUG-030: lỗi 422 tem cân không có "Thử lại"; lỗi mạng có "Thử lại"', async () => {
    const f = await setup([mk(1, null)]);
    const ctrl = TestBed.inject(HttpTestingController);
    const text = () => (f.nativeElement as HTMLElement).textContent;
    f.componentInstance.search.set('2000123450009');
    f.componentInstance.onSearchEnter();
    ctrl.expectOne((r) => r.url === '/api/products/lookup').flush({ code: 'SCALE_INVALID_CHECK_DIGIT', detail: 'Mã cân không hợp lệ' }, { status: 422, statusText: 'x' });
    f.detectChanges();
    expect(text()).toContain('Mã cân không hợp lệ');
    expect(text()).not.toContain('Thử lại');
    f.componentInstance.search.set('2000123000008');
    f.componentInstance.onSearchEnter();
    ctrl.expectOne((r) => r.url === '/api/products/lookup').flush({ code: 'SCALE_ZERO_PRICE', detail: 'Tem cân có giá 0' }, { status: 422, statusText: 'x' });
    f.detectChanges();
    expect(text()).toContain('Tem cân có giá 0');
    expect(text()).not.toContain('Thử lại');
    f.componentInstance.onSearchEnter();
    ctrl.expectOne((r) => r.url === '/api/products/lookup').error(new ProgressEvent('error'), { status: 0 });
    f.detectChanges();
    expect(text()).toContain('Thử lại');
  });
});
