import { Pipe, PipeTransform } from '@angular/core';

export function formatVnd(value: number | string | null | undefined): string {
  if (value === null || value === undefined || value === '') return '';
  const n = Math.round(Number(value));
  if (Number.isNaN(n)) return '';
  const digits = Math.abs(n).toString().replace(/\B(?=(\d{3})+(?!\d))/g, '.');
  return `${n < 0 ? '-' : ''}${digits} đ`;
}

const pad = (n: number) => n.toString().padStart(2, '0');

// Giờ Việt Nam = UTC+7, không có DST nên cộng cố định
export function formatVnDateTime(value: string | Date | null | undefined): string {
  if (!value) return '';
  const d = new Date(value);
  if (Number.isNaN(d.getTime())) return '';
  const v = new Date(d.getTime() + 7 * 3600_000);
  return `${pad(v.getUTCDate())}/${pad(v.getUTCMonth() + 1)}/${v.getUTCFullYear()} ${pad(v.getUTCHours())}:${pad(v.getUTCMinutes())}`;
}

@Pipe({ name: 'vnd' })
export class VndPipe implements PipeTransform {
  transform(value: number | string | null | undefined): string {
    return formatVnd(value);
  }
}

@Pipe({ name: 'vnTime' })
export class VnTimePipe implements PipeTransform {
  transform(value: string | Date | null | undefined): string {
    return formatVnDateTime(value);
  }
}
