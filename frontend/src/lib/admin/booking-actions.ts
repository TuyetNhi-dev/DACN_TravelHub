/** Staff actions on one order (POST /api/admin/bookings/{id}/{action}) and the body each one sends. */
export type AdminAction = "confirm" | "reject" | "complete" | "cancel";

/** Cancelling an unpaid order and rejecting one must give a reason (5–500 characters, StaffReasonRules). */
const REASON_ACTIONS: readonly AdminAction[] = ["reject", "cancel"];

export function needsReason(action: AdminAction): boolean {
  return REASON_ACTIONS.includes(action);
}

/** <paramref name="input"/>: the partner's code for confirm, the reason for reject and cancel. */
export function adminActionBody(action: AdminAction, input: string): Record<string, string | null> {
  if (action === "confirm") return { supplierConfirmationCode: input.trim() || null };
  return needsReason(action) ? { reason: input.trim() } : {};
}
