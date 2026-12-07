"use client";

import { getTourWeather } from "@/services/weather";
import { useResource } from "./useResource";

/** No request until a departure is chosen. */
export function useTourWeather(tourId: string, from: string | null, to: string | null) {
  const key = from && to ? `tour-weather:${tourId}:${from}:${to}` : null;
  return useResource(key, signal => getTourWeather(tourId, from ?? "", to ?? "", signal));
}
