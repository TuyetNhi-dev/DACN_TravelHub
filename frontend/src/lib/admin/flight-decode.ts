/** Runtime decoder for /api/admin/flight-offers (see lib/decode.ts for why every response is checked). */
import { bool, invalid, num, optNum, str, type Row } from "@/lib/decode";
import type { AdminFlightOffer, FlightOfferStatus } from "@/types/admin-flight";
import type { CabinClass } from "@/types/flight";

const R = "vé máy bay";
const STATUSES: readonly FlightOfferStatus[] = ["active", "disabled", "expired"];
const CABINS: readonly CabinClass[] = ["economy", "premium_economy", "business", "first"];

/** Unknown codes would break the badge and label lookups, so they fail like any contract drift. */
function oneOf<T extends string>(row: Row, key: string, allowed: readonly T[]): T {
  const value = str(row, key, R);
  return (allowed as readonly string[]).includes(value) ? value as T : invalid(R);
}

export function decodeFlightOffer(r: Row): AdminFlightOffer {
  return {
    id: str(r, "id", R), airline: str(r, "airline", R), flightNumber: str(r, "flightNumber", R),
    originCode: str(r, "originCode", R), originName: str(r, "originName", R),
    destinationCode: str(r, "destinationCode", R), destinationName: str(r, "destinationName", R),
    departAt: str(r, "departAt", R), arriveAt: str(r, "arriveAt", R), cabinClass: oneOf(r, "cabinClass", CABINS),
    quotedPrice: num(r, "quotedPrice", R), allotmentSeats: optNum(r, "allotmentSeats", R),
    soldSeats: num(r, "soldSeats", R), isFeatured: bool(r, "isFeatured", R),
    status: oneOf(r, "status", STATUSES), canEdit: bool(r, "canEdit", R),
  };
}
