import type * as MapLibre from "maplibre-gl";
import { BRANCH_ZOOM, SINGLE_BRANCH_ZOOM, VIETNAM_BOUNDS } from "@/lib/branch-map";
import { directionsUrl } from "@/lib/branches";
import type { LocatedBranch } from "@/types/branch";

type MapLibreModule = typeof MapLibre;

const FIT_PADDING = 48;
const FLY_MS = 800;
const POPUP_OFFSET = 36;
const REDUCED_MOTION = "(prefers-reduced-motion: reduce)";

/** A button, so the pin is reachable with Tab and opens its popup with Enter or Space. */
function pinElement(branch: LocatedBranch): HTMLButtonElement {
  const button = document.createElement("button");
  button.type = "button";
  button.className = "branch-pin";
  button.title = branch.name;
  button.setAttribute("aria-label", `${branch.name}: xem thông tin`);
  button.append(document.createElement("span"));
  return button;
}

/** Built from text nodes, never an HTML string, so API values cannot inject markup. */
function popupContent(branch: LocatedBranch): HTMLElement {
  const root = document.createElement("div");
  root.className = "branch-popup";
  const title = document.createElement("strong");
  title.textContent = branch.name;
  root.append(title);
  if (branch.address) {
    const address = document.createElement("span");
    address.textContent = branch.address;
    root.append(address);
  }
  const directions = document.createElement("a");
  directions.href = directionsUrl(branch);
  directions.target = "_blank";
  directions.rel = "noopener noreferrer";
  directions.textContent = "Chỉ đường";
  directions.setAttribute("aria-label", `Chỉ đường tới ${branch.name} (Google Maps, mở tab mới)`);
  root.append(directions);
  return root;
}

export function createMarker(maplibre: MapLibreModule, branch: LocatedBranch, onClick: () => void): MapLibre.Marker {
  const element = pinElement(branch);
  element.addEventListener("click", onClick);
  const popup = new maplibre.Popup({ offset: POPUP_OFFSET, maxWidth: "280px" }).setDOMContent(popupContent(branch));
  return new maplibre.Marker({ element, anchor: "bottom" })
    .setLngLat([branch.longitude, branch.latitude])
    .setPopup(popup);
}

/** The whole country (with both archipelagos) for "Tất cả", otherwise the region's offices. */
export function fitBranches(maplibre: MapLibreModule, map: MapLibre.Map, branches: LocatedBranch[],
  wholeCountry: boolean) {
  if (wholeCountry || branches.length === 0) {
    map.fitBounds(VIETNAM_BOUNDS, { padding: FIT_PADDING, animate: false });
  } else if (branches.length === 1) {
    map.jumpTo({ center: [branches[0].longitude, branches[0].latitude], zoom: SINGLE_BRANCH_ZOOM });
  } else {
    const bounds = new maplibre.LngLatBounds();
    branches.forEach(branch => bounds.extend([branch.longitude, branch.latitude]));
    map.fitBounds(bounds, { padding: FIT_PADDING, animate: false });
  }
}

export function focusMarker(map: MapLibre.Map, marker: MapLibre.Marker) {
  const center = marker.getLngLat();
  if (window.matchMedia(REDUCED_MOTION).matches) map.jumpTo({ center, zoom: BRANCH_ZOOM });
  else map.flyTo({ center, zoom: BRANCH_ZOOM, duration: FLY_MS });
  if (!marker.getPopup()?.isOpen()) marker.togglePopup();
}
