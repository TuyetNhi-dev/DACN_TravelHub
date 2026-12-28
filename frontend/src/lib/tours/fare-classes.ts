/** Fare classes on the customer side (revenue management). Tested in tests/fare-classes.test.cjs. */
import type { DepartureFare, TourDeparture } from "@/types/tour";

/**
 * The class the server will give `seats` guests: the cheapest one whose limit still fits them. Fares come dearest
 * first, so it is the last that fits. Null when the departure is not sold by class.
 */
export function cheapestFare(departure: Pick<TourDeparture, "fares">, seats: number): DepartureFare | null {
  const fares = departure.fares ?? [];
  for (let index = fares.length - 1; index >= 0; index--) {
    if (fares[index].seatsAvailable >= seats) return fares[index];
  }
  return null;
}

/** The departure at that class's prices, for the estimates; unchanged when it is not sold by class. */
export function pricedDeparture(departure: TourDeparture, seats: number): TourDeparture {
  const fare = cheapestFare(departure, seats);
  return fare ? { ...departure, adultPrice: fare.adultPrice, childPrice: fare.childPrice } : departure;
}

/** "Siêu tiết kiệm · bán đến 12/01"; only the name for a class sold until the departure's cut-off. */
export function fareLabel(fare: Pick<DepartureFare, "name" | "lastPurchaseDate">): string {
  if (!fare.lastPurchaseDate) return fare.name;
  const [, month, day] = fare.lastPurchaseDate.split("-");
  return `${fare.name} · bán đến ${day}/${month}`;
}

/** The hint under the estimate; null when the departure is not sold by class. */
export function fareNote(departure: Pick<TourDeparture, "fares">, seats: number): string | null {
  const fare = cheapestFare(departure, seats);
  return fare ? `Giá hạng ${fareLabel(fare)}` : null;
}

/** The class the quote named, sent back when booking so a change answers 409; null before the quote or without
 * classes. */
export function quoteFareClass(quote: { fare: { code: string } | null } | null): string | null {
  return quote?.fare?.code ?? null;
}
