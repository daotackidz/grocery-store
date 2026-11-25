import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { PasswordModule } from 'primeng/password';
import { AuthService } from '../../core/auth.service';
import { applyFieldErrors, fieldError, toProblem } from '../../core/problem';
import { matchPasswords, passwordRule } from '../../core/validators';
import { Field } from '../../shared/field';

@Component({
  selector: 'app-setup',
  imports: [ReactiveFormsModule, ButtonModule, InputTextModule, PasswordModule, MessageModule, Field],
  template: `
    <div class="auth-page">
      <form class="auth-card" [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <div class="brand"><i class="pi pi-shop" aria-hidden="true"></i> Quản lý cửa hàng tạp hóa</div>
        <h1>Thiết lập lần đầu</h1>
        @if (error()) { <p-message severity="error">{{ error() }}</p-message> }
        <div class="group-title">Cửa hàng đầu tiên</div>
        <app-field label="Tên cửa hàng *" for="storeName" [error]="err('storeName')">
          <input pInputText id="storeName" formControlName="storeName" placeholder="VD: Tạp hóa Bà Tư" />
        </app-field>
        <app-field label="Mã cửa hàng *" for="storeCode" [error]="err('storeCode')"
                   hint="2-10 ký tự A-Z, 0-9. Không sửa được sau khi lưu.">
          <input pInputText id="storeCode" formControlName="storeCode" placeholder="VD: TH01" maxlength="10" (input)="upper()" />
        </app-field>
        <div class="group-title">Tài khoản SuperAdmin</div>
        <app-field label="Họ tên *" for="fullName" [error]="err('fullName')">
          <input pInputText id="fullName" formControlName="fullName" placeholder="VD: Nguyễn Văn An" />
        </app-field>
        <app-field label="Tên đăng nhập *" for="username" [error]="err('username')">
          <input pInputText id="username" formControlName="username" placeholder="VD: nguyenvanan" autocomplete="username" />
        </app-field>
        <app-field label="Email *" for="email" [error]="err('email')">
          <input pInputText id="email" type="email" formControlName="email" placeholder="VD: an@example.com" />
        </app-field>
        <app-field label="Mật khẩu *" for="password" [error]="err('password')"
                   hint="Tối thiểu 8 ký tự, có chữ và số.">
          <p-password inputId="password" formControlName="password" placeholder="Nhập mật khẩu" [feedback]="false" [toggleMask]="true" autocomplete="new-password" />
        </app-field>
        <app-field label="Nhập lại mật khẩu *" for="confirmPassword" [error]="err('confirmPassword')">
          <p-password inputId="confirmPassword" formControlName="confirmPassword" placeholder="Nhập lại mật khẩu" [feedback]="false" [toggleMask]="true" autocomplete="new-password" />
        </app-field>
        <p-button type="submit" label="Tạo tài khoản" [loading]="loading()" [fluid]="true" size="large" />
      </form>
    </div>
  `,
})
export class Setup {
  private fb = inject(FormBuilder);
  private auth = inject(AuthService);
  private router = inject(Router);

  form = this.fb.nonNullable.group(
    {
      storeName: ['', Validators.required],
      storeCode: ['', [Validators.required, Validators.pattern(/^[A-Z0-9]{2,10}$/)]],
      fullName: ['', Validators.required],
      username: ['', Validators.required],
      email: ['', [Validators.required, Validators.email]],
      password: ['', [Validators.required, passwordRule]],
      confirmPassword: ['', Validators.required],
    },
    { validators: matchPasswords('password', 'confirmPassword') },
  );
  loading = signal(false);
  error = signal<string | null>(null);
  err = (n: string) => fieldError(this.form, n);

  constructor() {
    // Đã có tài khoản thì không thiết lập lại (BR-37)
    this.auth.setupStatus().subscribe({
      next: (s) => !s.needsSetup && void this.router.navigate(['/dang-nhap']),
      error: () => undefined,
    });
  }

  upper(): void {
    const c = this.form.controls.storeCode;
    c.setValue(c.value.toUpperCase().replace(/[^A-Z0-9]/g, ''), { emitEvent: false });
  }

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.loading()) return;
    this.loading.set(true);
    this.error.set(null);
    this.auth.setup(this.form.getRawValue()).subscribe({
      next: (r) => void this.router.navigateByUrl(this.auth.nextRoute(r)),
      error: (e) => {
        this.loading.set(false);
        const p = toProblem(e);
        if (p.status === 403) void this.router.navigate(['/dang-nhap']);
        else if (!applyFieldErrors(this.form, p)) this.error.set(p.detail ?? null);
      },
    });
  }
}
