"use client";

import { useState, type FormEvent } from "react";
import { useSectionSave } from "@/hooks/useSectionSave";
import { formatDateTime } from "@/lib/format";
import { markInvoiceIssued } from "@/services/admin";
import type { BookingDetail } from "@/types/booking";
import { SectionMessage } from "./tours/SectionMessage";

const PAID = ["confirmed", "completed"];

/**
 * The company invoice the customer asked for. Staff issue it on the external e-invoice software, then record its
 * number here (paid orders only); after that the customer can no longer change the details.
 */
export function AdminInvoicePanel({ booking, onChanged }: {
  booking: BookingDetail; onChanged: (booking: BookingDetail) => void;
}) {
  const invoice = booking.invoice;
  if (!invoice) return null;
  return (
    <section className="adm-panel" aria-labelledby="admin-invoice-title">
      <h2 id="admin-invoice-title">Hóa đơn VAT</h2>
      <dl className="admin-dl">
        <dt>Đơn vị</dt><dd>{invoice.companyName}</dd>
        <dt>Mã số thuế</dt><dd>{invoice.taxCode}</dd>
        <dt>Địa chỉ</dt><dd>{invoice.address}</dd>
        <dt>Email nhận</dt><dd><a href={`mailto:${invoice.email}`}>{invoice.email}</a></dd>
        {invoice.issuedAt && <><dt>Số hóa đơn</dt><dd>{invoice.invoiceNumber}</dd>
          <dt>Ngày xuất</dt><dd>{formatDateTime(invoice.issuedAt)}</dd></>}
      </dl>
      {!invoice.issuedAt && (PAID.includes(booking.itemStatus)
        ? <IssueForm bookingId={booking.id} onChanged={onChanged} />
        : <p className="adm-note">Xuất hóa đơn sau khi khách thanh toán.</p>)}
    </section>
  );
}

function IssueForm({ bookingId, onChanged }: { bookingId: string; onChanged: (booking: BookingDetail) => void }) {
  const [number, setNumber] = useState("");
  const { busy, fieldErrors, message, save } = useSectionSave();

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const next = await save(() => markInvoiceIssued(bookingId, number), "Đã ghi số hóa đơn.");
    if (next) onChanged(next);
  }

  return (
    <form className="sh-toolbar" noValidate aria-busy={busy} onSubmit={event => void submit(event)}>
      <label className="sh-field">Số hóa đơn đã xuất
        <input value={number} maxLength={50} onChange={event => setNumber(event.target.value)}
          aria-invalid={!!fieldErrors.invoiceNumber} />
      </label>
      <button type="submit" className="btn btn-primary" disabled={busy || !number.trim()}>
        {busy ? "Đang lưu…" : "Đánh dấu đã xuất"}
      </button>
      {fieldErrors.invoiceNumber && <p className="sh-error">{fieldErrors.invoiceNumber[0]}</p>}
      <SectionMessage message={message} />
    </form>
  );
}
