import { apiGet } from "@/lib/api-client";
import { itemEnvelope, num, optStr, str } from "@/lib/decode";
import { query } from "@/services/admin-catalog";
import type { PromotionCheck, PromotionContext } from "@/types/promotion";

const R = "mã giảm giá";

/** Preview only: the booking request re-checks the code on the server and takes the use there. */
export async function checkPromotion(code: string, context: PromotionContext): Promise<PromotionCheck> {
  const url = "/api/promotions/check" + query({
    code: code.trim(), serviceType: context.serviceType, tourId: context.tourId, amount: context.amount,
  });
  return itemEnvelope(await apiGet(url), row => ({
    code: str(row, "code", R), discount: num(row, "discount", R), message: optStr(row, "message", R),
  }), R);
}
