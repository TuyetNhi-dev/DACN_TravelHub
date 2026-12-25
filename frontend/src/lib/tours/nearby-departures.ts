import { isSellableStatus } from "@/lib/tours/sellable";
import type { TourDeparture } from "@/types/tour";

/** How far from the chosen date (before or after) an alternative may be, and how many to offer. */
export const NEARBY_WINDOW_DAYS = 30;
export const NEARBY_LIMIT = 3;
const DAY_MS = 86_400_000;

const dayNumber = (isoDate: string) => Date.parse(`${isoDate}T00:00:00Z`) / DAY_MS;

/** Seats this order takes: infants ride on an adult's lap (same rule as the API). */
export function seatsNeeded(counts: { adultCount: number; childCount: number }): number {
  return counts.adultCount + counts.childCount;
}

/**
 * Why the chosen departure cannot take this party, or null when it can. Uses the server's own figures: isBookable
 * (open, after today, a seat left) and availableSeats.
 */
export function shortageText(departure: TourDeparture, seats: number): string | null {
  if (departure.isBookable && departure.availableSeats >= seats) return null;
  if (isSellableStatus(departure.status) && departure.availableSeats === 0) return "Lịch này đã hết chỗ.";
  if (!departure.isBookable) return "Lịch này đã ngừng nhận khách.";
  return `Lịch này không đủ chỗ cho ${seats} khách (còn ${departure.availableSeats} chỗ).`;
}

/**
 * Up to three other departures of the same tour that can take the whole party, within ±30 days of the chosen date
 * and after today, nearest date first (earlier first on a tie).
 */
export function nearbyDepartures(departures: TourDeparture[], chosen: TourDeparture, seats: number, today: string,
  limit = NEARBY_LIMIT): TourDeparture[] {
  const anchor = dayNumber(chosen.departureDate);
  const distance = (departure: TourDeparture) => Math.abs(dayNumber(departure.departureDate) - anchor);
  return departures
    .filter(departure => departure.id !== chosen.id && departure.isBookable && departure.availableSeats >= seats
      && departure.departureDate > today && distance(departure) <= NEARBY_WINDOW_DAYS)
    .sort((a, b) => distance(a) - distance(b) || a.departureDate.localeCompare(b.departureDate))
    .slice(0, limit);
}
