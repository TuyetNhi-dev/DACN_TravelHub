/** Pure rules of the admin departure screens. Limits mirror DepartureRules; the server checks them again. */
import { CHECKED, toTerms, type TermsForm } from "@/lib/admin/forms";
import { formatCurrency, formatDate } from "@/lib/format";
import { DEFAULT_SALES_CLOSE_DAYS } from "@/lib/tours/sellable";
import type {
  AdminDeparture, AdminTourDetail, BulkResult, DepartureStatus, DepartureTerms, Manifest,
} from "@/types/admin-catalog";

/** Mirrors AdminDepartureService.DefaultPageSize. */
export const DEPARTURE_PAGE_SIZE = 30;
export const MAX_CAPACITY = 500;
const DEFAULT_CAPACITY = "30";
const DEFAULT_MIN_GUESTS = "10";

export const DEPARTURES_HREF = "/admin/departures";
export const departuresOfTourHref = (tourId: string) => `${DEPARTURES_HREF}?tourId=${encodeURIComponent(tourId)}`;

export const departurePageCount = (total: number) => Math.max(1, Math.ceil(total / DEPARTURE_PAGE_SIZE));

export const manifestHref = (departureId: string) =>
  `${DEPARTURES_HREF}/${encodeURIComponent(departureId)}/manifest`;

/** booking_passengers.passenger_type, as shown to staff on the group list. */
const PASSENGER_TYPES: Record<string, string> = { adult: "Người lớn", child: "Trẻ em", infant: "Em bé" };
export const passengerTypeLabel = (type: string) => PASSENGER_TYPES[type] ?? type;

/** Tour orders are paid once confirmed (ManifestExcel uses the same words). */
const PAID_STATUSES = new Set(["confirmed", "completed"]);
const PAYMENT_LABELS: Record<string, string> = {
  pending: "Chưa thanh toán (đang giữ chỗ)", awaiting_supplier: "Chờ đối tác", awaiting_payment: "Chờ thanh toán",
  confirmed: "Đã thanh toán", completed: "Đã thanh toán",
};
export const paymentStatusLabel = (status: string) => PAYMENT_LABELS[status] ?? status;
export const isPaid = (status: string) => PAID_STATUSES.has(status);

export interface ManifestSummary {
  guests: number;
  adults: number;
  children: number;
  infants: number;
  bookings: number;
  /** Orders already paid (confirmed or completed) against those still holding seats unpaid. */
  paidBookings: number;
  belowMinimum: boolean;
  /** Seats held without an order on this list (e.g. sold outside the system); shown so the counts add up. */
  heldOutsideList: number;
}

export function manifestSummary(manifest: Manifest): ManifestSummary {
  const { departure, bookings, totalGuests } = manifest;
  return {
    guests: totalGuests,
    adults: bookings.reduce((sum, b) => sum + b.adults, 0),
    children: bookings.reduce((sum, b) => sum + b.children, 0),
    infants: bookings.reduce((sum, b) => sum + b.infants, 0),
    bookings: bookings.length,
    paidBookings: bookings.filter(b => PAID_STATUSES.has(b.status)).length,
    belowMinimum: departure.reservedSeats < departure.minGuests,
    heldOutsideList: Math.max(0, departure.reservedSeats - totalGuests),
  };
}

/** A new departure starts from the tour's branch and "giá từ"; staff adjust before saving. */
export function newTermsForm(tour: AdminTourDetail): TermsForm {
  return {
    departureLocationId: "", operatingBranchId: tour.branchId, capacity: DEFAULT_CAPACITY,
    minGuests: DEFAULT_MIN_GUESTS, adultPrice: String(tour.basePrice), childPrice: "", infantPrice: "",
    isNonRefundable: "", salesCloseDays: String(DEFAULT_SALES_CLOSE_DAYS),
  };
}

