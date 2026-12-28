"use client";

import { Badge } from "@/components/ui/Badge";
import { useResource } from "@/hooks/useResource";
import {
  FARE_PLAN_EMPTY, FARE_PLAN_EXPLAINER, FARE_PLAN_SUGGESTION, FARE_STATE_LABELS, demandText,
} from "@/lib/admin/fare-plan";
import { formatCurrency, formatDate, formatDateTime } from "@/lib/format";
import { getFarePlan } from "@/services/admin-fare-plan";
import type { FareAllocation, FareAllocationRow } from "@/types/admin-forecast";

const COLUMNS = ["Hạng", "Giá người lớn", "Hạn mua", "Nhu cầu dự báo", "Mức giữ chỗ", "Đã bán", "Trạng thái"] as const;

/** "Phân bổ chỗ theo hạng giá" on the forecast page: the nightly plan of one departure (read only). */
export function FarePlanSection({ departureId }: { departureId: string }) {
  const { state, retry } = useResource(`admin:fare-plan:${departureId}`, signal => getFarePlan(departureId, signal));
  return (
    <section className="adm-panel" aria-labelledby="fare-plan-title">
      <h2 id="fare-plan-title">Phân bổ chỗ theo hạng giá</h2>
      <p className="adm-note">{FARE_PLAN_EXPLAINER}</p>
      {state.status === "loading" && <p className="adm-note">Đang tải phân bổ…</p>}
      {state.status === "error" && (
        <p className="sh-error" role="alert">
          Chưa tải được phân bổ chỗ.{" "}
          <button type="button" className="btn btn-ghost btn-small" onClick={retry}>Thử lại</button>
        </p>
      )}
      {state.status === "ready" && <FarePlanBody plan={state.data} />}
    </section>
  );
}

function FarePlanBody({ plan }: { plan: FareAllocation }) {
  if (plan.classes.length === 0) return <p className="adm-note">{FARE_PLAN_EMPTY}</p>;
  return (
    <>
      {!plan.enabled && <p className="adm-warn">{FARE_PLAN_SUGGESTION}</p>}
      <p className="adm-note">
        Còn {plan.seatsLeft} chỗ trống.{plan.computedAt ? ` Tính lúc ${formatDateTime(plan.computedAt)}.` : ""}
      </p>
      <div className="sh-table-wrap">
        <table className="sh-table sh-table--cards">
          <caption className="sr-only">Phân bổ chỗ theo hạng giá</caption>
          <thead><tr>{COLUMNS.map(column => <th key={column} scope="col">{column}</th>)}</tr></thead>
          <tbody>{plan.classes.map(row => <FareRow key={row.code} row={row} />)}</tbody>
        </table>
      </div>
    </>
  );
}

function FareRow({ row }: { row: FareAllocationRow }) {
  const [name, price, until, demand, level, sold, status] = COLUMNS;
  const state = FARE_STATE_LABELS[row.state];
  return (
    <tr>
      <th scope="row" data-label={name}>{row.name}</th>
      <td data-label={price}>{formatCurrency(row.adultPrice)}</td>
      <td data-label={until}>{row.lastPurchaseDate ? formatDate(row.lastPurchaseDate) : "Đến hạn ngừng bán"}</td>
      <td data-label={demand}>{demandText(row.forecastDemand)}</td>
      <td data-label={level}>{row.protectionLevel}</td>
      <td data-label={sold}>{row.sold}</td>
      <td data-label={status}><Badge tone={state.tone}>{state.label}</Badge></td>
    </tr>
  );
}
