"use client";

import { formatCurrency, formatDate } from "@/lib/format";
import { departureRunText, lastBookingText, seatLabel } from "@/lib/tours/display";
import type { TourDeparture, TravelerCounts } from "@/types/tour";

interface TourChoiceFieldsProps {
  departures: TourDeparture[];
  departure: TourDeparture;
  counts: TravelerCounts;
  /** Seat-taking travellers (adults + children) this departure can still take in one order. */
  maxTravelers: number;
  onDepartureChange: (departureId: string) => void;
  onCountsChange: (counts: TravelerCounts) => void;
}

/** Departure and head count: everything a cart line needs, shared by guests and signed-in customers. */
export function TourChoiceFields(props: TourChoiceFieldsProps) {
  const { departures, departure, counts, maxTravelers, onDepartureChange, onCountsChange } = props;
  const { adultCount, childCount, infantCount } = counts;
  return (
    <>
      <label className="sh-field">
        Ngày khởi hành
        <select name="departureId" value={departure.id} onChange={event => onDepartureChange(event.target.value)}>
          {departures.map(item => (
            <option key={item.id} value={item.id}>
              {formatDate(item.departureDate)} · {item.departureFrom} · {seatLabel(item)}
            </option>
          ))}
        </select>
      </label>
      <div className="sh-form-grid">
        <CountField name="adultCount" label="Người lớn" min={1} max={maxTravelers - childCount} value={adultCount}
          onChange={value => onCountsChange({ ...counts, adultCount: value })} />
        <CountField name="childCount" label="Trẻ em" min={0} max={maxTravelers - adultCount} value={childCount}
          onChange={value => onCountsChange({ ...counts, childCount: value })} />
        <CountField name="infantCount" label="Em bé (dưới 2 tuổi)" min={0} max={adultCount} value={infantCount}
          onChange={value => onCountsChange({ ...counts, infantCount: value })} />
      </div>
      {infantCount > 0 && (departure.infantPrice === null ? (
        <p className="sh-error" role="alert">Lịch này chưa nhận em bé. Vui lòng chọn ngày khác hoặc bỏ em bé.</p>
      ) : (
        <p className="sh-hint">
          Em bé dưới 2 tuổi ngồi cùng người lớn, không chiếm chỗ; tối đa 1 bé mỗi người lớn, giá{" "}
          {formatCurrency(departure.infantPrice)}.
        </p>
      ))}
      <DepartureNotes departure={departure} />
    </>
  );
}

/** Refund terms, whether the trip is sure to run, and the last day to book the chosen departure. */
function DepartureNotes({ departure }: { departure: TourDeparture }) {
  const notes = [
    departure.isNonRefundable ? "Lịch giá ưu đãi: vẫn hủy được nhưng không được hoàn tiền." : null,
    departureRunText(departure), lastBookingText(departure),
  ].filter((note): note is string => note !== null);
  return notes.map(note => <p key={note} className="sh-hint" role="note">{note}</p>);
}

interface CountFieldProps {
  name: string;
  label: string;
  min: number;
  max: number;
  value: number;
  onChange: (value: number) => void;
}

/** A number of travellers as a select (no free typing): also used by the home budget planner. */
export function CountField({ name, label, min, max, value, onChange }: CountFieldProps) {
  // Keep the current value selectable even when a newly chosen departure has fewer seats; submit re-checks.
  const upper = Math.max(max, value);
  const options = Array.from({ length: Math.max(0, upper - min + 1) }, (_, index) => min + index);
  return (
    <label className="sh-field">
      {label}
      <select name={name} value={value} onChange={event => onChange(Number(event.target.value))}>
        {options.map(option => <option key={option} value={option}>{option}</option>)}
      </select>
    </label>
  );
}
