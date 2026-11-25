import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { applyFieldErrors, fieldError, toProblem } from '../../core/problem';
import { Field } from '../../shared/field';

@Component({
  selector: 'app-forgot-password',
  imports: [ReactiveFormsModule, RouterLink, ButtonModule, InputTextModule, MessageModule, Field],
  template: `
    <div class="auth-page">
      <form class="auth-card" [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <div class="brand"><i class="pi pi-shop" aria-hidden="true"></i> Quản lý cửa hàng tạp hóa</div>
        <h1>Quên mật khẩu</h1>
        @if (sent()) {
          <p-message severity="success">Nếu email tồn tại, chúng tôi đã gửi liên kết đặt lại mật khẩu. Liên kết có hiệu lực 30 phút.</p-message>
          <p-button label="Quay lại đăng nhập" icon="pi pi-arrow-left" routerLink="/dang-nhap" [fluid]="true" />
        } @else {
          @if (error()) { <p-message severity="error">{{ error() }}</p-message> }
          <app-field label="Email" for="email" [error]="err('email')" hint="Nhập email của tài khoản quản trị.">
            <input pInputText id="email" type="email" formControlName="email" placeholder="VD: an@example.com" autocomplete="email" />
          </app-field>
          <p-button type="submit" label="Gửi liên kết" [loading]="loading()" [fluid]="true" size="large" />
          <a routerLink="/dang-nhap">Quay lại đăng nhập</a>
        }
      </form>
    </div>
  `,
})
export class ForgotPassword {
  private http = inject(HttpClient);
  form = inject(FormBuilder).nonNullable.group({ email: ['', [Validators.required, Validators.email]] });
  loading = signal(false);
  sent = signal(false);
  error = signal<string | null>(null);
  err = (n: string) => fieldError(this.form, n);

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.loading()) return;
    this.loading.set(true);
    this.error.set(null);
    this.http.post('/api/auth/forgot-password', { email: this.form.getRawValue().email.trim() }).subscribe({
      next: () => this.sent.set(true),
      error: (e) => {
        this.loading.set(false);
        const p = toProblem(e);
        if (!applyFieldErrors(this.form, p)) this.error.set(p.detail ?? null);
      },
    });
  }
}
