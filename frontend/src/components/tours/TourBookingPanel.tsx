"use client";

import Link from "next/link";
import { useState } from "react";
import { AddToCartButton } from "@/components/cart/AddToCartButton";
import { checkoutHref } from "@/lib/booking/checkout";
import { holdButtonHint } from "@/lib/booking/hold";
import { MAX_TOUR_TRAVELERS } from "@/lib/booking/rules";
import { bookableCounts } from "@/lib/tours/display";
import type { TourDeparture, TravelerCounts } from "@/types/tour";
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
      <div className="sh-state">
        <h3>Chưa có lịch mở bán</h3>
        <p>Tour hiện chưa có ngày khởi hành nhận khách. Vui lòng quay lại sau hoặc liên hệ tổng đài.</p>
      </div>
    );
  }
  return <TourChoicePanel {...props} departures={bookable} />;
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

/** Departure, head count and the estimate; the travellers' details are asked on /dat-tour. */
function TourChoicePanel(props: TourBookingPanelProps) {
  const { tourId, departures, departureId, onDepartureChange, initialCounts, holdMinutes } = props;
  const departure = departures.find(item => item.id === departureId) ?? departures[0];
  const maxTravelers = Math.min(MAX_TOUR_TRAVELERS, departure.availableSeats);
  const [chosenCounts, setChosenCounts] = useState(() => startCounts(initialCounts));
  const counts = bookableCounts(chosenCounts);
  const tooMany = counts.adultCount + counts.childCount > maxTravelers;
  const noInfants = counts.infantCount > 0 && departure.infantPrice === null;
  const blocked = tooMany || noInfants;
  const choice = { tourId, departureId: departure.id, ...counts };
  const prices = { adult: departure.adultPrice, child: departure.childPrice, infant: departure.infantPrice };
  return (
    <div className="sh-form">
      <TourChoiceFields departures={departures} departure={departure} counts={counts} maxTravelers={maxTravelers}
        onDepartureChange={onDepartureChange} onCountsChange={setChosenCounts} />
      {tooMany && (
        <p className="sh-hint" role="status">
          Lịch này chỉ còn nhận tối đa {maxTravelers} khách cho một đơn. Vui lòng giảm số khách hoặc chọn ngày khác.
        </p>
      )}
      {!blocked && <TourEstimate departure={departure} counts={counts} />}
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
