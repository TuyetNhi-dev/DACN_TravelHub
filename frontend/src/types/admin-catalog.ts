import type { DepartureForecast } from "@/types/admin-forecast";

/** Admin catalog: tours, departures and the departure manifest (services/admin-catalog.ts). */

export type TourStatus = "draft" | "published" | "paused" | "archived";

export interface AdminTourSummary {
  id: string;
  code: string;
  title: string;
  destination: string;
  branchId: string;
  branchName: string;
  status: TourStatus;
  durationDays: number;
  durationNights: number;
  basePrice: number;
  upcomingDepartures: number;
  imageCount: number;
  canEdit: boolean;
  categoryName: string | null;
  thumbnailUrl: string | null;
}

export interface TourImageInput {
  url: string;
  altText: string | null;
}

export interface ItineraryDay {
  dayNumber: number;
  title: string;
  description: string | null;
}

export type InclusionType = "hotel" | "flight" | "transport" | "meal" | "guide" | "ticket" | "other";

export interface Inclusion {
  serviceType: InclusionType;
  description: string;
  isIncluded: boolean;
}

export interface AdminTourDetail {
  id: string;
  code: string;
  title: string;
  destinationId: string;
  categoryId: string | null;
  branchId: string;
  durationDays: number;
  durationNights: number;
  basePrice: number;
  description: string | null;
  status: TourStatus;
  images: TourImageInput[];
  itinerary: ItineraryDay[];
  inclusions: Inclusion[];
  canEdit: boolean;
  cancellationPolicy: string | null;
  travelNotes: string | null;
}

export interface SaveTourInput {
  code: string;
  title: string;
  destinationId: string;
  categoryId: string | null;
  operatingBranchId: string;
  durationDays: number;
  durationNights: number;
  basePrice: number;
  description: string | null;
  cancellationPolicy: string | null;
  travelNotes: string | null;
}

/** Life of a departure (migration 016); only "open" is bookable on the customer site. */
export type DepartureStatus = "open" | "closed" | "guaranteed" | "in_progress" | "completed" | "cancelled";

export interface AdminDeparture {
  id: string;
  tourId: string;
  tourCode: string;
  tourTitle: string;
  branchId: string;
  branchName: string;
  departureLocationId: string;
  departureFrom: string;
  departureDate: string;
  returnDate: string;
  capacity: number;
  reservedSeats: number;
  minGuests: number;
  adultPrice: number;
  childPrice: number | null;
  /** Null when the departure takes no infants. */
  infantPrice: number | null;
  /** Promotional departure: customers may cancel but get no refund. */
  isNonRefundable: boolean;
  /** Days before departure when sales close (migration 026). */
  salesCloseDays: number;
  status: DepartureStatus;
  canEdit: boolean;
  /** Orders still holding seats; shown before a cancellation. */
  activeBookings: number;
  /** Paid orders that a cancellation refunds in full, and what that costs. */
  paidBookings: number;
  paidTotal: number;
  /** Adults and children of paid (confirmed) orders: what "Đảm bảo khởi hành" is measured against. */
  paidGuests?: number;
  cancelReason: string | null;
  /** Where and when the group meets ("HH:mm", Vietnam time); used by the reminder email. */
  meetingPoint: string | null;
  meetingTime: string | null;
  /** Latest demand forecast; null until the forecast job has run for it. */
  forecast?: DepartureForecast | null;
  /** A fare class is closed by its limit ("Đang giữ chỗ cho giá cao"); false while classes are off. */
  protectingHighFares?: boolean;
}

/** Sent with PUT /departures/{id}; empty clears it. */
export interface DepartureMeeting {
  meetingPoint: string | null;
  meetingTime: string | null;
}

export interface DepartureTerms {
  departureLocationId: string;
  operatingBranchId: string;
  capacity: number;
  minGuests: number;
  adultPrice: number;
  childPrice: number | null;
  infantPrice: number | null;
  isNonRefundable: boolean;
  /** Days before departure when sales close (0–30, default 2). */
  salesCloseDays: number;
}

export interface BulkResult {
  created: number;
  skippedDates: string[];
}

export interface ManifestPassenger {
  fullName: string;
  type: string;
  birthDate: string | null;
  /** Special need typed by the customer (sensitive: staff of this departure only). */
  note: string | null;
}

export interface ManifestBooking {
  bookingId: string;
  code: string;
  status: string;
  contactName: string;
  contactPhone: string | null;
  contactEmail: string;
  adults: number;
  children: number;
  /** No seat; not part of Manifest.totalGuests. */
  infants: number;
  passengers: ManifestPassenger[];
}

export interface Manifest {
  departure: AdminDeparture;
  bookings: ManifestBooking[];
  totalGuests: number;
}
