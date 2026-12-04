"use client";

import { useState, type FormEvent } from "react";
import { useFocusFirstField } from "@/hooks/useFocusFirstField";
import { useSectionSave } from "@/hooks/useSectionSave";
import { roomFormFrom, toSaveRoomTypeInput, type RoomTypeForm } from "@/lib/admin/hotels";
import { updateRoomType } from "@/services/admin-hotels";
import type { AdminHotelDetail, AdminRoomType } from "@/types/admin-hotel";
import { SectionMessage } from "../tours/SectionMessage";
import { HotelOfferForm } from "./HotelOfferForm";
import { HotelOffersTable } from "./HotelOffersTable";
import { RoomTypeFields } from "./RoomTypeFields";

interface RoomTypeCardProps {
  hotelId: string;
  room: AdminRoomType;
  canEdit: boolean;
  onChanged: (hotel: AdminHotelDetail) => void;
}

/** "new" opens an empty price form, an offer id opens that range for editing, null closes the form. */
type OfferEditing = "new" | string | null;

export function RoomTypeCard({ hotelId, room, canEdit, onChanged }: RoomTypeCardProps) {
  const [editingRoom, setEditingRoom] = useState(false);
  const [editingOffer, setEditingOffer] = useState<OfferEditing>(null);
  const offer = editingOffer && editingOffer !== "new" ? room.offers.find(o => o.id === editingOffer) : undefined;
  const titleId = `room-${room.id}-title`;

  return (
    <article className="adm-panel" aria-labelledby={titleId}>
      <div className="adm-panel-head">
        <h3 id={titleId}>{room.name} <small>· tối đa {room.maxGuests} khách</small></h3>
        {canEdit && (
          <button type="button" className="btn btn-ghost btn-small" aria-expanded={editingRoom}
            onClick={() => setEditingRoom(open => !open)}>{editingRoom ? "Đóng" : "Sửa loại phòng"}</button>
        )}
      </div>
      {room.description && <p>{room.description}</p>}
      {editingRoom && (
        <RoomEditForm hotelId={hotelId} room={room}
          onSaved={hotel => { onChanged(hotel); setEditingRoom(false); }} />
      )}
      <HotelOffersTable room={room} canEdit={canEdit} onEdit={setEditingOffer} />
      {canEdit && editingOffer === null && (
        <button type="button" className="btn btn-outline btn-small" onClick={() => setEditingOffer("new")}>
          Thêm khoảng giá
        </button>
      )}
      {canEdit && editingOffer !== null && (
        <HotelOfferForm key={editingOffer} hotelId={hotelId} room={room} offer={offer}
          onSaved={hotel => { onChanged(hotel); setEditingOffer(null); }} onClose={() => setEditingOffer(null)} />
      )}
    </article>
  );
}

interface RoomEditFormProps {
  hotelId: string;
  room: AdminRoomType;
  onSaved: (hotel: AdminHotelDetail) => void;
}

function RoomEditForm({ hotelId, room, onSaved }: RoomEditFormProps) {
  const [form, setForm] = useState<RoomTypeForm>(() => roomFormFrom(room));
  const { busy, fieldErrors, message, save } = useSectionSave();
  const formRef = useFocusFirstField<HTMLFormElement>();

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const next = await save(() => updateRoomType(hotelId, room.id, toSaveRoomTypeInput(form)), "Đã lưu loại phòng.");
    if (next) onSaved(next);
  }

  return (
    <form ref={formRef} className="adm-fieldset" noValidate aria-busy={busy}
      aria-label={`Sửa loại phòng ${room.name}`}
      onSubmit={event => void onSubmit(event)}>
      <RoomTypeFields idPrefix={`room-${room.id}`} form={form} errorOf={key => fieldErrors[key]?.[0]}
        onChange={(key, value) => setForm(current => ({ ...current, [key]: value }))} />
      <button className="btn btn-primary btn-small" type="submit" disabled={busy}>{busy ? "Đang lưu…" : "Lưu"}</button>
      <SectionMessage message={message} />
    </form>
  );
}
