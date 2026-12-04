"use client";

import { useState, type FormEvent } from "react";
import { useFocusFirstField } from "@/hooks/useFocusFirstField";
import { useSectionSave } from "@/hooks/useSectionSave";
import {
  EMPTY_OFFER_FORM, offerFormFrom, overlappingOffer, toSaveOfferInput, type OfferForm,
} from "@/lib/admin/hotels";
import { formatDate } from "@/lib/format";
import { saveHotelOffer } from "@/services/admin-hotels";
import type { AdminHotelDetail, AdminHotelOffer, AdminRoomType } from "@/types/admin-hotel";
import { SectionMessage } from "../tours/SectionMessage";
import { HotelOfferFields } from "./HotelOfferFields";

interface HotelOfferFormProps {
  hotelId: string;
  room: AdminRoomType;
  /** The range being edited; absent for a new one. */
  offer?: AdminHotelOffer;
  onSaved: (hotel: AdminHotelDetail) => void;
  onClose: () => void;
}

/** One price range. The overlap line is an early warning; the server refuses an overlap with 409 anyway. */
export function HotelOfferForm({ hotelId, room, offer, onSaved, onClose }: HotelOfferFormProps) {
  const [form, setForm] = useState<OfferForm>(() => (offer ? offerFormFrom(offer) : EMPTY_OFFER_FORM));
  const { busy, fieldErrors, message, save } = useSectionSave();
  const overlap = overlappingOffer(room.offers, form, offer?.id);
  const formRef = useFocusFirstField<HTMLFormElement>();

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const next = await save(() => saveHotelOffer(hotelId, room.id, toSaveOfferInput(form), offer?.id),
      offer ? "Đã lưu giá." : "Đã thêm giá.");
    if (next) onSaved(next);
  }

  return (
    <form ref={formRef} className="adm-fieldset" noValidate aria-busy={busy}
      aria-label={offer ? `Sửa giá ${room.name}` : `Thêm giá ${room.name}`} onSubmit={event => void onSubmit(event)}>
      <HotelOfferFields idPrefix={`offer-${room.id}-${offer?.id ?? "new"}`} form={form}
        errorOf={key => fieldErrors[key]?.[0]}
        onChange={(key, value) => setForm(current => ({ ...current, [key]: value }))} />
      {overlap && (
        <p className="sh-error" role="alert">
          Chồng với giá {formatDate(overlap.validFrom)} – {formatDate(overlap.validTo)}. Thu hẹp hoặc tắt khoảng đó
          trước.
        </p>
      )}
      <div className="adm-actions">
        <button className="btn btn-primary btn-small" type="submit" disabled={busy || overlap !== null}>
          {busy ? "Đang lưu…" : "Lưu giá"}
        </button>
        <button className="btn btn-ghost btn-small" type="button" onClick={onClose}>Hủy</button>
      </div>
      <SectionMessage message={message} />
    </form>
  );
}
