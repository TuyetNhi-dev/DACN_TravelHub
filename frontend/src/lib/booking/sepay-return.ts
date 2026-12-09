import type { BookingItemStatus } from "@/types/booking";

type SearchParams = Record<string, string | string[] | undefined>;

/** How the customer left SePay's page: our own return URLs say it, SePay adds nothing we rely on. */
export type SePayReturnKind = "returned" | "failed" | "cancelled";

export interface SePayReturn {
  bookingId: string;
  kind: SePayReturnKind;
}

const BOOKING_ID = /^\d{1,20}$/;
const KINDS: Record<string, SePayReturnKind> = { failed: "failed", cancelled: "cancelled" };

/** The order the return URL names, or null when the page was not opened by a SePay return. */
export function sePayReturn(params: SearchParams): SePayReturn | null {
  const { booking, status } = params;
  if (typeof booking !== "string" || !BOOKING_ID.test(booking)) return null;
  return { bookingId: booking, kind: (typeof status === "string" && KINDS[status]) || "returned" };
}

export interface SePayResultView {
  title: string;
  message: string;
  tone: "success" | "error" | "warning";
  actionLabel: string;
  /** Still waiting for SePay: offer to ask the server again. */
  canRecheck: boolean;
}

const PAID: ReadonlySet<BookingItemStatus> = new Set(["confirmed", "completed"]);
const CLOSED: ReadonlySet<BookingItemStatus> = new Set(["cancelled", "failed"]);

/** What the server's answer means for the customer; the order status is the only truth used. */
export function sePayResultView(itemStatus: BookingItemStatus, kind: SePayReturnKind): SePayResultView {
  if (PAID.has(itemStatus)) return {
    title: "Thanh toán thành công", tone: "success", actionLabel: "Xem đơn", canRecheck: false,
    message: "SePay đã xác nhận khoản thanh toán. Đơn của bạn đã được xác nhận.",
  };
  if (CLOSED.has(itemStatus)) return {
    title: "Đơn đã hủy", tone: "warning", actionLabel: "Xem đơn", canRecheck: false,
    message: "Đơn đã hết thời gian giữ chỗ. Nếu bạn đã thanh toán, SàiHành sẽ hoàn lại toàn bộ số tiền.",
  };
  if (kind !== "returned") return {
    title: "Thanh toán chưa hoàn tất", tone: "error", actionLabel: "Quay lại đơn để thử lại", canRecheck: false,
    message: "Bạn có thể thanh toán lại khi đơn còn trong thời gian giữ chỗ.",
  };
  return {
    title: "Đang chờ SePay xác nhận", tone: "warning", actionLabel: "Xem đơn", canRecheck: true,
    message: "Chuyển khoản có thể mất vài phút mới được ghi nhận. Bấm “Kiểm tra lại” sau ít phút.",
  };
}
