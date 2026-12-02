export interface Product {
  id: number;
  code: string;
  barcode: string | null;
  name: string;
  categoryId: number;
  categoryName: string;
  unitId: number;
  unitName: string;
  salePrice: number;
  /** Chỉ có khi người gọi là Admin/SuperAdmin */
  costPrice?: number | null;
  stockQty: number;
  trackStock: boolean;
  version: number;
  createdAt: string;
  updatedAt: string;
  approvalStatus?: 'Approved' | 'Pending' | 'Rejected';
  /** Có ở danh sách Chờ duyệt khi API trả */
  createdByName?: string | null;
  imageUrl?: string | null;
  thumbUrl?: string | null;
  imageExpiresAt?: string | null;
  imageUnavailable?: boolean;
  scaleCode?: string | null;
  /** Ngày thuần yyyy-MM-dd, null = không có hạn (GĐ11) */
  expiryDate?: string | null;
  /** Chỉ có ở kết quả giải mã tem cân (lookup) */
  scaleAmount?: number;
}

export interface ProductWarning {
  code: string;
  message: string;
}

export interface ProductResult {
  product: Product;
  warnings: ProductWarning[];
}

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

export const LOW_STOCK = 5;

export type StockLevel = 'ok' | 'low' | 'out' | 'none';

/** Nhãn tồn: vàng khi <= 5, đỏ khi <= 0 (03 mục 5, W08) */
export function stockStatus(p: Pick<Product, 'stockQty' | 'trackStock'>): { text: string; level: StockLevel } {
  if (!p.trackStock) return { text: 'Không theo dõi', level: 'none' };
  if (p.stockQty <= 0) return { text: `${p.stockQty} · ${p.stockQty < 0 ? 'Âm' : 'Hết hàng'}`, level: 'out' };
  if (p.stockQty <= LOW_STOCK) return { text: `${p.stockQty} · Sắp hết`, level: 'low' };
  return { text: String(p.stockQty), level: 'ok' };
}

/** Hạn sử dụng là ngày thuần: dùng thành phần ngày theo giờ máy, không qua UTC/toISOString */
export function dateToIso(d: Date): string {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

export function isoToDate(s: string | null | undefined): Date | null {
  const m = /^(\d{4})-(\d{2})-(\d{2})/.exec(s ?? '');
  return m ? new Date(+m[1], +m[2] - 1, +m[3]) : null;
}

/** Chuỗi gõ tay dd/MM/yyyy hợp lệ: ngày có thật, năm 2000..2099 (BUG-051) */
export function isValidVnDate(text: string): boolean {
  const m = /^(\d{1,2})\/(\d{1,2})\/(\d{4})$/.exec(text.trim());
  if (!m) return false;
  const [d, mo, y] = [+m[1], +m[2], +m[3]];
  const dt = new Date(y, mo - 1, d);
  return y >= 2000 && y <= 2099 && dt.getFullYear() === y && dt.getMonth() === mo - 1 && dt.getDate() === d;
}

/** yyyy-MM-dd -> dd/MM/yyyy bằng cắt chuỗi, không tạo Date */
export function formatIsoDate(s: string | null | undefined): string {
  const m = /^(\d{4})-(\d{2})-(\d{2})/.exec(s ?? '');
  return m ? `${m[3]}/${m[2]}/${m[1]}` : '';
}

/** BR-10: 6-14 ký tự chữ-số, không có ':' */
export const BARCODE_PATTERN = /^[A-Za-z0-9]{6,14}$/;

export const IMAGE_ERROR = 'Ảnh tối đa 5 MB, chỉ JPEG/PNG/WebP';

/** Kiểm tra tệp ảnh trước khi gửi (BR-69): trả thông báo lỗi hoặc null */
export function validateImage(f: { type: string; size: number }): string | null {
  return ['image/jpeg', 'image/png', 'image/webp'].includes(f.type) && f.size <= 5 * 1024 * 1024 ? null : IMAGE_ERROR;
}
