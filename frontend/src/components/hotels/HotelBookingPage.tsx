"use client";

import { useState, type FormEvent } from "react";
import { useAuth } from "@/components/auth/AuthProvider";
import { ContactDetails, MissingPhoneHint, useHasContactPhone } from "@/components/bookings/ContactDetails";
import { LoginPrompt } from "@/components/bookings/LoginPrompt";
import { PriceSummary } from "@/components/bookings/PriceSummary";
import { Breadcrumb } from "@/components/ui/Breadcrumb";
import { QuoteNotice } from "@/components/ui/QuoteNotice";
import { ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { PromotionCodeField } from "@/components/bookings/PromotionCodeField";
import { InvoiceFields } from "@/components/bookings/InvoiceFields";
import { useInvoiceForm } from "@/hooks/useInvoiceForm";
import { useBookingSubmit } from "@/hooks/useBookingSubmit";
import { usePromotionCode, type PromotionCodeState } from "@/hooks/usePromotionCode";
import { useResource } from "@/hooks/useResource";
import { useStayPricedHotel } from "@/hooks/useStayPricedHotel";
import { nameIssue } from "@/lib/booking/rules";
import { formatCurrency, formatDate } from "@/lib/format";
import { roomIssue, stayEstimate, stayNights, stayParams, validateStay } from "@/lib/hotels/stay";
import { contactIssue, contactRequest, EMPTY_CONTACT, type ContactForm } from "@/lib/booking/contact";
import { createHotelBooking } from "@/services/bookings";
import { getHotel } from "@/services/hotels";
import type { HotelDetail, RoomType, Stay } from "@/types/hotel";
import { StayFields } from "./StayFields";

interface HotelBookingPageProps {
  hotelId: string;
  roomTypeId: string;
  initialStay: Stay;
}

export function HotelBookingPage({ hotelId, roomTypeId, initialStay }: HotelBookingPageProps) {
  const pricedStay = validateStay(initialStay) === null ? initialStay : null;
  const { state, retry } = useResource(`hotel:${hotelId}?${pricedStay ? stayParams(pricedStay) : ""}`,
    signal => getHotel(hotelId, pricedStay, signal));
  const { session, loading } = useAuth();
  return (
    <main id="main-content" className="sh-hotels">
      <div className="container sh-hotel-body">
        {state.status === "loading" && <LoadingState label="Đang tải thông tin phòng…" />}
        {state.status === "error" && <ErrorState error={state.error} onRetry={retry} backHref="/khach-san" />}
        {state.status === "ready" && (
          <>
            <Breadcrumb items={[
              { label: "Khách sạn", href: "/khach-san" },
              {
                label: state.data.hotel.name,
                href: `/khach-san/${encodeURIComponent(hotelId)}?${stayParams(initialStay)}`,
              },
              { label: "Gửi yêu cầu đặt phòng" },
            ]} />
            {loading && <p role="status">Đang kiểm tra phiên đăng nhập…</p>}
            {!loading && !session && <LoginPrompt action="gửi yêu cầu đặt phòng" />}
            {!loading && session && (
              <HotelBookingForm detail={state.data} roomTypeId={roomTypeId} initialStay={initialStay}
                defaultGuestName={session.user.fullName} />
            )}
          </>
        )}
      </div>
    </main>
  );
}

interface HotelBookingFormProps {
  detail: HotelDetail;
  roomTypeId: string;
  initialStay: Stay;
  defaultGuestName: string;
}

function HotelBookingForm({ detail, roomTypeId, initialStay, defaultGuestName }: HotelBookingFormProps) {
  const [stay, setStay] = useState(initialStay);
  const [roomId, setRoomId] = useState(roomTypeId || detail.roomTypes[0]?.id || "");
  const [guestName, setGuestName] = useState(defaultGuestName);
  const { submit, busy, error, setError } = useBookingSubmit();
  const hasPhone = useHasContactPhone();
  const [contact, setContact] = useState(EMPTY_CONTACT);
  // Prices follow the stay edited here; the server recalculates the real total when the request is sent.
  const { detail: priced } = useStayPricedHotel(detail.hotel.id, stay, detail, initialStay);
  const room = priced.roomTypes.find(item => item.id === roomId);
  const amount = room ? stayEstimate(room, stay) : null;
  const promo = usePromotionCode({ serviceType: "hotel", tourId: null, amount });
  const invoice = useInvoiceForm();

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const issue = hotelRequestIssue(room, stay, guestName, contact) ?? invoice.issue;
    if (issue || !room) { setError(issue ?? ""); return; }
    void submit(() => createHotelBooking({
      roomTypeId: room.id, checkIn: stay.checkIn, checkOut: stay.checkOut,
      roomCount: stay.rooms, guestCount: stay.guests, leadGuestName: guestName.trim(),
      contact: contactRequest(contact), promotionCode: promo.code, invoice: invoice.input,
    }));
  }

  return (
    <form className="sh-two-column" onSubmit={handleSubmit}>
      <div>
        <RoomAndStay rooms={priced.roomTypes} roomId={roomId} onRoomChange={setRoomId} stay={stay}
          onStayChange={setStay} />
        <LeadGuestField value={guestName} onChange={setGuestName} />
        <ContactDetails contact={contact} onContactChange={setContact} />
        <InvoiceFields form={invoice.form} onChange={invoice.setForm} idPrefix="hotel" framed />
      </div>
      <HotelRequestSummary name={detail.hotel.name} stay={stay} room={room} promo={promo} error={error}
        hasPhone={hasPhone} busy={busy} />
    </form>
  );
}

