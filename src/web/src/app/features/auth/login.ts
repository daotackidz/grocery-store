import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { PasswordModule } from 'primeng/password';
import { AuthService } from '../../core/auth.service';
import { fieldError, toProblem } from '../../core/problem';
import { Field } from '../../shared/field';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink, ButtonModule, InputTextModule, PasswordModule, MessageModule, Field],
  template: `
    <div class="auth-page">
      <form class="auth-card" [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <div class="brand"><i class="pi pi-shop" aria-hidden="true"></i> Quản lý cửa hàng tạp hóa</div>
        <h1>Đăng nhập</h1>
        @if (expired) { <p-message severity="warn">Phiên đã hết hạn, vui lòng đăng nhập lại.</p-message> }
        @if (error()) { <p-message severity="error">{{ error() }}</p-message> }
        <app-field label="Tên đăng nhập" for="username" [error]="err('username')">
          <input pInputText id="username" formControlName="username" placeholder="VD: nguyenvanan" autocomplete="username" autofocus />
        </app-field>
        <app-field label="Mật khẩu" for="password" [error]="err('password')">
          <p-password inputId="password" formControlName="password" placeholder="Nhập mật khẩu" [feedback]="false" [toggleMask]="true" autocomplete="current-password" />
        </app-field>
        <a routerLink="/quen-mat-khau">Quên mật khẩu?</a>
        <p-button type="submit" label="Đăng nhập" [loading]="loading()" [fluid]="true" size="large" />
      </form>
    </div>
  `,
})
export class Login {
  private fb = inject(FormBuilder);
  private auth = inject(AuthService);
  private router = inject(Router);
  expired = inject(ActivatedRoute).snapshot.queryParamMap.has('expired');

  form = this.fb.nonNullable.group({
    username: ['', Validators.required],
    password: ['', Validators.required],
  });
  loading = signal(false);
  error = signal<string | null>(null);
  err = (n: string) => fieldError(this.form, n);

  constructor() {
    // Hệ thống chưa có tài khoản thì chuyển sang thiết lập lần đầu
    this.auth.setupStatus().subscribe({
      next: (s) => s.needsSetup && void this.router.navigate(['/thiet-lap']),
      error: () => undefined,
    });
  }

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.loading()) return;
    this.loading.set(true);
    this.error.set(null);
    const { username, password } = this.form.getRawValue();
    this.auth.login(username.trim(), password).subscribe({
      next: (r) => void this.router.navigateByUrl(this.auth.nextRoute(r)),
      error: (e) => {
        this.loading.set(false);
        this.error.set(toProblem(e).detail ?? null);
      },
    });
  }
}
