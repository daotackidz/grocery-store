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

/** UC01-5, UC25-2: 2-10 ký tự A-Z, 0-9; không tự chuẩn hóa, sai thì báo lỗi */
export function storeCodeRule(c: AbstractControl): ValidationErrors | null {
  const v = (c.value ?? '') as string;
  if (!v) return null;
  return /^[A-Z0-9]{2,10}$/.test(v)
    ? null
    : { pattern: { message: 'Mã cửa hàng gồm 2-10 ký tự chữ hoa A-Z hoặc số 0-9, không dấu cách hay ký tự đặc biệt.' } };
}
