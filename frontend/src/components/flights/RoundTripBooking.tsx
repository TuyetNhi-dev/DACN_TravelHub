"use client";

import { useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useBookingSubmit } from "@/hooks/useBookingSubmit";
import { seatShortage } from "@/lib/flights/deals";
import { formatTime } from "@/lib/format";
import { createFlightBooking } from "@/services/bookings";
import type { BookingDetail, PassengerInput } from "@/types/booking";
import type { FlightOffer } from "@/types/flight";
import { FlightBookingForm, FlightFareSummary } from "./FlightBookingForm";
import { FlightCard } from "./FlightCard";
import { SEPARATE_ORDERS_NOTE } from "./RoundTripResults";

interface RoundTripBookingProps {
  outbound: FlightOffer;
  inbound: FlightOffer;
  passengers: number;
}

interface OutboundDone {
  booking: BookingDetail;
  passengers: PassengerInput[];
}

/**
 * Step 1 sends the outbound request as its own order; step 2 offers the return leg right away with the same
 * passengers, kept in memory only. Two orders, because each leg is confirmed and paid on its own.
 */
export function RoundTripBooking({ outbound, inbound, passengers }: RoundTripBookingProps) {
  const [done, setDone] = useState<OutboundDone | null>(null);
  return (
    <>
      <ol className="sf-steps" aria-label="Các bước đặt khứ hồi">
        <li aria-current={done ? undefined : "step"}>1 · Đơn chiều đi</li>
        <li aria-current={done ? "step" : undefined}>2 · Đơn chiều về</li>
      </ol>
      <p className="fp-separate" role="note">{SEPARATE_ORDERS_NOTE}</p>
      {done
        ? <ReturnLegStep outboundBooking={done.booking} inbound={inbound} passengers={done.passengers} />
        : <FlightBookingForm offer={outbound} passengers={passengers} submitLabel="Gửi yêu cầu chiều đi"
            onCreated={(booking, list) => setDone({ booking, passengers: list })} />}
    </>
  );
}

interface ReturnLegStepProps {
  outboundBooking: BookingDetail;
  inbound: FlightOffer;
  passengers: PassengerInput[];
}

function ReturnLegStep({ outboundBooking, inbound, passengers }: ReturnLegStepProps) {
  const router = useRouter();
  const { submit, busy, error } = useBookingSubmit();
  const outboundHref = `/bookings/${encodeURIComponent(outboundBooking.id)}?created=1`;
  const shortage = seatShortage(inbound, passengers.length);
  // The return leg is the same trip: same travellers and the same đặt hộ contact as the outbound order.
  const send = () => void submit(() => createFlightBooking({
    offerId: inbound.offerId, passengers, contact: outboundBooking.contact,
  }),
    booking => router.push(`/bookings/${encodeURIComponent(booking.id)}?created=1`));

  return (
    <div className="sh-two-column">
      <div>
        <OutboundCreatedNotice booking={outboundBooking} />
        <FlightCard offer={inbound} passengers={passengers.length} showTerms />
        <section className="sh-panel">
          <h2>Hành khách chiều về</h2>
          <ul>
            {passengers.map((passenger, index) => <li key={index + passenger.fullName}>{passenger.fullName}</li>)}
          </ul>
          <p className="sh-hotel-caption">Dùng lại danh sách hành khách của chiều đi.</p>
        </section>
      </div>
      <aside className="sh-panel sh-sticky" aria-label="Tóm tắt chiều về">
        <h2>Chiều về</h2>
        <FlightFareSummary offer={inbound} passengers={passengers.length} />
        {shortage && <p className="sh-error" role="alert">{shortage}</p>}
        {error && <p className="sh-error" role="alert">{error}</p>}
        <button type="button" className="btn btn-primary" disabled={busy || shortage !== null} onClick={send}>
          {busy ? "Đang gửi yêu cầu…" : "Đặt chiều về ngay"}
        </button>
        <Link className="btn btn-outline" href={outboundHref}>Để sau, xem đơn chiều đi</Link>
      </aside>
    </div>
  );
}

function OutboundCreatedNotice({ booking }: { booking: BookingDetail }) {
  return (
    <>
      <p className="sh-success" role="status">
        Đã tạo đơn chiều đi, mã <strong>{booking.code}</strong>. Đặt chiều về ngay bên dưới.
      </p>
      {booking.holdExpiresAt && (
        <p className="sh-error" role="note">
          Chiều đi là vé deal, ghế được giữ đến {formatTime(booking.holdExpiresAt)}. Nhớ thanh toán đơn
          {" "}{booking.code} trong hạn, nếu không ghế sẽ được trả lại.
        </p>
      )}
    </>
  );
}
