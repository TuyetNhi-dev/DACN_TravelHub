"use client";

import { useState } from "react";
import { EMPTY_INVOICE_FORM, invoiceIssue, toInvoiceInput, type InvoiceForm } from "@/lib/booking/invoice";

/** The "Xuất hóa đơn công ty" fields of a booking form: values, what to send, and the problem to show. */
export function useInvoiceForm(initial: InvoiceForm = EMPTY_INVOICE_FORM) {
  const [form, setForm] = useState(initial);
  return { form, setForm, input: toInvoiceInput(form), issue: invoiceIssue(form) };
}

export type InvoiceFormState = ReturnType<typeof useInvoiceForm>;
