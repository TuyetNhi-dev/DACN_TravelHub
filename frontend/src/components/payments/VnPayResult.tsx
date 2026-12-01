"use client";

import Link from "next/link";
import { EmptyState, ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { Icon, type IconName } from "@/components/ui/Icon";
import { useResource } from "@/hooks/useResource";
import { vnPayResultHref, vnPayResultView } from "@/lib/booking/vnpay-return";
import { verifyVnPayReturn } from "@/services/payments";
import type { VnPayReturnResult } from "@/types/payment";

const TONE_ICONS: Record<ReturnType<typeof vnPayResultView>["tone"], IconName> = {
  success: "check", error: "alert", warning: "clock",
};

/** Shown after VNPAY sends the customer back; the server verifies the signature and settles the order. */
export function VnPayResult({ query }: { query: string | null }) {
  const { state, retry } = useResource(query, signal => verifyVnPayReturn(query ?? "", signal));
  return (
    <main id="main-content" className="container sh-page">
      <h1 className="sr-only">Kết quả thanh toán</h1>
      {query === null ? (
        <EmptyState title="Không có kết quả thanh toán" icon="wallet">
          <p>Trang này chỉ mở được khi VNPAY chuyển bạn về sau khi thanh toán.</p>
          <Link className="btn btn-outline" href="/bookings">Xem đơn của tôi</Link>
        </EmptyState>
      ) : state.status === "loading" ? (
        <LoadingState label="Đang xác nhận kết quả thanh toán…" />
      ) : state.status === "error" ? (
        <ErrorState error={state.error} onRetry={retry} backHref="/bookings" backLabel="Xem đơn của tôi" />
      ) : (
        <ResultCard result={state.data} />
      )}
    </main>
  );
}

function ResultCard({ result }: { result: VnPayReturnResult }) {
  const view = vnPayResultView(result.status);
  return (
    <section className={`sh-state sh-state--${view.tone}`} role={view.tone === "success" ? "status" : "alert"}>
      <span className="sh-state-icon" aria-hidden="true"><Icon name={TONE_ICONS[view.tone]} size={22} /></span>
      <h2>{view.title}</h2>
      <p>{result.message}</p>
      <div className="sh-state-actions">
        <Link className="btn btn-primary" href={vnPayResultHref(result.bookingId)}>{view.actionLabel}</Link>
      </div>
    </section>
  );
}
