import { Component, input, model, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';

export interface RangePreset {
  key: string;
  label: string;
  hours: number;
}

export const CUSTOM_RANGE = 'custom';

const pad = (n: number) => n.toString().padStart(2, '0');

/** Khoảng [from, to] cho preset: mode 'date' theo ngày VN (yyyy-MM-dd), 'datetime' theo giờ máy (datetime-local, `to` rỗng = đến hiện tại) */
export function presetRange(hours: number, mode: 'date' | 'datetime'): { from: string; to: string } {
  if (mode === 'date') {
    const vn = (ms: number) => new Date(ms + 7 * 3600_000).toISOString().slice(0, 10);
    return { from: vn(Date.now() - hours * 3600_000), to: vn(Date.now()) };
  }
  const d = new Date(Date.now() - hours * 3600_000);
  return { from: `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`, to: '' };
}

/** Ô chọn khoảng thời gian dạng preset, có tùy chọn "Tự chọn" hiện 2 ô ngày */
@Component({
  selector: 'app-range-select',
  imports: [FormsModule, InputTextModule, SelectModule],
  template: `
    <p-select [options]="options()" optionLabel="label" optionValue="key" [ngModel]="preset()" (ngModelChange)="pick($event)" ariaLabel="Khoảng thời gian" />
    @if (preset() === custom) {
      <input pInputText [type]="mode() === 'date' ? 'date' : 'datetime-local'" aria-label="Từ" [ngModel]="from()" (ngModelChange)="from.set($event); changed.emit()" />
      <input pInputText [type]="mode() === 'date' ? 'date' : 'datetime-local'" aria-label="Đến" [ngModel]="to()" (ngModelChange)="to.set($event); changed.emit()" />
    }
  `,
  styles: `:host { display: inline-flex; gap: 8px; align-items: center; flex-wrap: wrap; }`,
})
export class RangeSelect {
  readonly custom = CUSTOM_RANGE;
  presets = input.required<RangePreset[]>();
  mode = input<'date' | 'datetime'>('date');
  preset = model.required<string>();
  from = model('');
  to = model('');
  changed = output<void>();

  options = () => [...this.presets(), { key: CUSTOM_RANGE, label: 'Tự chọn', hours: 0 }];

  pick(key: string): void {
    this.preset.set(key);
    const p = this.presets().find((x) => x.key === key);
    if (p) {
      const r = presetRange(p.hours, this.mode());
      this.from.set(r.from);
      this.to.set(r.to);
    }
    this.changed.emit();
  }
}
