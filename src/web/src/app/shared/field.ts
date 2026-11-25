import { Component, input } from '@angular/core';

/** Nhãn + ô nhập + gợi ý + lỗi dưới ô */
@Component({
  selector: 'app-field',
  template: `
    <div class="field">
      <label [attr.for]="for()">{{ label() }}</label>
      <ng-content />
      @if (error()) { <span class="error" role="alert">{{ error() }}</span> }
      @else if (hint()) { <span class="hint">{{ hint() }}</span> }
    </div>
  `,
})
export class Field {
  label = input.required<string>();
  for = input<string>();
  error = input<string | null>(null);
  hint = input<string>();
}
