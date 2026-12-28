import { apiGet, apiPost, apiPut } from "@/lib/api-client";
import {
  bool, invalid, isoDate, isRecord, itemEnvelope, list, listEnvelope, num, optIsoDate, optNum, optStr, str,
  type Row,
} from "@/lib/decode";
import { decodeTourProgram } from "@/lib/booking/tour-program";
import { decodeDepositDetail, decodeOffer, decodePayment } from "@/lib/booking/deposit-decode";
import type {
  BookingChange, BookingContact, BookingCustomer, BookingDetail, BookingInvoice, BookingInvoiceInput, BookingItemStatus,
  BookingStatus, BookingSummary, CancellationQuote, CancellationTier, FlightBookingRequest, HotelBookingRequest,
  PassengerInput, PassengerType, PriceLine, ServiceType, TourBookingRequest, TourFare, TourQuote, TourQuoteRequest,
} from "@/types/booking";

const RESOURCE = "đơn đặt chỗ";
const SERVICE_TYPES: ServiceType[] = ["tour", "hotel", "flight"];
const BOOKING_STATUSES: BookingStatus[] = ["pending", "confirmed", "cancelled", "completed"];
const ITEM_STATUSES: BookingItemStatus[] =
  ["pending", "awaiting_supplier", "awaiting_payment", "confirmed", "cancelled", "completed", "failed"];
const PASSENGER_TYPES: PassengerType[] = ["adult", "child", "infant"];

function oneOf<T extends string>(row: Row, key: string, allowed: readonly T[]): T {
  const value = str(row, key, RESOURCE);
  return (allowed as readonly string[]).includes(value) ? (value as T) : invalid(RESOURCE);
}

function decodeCustomer(value: unknown): BookingCustomer | null {
  if (value === null || value === undefined) return null;
  if (!isRecord(value)) return invalid(RESOURCE);
  return {
    id: str(value, "id", RESOURCE), fullName: str(value, "fullName", RESOURCE),
    email: str(value, "email", RESOURCE), phone: optStr(value, "phone", RESOURCE),
  };
}

export function decodeBookingSummary(row: Row): BookingSummary {
  return {
    id: str(row, "id", RESOURCE),
    code: str(row, "code", RESOURCE),
    serviceType: oneOf(row, "serviceType", SERVICE_TYPES),
    status: oneOf(row, "status", BOOKING_STATUSES),
    itemStatus: oneOf(row, "itemStatus", ITEM_STATUSES),
    title: str(row, "title", RESOURCE),
    subtitle: optStr(row, "subtitle", RESOURCE),
    startDate: optIsoDate(row, "startDate", RESOURCE),
    total: num(row, "total", RESOURCE),
    createdAt: str(row, "createdAt", RESOURCE),
    holdExpiresAt: optStr(row, "holdExpiresAt", RESOURCE),
    customer: decodeCustomer(row.customer),
    departureStatus: optStr(row, "departureStatus", RESOURCE),
    paymentDueAt: optStr(row, "paymentDueAt", RESOURCE),
    payment: decodePayment(row.payment),
  };
}

function decodePriceLine(row: Row): PriceLine {
  return {
    label: str(row, "label", RESOURCE), quantity: num(row, "quantity", RESOURCE),
    unitPrice: num(row, "unitPrice", RESOURCE), amount: num(row, "amount", RESOURCE),
  };
}

function decodePassenger(row: Row): PassengerInput {
  return {
    fullName: str(row, "fullName", RESOURCE),
    passengerType: oneOf(row, "passengerType", PASSENGER_TYPES),
    birthDate: optIsoDate(row, "birthDate", RESOURCE),
    note: optStr(row, "note", RESOURCE),
    id: optStr(row, "id", RESOURCE) ?? undefined,
  };
}

