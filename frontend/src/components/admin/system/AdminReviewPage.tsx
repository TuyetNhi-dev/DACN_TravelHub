"use client";

import { useState } from "react";
import { useAdmin } from "@/components/admin/shell/AdminProvider";
import { EmptyState, ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { ApiError } from "@/lib/api-client";
import { DEFAULT_REVIEW_DAYS, REVIEW_DAYS } from "@/lib/admin/assistant";
import { getAdminReview } from "@/services/admin-assistant";
import { ReviewFindings } from "./ReviewFindings";

const FORBIDDEN = 403;

/** "Rà soát": rule findings over the audit log with a short summary. Points to review, never verdicts. */
export function AdminReviewPage() {
  const { context } = useAdmin();
  const allowed = context.capabilities.manageStaff;
  const [days, setDays] = useState<number>(DEFAULT_REVIEW_DAYS);
  const { state, retry } = useResource(allowed ? `admin:review:${days}` : null,
    signal => getAdminReview(days, signal));

  if (!allowed) return <ErrorState error={new ApiError("Chỉ quản trị viên được xem trang rà soát.", FORBIDDEN)} />;
  return (
    <main id="main-content" className="sh-page adm-page">
      <header className="sh-page-head">
        <h1>Rà soát nhật ký</h1>
        <p>Các điểm cần xem xét do hệ thống tìm theo quy tắc. Đây là gợi ý để kiểm tra, không phải kết luận.</p>
      </header>
      <label className="sh-field adm-review-days">Khoảng thời gian
        <select value={days} onChange={event => setDays(Number(event.target.value))}>
          {REVIEW_DAYS.map(value => <option key={value} value={value}>{value} ngày gần nhất</option>)}
        </select>
      </label>
      {state.status === "loading" && <LoadingState label="Đang rà soát nhật ký…" />}
      {state.status === "error" && <ErrorState error={state.error} onRetry={retry} />}
      {state.status === "ready" && (
        <section className="adm-panel" aria-labelledby="review-summary-title">
          <h2 id="review-summary-title">Tóm tắt</h2>
          <p className="adm-briefing-summary">{state.data.summary}</p>
          {!state.data.usedAi && <p className="adm-note">Tóm tắt theo quy tắc (không dùng AI).</p>}
          {state.data.findings.length === 0
            ? <EmptyState title="Không thấy điểm nào cần xem xét." />
            : <ReviewFindings findings={state.data.findings} />}
        </section>
      )}
    </main>
  );
}
