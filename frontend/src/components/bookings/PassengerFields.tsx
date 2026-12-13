"use client";

import { INFANT_MAX_AGE_YEARS, MAX_PASSENGER_NOTE_LENGTH, PASSENGER_LABELS } from "@/lib/booking/rules";
import { vietnamToday } from "@/lib/format";
import type { PassengerInput, PassengerType } from "@/types/booking";

interface PassengerFieldsProps {
  passengers: PassengerInput[];
  onChange: (passengers: PassengerInput[]) => void;
  idPrefix: string;
  /** Flights let each traveller be adult or child; tours fix the mix through the counters instead. */
  typeEditable?: boolean;
  /** Tours only: a special-need note per traveller for the tour staff (diet, allergy, health). */
  withNote?: boolean;
}

// Only tours take infants, and tours never show this selector.
const EDITABLE_TYPES: PassengerType[] = ["adult", "child"];

export function PassengerFields({
  passengers, onChange, idPrefix, typeEditable = false, withNote = false,
}: PassengerFieldsProps) {
  function update(index: number, patch: Partial<PassengerInput>) {
    onChange(passengers.map((passenger, i) => (i === index ? { ...passenger, ...patch } : passenger)));
  }

  return (
    <div className="sh-passengers">
      {passengers.map((passenger, index) => {
        const id = `${idPrefix}-${index}`;
        return (
          <div className="sh-passenger" key={id}>
            <PassengerTypeField id={`${id}-type`} index={index} type={passenger.passengerType}
              editable={typeEditable} onChange={passengerType => update(index, { passengerType })} />
            <label className="sh-field" htmlFor={`${id}-name`}>
              Họ và tên (như trên giấy tờ)
              <input
                id={`${id}-name`}
                value={passenger.fullName}
                onChange={event => update(index, { fullName: event.target.value })}
                autoComplete="off"
                required
                minLength={2}
                maxLength={160}
              />
            </label>
            <BirthDateField id={`${id}-birth`} infant={passenger.passengerType === "infant"}
              value={passenger.birthDate} onChange={birthDate => update(index, { birthDate })} />
            {withNote && <NoteField id={`${id}-note`} value={passenger.note ?? ""}
              onChange={note => update(index, { note })} />}
          </div>
        );
      })}
    </div>
  );
}

interface PassengerTypeFieldProps {
  id: string;
  index: number;
  type: PassengerType;
  editable: boolean;
  onChange: (type: PassengerType) => void;
}

function PassengerTypeField({ id, index, type, editable, onChange }: PassengerTypeFieldProps) {
  if (!editable) return <span className="sh-passenger-type">{index + 1}. {PASSENGER_LABELS[type]}</span>;
  return (
    <label className="sh-field" htmlFor={id}>
      Khách {index + 1}
      <select id={id} value={type} onChange={event => onChange(event.target.value as PassengerType)}>
        {EDITABLE_TYPES.map(value => <option key={value} value={value}>{PASSENGER_LABELS[value]}</option>)}
      </select>
    </label>
  );
}

interface BirthDateFieldProps {
  id: string;
  /** Infants must give a birth date: the server checks they are under 2 on the departure date. */
  infant: boolean;
  value: string | null;
  onChange: (birthDate: string | null) => void;
}

function BirthDateField({ id, infant, value, onChange }: BirthDateFieldProps) {
  return (
    <label className="sh-field" htmlFor={id}>
      Ngày sinh
      <small>{infant ? ` (bắt buộc, dưới ${INFANT_MAX_AGE_YEARS} tuổi vào ngày đi)` : " (không bắt buộc)"}</small>
      <input id={id} type="date" max={vietnamToday()} value={value ?? ""} required={infant}
        onChange={event => onChange(event.target.value || null)} />
    </label>
  );
}

interface NoteFieldProps {
  id: string;
  value: string;
  onChange: (note: string) => void;
}

/** Optional; who sees it and why is said right under the box, as the privacy policy promises. */
function NoteField({ id, value, onChange }: NoteFieldProps) {
  return (
    <label className="sh-field sh-passenger-note" htmlFor={id}>
      Ghi chú (ăn chay, dị ứng, sức khỏe…)
      <input id={id} value={value} maxLength={MAX_PASSENGER_NOTE_LENGTH} autoComplete="off"
        placeholder="Ví dụ: ăn chay, dị ứng hải sản…" aria-describedby={`${id}-hint`}
        onChange={event => onChange(event.target.value)} />
      <small id={`${id}-hint`}>
        Tùy chọn. Chỉ nhân viên phụ trách chuyến đi xem được, dùng để chuẩn bị bữa ăn và hỗ trợ bạn trong chuyến đi.
        {value.length > 0 && ` (${value.length}/${MAX_PASSENGER_NOTE_LENGTH})`}
      </small>
    </label>
  );
}
