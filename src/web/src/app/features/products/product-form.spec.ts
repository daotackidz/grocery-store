import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { Confirmation, ConfirmationService, MessageService } from 'primeng/api';
import { ProductForm } from './product-form';

const product = { id: 7, code: 'SP000007', barcode: null, name: 'Sữa', categoryId: 1, categoryName: 'A', unitId: 1, unitName: 'hộp',
  salePrice: 5000, costPrice: 4000, stockQty: 10, trackStock: true, version: 3, createdAt: '', updatedAt: '' };

function setup() {
  localStorage.setItem('grocery.session', JSON.stringify({ accessToken: 't', refreshToken: 'r', store: { id: 1, storeCode: 'TH01', name: 'A', color: '#D97757', isActive: true },
    user: { id: 1, username: 'a', fullName: 'A', email: 'e', role: 'Admin', canManageProducts: true, mustChangePassword: false } }));
  TestBed.configureTestingModule({
    providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), MessageService, ConfirmationService,
      { provide: ActivatedRoute, useValue: { snapshot: { paramMap: new Map([['id', '7']]) } } }],
  });
  const f = TestBed.createComponent(ProductForm);
  const ctrl = TestBed.inject(HttpTestingController);
  f.detectChanges();
  ctrl.expectOne('/api/categories').flush({ items: [{ id: 1, name: 'A' }] });
  ctrl.expectOne('/api/units').flush({ items: [{ id: 1, name: 'hộp' }] });
  ctrl.expectOne('/api/products/7').flush(product);
  f.detectChanges();
  return { f, ctrl };
}

