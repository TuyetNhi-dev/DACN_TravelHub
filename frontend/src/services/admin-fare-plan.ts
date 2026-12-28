import { apiGet } from "@/lib/api-client";
import { itemEnvelope } from "@/lib/decode";
import { decodeFareAllocation } from "@/lib/admin/fare-plan";
import type { FareAllocation } from "@/types/admin-forecast";

/** "Phân bổ chỗ theo hạng giá" of one departure; 404 outside the operator's view. */
export async function getFarePlan(departureId: string, signal?: AbortSignal): Promise<FareAllocation> {
  return itemEnvelope(await apiGet(`/api/admin/departures/${encodeURIComponent(departureId)}/fare-plan`, signal),
    decodeFareAllocation, "phân bổ hạng giá");
}