function decodeChange(row: Row): BookingChange {
  return {
    at: str(row, "at", RESOURCE), type: str(row, "type", RESOURCE), summary: str(row, "summary", RESOURCE),
    amountDelta: num(row, "amountDelta", RESOURCE),
  };
}

export function decodeBookingDetail(row: Row): BookingDetail {
  return {
    ...decodeBookingSummary(row),
    endDate: optIsoDate(row, "endDate", RESOURCE),
    subtotal: num(row, "subtotal", RESOURCE),
    discountTotal: num(row, "discountTotal", RESOURCE),
    supplierConfirmationCode: optStr(row, "supplierConfirmationCode", RESOURCE),
    terms: optStr(row, "terms", RESOURCE),
    priceLines: list(row.priceLines, decodePriceLine, RESOURCE),
    passengers: list(row.passengers, decodePassenger, RESOURCE),
    paidAt: optStr(row, "paidAt", RESOURCE),
    canCancel: bool(row, "canCancel", RESOURCE),
    canPay: bool(row, "canPay", RESOURCE),
    canPaySimulated: bool(row, "canPaySimulated", RESOURCE),
    canPaySePay: bool(row, "canPaySePay", RESOURCE),
    cancellationQuote: decodeQuote(row.cancellationQuote),
    nonRefundable: bool(row, "nonRefundable", RESOURCE),
    contact: decodeContact(row.contact),
    invoice: decodeInvoice(row.invoice),
    tourId: optStr(row, "tourId", RESOURCE),
    serverNow: optStr(row, "serverNow", RESOURCE),
    holdMinutes: optNum(row, "holdMinutes", RESOURCE),
    program: decodeTourProgram(row.program),
    changes: row.changes === undefined || row.changes === null ? [] : list(row.changes, decodeChange, RESOURCE),
    fareClassName: optStr(row, "fareClassName", RESOURCE),
    ...decodeDepositDetail(row),
  };
}

function decodeInvoice(value: unknown): BookingInvoice | null {
  if (value === null || value === undefined) return null;
  if (!isRecord(value)) return invalid(RESOURCE);
  return {
    companyName: str(value, "companyName", RESOURCE), taxCode: str(value, "taxCode", RESOURCE),
    address: str(value, "address", RESOURCE), email: str(value, "email", RESOURCE),
    invoiceNumber: optStr(value, "invoiceNumber", RESOURCE), issuedAt: optStr(value, "issuedAt", RESOURCE),
  };
}

/** Sets, changes or (null) withdraws the company invoice details, until staff issued the invoice. */
export async function updateBookingInvoice(id: string, invoice: BookingInvoiceInput | null): Promise<BookingDetail> {
  const body = invoice ?? { companyName: null, taxCode: null, address: null, email: null };
  return itemEnvelope(await apiPut(`/api/bookings/${encodeURIComponent(id)}/invoice`, body), decodeBookingDetail,
    RESOURCE);
}

function decodeContact(value: unknown): BookingContact | null {
  if (value === null || value === undefined) return null;
  if (!isRecord(value)) return invalid(RESOURCE);
  return {
    fullName: str(value, "fullName", RESOURCE), phone: str(value, "phone", RESOURCE),
    email: optStr(value, "email", RESOURCE),
  };
}

function decodeQuote(value: unknown): CancellationQuote | null {
  if (value === null || value === undefined) return null;
  if (!isRecord(value)) return invalid(RESOURCE);
  return {
    daysBeforeDeparture: num(value, "daysBeforeDeparture", RESOURCE),
    feePercent: num(value, "feePercent", RESOURCE),
    fee: num(value, "fee", RESOURCE), refundAmount: num(value, "refundAmount", RESOURCE),
    nonRefundable: bool(value, "nonRefundable", RESOURCE),
  };
}

const detail = (value: unknown) => itemEnvelope(value, decodeBookingDetail, RESOURCE);

export async function createTourBooking(request: TourBookingRequest): Promise<BookingDetail> {
  return detail(await apiPost("/api/bookings/tours", request));
}

