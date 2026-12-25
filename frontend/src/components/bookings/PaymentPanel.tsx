"use client";

import Link from "next/link";
import { formatCountdown, useCountdown } from "@/hooks/useCountdown";
import { useBookingPayment } from "@/hooks/useBookingPayment";
import { holdAnnouncement, isHoldWarning, rebookHref } from "@/lib/booking/hold";
import { paymentDueText } from "@/lib/booking/partner-payment";
import { formatCurrency, formatDateTime, formatTime } from "@/lib/format";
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
  const left = useCountdown(booking.canPay ? booking.holdExpiresAt : null, booking.serverNow);
  const payment = useBookingPayment(booking.id, onChanged, onReload);

  if (booking.paidAt) {
    return <p className="sh-success" role="status">Đã thanh toán lúc {formatDateTime(booking.paidAt)}.</p>;
  }
  if (!booking.canPay) return null;
  const expired = left === 0;

  return (
    <section className="payment-panel" aria-labelledby="payment-title">
      <h2 id="payment-title">Thanh toán</h2>
      {left !== null && booking.holdExpiresAt && (
        <HoldTimer seconds={left} deadline={booking.holdExpiresAt} />
      )}
      {paymentDueText(booking) && <p className="sh-hint" role="note">{paymentDueText(booking)}</p>}
      <p className="payment-total">Số tiền: <strong>{formatCurrency(booking.total)}</strong></p>
      {payment.error && <p className="sh-error" role="alert">{payment.error}</p>}
      <PaymentButtons canUseVnPay={booking.holdExpiresAt !== null} canPaySimulated={booking.canPaySimulated}
        locked={expired} {...payment} />
      {expired && (
        <div className="sh-state-actions">
          <Link className="btn btn-primary" href={rebookHref(booking.tourId)}>Đặt lại</Link>
          <button type="button" className="btn btn-outline" onClick={onReload}>Tải lại đơn</button>
        </div>
      )}
      <p className="sh-hotel-caption">
        VNPAY và SePay đang chạy ở môi trường thử nghiệm (sandbox).
        {booking.canPaySimulated && " Thanh toán mô phỏng không trừ tiền thật."}
      </p>
    </section>
  );
}

/**
 * The visible timer is not live (a reader would hear every second); a separate polite region speaks only when
 * the state changes: under two minutes, then expired.
 */
function HoldTimer({ seconds, deadline }: { seconds: number; deadline: string }) {
  const expired = seconds === 0;
  const tone = expired ? " is-expired" : isHoldWarning(seconds) ? " is-warning" : "";
  return (
    <>
      <p className={`payment-timer${tone}`} role="timer" aria-live="off">
        {expired
          ? <strong>Hết thời gian giữ chỗ</strong>
          : <>Giữ chỗ còn <strong>{formatCountdown(seconds)}</strong> · đến {formatTime(deadline)}</>}
      </p>
      <p className="sr-only" aria-live="polite" aria-atomic="true">{holdAnnouncement(seconds)}</p>
    </>
  );
}

interface PaymentButtonsProps {
  canUseVnPay: boolean;
  /** Off unless the server allows it (Booking:SimulatedPaymentEnabled). */
  canPaySimulated: boolean;
  /** The hold ran out: the server would refuse the payment, so the buttons stay disabled. */
  locked: boolean;
  busy: boolean;
  paySimulated: () => Promise<void>;
  payWithVnPay: () => Promise<void>;
  payWithSePay: () => Promise<void>;
}

function PaymentButtons(props: PaymentButtonsProps) {
  const { canUseVnPay, canPaySimulated, locked, busy, paySimulated, payWithVnPay, payWithSePay } = props;
  const disabled = busy || locked;
  return (
    <div className="sh-state-actions">
      {canUseVnPay && (
        <button type="button" className="btn btn-primary" onClick={() => void payWithVnPay()} disabled={disabled}>
          Thanh toán qua VNPAY
        </button>
      )}
      <button type="button" className="btn btn-primary" onClick={() => void payWithSePay()} disabled={disabled}>
        Thanh toán qua SePay (QR ngân hàng hoặc thẻ)
      </button>
      {canPaySimulated && (
        <button type="button" className="btn btn-outline" onClick={() => void paySimulated()} disabled={disabled}>
          {busy ? "Đang xử lý…" : "Thanh toán (mô phỏng)"}
        </button>
      )}
    </div>
  );
}