describe('ProductForm', () => {
  afterEach(() => localStorage.clear());

  it('SP Pending: banner đúng chữ, không QR; Duyệt gọi approve rồi banner biến mất và hiện QR', async () => {
    const { f, ctrl } = setup();
    f.componentInstance.product.set({ ...product, approvalStatus: 'Pending', createdByName: 'Lan', createdAt: '2026-11-01T03:00:00Z' } as never);
    f.detectChanges();
    const el = f.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Sản phẩm do Lan tạo lúc 01/11/2026 10:00, chờ duyệt');
    expect(el.textContent).not.toContain('In tem');
    f.componentInstance.approve();
    ctrl.expectOne('/api/products/7/approve').flush({ ...product, approvalStatus: 'Approved' });
    ctrl.match('/api/dashboard');
    ctrl.expectOne('/api/products/7').flush({ ...product, approvalStatus: 'Approved' });
    await f.whenStable();
    f.detectChanges();
    expect(el.textContent).not.toContain('chờ duyệt');
    expect(f.componentInstance.showQr()).toBe(true);
  });

  it('BUG-026 (sửa): Enter ở ô Mã vạch không gọi PUT', () => {
    const { f, ctrl } = setup();
    const input = f.nativeElement.querySelector('#pbar') as HTMLInputElement;
    const ev = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true });
    input.dispatchEvent(ev);
    expect(ev.defaultPrevented).toBe(true);
    ctrl.expectNone('/api/products/7');
  });

  it('PUT gửi version; 409 VERSION_CONFLICT hiện thông báo tải lại', () => {
    const { f, ctrl } = setup();
    f.componentInstance.save();
    const r = ctrl.expectOne('/api/products/7');
    expect(r.request.method).toBe('PUT');
    expect(r.request.body.version).toBe(3);
    expect('stockQty' in r.request.body).toBe(false);
    r.flush({ code: 'VERSION_CONFLICT', detail: 'x' }, { status: 409, statusText: 'Conflict' });
    f.detectChanges();
    expect((f.nativeElement as HTMLElement).textContent).toContain('Dữ liệu đã thay đổi, tải lại');
  });

  it('409 BARCODE_DUPLICATED hiện dưới ô barcode', () => {
    const { f, ctrl } = setup();
    f.componentInstance.save();
    ctrl.expectOne('/api/products/7').flush({ code: 'BARCODE_DUPLICATED', detail: 'Mã vạch đã được dùng cho sản phẩm X' }, { status: 409, statusText: 'Conflict' });
    f.detectChanges();
    expect(f.componentInstance.err('barcode')).toBe('Mã vạch đã được dùng cho sản phẩm X');
  });

  it('FIX-015: các ô bắt buộc có placeholder đúng bảng 03 mục 3.2', () => {
    const { f } = setup();
    const el = f.nativeElement as HTMLElement;
    expect(el.querySelector('#pname')?.getAttribute('placeholder')).toBe('VD: Mì Hảo Hảo tôm chua cay 75g');
    expect(el.querySelector('#psale')?.getAttribute('placeholder')).toBe('VD: 5.000');
    const selects = f.debugElement.queryAll(By.css('p-select')).map(d => {
      const p = d.componentInstance.placeholder;
      return typeof p === 'function' ? p() : p;
    });
    expect(selects).toEqual(['Chọn danh mục', 'Chọn đơn vị tính']);
  });

  it('QR xem trước theo <store_code>:<code>', () => {
    const { f } = setup();
    expect(f.componentInstance.qrText()).toBe('TH01:SP000007');
  });

  it('BR-06b: không barcode có thẻ QR; sửa thêm barcode thì ẩn, xóa barcode thì hiện lại', () => {
    const { f, ctrl } = setup();
    const c = f.componentInstance;
    expect(c.showQr()).toBe(true);
    c.form.patchValue({ barcode: '8930000000024' });
    c.save();
    ctrl.expectOne('/api/products/7').flush({ product: { ...product, barcode: '8930000000024', version: 4 }, warnings: [] });
    f.detectChanges();
    expect(c.showQr()).toBe(false);
    expect((f.nativeElement as HTMLElement).textContent).not.toContain('In tem');
    c.form.patchValue({ barcode: '' });
    c.save();
    ctrl.expectOne('/api/products/7').flush({ product: { ...product, barcode: null, version: 5 }, warnings: [] });
    f.detectChanges();
    expect(c.showQr()).toBe(true);
  });

  describe('xác nhận giá bán < giá nhập', () => {
    function run(sale: number, cost: number) {
      const { f, ctrl } = setup();
      const confirm = TestBed.inject(ConfirmationService);
      let c: Confirmation | null = null;
      confirm.requireConfirmation$.subscribe((x) => (c = x));
      f.componentInstance.form.patchValue({ salePrice: sale, costPrice: cost });
      f.componentInstance.save();
      return { ctrl, get c() { return c; } };
    }

    it('giá bán 12.000, giá nhập 15.000: mở hộp xác nhận, chưa gửi request; Hủy thì không gửi', () => {
      const r = run(12000, 15000);
      expect(r.c?.message).toBe('Giá bán thấp hơn giá nhập. Vẫn lưu?');
      r.ctrl.expectNone('/api/products/7');
    });

    it('Vẫn lưu: gửi đúng 1 request', () => {
      const r = run(12000, 15000);
      (r.c!.accept as () => void)();
      expect(r.ctrl.match('/api/products/7').length).toBe(1);
    });

    it('giá bán >= giá nhập: không có hộp, gửi luôn', () => {
      const r = run(15000, 15000);
      expect(r.c).toBeNull();
      expect(r.ctrl.match('/api/products/7').length).toBe(1);
    });
  });
});

