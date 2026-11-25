import { HttpClient } from '@angular/common/http';
import { Component, effect, inject, input, signal } from '@angular/core';

const cache = new Map<string, string>();

/** Ảnh sản phẩm lấy qua HttpClient (có JWT); chưa có ảnh hoặc lỗi thì hiện hình mẫu. */
@Component({
  selector: 'app-product-image',
  template: `
    @if (src(); as s) {
      <img [src]="s" [alt]="alt()" [style.width.px]="size()" [style.height.px]="size()" />
    } @else {
      <span class="ph" [style.width.px]="size()" [style.height.px]="size()" [style.font-size.px]="size() / 2.5"><i class="pi pi-image" aria-hidden="true"></i></span>
    }
  `,
  styles: `
    :host { display: inline-flex; }
    img { object-fit: cover; border-radius: 8px; border: 1px solid var(--app-border); background: #fff; }
    .ph { display: inline-flex; align-items: center; justify-content: center; border-radius: 8px; background: var(--app-surface-2, #f1ede6); color: var(--app-text-muted); }
  `,
})
export class ProductImage {
  private http = inject(HttpClient);
  url = input<string | null | undefined>(null);
  size = input(40);
  alt = input('');
  src = signal<string | null>(null);

  constructor() {
    effect((onCleanup) => {
      const u = this.url();
      this.src.set(u ? (cache.get(u) ?? null) : null);
      if (!u || cache.has(u)) return;
      const sub = this.http.get(u, { responseType: 'blob' }).subscribe({
        next: (b) => {
          const o = URL.createObjectURL(b);
          cache.set(u, o);
          this.src.set(o);
        },
        error: () => this.src.set(null),
      });
      onCleanup(() => sub.unsubscribe());
    });
  }
}
