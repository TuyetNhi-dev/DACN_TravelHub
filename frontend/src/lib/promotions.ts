/** Pure parts of the "Mã giảm giá" field; PromotionRules on the server decides the real discount. */
import type { PromotionCheck } from "@/types/promotion";

/** A checked code, remembered with the order amount it was checked against. */
export interface AppliedPromotion {
  code: string;
  discount: number;
  amount: number;
}

/** Same rule as PromotionRules.Normalize: no case, no surrounding spaces. */
export const normalizePromotionCode = (code: string) => code.trim().toUpperCase();

/** Kept only when it applies; a refused code is shown as a message instead. */
export function appliedFrom(check: PromotionCheck, amount: number): AppliedPromotion | null {
  return check.message === null && check.discount > 0
    ? { code: check.code, discount: check.discount, amount }
    : null;
}

/**
 * The code to send with the booking: the applied one, but only while the order still has the amount it was checked
 * against (changing guests or dates may change the discount, so the customer applies it again).
 */
export function codeToSend(applied: AppliedPromotion | null, amount: number | null): string | null {
  return applied && amount === applied.amount ? applied.code : null;
}
