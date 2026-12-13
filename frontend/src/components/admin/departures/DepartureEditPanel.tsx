"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { SectionMessage } from "@/components/admin/tours/SectionMessage";
import { FieldShell } from "@/components/services/ServiceFields";
import { useSectionSave } from "@/hooks/useSectionSave";
import { termsFormFrom, toUpdateTerms } from "@/lib/admin/departures";
import type { TermsForm } from "@/lib/admin/forms";
import { formatDate } from "@/lib/format";
import { updateDeparture } from "@/services/admin-catalog";
import type { AdminLookups } from "@/types/admin";
import type { AdminDeparture, DepartureMeeting } from "@/types/admin-catalog";
import { DepartureTermsFields } from "./DepartureTermsFields";

interface EditPanelProps {
  departure: AdminDeparture;
  lookups: AdminLookups;
  onSaved: (departure: AdminDeparture) => void;
  onClose: () => void;
}

/** Edits seats and prices of one departure; seats can never drop below what is already booked (server: 409). */
export function DepartureEditPanel({ departure, lookups, onSaved, onClose }: EditPanelProps) {
  const [form, setForm] = useState<TermsForm>(() => termsFormFrom(departure));
  const [meeting, setMeeting] = useState({ point: departure.meetingPoint ?? "", time: departure.meetingTime ?? "" });
  const { busy, fieldErrors, message, save } = useSectionSave();
  const heading = useRef<HTMLHeadingElement>(null);
  // Opening the panel from a table row moves focus here, so keyboard users land on the form they asked for.
  useEffect(() => heading.current?.focus(), []);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const plan: DepartureMeeting = { meetingPoint: meeting.point.trim() || null, meetingTime: meeting.time || null };
    const next = await save(() => updateDeparture(departure.id, { ...toUpdateTerms(form), ...plan }),
      "Đã lưu lịch khởi hành.");
    if (next) onSaved(next);
  }

  return (
    <form className="adm-panel" noValidate aria-busy={busy} aria-labelledby="departure-edit-title"
      onSubmit={event => void submit(event)}>
      <h2 id="departure-edit-title" ref={heading} tabIndex={-1}>
        Sửa lịch {formatDate(departure.departureDate)} · {departure.tourCode}
      </h2>
      <p className="adm-note">Khởi hành từ {departure.departureFrom}; đã đặt {departure.reservedSeats} chỗ.</p>
      <DepartureTermsFields idPrefix="edit-dep" form={form} lookups={lookups} withLocation={false}
        errorOf={key => fieldErrors[key]?.[0]}
        onChange={(key, value) => setForm(current => ({ ...current, [key]: value }))} />
      <MeetingFields point={meeting.point} time={meeting.time} errorOf={key => fieldErrors[key]?.[0]}
        onChange={patch => setMeeting(current => ({ ...current, ...patch }))} />
      <div className="adm-actions">
        <button type="submit" className="btn btn-primary btn-small" disabled={busy}>
          {busy ? "Đang lưu…" : "Lưu"}
        </button>
        <button type="button" className="btn btn-ghost btn-small" onClick={onClose}>Đóng</button>
      </div>
      <SectionMessage message={message} />
    </form>
  );
}

interface MeetingFieldsProps {
  point: string;
  time: string;
  errorOf: (key: string) => string | undefined;
  onChange: (patch: { point?: string; time?: string }) => void;
}

/** Shown in the reminder email two days before departure; left empty, it says staff will call. */
function MeetingFields({ point, time, errorOf, onChange }: MeetingFieldsProps) {
  return <div className="sh-form-grid">
    <FieldShell fieldKey="edit-dep-meetingPoint" label="Điểm tập trung" required={false}
      hint="In trong email nhắc trước khởi hành; để trống thì email ghi nhân viên sẽ liên hệ báo điểm đón."
      error={errorOf("meetingPoint")}>
      {a11y => <input {...a11y} maxLength={255} value={point} onChange={e => onChange({ point: e.target.value })} />}
    </FieldShell>
    <FieldShell fieldKey="edit-dep-meetingTime" label="Giờ tập trung" required={false} error={errorOf("meetingTime")}>
      {a11y => <input {...a11y} type="time" value={time} onChange={e => onChange({ time: e.target.value })} />}
    </FieldShell>
  </div>;
}