export async function createHotelBooking(request: HotelBookingRequest): Promise<BookingDetail> {
  return detail(await apiPost("/api/bookings/hotels", request));
}

export async function createFlightBooking(request: FlightBookingRequest): Promise<BookingDetail> {
  return detail(await apiPost("/api/bookings/flights", request));
}

export async function getMyBookings(signal?: AbortSignal): Promise<BookingSummary[]> {
  return listEnvelope(await apiGet("/api/bookings/me", signal), decodeBookingSummary, RESOURCE);
}

export async function getMyBooking(id: string, signal?: AbortSignal): Promise<BookingDetail> {
  return detail(await apiGet("/api/bookings/" + encodeURIComponent(id), signal));
}

/** Problem JSON code when the refund the customer saw changed before they confirmed (e.g. a day passed). */
export const CANCELLATION_QUOTE_CHANGED = "cancellation_quote_changed";

/** For a paid tour, `expectedRefund` must be the refund shown, so a fee that changed is never charged silently. */
export async function cancelMyBooking(id: string, expectedRefund: number | null): Promise<BookingDetail> {
  return detail(await apiPost(`/api/bookings/${encodeURIComponent(id)}/cancel`, { expectedRefund }));
}

/** The fee table the server charges, for the tour and policy pages. Public. */
export async function getCancellationTiers(signal?: AbortSignal): Promise<CancellationTier[]> {
  return listEnvelope(await apiGet("/api/policies/cancellation", signal), row => ({
    minDaysBefore: num(row, "minDaysBefore", RESOURCE), feePercent: num(row, "feePercent", RESOURCE),
  }), RESOURCE);
}

/** Problem JSON code when a tour hold ran out before payment; the order has been cancelled. */
export const HOLD_EXPIRED = "hold_expired";

/**
 * Simulated payment. The same idempotency key must be reused when retrying one payment attempt, so a
 * timed-out request that actually succeeded is never charged twice.
 */
export async function payBooking(id: string, idempotencyKey: string): Promise<BookingDetail> {
  return detail(await apiPost(`/api/bookings/${encodeURIComponent(id)}/pay`, { idempotencyKey }));
}

/** Prices the order exactly as creating it would; holds no seat and does not use the promotion. */
export async function quoteTourBooking(request: TourQuoteRequest, signal?: AbortSignal): Promise<TourQuote> {
  return itemEnvelope(await apiPost("/api/bookings/tours/quote", request, signal), row => ({
    priceLines: list(row.priceLines, decodePriceLine, RESOURCE), subtotal: num(row, "subtotal", RESOURCE),
    discount: num(row, "discount", RESOURCE), total: num(row, "total", RESOURCE),
    seatsLeft: num(row, "seatsLeft", RESOURCE), deposit: decodeOffer(row.deposit),
    depositRefusal: optStr(row, "depositRefusal", RESOURCE), fare: decodeFare(row.fare),
  }), RESOURCE);
}

/** Error code of the 409 when the class closed (or a cheaper one opened) between the quote and the booking. */
export const FARE_CLASS_CHANGED = "fare_class_changed";

function decodeFare(value: unknown): TourFare | null {
  if (value === null || value === undefined) return null;
  if (!isRecord(value)) return invalid(RESOURCE);
  return {
    code: str(value, "code", RESOURCE), name: str(value, "name", RESOURCE),
    lastPurchaseDate: value.lastPurchaseDate ? isoDate(value, "lastPurchaseDate", RESOURCE) : null,
  };
}

/** Back from SePay: the server asks SePay itself whether the order was paid and returns the order as it now is. */
export async function verifySePayPayment(id: string, signal?: AbortSignal): Promise<BookingDetail> {
  return detail(await apiPost(`/api/bookings/${encodeURIComponent(id)}/pay/sepay/verify`, {}, signal));
}
