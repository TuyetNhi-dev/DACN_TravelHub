import type * as MapLibre from "maplibre-gl";
import { ROUTE_MAX_ZOOM, routeLine, SINGLE_POINT_ZOOM, stopLabel, type RouteStop } from "@/lib/tours/route-map";

type MapLibreModule = typeof MapLibre;

const ROUTE_SOURCE = "tour-route";
const ROUTE_LAYER = "tour-route-line";
const FIT_PADDING = 48;
const POPUP_OFFSET = 18;
/** Used only if the theme variable cannot be read (it always exists on the site). */
const FALLBACK_BRAND = "#bd267e";

/** A numbered button, so each stop is reachable with Tab and opens its name with Enter or Space. */
function pinElement(stop: RouteStop): HTMLButtonElement {
  const button = document.createElement("button");
  button.type = "button";
  button.className = `route-pin is-${stop.role}`;
  button.textContent = String(stop.number);
  button.setAttribute("aria-label", `${stopLabel(stop)}: xem tên`);
  return button;
}

/** Built from text nodes, never an HTML string. Only public city names are shown, no business addresses. */
function popupContent(stop: RouteStop): HTMLElement {
  const root = document.createElement("div");
  root.className = "branch-popup";
  const title = document.createElement("strong");
  title.textContent = stop.name;
  const role = document.createElement("span");
  role.textContent = stop.role === "departure" ? "Nơi khởi hành" : "Điểm đến";
  root.append(title, role);
  return root;
}

export function createStopMarkers(maplibre: MapLibreModule, map: MapLibre.Map, stops: RouteStop[]) {
  return stops.map(stop => new maplibre.Marker({ element: pinElement(stop) })
    .setLngLat([stop.longitude, stop.latitude])
    .setPopup(new maplibre.Popup({ offset: POPUP_OFFSET, maxWidth: "240px" }).setDOMContent(popupContent(stop)))
    .addTo(map));
}

/**
 * Dashed line through the stops. A theme change replaces the style and drops custom layers, so it is drawn again
 * on every style load; returns the cleanup.
 */
export function drawRouteLine(map: MapLibre.Map, stops: RouteStop[]): () => void {
  if (stops.length < 2) return () => undefined;
  const draw = () => {
    if (map.getSource(ROUTE_SOURCE)) return;
    const color = getComputedStyle(map.getContainer()).getPropertyValue("--brand").trim() || FALLBACK_BRAND;
    map.addSource(ROUTE_SOURCE, { type: "geojson", data: routeLine(stops) });
    map.addLayer({
      id: ROUTE_LAYER, type: "line", source: ROUTE_SOURCE,
      layout: { "line-cap": "round", "line-join": "round" },
      paint: { "line-color": color, "line-width": 3, "line-dasharray": [2, 2] },
    });
  };
  if (map.isStyleLoaded()) draw();
  map.on("style.load", draw);
  return () => { map.off("style.load", draw); };
}

export function fitStops(maplibre: MapLibreModule, map: MapLibre.Map, stops: RouteStop[]) {
  if (stops.length === 1) {
    map.jumpTo({ center: [stops[0].longitude, stops[0].latitude], zoom: SINGLE_POINT_ZOOM });
    return;
  }
  const bounds = new maplibre.LngLatBounds();
  stops.forEach(stop => bounds.extend([stop.longitude, stop.latitude]));
  map.fitBounds(bounds, { padding: FIT_PADDING, maxZoom: ROUTE_MAX_ZOOM, animate: false });
}
