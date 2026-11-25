import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { STORE_COLORS } from '../../core/models';
import { applyFieldErrors, fieldError, toList, toProblem } from '../../core/problem';
import { Field } from '../../shared/field';

export interface AdminStore {
  id: number;
  storeCode: string;
  name: string;
  color: string;
  address: string | null;
  phone: string | null;
  isActive: boolean;
  adminCount: number;
}

@Component({
  selector: 'app-stores',
  imports: [ReactiveFormsModule, RouterLink, ButtonModule, DialogModule, InputTextModule, MessageModule, TableModule, TagModule, Field],
  templateUrl: './stores.html',
})
export class Stores {
  private http = inject(HttpClient);
  private fb = inject(FormBuilder);
  private toast = inject(MessageService);
  private confirm = inject(ConfirmationService);

  readonly colors = STORE_COLORS;
  items = signal<AdminStore[]>([]);
  loading = signal(true);
  loadError = signal<string | null>(null);
  dialog = signal(false);
  editing = signal<AdminStore | null>(null);
  saving = signal(false);
  formError = signal<string | null>(null);
  color = signal(STORE_COLORS[0]);

  form = this.fb.nonNullable.group({
    name: ['', Validators.required],
    storeCode: ['', [Validators.required, Validators.pattern(/^[A-Z0-9]{2,10}$/)]],
    address: [''],
    phone: [''],
  });
  err = (n: string) => fieldError(this.form, n);

  constructor() {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.http.get<AdminStore[] | { items: AdminStore[] }>('/api/admin/stores').subscribe({
      next: (r) => {
        this.items.set(toList(r));
        this.loading.set(false);
      },
      error: (e) => {
        this.loading.set(false);
        this.loadError.set(toProblem(e).detail ?? null);
      },
    });
  }

  open(s: AdminStore | null): void {
    this.editing.set(s);
    this.formError.set(null);
    this.form.reset({ name: s?.name ?? '', storeCode: s?.storeCode ?? '', address: s?.address ?? '', phone: s?.phone ?? '' });
    // Mã cửa hàng bất biến sau khi tạo
    if (s) this.form.controls.storeCode.disable();
    else this.form.controls.storeCode.enable();
    this.color.set(s?.color ?? STORE_COLORS[0]);
    this.dialog.set(true);
  }

  upper(): void {
    const c = this.form.controls.storeCode;
    c.setValue(c.value.toUpperCase().replace(/[^A-Z0-9]/g, ''), { emitEvent: false });
  }

  save(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.saving()) return;
    const v = this.form.getRawValue();
    const body = { name: v.name.trim(), color: this.color(), address: v.address.trim() || null, phone: v.phone.trim() || null };
    const edit = this.editing();
    this.saving.set(true);
    this.formError.set(null);
    const req = edit
      ? this.http.put(`/api/admin/stores/${edit.id}`, body)
      : this.http.post('/api/admin/stores', { ...body, storeCode: v.storeCode });
    req.subscribe({
      next: () => {
        this.saving.set(false);
        this.dialog.set(false);
        this.toast.add({ severity: 'success', summary: edit ? 'Đã cập nhật cửa hàng' : 'Đã thêm cửa hàng' });
        this.load();
      },
      error: (e) => {
        this.saving.set(false);
        const p = toProblem(e);
        if (!applyFieldErrors(this.form, p)) this.formError.set(p.detail ?? null);
      },
    });
  }

  toggleActive(s: AdminStore): void {
    const stop = s.isActive;
    this.confirm.confirm({
      header: stop ? 'Ngưng hoạt động cửa hàng' : 'Mở lại hoạt động cửa hàng',
      message: stop
        ? `Ngưng "${s.name}"? Nhân viên của cửa hàng sẽ không đăng nhập được; quản trị viên vẫn xem được dữ liệu.`
        : `Mở lại "${s.name}"?`,
      acceptLabel: stop ? 'Ngưng hoạt động' : 'Mở lại',
      rejectLabel: 'Hủy',
      acceptButtonProps: { severity: stop ? 'danger' : 'primary' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () =>
        this.http.post(`/api/admin/stores/${s.id}/${stop ? 'deactivate' : 'activate'}`, {}).subscribe({
          next: () => {
            this.toast.add({ severity: 'success', summary: stop ? 'Đã ngưng hoạt động' : 'Đã mở lại hoạt động' });
            this.load();
          },
          error: (e) => this.toast.add({ severity: 'error', summary: 'Thao tác thất bại', detail: toProblem(e).detail }),
        }),
    });
  }
}
