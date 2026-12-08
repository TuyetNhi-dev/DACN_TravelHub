"use client";

import { useEffect, useRef, useState, useSyncExternalStore, type RefObject } from "react";
import type * as MapLibre from "maplibre-gl";
import { ApiError } from "@/lib/api-client";
import { MAX_BOUNDS, VIETNAM_BOUNDS } from "@/lib/branch-map";
import { readTheme, subscribeTheme } from "@/lib/theme";
import { getBranchMapStyle } from "@/services/map-style";

export type MapLibreModule = typeof MapLibre;

/** Load the map a little before it scrolls into view. */
const LAZY_MARGIN = "200px";
/** Copied to public/vendor/ by scripts/copy-maplibre-worker.cjs; the version busts the browser cache. */
const WORKER_PATH = "/vendor/maplibre-gl-worker.mjs";
const LOAD_ERROR = "Chưa tải được bản đồ. Vui lòng thử lại.";

/** Vietnamese names for MapLibre's own controls (zoom buttons, attribution, popup close). */
const MAP_LOCALE: Record<string, string> = {
  "NavigationControl.ZoomIn": "Phóng to",
  "NavigationControl.ZoomOut": "Thu nhỏ",
  "NavigationControl.ResetBearing": "Xoay về hướng bắc",
  "AttributionControl.ToggleAttribution": "Nguồn bản đồ",
  "Popup.Close": "Đóng",
  "Marker.Title": "Điểm đánh dấu",
  "CooperativeGesturesHandler.WindowsHelpText": "Giữ Ctrl và cuộn chuột để phóng to, thu nhỏ bản đồ",
  "CooperativeGesturesHandler.MacHelpText": "Giữ ⌘ và cuộn để phóng to, thu nhỏ bản đồ",
  "CooperativeGesturesHandler.MobileHelpText": "Dùng hai ngón tay để di chuyển bản đồ",
};

/**
 * Extra behaviour for a map placed in a long page: cooperative gestures let the wheel and one-finger swipes keep
 * scrolling the page, and zoom only with Ctrl/⌘ or two fingers.
 */
export interface OfficeMapOptions {
  cooperativeGestures?: boolean;
}

export type OfficeMapState =
  | { status: "idle" | "loading" }
  | { status: "ready"; map: MapLibre.Map; maplibre: MapLibreModule }
  | { status: "error"; error: ApiError };

/**
 * MapLibre with OpenFreeMap's vector style, created only once the container nears the viewport (library, worker and
 * tiles are not downloaded before). Follows the site's light/dark theme; `retry` starts over after an error.
 */
export function useOfficeMap(container: RefObject<HTMLDivElement | null>, options: OfficeMapOptions = {}) {
  const visible = useNearViewport(container);
  const theme = useSyncExternalStore(subscribeTheme, readTheme, () => "light" as const);
  const [loaded, setLoaded] = useState<{ map: MapLibre.Map; maplibre: MapLibreModule } | null>(null);
  const [error, setError] = useState<ApiError | null>(null);
  const [attempt, setAttempt] = useState(0);
  const firstTheme = useRef(theme);
  // Read when the map is created; changing them later does not rebuild it.
  const cooperative = useRef(options.cooperativeGestures ?? false);

  useEffect(() => {
    if (!visible || !container.current) return;
    const element = container.current;
    const controller = new AbortController();
    let created: MapLibre.Map | null = null;
    createMap(element, firstTheme.current, cooperative.current, controller.signal)
      .then(result => { created = result.map; setLoaded(result); })
      .catch(caught => { if (!controller.signal.aborted) setError(asApiError(caught)); });
    return () => {
      controller.abort();
      created?.remove();
      setLoaded(null);
    };
  }, [visible, container, attempt]);

  useThemeStyle(loaded?.map ?? null, theme, firstTheme);

  const state: OfficeMapState = error ? { status: "error", error }
    : loaded ? { status: "ready", ...loaded }
      : { status: visible ? "loading" : "idle" };
  return { state, retry: () => { setError(null); setAttempt(count => count + 1); } };
}

async function createMap(element: HTMLElement, theme: "light" | "dark", cooperative: boolean, signal: AbortSignal) {
  const [maplibre, style] = await Promise.all([import("maplibre-gl"), getBranchMapStyle(theme, signal)]);
  if (signal.aborted) throw new DOMException("Aborted", "AbortError");
  maplibre.setWorkerUrl(`${WORKER_PATH}?v=${maplibre.getVersion()}`);
  const map = new maplibre.Map({
    container: element, style, bounds: VIETNAM_BOUNDS, maxBounds: MAX_BOUNDS, locale: MAP_LOCALE,
    // The wheel keeps scrolling the page: zoom with the buttons, a pinch or a double click, or with cooperative
    // gestures Ctrl/⌘ + wheel (MapLibre then shows its hint).
    scrollZoom: cooperative, cooperativeGestures: cooperative, dragRotate: false, pitchWithRotate: false,
    attributionControl: { compact: true },
  });
  map.touchZoomRotate.disableRotation();
  map.addControl(new maplibre.NavigationControl({ showCompass: false }), "top-right");
  return { map, maplibre };
}

/** Swaps the style when the visitor changes the site theme (markers are DOM elements and stay). */
function useThemeStyle(map: MapLibre.Map | null, theme: "light" | "dark", shown: RefObject<"light" | "dark">) {
  useEffect(() => {
    if (!map || shown.current === theme) return;
    const controller = new AbortController();
    getBranchMapStyle(theme, controller.signal)
      .then(style => { shown.current = theme; map.setStyle(style); })
      // The current style stays on screen; the next theme change tries again.
      .catch(() => undefined);
    return () => controller.abort();
  }, [map, theme, shown]);
}

function useNearViewport(container: RefObject<HTMLElement | null>): boolean {
  const [near, setNear] = useState(false);
  useEffect(() => {
    const element = container.current;
    if (!element || near) return;
    const observer = new IntersectionObserver(([entry]) => {
      if (entry?.isIntersecting) setNear(true);
    }, { rootMargin: LAZY_MARGIN });
    observer.observe(element);
    return () => observer.disconnect();
  }, [container, near]);
  return near;
}

function asApiError(caught: unknown): ApiError {
  return caught instanceof ApiError ? caught : new ApiError(LOAD_ERROR);
}