describe('ProductForm Lưu và thêm tiếp (T-415)', () => {
  afterEach(() => localStorage.clear());

  function setupNew() {
    localStorage.setItem('grocery.session', JSON.stringify({ accessToken: 't', refreshToken: 'r', store: { id: 1, storeCode: 'TH01', name: 'A', color: '#D97757', isActive: true },
      user: { id: 1, username: 'a', fullName: 'A', email: 'e', role: 'Admin', canManageProducts: true, mustChangePassword: false } }));
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), MessageService, ConfirmationService,
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: { get: () => null } } } }],
    });
    const f = TestBed.createComponent(ProductForm);
    const ctrl = TestBed.inject(HttpTestingController);
    document.body.appendChild(f.nativeElement);
    f.detectChanges();
    ctrl.expectOne('/api/categories').flush({ items: [{ id: 1, name: 'A' }] });
    ctrl.expectOne('/api/units').flush({ items: [{ id: 1, name: 'hộp' }] });
    ctrl.expectOne('/api/stores/current/scale-settings').flush({ scaleEnabled: false, scalePrefix: '20', scalePriceUnit: 1 });
    f.detectChanges();
    f.componentInstance.form.patchValue({ name: 'Mì tôm', categoryId: 1, unitId: 1, salePrice: 5000 });
    return { f, ctrl, toast: TestBed.inject(MessageService) };
  }

  it('hợp lệ: đúng 1 POST, form reset trừ danh mục/đơn vị, focus ô Tên, toast đúng chữ', () => {
    const { f, ctrl, toast } = setupNew();
    const add = vi.spyOn(toast, 'add');
    f.componentInstance.save(true);
    const r = ctrl.expectOne('/api/products');
    expect(r.request.method).toBe('POST');
    r.flush({ product: { ...product, id: 9, name: 'Mì tôm' }, warnings: [] });
    f.detectChanges();
    const v = f.componentInstance.form.getRawValue();
    expect(v.name).toBe('');
    expect(v.salePrice).toBeNull();
    expect(v.categoryId).toBe(1);
    expect(v.unitId).toBe(1);
    expect(document.activeElement?.id).toBe('pname');
    expect(add).toHaveBeenCalledWith(expect.objectContaining({ summary: 'Đã lưu Mì tôm' }));
    ctrl.verify();
    f.nativeElement.remove();
  });

  it('BUG-026: Enter ở ô Mã vạch không submit, giữ mã; Lưu sau đó đúng 1 POST', () => {
    const { f, ctrl } = setupNew();
    f.componentInstance.form.patchValue({ barcode: '8934563138164' });
    f.detectChanges();
    const input = f.nativeElement.querySelector('#pbar') as HTMLInputElement;
    const ev = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true });
    input.dispatchEvent(ev);
    f.detectChanges();
    expect(ev.defaultPrevented).toBe(true);
    ctrl.expectNone('/api/products');
    expect(f.componentInstance.form.getRawValue().barcode).toBe('8934563138164');
    f.componentInstance.save();
    expect(ctrl.match('/api/products').length).toBe(1);
    f.nativeElement.remove();
  });

  it('409 barcode: giữ dữ liệu form', () => {
    const { f, ctrl } = setupNew();
    f.componentInstance.save(true);
    ctrl.expectOne('/api/products').flush({ code: 'BARCODE_DUPLICATED', detail: 'Mã vạch đã được dùng cho sản phẩm X' }, { status: 409, statusText: 'Conflict' });
    expect(f.componentInstance.form.getRawValue().name).toBe('Mì tôm');
    expect(f.componentInstance.err('barcode')).toBe('Mã vạch đã được dùng cho sản phẩm X');
    f.nativeElement.remove();
  });

  it('chế độ tạo mới có nút, chế độ sửa không có', () => {
    const { f } = setupNew();
    expect((f.nativeElement as HTMLElement).textContent).toContain('Lưu và thêm tiếp');
    f.nativeElement.remove();
    TestBed.resetTestingModule();
    const { f: g } = setup();
    expect((g.nativeElement as HTMLElement).textContent).not.toContain('Lưu và thêm tiếp');
  });

  it('tệp 6 MB hoặc PDF: báo lỗi đúng chữ, không gọi PUT ảnh', () => {
    const { f, ctrl } = setup();
    f.componentInstance.pickImage(new File([new Uint8Array(6 * 1024 * 1024)], 'a.jpg', { type: 'image/jpeg' }));
    expect(f.componentInstance.imageError()).toBe('Ảnh tối đa 5 MB, chỉ JPEG/PNG/WebP');
    f.componentInstance.pickImage(new File(['x'], 'a.pdf', { type: 'application/pdf' }));
    expect(f.componentInstance.imageError()).toBe('Ảnh tối đa 5 MB, chỉ JPEG/PNG/WebP');
    expect(f.componentInstance.imageFile()).toBeNull();
    ctrl.expectNone('/api/products/7/image');
  });

  it('lưu SP có ảnh: PUT sản phẩm rồi PUT ảnh; ảnh lỗi thì SP vẫn lưu và Thử lại gọi lại', () => {
    const { f, ctrl } = setup();
    f.componentInstance.pickImage(new File(['x'], 'a.jpg', { type: 'image/jpeg' }));
    f.componentInstance.save();
    ctrl.expectOne('/api/products/7').flush({ product: { ...product, version: 4 }, warnings: [] });
    ctrl.expectOne('/api/products/7/image').flush({}, { status: 500, statusText: 'x' });
    f.detectChanges();
    expect(f.componentInstance.product()?.version).toBe(4);
    expect(f.componentInstance.imageUploadFailed()).toBe(true);
    expect((f.nativeElement as HTMLElement).textContent).toContain('Chưa tải được ảnh');
    f.componentInstance.uploadImage();
    const r = ctrl.expectOne('/api/products/7/image');
    expect(r.request.method).toBe('PUT');
    r.flush({ imageUrl: '/i', thumbUrl: '/t' });
    expect(f.componentInstance.product()?.thumbUrl).toBe('/t');
    expect(f.componentInstance.imageUploadFailed()).toBe(false);
  });
});

