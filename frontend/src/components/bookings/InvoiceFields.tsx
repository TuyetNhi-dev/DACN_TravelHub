"use client";

import { FieldShell } from "@/components/services/ServiceFields";
import type { InvoiceForm } from "@/lib/booking/invoice";

interface InvoiceFieldsProps {
  form: InvoiceForm;
  onChange: (form: InvoiceForm) => void;
  /** Keeps ids unique when the fields appear on several forms of a page. */
  idPrefix: string;
  errorOf?: (key: string) => string | undefined;
  /** Booking forms: a card of its own, like the contact card above it. */
  framed?: boolean;
}

const FIELDS: { key: Exclude<keyof InvoiceForm, "wanted">; label: string; hint?: string; type?: string }[] = [
  { key: "companyName", label: "Tên đơn vị" },
  { key: "taxCode", label: "Mã số thuế", hint: "10 chữ số, hoặc 10 chữ số kèm -XXX cho đơn vị phụ thuộc" },
  { key: "address", label: "Địa chỉ" },
  { key: "email", label: "Email nhận hóa đơn", type: "email" },
];

/** Company VAT invoice: optional, all four fields once ticked. Details stay editable until the invoice is issued. */
export function InvoiceFields({ form, onChange, idPrefix, errorOf, framed = false }: InvoiceFieldsProps) {
  const fields = (
    <fieldset className="adm-fieldset">
      <label className="sh-check">
        <input name="invoiceWanted" type="checkbox" checked={form.wanted}
          onChange={event => onChange({ ...form, wanted: event.target.checked })} />
        Xuất hóa đơn VAT cho công ty
      </label>
      {form.wanted && (
        <div className="svc-grid">
          {FIELDS.map(field => (
            <FieldShell key={field.key} fieldKey={`${idPrefix}-invoice-${field.key}`} label={field.label} required
              hint={field.hint} error={errorOf?.(`invoice.${field.key}`)}>
              {a11y => <input {...a11y} type={field.type ?? "text"} value={form[field.key]}
                onChange={event => onChange({ ...form, [field.key]: event.target.value })} />}
            </FieldShell>
          ))}
        </div>
      )}
    </fieldset>
  );
  return framed ? <section className="sh-panel" aria-label="Hóa đơn VAT">{fields}</section> : fields;
}
