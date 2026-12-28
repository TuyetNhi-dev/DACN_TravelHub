/** Pure parts of "Phân bổ chỗ theo hạng giá". Tested in tests/fare-plan.test.cjs. */
import type { BadgeTone } from "@/components/ui/Badge";
import { invalid, isoDate, list, num, optNum, str, type Row } from "@/lib/decode";
import type { FareAllocation, FareAllocationRow, FareClassState } from "@/types/admin-forecast";

const RESOURCE = "phân bổ hạng giá";

export const FARE_STATE_LABELS: Record<FareClassState, { label: string; tone: BadgeTone }> = {
  on_sale: { label: "Đang bán", tone: "success" },
  at_limit: { label: "Chạm giới hạn", tone: "warning" },
  sales_ended: { label: "Hết hạn mua", tone: "neutral" },
};

export const PROTECTING_LABEL = "Đang giữ chỗ cho giá cao";

export const FARE_PLAN_EXPLAINER = "Mỗi đêm hệ thống tính lại số chỗ giữ cho các hạng giá cao hơn từ nhu cầu dự báo "
  + "còn lại (EMSR-b). Hạng rẻ chỉ bán khi số chỗ còn lại sau đơn vẫn lớn hơn mức giữ chỗ của nó và còn trong hạn mua.";

export const FARE_PLAN_SUGGESTION =
  "Chế độ gợi ý: hệ thống đang bán một giá Tiêu chuẩn, số liệu dưới đây chưa áp dụng.";

export const FARE_PLAN_EMPTY = "Lịch này không bán theo hạng giá (lịch giá ưu đãi không hoàn tiền), hoặc chưa "
  + "được tính lại lần nào.";

const STATES: readonly string[] = ["on_sale", "at_limit", "sales_ended"];

function decodeRow(row: Row): FareAllocationRow {
  const state = str(row, "state", RESOURCE);
  return {
    code: str(row, "code", RESOURCE), name: str(row, "name", RESOURCE), adultPrice: num(row, "adultPrice", RESOURCE),
    lastPurchaseDate: row.lastPurchaseDate ? isoDate(row, "lastPurchaseDate", RESOURCE) : null,
    forecastDemand: optNum(row, "forecastDemand", RESOURCE),
    protectionLevel: num(row, "protectionLevel", RESOURCE), sold: num(row, "sold", RESOURCE),
    state: STATES.includes(state) ? state as FareClassState : invalid(RESOURCE),
  };
}

export function decodeFareAllocation(row: Row): FareAllocation {
  return {
    departureId: str(row, "departureId", RESOURCE), enabled: row.enabled === true,
    computedAt: typeof row.computedAt === "string" ? row.computedAt : null,
    seatsLeft: num(row, "seatsLeft", RESOURCE), classes: list(row.classes, decodeRow, RESOURCE),
  };
}

/** "12,4" (one decimal) or "—" without a forecast. */
export function demandText(value: number | null): string {
  return value === null ? "—" : value.toLocaleString("vi-VN", { maximumFractionDigits: 1 });
}
