export const VNPAY_RETURN_STATUSES = ["paid", "failed", "refund_needed"] as const;
export type VnPayReturnStatus = (typeof VNPAY_RETURN_STATUSES)[number];

/** Mirrors backend VnPayReturnDto. */
export interface VnPayReturnResult {
  status: VnPayReturnStatus;
  bookingId: string | null;
  message: string;
}
