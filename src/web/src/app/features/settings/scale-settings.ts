import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { AuthService } from '../../core/auth.service';
import { VndPipe } from '../../core/format';
import { toProblem } from '../../core/problem';
import { Field } from '../../shared/field';
import { ScaleSettingsService, scaleExample } from './scale-settings.service';

@Component({
  selector: 'app-scale-settings',
  imports: [FormsModule, RouterLink, ButtonModule, MessageModule, SelectModule, ToggleSwitchModule, Field, VndPipe],
  templateUrl: './scale-settings.html',
  styles: ['.card { max-width: 640px; } code { font-size: 15px; font-weight: 600; }'],
})
export class ScaleSettings {
  private svc = inject(ScaleSettingsService);
  private toast = inject(MessageService);
  private auth = inject(AuthService);

  readonly prefixes = Array.from({ length: 10 }, (_, i) => String(20 + i));
  readonly units = [
    { label: '1 đ', value: 1 },
    { label: '10 đ', value: 10 },
    { label: '100 đ', value: 100 },
  ];
  readonly readOnly = computed(() => this.auth.store()?.isActive === false);

  enabled = signal(false);
  prefix = signal('20');
  unit = signal<number>(1);
  loading = signal(true);
  saving = signal(false);
  loadError = signal<string | null>(null);
  formError = signal<string | null>(null);
  example = computed(() => scaleExample(this.prefix(), this.unit()));

  constructor() {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.svc.load().subscribe({
      next: (s) => {
        this.enabled.set(s.scaleEnabled);
        this.prefix.set(s.scalePrefix);
        this.unit.set(s.scalePriceUnit);
        this.loading.set(false);
      },
      error: (e) => {
        this.loading.set(false);
        this.loadError.set(toProblem(e).detail ?? null);
      },
    });
  }

  save(): void {
    if (this.saving()) return;
    this.saving.set(true);
    this.formError.set(null);
    this.svc.save({ scaleEnabled: this.enabled(), scalePrefix: this.prefix(), scalePriceUnit: this.unit() as 1 | 10 | 100 }).subscribe({
      next: () => {
        this.saving.set(false);
        this.toast.add({ severity: 'success', summary: 'Đã lưu cài đặt mã cân' });
      },
      error: (e) => {
        this.saving.set(false);
        const p = toProblem(e);
        this.formError.set(Object.values(p.errors ?? {})[0]?.[0] ?? p.detail ?? null);
      },
    });
  }
}
