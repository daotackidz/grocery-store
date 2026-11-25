import { HttpErrorResponse } from '@angular/common/http';
import { FormGroup } from '@angular/forms';
import { ApiProblem } from './models';

export function toProblem(e: unknown): ApiProblem {
  const err = e as HttpErrorResponse;
  const b = (err?.error ?? {}) as Partial<ApiProblem>;
  return {
    status: err?.status ?? 0,
    code: b.code,
    errors: b.errors,
    detail:
      err?.status === 0
        ? 'Không kết nối được máy chủ. Vui lòng thử lại.'
        : (b.detail ?? 'Đã xảy ra lỗi. Vui lòng thử lại.'),
  };
}

/** Danh sách có thể là mảng hoặc { items } */
export function toList<T>(r: T[] | { items: T[] }): T[] {
  return Array.isArray(r) ? r : (r?.items ?? []);
}

/** Gán lỗi 422 theo trường vào form; trả true nếu có lỗi trường nào được gán */
export function applyFieldErrors(form: FormGroup, p: ApiProblem): boolean {
  let any = false;
  for (const [k, msgs] of Object.entries(p.errors ?? {})) {
    const c = form.get(k);
    if (c) {
      c.setErrors({ server: msgs[0] });
      c.markAsTouched();
      any = true;
    }
  }
  return any;
}

/** Thông báo lỗi dưới ô */
export function fieldError(form: FormGroup, name: string): string | null {
  const c = form.get(name);
  if (!c || !c.touched || !c.errors) return null;
  if (c.errors['server']) return c.errors['server'];
  if (c.errors['required']) return 'Trường này không được để trống.';
  if (c.errors['email']) return 'Email không hợp lệ.';
  if (c.errors['pattern']) return c.errors['pattern'].message ?? 'Giá trị không hợp lệ.';
  if (c.errors['minlength']) return `Cần tối thiểu ${c.errors['minlength'].requiredLength} ký tự.`;
  if (c.errors['barcode']) return 'Mã vạch gồm 6-14 ký tự chữ và số, không có dấu ":".';
  if (c.errors['maxlength']) return `Tối đa ${c.errors['maxlength'].requiredLength} ký tự.`;
  if (c.errors['min']) return 'Giá trị không được âm.';
  if (c.errors['weak']) return 'Mật khẩu cần tối thiểu 8 ký tự, có chữ và số.';
  if (c.errors['mismatch']) return 'Mật khẩu nhập lại không khớp.';
  return 'Giá trị không hợp lệ.';
}
