import { formatCurrency } from "@/lib/format";
import type { CartChoice, CartItem, CartItemStatus, GuestCartLine } from "@/types/cart";
import type { TravelerCounts } from "@/types/tour";

/** Same limit as CartLimits.MaxItems on the server. */
export const MAX_CART_ITEMS = 10;
/** Same group limit as BookingLimits.MaxTourTravelers. */
const MAX_TRAVELERS = 20;
const RESOURCE_ID = /^[1-9]\d{0,19}$/;

export type CartAddResult = { lines: GuestCartLine[] } | { error: string };

export const CART_FULL_MESSAGE =
  `Giỏ hàng đã đủ ${MAX_CART_ITEMS} món. Vui lòng xóa bớt hoặc đặt các món đang có.`;

/** Lines from localStorage may be stale, edited or from an older version: anything malformed is dropped. */
export function parseGuestCart(raw: string | null): GuestCartLine[] {
  if (!raw) return [];
  let value: unknown;
  try {
    value = JSON.parse(raw);
  } catch {
    // Corrupt storage means an empty cart, not a broken page.
    return [];
  }
  if (!Array.isArray(value)) return [];
  return value.map(withInfantDefaults).filter(isGuestLine).slice(0, MAX_CART_ITEMS);
}

/** Lines saved before infants existed have no infant fields: they mean no infants. */
function withInfantDefaults(value: unknown): unknown {
  if (value === null || typeof value !== "object") return value;
  return { infantCount: 0, infantPriceSeen: null, ...value };
}

function isGuestLine(value: unknown): value is GuestCartLine {
  if (value === null || typeof value !== "object") return false;
  const line = value as Record<string, unknown>;
  return typeof line.departureId === "string" && RESOURCE_ID.test(line.departureId)
    && validCounts(line.adultCount, line.childCount) && validInfants(line.infantCount, line.adultCount)
    && isPriceOrNull(line.adultPriceSeen) && isPriceOrNull(line.childPriceSeen)
    && isPriceOrNull(line.infantPriceSeen)
    && typeof line.updatedAt === "string" && !Number.isNaN(Date.parse(line.updatedAt));
}

/** Same rule as CartRules.InfantsAllowed: at most one infant per adult. */
function validInfants(infants: unknown, adults: unknown): boolean {
  return typeof infants === "number" && Number.isInteger(infants) && infants >= 0
    && typeof adults === "number" && infants <= adults;
}

function validCounts(adults: unknown, children: unknown): boolean {
  return typeof adults === "number" && typeof children === "number"
    && Number.isInteger(adults) && Number.isInteger(children)
    && adults >= 1 && children >= 0 && adults + children <= MAX_TRAVELERS;
}

function isPriceOrNull(value: unknown): boolean {
  return value === null || (typeof value === "number" && Number.isFinite(value) && value >= 0);
}

/** Adding a departure already in the cart replaces it and moves it to the top; a new one needs a free place. */
export function addGuestLine(lines: GuestCartLine[], line: GuestCartLine): CartAddResult {
  const others = lines.filter(existing => existing.departureId !== line.departureId);
  if (others.length === lines.length && lines.length >= MAX_CART_ITEMS) return { error: CART_FULL_MESSAGE };
  return { lines: [line, ...others] };
}

export function removeGuestLine(lines: GuestCartLine[], departureId: string): GuestCartLine[] {
  return lines.filter(line => line.departureId !== departureId);
}

export function guestLine(choice: CartChoice,
  prices: { adult: number; child: number | null; infant: number | null }, now: Date): GuestCartLine {
  return {
    ...choice, adultPriceSeen: prices.adult, childPriceSeen: prices.child, infantPriceSeen: prices.infant,
    updatedAt: now.toISOString(),
  };
}

export function canBook(status: CartItemStatus): boolean {
  return status === "ok" || status === "price_changed";
}

/** Warning shown on a line, or null when nothing changed since it was added. */
export function cartWarning(item: CartItem): string | null {
  const travelers = item.adultCount + item.childCount;
  switch (item.status) {
    case "unavailable":
      return item.infantCount > 0 && item.infantPrice === null
        ? "Lịch khởi hành này không còn nhận em bé. Vui lòng chọn ngày khác."
        : "Lịch khởi hành này không còn nhận khách. Vui lòng xóa hoặc chọn ngày khác.";
    case "sold_out": return "Lịch khởi hành này đã hết chỗ.";
    case "not_enough_seats":
      return `Chỉ còn ${item.availableSeats} chỗ, ít hơn ${travelers} khách bạn chọn.`;
    case "price_changed": return priceChangeText(item);
    default: return null;
  }
}

function priceChangeText(item: CartItem): string {
  if (item.adultPrice === item.adultPriceSeen) {
    const infantChanged = item.infantCount > 0 && item.infantPrice !== item.infantPriceSeen;
    return `Giá ${infantChanged ? "em bé" : "trẻ em"} đã thay đổi kể từ lúc bạn thêm vào giỏ.`;
  }
  const rose = item.adultPrice > item.adultPriceSeen;
  return `Giá người lớn đã ${rose ? "tăng" : "giảm"} từ ${formatCurrency(item.adultPriceSeen)} `
    + `${rose ? "lên" : "xuống"} ${formatCurrency(item.adultPrice)}.`;
}

/** The tour page with the departure and head count already filled in ("Đổi" on the checkout page). */
export function tourPrefillHref(
  item: Pick<CartItem, "tourId" | "departureId" | "adultCount" | "childCount" | "infantCount">,
): string {
  const query = new URLSearchParams({
    departure: item.departureId, adults: String(item.adultCount), children: String(item.childCount),
    infants: String(item.infantCount),
  });
  return `/tour/${encodeURIComponent(item.tourId)}?${query}#tour-booking`;
}

/** Reads ?departure=&adults=&children=&infants= back on the tour page; anything invalid is ignored. */
export function parseBookingPrefill(params: Record<string, string>): Partial<CartChoice> {
  const adults = countParam(params.adults, 1, MAX_TRAVELERS);
  const children = countParam(params.children, 0, MAX_TRAVELERS - (adults ?? 0));
  // Infants are only kept next to a valid adult count, since they are capped by it.
  const infants = adults === null ? null : countParam(params.infants, 0, adults);
  return {
    ...(RESOURCE_ID.test(params.departure ?? "") ? { departureId: params.departure } : {}),
    ...(adults !== null ? { adultCount: adults } : {}),
    ...(children !== null ? { childCount: children } : {}),
    ...(infants !== null ? { infantCount: infants } : {}),
  };
}

function countParam(raw: string | undefined, min: number, max: number): number | null {
  const value = Number(raw);
  return raw !== undefined && Number.isInteger(value) && value >= min && value <= max ? value : null;
}

export function travelersLabel(counts: TravelerCounts): string {
  const parts = [`${counts.adultCount} người lớn`];
  if (counts.childCount > 0) parts.push(`${counts.childCount} trẻ em`);
  if (counts.infantCount > 0) parts.push(`${counts.infantCount} em bé`);
  return parts.join(", ");
}
