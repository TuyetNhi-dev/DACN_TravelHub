/** Runtime decoders for the admin API (see lib/decode.ts for why every response is checked). */
import { DEFAULT_SALES_CLOSE_DAYS } from "@/lib/tours/sellable";
import {
  bool, invalid, isoDate, isRecord, list, num, optIsoDate, optNum, optStr, str, type Row,
} from "@/lib/decode";
import type {
  AdminContext, AdminLookups, AuditLog, BranchLookup, Dashboard, FareClassSummary, Lookup, RegionRevenue, ScopeOption,
  StaffMember, UnderMinimumDeparture,
} from "@/types/admin";
import type {
  AdminDeparture, AdminTourDetail, AdminTourSummary, DepartureStatus, InclusionType, Manifest, ManifestBooking,
  TourStatus,
} from "@/types/admin-catalog";
import type { DepartureForecast, ForecastRisk } from "@/types/admin-forecast";

const R = "quản trị";

function nested(row: Row, key: string): Row {
  const value = row[key];
  return isRecord(value) ? value : invalid(R);
}

export function decodeContext(row: Row): AdminContext {
  const caps = nested(row, "capabilities");
  return {
    userId: str(row, "userId", R), fullName: str(row, "fullName", R), role: str(row, "role", R),
    scopeOptions: list(row.scopeOptions, (o): ScopeOption => ({
      value: str(o, "value", R), label: str(o, "label", R), kind: str(o, "kind", R) as ScopeOption["kind"],
    }), R),
    capabilities: {
      manageCatalog: bool(caps, "manageCatalog", R), viewAudit: bool(caps, "viewAudit", R),
      manageStaff: bool(caps, "manageStaff", R), viewNationwide: bool(caps, "viewNationwide", R),
      manageNationwide: bool(caps, "manageNationwide", R),
    },
  };
}

const lookup = (r: Row): Lookup => ({ id: str(r, "id", R), name: str(r, "name", R) });
const branch = (r: Row): BranchLookup => ({
  ...lookup(r), code: str(r, "code", R), regionId: optStr(r, "regionId", R), regionName: optStr(r, "regionName", R),
  canManage: bool(r, "canManage", R),
});

export function decodeLookups(row: Row): AdminLookups {
  return {
    destinations: list(row.destinations, lookup, R), departureLocations: list(row.departureLocations, lookup, R),
    categories: list(row.categories, lookup, R), regions: list(row.regions, lookup, R),
    branches: list(row.branches, branch, R), airports: list(row.airports, lookup, R),
  };
}

const regionRevenue = (r: Row): RegionRevenue => ({
  code: str(r, "code", R), name: str(r, "name", R), revenue: num(r, "revenue", R),
});

const decodeFareClassSummary = (row: Row): FareClassSummary => ({
  protectingDepartures: num(row, "protectingDepartures", R),
  revenueByClass: list(row.revenueByClass, c => ({ code: str(c, "code", R), name: str(c, "name", R),
    revenue: num(c, "revenue", R) }), R),
});

export function decodeDashboard(row: Row): Dashboard {
  const todo = isRecord(row.todo) ? row.todo : null;
  const revenueByRegion = list(row.revenueByRegion, regionRevenue, R);
  const revenueSeries = Array.isArray(row.revenueSeries)
    ? list(row.revenueSeries, month => ({
      month: str(month, "month", R), regions: list(month.regions, regionRevenue, R),
    }), R)
    : [{ month: currentMonthKey(), regions: revenueByRegion }];
  return {
    ordersToday: num(row, "ordersToday", R), revenueThisMonth: num(row, "revenueThisMonth", R),
    revenueLastMonth: typeof row.revenueLastMonth === "number" ? row.revenueLastMonth : null,
    revenueChangePercent: optNum(row, "revenueChangePercent", R),
    pendingItems: num(row, "pendingItems", R), occupancyPercent: optNum(row, "occupancyPercent", R),
    upcoming: list(row.upcoming, u => ({
      departureId: str(u, "departureId", R), tourId: str(u, "tourId", R), tourCode: str(u, "tourCode", R),
      tourTitle: str(u, "tourTitle", R), departureDate: isoDate(u, "departureDate", R),
      branchName: str(u, "branchName", R), reservedSeats: num(u, "reservedSeats", R),
      minGuests: num(u, "minGuests", R), capacity: num(u, "capacity", R), belowMinimum: bool(u, "belowMinimum", R),
    }), R),
    revenueByRegion, revenueSeries,
    // Older APIs had no such list: treat it as empty rather than failing the whole dashboard.
    underMinimum: Array.isArray(row.underMinimum) ? list(row.underMinimum, decodeUnderMinimum, R) : [],
    fareClasses: isRecord(row.fareClasses) ? decodeFareClassSummary(row.fareClasses) : null,
    todo: todo ? {
      overduePendingItems: num(todo, "overduePendingItems", R),
      newServiceRequests: num(todo, "newServiceRequests", R),
      departuresBelowMinimum: num(todo, "departuresBelowMinimum", R),
      pendingRefunds: typeof todo.pendingRefunds === "number" ? todo.pendingRefunds : 0,
    } : null,
  };
}