describe('ProductForm chỉ báo chờ tải ảnh (FIX-035)', () => {
  afterEach(() => localStorage.clear());

  function pending() {
    const { f, ctrl } = setup();
    f.componentInstance.pickImage(new File(['x'], 'a.jpg', { type: 'image/jpeg' }));
    f.componentInstance.uploadImage();
    f.detectChanges();
    return { f, ctrl, el: f.nativeElement as HTMLElement };
  }

  it('PUT chưa trả: có chỉ báo, nút vô hiệu, bấm lại không sinh request mới; 200 thì tắt chỉ báo', () => {
    const { f, ctrl, el } = pending();
    const req = ctrl.expectOne('/api/products/7/image');
    expect(el.querySelector('[role=status]')?.textContent).toContain('Đang tải ảnh');
    expect(el.querySelector('.upload-busy')).not.toBeNull();
    expect(el.textContent).toContain('Thay ảnh');
    const btns = Array.from(el.querySelectorAll('.img-zone button')) as HTMLButtonElement[];
    expect(btns.length).toBeGreaterThan(0);
    expect(btns.every((b) => b.disabled)).toBe(true);
    f.componentInstance.uploadImage();
    f.componentInstance.pickImage(new File(['y'], 'b.jpg', { type: 'image/jpeg' }));
    ctrl.expectNone('/api/products/7/image');
    req.flush({ imageUrl: '/i', thumbUrl: '/t' });
    f.detectChanges();
    expect(el.querySelector('.upload-busy')).toBeNull();
    expect(f.componentInstance.uploading()).toBe(false);
  });

  it('503: tắt chỉ báo, hiện "Chưa tải được ảnh" + "Thử lại"; Thử lại hiện chỉ báo lại, đúng 1 PUT', () => {
    const { f, ctrl, el } = pending();
    ctrl.expectOne('/api/products/7/image').flush({}, { status: 503, statusText: 'x' });
    f.detectChanges();
    expect(el.querySelector('.upload-busy')).toBeNull();
    expect(el.textContent).toContain('Chưa tải được ảnh');
    (Array.from(el.querySelectorAll('a')).find((a) => a.textContent === 'Thử lại') as HTMLElement).click();
    f.detectChanges();
    expect(el.querySelector('.upload-busy')).not.toBeNull();
    expect(el.textContent).not.toContain('Chưa tải được ảnh');
    ctrl.expectOne('/api/products/7/image');
  });
});

