import { FormControl } from '@angular/forms';
import { buildPrintHtml, MAX_COPIES } from '../labels/label-print';
import { LABEL_SIZES, wrapLines } from '../labels/label-render';
import { barcodeRule } from './product-form';
import { dateToIso, formatIsoDate, isoToDate, isValidVnDate, stockStatus } from './product.models';

describe('stockStatus', () => {
  it('vàng khi <= 5, đỏ khi <= 0, không theo dõi', () => {
    expect(stockStatus({ stockQty: 4, trackStock: true })).toEqual({ text: '4 · Sắp hết', level: 'low' });
    expect(stockStatus({ stockQty: 0, trackStock: true }).level).toBe('out');
    expect(stockStatus({ stockQty: -2, trackStock: true }).text).toBe('-2 · Âm');
    expect(stockStatus({ stockQty: 50, trackStock: true })).toEqual({ text: '50', level: 'ok' });
    expect(stockStatus({ stockQty: 0, trackStock: false }).level).toBe('none');
  });
});

describe('barcodeRule', () => {
  it('chấp nhận rỗng và 6-14 ký tự chữ-số, từ chối có ":" hoặc quá dài/ngắn', () => {
    expect(barcodeRule(new FormControl(''))).toBeNull();
    expect(barcodeRule(new FormControl('8934563'))).toBeNull();
    expect(barcodeRule(new FormControl('TH01:SP000001'))).toEqual({ barcode: true });
    expect(barcodeRule(new FormControl('12345'))).toEqual({ barcode: true });
    expect(barcodeRule(new FormControl('123456789012345'))).toEqual({ barcode: true });
  });
});

describe('tem', () => {
  const measure = (s: string) => s.length * 10;
  it('wrapLines tối đa 2 dòng và cắt bằng …', () => {
    expect(wrapLines(measure, 'Sữa tươi', 200, 2)).toEqual(['Sữa tươi']);
    const l = wrapLines(measure, 'Sữa tươi không đường Vinamilk hộp 1 lít loại đặc biệt', 150, 2);
    expect(l.length).toBe(2);
    expect(l[1].endsWith('…')).toBe(true);
  });
  it('khổ 50x30 và A4 3x8', () => {
    expect(LABEL_SIZES['50x30']).toEqual({ w: 50, h: 30 });
    expect(LABEL_SIZES.a4.w).toBe(70);
    expect(LABEL_SIZES.a4.h).toBeCloseTo(37.125);
    expect(MAX_COPIES).toBe(200);
  });
  it('HTML in đặt đúng @page', () => {
    expect(buildPrintHtml(['data:a'], '50x30')).toContain('size:50mm 30mm');
    expect(buildPrintHtml(['data:a'], 'a4')).toContain('size:A4');
    expect(buildPrintHtml(['data:a'], 'a4')).toContain('repeat(3,70mm)');
  });
});

describe('hạn sử dụng ngày thuần (T-1105)', () => {
  it('dateToIso/isoToDate/formatIsoDate không lệch ngày theo múi giờ', () => {
    expect(dateToIso(new Date(2026, 11, 1))).toBe('2026-12-01');
    expect(dateToIso(isoToDate('2026-12-01')!)).toBe('2026-12-01');
    expect(formatIsoDate('2026-12-01')).toBe('01/12/2026');
    expect(formatIsoDate(null)).toBe('');
    expect(isoToDate(null)).toBeNull();
  });

  it('BUG-051: isValidVnDate chặn ngày không có thật và ngoài 2000..2099', () => {
    for (const s of ['31/02/2026', '29/02/2025', '01/01/1999', '01/01/2100', '1/1', 'abc']) expect(isValidVnDate(s)).toBe(false);
    for (const s of ['01/12/2026', '29/02/2028', '31/12/2099', '1/1/2000']) expect(isValidVnDate(s)).toBe(true);
  });
});
