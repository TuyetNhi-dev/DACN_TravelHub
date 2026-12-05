"use client";

import { FieldShell } from "@/components/services/ServiceFields";
import { HOTEL_STATUS, type HotelForm } from "@/lib/admin/hotels";
import type { Lookup } from "@/types/admin";

const STAR_CHOICES = [1, 2, 3, 4, 5].map(star => ({ id: String(star), name: `${star} sao` }));
const STATUS_CHOICES = Object.entries(HOTEL_STATUS).map(([id, meta]) => ({ id, name: meta.label }));

interface HotelInfoFieldsProps {
  form: HotelForm;
  cities: Lookup[];
  errorOf: (key: string) => string | undefined;
  onChange: (key: keyof HotelForm, value: string) => void;
}

/** "Thông tin khách sạn". Limits mirror AdminHotelValidator; the server checks them again. */
export function HotelInfoFields({ form, cities, errorOf, onChange }: HotelInfoFieldsProps) {
  const field = (key: keyof HotelForm) => ({
    fieldKey: key, value: form[key], error: errorOf(key), onChange: (value: string) => onChange(key, value),
  });
  return (
    <div className="svc-grid">
      <FieldShell fieldKey="name" label="Tên khách sạn" required error={errorOf("name")}>
        {a11y => <input {...a11y} maxLength={255} value={form.name} onChange={e => onChange("name", e.target.value)} />}
      </FieldShell>
      <ChoiceField label="Thành phố" choices={cities} emptyLabel="Chọn…" {...field("locationId")} />
      <ChoiceField label="Hạng sao" choices={STAR_CHOICES} emptyLabel="Chưa xếp hạng" optional
        {...field("starRating")} />
      <ChoiceField label="Trạng thái" choices={STATUS_CHOICES} hint="Khách sạn đã ẩn không hiện cho khách hàng"
        {...field("status")} />
      <div className="svc-grid-wide">
        <FieldShell fieldKey="address" label="Địa chỉ" required={false} error={errorOf("address")}>
          {a11y => <input {...a11y} maxLength={400} value={form.address}
            onChange={e => onChange("address", e.target.value)} />}
        </FieldShell>
      </div>
      <div className="svc-grid-wide">
        <FieldShell fieldKey="description" label="Mô tả" required={false} hint="Tối đa 5.000 ký tự"
          error={errorOf("description")}>
          {a11y => <textarea {...a11y} rows={4} maxLength={5000} value={form.description}
            onChange={e => onChange("description", e.target.value)} />}
        </FieldShell>
      </div>
    </div>
  );
}

interface ChoiceFieldProps {
  fieldKey: string;
  label: string;
  value: string;
  choices: Lookup[];
  /** Text of the "nothing chosen" option, if the select has one. */
  emptyLabel?: string;
  /** "Chưa xếp hạng" is a real answer for stars, so that select is not required. */
  optional?: boolean;
  hint?: string;
  error?: string;
  onChange: (value: string) => void;
}

function ChoiceField(props: ChoiceFieldProps) {
  const { fieldKey, label, value, choices, emptyLabel, optional = false, hint, error, onChange } = props;
  return (
    <FieldShell fieldKey={fieldKey} label={label} required={!optional} hint={hint} error={error}>
      {a11y => (
        <select {...a11y} value={value} onChange={event => onChange(event.target.value)}>
          {emptyLabel !== undefined && <option value="">{emptyLabel}</option>}
          {choices.map(choice => <option key={choice.id} value={choice.id}>{choice.name}</option>)}
        </select>
      )}
    </FieldShell>
  );
}
