"use client";

import { getTourRecommendations } from "@/services/recommendations";
import { useResource } from "./useResource";

export function useTourRecommendations(tourId: string) {
  return useResource(`tour-recommendations:${tourId}`, signal => getTourRecommendations(tourId, signal));
}
