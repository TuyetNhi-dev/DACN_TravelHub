/** Runtime decoder of GET /api/admin/stats (see lib/decode.ts for why every response is checked). */
import { isoDate, isRecord, invalid, list, num, optNum, optStr, str, type Row } from "@/lib/decode";
import { decodeUnderMinimum } from "@/lib/admin/decode";
import type { AdminStats, StatFigure } from "@/types/admin-stats";

const R = "thống kê";

function nested(row: Row, key: string): Row {
  const value = row[key];
  return isRecord(value) ? value : invalid(R);
}

function figure(row: Row, key: string): StatFigure {
  const value = nested(row, key);
  return { value: optNum(value, "value", R), previous: optNum(value, "previous", R),
    changePercent: optNum(value, "changePercent", R) };
}

export function decodeAdminStats(row: Row): AdminStats {
  const cards = nested(row, "cards");
  const refundQueue = nested(row, "refundQueue");
  const groupBy = str(row, "groupBy", R);
  return {
    from: isoDate(row, "from", R), to: isoDate(row, "to", R),
    previousFrom: isoDate(row, "previousFrom", R), previousTo: isoDate(row, "previousTo", R),
    groupBy: groupBy === "month" ? "month" : "day",
    serviceType: optStr(row, "serviceType", R),
    cards: { revenue: figure(cards, "revenue"), orders: figure(cards, "orders"),
      confirmed: figure(cards, "confirmed"), cancelRate: figure(cards, "cancelRate"),
      averageOrder: figure(cards, "averageOrder") },
    revenue: list(row.revenue, point => ({ bucket: str(point, "bucket", R), collected: num(point, "collected", R),
      refunded: num(point, "refunded", R), revenue: num(point, "revenue", R) }), R),
    ordersByStatus: list(row.ordersByStatus, item => ({ key: str(item, "key", R), count: num(item, "count", R) }), R),
    paymentsByProvider: list(row.paymentsByProvider,
      item => ({ key: str(item, "key", R), amount: num(item, "amount", R) }), R),
    topTours: list(row.topTours, tour => ({ tourId: str(tour, "tourId", R), tourCode: str(tour, "tourCode", R),
      tourTitle: str(tour, "tourTitle", R), revenue: num(tour, "revenue", R), guests: num(tour, "guests", R) }), R),
    lowFillDepartures: list(row.lowFillDepartures, d => ({
      departureId: str(d, "departureId", R), tourId: str(d, "tourId", R), tourCode: str(d, "tourCode", R),
      tourTitle: str(d, "tourTitle", R), departureDate: isoDate(d, "departureDate", R),
      branchName: optStr(d, "branchName", R), reservedSeats: num(d, "reservedSeats", R),
      capacity: num(d, "capacity", R), fillPercent: num(d, "fillPercent", R),
    }), R),
    refundQueue: { count: num(refundQueue, "count", R), amount: num(refundQueue, "amount", R) },
    underMinimum: list(row.underMinimum, decodeUnderMinimum, R),
    outstanding: isRecord(row.outstanding)
      ? { orders: num(row.outstanding, "orders", R), amount: num(row.outstanding, "amount", R) }
      : { orders: 0, amount: 0 },
  };
}