export function termsFormFrom(departure: AdminDeparture): TermsForm {
  return {
    departureLocationId: departure.departureLocationId, operatingBranchId: departure.branchId,
    capacity: String(departure.capacity), minGuests: String(departure.minGuests),
    adultPrice: String(departure.adultPrice),
    childPrice: departure.childPrice === null ? "" : String(departure.childPrice),
    infantPrice: departure.infantPrice === null ? "" : String(departure.infantPrice),
    isNonRefundable: departure.isNonRefundable ? CHECKED : "",
    salesCloseDays: String(departure.salesCloseDays ?? DEFAULT_SALES_CLOSE_DAYS),
  };
}

/** PUT /departures/{id} cannot move the departure point, so it is left out. */
export function toUpdateTerms(form: TermsForm): Omit<DepartureTerms, "departureLocationId"> {
  const terms = toTerms(form);
  return {
    operatingBranchId: terms.operatingBranchId, capacity: terms.capacity, minGuests: terms.minGuests,
    adultPrice: terms.adultPrice, childPrice: terms.childPrice, infantPrice: terms.infantPrice,
    isNonRefundable: terms.isNonRefundable, salesCloseDays: terms.salesCloseDays,
  };
}

export interface StatusAction {
  status: DepartureStatus;
  label: string;
  /** Cancelling (and guaranteeing below the minimum) asks for a reason. */
  needsReason: boolean;
}

/** DepartureStatus.Next on the server; completed and cancelled are final. */
const NEXT: Record<DepartureStatus, DepartureStatus[]> = {
  open: ["closed", "guaranteed", "cancelled"],
  closed: ["open", "guaranteed", "in_progress", "cancelled"],
  guaranteed: ["closed", "in_progress", "cancelled"],
  in_progress: ["completed"],
  completed: [],
  cancelled: [],
};

const ACTION_LABELS: Record<DepartureStatus, string> = {
  open: "Mở bán", closed: "Chốt danh sách / Ngừng bán", guaranteed: "Đảm bảo khởi hành",
  in_progress: "Bắt đầu chuyến", completed: "Hoàn thành", cancelled: "Hủy chuyến",
};

/** Same as DepartureStatus.Editable: once the trip has started (or ended, or was cancelled) its terms are fixed. */
const EDITABLE: readonly DepartureStatus[] = ["open", "closed", "guaranteed"];

export function isEditable(departure: AdminDeparture): boolean {
  return EDITABLE.includes(departure.status);
}

/** Paid guests (confirmed orders, not seats still on hold) are what the minimum is measured against. */
function guaranteeAction(departure: AdminDeparture): StatusAction {
  const paid = departure.paidGuests ?? 0;
  return {
    status: "guaranteed", label: `${ACTION_LABELS.guaranteed} (${paid}/${departure.minGuests} khách đã thanh toán)`,
    needsReason: paid < departure.minGuests,
  };
}

/**
 * Same checks as DepartureRules.CheckTransition: dates decide whether a sale reopens or a trip starts/ends;
 * cancelling, and guaranteeing below the minimum, need a reason.
 */
export function departureActions(departure: AdminDeparture, today: string): StatusAction[] {
  return NEXT[departure.status].filter(next => {
    if (next === "open") return departure.departureDate > today;
    if (next === "in_progress") return departure.departureDate <= today;
    if (next === "completed") return departure.returnDate <= today;
    return true;
  }).map(status => status === "guaranteed" ? guaranteeAction(departure)
    : { status, label: ACTION_LABELS[status], needsReason: status === "cancelled" });
}

export type StatusToggle = StatusAction;

/**
 * Same check as DepartureRules.MeetingChanged: a new (or cleared) meeting point or time on a departure with paid
 * orders is emailed to each of them once saved, so the edit form says so first.
 */
export function meetingChangeWarning(departure: AdminDeparture, meeting: { point: string; time: string })
  : string | null {
  const changed = (meeting.point.trim() || null) !== departure.meetingPoint
    || (meeting.time || null) !== departure.meetingTime;
  if (!changed || departure.paidBookings === 0) return null;
  return `Sẽ gửi thông báo cho ${departure.paidBookings} khách đã thanh toán.`;
}

export const statusToggleFor = departureActions;

