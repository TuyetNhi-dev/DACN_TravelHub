import type { VnPayReturnStatus } from "@/types/payment";

type SearchParams = Record<string, string | string[] | undefined>;

const VNPAY_PREFIX = "vnp_";
const SIGNATURE_KEY = "vnp_SecureHash";

/**
 * Query string to forward to the backend for verification, or null when the page was not opened by VNPAY.
 * Only vnp_* keys are kept: the signature covers every parameter sent, so a stray one (e.g. tracking tags
 * added on the way back) would make a genuine result look forged.
 */
export function vnPayCallbackQuery(params: SearchParams): string | null {
  const query = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (key.startsWith(VNPAY_PREFIX) && typeof value === "string") query.set(key, value);
  }
  return query.has(SIGNATURE_KEY) ? query.toString() : null;
}

interface ResultView {
  title: string;
  tone: "success" | "error" | "warning";
  actionLabel: string;
}

const VIEWS: Record<VnPayReturnStatus, ResultView> = {
  paid: { title: "Thanh toán thành công", tone: "success", actionLabel: "Xem đơn" },
  failed: { title: "Thanh toán chưa thành công", tone: "error", actionLabel: "Quay lại đơn để thử lại" },
  // Late payment (hold expired) or a second payment of a paid order: the server's message says which.
  refund_needed: { title: "SàiHành sẽ hoàn tiền cho bạn", tone: "warning", actionLabel: "Xem đơn" },
};

export function vnPayResultView(status: VnPayReturnStatus): ResultView {
  return VIEWS[status];
}

/** Where the result page sends the customer next: their order, or the order list when it is unknown. */
export function vnPayResultHref(bookingId: string | null): string {
  return bookingId ? `/don-hang/${encodeURIComponent(bookingId)}` : "/don-hang";
}
