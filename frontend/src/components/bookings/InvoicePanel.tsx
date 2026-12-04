"use client";

import { useState, type FormEvent } from "react";
import { useInvoiceForm } from "@/hooks/useInvoiceForm";
import { useSectionSave } from "@/hooks/useSectionSave";
import { invoiceFormFrom } from "@/lib/booking/invoice";
import { formatDateTime } from "@/lib/format";
import { updateBookingInvoice } from "@/services/bookings";
import type { BookingDetail, BookingInvoice } from "@/types/booking";
import { SectionMessage } from "../admin/tours/SectionMessage";
import { InvoiceFields } from "./InvoiceFields";

/** The customer's company VAT invoice on an order: editable until staff record the issued invoice. */
interface InvoicePanelProps {
  booking: BookingDetail;
  onChanged: (booking: BookingDetail) => void;
}

export function InvoicePanel({ booking, onChanged }: InvoicePanelProps) {
  const issued = booking.invoice?.issuedAt ? booking.invoice : null;
  return (
    <section className="sh-panel" aria-labelledby="invoice-title">
      <h2 id="invoice-title">Hóa đơn VAT</h2>
      {issued ? <IssuedInvoice invoice={issued} />
        : <InvoiceEditor key={JSON.stringify(booking.invoice)} booking={booking} onChanged={onChanged} />}
    </section>
  );
}

function IssuedInvoice({ invoice }: { invoice: BookingInvoice }) {
  return (
    <dl className="admin-dl">
      <dt>Đơn vị</dt><dd>{invoice.companyName}</dd>
      <dt>Mã số thuế</dt><dd>{invoice.taxCode}</dd>
      <dt>Số hóa đơn</dt><dd>{invoice.invoiceNumber}</dd>
      <dt>Ngày xuất</dt><dd>{invoice.issuedAt ? formatDateTime(invoice.issuedAt) : ""}</dd>
      <dt>Gửi tới</dt><dd>{invoice.email}</dd>
    </dl>
  );
}

function InvoiceEditor({ booking, onChanged }: InvoicePanelProps) {
  const invoice = useInvoiceForm(invoiceFormFrom(booking.invoice));
  const [touched, setTouched] = useState(false);
  const { busy, fieldErrors, message, save } = useSectionSave();

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setTouched(true);
    if (invoice.issue) return;
    const next = await save(() => updateBookingInvoice(booking.id, invoice.input),
      invoice.input ? "Đã lưu thông tin xuất hóa đơn." : "Đã bỏ yêu cầu xuất hóa đơn.");
    if (next) onChanged(next);
  }

  return (
    <form className="adm-fieldset" noValidate aria-busy={busy} onSubmit={event => void submit(event)}>
      <p className="adm-note">SàiHành xuất hóa đơn điện tử sau khi đơn được thanh toán và gửi tới email bên dưới.</p>
      <InvoiceFields form={invoice.form} onChange={invoice.setForm} idPrefix="order"
        errorOf={key => fieldErrors[key]?.[0]} />
      {touched && invoice.issue && <p className="sh-error" role="alert">{invoice.issue}</p>}
      <div className="sh-state-actions">
        <button type="submit" className="btn btn-outline" disabled={busy}>{busy ? "Đang lưu…" : "Lưu"}</button>
      </div>
      <SectionMessage message={message} />
    </form>
  );
}
