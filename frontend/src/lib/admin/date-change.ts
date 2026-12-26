/** "Đổi ngày khởi hành" (plan-biz-6, 6c): what the screen allows; DateChangeRules on the server decides. */
import { bool, isoDate, num, optStr, str, type Row } from "@/lib/decode";

const RESOURCE = "lịch đổi ngày";
const DAY_MS = 86_400_000;
/** Mirrors the lowest tier of Booking:DateChangeTiers (default 7 days); the server answers 409 below it anyway. */
export const MIN_DATE_CHANGE_DAYS = 7;

/** One departure of the same tour as the screen lists it (DateChangeOptionDto). */
export interface DateChangeOption {
  departureId: string;
  departureDate: string;
  returnDate: string;
  departureFrom: string;
  seatsLeft: number;
  newPrice: number;
  feePercent: number;
  fee: number;
  refund: number;
  allowed: boolean;
  /** Why it is greyed out (dearer, not on sale, not enough seats); null when it can be chosen. */
  refusal: string | null;
}

interface OrderFacts {
  serviceType: string;
  itemStatus: string;
  startDate: string | null;
}

export function decodeDateChangeOption(row: Row): DateChangeOption {
  return {
    departureId: str(row, "departureId", RESOURCE), departureDate: isoDate(row, "departureDate", RESOURCE),
    returnDate: isoDate(row, "returnDate", RESOURCE), departureFrom: str(row, "departureFrom", RESOURCE),
    seatsLeft: num(row, "seatsLeft", RESOURCE), newPrice: num(row, "newPrice", RESOURCE),
    feePercent: num(row, "feePercent", RESOURCE), fee: num(row, "fee", RESOURCE), refund: num(row, "refund", RESOURCE),
    allowed: bool(row, "allowed", RESOURCE), refusal: optStr(row, "refusal", RESOURCE),
  };
}

/** Paid tour orders before departure, for branch managers and admins. */
export function canChangeDate(booking: OrderFacts, today: string, capabilities: { manageCatalog: boolean }): boolean {
  return capabilities.manageCatalog && booking.serviceType === "tour" && booking.itemStatus === "confirmed"
    && booking.startDate !== null && booking.startDate > today;
}

/** Why the button is locked (too close to departure); null when it can open. */
export function dateChangeLock(booking: OrderFacts, today: string): string | null {
  if (!booking.startDate) return null;
  const days = Math.round((Date.parse(booking.startDate) - Date.parse(today)) / DAY_MS);
  return days < MIN_DATE_CHANGE_DAYS
    ? `Còn dưới ${MIN_DATE_CHANGE_DAYS} ngày trước khởi hành: không đổi ngày được, chỉ có thể hủy đơn.`
    : null;
}
