import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ProductImage } from './product-image';

const SAS = 'http://127.0.0.1:10000/devstoreaccount1/product-images/1/5/a_t.jpg?sp=r&se=2026-11-26T10:00:00Z&sig=x';
const SAS2 = 'http://127.0.0.1:10000/devstoreaccount1/product-images/1/5/a_t.jpg?sp=r&se=2026-11-26T10:10:00Z&sig=y';

@Component({
  imports: [ProductImage],
  template: `<app-product-image [url]="url()" [productId]="5" [unavailable]="unavailable()" [size]="size()" />`,
})
class Host {
  url = signal<string | null>(SAS);
  unavailable = signal(false);
  size = signal(48);
}

describe('ProductImage', () => {
  let ctrl: HttpTestingController;

  function setup(init?: (h: Host) => void) {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    ctrl = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(Host);
    init?.(f.componentInstance);
    f.detectChanges();
    const el = f.nativeElement as HTMLElement;
    return { f, el, img: () => el.querySelector('img') as HTMLImageElement | null };
  }

  it('link SAS gắn thẳng vào img, không qua HttpClient, tải lười ở ô nhỏ, ảnh tải được thì không gọi link mới', () => {
    const { img } = setup();
    expect(img()!.getAttribute('src')).toBe(SAS);
    expect(img()!.getAttribute('loading')).toBe('lazy');
    ctrl.expectNone(SAS);
    ctrl.expectNone('/api/products/5/image/link');
  });

  it('ảnh lỗi: đúng 1 lần lấy link mới, src đổi; lỗi lần 2 thì "Không có ảnh", không gọi thêm', () => {
    const { f, el, img } = setup();
    img()!.dispatchEvent(new Event('error'));
    f.detectChanges();
    ctrl.expectOne('/api/products/5/image/link').flush({ imageUrl: null, thumbUrl: SAS2 });
    f.detectChanges();
    expect(img()!.getAttribute('src')).toBe(SAS2);
    img()!.dispatchEvent(new Event('error'));
    f.detectChanges();
    expect(el.textContent).toContain('Không có ảnh');
    ctrl.expectNone('/api/products/5/image/link');
    expect(el.innerHTML).not.toContain('blob:');
  });

  it('cờ imageUnavailable: hiện "Không có ảnh"; chưa có ảnh: hiện "Chưa có ảnh"', () => {
    const a = setup((h) => {
      h.url.set(null);
      h.unavailable.set(true);
    });
    expect(a.el.textContent).toContain('Không có ảnh');
    TestBed.resetTestingModule();
    const b = setup((h) => h.url.set(null));
    expect(b.el.textContent).toContain('Chưa có ảnh');
  });

  it('chạm ô lớn đang "Không có ảnh": tối đa 1 lần lấy link mới', () => {
    const { f, el, img } = setup((h) => h.size.set(160));
    img()!.dispatchEvent(new Event('error'));
    f.detectChanges();
    ctrl.expectOne('/api/products/5/image/link').flush({ imageUrl: SAS2, thumbUrl: SAS2 });
    f.detectChanges();
    img()!.dispatchEvent(new Event('error'));
    f.detectChanges();
    (el.querySelector('.ph') as HTMLElement).click();
    f.detectChanges();
    ctrl.expectOne('/api/products/5/image/link').flush({ imageUrl: SAS2, thumbUrl: SAS2 });
    f.detectChanges();
    expect(img()!.getAttribute('src')).toBe(SAS2);
    ctrl.verify();
  });

  it('chế độ ổ đĩa: hiện cùng SP 2 lần chỉ 1 request ảnh', () => {
    const url = '/api/products/5/image?size=thumb&v=abc';
    const a = setup((h) => h.url.set(url));
    ctrl.expectOne(url).flush(new Blob(['x']));
    a.f.detectChanges();
    expect(a.img()).not.toBeNull();
    const b = TestBed.createComponent(Host);
    b.componentInstance.url.set(url);
    b.detectChanges();
    ctrl.expectNone(url);
  });
});
