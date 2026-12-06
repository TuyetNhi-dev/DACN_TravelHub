import { apiGet } from "@/lib/api-client";
import { invalid, isoDate, isRecord, itemEnvelope, list, num, str, type Row } from "@/lib/decode";
import { decodeTour } from "@/services/tours";
import type { BudgetTour, TourBudget } from "@/types/tour";

const RESOURCE = "gợi ý theo ngân sách";

function decodeBudgetTour(row: Row): BudgetTour {
  return {
    tour: isRecord(row.tour) ? decodeTour(row.tour) : invalid(RESOURCE),
    departureId: str(row, "departureId", RESOURCE),
    departureDate: isoDate(row, "departureDate", RESOURCE),
    total: num(row, "total", RESOURCE),
    difference: num(row, "difference", RESOURCE),
    reason: str(row, "reason", RESOURCE),
  };
}

function decodeBudget(row: Row): TourBudget {
  return {
    budget: num(row, "budget", RESOURCE),
    party: str(row, "party", RESOURCE),
    fits: list(row.fits, decodeBudgetTour, RESOURCE),
    stretch: list(row.stretch, decodeBudgetTour, RESOURCE),
  };
}

/** GET /api/tours/budget; the server validates again and answers 400 with a Vietnamese message. */
export async function getBudgetTours(params: URLSearchParams, signal?: AbortSignal): Promise<TourBudget> {
  return itemEnvelope(await apiGet(`/api/tours/budget?${params}`, signal), decodeBudget, RESOURCE);
}
