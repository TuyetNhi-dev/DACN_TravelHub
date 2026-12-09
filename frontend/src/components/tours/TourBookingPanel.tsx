"use client";

import { useState, type FormEvent, type ReactNode } from "react";
import { useAuth } from "@/components/auth/AuthProvider";
import { ContactDetails, MissingPhoneHint, useHasContactPhone } from "@/components/bookings/ContactDetails";
import { LoginPrompt } from "@/components/bookings/LoginPrompt";
import { PassengerFields } from "@/components/bookings/PassengerFields";
import { AddToCartButton } from "@/components/cart/AddToCartButton";
import { useCart } from "@/components/cart/CartProvider";
import { useBookingSubmit } from "@/hooks/useBookingSubmit";
import {
  MAX_TOUR_TRAVELERS, infantBirthIssue, passengersIssue, resizePassengers, trimPassengers,
} from "@/lib/booking/rules";
import { contactIssue, contactRequest, EMPTY_CONTACT, type ContactForm } from "@/lib/booking/contact";
import { holdButtonHint } from "@/lib/booking/hold";
import { vietnamToday } from "@/lib/format";
import { bookableCounts } from "@/lib/tours/display";
import { createTourBooking } from "@/services/bookings";
import { tourEstimate } from "@/lib/tours/display";
import { PromotionCodeField } from "@/components/bookings/PromotionCodeField";
import { InvoiceFields } from "@/components/bookings/InvoiceFields";
import { useInvoiceForm } from "@/hooks/useInvoiceForm";
import { usePromotionCode } from "@/hooks/usePromotionCode";
import type { PassengerInput } from "@/types/booking";
import type { TourDeparture, TravelerCounts } from "@/types/tour";
import { TourChoiceFields } from "./TourChoiceFields";
import { TourEstimate } from "./TourEstimate";

interface TourBookingPanelProps {
  /** Lets "Áp dụng mã" check codes limited to this tour. */
  tourId: string;
  departures: TourDeparture[];
  /** Chosen departure, shared with the departure calendar on the page. */
  departureId: string | null;
  onDepartureChange: (departureId: string) => void;
  /** Head count filled in from the cart's "Đặt ngay" link. */
  initialCounts?: Partial<TravelerCounts>;
  /** Minutes the order holds its seats for payment (from the tour API). */
  holdMinutes: number;
}

export function TourBookingPanel(props: TourBookingPanelProps) {
  const bookable = props.departures.filter(departure => departure.isBookable);
  const { loading } = useAuth();
  if (bookable.length === 0) {
    return (
      <div className="sh-state">
        <h3>Chưa có lịch mở bán</h3>
        <p>Tour hiện chưa có ngày khởi hành nhận khách. Vui lòng quay lại sau hoặc liên hệ tổng đài.</p>
      </div>
    );
  }
  if (loading) return <p role="status">Đang kiểm tra phiên đăng nhập…</p>;
  return <TourBookingForm {...props} departures={bookable} />;
}

/**
 * Counts from the cart are kept as they are, even above the seats left: silently dropping a traveller would
 * book fewer people than the customer meant. The form shows why it cannot be booked instead.
 */
function startCounts(initial: TourBookingPanelProps["initialCounts"]): TravelerCounts {
  const adultCount = Math.min(Math.max(initial?.adultCount ?? 1, 1), MAX_TOUR_TRAVELERS);
  const childCount = Math.min(Math.max(initial?.childCount ?? 0, 0), MAX_TOUR_TRAVELERS - adultCount);
  return { adultCount, childCount, infantCount: Math.max(initial?.infantCount ?? 0, 0) };
}

/** Guests choose a departure and head count to put in the cart; booking itself needs an account. */
function TourBookingForm(props: TourBookingPanelProps) {
  const { tourId, departures, departureId, onDepartureChange, initialCounts, holdMinutes } = props;
  const { session } = useAuth();
  const departure = departures.find(item => item.id === departureId) ?? departures[0];
  const maxTravelers = Math.min(MAX_TOUR_TRAVELERS, departure.availableSeats);
  const [chosenCounts, setChosenCounts] = useState(() => startCounts(initialCounts));
  const [typedPassengers, setPassengers] = useState<PassengerInput[]>([]);
  // Derived on every render, so a departure without infant fares never keeps infants from the previous one.
  const counts = bookableCounts(departure, chosenCounts);
  const passengers = resizePassengers(typedPassengers, counts.adultCount, counts.childCount, counts.infantCount);

  const choice = { departureId: departure.id, ...counts };
  const prices = { adult: departure.adultPrice, child: departure.childPrice, infant: departure.infantPrice };
  const tooMany = counts.adultCount + counts.childCount > maxTravelers;
  return (
    <div className="sh-form">
      <TourChoiceFields departures={departures} departure={departure} counts={counts} maxTravelers={maxTravelers}
        onDepartureChange={onDepartureChange} onCountsChange={setChosenCounts} />
      {tooMany && (
        <p className="sh-hint" role="status">
          Lịch này chỉ còn nhận tối đa {maxTravelers} khách cho một đơn. Vui lòng giảm số khách hoặc chọn ngày khác.
        </p>
      )}
      {session ? (
        <BookingFields tourId={tourId} departure={departure} counts={counts} maxTravelers={maxTravelers}
          passengers={passengers} onPassengersChange={setPassengers} holdMinutes={holdMinutes}
          cartButton={<AddToCartButton choice={choice} prices={prices} disabled={tooMany} />} />
      ) : (
        <>
          <TourEstimate departure={departure} counts={counts} />
          <AddToCartButton choice={choice} prices={prices} disabled={tooMany} />
          <LoginPrompt action="đặt tour" />
        </>
      )}
    </div>
  );
}

