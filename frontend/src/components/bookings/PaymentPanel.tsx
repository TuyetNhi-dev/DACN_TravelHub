"use client";

import Link from "next/link";
import { formatCountdown, useCountdown } from "@/hooks/useCountdown";
import { useBookingPayment } from "@/hooks/useBookingPayment";
import { holdAnnouncement, isHoldWarning, rebookHref } from "@/lib/booking/hold";
import { paymentDueText } from "@/lib/booking/partner-payment";
import { formatCurrency, formatDateTime, formatTime } from "@/lib/format";
import { isOwing } from "@/lib/booking/deposit";
import type { BookingDetail } from "@/types/booking";
import { DepositSummary } from "./DepositSummary";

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
export function PaymentPanel(props: PaymentPanelProps) {
  const { booking } = props;
  const owing = isOwing(booking.payment);
  if (booking.paidAt && !owing) {
    return <p className="sh-success" role="status">Đã thanh toán lúc {formatDateTime(booking.paidAt)}.</p>;
  }
  if (owing && !booking.canPayBalance) return <DepositSummary payment={booking.payment!} />;
  if (!booking.canPay && !booking.canPayBalance) return null;
  return <PayingPanel {...props} />;
}

/** The order asks for money now: the deposit, the total, or the balance of a deposit order. */
function PayingPanel({ booking, onChanged, onReload }: PaymentPanelProps) {
  const left = useCountdown(booking.canPay ? booking.holdExpiresAt : null, booking.serverNow);
  const payment = useBookingPayment(booking.id, onChanged, onReload);
  const expired = left === 0;
  // A deposit and its balance go through VNPAY or the simulated payment only (SePay: full payments).
  const partial = booking.canPayBalance || booking.payment?.plan === "deposit";
  return (
    <section className="payment-panel" aria-labelledby="payment-title">
      <h2 id="payment-title">{booking.canPayBalance ? "Thanh toán phần còn lại" : "Thanh toán"}</h2>
      <PaymentNotes booking={booking} left={left} />
      <p className="payment-total">
        {amountLabel(booking)}: <strong>{formatCurrency(booking.amountDueNow ?? booking.total)}</strong>
      </p>
      {payment.error && <p className="sh-error" role="alert">{payment.error}</p>}
      <PaymentButtons canUseVnPay={booking.holdExpiresAt !== null || booking.canPayBalance}
        canUseSePay={!partial} canPaySimulated={booking.canPaySimulated} locked={expired} {...payment} />
      {expired && <ExpiredActions tourId={booking.tourId} onReload={onReload} />}
      <SandboxCaption simulated={booking.canPaySimulated} />
    </section>
  );
}

/** The balance summary, the hold countdown or the partner payment deadline, whichever applies. */
function PaymentNotes({ booking, left }: { booking: BookingDetail; left: number | null }) {
  const due = paymentDueText(booking);
  return (
    <>
      {booking.canPayBalance && <DepositSummary payment={booking.payment!} />}
      {left !== null && booking.holdExpiresAt && <HoldTimer seconds={left} deadline={booking.holdExpiresAt} />}
      {due && <p className="sh-hint" role="note">{due}</p>}
    </>
  );
}

function ExpiredActions({ tourId, onReload }: { tourId: string | null; onReload: () => void }) {
  return (
    <div className="sh-state-actions">
      <Link className="btn btn-primary" href={rebookHref(tourId)}>Đặt lại</Link>
      <button type="button" className="btn btn-outline" onClick={onReload}>Tải lại đơn</button>
    </div>
  );
}

function SandboxCaption({ simulated }: { simulated: boolean }) {
  return (
    <p className="sh-hotel-caption">
      VNPAY và SePay đang chạy ở môi trường thử nghiệm (sandbox).
      {simulated && " Thanh toán mô phỏng không trừ tiền thật."}
    </p>
  );
}

function amountLabel(booking: BookingDetail): string {
  if (booking.canPayBalance) return "Số tiền còn lại";
  return booking.payment?.plan === "deposit" ? "Tiền cọc" : "Số tiền";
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
  canUseSePay: boolean;
  canPaySimulated: boolean;
  /** The hold ran out: the server would refuse the payment, so the buttons stay disabled. */
  locked: boolean;
  busy: boolean;
  paySimulated: () => Promise<void>;
  payWithVnPay: () => Promise<void>;
  payWithSePay: () => Promise<void>;
}

function PaymentButtons(props: PaymentButtonsProps) {
  const { canUseVnPay, canUseSePay, canPaySimulated, locked, busy, paySimulated, payWithVnPay, payWithSePay } = props;
  const disabled = busy || locked;
  return (
    <div className="sh-state-actions">
      {canUseVnPay && (
        <button type="button" className="btn btn-primary" onClick={() => void payWithVnPay()} disabled={disabled}>
          Thanh toán qua VNPAY
        </button>
      )}
      {canUseSePay && (
        <button type="button" className="btn btn-primary" onClick={() => void payWithSePay()} disabled={disabled}>
          Thanh toán qua SePay (QR ngân hàng hoặc thẻ)
        </button>
      )}
      {canPaySimulated && (
        <button type="button" className="btn btn-outline" onClick={() => void paySimulated()} disabled={disabled}>
          {busy ? "Đang xử lý…" : "Thanh toán (mô phỏng)"}
        </button>
      )}
    </div>
  );
}
