import type { FlightOffer } from "./flight";
import type { HotelSummary } from "./hotel";
import type { TourSummary } from "./tour";

/** One suggestion with the server's reasons (Vietnamese sentences, strongest first). */
export interface Recommended<T> {
  item: T;
  reasons: string[];
}

/** GET /api/tours/{id}/suggestions (ROADMAP 9.3). Hotels and flights lead to the tour's departure city. */
export interface TourRecommendations {
  tours: Recommended<TourSummary>[];
  hotels: Recommended<HotelSummary>[];
  flights: Recommended<FlightOffer>[];
}
