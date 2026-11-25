export interface InvoiceRow {
  id: number;
  invoiceNo: string;
  businessDate: string;
  sellerId: number;
  sellerName: string;
  paymentMethod: 'Cash' | 'Transfer';
  totalAmount: number;
  status: 'Completed' | 'Cancelled';
  createdAt: string;
}

export interface InvoiceListResponse {
  items: InvoiceRow[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
  completedTotal: number;
  completedCount: number;
  cancelledCount: number;
}

export interface InvoiceItem {
  id: number;
  productId: number;
  productCode: string;
  productName: string;
  unitName: string;
  unitPrice: number;
  quantity: number;
  lineTotal: number;
  isScaleItem?: boolean;
}

export interface InvoiceDetail extends InvoiceRow {
  cashReceived: number | null;
  changeAmount: number | null;
  note: string | null;
  cancelledAt: string | null;
  cancelledBy: string | null;
  cancelledByName: string | null;
  cancelReason: string | null;
  items: InvoiceItem[];
}

export const paymentLabel = (m: string) => (m === 'Cash' ? 'Tiền mặt' : m === 'Transfer' ? 'Chuyển khoản' : m);
export const statusLabel = (s: string) => (s === 'Cancelled' ? 'Đã hủy' : 'Hoàn tất');

/** Ngày hiện tại theo giờ VN (UTC+7), dạng yyyy-MM-dd */
export const vnToday = () => new Date(Date.now() + 7 * 3600_000).toISOString().slice(0, 10);
