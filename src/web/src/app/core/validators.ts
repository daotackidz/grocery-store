import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

/** BR-38: >= 8 ký tự, có chữ và số */
export function passwordRule(c: AbstractControl): ValidationErrors | null {
  const v = (c.value ?? '') as string;
  if (!v) return null;
  return /^(?=.*[A-Za-z])(?=.*\d).{8,}$/.test(v) ? null : { weak: true };
}

/** Đặt lỗi `mismatch` lên ô nhập lại khi hai mật khẩu khác nhau */
export function matchPasswords(pw: string, confirm: string): ValidatorFn {
  return (g) => {
    const c = g.get(confirm);
    if (!c) return null;
    const errs = { ...(c.errors ?? {}) };
    if (g.get(pw)?.value !== c.value) errs['mismatch'] = true;
    else delete errs['mismatch'];
    c.setErrors(Object.keys(errs).length ? errs : null, { emitEvent: false });
    return null;
  };
}
