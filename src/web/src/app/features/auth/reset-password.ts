import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { PasswordModule } from 'primeng/password';
import { applyFieldErrors, fieldError, toProblem } from '../../core/problem';
import { matchPasswords, passwordRule } from '../../core/validators';
import { Field } from '../../shared/field';

@Component({
  selector: 'app-reset-password',
  imports: [ReactiveFormsModule, RouterLink, ButtonModule, PasswordModule, MessageModule, Field],
  template: `
    <div class="auth-page">
      <form class="auth-card" [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <div class="brand"><i class="pi pi-shop" aria-hidden="true"></i> Quản lý cửa hàng tạp hóa</div>
        <h1>Đặt lại mật khẩu</h1>
        @if (invalidLink()) {
          <p-message severity="error">Liên kết đã hết hạn hoặc đã được sử dụng.</p-message>
          <p-button label="Yêu cầu liên kết mới" routerLink="/quen-mat-khau" [fluid]="true" />
        } @else {
          @if (error()) { <p-message severity="error">{{ error() }}</p-message> }
          <app-field label="Mật khẩu mới" for="newPassword" [error]="err('newPassword')" hint="Tối thiểu 8 ký tự, có chữ và số.">
            <p-password inputId="newPassword" formControlName="newPassword" [feedback]="false" [toggleMask]="true" autocomplete="new-password" />
          </app-field>
          <app-field label="Nhập lại mật khẩu" for="confirmPassword" [error]="err('confirmPassword')">
            <p-password inputId="confirmPassword" formControlName="confirmPassword" [feedback]="false" [toggleMask]="true" autocomplete="new-password" />
          </app-field>
          <p-button type="submit" label="Đặt mật khẩu" [loading]="loading()" [fluid]="true" size="large" />
        }
      </form>
    </div>
  `,
})
export class ResetPassword {
  private http = inject(HttpClient);
  private router = inject(Router);
  private toast = inject(MessageService);
  // Liên kết dạng /dat-lai-mat-khau?token=... (backend T-206 chốt định dạng)
  private token = inject(ActivatedRoute).snapshot.queryParamMap.get('token');

  form = inject(FormBuilder).nonNullable.group(
    {
      newPassword: ['', [Validators.required, passwordRule]],
      confirmPassword: ['', Validators.required],
    },
    { validators: matchPasswords('newPassword', 'confirmPassword') },
  );
  loading = signal(false);
  error = signal<string | null>(null);
  invalidLink = signal(!this.token);
  err = (n: string) => fieldError(this.form, n);

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.loading()) return;
    this.loading.set(true);
    this.error.set(null);
    this.http.post('/api/auth/reset-password', { token: this.token, ...this.form.getRawValue() }).subscribe({
      next: () => {
        this.toast.add({ severity: 'success', summary: 'Đã đặt lại mật khẩu', detail: 'Vui lòng đăng nhập bằng mật khẩu mới.' });
        void this.router.navigate(['/dang-nhap']);
      },
      error: (e) => {
        this.loading.set(false);
        const p = toProblem(e);
        if (p.status === 422 && applyFieldErrors(this.form, p)) return;
        if (p.code === 'RESET_TOKEN_INVALID') this.invalidLink.set(true);
        else this.error.set(p.detail ?? null);
      },
    });
  }
}
