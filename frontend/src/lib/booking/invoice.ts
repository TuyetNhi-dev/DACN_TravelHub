/** Pure rules of the company VAT invoice fields; BookingInvoiceRules on the server checks them again. */
import type { BookingInvoice, BookingInvoiceInput } from "@/types/booking";

/** 10 digits, or 10 digits + "-" + 3 digits for a dependent unit (same pattern as the server). */
const TAX_CODE = /^\d{10}(-\d{3})?$/;
const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

export interface InvoiceForm extends BookingInvoiceInput {
  /** "Xuất hóa đơn công ty" ticked. */
  wanted: boolean;
}

export const EMPTY_INVOICE_FORM: InvoiceForm = { wanted: false, companyName: "", taxCode: "", address: "", email: "" };

export function invoiceFormFrom(invoice: BookingInvoice | null): InvoiceForm {
  return invoice
    ? { wanted: true, companyName: invoice.companyName, taxCode: invoice.taxCode, address: invoice.address,
      email: invoice.email }
    : EMPTY_INVOICE_FORM;
}

/** Null when no invoice is wanted; trimmed details otherwise. */
export function toInvoiceInput(form: InvoiceForm): BookingInvoiceInput | null {
  if (!form.wanted) return null;
  return { companyName: form.companyName.trim(), taxCode: form.taxCode.trim(), address: form.address.trim(),
    email: form.email.trim().toLowerCase() };
}

/** First problem to show before sending, or null. */
export function invoiceIssue(form: InvoiceForm): string | null {
  const input = toInvoiceInput(form);
  if (!input) return null;
  if (!input.companyName || !input.address) return "Nhập tên đơn vị và địa chỉ xuất hóa đơn.";
  if (!TAX_CODE.test(input.taxCode)) return "Mã số thuế gồm 10 chữ số, hoặc 10 chữ số kèm -XXX.";
  return EMAIL.test(input.email) ? null : "Email nhận hóa đơn không hợp lệ.";
}
