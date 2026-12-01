/** Order follow-up and audit filters of the back office (mirrors Features/Admin/Bookings and Audit DTOs). */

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
