"use client";

import { useState, type FormEvent } from "react";
import { Breadcrumb } from "@/components/ui/Breadcrumb";
import { ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { useSectionSave } from "@/hooks/useSectionSave";
import { HOTEL_LIST_HREF, hotelFormFrom, toSaveHotelInput, type HotelForm } from "@/lib/admin/hotels";
import { getAdminLookups } from "@/services/admin-catalog";
import { getAdminHotel, updateHotel } from "@/services/admin-hotels";
import type { Lookup } from "@/types/admin";
import type { AdminHotelDetail } from "@/types/admin-hotel";
import { SectionMessage } from "../tours/SectionMessage";
import { useAdmin } from "../shell/AdminProvider";
import { HotelAccessDenied } from "./HotelAccessDenied";
import { HotelInfoFields } from "./HotelInfoFields";
import { RoomTypesSection } from "./RoomTypesSection";

export function HotelEditPage({ hotelId }: { hotelId: string }) {
  const { context } = useAdmin();
  return (
    <main id="main-content" className="sh-page adm-page">
      <div className="sh-page-head">
        <Breadcrumb items={[{ label: "Khách sạn", href: HOTEL_LIST_HREF }, { label: "Sửa khách sạn" }]} />
        <h1>Sửa khách sạn</h1>
      </div>
      {context.capabilities.viewNationwide ? <HotelEditor hotelId={hotelId} /> : <HotelAccessDenied action="xem" />}
    </main>
  );
}

function HotelEditor({ hotelId }: { hotelId: string }) {
  const hotel = useResource(`admin-hotel:${hotelId}`, signal => getAdminHotel(hotelId, signal));
  const lookups = useResource("admin:lookups", getAdminLookups);
  if (hotel.state.status === "error") {
    return <ErrorState error={hotel.state.error} onRetry={hotel.retry} backHref={HOTEL_LIST_HREF}
      backLabel="Danh sách khách sạn" />;
  }
  if (lookups.state.status === "error") return <ErrorState error={lookups.state.error} onRetry={lookups.retry} />;
  if (hotel.state.status === "loading" || lookups.state.status === "loading") {
    return <LoadingState label="Đang tải khách sạn…" />;
  }
  const current = hotel.state.data;
  return (
    <div className="adm-editor-main">
      <HotelInfoForm hotel={current} cities={lookups.state.data.destinations} onChanged={hotel.replace} />
      <RoomTypesSection hotel={current} onChanged={hotel.replace} />
    </div>
  );
}

interface InfoFormProps {
  hotel: AdminHotelDetail;
  cities: Lookup[];
  onChanged: (hotel: AdminHotelDetail) => void;
}

function HotelInfoForm({ hotel, cities, onChanged }: InfoFormProps) {
  const [form, setForm] = useState<HotelForm>(() => hotelFormFrom(hotel));
  const { busy, fieldErrors, message, save, clearMessage } = useSectionSave();

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const next = await save(() => updateHotel(hotel.id, toSaveHotelInput(form)), "Đã lưu thông tin khách sạn.");
    if (!next) return;
    onChanged(next);
    setForm(hotelFormFrom(next));
  }

  return (
    <form className="adm-panel" noValidate aria-busy={busy} aria-labelledby="hotel-info-title"
      onSubmit={event => void onSubmit(event)}>
      <h2 id="hotel-info-title">Thông tin khách sạn</h2>
      {!hotel.canEdit && <p className="adm-note">Bạn chỉ được xem khách sạn, không được sửa.</p>}
      <fieldset disabled={!hotel.canEdit} className="adm-fieldset">
        <HotelInfoFields form={form} cities={cities} errorOf={key => fieldErrors[key]?.[0]}
          onChange={(key, value) => { clearMessage(); setForm(current => ({ ...current, [key]: value })); }} />
      </fieldset>
      <SectionMessage message={message} />
      {hotel.canEdit && (
        <button className="btn btn-primary" type="submit" disabled={busy}>{busy ? "Đang lưu…" : "Lưu thay đổi"}</button>
      )}
    </form>
  );
}
