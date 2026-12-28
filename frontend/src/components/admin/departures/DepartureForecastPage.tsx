"use client";

import Link from "next/link";
import { Badge } from "@/components/ui/Badge";
import { ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { DEPARTURES_HREF } from "@/lib/admin/departures";
import {
  DEMAND_NOTE, FORECAST_NOTE, RISK_LABELS, SIMULATED_NOTE, demandText, forecastText,
} from "@/lib/admin/forecast";
import { formatDate, formatDateTime } from "@/lib/format";
import { getDepartureForecast } from "@/services/admin-forecasts";
import type { DepartureForecastDetail } from "@/types/admin-forecast";
import { FarePlanSection } from "./FarePlanSection";
import { ForecastChart } from "./ForecastChart";

function Summary({ detail }: { detail: DepartureForecastDetail }) {
  const forecast = detail.forecast;
  const risk = forecast?.risk ? RISK_LABELS[forecast.risk] : null;
  return (
    <section className="adm-panel" aria-labelledby="forecast-summary">
      <h2 id="forecast-summary">Số khách dự kiến tại ngày khởi hành: {forecastText(forecast)}</h2>
      <DemandLine detail={detail} />
      {risk && <p><Badge tone={risk.tone}>{risk.label}</Badge>
        {forecast?.riskProbability !== null && ` · khả năng ${Math.round(100 * (forecast?.riskProbability ?? 0))}%`}
      </p>}
      {forecast && (
        <p className="adm-note">
          Đã thanh toán {forecast.paidNow} khách, còn {forecast.daysBefore} ngày, tối thiểu {detail.minGuests}.
          Tính lúc {formatDateTime(forecast.computedAt)}.
        </p>
      )}
      {forecast?.trainedOnSimulated && <p className="adm-warn">{SIMULATED_NOTE}</p>}
      <p className="adm-note">{FORECAST_NOTE}</p>
    </section>
  );
}

/** Unconstrained demand (what the fare plan reads) next to guests expected; nothing for older forecasts. */
function DemandLine({ detail }: { detail: DepartureForecastDetail }) {
  const demand = demandText(detail.forecast);
  if (!demand) return null;
  return (
    <>
      <p>Nhu cầu chưa kẹp theo số chỗ ({detail.capacity} chỗ): {demand}</p>
      <p className="adm-note">{DEMAND_NOTE}</p>
    </>
  );
}

/** /admin/departures/[id]/du-bao: the booking curve and the forecast of one departure (operators, own scope). */
export function DepartureForecastPage({ departureId }: { departureId: string }) {
  const { state, retry } = useResource(`admin:forecast:${departureId}`,
    signal => getDepartureForecast(departureId, signal));
  if (state.status === "loading") return <LoadingState label="Đang tải dự báo…" />;
  if (state.status === "error") {
    return <ErrorState error={state.error} onRetry={retry} backHref={DEPARTURES_HREF} backLabel="Lịch khởi hành" />;
  }
  const detail = state.data;
  return (
    <main id="main-content" className="sh-page adm-page">
      <header className="sh-page-head">
        <h1>Dự báo số khách: {detail.tourCode} ngày {formatDate(detail.departureDate)}</h1>
        <p>{detail.tourTitle}. <Link href={DEPARTURES_HREF}>Về danh sách lịch</Link></p>
      </header>
      <Summary detail={detail} />
      <section className="adm-panel" aria-labelledby="forecast-curve">
        <h2 id="forecast-curve">Đường cong đặt chỗ</h2>
        <ForecastChart detail={detail} />
      </section>
      <FarePlanSection departureId={departureId} />
    </main>
  );
}
