"use client";

import type { ReactNode } from "react";
import { FareCard } from "@/components/home/FlightFares";
import { HotelTile } from "@/components/home/HotelHighlights";
import { LISTING_CARD_SIZES, TourCard } from "@/components/home/TourCard";
import { CardSkeletons } from "@/components/ui/Skeleton";
import { ErrorState } from "@/components/ui/StateMessage";
import { useTourRecommendations } from "@/hooks/useTourRecommendations";
import {
  flightGroupTitle, hasAnyRecommendation, hasTravelHelp, hotelGroupTitle, meetingCity, TRAVEL_HELP_TITLE,
} from "@/lib/tours/recommendations";
import type { Recommended, TourRecommendations as Data } from "@/types/recommendation";
import "@/styles/tour-suggestions.css";

const TITLE_ID = "tour-suggestions-title";

/** ROADMAP 9.3, rule-based: similar tours, then a flight and a hotel to reach the departure city. */
export function TourRecommendations({ tourId }: { tourId: string }) {
  const { state, retry } = useTourRecommendations(tourId);
  // Nothing to suggest is not an error: the section simply does not appear.
  if (state.status === "ready" && !hasAnyRecommendation(state.data)) return null;
  return (
    <section className="container tsg" aria-labelledby={TITLE_ID}>
      <h2 id={TITLE_ID}>Gợi ý cho chuyến đi này</h2>
      {state.status === "loading" && <CardSkeletons count={4} label="Đang tải gợi ý…" />}
      {state.status === "error" && <ErrorState error={state.error} onRetry={retry} />}
      {state.status === "ready" && <RecommendationGroups data={state.data} />}
    </section>
  );
}

function RecommendationGroups({ data }: { data: Data }) {
  const city = meetingCity(data);
  return (
    <>
      <Group title="Tour tương tự" entries={data.tours}
        render={tour => <TourCard tour={tour} sizes={LISTING_CARD_SIZES} />} keyOf={tour => tour.id} />
      {hasTravelHelp(data) && (
        <div className="tsg-travel">
          <p className="tsg-travel-title">{TRAVEL_HELP_TITLE}</p>
          <Group title={flightGroupTitle(city)} entries={data.flights}
            render={flight => <FareCard flight={flight} />} keyOf={flight => flight.offerId} />
          <Group title={hotelGroupTitle(city)} entries={data.hotels}
            render={hotel => <HotelTile hotel={hotel} />} keyOf={hotel => hotel.id} />
        </div>
      )}
    </>
  );
}

interface GroupProps<T> {
  title: string;
  entries: Recommended<T>[];
  render: (item: T) => ReactNode;
  keyOf: (item: T) => string;
}

function Group<T>({ title, entries, render, keyOf }: GroupProps<T>) {
  if (entries.length === 0) return null;
  return (
    <div className="tsg-group">
      <h3>{title}</h3>
      <ul className="tsg-grid">
        {entries.map(entry => (
          <li key={keyOf(entry.item)} className="tsg-item">
            {render(entry.item)}
            <ul className="tsg-reasons" aria-label="Lý do gợi ý">
              {entry.reasons.map(reason => <li key={reason}>{reason}</li>)}
            </ul>
          </li>
        ))}
      </ul>
    </div>
  );
}
