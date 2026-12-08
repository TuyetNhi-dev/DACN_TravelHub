import type { MapPoint } from "@/types/tour";

/** One numbered stop on the tour map, in travel order. */
export interface RouteStop extends MapPoint {
  number: number;
  role: "departure" | "destination";
}

/** A city view for a single pin; a route is fitted to its pins instead. */
export const SINGLE_POINT_ZOOM = 10;
/** Keeps two nearby cities (Đà Nẵng – Hội An) from zooming in to street level. */
export const ROUTE_MAX_ZOOM = 11;
const SAME_PLACE_DEGREES = 0.01;

function samePlace(a: MapPoint, b: MapPoint): boolean {
  return Math.abs(a.latitude - b.latitude) < SAME_PLACE_DEGREES
    && Math.abs(a.longitude - b.longitude) < SAME_PLACE_DEGREES;
}

/**
 * Departure city then destination. Only the destination when the tour starts there or the departure has no
 * coordinates; nothing without a destination point (the page then hides the map).
 */
export function routeStops(departure: MapPoint | null, destination: MapPoint | null): RouteStop[] {
  if (!destination) return [];
  if (!departure || samePlace(departure, destination)) return [{ ...destination, number: 1, role: "destination" }];
  return [
    { ...departure, number: 1, role: "departure" },
    { ...destination, number: 2, role: "destination" },
  ];
}

export function stopLabel(stop: RouteStop): string {
  return `${stop.number}. ${stop.name} (${stop.role === "departure" ? "nơi khởi hành" : "điểm đến"})`;
}

/** The same route in words, for readers who cannot see the map. */
export function routeSummary(stops: RouteStop[]): string {
  if (stops.length === 0) return "";
  if (stops.length === 1) return `Điểm đến: ${stops[0].name}.`;
  return `Lộ trình: khởi hành từ ${stops[0].name}, đến ${stops[stops.length - 1].name}.`;
}

/** GeoJSON line joining the stops in order ([longitude, latitude], as GeoJSON wants). */
export function routeLine(stops: RouteStop[]) {
  return {
    type: "Feature" as const,
    properties: {},
    geometry: { type: "LineString" as const, coordinates: stops.map(stop => [stop.longitude, stop.latitude]) },
  };
}
