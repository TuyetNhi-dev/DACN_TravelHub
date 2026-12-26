"use client";

import Link from "next/link";
import { useAdmin } from "@/components/admin/shell/AdminProvider";
import { useResource } from "@/hooks/useResource";
import { AT_RISK_DAYS, AT_RISK_HREF, atRiskRange } from "@/lib/admin/forecast";
import { vietnamToday } from "@/lib/format";
import { getAdminDepartures } from "@/services/admin-catalog";

/** "Lịch có nguy cơ thiếu khách (14 ngày tới)": the total of the filtered departure list, in the chosen scope. */
export function AtRiskCard() {
  const { scope } = useAdmin();
  const { from, to } = atRiskRange(vietnamToday());
  const { state, retry } = useResource(`admin:at-risk:${scope}:${from}`, signal => getAdminDepartures(
    { tourId: "", from, to, status: "", branchId: "", page: 1, pageSize: 1, atRisk: true }, scope, signal));
  return (
    <section className="adm-panel adm-at-risk" aria-labelledby="at-risk-title">
      <h2 id="at-risk-title">Lịch có nguy cơ thiếu khách ({AT_RISK_DAYS} ngày tới)</h2>
      {state.status === "loading" && <p className="adm-note">Đang tải…</p>}
      {state.status === "error" && (
        <p className="sh-error" role="alert">
          Chưa tải được dự báo.{" "}
          <button type="button" className="btn btn-ghost btn-small" onClick={retry}>Thử lại</button>
        </p>
      )}
      {state.status === "ready" && (
        <p>
          <strong className="adm-at-risk-count">{state.data.total}</strong> lịch theo dự báo có thể không đủ khách
          tối thiểu. <Link href={AT_RISK_HREF}>Xem danh sách</Link>
        </p>
      )}
    </section>
  );
}
