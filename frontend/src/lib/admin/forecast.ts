/** Pure helpers of the demand forecast screens. Tested in tests/forecast.test.cjs. */
import type { BadgeTone } from "@/components/ui/Badge";
import type { CurvePoint, DepartureForecast, ForecastRisk } from "@/types/admin-forecast";

export const SIMULATED_NOTE = "Mô hình huấn luyện trên dữ liệu mô phỏng.";
export const FORECAST_NOTE = "Dự báo chỉ để cảnh báo sớm; hệ thống không tự đổi hay hủy lịch.";

export const RISK_LABELS: Record<ForecastRisk, { label: string; tone: BadgeTone }> = {
  high: { label: "Nguy cơ thiếu khách cao", tone: "danger" },
  medium: { label: "Nguy cơ thiếu khách trung bình", tone: "warning" },
  low: { label: "Nguy cơ thiếu khách thấp", tone: "success" },
};

/** Days ahead the dashboard card looks at. */
export const AT_RISK_DAYS = 14;

export function forecastText(forecast: DepartureForecast | null | undefined): string {
  if (!forecast) return "Chưa có dự báo";
  if (forecast.predicted === null) return "Chưa đủ dữ liệu để dự báo";
  return `${Math.round(forecast.predicted)} khách (${forecast.low}–${forecast.high})`;
}

export const DEMAND_NOTE = "Nhu cầu chưa kẹp là số khách sẽ đặt nếu không giới hạn chỗ, dùng để phân bổ chỗ theo "
  + "hạng giá; số khách dự kiến = min(nhu cầu, số chỗ), dùng cho cảnh báo và biểu đồ.";

/** "21 khách (15–29)", or null when the forecast has no unconstrained demand (older rows, not enough data). */
export function demandText(forecast: DepartureForecast | null | undefined): string | null {
  if (!forecast || forecast.demand === null || forecast.demand === undefined) return null;
  return `${Math.round(forecast.demand)} khách (${forecast.demandLow}–${forecast.demandHigh})`;
}

export function forecastHref(departureId: string): string {
  return `/admin/departures/${encodeURIComponent(departureId)}/du-bao`;
}

const PAD = 24;
const MIN_DAYS = 30;

export interface ForecastChart {
  actualPath: string | null;
  forecastPath: string | null;
  bandPath: string | null;
  minY: number;
  capacityY: number;
  maxDays: number;
  x: (daysBefore: number) => number;
  y: (guests: number) => number;
}

interface ChartInput {
  capacity: number;
  minGuests: number;
  actual: CurvePoint[];
  forecast: DepartureForecast | null;
}

/** Days before departure run left to right (furthest left, the day it leaves at the right edge); guests go up. */
export function forecastChart(input: ChartInput, width: number, height: number): ForecastChart {
  const maxDays = Math.max(MIN_DAYS, input.forecast?.daysBefore ?? 0, ...input.actual.map(p => p.daysBefore));
  const x = (d: number) => PAD + ((maxDays - d) / maxDays) * (width - 2 * PAD);
  const y = (v: number) => height - PAD - (v / Math.max(1, input.capacity)) * (height - 2 * PAD);
  const f = input.forecast;
  const ready = f && f.predicted !== null && f.low !== null && f.high !== null;
  const start = ready ? `M${x(f.daysBefore)},${y(f.paidNow)}` : "";
  return {
    actualPath: stepPath(input.actual, x, y), maxDays, x, y,
    forecastPath: ready ? `${start} L${x(0)},${y(f.predicted!)}` : null,
    bandPath: ready ? `${start} L${x(0)},${y(f.high!)} L${x(0)},${y(f.low!)} Z` : null,
    minY: y(input.minGuests), capacityY: y(input.capacity),
  };
}

/** Bookings are counted on the day they were paid: flat until then, then a step up. */
function stepPath(points: CurvePoint[], x: (d: number) => number, y: (v: number) => number): string | null {
  const sorted = [...points].sort((a, b) => b.daysBefore - a.daysBefore);
  if (sorted.length === 0) return null;
  return sorted.slice(1).reduce((path, point) => `${path} H${x(point.daysBefore)} V${y(point.cumulativePaid)}`,
    `M${x(sorted[0].daysBefore)},${y(sorted[0].cumulativePaid)}`);
}

export const AT_RISK_HREF = "/admin/departures?atRisk=1";
const DAY_MS = 86_400_000;

/** Tomorrow to today + AT_RISK_DAYS, as ISO dates (calendar arithmetic in UTC, so no time-zone drift). */
export function atRiskRange(today: string): { from: string; to: string } {
  const start = Date.parse(`${today}T00:00:00Z`);
  const iso = (ms: number) => new Date(ms).toISOString().slice(0, 10);
  return { from: iso(start + DAY_MS), to: iso(start + AT_RISK_DAYS * DAY_MS) };
}
