import { DEPOSIT_RULE, balanceDueLabel } from "@/lib/booking/deposit";
import { formatCurrency } from "@/lib/format";
import type { BookingPayment } from "@/types/booking";

/** "Đã trả / Còn lại / Hạn trả" of a deposit order, with what happens when the deadline passes. */
export function DepositSummary({ payment }: { payment: BookingPayment }) {
  return (
    <div className="deposit-summary">
      <dl className="contact-list">
        <div><dt>Đã trả</dt><dd>{formatCurrency(payment.amountPaid)}</dd></div>
        <div><dt>Còn lại</dt><dd><strong>{formatCurrency(payment.balanceDue)}</strong></dd></div>
        <div><dt>Hạn trả</dt><dd>{balanceDueLabel(payment.balanceDueAt)}</dd></div>
      </dl>
      <p className="sh-hint" role="note">{DEPOSIT_RULE} Vé điện tử có sau khi thanh toán đủ.</p>
    </div>
  );
}
