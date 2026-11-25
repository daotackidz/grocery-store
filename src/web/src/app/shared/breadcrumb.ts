import { Component, input } from '@angular/core';

/** Breadcrumb + dòng mô tả dưới (W20, W21) */
@Component({
  selector: 'app-breadcrumb',
  template: `
    <nav class="crumb" aria-label="Đường dẫn">
      @for (t of trail(); track t; let last = $last) {
        <span [class.cur]="last">{{ t }}</span>
        @if (!last) { <span class="sep" aria-hidden="true">/</span> }
      }
    </nav>
  `,
  styles: `
    .crumb { display: flex; gap: 6px; font-size: 13px; color: var(--app-text-muted); margin-bottom: 4px; }
    .cur { color: var(--app-text-secondary); }
  `,
})
export class Breadcrumb {
  trail = input.required<string[]>();
}
