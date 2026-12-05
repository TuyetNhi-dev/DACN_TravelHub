"use client";

import { useDebouncedValue } from "@/hooks/useDebouncedValue";
import { useResource } from "@/hooks/useResource";
import { stayParams, validateStay } from "@/lib/hotels/stay";
import { getHotel } from "@/services/hotels";
import type { HotelDetail, Stay } from "@/types/hotel";

/** Wait for the customer to stop changing dates or counts before asking for new prices. */
const STAY_DEBOUNCE_MS = 400;

interface StayPricedHotel {
  /** Prices for the stay on screen once loaded; until then the page's first load (priced for its URL stay). */
  detail: HotelDetail;
  updating: boolean;
  failed: boolean;
}

/**
 * Re-prices a hotel page when the stay is changed on the page. Only the prices reload: the page keeps rendering
 * `loaded` meanwhile, so the date fields being edited never unmount.
 */
export function useStayPricedHotel(hotelId: string, stay: Stay, loaded: HotelDetail, loadedStay: Stay)
  : StayPricedHotel {
  const settled = useDebouncedValue(stay, STAY_DEBOUNCE_MS);
  const settledQuery = stayParams(settled).toString();
  const repriced = validateStay(settled) === null && settledQuery !== stayParams(loadedStay).toString();
  const { state } = useResource(repriced ? `hotel:${hotelId}?${settledQuery}` : null,
    signal => getHotel(hotelId, settled, signal));
  // Still typing: the prices on screen belong to the previous stay.
  const pending = stayParams(stay).toString() !== settledQuery;
  if (!repriced) return { detail: loaded, updating: pending, failed: false };
  if (state.status === "ready") return { detail: state.data, updating: pending, failed: false };
  return { detail: loaded, updating: pending || state.status === "loading", failed: state.status === "error" };
}