interface BookingFieldsProps {
  tourId: string;
  departure: TourDeparture;
  counts: TravelerCounts;
  maxTravelers: number;
  passengers: PassengerInput[];
  onPassengersChange: (passengers: PassengerInput[]) => void;
  cartButton: ReactNode;
  holdMinutes: number;
}

function BookingFields(props: BookingFieldsProps) {
  const { tourId, departure, counts, passengers, onPassengersChange, cartButton, holdMinutes } = props;
  const { submit, busy, error, setError } = useBookingSubmit();
  const promo = usePromotionCode({ serviceType: "tour", tourId,
    amount: tourEstimate(departure, counts.adultCount, counts.childCount, counts.infantCount) });
  const { removeDeparture } = useCart();
  const hasPhone = useHasContactPhone();
  const [contact, setContact] = useState(EMPTY_CONTACT);
  const invoice = useInvoiceForm();

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const issue = bookingIssue(props, contact) ?? invoice.issue;
    if (issue) { setError(issue); return; }
    void submit(async () => {
      const booking = await createTourBooking({
        departureId: departure.id, ...counts, passengers: trimPassengers(passengers),
        contact: contactRequest(contact), promotionCode: promo.code, invoice: invoice.input,
      });
      // The departure is booked now, so its cart line (if any) is no longer needed.
      await removeDeparture(departure.id);
      return booking;
    });
  }

  return (
    <form className="sh-form" onSubmit={handleSubmit} aria-describedby="tour-booking-note">
      <PassengerFields passengers={passengers} onChange={onPassengersChange} idPrefix="tour-passenger" />
      <ContactDetails contact={contact} onContactChange={setContact} />
      <InvoiceFields form={invoice.form} onChange={invoice.setForm} idPrefix="tour" />
      <TourEstimate departure={departure} counts={counts} />
      <PromotionCodeField promo={promo} idPrefix="tour" />
      {error && <p className="sh-error" role="alert">{error}</p>}
      {!hasPhone && <MissingPhoneHint />}
      <TourBookingActions busy={busy} hasPhone={hasPhone} cartButton={cartButton} holdMinutes={holdMinutes} />
      <TourBookingNote />
    </form>
  );
}

function TourBookingActions({ busy, hasPhone, cartButton, holdMinutes }: {
  busy: boolean; hasPhone: boolean; cartButton: ReactNode; holdMinutes: number;
}) {
  return (
    <div className="tour-booking-actions">
      <div className="tour-booking-hold">
        <button className="btn btn-primary" type="submit" disabled={busy || !hasPhone}
          aria-describedby="tour-booking-hold-hint">
          {busy ? "Đang tạo đơn…" : "Tiếp tục thanh toán"}
        </button>
        <small id="tour-booking-hold-hint">{holdButtonHint(holdMinutes)}</small>
      </div>
      {cartButton}
    </div>
  );
}

function TourBookingNote() {
  return (
    <p id="tour-booking-note" className="tour-api-note">
      Tổng tiền được máy chủ tính lại theo giá của lịch khởi hành. Đơn được xác nhận ngay khi thanh toán trong
      thời gian giữ chỗ. Thêm vào giỏ chỉ lưu lựa chọn, chưa giữ chỗ.
    </p>
  );
}

/** First problem to show before sending; the server checks every rule again. */
function bookingIssue({ departure, counts, maxTravelers, passengers }: BookingFieldsProps, contact: ContactForm) {
  if (counts.adultCount + counts.childCount > maxTravelers) {
    return `Lịch này chỉ nhận tối đa ${maxTravelers} khách cho một đơn.`;
  }
  return passengersIssue(passengers) ?? infantBirthIssue(passengers, departure.departureDate, vietnamToday())
    ?? contactIssue(contact);
}
