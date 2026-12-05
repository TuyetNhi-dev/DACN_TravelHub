/** Mã giảm giá editor (AdminPromotionDtos on the server). Dates are Vietnamese days, both included. */
import type { ServiceType } from "@/types/booking";

export type PromotionStatus = "draft" | "active" | "paused" | "ended";
export type DiscountType = "fixed" | "percent";

export interface AdminPromotion {
  id: string;
  code: string;
  title: string;
  discountType: DiscountType;
  /** Percent (1–100) or VND, by discountType. */
  discountValue: number;
  minOrderTotal: number | null;
  /** Cap of a percent discount. */
  maxDiscountAmount: number | null;
  startDate: string;
  endDate: string;
  quota: number | null;
  usedCount: number;
  perCustomerLimit: number | null;
  status: PromotionStatus;
  serviceTypes: ServiceType[];
  /** Empty: every tour (when tours apply). */
  tourCodes: string[];
  canEdit: boolean;
}

export interface SavePromotionInput {
  code: string;
  title: string;
  discountType: DiscountType;
  discountValue: number;
  minOrderTotal: number | null;
  maxDiscountAmount: number | null;
  startDate: string;
  endDate: string;
  quota: number | null;
  perCustomerLimit: number | null;
  status: PromotionStatus;
  serviceTypes: ServiceType[];
  tourCodes: string[];
}
