"use client";

import { useState } from "react";
import { useDebouncedValue } from "@/hooks/useDebouncedValue";
import { useResource } from "@/hooks/useResource";
import { hotelSearchParams, type HotelFilters } from "@/lib/hotels/filters";
import { getHotels } from "@/services/hotels";
import type { HotelSummary, Stay } from "@/types/hotel";

const PAGE_SIZE = 12;
/** Wait for the customer to stop typing a price before asking the server again. */
const PRICE_DEBOUNCE_MS = 400;

/** Hotels matching the filters, a page at a time; every filter change reloads from page 1 on the server. */
export function useHotelSearch(filters: HotelFilters, stay: Stay) {
  const maxPrice = useDebouncedValue(filters.maxPrice, PRICE_DEBOUNCE_MS);
  const search = hotelSearchParams({ ...filters, maxPrice }, stay);
  const { state, retry, replace } = useResource("hotels?" + search,
    signal => getHotels({ page: 1, pageSize: PAGE_SIZE, search }, signal));
  const [loadingMore, setLoadingMore] = useState(false);

  async function loadMore(current: HotelSummary[]) {
    setLoadingMore(true);
    try {
      const page = Math.ceil(current.length / PAGE_SIZE) + 1;
      const { items, total } = await getHotels({ page, pageSize: PAGE_SIZE, search });
      replace({ items: [...current, ...items], total });
    } finally {
      setLoadingMore(false);
    }
  }

  return { state, retry, loadMore, loadingMore };
}
