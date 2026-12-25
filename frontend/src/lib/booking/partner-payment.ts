import { formatDateTime } from "@/lib/format";
import type { BookingDetail } from "@/types/booking";

/**
 * Hotels and ordinary flights: once staff confirm with the partner, the customer pays before paymentDueAt
 * (Booking:PartnerPaymentHours on the server); past it the order is cancelled. Null when nothing is due.
 */
export function paymentDueText(booking: Pick<BookingDetail, "canPay" | "paymentDueAt">): string | null {
  if (!booking.canPay || !booking.paymentDueAt) return null;
  return `Đối tác đã xác nhận. Vui lòng thanh toán trước ${formatDateTime(booking.paymentDueAt)}.`;
}
