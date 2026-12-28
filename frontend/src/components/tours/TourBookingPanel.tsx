"use client";

import Link from "next/link";
import { useState } from "react";
import { AddToCartButton } from "@/components/cart/AddToCartButton";
import { checkoutHref } from "@/lib/booking/checkout";
import { holdButtonHint } from "@/lib/booking/hold";
import { MAX_TOUR_TRAVELERS } from "@/lib/booking/rules";
import { bookableCounts } from "@/lib/tours/display";
import { fareNote, pricedDeparture } from "@/lib/tours/fare-classes";
import { seatsNeeded, shortageText } from "@/lib/tours/nearby-departures";
import type { TourDeparture, TravelerCounts } from "@/types/tour";
import { NearbyDepartures, SimilarTours } from "./NearbyDepartures";
import { TourChoiceFields } from "./TourChoiceFields";
import { TourEstimate } from "./TourEstimate";

interface TourBookingPanelProps {
  tourId: string;
  departures: TourDeparture[];
  /** Chosen departure, shared with the departure calendar on the page. */
  departureId: string | null;
  onDepartureChange: (departureId: string) => void;
  /** Head count filled in from the cart or from "Đổi" on the checkout page. */
  initialCounts?: Partial<TravelerCounts>;
  /** Minutes the order holds its seats once confirmed (from the tour API). */
  holdMinutes: number;
}

export function TourBookingPanel(props: TourBookingPanelProps) {
  const bookable = props.departures.filter(departure => departure.isBookable);
  if (bookable.length === 0) {
    return (
      <div className="sh-state nearby-departures" aria-live="polite">
        <h3>Chưa có lịch mở bán</h3>
        <p>Tour hiện chưa có ngày khởi hành nhận khách.</p>
        <SimilarTours tourId={props.tourId} />
      </div>
    );
  }
  return <TourChoicePanel {...props} bookable={bookable} />;
}

/**
 * Counts from the cart are kept as they are, even above the seats left: silently dropping a traveller would
 * book fewer people than the customer meant. The panel says why it cannot be booked instead.
 */
function startCounts(initial: TourBookingPanelProps["initialCounts"]): TravelerCounts {
  const adultCount = Math.min(Math.max(initial?.adultCount ?? 1, 1), MAX_TOUR_TRAVELERS);
  const childCount = Math.min(Math.max(initial?.childCount ?? 0, 0), MAX_TOUR_TRAVELERS - adultCount);
  return { adultCount, childCount, infantCount: Math.max(initial?.infantCount ?? 0, 0) };
}

/**
 * Departure, head count and the estimate; the travellers' details are asked on /dat-tour. A departure that cannot
 * take the party (full, closed, too few seats) stays chosen so the customer sees why, with nearby dates to pick.
 */
function TourChoicePanel(props: TourBookingPanelProps & { bookable: TourDeparture[] }) {
  const { tourId, departures, bookable, departureId, onDepartureChange, initialCounts, holdMinutes } = props;
  const departure = departures.find(item => item.id === departureId) ?? bookable[0];
  const options = bookable.includes(departure) ? bookable : [departure, ...bookable];
  const maxTravelers = Math.min(MAX_TOUR_TRAVELERS, departure.availableSeats);
  const [chosenCounts, setChosenCounts] = useState(() => startCounts(initialCounts));
  const counts = bookableCounts(chosenCounts);
  const seats = seatsNeeded(counts);
  const shortage = shortageText(departure, seats);
  // The cart keeps the standard fare (decided for Lượt B); the estimate shows the class the order would get now.
  const note = fareNote(departure, seats);
  const noInfants = counts.infantCount > 0 && departure.infantPrice === null;
  const blocked = shortage !== null || noInfants;
  const choice = { tourId, departureId: departure.id, ...counts };
  const prices = { adult: departure.adultPrice, child: departure.childPrice, infant: departure.infantPrice };
  return (
    <div className="sh-form">
      <TourChoiceFields departures={options} departure={departure} counts={counts} maxTravelers={maxTravelers}
        onDepartureChange={onDepartureChange} onCountsChange={setChosenCounts} />
      <NearbyDepartures tourId={tourId} departures={departures} chosen={departure} seats={seats}
        onPick={onDepartureChange} />
      {!blocked && <TourEstimate departure={pricedDeparture(departure, seats)} counts={counts} />}
      {!blocked && note && <p className="sh-hint" role="note">{note}</p>}
      <div className="tour-booking-actions">
        <div className="tour-booking-hold">
          {blocked
            ? <button className="btn btn-primary" type="button" disabled>Đặt tour</button>
            : <Link className="btn btn-primary" href={checkoutHref(choice)}
                aria-describedby="tour-booking-hold-hint">Đặt tour</Link>}
          <small id="tour-booking-hold-hint">{holdButtonHint(holdMinutes)}</small>
        </div>
        <AddToCartButton choice={{ departureId: departure.id, ...counts }} prices={prices} disabled={blocked} />
      </div>
      <p id="tour-booking-note" className="tour-api-note">
        Bấm &quot;Đặt tour&quot; để điền thông tin khách và xác nhận; giá được máy chủ tính lại ở bước xác nhận. Thêm
        vào giỏ chỉ lưu lựa chọn, chưa giữ chỗ.
      </p>
    </div>
  );
}
