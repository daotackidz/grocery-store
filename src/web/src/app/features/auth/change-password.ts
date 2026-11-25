import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { PasswordModule } from 'primeng/password';
import { AuthService } from '../../core/auth.service';
import { AuthResponse } from '../../core/models';
import { applyFieldErrors, fieldError, toProblem } from '../../core/problem';
import { matchPasswords, passwordRule } from '../../core/validators';
import { Field } from '../../shared/field';

@Component({
  selector: 'app-change-password',
  imports: [ReactiveFormsModule, ButtonModule, PasswordModule, MessageModule, Field],
  template: `
    <div class="page">
      <div class="page-head"><h1>Đổi mật khẩu</h1></div>
      <form class="card stack" style="max-width: 480px" [formGroup]="form" (ngSubmit)="submit()" novalidate>
        @if (auth.user()?.mustChangePassword) {
          <p-message severity="warn">Bạn cần đổi mật khẩu trước khi tiếp tục sử dụng.</p-message>
        }
        @if (error()) { <p-message severity="error">{{ error() }}</p-message> }
        <app-field label="Mật khẩu hiện tại" for="currentPassword" [error]="err('currentPassword')">
          <p-password inputId="currentPassword" formControlName="currentPassword" [feedback]="false" [toggleMask]="true" autocomplete="current-password" />
        </app-field>
        <app-field label="Mật khẩu mới" for="newPassword" [error]="err('newPassword')">
          <p-password inputId="newPassword" formControlName="newPassword" [feedback]="false" [toggleMask]="true" autocomplete="new-password" />
        </app-field>
        <ul class="rules">
          <li [class.ok]="len()"><i class="pi" [class.pi-check-circle]="len()" [class.pi-circle]="!len()" aria-hidden="true"></i> Tối thiểu 8 ký tự</li>
          <li [class.ok]="letter()"><i class="pi" [class.pi-check-circle]="letter()" [class.pi-circle]="!letter()" aria-hidden="true"></i> Có chữ cái</li>
          <li [class.ok]="digit()"><i class="pi" [class.pi-check-circle]="digit()" [class.pi-circle]="!digit()" aria-hidden="true"></i> Có chữ số</li>
        </ul>
        <app-field label="Nhập lại mật khẩu mới" for="confirmPassword" [error]="err('confirmPassword')">
          <p-password inputId="confirmPassword" formControlName="confirmPassword" [feedback]="false" [toggleMask]="true" autocomplete="new-password" />
        </app-field>
        <p-message severity="info">Các thiết bị khác sẽ bị đăng xuất sau khi đổi mật khẩu.</p-message>
        <div class="form-actions"><p-button type="submit" label="Lưu mật khẩu" [loading]="loading()" /></div>
      </form>
    </div>
  `,
  styles: `
    .rules { list-style: none; margin: -8px 0 0; padding: 0; display: flex; flex-direction: column; gap: 2px; color: var(--app-text-muted); font-size: 12px; }
    .rules .ok { color: #3f6b2e; }
  `,
})
export class ChangePassword {
  private http = inject(HttpClient);
  private toast = inject(MessageService);
  private router = inject(Router);
  readonly auth = inject(AuthService);

  form = inject(FormBuilder).nonNullable.group(
    {
      currentPassword: ['', Validators.required],
      newPassword: ['', [Validators.required, passwordRule]],
      confirmPassword: ['', Validators.required],
    },
    { validators: matchPasswords('newPassword', 'confirmPassword') },
  );
  loading = signal(false);
  error = signal<string | null>(null);
  err = (n: string) => fieldError(this.form, n);
  private pw = () => this.form.controls.newPassword.value;
  len = () => this.pw().length >= 8;
  letter = () => /[A-Za-z]/.test(this.pw());
  digit = () => /\d/.test(this.pw());

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.loading()) return;
    this.loading.set(true);
    this.error.set(null);
    this.http.post<AuthResponse>('/api/account/change-password', this.form.getRawValue()).subscribe({
      next: (r) => {
        // Token cũ đã bị thu hồi, thay bằng token mới trong response
        const forced = this.auth.user()?.mustChangePassword;
        this.auth.apply(r);
        this.toast.add({ severity: 'success', summary: 'Đã đổi mật khẩu' });
        this.form.reset();
        this.loading.set(false);
        if (forced) this.auth.routeAfterPasswordChange(r).subscribe((url) => void this.router.navigateByUrl(url));
      },
      error: (e) => {
        this.loading.set(false);
        const p = toProblem(e);
        if (!applyFieldErrors(this.form, p)) this.error.set(p.detail ?? null);
      },
    });
  }
}
