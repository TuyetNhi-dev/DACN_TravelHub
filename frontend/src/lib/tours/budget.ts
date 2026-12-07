/**
 * Pure rules of "Đi đâu với ngân sách của bạn?". Limits mirror TourBudgetRules on the server, which checks them again
 * and does all pricing and ranking (the booking formula, no promotion).
 */
import { shiftMonth } from "@/lib/flights/calendar";
import { formatCurrency } from "@/lib/format";
import { validRegion, type Region } from "@/lib/tours/departure-region";
import type { BudgetTour } from "@/types/tour";

export const MIN_BUDGET = 500_000;
export const MAX_BUDGET = 500_000_000;
/** Mirrors BookingLimits.MaxTourTravelers: adults + children in one order. */
export const MAX_TRAVELERS = 20;
/** Months offered in the month filter, from the current one. */
export const MONTH_OPTIONS = 12;
const MAX_BUDGET_DIGITS = 9;

export const QUICK_BUDGETS = [
  { label: "5tr", amount: 5_000_000 },
  { label: "10tr", amount: 10_000_000 },
  { label: "20tr", amount: 20_000_000 },
] as const;

export interface BudgetForm {
  /** Digits only, as typed (the box shows them grouped: 10.000.000). */
  budget: string;
  adults: number;
  children: number;
  infants: number;
  region: Region;
  /** "YYYY-MM" or "" for any month. */
  month: string;
}

export const INITIAL_BUDGET_FORM: BudgetForm = {
  budget: "10000000", adults: 2, children: 0, infants: 0, region: "all", month: "",
};

/** Keeps the digits of what was typed or pasted ("10.000.000 đ" → "10000000"), without leading zeros. */
export function budgetDigits(text: string): string {
  return text.replace(/\D/g, "").replace(/^0+/, "").slice(0, MAX_BUDGET_DIGITS);
}

/** "10000000" → "10.000.000" for the input box. */
export function formatBudgetInput(digits: string): string {
  return digits.replace(/\B(?=(\d{3})+(?!\d))/g, ".");
}

/** The message under the box, or null when the amount can be sent. */
export function budgetError(digits: string): string | null {
  const amount = Number(digits || 0);
  if (amount < MIN_BUDGET || amount > MAX_BUDGET)
    return `Ngân sách từ ${formatCurrency(MIN_BUDGET)} đến ${formatCurrency(MAX_BUDGET)}.`;
  return null;
}

/** Query of GET /api/tours/budget; unset filters are left out. */
export function budgetParams(form: BudgetForm): URLSearchParams {
  const params = new URLSearchParams({
    budget: form.budget, adults: String(form.adults), children: String(form.children),
    infants: String(form.infants),
  });
  if (form.region !== "all") params.set("departure", form.region);
  if (form.month) params.set("month", form.month);
  return params;
}

/** Page of the full form and the results; the home search tab and shared links open it with budgetParams. */
export const BUDGET_PAGE = "/tour/ngan-sach";

/**
 * The form from the page URL (same keys as budgetParams). A missing or impossible value falls back to the default,
 * so a hand-edited link still opens a usable form; the amount is kept as typed so its error shows.
 */
export function budgetFormFromParams(get: (key: string) => string | null, today: string): BudgetForm {
  const count = (key: string, min: number, max: number, fallback: number) => {
    const value = Number(get(key) ?? NaN);
    return Number.isInteger(value) && value >= min && value <= max ? value : fallback;
  };
  const adults = count("adults", 1, MAX_TRAVELERS, INITIAL_BUDGET_FORM.adults);
  const departure = get("departure");
  const month = get("month") ?? "";
  return {
    budget: budgetDigits(get("budget") ?? "") || INITIAL_BUDGET_FORM.budget,
    adults,
    children: count("children", 0, MAX_TRAVELERS - adults, 0),
    infants: count("infants", 0, adults, 0),
    region: departure && validRegion(departure) ? departure : "all",
    month: monthOptions(today).some(option => option.value === month) ? month : "",
  };
}

/** The current month and the next ones, as select options: "Tháng 12/2026". */
export function monthOptions(today: string, count = MONTH_OPTIONS): { value: string; label: string }[] {
  return Array.from({ length: count }, (_, index) => {
    const value = shiftMonth(today.slice(0, 7), index);
    return { value, label: `Tháng ${Number(value.slice(5))}/${value.slice(0, 4)}` };
  });
}

/** "2026-12-26" → "26/12" in the current year, "10/01/2027" in another (as the server's reason). */
export function departureLabel(isoDate: string, today: string): string {
  const [year, month, day] = isoDate.split("-");
  return year === today.slice(0, 4) ? `${day}/${month}` : `${day}/${month}/${year}`;
}

/** "Còn dư 500.000 ₫" or "Vượt 450.000 ₫". */
export function differenceLabel(item: Pick<BudgetTour, "difference">): string {
  return item.difference >= 0
    ? `Còn dư ${formatCurrency(item.difference)}`
    : `Vượt ${formatCurrency(-item.difference)}`;
}

/** What to try when nothing came back: a bigger budget, and dropping the month or departure filter if set. */
export function emptyHints(form: BudgetForm): string[] {
  const next = Math.min(MAX_BUDGET, Math.round((Number(form.budget) * 1.3) / 1_000_000) * 1_000_000);
  const hints = [`Tăng ngân sách, ví dụ lên ${formatCurrency(next)}.`];
  if (form.month) hints.push("Bỏ lọc tháng để xem mọi lịch khởi hành.");
  if (form.region !== "all") hints.push("Chọn \"Tất cả điểm khởi hành\".");
  return hints;
}
