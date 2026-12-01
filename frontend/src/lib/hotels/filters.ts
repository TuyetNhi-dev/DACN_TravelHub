import { stayParams } from "@/lib/hotels/stay";
import type { Stay } from "@/types/hotel";

export type HotelSort = "default" | "low" | "high" | "stars";

export interface HotelFilters {
  query: string;
  maxPrice: string;
  stars: string;
  sort: HotelSort;
}

export const EMPTY_HOTEL_FILTERS: HotelFilters = { query: "", maxPrice: "", stars: "", sort: "default" };

const SORT_PARAMS: Record<HotelSort, string | null> = {
  default: null, low: "price_asc", high: "price_desc", stars: "stars",
};

/**
 * Query string of GET /api/hotels. The server filters and sorts every page (not just the loaded ones), prices each
 * hotel for the stay and hides hotels with no contract price for it.
 */
export function hotelSearchParams(filters: HotelFilters, stay: Stay): URLSearchParams {
  const params = stayParams(stay);
  const query = filters.query.trim();
  if (query) params.set("q", query);
  if (filters.maxPrice && Number(filters.maxPrice) >= 0) params.set("maxPrice", filters.maxPrice);
  if (filters.stars) params.set("stars", filters.stars);
  const sort = SORT_PARAMS[filters.sort];
  if (sort) params.set("sort", sort);
  return params;
}

/** Descriptions from the seed read "<note>. Tiện nghi: a, b, c." — expose the amenities as chips. */
export function amenitiesOf(description: string | null): string[] {
  const match = description?.match(/Tiện nghi:\s*([^.]*)/u);
  return match ? match[1].split(",").map(item => item.trim()).filter(Boolean) : [];
}
