"use client";

import { useState, type FormEvent } from "react";
import { ContactDetails, MissingPhoneHint, useHasContactPhone } from "@/components/bookings/ContactDetails";
import { PassengerFields } from "@/components/bookings/PassengerFields";
import { PriceSummary } from "@/components/bookings/PriceSummary";
import { QuoteNotice } from "@/components/ui/QuoteNotice";
import { PromotionCodeField } from "@/components/bookings/PromotionCodeField";
import { InvoiceFields } from "@/components/bookings/InvoiceFields";
import { useInvoiceForm } from "@/hooks/useInvoiceForm";
import { useBookingSubmit } from "@/hooks/useBookingSubmit";
import { usePromotionCode, type PromotionCodeState } from "@/hooks/usePromotionCode";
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
  const promo = usePromotionCode({ serviceType: "flight", tourId: null, amount: flightTotal(offer, count) });
  const invoice = useInvoiceForm();

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const issue = flightRequestIssue(passengers, contact) ?? invoice.issue;
    if (issue) { setError(issue); return; }
    const trimmed = trimPassengers(passengers);
    const request = {
      offerId: offer.offerId, passengers: trimmed, contact: contactRequest(contact), promotionCode: promo.code,
      invoice: invoice.input,
    };
    void submit(() => createFlightBooking(request),
      onCreated && (booking => onCreated(booking, trimmed)));
  }

  return (
    <form className="sh-two-column" onSubmit={handleSubmit}>
      <div>
        <FlightCard offer={offer} passengers={count} showTerms />
        <FlightPassengers passengers={passengers} onChange={setPassengers} />
        <ContactDetails contact={contact} onContactChange={setContact} />
        <InvoiceFields form={invoice.form} onChange={invoice.setForm} idPrefix="flight" framed />
      </div>
      <FlightRequestSummary offer={offer} count={count} promo={promo} shortage={shortage} error={error}
        hasPhone={hasPhone} busy={busy} submitLabel={submitLabel} />
    </form>
  );
}

interface FlightRequestSummaryProps {
  offer: FlightOffer;
  count: number;
  promo: PromotionCodeState;
  shortage: string | null;
  error: string;
  hasPhone: boolean;
  busy: boolean;
  submitLabel?: string;
}

/** The sticky right column: fare, code, deal-seat shortage and the send button. */
function FlightRequestSummary(props: FlightRequestSummaryProps) {
  const { offer, count, promo, shortage, error, hasPhone, busy, submitLabel } = props;
  return (
    <aside className="sh-panel sh-sticky" aria-label="Tóm tắt yêu cầu">
      <h2>Tóm tắt</h2>
      <FlightFareSummary offer={offer} passengers={count} />
      <PromotionCodeField promo={promo} idPrefix="flight" />
      {shortage && <p className="sh-error" role="alert">{shortage}</p>}
      {error && <p className="sh-error" role="alert">{error}</p>}
      {!hasPhone && <MissingPhoneHint />}
      <button className="btn btn-primary" type="submit" disabled={busy || !hasPhone || shortage !== null}>
        {busy ? "Đang gửi…" : submitLabel ?? (isDeal(offer) ? "Tiếp tục thanh toán" : "Gửi yêu cầu đặt vé")}
      </button>
    </aside>
  );
}

function FlightPassengers({ passengers, onChange }: {
  passengers: PassengerInput[]; onChange: (passengers: PassengerInput[]) => void;
}) {
  return (
    <section className="sh-panel">
      <h2>Thông tin hành khách</h2>
      <p className="sh-hotel-caption">Nhập đúng họ tên như trên CCCD/hộ chiếu. Cần ít nhất một người lớn.</p>
      <PassengerFields passengers={passengers} onChange={onChange} idPrefix="flight-passenger" typeEditable />
    </section>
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
