"use client";

import { useState, type FormEvent } from "react";
import { ContactDetails, MissingPhoneHint, useHasContactPhone } from "@/components/bookings/ContactDetails";
import { PassengerFields } from "@/components/bookings/PassengerFields";
import { PriceSummary } from "@/components/bookings/PriceSummary";
import { QuoteNotice } from "@/components/ui/QuoteNotice";
import { useBookingSubmit } from "@/hooks/useBookingSubmit";
import { emptyPassengers, passengersIssue, trimPassengers } from "@/lib/booking/rules";
import { flightTotal } from "@/lib/flights/search";
import { formatCurrency } from "@/lib/format";
import { contactIssue, contactRequest, EMPTY_CONTACT, type ContactForm } from "@/lib/booking/contact";
import { createFlightBooking } from "@/services/bookings";
import type { BookingDetail, PassengerInput } from "@/types/booking";
import type { FlightOffer } from "@/types/flight";
import { isDeal, seatShortage } from "@/lib/flights/deals";
import { DealNotice } from "./DealBadges";
import { FlightCard } from "./FlightCard";

interface FlightBookingFormProps {
  offer: FlightOffer;
  passengers: number;
  submitLabel?: string;
  /** Keeps the user on the page (round trip); otherwise the new order opens. */
  onCreated?: (booking: BookingDetail, passengers: PassengerInput[]) => void;
}

export function FlightBookingForm({ offer, passengers: count, submitLabel, onCreated }: FlightBookingFormProps) {
  const [passengers, setPassengers] = useState(() => emptyPassengers(count, 0));
  const { submit, busy, error, setError } = useBookingSubmit();
  const hasPhone = useHasContactPhone();
  const [contact, setContact] = useState(EMPTY_CONTACT);
  const shortage = seatShortage(offer, count);

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const issue = flightRequestIssue(passengers, contact);
    if (issue) { setError(issue); return; }
    const trimmed = trimPassengers(passengers);
    const request = { offerId: offer.offerId, passengers: trimmed, contact: contactRequest(contact) };
    void submit(() => createFlightBooking(request),
      onCreated && (booking => onCreated(booking, trimmed)));
  }

  return (
    <form className="sh-two-column" onSubmit={handleSubmit}>
      <div>
        <FlightCard offer={offer} passengers={count} showTerms />
        <section className="sh-panel">
          <h2>Thông tin hành khách</h2>
          <p className="sh-hotel-caption">Nhập đúng họ tên như trên CCCD/hộ chiếu. Cần ít nhất một người lớn.</p>
          <PassengerFields passengers={passengers} onChange={setPassengers} idPrefix="flight-passenger"
            typeEditable />
        </section>
        <ContactDetails contact={contact} onContactChange={setContact} />
      </div>
      <aside className="sh-panel sh-sticky" aria-label="Tóm tắt yêu cầu">
        <h2>Tóm tắt</h2>
        <FlightFareSummary offer={offer} passengers={count} />
        {shortage && <p className="sh-error" role="alert">{shortage}</p>}
        {error && <p className="sh-error" role="alert">{error}</p>}
        {!hasPhone && <MissingPhoneHint />}
        <button className="btn btn-primary" type="submit" disabled={busy || !hasPhone || shortage !== null}>
          {busy ? "Đang gửi…" : submitLabel ?? (isDeal(offer) ? "Giữ ghế và thanh toán" : "Gửi yêu cầu đặt vé")}
        </button>
      </aside>
    </form>
  );
}

function flightRequestIssue(passengers: PassengerInput[], contact: ContactForm): string | null {
  if (!passengers.some(passenger => passenger.passengerType === "adult")) {
    return "Cần ít nhất một hành khách người lớn.";
  }
  return passengersIssue(passengers) ?? contactIssue(contact);
}

/** Fare, party size and total, with the deal or partner-quote notice that goes with the fare. */
export function FlightFareSummary({ offer, passengers }: { offer: FlightOffer; passengers: number }) {
  const deal = isDeal(offer);
  return (
    <>
      <PriceSummary
        lines={[
          { label: deal ? "Giá deal / khách" : "Giá hợp đồng / khách", value: formatCurrency(offer.referencePrice) },
          { label: "Số hành khách", value: String(passengers) },
        ]}
        total={flightTotal(offer, passengers)}
      />
      {deal ? <DealNotice /> : <QuoteNotice service="flight" />}
    </>
  );
}
