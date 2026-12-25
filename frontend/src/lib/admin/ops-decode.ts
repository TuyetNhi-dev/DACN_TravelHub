/** Runtime decoders for order follow-up and audit actors (see lib/decode.ts for why every response is checked). */
import { bool, invalid, list, num, optStr, str, type Row } from "@/lib/decode";
import type { AuditActor, BookingActivity, RefundQueueItem, RefundStatus } from "@/types/admin-ops";
import type { ServiceType } from "@/types/booking";

const R = "quản trị";

export function decodeBookingActivity(row: Row): BookingActivity {
  return {
    payments: list(row.payments, p => ({
      id: str(p, "id", R), provider: str(p, "provider", R), amount: num(p, "amount", R), status: str(p, "status", R),
      paidAt: optStr(p, "paidAt", R), createdAt: str(p, "createdAt", R),
    }), R),
    history: list(row.history, h => ({
      at: str(h, "at", R), actorName: str(h, "actorName", R), action: str(h, "action", R),
      summary: str(h, "summary", R),
    }), R),
    notes: list(row.notes, n => ({
      id: str(n, "id", R), authorName: str(n, "authorName", R), text: str(n, "text", R),
      createdAt: str(n, "createdAt", R),
    }), R),
    refunds: list(row.refunds, r => ({
      id: str(r, "id", R), amount: num(r, "amount", R), status: str(r, "status", R),
      reason: optStr(r, "reason", R), createdAt: str(r, "createdAt", R),
      providerRefundId: optStr(r, "providerRefundId", R), ...refundControl(r),
      canRetry: r.canRetry === true,
    }), R),
  };
}

/** Migration 028 fields; absent (older API) reads as "no staff recorded". */
const refundControl = (r: Row) => ({
  createdByName: optStr(r, "createdByName", R), resolvedByName: optStr(r, "resolvedByName", R),
  retryOfId: optStr(r, "retryOfId", R), needsSecondApprover: r.needsSecondApprover === true,
});

export const decodeAuditActor = (row: Row): AuditActor => ({
  id: str(row, "id", R), fullName: str(row, "fullName", R),
});

const REFUND_STATUSES: readonly RefundStatus[] = ["pending", "succeeded", "failed"];
const SERVICE_TYPES: readonly ServiceType[] = ["tour", "hotel", "flight"];

/** Unknown codes would break the badge and label lookups, so they fail like any contract drift. */
function oneOf<T extends string>(row: Row, key: string, allowed: readonly T[]): T {
  const value = str(row, key, R);
  return (allowed as readonly string[]).includes(value) ? value as T : invalid(R);
}

export const decodeRefundQueueItem = (r: Row): RefundQueueItem => ({
  id: str(r, "id", R), bookingId: str(r, "bookingId", R), bookingCode: str(r, "bookingCode", R),
  serviceType: oneOf(r, "serviceType", SERVICE_TYPES), customerName: str(r, "customerName", R),
  amount: num(r, "amount", R), status: oneOf(r, "status", REFUND_STATUSES), reason: optStr(r, "reason", R),
  createdAt: str(r, "createdAt", R), paymentProvider: str(r, "paymentProvider", R),
  providerRefundId: optStr(r, "providerRefundId", R), branchName: optStr(r, "branchName", R),
  canResolve: bool(r, "canResolve", R), ...refundControl(r), retriedById: optStr(r, "retriedById", R),
});
