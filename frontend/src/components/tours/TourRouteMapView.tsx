"use client";

import "maplibre-gl/dist/maplibre-gl.css";
import { useEffect, useRef } from "react";
import { ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useOfficeMap } from "@/hooks/useOfficeMap";
import type { RouteStop } from "@/lib/tours/route-map";
import { createStopMarkers, drawRouteLine, fitStops } from "./route-markers";

interface TourRouteMapViewProps {
  /** Must keep its identity between renders (memoised), or the pins are rebuilt each time. */
  stops: RouteStop[];
  className: string;
}

/**
 * One MapLibre + OpenFreeMap map of the route: numbered pins, a dashed line, fitted to the pins. Loads only near
 * the screen; cooperative gestures keep page scrolling free.
 */
export function TourRouteMapView({ stops, className }: TourRouteMapViewProps) {
  const container = useRef<HTMLDivElement>(null);
  const { state, retry } = useOfficeMap(container, { cooperativeGestures: true });
  const map = state.status === "ready" ? state.map : null;
  const maplibre = state.status === "ready" ? state.maplibre : null;

  useEffect(() => {
    if (!map || !maplibre) return;
    const markers = createStopMarkers(maplibre, map, stops);
    const stopLine = drawRouteLine(map, stops);
    fitStops(maplibre, map, stops);
    return () => {
      markers.forEach(marker => marker.remove());
      stopLine();
    };
  }, [map, maplibre, stops]);

  return (
    <div className="branch-map-frame">
      <div ref={container} className={`branch-map ${className}`} role="region" aria-label="Bản đồ lộ trình tour" />
      {state.status !== "ready" && (
        <div className="branch-map-state">
          {state.status === "error"
            ? <ErrorState error={state.error} onRetry={retry} />
            : <LoadingState label="Đang tải bản đồ…" />}
        </div>
      )}
    </div>
  );
}
