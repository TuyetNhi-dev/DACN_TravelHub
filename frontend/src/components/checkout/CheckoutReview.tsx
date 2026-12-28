"use client";

import Link from "next/link";
import { useState } from "react";
import { CancellationTiersTable } from "@/components/bookings/CancellationTiersTable";
import { PriceSummary } from "@/components/bookings/PriceSummary";
import { ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { orderContact, type AccountContact, type CheckoutDraft } from "@/lib/booking/checkout";
import { holdButtonHint } from "@/lib/booking/hold";
import { formatCurrency, formatDate } from "@/lib/format";
import { fareLabel, quoteFareClass } from "@/lib/tours/fare-classes";
import { quoteTourBooking } from "@/services/bookings";
import type { PaymentPlan, TourQuote, TourQuoteRequest } from "@/types/booking";
import { PaymentPlanChoice } from "./PaymentPlanChoice";
import type { TourDeparture } from "@/types/tour";

interface CheckoutReviewProps {
  request: TourQuoteRequest;
  departure: TourDeparture;
  account: AccountContact;
  draft: CheckoutDraft;
  holdMinutes: number;
  busy: boolean;
  error: string;
  /** Back to "Điền thông tin"; the draft is kept. */
  editHref: string;
  /** Changes when the price must be read again (the class changed at booking): the quote reloads. */
  quoteKey: string;
  /** The plan chosen and the fare class the quote showed (null when seats are not sold by class). */
  onConfirm: (plan: PaymentPlan, fareClass: string | null) => void;
}

/** "Xác nhận": the server's price for exactly this order, everything typed, and the only button that books. */
export function CheckoutReview(props: CheckoutReviewProps) {
  const { request, departure, busy, error, editHref, quoteKey, onConfirm } = props;
  const { state, retry } = useResource(`tour-quote:${JSON.stringify(request)}:${quoteKey}`,
    signal => quoteTourBooking(request, signal));
  const quote = state.status === "ready" ? state.data : null;
  const [agreed, setAgreed] = useState(false);
  const [plan, setPlan] = useState<PaymentPlan>("full");
  // A deposit chosen on an earlier quote is dropped when the server no longer offers it.
  const chosen: PaymentPlan = quote?.deposit ? plan : "full";
  return (
    <div className="sh-form">
      {state.status === "loading" && <LoadingState label="Đang tính giá với SàiHành…" />}
      {state.status === "error" && (
        <ErrorState error={state.error} onRetry={retry} backHref={editHref} backLabel="Sửa thông tin" />
      )}
      {quote && <QuotePanel quote={quote} seatsSeen={departure.availableSeats} />}
      {quote && <PaymentPlanChoice quote={quote} plan={chosen} onChange={setPlan} />}
      <ReviewDetails {...props} />
      <CancellationSection nonRefundable={departure.isNonRefundable} />
      <label className="sh-check">
        <input type="checkbox" checked={agreed} onChange={event => setAgreed(event.target.checked)} />
        Tôi đã đọc và đồng ý <Link href="/dieu-khoan" target="_blank">Điều khoản sử dụng</Link> và chính sách hủy.
      </label>
      {error && <p className="sh-error" role="alert">{error}</p>}
      <div className="sh-state-actions">
        <Link className="btn btn-outline" href={editHref} aria-disabled={busy}>Sửa</Link>
        <button type="button" className="btn btn-primary" onClick={() => onConfirm(chosen, quoteFareClass(quote))}
          aria-describedby="checkout-hold-hint"
          disabled={busy || !agreed || !quote}>
          {busy ? "Đang tạo đơn…" : "Xác nhận & thanh toán"}
        </button>
      </div>
      <small id="checkout-hold-hint" className="sh-hint">{holdButtonHint(props.holdMinutes)}</small>
    </div>
  );
}

function CancellationSection({ nonRefundable }: { nonRefundable: boolean }) {
  return (
    <section className="sh-panel" aria-labelledby="checkout-cancel-title">
      <h2 id="checkout-cancel-title">Chính sách hủy</h2>
      <p className="sh-hint">
        Đơn chưa thanh toán tự hết hạn, không mất phí. Đơn đã thanh toán (cả đơn đặt cọc) hủy theo bảng sau, phí tính
        trên giá trị tour:
      </p>
      <CancellationTiersTable />
      {nonRefundable && <p className="sh-hint" role="note">Lịch giá ưu đãi: hủy không được hoàn tiền.</p>}
    </section>
  );
}

/** Seats are re-read with the price: say so when fewer are left than the tour page showed. */
function QuotePanel({ quote, seatsSeen }: { quote: TourQuote; seatsSeen: number }) {
  const lines = quote.priceLines.map(line => ({
    label: `${line.label} × ${line.quantity}`, value: formatCurrency(line.amount),
  }));
  if (quote.discount > 0) lines.push({ label: "Mã giảm giá", value: `−${formatCurrency(quote.discount)}` });
  return (
    <section className="sh-panel" aria-labelledby="checkout-price-title">
      <h2 id="checkout-price-title">Giá do SàiHành tính</h2>
      {quote.fare && <p className="sh-hint" role="note">Hạng giá: {fareLabel(quote.fare)}</p>}
      {quote.seatsLeft < seatsSeen && (
        <p className="sh-hint" role="status">Lịch này vừa còn {quote.seatsLeft} chỗ trống.</p>
      )}
      <PriceSummary lines={lines} total={quote.total} totalLabel="Tổng thanh toán" />
    </section>
  );
}

function ReviewDetails({ departure, account, draft }: CheckoutReviewProps) {
  const contact = orderContact(draft.contact, account) ?? { ...draft.contact, email: draft.contact.email || null };
  return (
    <section className="sh-panel" aria-labelledby="checkout-review-title">
      <h2 id="checkout-review-title">Xem lại thông tin</h2>
      <dl className="contact-list">
        <div><dt>Khởi hành</dt><dd>{formatDate(departure.departureDate)} · {departure.departureFrom}</dd></div>
        {draft.passengers.map((passenger, index) => (
          <div key={index}>
            <dt>Khách {index + 1}</dt>
            <dd>
              {passenger.fullName}{passenger.birthDate ? ` · ${formatDate(passenger.birthDate)}` : ""}
              {passenger.note?.trim() && (
                <small className="sh-passenger-note-text">Ghi chú: {passenger.note.trim()}</small>
              )}
            </dd>
          </div>
        ))}
        <div>
          <dt>{draft.contact.forOther ? "Người liên hệ (đặt hộ)" : "Liên hệ"}</dt>
          <dd>{contact.fullName} · {contact.phone}{contact.email ? ` · ${contact.email}` : ""}</dd>
        </div>
        {draft.invoice.wanted && (
          <div><dt>Hóa đơn công ty</dt><dd>{draft.invoice.companyName} · MST {draft.invoice.taxCode}</dd></div>
        )}
      </dl>
    </section>
  );
}
