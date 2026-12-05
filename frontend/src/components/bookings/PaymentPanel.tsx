"use client";

import { formatCountdown, useCountdown } from "@/hooks/useCountdown";
import { useBookingPayment } from "@/hooks/useBookingPayment";
import { formatCurrency, formatDateTime } from "@/lib/format";
import type { BookingDetail } from "@/types/booking";

interface PaymentPanelProps {
  booking: BookingDetail;
  onChanged: (booking: BookingDetail) => void;
  /** Reloads the order from the server, e.g. after its hold ran out. */
  onReload: () => void;
}

/**
 * Simulated payment, plus VNPAY sandbox for orders holding seats (tours, flight deals): the server needs the hold
 * deadline as VNPAY's expiry. No card data is asked for or stored here.
 */
export function PaymentPanel({ booking, onChanged, onReload }: PaymentPanelProps) {
  const left = useCountdown(booking.canPay ? booking.holdExpiresAt : null);
  const payment = useBookingPayment(booking.id, onChanged, onReload);

  if (booking.paidAt) {
    return <p className="sh-success" role="status">Đã thanh toán lúc {formatDateTime(booking.paidAt)}.</p>;
  }
  if (!booking.canPay) return null;
  const expired = left === 0;

  return (
    <section className="payment-panel" aria-labelledby="payment-title">
      <h2 id="payment-title">Thanh toán</h2>
      {left !== null && (
        <p className={expired ? "payment-timer is-expired" : "payment-timer"} role="timer" aria-live="off">
          {expired ? "Đã hết thời gian giữ chỗ." : <>Giữ chỗ còn <strong>{formatCountdown(left)}</strong></>}
        </p>
      )}
      <p className="payment-total">Số tiền: <strong>{formatCurrency(booking.total)}</strong></p>
      {payment.error && <p className="sh-error" role="alert">{payment.error}</p>}
      {expired
        ? <button type="button" className="btn btn-outline" onClick={onReload}>Tải lại đơn</button>
        : <PaymentButtons canUseVnPay={booking.holdExpiresAt !== null} {...payment} />}
      <p className="sh-hotel-caption">
        VNPAY và SePay đang chạy ở môi trường thử nghiệm (sandbox). Thanh toán mô phỏng không trừ tiền thật.
      </p>
    </section>
  );
}

interface PaymentButtonsProps {
  canUseVnPay: boolean;
  busy: boolean;
  paySimulated: () => Promise<void>;
  payWithVnPay: () => Promise<void>;
  payWithSePay: () => Promise<void>;
}

function PaymentButtons({ canUseVnPay, busy, paySimulated, payWithVnPay, payWithSePay }: PaymentButtonsProps) {
  return (
    <div className="sh-state-actions">
      {canUseVnPay && (
        <button type="button" className="btn btn-primary" onClick={() => void payWithVnPay()} disabled={busy}>
          Thanh toán qua VNPAY
        </button>
      )}
      <button type="button" className="btn btn-primary" onClick={() => void payWithSePay()} disabled={busy}>
        Thanh toán qua SePay (QR ngân hàng hoặc thẻ)
      </button>
      <button type="button" className="btn btn-outline" onClick={() => void paySimulated()} disabled={busy}>
        {busy ? "Đang xử lý…" : "Thanh toán (mô phỏng)"}
      </button>
    </div>
  );
}
