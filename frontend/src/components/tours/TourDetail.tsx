"use client";

import { useState } from "react";
import { ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { getTour } from "@/services/tours";
import type { CartChoice } from "@/types/cart";
import type { TourDetail as Detail } from "@/types/tour";
import { DepartureTable } from "./DepartureTable";
import { TourBookingNotes } from "./TourBookingNotes";
import { TourBookingPanel } from "./TourBookingPanel";
import { TourHeader } from "./TourHeader";
import { TourHighlights } from "./TourHighlights";
import { TourInclusions } from "./TourInclusions";
import { openBookingPanel, TourMobileBookBar } from "./TourMobileBookBar";
import { TourRecommendations } from "./TourRecommendations";
import { TourRouteMap } from "./TourRouteMap";
import { TourWeather } from "./TourWeather";

const BOOKING_PANEL_ID = "tour-booking";

export function TourDetail({ id, prefill = {} }: { id: string; prefill?: Partial<CartChoice> }) {
  const { state, retry } = useResource(`tour:${id}`, signal => getTour(id, signal));
  return (
    <main id="main-content" className="page-main detail-page">
      {state.status === "loading" && <div className="container"><LoadingState label="Đang tải thông tin tour…" /></div>}
      {state.status === "error" && (
        <div className="container">
          <ErrorState error={state.error} onRetry={retry} backHref="/tour" backLabel="Về danh sách tour" />
        </div>
      )}
      {state.status === "ready" && <TourDetailContent detail={state.data} prefill={prefill} />}
    </main>
  );
}

interface TourDetailContentProps {
  detail: Detail;
  prefill: Partial<CartChoice>;
}

function TourDetailContent({ detail, prefill }: TourDetailContentProps) {
  const { tour, itinerary, departures, images, inclusions, holdMinutes, destinationPoint } = detail;
  // Shared by the departure table and the booking panel's dropdown so both always agree.
  // A departure pre-filled from the cart (or "Đổi" on /dat-tour) stays chosen even when it can no longer take the
  // party: the booking panel then says why and offers nearby dates, instead of silently switching dates.
  const [departureId, setDepartureId] = useState<string | null>(() =>
    departures.find(departure => departure.id === prefill.departureId)?.id
      ?? departures.find(departure => departure.isBookable)?.id ?? null);
  const selected = departures.find(departure => departure.id === departureId) ?? null;
  return (
    <>
      <TourHeader tour={tour} images={images} />
      <div className="container detail-layout">
        <article className="detail-content">
          <TourHighlights tour={tour} departures={departures} />
          {tour.description && <section><h2>Giới thiệu hành trình</h2><p>{tour.description}</p></section>}
          <TourItinerary itinerary={itinerary} />
          <TourInclusions inclusions={inclusions} />
          <section>
            <h2>Lịch khởi hành</h2>
            <DepartureTable departures={departures} selectedId={departureId} onSelect={id => {
              setDepartureId(id);
              // On phones the panel sits below the table: bring it into view so the choice is visible.
              openBookingPanel(BOOKING_PANEL_ID, true);
            }} />
          </section>
          <TourWeather tourId={tour.id} departure={selected} />
          <TourRouteMap destination={destinationPoint} departure={selected} />
          <TourBookingNotes holdMinutes={holdMinutes} />
        </article>
        <aside id={BOOKING_PANEL_ID} className="detail-booking" aria-label="Đặt tour" tabIndex={-1}>
          <span className="kicker">ĐẶT TOUR</span>
          <h2>Chọn lịch &amp; số khách</h2>
          <TourBookingPanel tourId={tour.id} departures={departures} departureId={departureId}
            onDepartureChange={setDepartureId} initialCounts={prefill} holdMinutes={holdMinutes} />
        </aside>
      </div>
      <TourRecommendations tourId={tour.id} />
      <TourMobileBookBar price={tour.basePrice} targetId={BOOKING_PANEL_ID} />
    </>
  );
}

function TourItinerary({ itinerary }: { itinerary: Detail["itinerary"] }) {
  return (
    <section>
      <h2>Lịch trình</h2>
      {itinerary.length ? (
        <ol className="sh-timeline tour-timeline">
          {itinerary.map(day => (
            <li key={day.dayNumber}>
              <b>Ngày {day.dayNumber}</b>
              <div><h3>{day.title}</h3>{day.description && <p>{day.description}</p>}</div>
            </li>
          ))}
        </ol>
      ) : <p>Lịch trình chi tiết đang được cập nhật.</p>}
    </section>
  );
}
