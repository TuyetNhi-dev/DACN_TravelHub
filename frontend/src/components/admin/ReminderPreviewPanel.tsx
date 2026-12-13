"use client";

import { useSectionSave } from "@/hooks/useSectionSave";
import { sendReminderPreview } from "@/services/admin";
import type { BookingDetail } from "@/types/booking";
import { useAdmin } from "./shell/AdminProvider";
import { SectionMessage } from "./tours/SectionMessage";

const ADMIN_ROLE = "ADMIN";

/**
 * "Gửi nhắc thử": admins check the departure reminder of a tour order by sending it to their own inbox. The
 * customer gets nothing and the real reminder (two days before departure) still goes out; the send is audited.
 */
export function ReminderPreviewPanel({ booking }: { booking: BookingDetail }) {
  const { context } = useAdmin();
  const { busy, message, save } = useSectionSave();
  if (context.role !== ADMIN_ROLE || booking.serviceType !== "tour") return null;
  return (
    <section className="adm-panel" aria-labelledby="reminder-preview-title">
      <h2 id="reminder-preview-title">Email nhắc trước khởi hành</h2>
      <p className="adm-note">
        Hệ thống tự gửi cho khách một lần, trước ngày đi 2 ngày. Gửi thử chỉ tới email của bạn, không gửi khách và
        không đánh dấu đã nhắc.
      </p>
      <button type="button" className="btn btn-outline btn-small" disabled={busy}
        onClick={() => void save(() => sendReminderPreview(booking.id), to => `Đã gửi email thử tới ${to}.`)}>
        {busy ? "Đang gửi…" : "Gửi nhắc thử"}
      </button>
      <SectionMessage message={message} />
    </section>
  );
}
