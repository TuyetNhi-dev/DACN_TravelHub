"use client";

import { useMemo, useRef, useState } from "react";
import { Icon } from "@/components/ui/Icon";
import { useModalDialog } from "@/hooks/useModalDialog";
import { routeStops, routeSummary, type RouteStop } from "@/lib/tours/route-map";
import type { MapPoint, TourDeparture } from "@/types/tour";
import { TourRouteMapView } from "./TourRouteMapView";

interface TourRouteMapProps {
  destination: MapPoint | null;
  /** The chosen departure: its city is stop 1 of the route. */
  departure: TourDeparture | null;
}

/** "Vị trí / Lộ trình": a small map beside the weather, and a larger one in a modal. Hidden without coordinates. */
export function TourRouteMap({ destination, departure }: TourRouteMapProps) {
  const departurePoint = departure?.departurePoint ?? null;
  const stops = useMemo(() => routeStops(departurePoint, destination), [departurePoint, destination]);
  const [large, setLarge] = useState(false);
  if (stops.length === 0) return null;
  return (
    <section className="tour-route">
      <div className="tour-route-head">
        <h2>{stops.length > 1 ? "Lộ trình" : "Vị trí"}</h2>
        <button type="button" className="btn btn-outline tour-route-open" aria-haspopup="dialog"
          onClick={() => setLarge(true)}>
          <Icon name="expand" size={16} /> Xem bản đồ lớn
        </button>
      </div>
      <TourRouteMapView stops={stops} className="tour-route-map" />
      <p className="tour-route-summary">{routeSummary(stops)}</p>
      {large && <LargeMapDialog stops={stops} onClose={() => setLarge(false)} />}
    </section>
  );
}

function LargeMapDialog({ stops, onClose }: { stops: RouteStop[]; onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null);
  useModalDialog(dialog);
  return (
    // Same guard as the lightbox: a late close event after a StrictMode remount must not shut a reopened dialog.
    <dialog ref={dialog} className="tour-route-dialog" aria-labelledby="tour-route-dialog-title"
      onClose={() => { if (!dialog.current?.open) onClose(); }}>
      <div className="tour-route-dialog-head">
        <h2 id="tour-route-dialog-title">{routeSummary(stops)}</h2>
        <button type="button" className="tour-route-close" aria-label="Đóng" onClick={() => dialog.current?.close()}>
          <Icon name="close" />
        </button>
      </div>
      <TourRouteMapView stops={stops} className="tour-route-map-large" />
    </dialog>
  );
}