describe('ProductForm mã hàng cân (T-432)', () => {
  afterEach(() => localStorage.clear());

  function setupScale(enabled: boolean) {
    localStorage.setItem('grocery.session', JSON.stringify({ accessToken: 't', refreshToken: 'r', store: { id: 1, storeCode: 'TH01', name: 'A', color: '#D97757', isActive: true },
      user: { id: 1, username: 'a', fullName: 'A', email: 'e', role: 'Admin', canManageProducts: true, mustChangePassword: false } }));
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), MessageService, ConfirmationService,
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: new Map() } } }],
    });
    const f = TestBed.createComponent(ProductForm);
    const ctrl = TestBed.inject(HttpTestingController);
    f.detectChanges();
    ctrl.expectOne('/api/categories').flush({ items: [] });
    ctrl.expectOne('/api/units').flush({ items: [] });
    ctrl.expectOne('/api/stores/current/scale-settings').flush({ scaleEnabled: enabled, scalePrefix: '20', scalePriceUnit: 1 });
    f.detectChanges();
    return { f, ctrl, el: f.nativeElement as HTMLElement };
  }

  it('cửa hàng tắt mã cân: không có ô Mã hàng cân', () => {
    const { el } = setupScale(false);
    expect(el.querySelector('#pscale')).toBeNull();
  });

  it('bật mã cân, nhập 00123: tắt theo dõi tồn kèm ghi chú; POST gửi scaleCode', () => {
    const { f, ctrl, el } = setupScale(true);
    expect(el.querySelector('#pscale')).not.toBeNull();
    f.componentInstance.form.patchValue({ name: 'Thịt heo', categoryId: 1, unitId: 1, salePrice: 90000, scaleCode: '00123' });
    f.detectChanges();
    expect(f.componentInstance.form.getRawValue().trackStock).toBe(false);
    expect(el.textContent).toContain('Hàng cân không theo dõi tồn kho.');
    f.componentInstance.save();
    const r = ctrl.expectOne('/api/products');
    expect(r.request.body.scaleCode).toBe('00123');
    expect(r.request.body.trackStock).toBe(false);
  });

  it('409 SCALE_CODE_DUPLICATED hiện dưới ô Mã hàng cân; mã sai độ dài không gọi API', () => {
    const { f, ctrl, el } = setupScale(true);
    f.componentInstance.form.patchValue({ name: 'X', categoryId: 1, unitId: 1, salePrice: 1, scaleCode: '123' });
    f.componentInstance.save();
    ctrl.expectNone('/api/products');
    f.detectChanges();
    expect(el.textContent).toContain('Mã hàng cân gồm đúng 5 chữ số.');
    f.componentInstance.form.patchValue({ scaleCode: '00123' });
    f.componentInstance.save();
    ctrl.expectOne('/api/products').flush({ code: 'SCALE_CODE_DUPLICATED', detail: 'Mã hàng cân đã dùng cho sản phẩm Cá' }, { status: 409, statusText: 'Conflict' });
    f.detectChanges();
    expect(el.textContent).toContain('Mã hàng cân đã dùng cho sản phẩm Cá');
  });
});

