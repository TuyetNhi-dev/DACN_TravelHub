/** Mirrors TravelHub.Api.Features.Bookings DTOs. */
export type ServiceType = "tour" | "hotel" | "flight";

export type BookingStatus = "pending" | "confirmed" | "cancelled" | "completed";

export type BookingItemStatus =
  | "pending"
  | "awaiting_supplier"
  | "awaiting_payment"
  | "confirmed"
  | "cancelled"
  | "completed"
  | "failed";

/** Infants (under 2 on the departure date) only exist on tours; flights take adults and children. */
export type PassengerType = "adult" | "child" | "infant";

export interface PassengerInput {
  fullName: string;
  passengerType: PassengerType;
  birthDate: string | null;
}

export interface BookingCustomer {
  id: string;
  fullName: string;
  email: string;
  phone: string | null;
}

export interface BookingSummary {
  id: string;
  code: string;
  serviceType: ServiceType;
  status: BookingStatus;
  itemStatus: BookingItemStatus;
  title: string;
  subtitle: string | null;
  startDate: string | null;
  total: number;
  createdAt: string;
  /** UTC instant when an unpaid tour hold is released; null for hotels, flights and paid orders. */
  holdExpiresAt: string | null;
  customer: BookingCustomer | null;
}

export interface PriceLine {
  label: string;
  quantity: number;
  unitPrice: number;
  amount: number;
}

/** What cancelling a paid tour now would cost (mirrors CancellationQuoteDto); computed by the server. */
export interface CancellationQuote {
  daysBeforeDeparture: number;
  feePercent: number;
  fee: number;
  refundAmount: number;
  /** Promotional departure: cancelling is allowed but refunds nothing. */
  nonRefundable: boolean;
}

export interface CancellationTier {
  minDaysBefore: number;
  feePercent: number;
}

export interface BookingDetail extends BookingSummary {
  endDate: string | null;
  subtotal: number;
  discountTotal: number;
  supplierConfirmationCode: string | null;
  terms: string | null;
  priceLines: PriceLine[];
  passengers: PassengerInput[];
  paidAt: string | null;
  canCancel: boolean;
  canPay: boolean;
  /** Set only when cancelling costs a fee (a paid tour); the cancel request must echo its refund. */
  cancellationQuote: CancellationQuote | null;
  /** Ordered at a "giá ưu đãi, không hoàn hủy" rate. */
  nonRefundable: boolean;
}

export interface TourBookingRequest {
  departureId: string;
  adultCount: number;
  childCount: number;
  /** Infants take no seat; each one needs a birth date in `passengers`. */
  infantCount: number;
  passengers: PassengerInput[];
}

export interface HotelBookingRequest {
  roomTypeId: string;
  checkIn: string;
  checkOut: string;
  roomCount: number;
  guestCount: number;
  leadGuestName: string;
}

export interface FlightBookingRequest {
  offerId: string;
  passengers: PassengerInput[];
}
