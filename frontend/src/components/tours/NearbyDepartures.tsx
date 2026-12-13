"use client";

import Link from "next/link";
import { useResource } from "@/hooks/useResource";
import { formatCurrency, formatDate, vietnamToday } from "@/lib/format";
import { nearbyDepartures, shortageText } from "@/lib/tours/nearby-departures";
import { tourHref } from "@/lib/tours/display";
import { getTourRecommendations } from "@/services/recommendations";
import type { TourDeparture } from "@/types/tour";

const SIMILAR_LIMIT = 3;

interface NearbyDeparturesProps {
  tourId: string;
  departures: TourDeparture[];
  chosen: TourDeparture;
  /** Seat-taking travellers (adults + children): the head count is kept when another date is picked. */
  seats: number;
  onPick: (departureId: string) => void;
}

/**
 * The chosen departure cannot take the party: up to three nearby dates of the same tour that can, or, without
 * any, tours of the same kind that still sell. Announced politely so a screen reader hears why booking stopped.
 */
export function NearbyDepartures({ tourId, departures, chosen, seats, onPick }: NearbyDeparturesProps) {
  const reason = shortageText(chosen, seats);
  if (reason === null) return null;
  const options = nearbyDepartures(departures, chosen, seats, vietnamToday());
  return (
    <section className="nearby-departures" aria-live="polite" aria-labelledby="nearby-title">
      <p id="nearby-title" className="sh-hint">{reason}</p>
      {options.length > 0 ? (
        <>
          <p className="nearby-lead">Lịch gần nhất còn đủ chỗ cho {seats} khách:</p>
          <ul className="nearby-list">
            {options.map(departure => (
              <li key={departure.id}>
                <button type="button" className="nearby-option" onClick={() => onPick(departure.id)}>
                  <strong>{formatDate(departure.departureDate)}</strong>
                  <span>Từ {departure.departureFrom}</span>
                  <span>{formatCurrency(departure.adultPrice)} / người lớn</span>
                  <span>Còn {departure.availableSeats} chỗ</span>
                </button>
              </li>
            ))}
          </ul>
        </>
      ) : (
        <SimilarTours tourId={tourId} />
      )}
    </section>
  );
}

/** No nearby date fits: the 9.3 suggestions (they only list tours with a bookable departure). */
export function SimilarTours({ tourId }: { tourId: string }) {
  const { state } = useResource(`tour-suggestions:${tourId}`, signal => getTourRecommendations(tourId, signal));
  if (state.status === "loading") return <p role="status">Đang tìm tour tương tự còn chỗ…</p>;
  const tours = state.status === "ready" ? state.data.tours.slice(0, SIMILAR_LIMIT) : [];
  if (tours.length === 0) {
    return (
      <p className="nearby-lead">Chưa có lịch nào gần đó còn đủ chỗ. Vui lòng chọn ngày khác hoặc gọi tổng đài.</p>
    );
  }
  return (
    <>
      <p className="nearby-lead">Không có lịch gần còn đủ chỗ. Tour tương tự đang mở bán:</p>
      <ul className="nearby-list">
        {tours.map(({ item }) => (
          <li key={item.id}>
            <Link className="nearby-option" href={tourHref(item.id)}>
              <strong>{item.title}</strong>
              <span>{item.destination}</span>
              <span>Giá từ {formatCurrency(item.basePrice)}</span>
            </Link>
          </li>
        ))}
      </ul>
    </>
  );
}
