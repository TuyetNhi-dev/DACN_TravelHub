import { apiGet, apiPost } from "@/lib/api-client";
import { isoDate, itemEnvelope, list, num, str, type Row } from "@/lib/decode";
import { decodeForecast } from "@/lib/admin/decode";
import type { DepartureForecastDetail, ForecastRun } from "@/types/admin-forecast";

const RESOURCE = "dự báo";

export function decodeForecastDetail(row: Row): DepartureForecastDetail {
  return {
    departureId: str(row, "departureId", RESOURCE), tourCode: str(row, "tourCode", RESOURCE),
    tourTitle: str(row, "tourTitle", RESOURCE), departureDate: isoDate(row, "departureDate", RESOURCE),
    capacity: num(row, "capacity", RESOURCE), minGuests: num(row, "minGuests", RESOURCE),
    actual: list(row.actual, p => ({ daysBefore: num(p, "daysBefore", RESOURCE),
      cumulativePaid: num(p, "cumulativePaid", RESOURCE) }), RESOURCE),
    forecast: decodeForecast(row.forecast),
  };
}

/** The booking curve and forecast of one departure; 404 outside the operator's view. */
export async function getDepartureForecast(departureId: string, signal?: AbortSignal)
  : Promise<DepartureForecastDetail> {
  return itemEnvelope(await apiGet(`/api/admin/departures/${encodeURIComponent(departureId)}/forecast`, signal),
    decodeForecastDetail, RESOURCE);
}

/** "Tính lại" (admins only): recomputes every forecast now, like the nightly job. */
export async function recomputeForecasts(): Promise<ForecastRun> {
  return itemEnvelope(await apiPost("/api/admin/forecasts/recompute"), row => ({
    computed: num(row, "computed", RESOURCE), computedAt: str(row, "computedAt", RESOURCE),
    method: str(row, "method", RESOURCE),
  }), RESOURCE);
}
