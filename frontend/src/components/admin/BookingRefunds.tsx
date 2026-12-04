"use client";

import { useState, type FormEvent } from "react";
import { useAdmin } from "@/components/admin/shell/AdminProvider";
import { Badge } from "@/components/ui/Badge";
import { useRefundResolution } from "@/hooks/useRefundResolution";
import { useResource } from "@/hooks/useResource";
import { MAX_REFUND_CODE_LENGTH, MAX_REFUND_REASON_LENGTH, refundStatusMeta } from "@/lib/admin/refunds";
import { formatCurrency, formatDateTime } from "@/lib/format";
import { getBookingActivity } from "@/services/admin";
import type { BookingActivity, BookingRefund, RefundOutcome } from "@/types/admin-ops";

const PENDING = "pending";

/**
 * Refunds owed after a customer cancelled a paid order. Pending ones are refunded by hand on the VNPAY portal, then
 * a branch manager or admin records the result here; simulated payments move no money, so theirs are done at once.
 */
export function BookingRefunds({ bookingId }: { bookingId: string }) {
  const { state, retry, replace } = useResource(`admin-booking-activity:${bookingId}`,
    signal => getBookingActivity(bookingId, signal));
  const canResolve = useAdmin().context.capabilities.manageCatalog;
  if (state.status === "loading") return <p role="status">Đang tải thông tin hoàn tiền…</p>;
  if (state.status === "error") {
    return (
      <p className="sh-error" role="alert">
        Chưa tải được thông tin hoàn tiền.{" "}
        <button type="button" className="btn btn-ghost" onClick={retry}>Thử lại</button>
      </p>
    );
  }
  const refunds = state.data.refunds;
  if (refunds.length === 0) return null;
  return (
    <section className="sh-panel" aria-labelledby="refunds-title">
      <h2 id="refunds-title">Hoàn tiền</h2>
      <ul>
        {refunds.map(refund => (
          <RefundRow key={refund.id} refund={refund} bookingId={bookingId}
            canResolve={canResolve && refund.status === PENDING} onResolved={replace} />
        ))}
      </ul>
    </section>
  );
}

interface RefundRowProps {
  refund: BookingRefund;
  bookingId: string;
  canResolve: boolean;
  onResolved: (activity: BookingActivity) => void;
}

function RefundRow({ refund, bookingId, canResolve, onResolved }: RefundRowProps) {
  const meta = refundStatusMeta(refund.status);
  return (
    <li>
      <strong>{formatCurrency(refund.amount)}</strong> <Badge tone={meta.tone}>{meta.label}</Badge>
      <small>
        {" · "}{formatDateTime(refund.createdAt)}{refund.reason ? ` · ${refund.reason}` : ""}
        {refund.providerRefundId && ` · Mã giao dịch hoàn: ${refund.providerRefundId}`}
      </small>
      {canResolve && <RefundResolveForm refundId={refund.id} bookingId={bookingId} onResolved={onResolved} />}
    </li>
  );
}

interface RefundResolveFormProps {
  refundId: string;
  bookingId: string;
  onResolved: (activity: BookingActivity) => void;
}

/** "Đã hoàn" asks for the VNPAY refund code, "Hoàn thất bại" for the reason; both close the refund for good. */
export function RefundResolveForm({ refundId, bookingId, onResolved }: RefundResolveFormProps) {
  const [outcome, setOutcome] = useState<RefundOutcome | null>(null);
  const [detail, setDetail] = useState("");
  const { busy, error, resolve, clearError } = useRefundResolution(bookingId, onResolved);

  function choose(next: RefundOutcome | null) {
    setOutcome(next);
    setDetail("");
    clearError();
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (outcome) void resolve(refundId, outcome, detail);
  }

  if (!outcome) return <ResolveChoices onChoose={choose} />;
  const succeeded = outcome === "succeeded";
  return (
    <form className="sh-form" onSubmit={submit} noValidate>
      <label className="sh-field">
        {succeeded ? "Mã giao dịch hoàn trên cổng VNPAY" : "Lý do hoàn thất bại"}
        <input value={detail} onChange={event => setDetail(event.target.value)} autoComplete="off" required
          maxLength={succeeded ? MAX_REFUND_CODE_LENGTH : MAX_REFUND_REASON_LENGTH} aria-invalid={error !== null} />
      </label>
      {error && <p className="sh-error" role="alert">{error}</p>}
      <div className="sh-state-actions">
        <button type="submit" className="btn btn-primary" disabled={busy}>{busy ? "Đang lưu…" : "Lưu"}</button>
        <button type="button" className="btn btn-outline" onClick={() => choose(null)} disabled={busy}>Hủy</button>
      </div>
    </form>
  );
}

function ResolveChoices({ onChoose }: { onChoose: (outcome: RefundOutcome) => void }) {
  return (
    <div className="sh-state-actions">
      <button type="button" className="btn btn-primary" onClick={() => onChoose("succeeded")}>Đã hoàn</button>
      <button type="button" className="btn btn-outline" onClick={() => onChoose("failed")}>Hoàn thất bại</button>
    </div>
  );
}
