import type { RefundOutcome, RefundStatus } from "@/types/admin-ops";

/** Same limits as RefundResolutionRules on the server, which checks them again. */
export const MAX_REFUND_CODE_LENGTH = 160;
export const MAX_REFUND_REASON_LENGTH = 500;

type Tone = "warning" | "success" | "danger";

export const REFUND_STATUS: Record<RefundStatus, { label: string; tone: Tone }> = {
  pending: { label: "Cần hoàn qua VNPAY", tone: "warning" },
  succeeded: { label: "Đã hoàn", tone: "success" },
  failed: { label: "Hoàn thất bại", tone: "danger" },
};

export const refundStatusMeta = (status: string) =>
  REFUND_STATUS[status as RefundStatus] ?? { label: status, tone: "warning" as const };

/** "Đã hoàn" needs the refund code from the VNPAY portal; "Hoàn thất bại" needs the reason. */
export function refundIssue(outcome: RefundOutcome, detail: string): string | null {
  const value = detail.trim();
  if (outcome === "succeeded") {
    return value.length === 0 || value.length > MAX_REFUND_CODE_LENGTH
      ? `Nhập mã giao dịch hoàn trên cổng VNPAY (tối đa ${MAX_REFUND_CODE_LENGTH} ký tự).` : null;
  }
  return value.length === 0 || value.length > MAX_REFUND_REASON_LENGTH
    ? `Nhập lý do hoàn thất bại (tối đa ${MAX_REFUND_REASON_LENGTH} ký tự).` : null;
}
