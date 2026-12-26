"use client";

import { usePartialCancel } from "@/hooks/usePartialCancel";
import { formatCurrency } from "@/lib/format";
import type { PartialCancelQuote } from "@/types/admin-ops";
import type { BookingDetail } from "@/types/booking";

const TYPE_LABELS: Record<string, string> = { adult: "Người lớn", child: "Trẻ em", infant: "Em bé" };

/**
 * "Hủy bớt khách" on a paid tour order (branch managers, admins): pick travellers, read the fee-table quote, then
 * confirm the refund (raise it only to waive the fee) and the reason. Seats go back and a new ticket replaces the old.
 */
export function PartialCancelPanel({ booking, onChanged }: {
  booking: BookingDetail; onChanged: (booking: BookingDetail) => void;
}) {
  const state = usePartialCancel(booking, onChanged);
  return (
    <section className="adm-panel" aria-labelledby="partial-cancel-title">
      <h2 id="partial-cancel-title">Hủy bớt khách</h2>
      <fieldset className="sh-form">
        <legend className="adm-note">
          Chọn khách cần hủy (không chọn khách đã check-in; còn ít nhất 1 người lớn).
        </legend>
        {booking.passengers.map(passenger => passenger.id && (
          <label key={passenger.id} className="sh-check">
            <input type="checkbox" checked={state.chosen.includes(passenger.id)}
              onChange={() => state.toggle(passenger.id!)} />
            {passenger.fullName} · {TYPE_LABELS[passenger.passengerType] ?? passenger.passengerType}
          </label>
        ))}
      </fieldset>
      {state.quote ? <QuoteForm state={state} quote={state.quote} /> : (
        <button type="button" className="btn btn-outline" disabled={state.busy} onClick={state.loadQuote}>
          {state.busy ? "Đang tính…" : "Xem phí và số tiền hoàn"}
        </button>
      )}
      {state.error && <p className="sh-error" role="alert">{state.error}</p>}
    </section>
  );
}

function QuoteForm({ state, quote }: { state: ReturnType<typeof usePartialCancel>; quote: PartialCancelQuote }) {
  return (
    <div className="sh-form">
      <p className="adm-note">
        Phần bị hủy {formatCurrency(quote.cancelledAmount)} · còn {quote.daysBeforeDeparture} ngày, phí{" "}
        {quote.feePercent}% ({formatCurrency(quote.fee)}) · theo bảng phí hoàn {formatCurrency(quote.policyRefund)}.
        Trả {quote.seats} chỗ; vé cũ hết hiệu lực.
      </p>
      <label className="sh-field">
        Số tiền hoàn (VND), tăng để miễn/giảm phí
        <input inputMode="numeric" value={state.amount} onChange={e => state.setAmount(e.target.value)} />
      </label>
      <label className="sh-field">
        Lý do (5–500 ký tự, nội bộ)
        <textarea rows={2} maxLength={500} value={state.reason} onChange={e => state.setReason(e.target.value)} />
      </label>
      <button type="button" className="btn btn-outline adm-action-danger" disabled={state.busy}
        onClick={state.submit}>
        {state.busy ? "Đang xử lý…" : `Hủy ${state.chosen.length} khách và hoàn tiền`}
      </button>
    </div>
  );
}
