/** Pure rules of the admin customer screens. CustomerRules on the server checks them again. */
import type { BadgeTone } from "@/components/ui/Badge";
import type { AccountStatus } from "@/types/admin-customer";

/** Mirrors AdminCustomerService.DefaultPageSize and CustomerRules.MinReason / MaxReason. */
export const CUSTOMER_PAGE_SIZE = 20;
export const MIN_LOCK_REASON = 5;
export const MAX_LOCK_REASON = 500;
export const CUSTOMER_LIST_HREF = "/admin/customers";

export const customerHref = (id: string) => CUSTOMER_LIST_HREF + "/" + encodeURIComponent(id);
export const customerPageCount = (total: number) => Math.max(1, Math.ceil(total / CUSTOMER_PAGE_SIZE));

export const ACCOUNT_STATUS: Record<AccountStatus, { label: string; tone: BadgeTone }> = {
  active: { label: "Đang hoạt động", tone: "success" },
  pending: { label: "Chưa xác minh email", tone: "warning" },
  disabled: { label: "Đã khóa", tone: "danger" },
};

/** A lock must say why (it goes to the audit log); an unlock may. Null when the text is acceptable. */
export function lockReasonProblem(reason: string, required: boolean): string | null {
  const text = reason.trim();
  if (text === "" && !required) return null;
  return text.length < MIN_LOCK_REASON || text.length > MAX_LOCK_REASON
    ? `Lý do cần từ ${MIN_LOCK_REASON} đến ${MAX_LOCK_REASON} ký tự.`
    : null;
}

/** Only an active account can be locked and only a locked one unlocked; pending accounts have nothing to do. */
export function lockAction(status: AccountStatus): "lock" | "unlock" | null {
  if (status === "active") return "lock";
  return status === "disabled" ? "unlock" : null;
}