interface RoomAndStayProps {
  rooms: RoomType[];
  roomId: string;
  onRoomChange: (roomId: string) => void;
  stay: Stay;
  onStayChange: (stay: Stay) => void;
}

function RoomAndStay({ rooms, roomId, onRoomChange, stay, onStayChange }: RoomAndStayProps) {
  return (
    <section className="sh-panel">
      <h2>Phòng và lịch lưu trú</h2>
      <label className="sh-field">
        Loại phòng
        <select value={roomId} onChange={event => onRoomChange(event.target.value)}>
          {rooms.map(item => (
            <option key={item.id} value={item.id}>
              {item.name} · tối đa {item.maxGuests} khách · {formatCurrency(item.referencePricePerNight)}/đêm
            </option>
          ))}
        </select>
      </label>
      <StayFields stay={stay} onChange={onStayChange} />
    </section>
  );
}

function StaySummary({ stay, room }: { stay: Stay; room: RoomType | undefined }) {
  return (
    <PriceSummary
      lines={[
        { label: "Nhận – trả phòng", value: `${formatDate(stay.checkIn)} – ${formatDate(stay.checkOut)}` },
        { label: "Số đêm × số phòng", value: `${stayNights(stay)} × ${stay.rooms}` },
        { label: "Số khách", value: String(stay.guests) },
      ]}
      total={room ? stayEstimate(room, stay) : null}
    />
  );
}

function hotelRequestIssue(room: RoomType | undefined, stay: Stay, guestName: string,
  contact: ContactForm): string | null {
  if (!room) return "Vui lòng chọn loại phòng.";
  return roomIssue(room, stay) ?? nameIssue(guestName) ?? contactIssue(contact);
}

function LeadGuestField({ value, onChange }: { value: string; onChange: (name: string) => void }) {
  return (
    <section className="sh-panel">
      <h2>Khách nhận phòng</h2>
      <label className="sh-field">
        Họ tên người nhận phòng
        <input value={value} onChange={event => onChange(event.target.value)} required minLength={2}
          maxLength={160} autoComplete="name" />
        <small>Đối tác dùng tên này để đối chiếu khi nhận phòng.</small>
      </label>
    </section>
  );
}

interface HotelRequestSummaryProps {
  name: string;
  stay: Stay;
  room: RoomType | undefined;
  promo: PromotionCodeState;
  error: string;
  hasPhone: boolean;
  busy: boolean;
}

/** The sticky right column: the stay's estimate, the partner-quote notice, the code and the send button. */
function HotelRequestSummary({ name, stay, room, promo, error, hasPhone, busy }: HotelRequestSummaryProps) {
  return (
    <aside className="sh-panel sh-sticky" aria-label="Tóm tắt yêu cầu">
      <h2>{name}</h2>
      <StaySummary stay={stay} room={room} />
      <QuoteNotice service="hotel" />
      <PromotionCodeField promo={promo} idPrefix="hotel" />
      {error && <p className="sh-error" role="alert">{error}</p>}
      {!hasPhone && <MissingPhoneHint />}
      <button className="btn btn-primary" type="submit" disabled={busy || !hasPhone}>
        {busy ? "Đang gửi yêu cầu…" : "Gửi yêu cầu đặt phòng"}
      </button>
    </aside>
  );
}
