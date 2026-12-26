/** Order follow-up and audit filters of the back office (mirrors Features/Admin/Bookings and Audit DTOs). */
import type { ServiceType } from "@/types/booking";

export interface BookingPayment {
  id: string;
  provider: string;
  amount: number;
  status: string;
  paidAt: string | null;
  createdAt: string;
}

/** One line of "Lịch sử": the order's creation, then each back-office change. */
export interface BookingHistoryEntry {
  at: string;
  actorName: string;
  action: string;
  summary: string;
}

/** Internal note: staff only, never shown to the customer. */
export interface BookingNote {
  id: string;
  authorName: string;
  text: string;
  createdAt: string;
}

/** A refund owed after a cancellation; "pending" means staff still have to refund it on the VNPAY portal. */
export type RefundStatus = "pending" | "succeeded" | "failed";
/** What a manager records for a pending VNPAY refund. */
export type RefundOutcome = Exclude<RefundStatus, "pending">;

export interface BookingRefund {
  id: string;
  amount: number;
  status: string;
  reason: string | null;
  createdAt: string;
  /** VNPAY refund transaction code entered when the refund was marked done. */
  providerRefundId: string | null;
  /** Staff who queued / closed it (migration 028); null for the customer, the system or older rows. */
  createdByName: string | null;
  resolvedByName: string | null;
  /** The failed refund this one creates again. */
  retryOfId: string | null;
  /** Above the fee table: its creator cannot mark it refunded. */
  needsSecondApprover: boolean;
  /** Failed and not created again yet. */
  canRetry: boolean;
}

export interface BookingActivity {
  payments: BookingPayment[];
  history: BookingHistoryEntry[];
  notes: BookingNote[];
  refunds: BookingRefund[];
}

export interface AuditActor {
  id: string;
  fullName: string;
}

/** One refund of the "Hoàn tiền" queue (RefundQueueItemDto). */
export interface RefundQueueItem {
  id: string;
  bookingId: string;
  bookingCode: string;
  serviceType: ServiceType;
  customerName: string;
  amount: number;
  status: RefundStatus;
  reason: string | null;
  createdAt: string;
  /** "simulated" refunds move no money and are done at once; "vnpay" ones are refunded by hand. */
  paymentProvider: string;
  providerRefundId: string | null;
  branchName: string | null;
  canResolve: boolean;
  createdByName: string | null;
  resolvedByName: string | null;
  retryOfId: string | null;
  /** The refund that created this failed one again, if any. */
  retriedById: string | null;
  needsSecondApprover: boolean;
}

/** Fee-table quote for removing travellers (PartialCancelQuoteDto). */
export interface PartialCancelQuote {
  seats: number;
  cancelledAmount: number;
  daysBeforeDeparture: number;
  feePercent: number;
  fee: number;
  policyRefund: number;
}

export interface PartialCancelInput {
  passengerIds: string[];
  refundAmount: number;
  expectedPolicyRefund: number;
  reason: string;
}
