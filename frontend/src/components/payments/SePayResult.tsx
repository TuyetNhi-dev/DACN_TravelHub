"use client";

import Link from "next/link";
import { EmptyState, ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { Icon, type IconName } from "@/components/ui/Icon";
import { useResource } from "@/hooks/useResource";
import { sePayResultView, type SePayResultView, type SePayReturn } from "@/lib/booking/sepay-return";
import { verifySePayPayment } from "@/services/bookings";

const TONE_ICONS: Record<SePayResultView["tone"], IconName> = { success: "check", error: "alert", warning: "clock" };

/** Shown after SePay sends the customer back; the server checks the order with SePay before saying anything. */
export function SePayResult({ result }: { result: SePayReturn | null }) {
  const bookingId = result?.bookingId ?? null;
  const { state, retry } = useResource(bookingId, signal => verifySePayPayment(bookingId ?? "", signal));
  return (
    <main id="main-content" className="container sh-page">
      <h1 className="sr-only">Kết quả thanh toán</h1>
      {result === null ? (
        <EmptyState title="Không có kết quả thanh toán" icon="wallet">
          <p>Trang này chỉ mở được khi SePay chuyển bạn về sau khi thanh toán.</p>
          <Link className="btn btn-outline" href="/don-hang">Xem đơn của tôi</Link>
        </EmptyState>
      ) : state.status === "loading" ? (
        <LoadingState label="Đang kiểm tra thanh toán với SePay…" />
      ) : state.status === "error" ? (
        <ErrorState error={state.error} onRetry={retry} backHref="/don-hang" backLabel="Xem đơn của tôi" />
      ) : (
        <ResultCard view={sePayResultView(state.data.itemStatus, result.kind)} bookingId={result.bookingId}
          onRecheck={retry} />
      )}
    </main>
  );
}

function ResultCard({ view, bookingId, onRecheck }: { view: SePayResultView; bookingId: string;
  onRecheck: () => void }) {
  return (
    <section className={`sh-state sh-state--${view.tone}`} role={view.tone === "success" ? "status" : "alert"}>
      <span className="sh-state-icon" aria-hidden="true"><Icon name={TONE_ICONS[view.tone]} size={22} /></span>
      <h2>{view.title}</h2>
      <p>{view.message}</p>
      <div className="sh-state-actions">
        {view.canRecheck && (
          <button type="button" className="btn btn-primary" onClick={onRecheck}>Kiểm tra lại</button>
        )}
        <Link className={view.canRecheck ? "btn btn-outline" : "btn btn-primary"}
          href={`/don-hang/${encodeURIComponent(bookingId)}`}>{view.actionLabel}</Link>
      </div>
    </section>
  );
}