/** Filters of /admin/departures as they appear in the URL. */
export const DEPARTURE_FILTER_DEFAULTS = {
  view: "calendar", month: "", tourId: "", branchId: "", status: "", from: "", to: "", page: 1,
};

/** Default surcharge suggested on public holidays; staff can change or remove it before saving. */
export const HOLIDAY_SURCHARGE_PERCENT = 20;
const PRICE_ROUNDING = 10_000;
const MS_PER_DAY = 86_400_000;

export interface BulkPreviewRow {
  date: string;
  /** Official holidays the trip touches (departure to return day). */
  holidays: string[];
  adultPrice: number;
  childPrice: number | null;
  infantPrice: number | null;
}

/** Adds a percentage and rounds to the nearest 10.000 đ, as prices are shown to customers. */
export function withSurcharge(price: number, percent: number): number {
  return Math.round((price * (100 + percent)) / 100 / PRICE_ROUNDING) * PRICE_ROUNDING;
}

/**
 * The dates a weekly rule will create, each with the price it will get: trips touching an official holiday get
 * the surcharge (when percent > 0), the others keep the base price.
 */
export function bulkPreview(dates: string[], durationDays: number, terms: DepartureTerms, percent: number,
  holidaysOf: (from: string, to: string) => string[]): BulkPreviewRow[] {
  return dates.map(date => {
    const holidays = holidaysOf(date, addDaysIso(date, Math.max(1, durationDays) - 1));
    const surcharged = holidays.length > 0 && percent > 0;
    return {
      date, holidays,
      adultPrice: surcharged ? withSurcharge(terms.adultPrice, percent) : terms.adultPrice,
      childPrice: surchargedOrNull(terms.childPrice, surcharged, percent),
      infantPrice: surchargedOrNull(terms.infantPrice, surcharged, percent),
    };
  });
}

/**
 * Holiday dates are created one by one first, with their surcharged price; the weekly request that follows skips
 * dates that already have a departure (server rule), so it only fills the ordinary dates at the base price.
 */
export function surchargedDates(rows: BulkPreviewRow[], terms: DepartureTerms): BulkPreviewRow[] {
  return rows.filter(row => row.adultPrice !== terms.adultPrice || row.childPrice !== terms.childPrice
    || row.infantPrice !== terms.infantPrice);
}

function surchargedOrNull(price: number | null, surcharged: boolean, percent: number): number | null {
  return surcharged && price !== null ? withSurcharge(price, percent) : price;
}

function addDaysIso(date: string, days: number): string {
  return new Date(Date.parse(date + "T00:00:00Z") + days * MS_PER_DAY).toISOString().slice(0, 10);
}

/** "Còn 5 / 30 chỗ" style line, flagged when the group is still below its minimum size. */
export function seatSummary(departure: AdminDeparture): { text: string; belowMinimum: boolean } {
  return {
    text: `${departure.reservedSeats} / ${departure.capacity} chỗ đã đặt`,
    belowMinimum: departure.reservedSeats < departure.minGuests,
  };
}

export function bulkResultMessage(result: BulkResult): string {
  const created = `Đã tạo ${result.created} lịch khởi hành.`;
  if (result.skippedDates.length === 0) return created;
  return `${created} Bỏ qua ${result.skippedDates.length} ngày đã có lịch: `
    + result.skippedDates.map(formatDate).join(", ") + ".";
}

/**
 * Asked before the company cancels a departure: every unpaid hold is cancelled and every paid order is cancelled
 * with a 100% refund (DepartureCancellation on the server), so the operator sees what that costs first.
 */
export function departureCancelWarning(departure: AdminDeparture): string {
  const unpaid = departure.activeBookings - departure.paidBookings;
  if (departure.activeBookings === 0) return "Hủy chuyến này? Chuyến chưa có đơn nào.";
  return `Hủy chuyến này? ${departure.activeBookings} đơn sẽ bị hủy: ${departure.paidBookings} đơn đã thanh toán `
    + `được hoàn 100% (tổng ${formatCurrency(departure.paidTotal)}), ${unpaid} đơn chưa thanh toán bị hủy giữ chỗ.`;
}
