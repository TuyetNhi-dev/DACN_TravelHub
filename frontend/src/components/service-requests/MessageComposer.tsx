"use client";

import { useId, useState, type FormEvent, type ReactNode } from "react";
import { MAX_MESSAGE_LENGTH, messageError } from "@/lib/service-request-messages";

interface MessageComposerProps {
  label: string;
  submitLabel: string;
  value: string;
  onChange: (value: string) => void;
  /** Resolves true when the message was saved (the box is then cleared by the caller). */
  onSubmit: (message: string) => Promise<boolean>;
  busy: boolean;
  hint: string;
  /** Buttons next to "Gửi" (staff: "Soạn nháp bằng AI"). */
  extra?: ReactNode;
}

const ROWS = 5;

export function MessageComposer({ label, submitLabel, value, onChange, onSubmit, busy, hint, extra }:
  MessageComposerProps) {
  const [touched, setTouched] = useState(false);
  const boxId = useId();
  const error = touched ? messageError(value) : null;

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setTouched(true);
    if (messageError(value)) return;
    if (await onSubmit(value.trim())) setTouched(false);
  }

  return (
    <form className="admin-note-form" onSubmit={event => void submit(event)} noValidate>
      <label className="sh-field" htmlFor={boxId}>{label}</label>
      <textarea id={boxId} value={value} rows={ROWS} maxLength={MAX_MESSAGE_LENGTH}
        onChange={event => onChange(event.target.value)} aria-invalid={error !== null}
        aria-describedby={`${boxId}-help`} />
      <small id={`${boxId}-help`} className={error ? "admin-error-text" : "admin-muted"}>
        {error ?? `${hint} (${value.trim().length}/${MAX_MESSAGE_LENGTH} ký tự)`}
      </small>
      <div className="admin-inline">
        <button type="submit" className="btn btn-primary" disabled={busy}>
          {busy ? "Đang gửi…" : submitLabel}
        </button>
        {extra}
      </div>
    </form>
  );
}
