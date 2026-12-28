/** Mirrors the DTOs of TravelHub.Api.Features.Admin (docs/architecture/admin-spec.md). */

export interface ScopeOption {
  value: string;
  label: string;
  kind: "all" | "region" | "branch";
}

export interface AdminCapabilities {
  manageCatalog: boolean;
  viewAudit: boolean;
  manageStaff: boolean;
  /** Hotels and flight deals belong to no branch: only a nationwide scope sees (managers: edits) them. */
  viewNationwide: boolean;
  manageNationwide: boolean;
}

export interface AdminContext {
  userId: string;
  fullName: string;
  role: string;
  scopeOptions: ScopeOption[];
  capabilities: AdminCapabilities;
}

export interface Lookup {
  id: string;
  name: string;
}

export interface BranchLookup extends Lookup {
  code: string;
  regionId: string | null;
  regionName: string | null;
  canManage: boolean;
}

export interface AdminLookups {
  destinations: Lookup[];
  departureLocations: Lookup[];
  categories: Lookup[];
  regions: Lookup[];
  branches: BranchLookup[];
  /** Name shown as "Hà Nội (HAN)"; id is the airport location id the flight filters take. */
  airports: Lookup[];
}

export interface UpcomingDeparture {
  departureId: string;
  tourId: string;
  tourCode: string;
  tourTitle: string;
  departureDate: string;
  branchName: string;
  reservedSeats: number;
  minGuests: number;
  capacity: number;
  belowMinimum: boolean;
}

export interface RegionRevenue {
  code: string;
  name: string;
  revenue: number;
}

/** One month of the revenue chart; month is "yyyy-mm" in Vietnamese time. */
export interface MonthRevenue {
  month: string;
  regions: RegionRevenue[];
}

export interface DashboardTodo {
  overduePendingItems: number;
  newServiceRequests: number;
  departuresBelowMinimum: number;
  /** Refunds still to be made on the VNPAY portal. */
  pendingRefunds: number;
}

export interface Dashboard {
  ordersToday: number;
  revenueThisMonth: number;
  revenueLastMonth: number | null;
  /** Null when last month had no revenue to compare with. */
  revenueChangePercent: number | null;
  pendingItems: number;
  /** Seats sold / offered on departures of the next 30 days; null when nothing is on sale. */
  occupancyPercent: number | null;
  upcoming: UpcomingDeparture[];
  revenueByRegion: RegionRevenue[];
  revenueSeries: MonthRevenue[];
  todo: DashboardTodo | null;
  /** Next 7 days, confirmed guests under the minimum (open or closed departures). */
  underMinimum: UnderMinimumDeparture[];
  /** The fare-class card; null while seats are not sold by class. */
  fareClasses: FareClassSummary | null;
}

export interface FareClassSummary {
  /** Departures on sale with a class closed by its limit. */
  protectingDepartures: number;
  /** Net tour revenue this month per class, configured classes first. */
  revenueByClass: { code: string; name: string; revenue: number }[];
}

export interface UnderMinimumDeparture {
  departureId: string;
  tourId: string;
  tourCode: string;
  tourTitle: string;
  departureDate: string;
  branchName: string;
  status: string;
  confirmedGuests: number;
  minGuests: number;
  capacity: number;
}

export interface AuditChange {
  field: string;
  old: string | null;
  new: string | null;
}

export interface AuditLog {
  id: string;
  createdAt: string;
  actorName: string;
  action: string;
  entityType: string;
  entityId: string;
  branchName: string | null;
  summary: string;
  changes: AuditChange[];
  actorId: string;
}

export interface StaffAssignment {
  id: string;
  role: string;
  scope: string;
  regionId: string | null;
  regionName: string | null;
  branchId: string | null;
  branchName: string | null;
}

export interface StaffMember {
  userId: string;
  fullName: string;
  email: string;
  assignments: StaffAssignment[];
  accountStatus: "active" | "disabled" | "pending";
}

export interface AssignStaffInput {
  email: string;
  role: string;
  scope: string;
  regionId: string | null;
  branchId: string | null;
}

export interface Paged<T> {
  items: T[];
  total: number;
}
