"use client";

import { Badge } from "@/components/ui/Badge";
import { useResource } from "@/hooks/useResource";
import { formatCurrency, formatDateTime } from "@/lib/format";
import { getBookingActivity } from "@/services/admin";
import type { BookingRefund } from "@/types/admin-ops";

const PENDING = "pending";

/**
 * Refunds owed after a customer cancelled a paid order. Pending ones must be refunded by hand on the VNPAY portal;
 * simulated payments move no money, so theirs are recorded as done.
 */
export function BookingRefunds({ bookingId }: { bookingId: string }) {
  const { state, retry } = useResource(`admin-booking-activity:${bookingId}`,
    signal => getBookingActivity(bookingId, signal));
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
      <ul>{refunds.map(refund => <RefundRow key={refund.id} refund={refund} />)}</ul>
    </section>
  );
}

function RefundRow({ refund }: { refund: BookingRefund }) {
  const pending = refund.status === PENDING;
  return (
    <li>
      <strong>{formatCurrency(refund.amount)}</strong>{" "}
      <Badge tone={pending ? "warning" : "success"}>{pending ? "Cần hoàn qua VNPAY" : "Đã ghi nhận hoàn"}</Badge>
      <small> · {formatDateTime(refund.createdAt)}{refund.reason ? ` · ${refund.reason}` : ""}</small>
    </li>
  );
}
