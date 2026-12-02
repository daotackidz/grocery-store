import { HttpClient } from '@angular/common/http';
import { Component, ElementRef, computed, inject, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { AuthService } from '../../core/auth.service';
import { applyFieldErrors, fieldError, toList, toProblem } from '../../core/problem';
import { Field } from '../../shared/field';
import { ProductImage } from '../../shared/product-image';
import { ScaleSettingsService } from '../settings/scale-settings.service';
import { PendingService } from '../approvals/pending.service';
import { RejectDialog, RejectTarget } from '../approvals/reject-dialog';
import { VnTimePipe } from '../../core/format';
import { StockLedger } from '../stock/stock-ledger';
import { qrDataUrl } from '../labels/label-render';
import { BARCODE_PATTERN, dateToIso, isoToDate, isValidVnDate, Product, ProductResult, ProductWarning, validateImage } from './product.models';

export function barcodeRule(c: AbstractControl): ValidationErrors | null {
  const v = ((c.value ?? '') as string).trim();
  return !v || BARCODE_PATTERN.test(v) ? null : { barcode: true };
}

@Component({
  selector: 'app-product-form',
  imports: [ReactiveFormsModule, RouterLink, ButtonModule, DatePickerModule, InputNumberModule, InputTextModule, MessageModule, SelectModule, ToggleSwitchModule, Field, ProductImage, RejectDialog, VnTimePipe, StockLedger],
  templateUrl: './product-form.html',
  styleUrl: './product-form.scss',
})
export class ProductForm {
  private http = inject(HttpClient);
  private fb = inject(FormBuilder);
  private router = inject(Router);
  private toast = inject(MessageService);
  private confirm = inject(ConfirmationService);
  private auth = inject(AuthService);
  private host = inject<ElementRef<HTMLElement>>(ElementRef);
  private pendingSvc = inject(PendingService);
  private scaleSvc = inject(ScaleSettingsService);
  private id = inject(ActivatedRoute).snapshot.paramMap.get('id');

  readonly isEdit = this.id !== null;
  readonly isAdmin = computed(() => this.auth.user()?.role !== 'Staff');
  readonly scaleOn = computed(() => this.isAdmin() && !!this.scaleSvc.settings()?.scaleEnabled);
  tab = signal<'info' | 'history'>('info');
  categories = signal<{ id: number; name: string }[]>([]);
  units = signal<{ id: number; name: string }[]>([]);
  product = signal<Product | null>(null);
  warnings = signal<ProductWarning[]>([]);
  qr = signal<string | null>(null);
  loading = signal(this.isEdit);
  loadError = signal<string | null>(null);
  saving = signal(false);
  formError = signal<string | null>(null);
  conflict = signal(false);
  imageFile = signal<File | null>(null);
  imagePreview = signal<string | null>(null);
  imageError = signal<string | null>(null);
  imageUploadFailed = signal(false);
  uploading = signal(false);
  dragging = signal(false);
  private afterUpload: (() => void) | null = null;

  // BUG-051: p-datepicker xóa chữ gõ sai khi rời ô nên phải giữ lại chữ thô để báo lỗi
  private rawExpiry = '';
  form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    categoryId: [null as number | null, Validators.required],
    unitId: [null as number | null, Validators.required],
    barcode: ['', barcodeRule],
    salePrice: [null as number | null, [Validators.required, Validators.min(0)]],
    costPrice: [null as number | null, Validators.min(0)],
    stockQty: [0 as number | null, (c: AbstractControl): ValidationErrors | null =>
      c.value === null || c.value === '' || (Number.isInteger(c.value) && c.value >= 0 && c.value <= 999999) ? null
        : { pattern: { message: 'Tồn phải là số nguyên từ 0 đến 999999.' } }],
    trackStock: [false],
    expiryDate: [null as Date | null, (): ValidationErrors | null =>
      this.rawExpiry ? { pattern: { message: 'Hạn sử dụng không hợp lệ.' } } : null],
    scaleCode: ['', (c: AbstractControl): ValidationErrors | null =>
      !(c.value ?? '').trim() || /^\d{5}$/.test(c.value.trim()) ? null : { pattern: { message: 'Mã hàng cân gồm đúng 5 chữ số.' } }],
  });
  readonly minExpiry = new Date(2000, 0, 1);
  readonly maxExpiry = new Date(2099, 11, 31);
  onExpiryInput(ev: Event): void {
    const t = (ev.target as HTMLInputElement).value ?? '';
    this.rawExpiry = t.trim() && !isValidVnDate(t) ? t : '';
    this.form.controls.expiryDate.updateValueAndValidity();
  }

  clearExpiryRaw(): void {
    this.rawExpiry = '';
    this.form.controls.expiryDate.updateValueAndValidity();
  }

  err = (n: string) => fieldError(this.form, n);

  constructor() {
    const st = inject(Router).getCurrentNavigation()?.extras.state as { warnings?: ProductWarning[] } | undefined;
    if (st?.warnings) this.warnings.set(st.warnings);
    this.http.get<{ items: { id: number; name: string }[] }>('/api/categories').subscribe((r) => this.categories.set(toList(r)));
    this.http.get<{ items: { id: number; name: string }[] }>('/api/units').subscribe((r) => this.units.set(toList(r)));
    if (this.isAdmin()) this.scaleSvc.load().subscribe({ error: () => undefined });
    // BR-56: có mã hàng cân thì không theo dõi tồn
    this.form.controls.scaleCode.valueChanges.subscribe((v) => {
      if ((v ?? '').trim()) {
        this.form.controls.trackStock.setValue(false, { emitEvent: false });
        this.form.controls.trackStock.disable({ emitEvent: false });
      } else this.form.controls.trackStock.enable({ emitEvent: false });
    });
    // Ô tồn bị ẩn khi không theo dõi, giá trị sai còn lại sẽ chặn Lưu mà không thấy lỗi
    this.form.controls.expiryDate.valueChanges.subscribe((v) => {
      if (v && this.rawExpiry) this.clearExpiryRaw();
    });
    this.form.controls.trackStock.valueChanges.subscribe((v) => {
      if (!v && this.form.controls.stockQty.invalid) this.form.controls.stockQty.setValue(0);
    });
    if (this.isEdit) this.reload();
  }

  reload(): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.conflict.set(false);
    this.http.get<Product>(`/api/products/${this.id}`).subscribe({
      next: (p) => {
        this.setProduct(p);
        this.loading.set(false);
      },
      error: (e) => {
        this.loading.set(false);
        this.loadError.set(toProblem(e).status === 404 ? 'Không tìm thấy sản phẩm.' : (toProblem(e).detail ?? null));
      },
    });
  }

  private setProduct(p: Product): void {
    this.product.set(p);
    this.rawExpiry = '';
    this.form.reset({
      name: p.name, categoryId: p.categoryId, unitId: p.unitId, barcode: p.barcode ?? '',
      salePrice: p.salePrice, costPrice: p.costPrice ?? null, stockQty: p.stockQty, trackStock: p.trackStock, scaleCode: p.scaleCode ?? '', expiryDate: isoToDate(p.expiryDate),
    });
    this.refreshQr(p);
  }

  private refreshQr(p: Product): void {
    const code = this.auth.store()?.storeCode;
    if (p.barcode || !code) {
      this.qr.set(null);
      return;
    }
    qrDataUrl(`${code}:${p.code}`, 240).then((u) => this.qr.set(u));
  }

  // BR-06b: chỉ sản phẩm không có barcode mới có thẻ QR và nút In tem
  showQr = computed(() => {
    const p = this.product();
    return !!p && !p.barcode && p.approvalStatus !== 'Pending';
  });

  isPending = computed(() => this.product()?.approvalStatus === 'Pending');
  rejecting = signal<RejectTarget | null>(null);
  approving = signal(false);

  approve(): void {
    const p = this.product();
    if (!p || this.approving()) return;
    this.approving.set(true);
    this.http.post(`/api/products/${p.id}/approve`, {}).subscribe({
      next: () => {
        this.approving.set(false);
        this.toast.add({ severity: 'success', summary: `Đã duyệt ${p.name}` });
        this.pendingSvc.refresh();
        this.reload();
      },
      error: (e) => {
        this.approving.set(false);
        const pr = toProblem(e);
        if (pr.status === 409) {
          this.toast.add({ severity: 'warn', summary: 'Sản phẩm không ở trạng thái chờ duyệt' });
          this.reload();
        } else this.toast.add({ severity: 'error', summary: 'Không duyệt được', detail: pr.detail });
      },
    });
  }

  onRejected(r: { conflict: boolean }): void {
    this.rejecting.set(null);
    this.pendingSvc.refresh();
    if (r.conflict) {
      this.toast.add({ severity: 'warn', summary: 'Sản phẩm không ở trạng thái chờ duyệt' });
      this.reload();
    } else {
      this.toast.add({ severity: 'success', summary: 'Đã từ chối sản phẩm' });
      void this.router.navigate(['/cho-duyet']);
    }
  }

  qrText = computed(() => {
    const p = this.product();
    const code = this.auth.store()?.storeCode;
    return p && code ? `${code}:${p.code}` : '';
  });

  // Tồn chỉ nhập được khi tạo mới hoặc khi bật lại theo dõi tồn (Q-07)
  stockEditable(): boolean {
    const p = this.product();
    return !!this.form.controls.trackStock.value && (!p || !p.trackStock);
  }

  belowCost(): boolean {
    const { salePrice, costPrice } = this.form.getRawValue();
    return salePrice != null && costPrice != null && salePrice < costPrice;
  }

  turningOffTracking(): boolean {
    const p = this.product();
    return !!p && p.trackStock && p.stockQty !== 0 && !this.form.controls.trackStock.value;
  }

  save(addNext = false): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.saving() || this.uploading()) return;
    // Q-05: hỏi xác nhận trước khi gửi API khi giá bán < giá nhập
    if (this.isAdmin() && this.belowCost()) {
      this.confirm.confirm({
        header: 'Giá bán thấp hơn giá nhập',
        message: 'Giá bán thấp hơn giá nhập. Vẫn lưu?',
        acceptLabel: 'Vẫn lưu',
        rejectLabel: 'Hủy',
        rejectButtonProps: { severity: 'secondary', outlined: true },
        accept: () => this.submit(addNext),
      });
      return;
    }
    this.submit(addNext);
  }

  private submit(addNext: boolean): void {
    const v = this.form.getRawValue();
    const p = this.product();
    const body: Record<string, unknown> = {
      name: v.name!.trim(),
      categoryId: v.categoryId,
      unitId: v.unitId,
      salePrice: v.salePrice,
      barcode: v.barcode?.trim() || null,
      trackStock: v.trackStock,
    };
    if (this.isAdmin()) body['costPrice'] = v.costPrice;
    if (this.scaleOn()) body['scaleCode'] = v.scaleCode?.trim() || null;
    body['expiryDate'] = v.expiryDate ? dateToIso(v.expiryDate) : null;
    if (this.stockEditable()) body['stockQty'] = v.stockQty ?? 0;
    if (p) body['version'] = p.version;

    this.saving.set(true);
    this.formError.set(null);
    this.conflict.set(false);
    const req = p ? this.http.put<ProductResult>(`/api/products/${p.id}`, body) : this.http.post<ProductResult>('/api/products', body);
    req.subscribe({
      next: (r) => {
        this.saving.set(false);
        const file = this.imageFile();
        if (!file) return this.finish(r, p, addNext);
        // Ảnh tải sau khi lưu SP; lỗi tải không làm mất SP đã lưu
        this.product.set(r.product);
        this.afterUpload = () => this.finish(r, p, addNext);
        this.uploadImage();
      },
      error: (e) => {
        this.saving.set(false);
        const pr = toProblem(e);
        if (pr.code === 'VERSION_CONFLICT') this.conflict.set(true);
        else if (pr.code === 'BARCODE_DUPLICATED') this.form.controls.barcode.setErrors({ server: pr.detail });
        else if (pr.code === 'SCALE_CODE_DUPLICATED') this.form.controls.scaleCode.setErrors({ server: pr.detail });
        else if (!applyFieldErrors(this.form, pr)) this.formError.set(pr.detail ?? null);
      },
    });
  }

  pickImage(file: File | undefined | null): void {
    if (!file || this.uploading()) return;
    const err = validateImage(file);
    this.imageError.set(err);
    if (err) return;
    this.clearPending();
    this.imageFile.set(file);
    this.imagePreview.set(URL.createObjectURL(file));
  }

  onFileInput(ev: Event): void {
    const input = ev.target as HTMLInputElement;
    this.pickImage(input.files?.[0]);
    input.value = '';
  }

  onDrop(ev: DragEvent): void {
    ev.preventDefault();
    this.dragging.set(false);
    this.pickImage(ev.dataTransfer?.files?.[0]);
  }

  private clearPending(): void {
    const u = this.imagePreview();
    if (u) URL.revokeObjectURL(u);
    this.imageFile.set(null);
    this.imagePreview.set(null);
    this.imageUploadFailed.set(false);
    this.afterUpload = null;
  }

  removeImage(): void {
    this.imageError.set(null);
    if (this.imageFile()) {
      this.clearPending();
      return;
    }
    const p = this.product();
    if (!p) return;
    this.http.delete(`/api/products/${p.id}/image`).subscribe({
      next: () => {
        this.product.set({ ...p, imageUrl: null, thumbUrl: null, imageUnavailable: false });
        this.toast.add({ severity: 'success', summary: 'Đã xóa ảnh' });
      },
      error: (e) => this.toast.add({ severity: 'error', summary: 'Không xóa được ảnh', detail: toProblem(e).detail }),
    });
  }

  uploadImage(): void {
    const file = this.imageFile();
    const p = this.product();
    if (!file || !p || this.uploading()) return;
    const fd = new FormData();
    fd.append('file', file);
    this.uploading.set(true);
    this.imageUploadFailed.set(false);
    this.http.put<{ imageUrl: string; thumbUrl: string; imageUnavailable?: boolean }>(`/api/products/${p.id}/image`, fd).subscribe({
      next: (r) => {
        this.uploading.set(false);
        this.product.set({ ...p, imageUrl: r.imageUrl, thumbUrl: r.thumbUrl, imageUnavailable: r.imageUnavailable ?? false });
        this.clearPending();
        const done = this.afterUpload;
        this.afterUpload = null;
        done?.();
      },
      error: () => {
        this.uploading.set(false);
        this.imageUploadFailed.set(true);
      },
    });
  }

  private finish(r: ProductResult, p: Product | null, addNext: boolean): void {
    const cur = this.product();
    if (cur && cur.id === r.product.id) r = { ...r, product: { ...r.product, imageUrl: cur.imageUrl, thumbUrl: cur.thumbUrl, imageUnavailable: cur.imageUnavailable } };
    if (!p && addNext) {
      this.toast.add({ severity: 'success', summary: `Đã lưu ${r.product.name}` });
      const { categoryId, unitId } = this.form.getRawValue();
      this.product.set(null);
      this.rawExpiry = '';
      this.form.reset({ name: '', categoryId, unitId, barcode: '', salePrice: null, costPrice: null, stockQty: 0, trackStock: false, scaleCode: '', expiryDate: null });
      this.warnings.set(r.warnings);
      this.host.nativeElement.querySelector<HTMLInputElement>('#pname')?.focus();
      return;
    }
    this.toast.add({ severity: 'success', summary: p ? 'Đã lưu sản phẩm' : `Đã tạo sản phẩm ${r.product.code}` });
    if (p) {
      this.warnings.set(r.warnings);
      this.setProduct(r.product);
    } else {
      void this.router.navigate(['/san-pham', r.product.id], { state: { warnings: r.warnings } });
    }
  }
}
