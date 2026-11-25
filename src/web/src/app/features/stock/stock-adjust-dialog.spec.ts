import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MessageService } from 'primeng/api';
import { Product } from '../products/product.models';
import { StockAdjustDialog } from './stock-adjust-dialog';
import { parseQty } from './stock.models';

describe('StockAdjustDialog', () => {
  const product = { id: 5, code: 'SP000005', name: 'Mì', unitName: 'gói', stockQty: 15 } as Product;
  const page = { items: [{ id: 1, createdAt: '2026-11-20T03:00:00Z', qtyBefore: 10, qtyAfter: 0, quantityDelta: -10, movementType: 'Adjust', reason: 'Hư hỏng', createdByName: 'Lan' }] };

  function setup() {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), MessageService] });
    const f = TestBed.createComponent(StockAdjustDialog);
    const ctrl = TestBed.inject(HttpTestingController);
    f.componentRef.setInput('product', product);
    f.detectChanges();
    ctrl.expectOne((r) => r.url === '/api/stock-movements').flush(page);
    f.detectChanges();
    return { f, c: f.componentInstance, ctrl };
  }

  it.each(['1.5', '1,5', 'abc', '-3', '1000000', ''])('"%s" không gửi POST và báo lỗi', (txt) => {
    const { c, ctrl } = setup();
    c.qtyText.set(txt);
    c.reason.set('Kiểm kê');
    c.submit();
    expect(c.errQty()).toBeTruthy();
    expect(c.newQty()).not.toBe(15);
    ctrl.expectNone((r) => r.url.includes('stock-adjustments'));
  });

  it('1.5 báo lỗi số nguyên', () => {
    const { c } = setup();
    c.qtyText.set('1.5');
    c.submit();
    expect(c.errQty()).toBe('Tồn mới phải là số nguyên từ 0 đến 999999.');
  });

  it('BUG-042: lỗi mất khi gõ 7, hiện lại khi xóa trống, Lưu 7 gửi đúng 1 POST', () => {
    const { f, c, ctrl } = setup();
    c.reason.set('Kiểm kê');
    c.submit();
    f.detectChanges();
    const input = f.nativeElement.querySelector('#adjqty') as HTMLElement;
    expect(c.errQty()).toBe('Vui lòng nhập tồn mới.');
    expect(input.classList).toContain('invalid');
    c.qtyText.set('7');
    f.detectChanges();
    expect(c.errQty()).toBeNull();
    expect(input.classList).not.toContain('invalid');
    expect(f.nativeElement.textContent).not.toContain('Vui lòng nhập tồn mới.');
    expect(c.changeText()).toBeTruthy();
    ctrl.expectNone((r) => r.url.includes('stock-adjustments'));
    c.qtyText.set('');
    f.detectChanges();
    expect(c.errQty()).toBe('Vui lòng nhập tồn mới.');
    c.qtyText.set('7');
    c.submit();
    ctrl.expectOne((r) => r.url.includes('stock-adjustments')).flush({});
  });

  it('tồn 15 nhập 7 hiện khối thay đổi', () => {
    const { f, c } = setup();
    c.qtyText.set('7');
    f.detectChanges();
    expect(c.changeText()).toBe('Thay đổi: -8 (15 -> 7)');
  });

  it('lịch sử là bảng 5 cột', () => {
    const { f } = setup();
    const ths = Array.from(document.querySelectorAll('table.hist th')).map((e) => e.textContent?.trim());
    expect(ths).toEqual(['Giờ', 'Trước', 'Sau', 'Lý do', 'Người']);
    f.destroy();
  });

  it('parseQty', () => {
    expect(parseQty('0')).toBe(0);
    expect(parseQty('999999')).toBe(999999);
    expect(parseQty('15')).toBe(15);
  });
});
