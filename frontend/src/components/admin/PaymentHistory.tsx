import { DepositSummary } from "@/components/bookings/DepositSummary";
import { PURPOSE_LABELS, isOwing } from "@/lib/booking/deposit";
import { formatCurrency, formatDateTime } from "@/lib/format";
import type { BookingDetail } from "@/types/booking";

const STATUS_LABELS: Record<string, string> = {
  succeeded: "Thành công", failed: "Thất bại", pending: "Đang chờ", cancelled: "Đã hủy", refund_needed: "Cần hoàn",
};
const PROVIDER_LABELS: Record<string, string> = { vnpay: "VNPAY", sepay: "SePay", simulated: "Mô phỏng" };

/** Every payment of the order (deposit, balance, full), oldest first, and what a deposit order still owes. */
export function PaymentHistory({ booking }: { booking: BookingDetail }) {
  if (booking.payments.length === 0 && !isOwing(booking.payment)) return null;
  return (
    <section className="adm-panel" aria-labelledby="payment-history-title">
      <h2 id="payment-history-title">Lịch sử thanh toán</h2>
      {isOwing(booking.payment) && <DepositSummary payment={booking.payment} />}
      {booking.payments.length > 0 && (
        <table className="sh-table">
          <caption className="sr-only">Các lần thanh toán của đơn</caption>
          <thead>
            <tr><th scope="col">Thời điểm</th><th scope="col">Khoản</th><th scope="col">Cổng</th>
              <th scope="col">Số tiền</th><th scope="col">Trạng thái</th></tr>
          </thead>
          <tbody>
            {booking.payments.map(record => (
              <tr key={record.id}>
                <td>{formatDateTime(record.paidAt ?? record.createdAt)}</td>
                <td>{PURPOSE_LABELS[record.purpose]}</td>
                <td>{PROVIDER_LABELS[record.provider] ?? record.provider}</td>
                <td>{formatCurrency(record.amount)}</td>
                <td>{STATUS_LABELS[record.status] ?? record.status}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  );
}
