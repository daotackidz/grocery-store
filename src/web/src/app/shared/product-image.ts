import { HttpClient } from '@angular/common/http';
import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';

/** Đệm chỉ cho chế độ ổ đĩa (đường dẫn tương đối, tải qua HttpClient kèm JWT); không dùng cho link SAS. */
const cache = new Map<string, string>();

interface ImageLink {
  imageUrl: string | null;
  thumbUrl: string | null;
}

const isAbsolute = (u: string) => /^https?:\/\//i.test(u);

/**
 * Ô ảnh sản phẩm (03 mục 3.3). Link tuyệt đối (SAS Azure) gắn thẳng vào img, không qua HttpClient;
 * lỗi thì lấy link mới đúng 1 lần. Đường dẫn tương đối (ổ đĩa) tải qua HttpClient có JWT.
 */
@Component({
  selector: 'app-product-image',
  template: `
    @if (state() === 'image') {
      <img [src]="src()" [alt]="alt()" [style.width.px]="size()" [style.height.px]="size()" [attr.loading]="lazy() ? 'lazy' : null" (error)="onImgError()" />
    } @else if (state() === 'loading') {
      <span class="ph loading" role="img" aria-label="Đang tải ảnh" [style.width.px]="size()" [style.height.px]="size()"></span>
    } @else {
      <span
        class="ph"
        [class.missing]="state() === 'missing'"
        [class.retry]="retryable() && state() === 'missing'"
        role="img"
        [attr.aria-label]="label()"
        [attr.title]="label()"
        [style.width.px]="size()"
        [style.height.px]="size()"
        (click)="retry()"
      >
        <i class="pi" [class.pi-image]="state() === 'empty'" [class.pi-wifi]="state() === 'missing'" [style.font-size.px]="size() >= 96 ? 32 : 16" aria-hidden="true"></i>
        <span class="txt" [class.small]="size() < 96">{{ label() }}</span>
      </span>
    }
  `,
  styles: `
    :host { display: inline-flex; }
    img { object-fit: cover; border-radius: 6px; border: 1px solid var(--app-border); background: #fff; }
    .ph { display: inline-flex; flex-direction: column; align-items: center; justify-content: center; gap: 2px; box-sizing: border-box; padding: 2px; text-align: center; border-radius: 6px; background: #f0eee6; border: 1px solid var(--app-border); color: #5e5d59; }
    .ph.missing { border: 1px dashed #b0aea5; }
    .ph.retry { cursor: pointer; }
    .ph.loading { animation: shimmer 1.6s ease-in-out infinite; }
    .txt { font-size: 12px; line-height: 1.2; }
    .txt.small { font-size: 10px; }
    @keyframes shimmer { 50% { opacity: 0.5; } }
    @media (prefers-reduced-motion: reduce) { .ph.loading { animation: none; } }
  `,
})
export class ProductImage {
  private http = inject(HttpClient);
  url = input<string | null | undefined>(null);
  productId = input<number | null | undefined>(null);
  /** Có ảnh nhưng nằm ở kho không còn bật (UC31-19) */
  unavailable = input<boolean | null | undefined>(false);
  /** Ảnh lớn (imageUrl) hay ảnh nhỏ (thumbUrl) khi lấy link mới */
  full = input(false);
  size = input(40);
  alt = input('');

  src = signal<string | null>(null);
  private failed = signal(false);
  private loading = signal(false);
  private attempt = signal(0);
  private refreshed = false;

  lazy = computed(() => this.size() < 96);
  retryable = computed(() => this.size() >= 96);
  state = computed<'image' | 'loading' | 'empty' | 'missing'>(() => {
    if (this.src() && !this.failed()) return 'image';
    if (this.loading()) return 'loading';
    if (this.failed() || this.unavailable()) return 'missing';
    return this.url() ? 'loading' : 'empty';
  });
  label = computed(() => (this.state() === 'empty' ? 'Chưa có ảnh' : 'Không có ảnh'));

  constructor() {
    effect((onCleanup) => {
      const u = this.url();
      this.attempt();
      untracked(() => {
        this.failed.set(false);
        this.loading.set(false);
        this.refreshed = false;
      });
      if (!u) {
        this.src.set(null);
        return;
      }
      if (isAbsolute(u)) {
        this.src.set(u);
        return;
      }
      this.src.set(cache.get(u) ?? null);
      if (cache.has(u)) return;
      this.loading.set(true);
      const sub = this.http.get(u, { responseType: 'blob' }).subscribe({
        next: (b) => {
          const o = URL.createObjectURL(b);
          cache.set(u, o);
          this.loading.set(false);
          this.src.set(o);
        },
        error: () => {
          this.loading.set(false);
          this.failed.set(true);
        },
      });
      onCleanup(() => sub.unsubscribe());
    });
  }

  onImgError(): void {
    const u = this.url();
    if (!u || !isAbsolute(u) || this.refreshed) {
      this.failed.set(true);
      return;
    }
    this.refresh();
  }

  /** Chạm ô lớn đang "Không có ảnh": thử lại im lặng, tối đa 1 lần lấy link mới + 1 lần tải */
  retry(): void {
    if (!this.retryable() || this.state() !== 'missing') return;
    const u = this.url();
    if ((u && isAbsolute(u)) || (this.unavailable() && !u)) {
      this.refreshed = false;
      this.refresh();
    } else {
      this.attempt.update((n) => n + 1);
    }
  }

  private refresh(): void {
    const id = this.productId();
    this.refreshed = true;
    if (id == null) {
      this.failed.set(true);
      return;
    }
    this.loading.set(true);
    this.http.get<ImageLink>(`/api/products/${id}/image/link`).subscribe({
      next: (r) => {
        const next = this.full() ? r.imageUrl : r.thumbUrl;
        this.loading.set(false);
        if (next && isAbsolute(next)) {
          this.failed.set(false);
          this.src.set(next);
        } else {
          this.failed.set(true);
        }
      },
      error: () => {
        this.loading.set(false);
        this.failed.set(true);
      },
    });
  }
}
