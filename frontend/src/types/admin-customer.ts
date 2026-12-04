/** Customer screens of the back office (AdminCustomerDtos on the server). */
import type { BookingSummary } from "@/types/booking";

/** users.status: pending = e-mail not confirmed yet, disabled = locked by an admin. */
export type AccountStatus = "active" | "pending" | "disabled";

export interface AdminCustomerSummary {
  id: string;
  fullName: string;
  email: string;
  phone: string | null;
  status: AccountStatus;
  /** UTC instants. */
  createdAt: string;
  /** Counted inside the chosen scope only. */
  bookingCount: number;
  lastBookingAt: string | null;
}

export interface AdminCustomerDetail {
  id: string;
  fullName: string;
  email: string;
  phone: string | null;
  status: AccountStatus;
  createdAt: string;
  signsInWithGoogle: boolean;
  /** Orders inside the operator's scope, newest first. */
  bookings: BookingSummary[];
  /** Admins only. */
  canLock: boolean;
}
