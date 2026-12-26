"use client";

import Link from "next/link";
import { useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Pagination } from "@/components/ui/Pagination";
import { EmptyState, ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { REFUND_STATUS, refundPageCount, refundPeopleText, SECOND_APPROVER_NOTE } from "@/lib/admin/refunds";
import { SERVICE_LABELS } from "@/lib/booking/rules";
import { formatCurrency, formatDateTime } from "@/lib/format";
import { getRefundQueue, type RefundFilter } from "@/services/admin";
import type { RefundQueueItem, RefundStatus } from "@/types/admin-ops";
import { RefundResolveForm } from "../BookingRefunds";
import { useAdmin } from "../shell/AdminProvider";

const FIRST_PAGE: RefundFilter = { status: "pending", page: 1 };
const STATUS_FILTERS = Object.entries(REFUND_STATUS) as [RefundStatus, { label: string }][];

export function AdminRefundsPage() {
  return (
    <main id="main-content" className="sh-page adm-page">
      <div className="sh-page-head">
        <h1>Hoàn tiền</h1>
        <p>
          Khoản hoàn sau khi đơn đã thanh toán bị hủy. Khoản VNPAY được hoàn tay trên cổng VNPAY rồi ghi kết quả
          ở đây; thanh toán mô phỏng không chuyển tiền thật nên hoàn xong ngay.
        </p>
      </div>
      <RefundQueue />
    </main>
  );
}

function RefundQueue() {
  const { scope } = useAdmin();
  const [filter, setFilter] = useState<RefundFilter>(FIRST_PAGE);
  const { state, retry } = useResource(`admin-refunds:${scope}:${JSON.stringify(filter)}`,
    signal => getRefundQueue(filter, scope, signal));
  return <>
    <div className="sh-toolbar" role="group" aria-label="Lọc hoàn tiền">
      <label className="sh-field">Trạng thái<select name="status" value={filter.status}
        onChange={event => setFilter({ status: event.target.value as RefundStatus | "", page: 1 })}>
        <option value="">Tất cả</option>{STATUS_FILTERS.map(([value, meta]) =>
          <option key={value} value={value}>{meta.label}</option>)}
      </select></label>
    </div>
    {state.status === "loading" && <LoadingState label="Đang tải khoản hoàn…" />}
    {state.status === "error" && <ErrorState error={state.error} onRetry={retry} />}
    {state.status === "ready" && state.data.items.length === 0 && <EmptyState title="Không có khoản hoàn nào" />}
    {state.status === "ready" && state.data.items.length > 0 && (
      <>
        <ul className="adm-rows">
          {state.data.items.map(refund => <RefundCard key={refund.id} refund={refund} onResolved={retry} />)}
        </ul>
        <Pagination page={filter.page} pageCount={refundPageCount(state.data.total)} label="Trang hoàn tiền"
          onChange={page => setFilter({ ...filter, page })} />
      </>
    )}
  </>;
}

/** Resolving reloads the queue: the row leaves "chờ hoàn" and the dashboard count drops. */
function RefundCard({ refund, onResolved }: { refund: RefundQueueItem; onResolved: () => void }) {
  const meta = REFUND_STATUS[refund.status];
  return (
    <li className="adm-panel">
      <div className="adm-panel-head">
        <strong>{formatCurrency(refund.amount)}</strong>
        <Badge tone={meta.tone}>{meta.label}</Badge>
      </div>
      <p>
        <Link href={`/admin/bookings/${encodeURIComponent(refund.bookingId)}`}>{refund.bookingCode}</Link>
        {" · "}{SERVICE_LABELS[refund.serviceType]} · {refund.customerName}
        {refund.branchName ? ` · ${refund.branchName}` : " · Trực tuyến"}
      </p>
      <p className="adm-note">
        {formatDateTime(refund.createdAt)} · {refund.paymentProvider === "vnpay" ? "VNPAY" : "Thanh toán mô phỏng"}
        {refund.reason && ` · ${refund.reason}`}
        {refund.providerRefundId && ` · Mã giao dịch hoàn: ${refund.providerRefundId}`}
        {refundPeopleText(refund) && ` · ${refundPeopleText(refund)}`}
        {refund.retriedById && ` · Đã tạo lại thành khoản #${refund.retriedById}`}
      </p>
      {refund.status === "pending" && refund.needsSecondApprover &&
        <p className="adm-warn" role="note">{SECOND_APPROVER_NOTE}</p>}
      {refund.canResolve && refund.status === "pending" &&
        <RefundResolveForm refundId={refund.id} bookingId={refund.bookingId} onResolved={onResolved} />}
    </li>
  );
}
