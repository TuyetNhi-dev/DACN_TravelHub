"use client";

import { useState, type FormEvent } from "react";
import { FieldShell } from "@/components/services/ServiceFields";
import { useSectionSave } from "@/hooks/useSectionSave";
import { toNumber } from "@/lib/admin/forms";
import { MAX_CANCEL_REASON, paidCancelBounds, paidCancelProblem } from "@/lib/admin/refunds";
import { formatCurrency } from "@/lib/format";
import { cancelPaidBooking } from "@/services/admin";
import type { BookingDetail } from "@/types/booking";
import { SectionMessage } from "./tours/SectionMessage";

interface PaidCancelPanelProps {
  booking: BookingDetail;
  onChanged: (booking: BookingDetail) => void;
}

/**
 * A customer asks staff to cancel a paid order. A tour starts from the fee table's refund (staff may raise it to
 * waive the fee); a hotel or flight refunds what the partner's own cancellation fee leaves.
 */
export function PaidCancelPanel({ booking, onChanged }: PaidCancelPanelProps) {
  const bounds = paidCancelBounds(booking);
  const [amount, setAmount] = useState(booking.serviceType === "tour" ? String(bounds.min) : "");
  const [reason, setReason] = useState("");
  const [touched, setTouched] = useState(false);
  const { busy, fieldErrors, message, save } = useSectionSave();
  const problem = paidCancelProblem(amount, reason, bounds);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setTouched(true);
    if (problem || !window.confirm(`Hủy đơn và hoàn ${formatCurrency(toNumber(amount))} cho khách?`)) return;
    const next = await save(() => cancelPaidBooking(booking.id, toNumber(amount), reason), "Đã hủy đơn.");
    if (next) onChanged(next);
  }

  return (
    <form className="adm-panel" noValidate aria-busy={busy} aria-labelledby="paid-cancel-title"
      onSubmit={event => void submit(event)}>
      <h2 id="paid-cancel-title">Hủy đơn đã thanh toán</h2>
      <p className="adm-note">{boundsNote(booking, bounds)} Chỗ được trả lại; khoản hoàn vào trang Hoàn tiền.</p>
      <FieldShell fieldKey="refundAmount" label="Số tiền hoàn (VND)" required error={fieldErrors.refundAmount?.[0]}>
        {a11y => <input {...a11y} inputMode="numeric" value={amount} onChange={e => setAmount(e.target.value)} />}
      </FieldShell>
      <FieldShell fieldKey="paid-cancel-reason" label="Lý do" required error={fieldErrors.reason?.[0]}
        hint="Ví dụ: khách gọi tổng đài xin hủy, miễn phí do lỗi bên mình…">
        {a11y => <textarea {...a11y} rows={2} maxLength={MAX_CANCEL_REASON} value={reason}
          onChange={e => setReason(e.target.value)} />}
      </FieldShell>
      {touched && problem && <p className="sh-error" role="alert">{problem}</p>}
      <div className="adm-actions">
        <button type="submit" className="btn btn-outline adm-action-danger" disabled={busy}>
          {busy ? "Đang xử lý…" : "Hủy đơn và hoàn tiền"}
        </button>
      </div>
      <SectionMessage message={message} />
    </form>
  );
}

function boundsNote(booking: BookingDetail, bounds: { min: number; max: number }): string {
  const paid = `Khách đã trả ${formatCurrency(bounds.max)}.`;
  if (booking.serviceType !== "tour") return `${paid} Nhập số còn lại sau phí hủy của đối tác.`;
  const quote = booking.cancellationQuote;
  return quote
    ? `${paid} Theo bảng phí (còn ${quote.daysBeforeDeparture} ngày, phí ${quote.feePercent}%) hoàn `
      + `${formatCurrency(bounds.min)}; có thể tăng để miễn phí cho khách.`
    : paid;
}
