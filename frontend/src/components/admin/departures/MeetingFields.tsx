import { FieldShell } from "@/components/services/ServiceFields";
import type { DepartureMeeting } from "@/types/admin-catalog";

/** What the two inputs hold: text as typed and "HH:mm" (or ""). */
export interface MeetingForm {
  point: string;
  time: string;
}

export const EMPTY_MEETING: MeetingForm = { point: "", time: "" };

/** Empty inputs are sent as null, which the server stores as "no meeting point / time". */
export function meetingInput(form: MeetingForm): DepartureMeeting {
  return { meetingPoint: form.point.trim() || null, meetingTime: form.time || null };
}

interface MeetingFieldsProps {
  idPrefix: string;
  meeting: MeetingForm;
  errorOf: (key: string) => string | undefined;
  onChange: (patch: Partial<MeetingForm>) => void;
}

/** Shown in the reminder email two days before departure; left empty, it says staff will call. */
export function MeetingFields({ idPrefix, meeting, errorOf, onChange }: MeetingFieldsProps) {
  return <div className="sh-form-grid">
    <FieldShell fieldKey={`${idPrefix}-meetingPoint`} label="Điểm tập trung" required={false}
      hint="In trong email nhắc trước khởi hành; để trống thì email ghi nhân viên sẽ liên hệ báo điểm đón."
      error={errorOf("meetingPoint")}>
      {a11y => <input {...a11y} maxLength={255} value={meeting.point}
        onChange={e => onChange({ point: e.target.value })} />}
    </FieldShell>
    <FieldShell fieldKey={`${idPrefix}-meetingTime`} label="Giờ tập trung" required={false}
      error={errorOf("meetingTime")}>
      {a11y => <input {...a11y} type="time" value={meeting.time} onChange={e => onChange({ time: e.target.value })} />}
    </FieldShell>
  </div>;
}
