import { apiGet, apiPost } from "@/lib/api-client";
import { itemEnvelope, listEnvelope, num, pagedListEnvelope, str } from "@/lib/decode";
import { adminActionBody, type AdminAction } from "@/lib/admin/booking-actions";
import { decodeDateChangeOption, type DateChangeOption } from "@/lib/admin/date-change";
import { decodeBookingActivity, decodeRefundQueueItem } from "@/lib/admin/ops-decode";
import { query } from "@/services/admin-catalog";
import { decodeBookingDetail, decodeBookingSummary } from "@/services/bookings";
import type { Paged } from "@/types/admin";
import type {
  BookingActivity, PartialCancelInput, PartialCancelQuote, RefundOutcome, RefundQueueItem, RefundStatus,
} from "@/types/admin-ops";
import type { BookingDetail, BookingItemStatus, BookingSummary, ServiceType } from "@/types/booking";

const RESOURCE = "đơn đặt chỗ";
const BASE = "/api/admin/bookings";

export interface AdminBookingFilter {
  status: BookingItemStatus | "";
  serviceType: ServiceType | "";
  /** Order dates, "yyyy-mm-dd" in Vietnamese time, both inclusive. */
  from: string;
  to: string;
  branchId: string;
  /** Booking code, or part of the customer's name, phone or email. */
  q: string;
  /** "pending": paid orders whose company invoice is still to be issued. */
  invoice?: "pending" | "";
  /** Deposit orders by balance deadline: "due_soon" (≤ 3 days) or "overdue". */
  balance?: "due_soon" | "overdue" | "";
}

export type { AdminAction } from "@/lib/admin/booking-actions";

/** scope: the top-bar choice ("all", "region:SOUTH", "branch:HCM"); the server checks it against the roles. */
export async function getAdminBookings(filter: AdminBookingFilter, scope: string, signal?: AbortSignal)
  : Promise<BookingSummary[]> {
  const url = BASE + query({ scope, ...filter, q: filter.q.trim() });
  return listEnvelope(await apiGet(url, signal), decodeBookingSummary, RESOURCE);
}

export async function getAdminBooking(id: string, signal?: AbortSignal): Promise<BookingDetail> {
  return itemEnvelope(await apiGet(`${BASE}/${encodeURIComponent(id)}`, signal), decodeBookingDetail, RESOURCE);
}

export async function getBookingActivity(id: string, signal?: AbortSignal): Promise<BookingActivity> {
  return itemEnvelope(await apiGet(`${BASE}/${encodeURIComponent(id)}/activity`, signal), decodeBookingActivity,
    RESOURCE);
}

export async function addBookingNote(id: string, text: string): Promise<BookingActivity> {
  return itemEnvelope(await apiPost(`${BASE}/${encodeURIComponent(id)}/notes`, { text }), decodeBookingActivity,
    RESOURCE);
}

/** Branch managers and admins close a pending VNPAY refund (POST …/refunds/{refundId}/resolve). */
export async function resolveRefund(bookingId: string, refundId: string, outcome: RefundOutcome, detail: string)
  : Promise<BookingActivity> {
  const body = outcome === "succeeded" ? { outcome, providerRefundId: detail } : { outcome, reason: detail };
  const url = `${BASE}/${encodeURIComponent(bookingId)}/refunds/${encodeURIComponent(refundId)}/resolve`;
  return itemEnvelope(await apiPost(url, body), decodeBookingActivity, RESOURCE);
}

/** Fee-table quote for removing these travellers from a paid tour order (read-only). */
export async function getPartialCancelQuote(bookingId: string, passengerIds: string[], signal?: AbortSignal)
  : Promise<PartialCancelQuote> {
  const url = `${BASE}/${encodeURIComponent(bookingId)}/partial-cancel/quote`
    + query({ passengerIds: passengerIds.join(",") });
  return itemEnvelope(await apiGet(url, signal), row => ({
    seats: num(row, "seats", RESOURCE), cancelledAmount: num(row, "cancelledAmount", RESOURCE),
    daysBeforeDeparture: num(row, "daysBeforeDeparture", RESOURCE), feePercent: num(row, "feePercent", RESOURCE),
    fee: num(row, "fee", RESOURCE), policyRefund: num(row, "policyRefund", RESOURCE),
  }), RESOURCE);
}

