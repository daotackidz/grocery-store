import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';

export interface ScaleSettings {
  scaleEnabled: boolean;
  scalePrefix: string;
  scalePriceUnit: 1 | 10 | 100;
}

/** Cấu hình mã cân của cửa hàng đang chọn (W23; W09 dùng để ẩn/hiện ô Mã hàng cân) */
@Injectable({ providedIn: 'root' })
export class ScaleSettingsService {
  private http = inject(HttpClient);
  readonly settings = signal<ScaleSettings | null>(null);

  load(): Observable<ScaleSettings> {
    return this.http.get<ScaleSettings>('/api/stores/current/scale-settings').pipe(tap((s) => this.settings.set(s)));
  }

  save(body: ScaleSettings): Observable<ScaleSettings> {
    return this.http.put<ScaleSettings>('/api/stores/current/scale-settings', body).pipe(tap((s) => this.settings.set(s)));
  }
}

/** Ví dụ tem 45.000 đ, mã hàng 00123: 2 số tiền tố + 5 số mã + 5 số thành tiền + 1 số kiểm tra (EAN-13) */
export function scaleExample(prefix: string, unit: number): { barcode: string; amount: number } {
  const amount = 45000;
  const body = `${prefix}00123${String(amount / unit).padStart(5, '0')}`;
  const sum = [...body].reduce((s, c, i) => s + Number(c) * (i % 2 === 0 ? 1 : 3), 0);
  return { barcode: body + ((10 - (sum % 10)) % 10), amount };
}
