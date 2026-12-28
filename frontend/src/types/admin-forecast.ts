/** Mirrors TravelHub.Api.Features.Forecast DTOs (docs/forecast-theory.md). */

export type ForecastRisk = "high" | "medium" | "low";

/** The latest forecast of a departure: paid guests expected on the day it leaves. */
export interface DepartureForecast {
  method: string;
  /** Null when there was not enough history ("Chưa đủ dữ liệu để dự báo"). */
  predicted: number | null;
  low: number | null;
  high: number | null;
  risk: ForecastRisk | null;
  riskProbability: number | null;
  paidNow: number;
  daysBefore: number;
  basis: string | null;
  /** The model learned from simulated history; the UI says so. */
  trainedOnSimulated: boolean;
  computedAt: string;
  /** Unconstrained demand (no capacity cap) behind `predicted` = min(demand, seats); null/absent before 034. */
  demand?: number | null;
  demandLow?: number | null;
  demandHigh?: number | null;
}

export interface CurvePoint {
  daysBefore: number;
  cumulativePaid: number;
}

export interface DepartureForecastDetail {
  departureId: string;
  tourCode: string;
  tourTitle: string;
  departureDate: string;
  capacity: number;
  minGuests: number;
  actual: CurvePoint[];
  forecast: DepartureForecast | null;
}

export interface ForecastRun {
  computed: number;
  computedAt: string;
  method: string;
}

export type FareClassState = "on_sale" | "at_limit" | "sales_ended";

/** One fare class of a departure on the forecast page ("Phân bổ chỗ theo hạng giá"). */
export interface FareAllocationRow {
  code: string;
  name: string;
  adultPrice: number;
  /** Null when the class sells until the departure's cut-off. */
  lastPurchaseDate: string | null;
  /** Demand still expected for this class at the last computation; null without a forecast. */
  forecastDemand: number | null;
  /** Seats kept for the dearer classes: this class sells only above them. */
  protectionLevel: number;
  sold: number;
  state: FareClassState;
}

export interface FareAllocation {
  departureId: string;
  /** False: seats are sold at the standard fare and the plan is a suggestion only. */
  enabled: boolean;
  computedAt: string | null;
  seatsLeft: number;
  /** Empty for a departure without classes (non-refundable, or not planned yet). */
  classes: FareAllocationRow[];
}
