import QRCode from 'qrcode';
import { formatVnd } from '../../core/format';

export interface LabelData {
  qrContent: string;
  name: string;
  salePrice: number;
  code: string;
}

export type LabelFormat = '50x30' | 'a4';

/** Khổ tem 50x30 mm; A4 lưới 3 cột x 8 hàng (ô 70 x 37,125 mm) */
export const LABEL_SIZES: Record<LabelFormat, { w: number; h: number }> = {
  '50x30': { w: 50, h: 30 },
  a4: { w: 210 / 3, h: 297 / 8 },
};
export const A4_COLS = 3;
export const A4_ROWS = 8;

/** Chia chữ thành tối đa maxLines dòng theo bề rộng đo được; dòng cuối cắt bằng "…" */
export function wrapLines(measure: (s: string) => number, text: string, maxW: number, maxLines: number): string[] {
  const words = text.trim().split(/\s+/).filter(Boolean);
  const lines: string[] = [];
  let cur = '';
  for (let i = 0; i < words.length; i++) {
    const next = cur ? `${cur} ${words[i]}` : words[i];
    if (measure(next) <= maxW || !cur) {
      cur = next;
      continue;
    }
    lines.push(cur);
    cur = words[i];
    if (lines.length === maxLines - 1) {
      cur = words.slice(i).join(' ');
      break;
    }
  }
  if (cur) lines.push(cur);
  const last = lines.length - 1;
  if (last >= 0) {
    let l = lines[last];
    if (measure(l) > maxW) {
      while (l.length > 1 && measure(l + '…') > maxW) l = l.slice(0, -1);
      lines[last] = l + '…';
    }
  }
  return lines.slice(0, maxLines);
}

export function qrDataUrl(text: string, width = 256): Promise<string> {
  return QRCode.toDataURL(text, { margin: 0, errorCorrectionLevel: 'M', width });
}

const cache = new Map<string, Promise<string>>();

/** Vẽ một tem ra ảnh PNG (chữ tiếng Việt do trình duyệt vẽ nên không lỗi dấu); dùng chung cho xem trước, in và PDF */
export function renderLabelDataUrl(l: LabelData, wMm: number, hMm: number): Promise<string> {
  const key = `${wMm}x${hMm}|${l.qrContent}|${l.name}|${l.salePrice}|${l.code}`;
  let p = cache.get(key);
  if (!p) {
    p = draw(l, wMm, hMm);
    cache.set(key, p);
  }
  return p;
}

async function draw(l: LabelData, wMm: number, hMm: number): Promise<string> {
  const k = 12; // px mỗi mm (~300 dpi)
  const W = Math.round(wMm * k);
  const H = Math.round(hMm * k);
  const s = hMm / 30; // tỉ lệ chữ theo chiều cao tem
  const pad = Math.round(1.5 * k * s);
  const canvas = document.createElement('canvas');
  canvas.width = W;
  canvas.height = H;
  const ctx = canvas.getContext('2d')!;
  ctx.fillStyle = '#fff';
  ctx.fillRect(0, 0, W, H);

  const qrSize = H - pad * 2;
  const qr = await loadImage(await qrDataUrl(l.qrContent, qrSize * 2));
  ctx.drawImage(qr, pad, pad, qrSize, qrSize);

  const x = pad * 2 + qrSize;
  const maxW = W - x - pad;
  ctx.fillStyle = '#000';
  ctx.textBaseline = 'top';
  const font = (px: number, w = 700) => `${w} ${Math.round(px * s)}px 'Be Vietnam Pro', Arial, sans-serif`;
  ctx.font = font(28);
  const lines = wrapLines((t) => ctx.measureText(t).width, l.name, maxW, 2);
  let y = pad;
  for (const line of lines) {
    ctx.fillText(line, x, y);
    y += 34 * s;
  }
  ctx.font = font(40);
  ctx.fillText(formatVnd(l.salePrice), x, H - pad - 40 * s - 34 * s);
  ctx.font = font(24, 500);
  ctx.fillText(l.code, x, H - pad - 26 * s);
  return canvas.toDataURL('image/png');
}

function loadImage(src: string): Promise<HTMLImageElement> {
  return new Promise((res, rej) => {
    const i = new Image();
    i.onload = () => res(i);
    i.onerror = rej;
    i.src = src;
  });
}

/** Tạo PDF: mỗi tem 1 trang 50x30 mm, hoặc lưới 3x8 trên trang A4 */
export async function buildLabelPdf(labels: LabelData[], format: LabelFormat): Promise<Blob> {
  const { jsPDF } = await import('jspdf');
  const { w, h } = LABEL_SIZES[format];
  const doc =
    format === 'a4'
      ? new jsPDF({ unit: 'mm', format: 'a4' })
      : new jsPDF({ unit: 'mm', format: [w, h], orientation: 'landscape' });
  const perPage = format === 'a4' ? A4_COLS * A4_ROWS : 1;
  for (let i = 0; i < labels.length; i++) {
    if (i > 0 && i % perPage === 0) doc.addPage();
    const slot = i % perPage;
    const x = (slot % A4_COLS) * w;
    const y = Math.floor(slot / A4_COLS) * h;
    const img = await renderLabelDataUrl(labels[i], w, h);
    doc.addImage(img, 'PNG', format === 'a4' ? x : 0, format === 'a4' ? y : 0, w, h);
  }
  return doc.output('blob');
}