/** "Hủy bớt khách" (branch managers, admins): expectedPolicyRefund is the quote shown, refundAmount the choice. */
export async function partialCancel(bookingId: string, input: PartialCancelInput): Promise<BookingDetail> {
  const value = await apiPost(`${BASE}/${encodeURIComponent(bookingId)}/partial-cancel`,
    { ...input, reason: input.reason.trim() });
  return itemEnvelope(value, decodeBookingDetail, RESOURCE);
}

/** Departures of the same tour a paid order could move to, each with its price, fee and refund (read-only). */
export async function getDateChangeOptions(bookingId: string, signal?: AbortSignal): Promise<DateChangeOption[]> {
  return listEnvelope(await apiGet(`${BASE}/${encodeURIComponent(bookingId)}/date-change/options`, signal),
    decodeDateChangeOption, RESOURCE);
}

/** "Đổi ngày khởi hành": expectedRefund is the refund the screen showed; a different one now is 409. */
export async function changeDate(bookingId: string, departureId: string, expectedRefund: number)
  : Promise<BookingDetail> {
  const value = await apiPost(`${BASE}/${encodeURIComponent(bookingId)}/date-change`,
    { departureId, expectedRefund, refundAmount: expectedRefund });
  return itemEnvelope(value, decodeBookingDetail, RESOURCE);
}

/** "Tạo lại khoản hoàn" for a failed refund (managers): a new pending refund linked to the old one. */
export async function retryRefund(bookingId: string, refundId: string): Promise<BookingActivity> {
  const url = `${BASE}/${encodeURIComponent(bookingId)}/refunds/${encodeURIComponent(refundId)}/retry`;
  return itemEnvelope(await apiPost(url, {}), decodeBookingActivity, RESOURCE);
}

/** <paramref name="input"/>: the partner's code (confirm) or the staff reason (reject, cancel). */
export async function runAdminAction(id: string, action: AdminAction, input = ""): Promise<BookingDetail> {
  const value = await apiPost(`${BASE}/${encodeURIComponent(id)}/${action}`, adminActionBody(action, input));
  return itemEnvelope(value, decodeBookingDetail, RESOURCE);
}

/** Cancels a paid order for its customer and queues the refund (branch managers and admins). */
export async function cancelPaidBooking(id: string, refundAmount: number, reason: string): Promise<BookingDetail> {
  const value = await apiPost(`${BASE}/${encodeURIComponent(id)}/cancel-paid`, { refundAmount, reason: reason.trim() });
  return itemEnvelope(value, decodeBookingDetail, RESOURCE);
}

export interface RefundFilter {
  status: RefundStatus | "";
  page: number;
}

/** Refunds of the orders in the chosen scope, pending ones first. */
export async function getRefundQueue(filter: RefundFilter, scope: string, signal?: AbortSignal)
  : Promise<Paged<RefundQueueItem>> {
  const value = await apiGet("/api/admin/refunds" + query({ scope, ...filter }), signal);
  return pagedListEnvelope(value, decodeRefundQueueItem, RESOURCE);
}

/** Records the VAT invoice issued on the external e-invoice software (paid orders that asked for one). */
export async function markInvoiceIssued(id: string, invoiceNumber: string): Promise<BookingDetail> {
  const value = await apiPost(`${BASE}/${encodeURIComponent(id)}/invoice`, { invoiceNumber: invoiceNumber.trim() });
  return itemEnvelope(value, decodeBookingDetail, RESOURCE);
}

/** ADMIN only: emails this tour order's departure reminder to the admin's own address; returns that address. */
export async function sendReminderPreview(id: string): Promise<string> {
  const value = await apiPost(`${BASE}/${encodeURIComponent(id)}/reminder-preview`, {});
  return itemEnvelope(value, row => str(row, "sentTo", RESOURCE), RESOURCE);
}
