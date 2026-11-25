export interface AuditRow {
  id: number;
  createdAt: string;
  userId: number | null;
  username: string | null;
  userRole: string | null;
  storeId: number | null;
  source: string;
  action: string;
  actionGroup: string;
  actionText: string;
  entityType: string | null;
  entityId: string | null;
  result: 'Success' | 'Failure';
  level: 'Info' | 'Warning' | 'Error';
  httpStatus: number | null;
  errorCode: string | null;
  message: string | null;
}

export interface AuditDetail extends AuditRow {
  ip: string | null;
  userAgent: string | null;
  changes: Record<string, { old: unknown; new: unknown }> | null;
  correlationId: string | null;
  httpMethod: string | null;
  path: string | null;
  durationMs: number | null;
}

export interface AuditPage {
  items: AuditRow[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

export const GROUP_LABELS: Record<string, string> = {
  Auth: 'Đăng nhập',
  Account: 'Tài khoản',
  Staff: 'Nhân viên',
  Store: 'Cửa hàng',
  Catalog: 'Danh mục hàng',
  Invoice: 'Hóa đơn',
  Stock: 'Tồn kho',
  Security: 'Bảo mật',
  System: 'Hệ thống',
};

export function groupLabel(g: string): string {
  return GROUP_LABELS[g] ?? g;
}

/** Giá trị trước/sau hiển thị trong ngăn chi tiết */
export function changeText(v: unknown): string {
  if (v === null || v === undefined) return '—';
  if (typeof v === 'object') return JSON.stringify(v);
  return String(v);
}

/** Chuỗi cho ô datetime-local theo giờ máy */
export function toLocalInput(d: Date): string {
  const p = (n: number) => n.toString().padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`;
}

export const FIELD_LABELS: Record<string, string> = {
  stock_qty: 'Tồn kho',
  code: 'Mã SP',
  reason: 'Lý do',
  sale_price: 'Giá bán',
  cost_price: 'Giá vốn',
  name: 'Tên',
  barcode: 'Mã vạch',
  category_id: 'Danh mục',
  unit_id: 'Đơn vị tính',
  track_stock: 'Theo dõi tồn',
  scale_code: 'Mã hàng cân',
  full_name: 'Họ tên',
  role: 'Vai trò',
  is_active: 'Đang hoạt động',
};

/** Mỗi trường một dòng: "Nhãn: trước → sau" nếu dạng {old,new}, ngược lại "Nhãn: giá trị" */
export function changeLines(changes: Record<string, unknown> | null): string[] {
  return Object.entries(changes ?? {}).map(([k, v]) => {
    const label = FIELD_LABELS[k] ?? k;
    const pair = v && typeof v === 'object' && 'old' in v && 'new' in v ? (v as { old: unknown; new: unknown }) : null;
    return pair ? `${label}: ${changeText(pair.old)} → ${changeText(pair.new)}` : `${label}: ${changeText(v)}`;
  });
}
