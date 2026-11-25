import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { PasswordModule } from 'primeng/password';
import { SelectModule } from 'primeng/select';
import { SelectButtonModule } from 'primeng/selectbutton';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Role } from '../../core/models';
import { applyFieldErrors, fieldError, toList, toProblem } from '../../core/problem';
import { passwordRule } from '../../core/validators';
import { Field } from '../../shared/field';
import { AdminStore } from './stores';

interface StoreAdmin {
  userId: number;
  fullName: string;
  username: string;
  email: string;
  role: Role;
  status: 'Active' | 'Locked';
}

@Component({
  selector: 'app-store-admins',
  imports: [ReactiveFormsModule, FormsModule, RouterLink, ButtonModule, DialogModule, InputTextModule, MessageModule, PasswordModule,
    SelectModule, SelectButtonModule, TableModule, TagModule, Field],
  templateUrl: './store-admins.html',
})
export class StoreAdmins {
  private http = inject(HttpClient);
  private fb = inject(FormBuilder);
  private toast = inject(MessageService);
  private confirm = inject(ConfirmationService);
  private id = inject(ActivatedRoute).snapshot.paramMap.get('id');
  private base = `/api/admin/stores/${this.id}`;

  store = signal<AdminStore | null>(null);
  items = signal<StoreAdmin[]>([]);
  loading = signal(true);
  loadError = signal<string | null>(null);
  isLast = computed(() => this.items().length <= 1);

  // Số SuperAdmin hoạt động toàn hệ thống, do API trả về (activeSuperAdminCount)
  superActiveCount = signal(0);
  activeCount = computed(() => this.items().filter((a) => a.status === 'Active').length);
  /** Lý do không thể khóa; null nếu được phép */
  blockReason(a: StoreAdmin): string | null {
    return this.superBlock(a) ?? (a.status === 'Active' && this.activeCount() <= 1 ? 'Đây là quản trị viên hoạt động cuối cùng của cửa hàng' : null);
  }
  /** Lý do không thể hạ quyền SuperAdmin */
  roleBlockReason(a: StoreAdmin): string | null {
    return this.superBlock(a);
  }
  private superBlock(a: StoreAdmin): string | null {
    return a.role === 'SuperAdmin' && a.status === 'Active' && this.superActiveCount() <= 1
      ? 'Hệ thống phải còn ít nhất một SuperAdmin hoạt động.'
      : null;
  }

  toggleLock(a: StoreAdmin): void {
    const lock = a.status === 'Active';
    this.confirmAction(
      lock ? 'Khóa tài khoản' : 'Mở khóa tài khoản',
      lock ? `Khóa "${a.fullName}"? Tài khoản sẽ bị đăng xuất và không đăng nhập được.` : `Mở khóa "${a.fullName}"?`,
      lock ? 'Khóa' : 'Mở khóa', lock,
      () => this.http.post(`/api/admin/users/${a.userId}/${lock ? 'lock' : 'unlock'}`, {}),
      lock ? 'Đã khóa tài khoản' : 'Đã mở khóa tài khoản',
    );
  }

  changeRole(a: StoreAdmin): void {
    const role: Role = a.role === 'SuperAdmin' ? 'Admin' : 'SuperAdmin';
    this.confirmAction(
      'Đổi vai trò',
      `Đổi "${a.fullName}" thành ${role}?`, 'Đổi vai trò', role === 'Admin',
      () => this.http.put(`/api/admin/users/${a.userId}/role`, { role }),
      'Đã đổi vai trò',
    );
  }

  private confirmAction(header: string, message: string, acceptLabel: string, danger: boolean,
    call: () => ReturnType<HttpClient['post']>, ok: string): void {
    this.confirm.confirm({
      header, message, acceptLabel, rejectLabel: 'Hủy',
      acceptButtonProps: { severity: danger ? 'danger' : 'primary' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () =>
        call().subscribe({
          next: () => {
            this.toast.add({ severity: 'success', summary: ok });
            this.load();
          },
          error: (e) => this.toast.add({ severity: 'error', summary: 'Thao tác thất bại', detail: toProblem(e).detail }),
        }),
    });
  }

  dialog = signal(false);
  mode = signal<'existing' | 'new'>('existing');
  modes = [{ label: 'Chọn Admin có sẵn', value: 'existing' }, { label: 'Tạo mới', value: 'new' }];
  roles = [{ label: 'Admin', value: 'Admin' }, { label: 'SuperAdmin', value: 'SuperAdmin' }];
  saving = signal(false);
  formError = signal<string | null>(null);

  form = this.fb.nonNullable.group({
    username: ['', Validators.required],
    fullName: [''],
    email: [''],
    password: [''],
    role: ['Admin' as Role],
  });
  err = (n: string) => fieldError(this.form, n);

  constructor() {
    this.http.get<AdminStore[] | { items: AdminStore[] }>('/api/admin/stores').subscribe({
      next: (r) => this.store.set(toList(r).find((s) => String(s.id) === this.id) ?? null),
      error: () => undefined,
    });
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.http.get<{ items: StoreAdmin[]; activeSuperAdminCount: number }>(`${this.base}/admins`).subscribe({
      next: (r) => {
        this.items.set(r.items);
        this.superActiveCount.set(r.activeSuperAdminCount);
        this.loading.set(false);
      },
      error: (e) => {
        this.loading.set(false);
        this.loadError.set(toProblem(e).detail ?? null);
      },
    });
  }

  open(): void {
    this.form.reset({ role: 'Admin' });
    this.setMode('existing');
    this.formError.set(null);
    this.dialog.set(true);
  }

  setMode(m: 'existing' | 'new'): void {
    this.mode.set(m);
    const c = this.form.controls;
    const isNew = m === 'new';
    for (const k of [c.fullName, c.email, c.password]) {
      k.setValidators(isNew ? [Validators.required] : []);
      k.updateValueAndValidity();
    }
    c.email.addValidators(Validators.email);
    c.password.addValidators(passwordRule);
  }

  save(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.saving()) return;
    const v = this.form.getRawValue();
    const body = this.mode() === 'existing' ? { username: v.username.trim() } : { ...v, username: v.username.trim() };
    this.saving.set(true);
    this.formError.set(null);
    this.http.post(`${this.base}/admins`, body).subscribe({
      next: () => {
        this.saving.set(false);
        this.dialog.set(false);
        this.toast.add({ severity: 'success', summary: 'Đã thêm quản trị viên' });
        this.load();
      },
      error: (e) => {
        this.saving.set(false);
        const p = toProblem(e);
        if (!applyFieldErrors(this.form, p)) this.formError.set(p.detail ?? null);
      },
    });
  }

  remove(a: StoreAdmin): void {
    this.confirm.confirm({
      header: 'Gỡ quản trị viên',
      message: `Gỡ "${a.fullName}" (${a.username}) khỏi cửa hàng này?`,
      acceptLabel: 'Gỡ',
      rejectLabel: 'Hủy',
      acceptButtonProps: { severity: 'danger' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () =>
        this.http.delete(`${this.base}/admins/${a.userId}`).subscribe({
          next: () => {
            this.toast.add({ severity: 'success', summary: 'Đã gỡ quản trị viên' });
            this.load();
          },
          error: (e) => this.toast.add({ severity: 'error', summary: 'Không gỡ được', detail: toProblem(e).detail }),
        }),
    });
  }
}
