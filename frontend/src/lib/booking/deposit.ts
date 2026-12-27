/** "Đặt cọc" on the customer and admin pages. Pure; tested in tests/deposit.test.cjs. */
import { formatCurrency, formatDate, vietnamDay } from "@/lib/format";
import type { BookingPayment, DepositOffer, PaymentPlan, PaymentPurpose } from "@/types/booking";

export const DEPOSIT_RULE = "Quá hạn chưa thanh toán, đơn sẽ tự hủy theo chính sách hủy.";
const DAY_MS = 86_400_000;

export const PURPOSE_LABELS: Record<PaymentPurpose, string> = {
  full: "Thanh toán toàn bộ", deposit: "Tiền cọc", balance: "Phần còn lại",
};

/** Admin order list filters (AdminBookingQuery.balance). */
export const BALANCE_FILTERS = [
  { value: "due_soon", label: "Sắp đến hạn trả (≤ 3 ngày)" },
  { value: "overdue", label: "Quá hạn trả" },
] as const;

export interface PaymentChoice {
  value: PaymentPlan;
  label: string;
  amount: number;
  /** For the deposit: the rest and its last day. */
  balance?: number;
  dueDate?: string;
}

/** "Trả hết" always; "Đặt cọc 50%" only when the server offers it for this order. */
export function paymentChoices(total: number, offer: DepositOffer | null): PaymentChoice[] {
  const full: PaymentChoice = { value: "full", label: "Trả hết", amount: total };
  if (!offer) return [full];
  return [full, { value: "deposit", label: "Đặt cọc 50%", amount: offer.amount, balance: offer.balance,
    dueDate: offer.balanceDueDate }];
}

export function isOwing(payment: BookingPayment | null): payment is BookingPayment {
  return (payment?.balanceDue ?? 0) > 0;
}

/** balance_due_at is 00:00 Vietnam time the day after the due day: show that due day. */
export function balanceDueLabel(balanceDueAt: string | null): string {
  if (!balanceDueAt) return "";
  return dueDayLabel(vietnamDay(new Date(Date.parse(balanceDueAt) - DAY_MS)));
}

export function dueDayLabel(isoDay: string): string {
  return `hết ngày ${formatDate(isoDay)}`;
}

/** "Đã thu / Còn nợ" column of the admin order list. */
export function collectedOwedText(payment: BookingPayment | null): string {
  if (!payment) return "";
  const collected = `Đã thu ${formatCurrency(payment.amountPaid)}`;
  return payment.balanceDue > 0 ? `${collected} · Còn nợ ${formatCurrency(payment.balanceDue)}` : collected;
}