describe('ProductForm hạn sử dụng (T-1105)', () => {
  afterEach(() => localStorage.clear());

  it('chọn 01/12/2026 gửi "2026-12-01"; nhận "2026-12-01" hiện 01/12/2026; xóa gửi null', () => {
    const { f, ctrl } = setup();
    f.detectChanges();
    f.componentInstance.form.controls.expiryDate.setValue(new Date(2026, 11, 1));
    f.componentInstance.save();
    let r = ctrl.expectOne('/api/products/7');
    expect(r.request.body.expiryDate).toBe('2026-12-01');
    r.flush({ product: { ...product, version: 4, expiryDate: '2026-12-01' }, warnings: [] });
    f.detectChanges();
    expect((f.nativeElement.querySelector('#pexpiry') as HTMLInputElement).value).toBe('01/12/2026');
    f.componentInstance.form.controls.expiryDate.setValue(null);
    f.componentInstance.save();
    r = ctrl.expectOne('/api/products/7');
    expect(r.request.body.expiryDate).toBeNull();
    expect('expiryDate' in r.request.body).toBe(true);
  });

  it('422 errors.expiryDate hiện dưới ô', () => {
    const { f, ctrl } = setup();
    f.componentInstance.save();
    ctrl.expectOne('/api/products/7').flush({ errors: { expiryDate: ['Hạn sử dụng không hợp lệ.'] } }, { status: 422, statusText: 'x' });
    expect(f.componentInstance.err('expiryDate')).toBe('Hạn sử dụng không hợp lệ.');
  });

  it('BUG-051: gõ tay 31/02/2026 báo lỗi tại ô và không gọi API; sửa lại ngày đúng thì lưu được', () => {
    const { f, ctrl } = setup();
    f.detectChanges();
    const input = f.nativeElement.querySelector('#pexpiry') as HTMLInputElement;
    input.value = '31/02/2026';
    input.dispatchEvent(new Event('input', { bubbles: true }));
    f.componentInstance.form.controls.expiryDate.markAsTouched();
    f.componentInstance.save();
    ctrl.expectNone('/api/products/7');
    f.detectChanges();
    expect(f.componentInstance.err('expiryDate')).toBe('Hạn sử dụng không hợp lệ.');
    expect((f.nativeElement as HTMLElement).textContent).toContain('Hạn sử dụng không hợp lệ.');
    f.componentInstance.form.controls.expiryDate.setValue(new Date(2026, 11, 1));
    f.componentInstance.save();
    expect(ctrl.expectOne('/api/products/7').request.body.expiryDate).toBe('2026-12-01');
  });

  it('BUG-051: xóa chữ trong ô thì hợp lệ và lưu không hạn', () => {
    const { f, ctrl } = setup();
    f.detectChanges();
    const input = f.nativeElement.querySelector('#pexpiry') as HTMLInputElement;
    input.value = '31/02/2026';
    input.dispatchEvent(new Event('input', { bubbles: true }));
    expect(f.componentInstance.form.controls.expiryDate.invalid).toBe(true);
    input.value = '';
    input.dispatchEvent(new Event('input', { bubbles: true }));
    f.componentInstance.save();
    expect(ctrl.expectOne('/api/products/7').request.body.expiryDate).toBeNull();
  });

  it('Lưu và thêm tiếp làm trống ô hạn', () => {
    localStorage.setItem('grocery.session', JSON.stringify({ accessToken: 't', refreshToken: 'r', store: { id: 1, storeCode: 'TH01', name: 'A', color: '#D97757', isActive: true },
      user: { id: 1, username: 'a', fullName: 'A', email: 'e', role: 'Admin', canManageProducts: true, mustChangePassword: false } }));
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), MessageService, ConfirmationService,
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: { get: () => null } } } }],
    });
    const f = TestBed.createComponent(ProductForm);
    const ctrl = TestBed.inject(HttpTestingController);
    f.detectChanges();
    ctrl.expectOne('/api/categories').flush({ items: [{ id: 1, name: 'A' }] });
    ctrl.expectOne('/api/units').flush({ items: [{ id: 1, name: 'hộp' }] });
    ctrl.expectOne('/api/stores/current/scale-settings').flush({ scaleEnabled: false, scalePrefix: '20', scalePriceUnit: 1 });
    f.componentInstance.form.patchValue({ name: 'Mì', categoryId: 1, unitId: 1, salePrice: 5000, expiryDate: new Date(2026, 11, 1) });
    f.componentInstance.save(true);
    const r = ctrl.expectOne('/api/products');
    expect(r.request.body.expiryDate).toBe('2026-12-01');
    r.flush({ product: { ...product, id: 9, name: 'Mì' }, warnings: [] });
    expect(f.componentInstance.form.getRawValue().expiryDate).toBeNull();
  });
});
