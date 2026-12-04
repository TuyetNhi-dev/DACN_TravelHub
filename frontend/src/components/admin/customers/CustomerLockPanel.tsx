"use client";

import { useState, type FormEvent } from "react";
import { FieldShell } from "@/components/services/ServiceFields";
import { useSectionSave } from "@/hooks/useSectionSave";
import { lockAction, lockReasonProblem, MAX_LOCK_REASON, MIN_LOCK_REASON } from "@/lib/admin/customers";
import { setCustomerLocked } from "@/services/admin-customers";
import type { AdminCustomerDetail } from "@/types/admin-customer";
import { SectionMessage } from "../tours/SectionMessage";

const COPY = {
  lock: {
    title: "Khóa tài khoản", button: "Khóa tài khoản", done: "Đã khóa tài khoản.",
    note: "Khách sẽ bị đăng xuất và không đăng nhập được nữa. Đơn đang có không bị hủy.",
  },
  unlock: {
    title: "Mở khóa tài khoản", button: "Mở khóa", done: "Đã mở khóa tài khoản.",
    note: "Khách đăng nhập lại được ngay sau khi mở khóa.",
  },
} as const;

interface CustomerLockPanelProps {
  customer: AdminCustomerDetail;
  onChanged: (customer: AdminCustomerDetail) => void;
}

/** Admins only (the API refuses others). Locking ends every session at its next request; orders stay as they are. */
export function CustomerLockPanel({ customer, onChanged }: CustomerLockPanelProps) {
  const action = lockAction(customer.status);
  const [reason, setReason] = useState("");
  const [touched, setTouched] = useState(false);
  const { busy, fieldErrors, message, save } = useSectionSave();
  if (action === null) {
    return <p className="adm-note">Tài khoản chưa xác minh email nên chưa có gì để khóa hoặc mở.</p>;
  }
  const locking = action === "lock";
  const copy = COPY[action];
  const problem = lockReasonProblem(reason, locking);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setTouched(true);
    if (problem) return;
    const next = await save(() => setCustomerLocked(customer.id, locking, reason), copy.done);
    if (next) onChanged(next);
  }

  return (
    <form className="adm-panel" noValidate aria-busy={busy} aria-labelledby="customer-lock-title"
      onSubmit={event => void submit(event)}>
      <h2 id="customer-lock-title">{copy.title}</h2>
      <p className="adm-note">{copy.note}</p>
      <FieldShell fieldKey="lock-reason" label="Lý do" required={locking}
        hint={`${MIN_LOCK_REASON}–${MAX_LOCK_REASON} ký tự, ghi vào nhật ký thao tác`}
        error={fieldErrors.reason?.[0] ?? (touched ? problem ?? undefined : undefined)}>
        {a11y => <textarea {...a11y} rows={3} maxLength={MAX_LOCK_REASON} value={reason}
          onChange={event => setReason(event.target.value)} />}
      </FieldShell>
      <div className="adm-actions">
        <button type="submit" className={locking ? "btn btn-outline adm-action-danger" : "btn btn-primary"}
          disabled={busy}>
          {busy ? "Đang lưu…" : copy.button}
        </button>
      </div>
      <SectionMessage message={message} />
    </form>
  );
}
