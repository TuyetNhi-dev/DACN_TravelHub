import { toNumber } from "@/lib/admin/forms";
import { formatCurrency } from "@/lib/format";
import type { AdminCapabilities } from "@/types/admin";
import type { RefundOutcome, RefundStatus } from "@/types/admin-ops";
import type { BookingDetail } from "@/types/booking";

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

/** Mirrors PaidCancellationRules on the server. */
export const MIN_CANCEL_REASON = 5;
export const MAX_CANCEL_REASON = 400;

/**
 * Staff may cancel a paid order before its service starts: a tour as a manager of its branch, a hotel or flight
 * as a nationwide manager (they belong to no branch). The server checks the real scope again.
 */
export function canCancelPaid(booking: BookingDetail, today: string, capabilities: AdminCapabilities): boolean {
  if (booking.itemStatus !== "confirmed" || !booking.startDate || booking.startDate <= today) return false;
  return booking.serviceType === "tour" ? capabilities.manageCatalog : capabilities.manageNationwide;
}

/** A tour refunds at least the fee table's amount (more only to waive the fee); a partner service 0 to all. */
export function paidCancelBounds(booking: BookingDetail): { min: number; max: number } {
  const min = booking.serviceType === "tour" ? booking.cancellationQuote?.refundAmount ?? 0 : 0;
  return { min, max: booking.total };
}

/** Null when the amount and reason may be sent. */
export function paidCancelProblem(amount: string, reason: string, bounds: { min: number; max: number })
  : string | null {
  if (amount.trim() === "") return "Nhập số tiền hoàn (0 nếu không hoàn).";
  const value = toNumber(amount);
  if (value > bounds.max) return `Không vượt quá số khách đã trả (${formatCurrency(bounds.max)}).`;
  if (value < bounds.min) return `Hoàn ít nhất ${formatCurrency(bounds.min)} theo bảng phí hủy.`;
  const text = reason.trim().length;
  return text < MIN_CANCEL_REASON || text > MAX_CANCEL_REASON
    ? `Lý do cần từ ${MIN_CANCEL_REASON} đến ${MAX_CANCEL_REASON} ký tự.` : null;
}

/** Mirrors RefundQueueService.DefaultPageSize. */
/** Shown on refunds above the fee table (RefundApprovalRules on the server, 403 otherwise). */
export const SECOND_APPROVER_NOTE = "Có miễn/giảm phí so với bảng phí hủy: người xác nhận đã hoàn phải khác người tạo.";

/** "Tạo bởi … · Xử lý bởi … · Tạo lại từ khoản #…"; null when there is nothing to say. */
export function refundPeopleText(refund: { createdByName: string | null; resolvedByName: string | null;
  retryOfId: string | null }): string | null {
  const parts = [
    refund.createdByName ? `Tạo bởi ${refund.createdByName}` : null,
    refund.resolvedByName ? `Xử lý bởi ${refund.resolvedByName}` : null,
    refund.retryOfId ? `Tạo lại từ khoản #${refund.retryOfId}` : null,
  ].filter(part => part !== null);
  return parts.length > 0 ? parts.join(" · ") : null;
}

export const REFUND_PAGE_SIZE = 20;
export const refundPageCount = (total: number) => Math.max(1, Math.ceil(total / REFUND_PAGE_SIZE));
