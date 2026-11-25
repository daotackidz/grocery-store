import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { applyFieldErrors, fieldError, toList, toProblem } from '../../core/problem';
import { Field } from '../../shared/field';

interface CatalogItem {
  id: number;
  name: string;
  note?: string | null;
  productCount: number;
}

interface Kind {
  url: string;
  title: string;
  addLabel: string;
  empty: string;
  nameMax: number;
  namePlaceholder: string;
  hasNote: boolean;
  noun: string;
}

const KINDS: Record<string, Kind> = {
  categories: { url: '/api/categories', title: 'Danh mục', addLabel: 'Thêm danh mục', empty: 'Chưa có danh mục nào', nameMax: 100, namePlaceholder: 'VD: Mì, cháo, phở ăn liền', hasNote: true, noun: 'danh mục' },
  units: { url: '/api/units', title: 'Đơn vị tính', addLabel: 'Thêm đơn vị', empty: 'Chưa có đơn vị tính nào', nameMax: 30, namePlaceholder: 'VD: Gói', hasNote: false, noun: 'đơn vị tính' },
};

/** W12 Danh mục và W13 Đơn vị tính dùng chung một màn, khác nhau theo route data `kind` */
@Component({
  selector: 'app-catalog-list',
  imports: [ReactiveFormsModule, ButtonModule, DialogModule, InputTextModule, MessageModule, TableModule, Field],
  templateUrl: './catalog-list.html',
})
export class CatalogList {
  private http = inject(HttpClient);
  private fb = inject(FormBuilder);
  private toast = inject(MessageService);
  private confirm = inject(ConfirmationService);

  readonly kind: Kind = KINDS[inject(ActivatedRoute).snapshot.data['kind']];
  items = signal<CatalogItem[]>([]);
  loading = signal(true);
  loadError = signal<string | null>(null);
  dialog = signal(false);
  editing = signal<CatalogItem | null>(null);
  saving = signal(false);
  formError = signal<string | null>(null);
  dialogTitle = computed(() => `${this.editing() ? 'Sửa' : 'Thêm'} ${this.kind.noun}`);

  form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(this.kind.nameMax)]],
    note: ['', Validators.maxLength(300)],
  });
  err = (n: string) => fieldError(this.form, n);

  constructor() {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.http.get<{ items: CatalogItem[] }>(this.kind.url).subscribe({
      next: (r) => {
        this.items.set(toList(r));
        this.loading.set(false);
      },
      error: (e) => {
        this.loading.set(false);
        this.loadError.set(toProblem(e).detail ?? null);
      },
    });
  }

  open(item: CatalogItem | null): void {
    this.editing.set(item);
    this.formError.set(null);
    this.form.reset({ name: item?.name ?? '', note: item?.note ?? '' });
    this.dialog.set(true);
  }

  save(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.saving()) return;
    const v = this.form.getRawValue();
    const body = this.kind.hasNote ? { name: v.name.trim(), note: v.note.trim() || null } : { name: v.name.trim() };
    const edit = this.editing();
    this.saving.set(true);
    this.formError.set(null);
    (edit ? this.http.put(`${this.kind.url}/${edit.id}`, body) : this.http.post(this.kind.url, body)).subscribe({
      next: () => {
        this.saving.set(false);
        this.dialog.set(false);
        this.toast.add({ severity: 'success', summary: edit ? 'Đã cập nhật' : 'Đã thêm' });
        this.load();
      },
      error: (e) => {
        this.saving.set(false);
        const p = toProblem(e);
        if (p.code === 'NAME_DUPLICATED') this.form.controls.name.setErrors({ server: p.detail });
        else if (!applyFieldErrors(this.form, p)) this.formError.set(p.detail ?? null);
      },
    });
  }

  remove(item: CatalogItem): void {
    this.confirm.confirm({
      header: `Xóa ${this.kind.noun}`,
      message: `Xóa "${item.name}"?`,
      acceptLabel: 'Xóa',
      rejectLabel: 'Hủy',
      acceptButtonProps: { severity: 'danger' },
      rejectButtonProps: { severity: 'secondary', outlined: true },
      accept: () =>
        this.http.delete(`${this.kind.url}/${item.id}`).subscribe({
          next: () => {
            this.toast.add({ severity: 'success', summary: 'Đã xóa' });
            this.load();
          },
          error: (e) => {
            // IN_USE: "Còn N sản phẩm đang dùng ..."
            this.toast.add({ severity: 'error', summary: 'Không xóa được', detail: toProblem(e).detail });
            this.load();
          },
        }),
    });
  }
}
