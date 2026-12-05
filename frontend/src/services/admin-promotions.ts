import { apiGet, apiPost, apiPut } from "@/lib/api-client";
import { bool, invalid, isoDate, itemEnvelope, num, optNum, pagedListEnvelope, str, type Row } from "@/lib/decode";
import { query } from "@/services/admin-catalog";
import type { Paged } from "@/types/admin";
import type { AdminPromotion, DiscountType, PromotionStatus, SavePromotionInput } from "@/types/admin-promotion";
import type { ServiceType } from "@/types/booking";

const R = "mã giảm giá";
const BASE = "/api/admin/promotions";
const STATUSES: readonly PromotionStatus[] = ["draft", "active", "paused", "ended"];
const TYPES: readonly DiscountType[] = ["fixed", "percent"];
const SERVICES: readonly ServiceType[] = ["tour", "hotel", "flight"];

function oneOf<T extends string>(value: unknown, allowed: readonly T[]): T {
  return typeof value === "string" && (allowed as readonly string[]).includes(value) ? value as T : invalid(R);
}

function decodePromotion(r: Row): AdminPromotion {
  return {
    id: str(r, "id", R), code: str(r, "code", R), title: str(r, "title", R),
    discountType: oneOf(r.discountType, TYPES), discountValue: num(r, "discountValue", R),
    minOrderTotal: optNum(r, "minOrderTotal", R), maxDiscountAmount: optNum(r, "maxDiscountAmount", R),
    startDate: isoDate(r, "startDate", R), endDate: isoDate(r, "endDate", R), quota: optNum(r, "quota", R),
    usedCount: num(r, "usedCount", R), perCustomerLimit: optNum(r, "perCustomerLimit", R),
    status: oneOf(r.status, STATUSES),
    serviceTypes: Array.isArray(r.serviceTypes) ? r.serviceTypes.map(s => oneOf(s, SERVICES)) : invalid(R),
    tourCodes: Array.isArray(r.tourCodes) ? r.tourCodes.map(c => (typeof c === "string" ? c : invalid(R))) : [],
    canEdit: bool(r, "canEdit", R),
  };
}

export interface PromotionFilter {
  q: string;
  status: PromotionStatus | "";
  page: number;
}

export async function getAdminPromotions(filter: PromotionFilter, signal?: AbortSignal)
  : Promise<Paged<AdminPromotion>> {
  return pagedListEnvelope(await apiGet(BASE + query({ ...filter, q: filter.q.trim() }), signal), decodePromotion, R);
}

/** Creates when `id` is absent, otherwise updates. */
export async function saveAdminPromotion(input: SavePromotionInput, id?: string): Promise<AdminPromotion> {
  const value = id ? await apiPut(`${BASE}/${encodeURIComponent(id)}`, input) : await apiPost(BASE, input);
  return itemEnvelope(value, decodePromotion, R);
}
