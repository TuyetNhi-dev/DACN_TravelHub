/** Pure rules of the admin "Mã giảm giá" screen; AdminPromotionValidator on the server checks them again. */
import type { BadgeTone } from "@/components/ui/Badge";
import { toNumber } from "@/lib/admin/forms";
import { formatCurrency } from "@/lib/format";
import type {
  AdminPromotion, DiscountType, PromotionStatus, SavePromotionInput,
} from "@/types/admin-promotion";
import type { ServiceType } from "@/types/booking";

/** Mirrors AdminPromotionService.DefaultPageSize. */
export const PROMOTION_PAGE_SIZE = 20;
export const promotionPageCount = (total: number) => Math.max(1, Math.ceil(total / PROMOTION_PAGE_SIZE));

export const PROMOTION_STATUS: Record<PromotionStatus, { label: string; tone: BadgeTone }> = {
  draft: { label: "Bản nháp", tone: "neutral" },
  active: { label: "Đang chạy", tone: "success" },
  paused: { label: "Tạm dừng", tone: "warning" },
  ended: { label: "Đã kết thúc", tone: "neutral" },
};

export const PROMOTION_SERVICES: { value: ServiceType; label: string }[] = [
  { value: "tour", label: "Tour" }, { value: "hotel", label: "Khách sạn" }, { value: "flight", label: "Vé máy bay" },
];

/** Form values as typed: numbers stay text until sent, blank means "no limit". */
export type PromotionForm = Omit<Record<keyof SavePromotionInput, string>, "serviceTypes"> & {
  serviceTypes: ServiceType[];
};

export const EMPTY_PROMOTION_FORM: PromotionForm = {
  code: "", title: "", discountType: "percent", discountValue: "", minOrderTotal: "", maxDiscountAmount: "",
  startDate: "", endDate: "", quota: "", perCustomerLimit: "1", status: "draft", serviceTypes: ["tour"],
  tourCodes: "",
};

const text = (value: number | null) => (value === null ? "" : String(value));
const optionalNumber = (value: string) => (value.trim() === "" ? null : toNumber(value));

export function promotionFormFrom(p: AdminPromotion): PromotionForm {
  return {
    code: p.code, title: p.title, discountType: p.discountType, discountValue: String(p.discountValue),
    minOrderTotal: text(p.minOrderTotal), maxDiscountAmount: text(p.maxDiscountAmount), startDate: p.startDate,
    endDate: p.endDate, quota: text(p.quota), perCustomerLimit: text(p.perCustomerLimit), status: p.status,
    serviceTypes: p.serviceTypes, tourCodes: p.tourCodes.join(", "),
  };
}

export function toSavePromotionInput(form: PromotionForm): SavePromotionInput {
  return {
    code: form.code.trim().toUpperCase(), title: form.title.trim(), discountType: form.discountType as DiscountType,
    discountValue: toNumber(form.discountValue), minOrderTotal: optionalNumber(form.minOrderTotal),
    maxDiscountAmount: form.discountType === "percent" ? optionalNumber(form.maxDiscountAmount) : null,
    startDate: form.startDate, endDate: form.endDate, quota: optionalNumber(form.quota),
    perCustomerLimit: optionalNumber(form.perCustomerLimit), status: form.status as PromotionStatus,
    serviceTypes: form.serviceTypes,
    tourCodes: form.tourCodes.split(/[,\s]+/).map(code => code.trim().toUpperCase()).filter(Boolean),
  };
}

/** "Giảm 10% (tối đa 200.000 ₫), đơn từ 1.000.000 ₫" for the list. */
export function describeDiscount(p: AdminPromotion): string {
  const amount = p.discountType === "percent"
    ? `Giảm ${p.discountValue}%` + (p.maxDiscountAmount ? ` (tối đa ${formatCurrency(p.maxDiscountAmount)})` : "")
    : `Giảm ${formatCurrency(p.discountValue)}`;
  return p.minOrderTotal ? `${amount}, đơn từ ${formatCurrency(p.minOrderTotal)}` : amount;
}

/** "12/100 lượt" or "12 lượt (không giới hạn)". */
export const usageText = (p: AdminPromotion) =>
  p.quota === null ? `${p.usedCount} lượt (không giới hạn)` : `${p.usedCount}/${p.quota} lượt`;
