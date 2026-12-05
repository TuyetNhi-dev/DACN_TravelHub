/**
 * Pure rules of the admin flight deal screen. FlightDealRules on the server checks every one of them again, on
 * the locked row; these only explain the limits before the request is sent.
 */
import type { BadgeTone } from "@/components/ui/Badge";
import type { Paged } from "@/types/admin";
import type { AdminFlightOffer, FlightOfferKind, FlightOfferStatus } from "@/types/admin-flight";

/** Mirrors AdminFlightDealService.DefaultPageSize and FlightDealRules.MaxAllotment. */
export const FLIGHT_OFFER_PAGE_SIZE = 20;
export const MAX_ALLOTMENT = 500;

export const flightOfferPageCount = (total: number) => Math.max(1, Math.ceil(total / FLIGHT_OFFER_PAGE_SIZE));

export const FLIGHT_OFFER_KINDS: { value: FlightOfferKind; label: string }[] = [
  { value: "deal", label: "Vé deal (có quỹ ghế)" },
  { value: "quote", label: "Báo giá chưa có quỹ ghế" },
  { value: "", label: "Tất cả" },
];

export const FLIGHT_OFFER_STATUS: Record<FlightOfferStatus, { label: string; tone: BadgeTone }> = {
  active: { label: "Đang bán", tone: "success" },
  disabled: { label: "Đã tắt", tone: "neutral" },
  expired: { label: "Hết hạn", tone: "neutral" },
};

/** "12/30 ghế đã bán" for a deal, "Chờ xác nhận" for a plain quote (it promises no seat). */
export function seatSummary(offer: AdminFlightOffer): string {
  return offer.allotmentSeats === null
    ? "Báo giá, chờ xác nhận"
    : `${offer.soldSeats}/${offer.allotmentSeats} ghế đã bán hoặc đang giữ`;
}

/** The input still holds the saved allotment (empty = no deal), so there is nothing to send. */
export function allotmentUnchanged(offer: AdminFlightOffer, input: string): boolean {
  return input.trim() === (offer.allotmentSeats === null ? "" : String(offer.allotmentSeats));
}

/**
 * Why the typed allotment would be refused, or null when it is fine. Empty input means "remove the deal".
 * Seats held by unpaid orders count as sold, so they cannot be taken back.
 */
export function allotmentProblem(offer: AdminFlightOffer, input: string): string | null {
  if (input.trim() === "") {
    if (offer.allotmentSeats === null) return null;
    return offer.soldSeats > 0 ? `Đã bán hoặc đang giữ ${offer.soldSeats} ghế, không gỡ deal được.` : null;
  }
  const seats = Number(input);
  if (!Number.isInteger(seats) || seats < 1 || seats > MAX_ALLOTMENT) return `Quỹ ghế từ 1 đến ${MAX_ALLOTMENT}.`;
  return seats < offer.soldSeats ? `Không nhỏ hơn ${offer.soldSeats} ghế đã bán hoặc đang giữ.` : null;
}

/** Body of PUT …/allotment: null removes the deal. Call only once allotmentProblem returned null. */
export function toAllotment(input: string): number | null {
  return input.trim() === "" ? null : Number(input);
}

/** The page with one saved row swapped in; other rows and the total stay as loaded. */
export function withOffer(page: Paged<AdminFlightOffer>, saved: AdminFlightOffer): Paged<AdminFlightOffer> {
  return { ...page, items: page.items.map(item => (item.id === saved.id ? saved : item)) };
}
