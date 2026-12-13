/** Pure helpers of /admin/thong-ke: filters, wording of the cards, chart scales and shares. */
import { niceMax } from "@/lib/admin/dashboard";
import type { StatFigure, StatsFilter } from "@/types/admin-stats";

export const PERIOD_PRESETS = [7, 30, 90] as const;
export const DEFAULT_DAYS = 30;
/** Same limit as AdminStatsRules.MaxDays: longer ranges are refused by the API. */
export const MAX_DAYS = 400;
const DAY_MS = 86_400_000;
const TICKS = 4;

export const SERVICE_OPTIONS: { value: StatsFilter["serviceType"]; label: string }[] = [
  { value: "", label: "Tất cả dịch vụ" }, { value: "tour", label: "Tour" },
  { value: "hotel", label: "Khách sạn" }, { value: "flight", label: "Vé máy bay" },
];

const STATUS_LABELS: Record<string, string> = {
  pending: "Đang giữ chỗ", awaiting_supplier: "Chờ đối tác", awaiting_payment: "Chờ thanh toán",
  confirmed: "Đã xác nhận", completed: "Hoàn tất", cancelled: "Đã hủy", failed: "Đối tác từ chối",
};
const PROVIDER_LABELS: Record<string, string> = { simulated: "Mô phỏng", vnpay: "VNPAY", sepay: "SePay" };
export const statusLabel = (status: string) => STATUS_LABELS[status] ?? status;
export const providerLabel = (provider: string) => PROVIDER_LABELS[provider] ?? provider;

const dayNumber = (isoDate: string) => Date.parse(`${isoDate}T00:00:00Z`) / DAY_MS;
const isoFromDay = (day: number) => new Date(day * DAY_MS).toISOString().slice(0, 10);

/** The last `days` days up to and including today. */
export function presetRange(days: number, today: string): Pick<StatsFilter, "from" | "to"> {
  return { from: isoFromDay(dayNumber(today) - days + 1), to: today };
}

export function defaultStatsFilter(today: string): StatsFilter {
  return { ...presetRange(DEFAULT_DAYS, today), serviceType: "" };
}

/** Days covered by the filter (both ends included), or null when a date is missing. */
export function rangeDays(filter: Pick<StatsFilter, "from" | "to">): number | null {
  if (!filter.from || !filter.to) return null;
  return dayNumber(filter.to) - dayNumber(filter.from) + 1;
}

/** Why the range cannot be asked for, or null when it can (the API checks the same rules). */
export function rangeError(filter: Pick<StatsFilter, "from" | "to">): string | null {
  const days = rangeDays(filter);
  if (days === null) return "Chọn đủ ngày bắt đầu và ngày kết thúc.";
  if (days < 1) return "Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.";
  if (days > MAX_DAYS) return `Chỉ xem được tối đa ${MAX_DAYS} ngày một lần.`;
  return null;
}

const numberText = (value: number, digits = 1) => value.toLocaleString("vi-VN", { maximumFractionDigits: digits });
export const percentText = (value: number | null) => (value === null ? "—" : `${numberText(value)}%`);

export interface ChangeText {
  text: string;
  /** good/bad already account for whether a rise is welcome (a higher cancel rate is bad). */
  tone: "good" | "bad" | "flat" | "none";
}

export function changeText(figure: StatFigure, higherIsBetter = true): ChangeText {
  const percent = figure.changePercent;
  if (percent === null) return { text: "Kỳ trước chưa có số liệu để so sánh", tone: "none" };
  if (percent === 0) return { text: "Bằng kỳ trước", tone: "flat" };
  const rising = percent > 0;
  return { text: `${rising ? "Tăng" : "Giảm"} ${numberText(Math.abs(percent))}% so với kỳ trước`,
    tone: rising === higherIsBetter ? "good" : "bad" };
}

/** "2026-12-13" → "13/12"; "2026-12" → "T12/2026". */
export function bucketLabel(bucket: string, groupBy: "day" | "month"): string {
  const [year, month, day] = bucket.split("-");
  return groupBy === "month" ? `T${Number(month)}/${year}` : `${day}/${month}`;
}

export interface ValueScale {
  top: number;
  bottom: number;
  ticks: number[];
}

/** Axis from a round negative bottom (only when a value is below 0) to a round top; 0 is always a tick. */
export function valueScale(values: number[]): ValueScale {
  const top = niceMax(Math.max(0, ...values));
  const bottom = -niceMax(Math.max(0, ...values.map(value => -value)));
  if (top === 0 && bottom === 0) return { top: 0, bottom: 0, ticks: [0] };
  const step = niceMax((top - bottom) / TICKS);
  const ticks: number[] = [];
  for (let tick = Math.floor(bottom / step) * step; tick <= top + step / 2; tick += step) ticks.push(tick);
  return { top: Math.max(top, ticks[ticks.length - 1]), bottom: Math.min(bottom, ticks[0]), ticks };
}

export interface ShareSegment {
  key: string;
  label: string;
  amount: number;
  percent: number;
}

/** Each provider's share of the money collected; nothing when nothing was collected. */
export function providerShares(items: { key: string; amount: number }[]): ShareSegment[] {
  const total = items.reduce((sum, item) => sum + Math.max(item.amount, 0), 0);
  if (total === 0) return [];
  return items.filter(item => item.amount > 0).map(item => ({ key: item.key, label: providerLabel(item.key),
    amount: item.amount, percent: Math.round((item.amount / total) * 1000) / 10 }));
}
