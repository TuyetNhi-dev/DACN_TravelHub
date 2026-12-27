import type { UnderMinimumDeparture } from "@/types/admin";

/** GET /api/admin/stats (see docs/architecture/api.md). Money in VND, dates as Vietnamese calendar days. */
export interface StatFigure {
  value: number | null;
  previous: number | null;
  /** Null without a base to compare (previous period zero). */
  changePercent: number | null;
}

export interface StatsCards {
  /** Collected minus refunded in the period; may be negative. */
  revenue: StatFigure;
  orders: StatFigure;
  confirmed: StatFigure;
  cancelRate: StatFigure;
  averageOrder: StatFigure;
}

export interface RevenuePoint {
  /** "yyyy-mm-dd" (by day) or "yyyy-mm" (by month). */
  bucket: string;
  collected: number;
  refunded: number;
  revenue: number;
}

export interface TopTour {
  tourId: string;
  tourCode: string;
  tourTitle: string;
  revenue: number;
  guests: number;
}

export interface LowFillDeparture {
  departureId: string;
  tourId: string;
  tourCode: string;
  tourTitle: string;
  departureDate: string;
  branchName: string | null;
  reservedSeats: number;
  capacity: number;
  fillPercent: number;
}

export interface AdminStats {
  from: string;
  to: string;
  previousFrom: string;
  previousTo: string;
  groupBy: "day" | "month";
  serviceType: string | null;
  cards: StatsCards;
  revenue: RevenuePoint[];
  ordersByStatus: { key: string; count: number }[];
  paymentsByProvider: { key: string; amount: number }[];
  topTours: TopTour[];
  lowFillDepartures: LowFillDeparture[];
  refundQueue: { count: number; amount: number };
  underMinimum: UnderMinimumDeparture[];
  /** "Còn phải thu": confirmed deposit orders still owing now, in the scope (not limited to the period). */
  outstanding: { orders: number; amount: number };
}

/** "" = every service; dates "yyyy-mm-dd", both included. */
export interface StatsFilter {
  from: string;
  to: string;
  serviceType: "" | "tour" | "hotel" | "flight";
}
