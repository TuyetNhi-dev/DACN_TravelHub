import { apiGet, apiPost } from "@/lib/api-client";
import { bool, invalid, itemEnvelope, list, num, optStr, pagedListEnvelope, str, type Row } from "@/lib/decode";
import { query } from "@/services/admin-catalog";
import { decodeBookingSummary } from "@/services/bookings";
import type { Paged } from "@/types/admin";
import type { AccountStatus, AdminCustomerDetail, AdminCustomerSummary } from "@/types/admin-customer";

const R = "khách hàng";
const BASE = "/api/admin/customers";
const STATUSES: readonly AccountStatus[] = ["active", "pending", "disabled"];

export interface CustomerFilter {
  q: string;
  status: AccountStatus | "";
  page: number;
}

/** An unknown status would break the badge lookup, so it fails like any contract drift. */
function status(row: Row): AccountStatus {
  const value = str(row, "status", R);
  return (STATUSES as readonly string[]).includes(value) ? value as AccountStatus : invalid(R);
}

function decodeCustomerSummary(r: Row): AdminCustomerSummary {
  return {
    id: str(r, "id", R), fullName: str(r, "fullName", R), email: str(r, "email", R), phone: optStr(r, "phone", R),
    status: status(r), createdAt: str(r, "createdAt", R), bookingCount: num(r, "bookingCount", R),
    lastBookingAt: optStr(r, "lastBookingAt", R),
  };
}

function decodeCustomerDetail(r: Row): AdminCustomerDetail {
  return {
    id: str(r, "id", R), fullName: str(r, "fullName", R), email: str(r, "email", R), phone: optStr(r, "phone", R),
    status: status(r), createdAt: str(r, "createdAt", R), signsInWithGoogle: bool(r, "signsInWithGoogle", R),
    bookings: list(r.bookings, decodeBookingSummary, R), canLock: bool(r, "canLock", R),
  };
}

export async function getAdminCustomers(filter: CustomerFilter, scope: string, signal?: AbortSignal)
  : Promise<Paged<AdminCustomerSummary>> {
  const url = BASE + query({ scope, ...filter, q: filter.q.trim() });
  return pagedListEnvelope(await apiGet(url, signal), decodeCustomerSummary, R);
}

export async function getAdminCustomer(customerId: string, signal?: AbortSignal): Promise<AdminCustomerDetail> {
  return itemEnvelope(await apiGet(`${BASE}/${encodeURIComponent(customerId)}`, signal), decodeCustomerDetail, R);
}

/** Lock needs a reason; unlock sends one only when given. */
export async function setCustomerLocked(customerId: string, locked: boolean, reason: string)
  : Promise<AdminCustomerDetail> {
  const url = `${BASE}/${encodeURIComponent(customerId)}/${locked ? "lock" : "unlock"}`;
  return itemEnvelope(await apiPost(url, { reason: reason.trim() || null }), decodeCustomerDetail, R);
}