/** One row of "Lịch sắp đi chưa đủ khách" (dashboard and statistics page share it). */
export function decodeUnderMinimum(d: Row): UnderMinimumDeparture {
  return {
    departureId: str(d, "departureId", R), tourId: str(d, "tourId", R), tourCode: str(d, "tourCode", R),
    tourTitle: str(d, "tourTitle", R), departureDate: isoDate(d, "departureDate", R),
    branchName: str(d, "branchName", R), status: str(d, "status", R),
    confirmedGuests: num(d, "confirmedGuests", R), minGuests: num(d, "minGuests", R), capacity: num(d, "capacity", R),
  };
}

function currentMonthKey(): string {
  const parts = new Intl.DateTimeFormat("en", { timeZone: "Asia/Ho_Chi_Minh", year: "numeric", month: "2-digit" })
    .formatToParts(new Date());
  return `${parts.find(part => part.type === "year")?.value}-${parts.find(part => part.type === "month")?.value}`;
}

export function decodeTourSummary(r: Row): AdminTourSummary {
  return {
    id: str(r, "id", R), code: str(r, "code", R), title: str(r, "title", R), destination: str(r, "destination", R),
    branchId: str(r, "branchId", R), branchName: str(r, "branchName", R), status: str(r, "status", R) as TourStatus,
    durationDays: num(r, "durationDays", R), durationNights: num(r, "durationNights", R),
    basePrice: num(r, "basePrice", R), upcomingDepartures: num(r, "upcomingDepartures", R),
    imageCount: num(r, "imageCount", R), canEdit: bool(r, "canEdit", R),
    categoryName: optStr(r, "categoryName", R), thumbnailUrl: optStr(r, "thumbnailUrl", R),
  };
}

export function decodeTourDetail(r: Row): AdminTourDetail {
  return {
    id: str(r, "id", R), code: str(r, "code", R), title: str(r, "title", R),
    destinationId: str(r, "destinationId", R), categoryId: optStr(r, "categoryId", R),
    branchId: str(r, "branchId", R), durationDays: num(r, "durationDays", R),
    durationNights: num(r, "durationNights", R), basePrice: num(r, "basePrice", R),
    description: optStr(r, "description", R), status: str(r, "status", R) as TourStatus,
    images: list(r.images, i => ({ url: str(i, "url", R), altText: optStr(i, "altText", R) }), R),
    itinerary: list(r.itinerary, d => ({
      dayNumber: num(d, "dayNumber", R), title: str(d, "title", R), description: optStr(d, "description", R),
    }), R),
    inclusions: list(r.inclusions, i => ({
      serviceType: str(i, "serviceType", R) as InclusionType, description: str(i, "description", R),
      isIncluded: bool(i, "isIncluded", R),
    }), R),
    canEdit: bool(r, "canEdit", R), cancellationPolicy: optStr(r, "cancellationPolicy", R),
    travelNotes: optStr(r, "travelNotes", R),
  };
}

