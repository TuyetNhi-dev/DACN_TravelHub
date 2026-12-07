"use client";

import "maplibre-gl/dist/maplibre-gl.css";
import { useEffect, useRef } from "react";
import type * as MapLibre from "maplibre-gl";
import { ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useOfficeMap } from "@/hooks/useOfficeMap";
import type { LocatedBranch } from "@/types/branch";
import { createMarker, fitBranches, focusMarker } from "./branch-markers";

interface BranchMapProps {
  branches: LocatedBranch[];
  /** "Tất cả": open on the whole country with both archipelagos, not just the offices. */
  wholeCountry: boolean;
  selectedId: string | null;
  onSelect: (id: string) => void;
}

/**
 * Vector map (MapLibre + OpenFreeMap) of the offices: a pin per office, a popup with "Chỉ đường", a fly to the office
 * chosen in the list. The map library loads only when the map nears the screen.
 */
export function BranchMap({ branches, wholeCountry, selectedId, onSelect }: BranchMapProps) {
  const container = useRef<HTMLDivElement>(null);
  const { state, retry } = useOfficeMap(container);
  const map = state.status === "ready" ? state.map : null;
  const maplibre = state.status === "ready" ? state.maplibre : null;
  const markers = useRef(new Map<string, MapLibre.Marker>());
  const select = useRef(onSelect);

  useEffect(() => {
    select.current = onSelect;
  });

  useEffect(() => {
    if (!map || !maplibre) return;
    const created = new Map(branches.map(branch => [branch.id,
      createMarker(maplibre, branch, () => select.current(branch.id)).addTo(map)]));
    markers.current = created;
    fitBranches(maplibre, map, branches, wholeCountry);
    return () => {
      created.forEach(marker => marker.remove());
      markers.current = new Map();
    };
  }, [map, maplibre, branches, wholeCountry]);

  useEffect(() => {
    if (!map) return;
    markers.current.forEach((marker, id) => marker.getElement().classList.toggle("is-active", id === selectedId));
    const marker = selectedId ? markers.current.get(selectedId) : undefined;
    if (marker) focusMarker(map, marker);
  }, [map, branches, selectedId]);

  return (
    <div className="branch-map-frame">
      <div ref={container} className="branch-map" role="region" aria-label="Bản đồ văn phòng SàiHành" />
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
