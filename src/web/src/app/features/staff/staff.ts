import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormGroup, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { PasswordModule } from 'primeng/password';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { AuthService } from '../../core/auth.service';
import { applyFieldErrors, fieldError, toList, toProblem } from '../../core/problem';
import { passwordRule } from '../../core/validators';
import { Field } from '../../shared/field';

interface StaffMember {
  id: number;
  username: string;
  fullName: string;
  status: 'Active' | 'Locked';
  canManageProducts: boolean;
}

type DialogKind = 'edit' | 'reset' | 'transfer' | null;

@Component({
  selector: 'app-staff',
  imports: [ReactiveFormsModule, FormsModule, ButtonModule, DialogModule, InputTextModule, MessageModule, PasswordModule,
    SelectModule, TableModule, TagModule, ToggleSwitchModule, Field],
  templateUrl: './staff.html',
})
export class Staff {
  private http = inject(HttpClient);
  private fb = inject(FormBuilder);
  private toast = inject(MessageService);
  private confirm = inject(ConfirmationService);
  private auth = inject(AuthService);

  items = signal<StaffMember[]>([]);
  loading = signal(true);
  loadError = signal<string | null>(null);
  readOnly = computed(() => this.auth.store()?.isActive === false);

  kind = signal<DialogKind>(null);
  target = signal<StaffMember | null>(null); // null khi thêm mới
  adding = signal(false);
  saving = signal(false);
  formError = signal<string | null>(null);
  destId = signal<number | null>(null);
  // Cửa hàng đích: cửa hàng mình quản lý, trừ hiện tại; cửa hàng ngưng bị mờ
  destinations = computed(() =>
    this.auth.stores().filter((s) => s.id !== this.auth.store()?.id).map((s) => ({ ...s, disabled: !s.isActive, label: s.isActive ? `${s.name} · ${s.storeCode}` : `${s.name} · ${s.storeCode} (ngưng)` })),
  );

  form = this.fb.nonNullable.group({
    fullName: ['', Validators.required],
    username: ['', Validators.required],
    password: ['', [Validators.required, passwordRule]],
    canManageProducts: [false],
  });
  resetForm = this.fb.nonNullable.group({ password: ['', [Validators.required, passwordRule]] });
  err = (n: string) => fieldError(this.form, n);
  resetErr = () => fieldError(this.resetForm, 'password');

  constructor() {
    this.load();
    this.auth.loadMe().subscribe({ error: () => undefined });
  }

  load(): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.http.get<StaffMember[] | { items: StaffMember[] }>('/api/staff?pageSize=100').subscribe({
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

  openAdd(): void {
    this.target.set(null);
    this.form.reset({ canManageProducts: false });
    this.form.controls.username.enable();
    this.form.controls.password.enable();
    this.formError.set(null);
    this.kind.set('edit');
  }

  openEdit(s: StaffMember): void {
    this.target.set(s);
    this.form.reset({ fullName: s.fullName, username: s.username, password: '', canManageProducts: s.canManageProducts });
    this.form.controls.username.disable();
    this.form.controls.password.disable();
    this.formError.set(null);
    this.kind.set('edit');
  }

  openReset(s: StaffMember): void {
    this.target.set(s);
    this.resetForm.reset();
    this.formError.set(null);
    this.kind.set('reset');
  }

  openTransfer(s: StaffMember): void {
    this.target.set(s);
    this.destId.set(null);
    this.formError.set(null);
    this.kind.set('transfer');
  }

  close(): void {
    this.kind.set(null);
  }

  saveEdit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.saving()) return;
    const v = this.form.getRawValue();
    const t = this.target();
    const req = t
      ? this.http.put(`/api/staff/${t.id}`, { fullName: v.fullName.trim(), canManageProducts: v.canManageProducts })
      : this.http.post('/api/staff', { ...v, fullName: v.fullName.trim(), username: v.username.trim() });
    this.submit(req, this.form, t ? 'Đã cập nhật nhân viên' : 'Đã thêm nhân viên');
  }

  saveReset(): void {
    this.resetForm.markAllAsTouched();
    const t = this.target();
    if (this.resetForm.invalid || this.saving() || !t) return;
    this.submit(this.http.post(`/api/staff/${t.id}/reset-password`, this.resetForm.getRawValue()), this.resetForm, 'Đã đặt lại mật khẩu');
  }

  saveTransfer(): void {
    const t = this.target();
    const dest = this.destId();
    if (!t || !dest || this.saving()) return;
    this.submit(this.http.post(`/api/staff/${t.id}/transfer`, { targetStoreId: dest }), null, 'Đã chuyển nhân viên sang cửa hàng khác');
  }

  private submit(req: ReturnType<HttpClient['post']>, form: FormGroup | null, ok: string): void {
    this.saving.set(true);
    this.formError.set(null);
    req.subscribe({
      next: () => {
        this.saving.set(false);
        this.close();
        this.toast.add({ severity: 'success', summary: ok });
        this.load();
      },
      error: (e) => {
        this.saving.set(false);
        const p = toProblem(e);
        if (!form || !applyFieldErrors(form, p)) this.formError.set(p.detail ?? null);
      },
    });
  }

  togglePermission(s: StaffMember, value: boolean): void {
    this.http.put(`/api/staff/${s.id}`, { fullName: s.fullName, canManageProducts: value }).subscribe({
      next: () => this.items.update((l) => l.map((x) => (x.id === s.id ? { ...x, canManageProducts: value } : x))),
      error: (e) => {
        this.toast.add({ severity: 'error', summary: 'Không cập nhật được quyền', detail: toProblem(e).detail });
        this.load();
      },
    });
  }

  toggleLock(s: StaffMember): void {
    const lock = s.status === 'Active';
    this.confirm.confirm({
      header: lock ? 'Khóa tài khoản' : 'Mở khóa tài khoản',
      message: lock ? `Khóa "${s.fullName}"? Nhân viên sẽ bị đăng xuất và không đăng nhập được.` : `Mở khóa "${s.fullName}"?`,
      acceptLabel: lock ? 'Khóa' : 'Mở khóa',
      rejectLabel: 'Hủy',
      acceptButtonProps: { severity: lock ? 'danger' : 'primary' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () =>
        this.http.post(`/api/staff/${s.id}/${lock ? 'lock' : 'unlock'}`, {}).subscribe({
          next: () => {
            this.toast.add({ severity: 'success', summary: lock ? 'Đã khóa tài khoản' : 'Đã mở khóa tài khoản' });
            this.load();
          },
          error: (e) => this.toast.add({ severity: 'error', summary: 'Thao tác thất bại', detail: toProblem(e).detail }),
        }),
    });
  }
}