export function decodeDeparture(r: Row): AdminDeparture {
  return {
    id: str(r, "id", R), tourId: str(r, "tourId", R), tourCode: str(r, "tourCode", R),
    tourTitle: str(r, "tourTitle", R), branchId: str(r, "branchId", R), branchName: str(r, "branchName", R),
    departureLocationId: str(r, "departureLocationId", R), departureFrom: str(r, "departureFrom", R),
    departureDate: isoDate(r, "departureDate", R), returnDate: isoDate(r, "returnDate", R),
    capacity: num(r, "capacity", R), reservedSeats: num(r, "reservedSeats", R), minGuests: num(r, "minGuests", R),
    adultPrice: num(r, "adultPrice", R), childPrice: optNum(r, "childPrice", R),
    infantPrice: optNum(r, "infantPrice", R), isNonRefundable: bool(r, "isNonRefundable", R),
    status: str(r, "status", R) as DepartureStatus, canEdit: bool(r, "canEdit", R),
    activeBookings: typeof r.activeBookings === "number" ? r.activeBookings : 0,
    paidBookings: typeof r.paidBookings === "number" ? r.paidBookings : 0,
    paidTotal: typeof r.paidTotal === "number" ? r.paidTotal : 0,
    paidGuests: typeof r.paidGuests === "number" ? r.paidGuests : 0,
    salesCloseDays: optNum(r, "salesCloseDays", R) ?? DEFAULT_SALES_CLOSE_DAYS,
    cancelReason: optStr(r, "cancelReason", R),
    meetingPoint: optStr(r, "meetingPoint", R), meetingTime: optStr(r, "meetingTime", R),
    forecast: decodeForecast(r.forecast),
    protectingHighFares: r.protectingHighFares === true,
  };
}

const FORECAST_RISKS: readonly string[] = ["high", "medium", "low"];

/** The latest forecast of a departure; null when none was computed yet. */
export function decodeForecast(value: unknown): DepartureForecast | null {
  if (value === null || value === undefined) return null;
  if (!isRecord(value)) return invalid(R);
  const risk = optStr(value, "risk", R);
  if (risk !== null && !FORECAST_RISKS.includes(risk)) return invalid(R);
  return {
    method: str(value, "method", R), predicted: optNum(value, "predicted", R), low: optNum(value, "low", R),
    high: optNum(value, "high", R), risk: risk as ForecastRisk | null,
    riskProbability: optNum(value, "riskProbability", R), paidNow: num(value, "paidNow", R),
    daysBefore: num(value, "daysBefore", R), basis: optStr(value, "basis", R),
    trainedOnSimulated: bool(value, "trainedOnSimulated", R), computedAt: str(value, "computedAt", R),
    // Unconstrained demand (migration 034); absent from older APIs and forecasts.
    ...(value.demand === undefined ? {} : { demand: optNum(value, "demand", R),
      demandLow: optNum(value, "demandLow", R), demandHigh: optNum(value, "demandHigh", R) }),
  };
}

const manifestBooking = (b: Row): ManifestBooking => ({
  bookingId: str(b, "bookingId", R), code: str(b, "code", R), status: str(b, "status", R),
  contactName: str(b, "contactName", R), contactPhone: optStr(b, "contactPhone", R),
  contactEmail: str(b, "contactEmail", R), adults: num(b, "adults", R), children: num(b, "children", R),
  infants: num(b, "infants", R),
  passengers: list(b.passengers, p => ({
    fullName: str(p, "fullName", R), type: str(p, "type", R), birthDate: optIsoDate(p, "birthDate", R),
    note: optStr(p, "note", R),
  }), R),
});

export function decodeManifest(r: Row): Manifest {
  return {
    departure: decodeDeparture(nested(r, "departure")), bookings: list(r.bookings, manifestBooking, R),
    totalGuests: num(r, "totalGuests", R),
  };
}

export function decodeAuditLog(r: Row): AuditLog {
  return {
    id: str(r, "id", R), createdAt: str(r, "createdAt", R), actorName: str(r, "actorName", R),
    action: str(r, "action", R), entityType: str(r, "entityType", R), entityId: str(r, "entityId", R),
    branchName: optStr(r, "branchName", R), summary: str(r, "summary", R),
    changes: list(r.changes, c => ({ field: str(c, "field", R), old: optStr(c, "old", R), new: optStr(c, "new", R) }),
      R),
    actorId: typeof r.actorId === "string" ? r.actorId : "",
  };
}

export function decodeStaffMember(r: Row): StaffMember {
  return {
    userId: str(r, "userId", R), fullName: str(r, "fullName", R), email: str(r, "email", R),
    assignments: list(r.assignments, a => ({
      id: str(a, "id", R), role: str(a, "role", R), scope: str(a, "scope", R), regionId: optStr(a, "regionId", R),
      regionName: optStr(a, "regionName", R), branchId: optStr(a, "branchId", R),
      branchName: optStr(a, "branchName", R),
    }), R),
    accountStatus: (optStr(r, "accountStatus", R) ?? "active") as StaffMember["accountStatus"],
  };
}
