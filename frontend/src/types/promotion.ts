import type { ServiceType } from "@/types/booking";

/** Result of "Áp dụng mã" (PromotionCheckDto): discount 0 and a message when the code does not apply. */
export interface PromotionCheck {
  code: string;
  discount: number;
  message: string | null;
}

/** What the order the code is checked against looks like; the booking recomputes the real amount. */
export interface PromotionContext {
  serviceType: ServiceType;
  tourId: string | null;
  amount: number | null;
}
