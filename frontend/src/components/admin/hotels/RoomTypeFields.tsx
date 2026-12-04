"use client";

import { FieldShell } from "@/components/services/ServiceFields";
import { MAX_ROOM_GUESTS, type RoomTypeForm } from "@/lib/admin/hotels";

interface RoomTypeFieldsProps {
  /** Keeps ids unique when several room forms are on the page. */
  idPrefix: string;
  form: RoomTypeForm;
  errorOf: (key: string) => string | undefined;
  onChange: (key: keyof RoomTypeForm, value: string) => void;
}

/** A room type has a name and a guest limit, never a room count: hotel prices are quotes, not stock. */
export function RoomTypeFields({ idPrefix, form, errorOf, onChange }: RoomTypeFieldsProps) {
  return (
    <div className="svc-grid">
      <FieldShell fieldKey={`${idPrefix}-name`} label="Tên loại phòng" required error={errorOf("name")}>
        {a11y => <input {...a11y} maxLength={160} value={form.name}
          onChange={event => onChange("name", event.target.value)} />}
      </FieldShell>
      <FieldShell fieldKey={`${idPrefix}-guests`} label="Số khách tối đa" required error={errorOf("maxGuests")}>
        {a11y => <input {...a11y} type="number" min={1} max={MAX_ROOM_GUESTS} value={form.maxGuests}
          onChange={event => onChange("maxGuests", event.target.value)} />}
      </FieldShell>
      <div className="svc-grid-wide">
        <FieldShell fieldKey={`${idPrefix}-description`} label="Mô tả" required={false}
          error={errorOf("description")}>
          {a11y => <textarea {...a11y} rows={2} maxLength={5000} value={form.description}
            onChange={event => onChange("description", event.target.value)} />}
        </FieldShell>
      </div>
    </div>
  );
}
