import { apiGet } from "@/lib/api-client";
import { invalid, isRecord, itemEnvelope, list, type Row } from "@/lib/decode";
import type { Recommended, TourRecommendations } from "@/types/recommendation";
import { decodeFlightOffer } from "./flights";
import { decodeHotel } from "./hotels";
import { decodeTour } from "./tours";

const RESOURCE = "gợi ý";

function reasonsOf(row: Row): string[] {
  const value = row.reasons;
  return Array.isArray(value) && value.every(reason => typeof reason === "string") ? value : invalid(RESOURCE);
}

/** Each entry is { <key>: {...}, reasons: [...] }; the item is decoded by its own service's decoder. */
function recommended<T>(key: string, decode: (row: Row) => T) {
  return (row: Row): Recommended<T> => {
    const item = row[key];
    return { item: isRecord(item) ? decode(item) : invalid(RESOURCE), reasons: reasonsOf(row) };
  };
}

function decodeRecommendations(row: Row): TourRecommendations {
  return {
    tours: list(row.tours, recommended("tour", decodeTour), RESOURCE),
    hotels: list(row.hotels, recommended("hotel", decodeHotel), RESOURCE),
    flights: list(row.flights, recommended("offer", decodeFlightOffer), RESOURCE),
  };
}

export async function getTourRecommendations(tourId: string, signal?: AbortSignal): Promise<TourRecommendations> {
  const value = await apiGet(`/api/tours/${encodeURIComponent(tourId)}/suggestions`, signal);
  return itemEnvelope(value, decodeRecommendations, RESOURCE);
}
