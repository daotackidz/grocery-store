export type MovementType = 'Initial' | 'Sale' | 'SaleCancel' | 'Adjust';

export interface StockMovement {
  id: number;
  createdAt: string;
  productId: number;
  productCode: string;
  productName: string;
  productDeleted: boolean;
  movementType: MovementType;
  quantityDelta: number;
  qtyBefore: number;
  qtyAfter: number;
  refType: string | null;
  refId: number | null;
  invoiceNo: string | null;
  reason: string | null;
  createdBy: number | null;
  createdByName: string | null;
}

export interface MovementPage {
  items: StockMovement[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

export const MOVEMENT_LABELS: Record<MovementType, string> = {
  Initial: 'Tồn ban đầu',
  Sale: 'Bán',
  SaleCancel: 'Hủy hóa đơn',
  Adjust: 'Điều chỉnh',
};

export function movementLabel(t: string): string {
  return MOVEMENT_LABELS[t as MovementType] ?? t;
}

/** Ngày cách hôm nay n ngày theo giờ VN (UTC+7), dạng yyyy-MM-dd */
export const vnDaysAgo = (n: number) => new Date(Date.now() + 7 * 3600_000 - n * 86400_000).toISOString().slice(0, 10);

export function deltaText(n: number): string {
  return n > 0 ? `+${n}` : String(n);
}

/** Tồn mới: chỉ chấp nhận số nguyên 0..999999; trả null nếu không hợp lệ */
export function parseQty(text: string): number | null {
  const t = text.trim();
  if (!/^\d+$/.test(t)) return null;
  const n = Number(t);
  return n <= 999999 ? n : null;
}
