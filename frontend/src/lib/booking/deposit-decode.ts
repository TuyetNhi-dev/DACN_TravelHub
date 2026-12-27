/** Decoders of the deposit fields (migration 032); an older API without them reads as paid in full. */
import { invalid, isRecord, isoDate, num, optNum, optStr, str, type Row } from "@/lib/decode";
import type { BookingPayment, DepositOffer, PaymentPlan, PaymentPurpose, PaymentRecord } from "@/types/booking";

const R = "thanh toán";
const PLANS: readonly string[] = ["full", "deposit"];
const PURPOSES: readonly string[] = ["full", "deposit", "balance"];

function oneOf<T extends string>(row: Row, key: string, allowed: readonly string[]): T {
  const value = str(row, key, R);
  return allowed.includes(value) ? (value as T) : invalid(R);
}

export function decodePayment(value: unknown): BookingPayment | null {
  if (value === null || value === undefined) return null;
  if (!isRecord(value)) return invalid(R);
  return {
    plan: oneOf<PaymentPlan>(value, "plan", PLANS), depositAmount: optNum(value, "depositAmount", R),
    amountPaid: num(value, "amountPaid", R), balanceDue: num(value, "balanceDue", R),
    balanceDueAt: optStr(value, "balanceDueAt", R), orderValue: optNum(value, "orderValue", R),
  };
}

export function decodePaymentRecord(row: Row): PaymentRecord {
  return {
    id: str(row, "id", R), provider: str(row, "provider", R), purpose: oneOf<PaymentPurpose>(row, "purpose", PURPOSES),
    amount: num(row, "amount", R), status: str(row, "status", R), paidAt: optStr(row, "paidAt", R),
    createdAt: str(row, "createdAt", R),
  };
}

export function decodeOffer(value: unknown): DepositOffer | null {
  if (value === null || value === undefined) return null;
  if (!isRecord(value)) return invalid(R);
  return { amount: num(value, "amount", R), balance: num(value, "balance", R),
    balanceDueDate: isoDate(value, "balanceDueDate", R) };
}

/** The deposit fields of an order detail; absent from an older API (nothing owed, no payment history). */
export function decodeDepositDetail(row: Row): { canPayBalance: boolean; amountDueNow: number | null;
  payments: PaymentRecord[] } {
  return {
    canPayBalance: row.canPayBalance === true, amountDueNow: optNum(row, "amountDueNow", R),
    payments: Array.isArray(row.payments) ? row.payments.filter(isRecord).map(decodePaymentRecord) : [],
  };
}
