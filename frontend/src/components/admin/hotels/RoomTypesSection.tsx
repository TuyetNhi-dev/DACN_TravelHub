"use client";

import { useState, type FormEvent } from "react";
import { useSectionSave } from "@/hooks/useSectionSave";
import { EMPTY_ROOM_FORM, toSaveRoomTypeInput, type RoomTypeForm } from "@/lib/admin/hotels";
import { createRoomType } from "@/services/admin-hotels";
import type { AdminHotelDetail } from "@/types/admin-hotel";
import { SectionMessage } from "../tours/SectionMessage";
import { RoomTypeCard } from "./RoomTypeCard";
import { RoomTypeFields } from "./RoomTypeFields";

interface RoomTypesSectionProps {
  hotel: AdminHotelDetail;
  onChanged: (hotel: AdminHotelDetail) => void;
}

export function RoomTypesSection({ hotel, onChanged }: RoomTypesSectionProps) {
  return (
    <section className="adm-panel" aria-labelledby="hotel-rooms-title">
      <h2 id="hotel-rooms-title">Loại phòng và giá hợp đồng</h2>
      <p className="adm-note">
        Giá hợp đồng theo khoảng ngày, chờ đối tác xác nhận chỗ. Mỗi loại phòng chỉ có một giá cho mỗi ngày: các
        khoảng ngày đang áp dụng không được chồng nhau. Không nhập số phòng vì khách sạn là báo giá, không phải tồn kho.
      </p>
      {hotel.roomTypes.length === 0 && <p>Khách sạn chưa có loại phòng nào.</p>}
      {hotel.roomTypes.map(room => (
        <RoomTypeCard key={room.id} hotelId={hotel.id} room={room} canEdit={hotel.canEdit} onChanged={onChanged} />
      ))}
      {hotel.canEdit && <AddRoomTypeForm hotelId={hotel.id} onChanged={onChanged} />}
    </section>
  );
}

function AddRoomTypeForm({ hotelId, onChanged }: { hotelId: string; onChanged: RoomTypesSectionProps["onChanged"] }) {
  const [form, setForm] = useState<RoomTypeForm>(EMPTY_ROOM_FORM);
  const { busy, fieldErrors, message, save } = useSectionSave();

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const next = await save(() => createRoomType(hotelId, toSaveRoomTypeInput(form)), "Đã thêm loại phòng.");
    if (!next) return;
    onChanged(next);
    setForm(EMPTY_ROOM_FORM);
  }

  return (
    <form className="adm-panel" noValidate aria-busy={busy} aria-labelledby="new-room-title"
      onSubmit={event => void onSubmit(event)}>
      <h3 id="new-room-title">Thêm loại phòng</h3>
      <RoomTypeFields idPrefix="new-room" form={form} errorOf={key => fieldErrors[key]?.[0]}
        onChange={(key, value) => setForm(current => ({ ...current, [key]: value }))} />
      <button className="btn btn-outline btn-small" type="submit" disabled={busy}>
        {busy ? "Đang lưu…" : "Thêm loại phòng"}
      </button>
      <SectionMessage message={message} />
    </form>
  );
}
