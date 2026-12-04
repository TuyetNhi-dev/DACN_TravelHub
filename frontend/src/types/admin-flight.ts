/** Flight deal editor of the back office (AdminFlightDealDtos on the server). */
import type { CabinClass } from "@/types/flight";

/** "expired" is never set by a screen but may sit on old rows. */
export type FlightOfferStatus = "active" | "disabled" | "expired";
/** "" lists deals and plain quotes together. */
export type FlightOfferKind = "deal" | "quote" | "";

export interface AdminFlightOffer {
  id: string;
  airline: string;
  flightNumber: string;
  originCode: string;
  originName: string;
  destinationCode: string;
  destinationName: string;
  /** UTC instants. */
  departAt: string;
  arriveAt: string;
  cabinClass: CabinClass;
  quotedPrice: number;
  /** Seats SàiHành holds by contract; null on a quote that is not a deal. */
  allotmentSeats: number | null;
  /** Sold or held by unpaid orders. */
  soldSeats: number;
  isFeatured: boolean;
  status: FlightOfferStatus;
  canEdit: boolean;
}
