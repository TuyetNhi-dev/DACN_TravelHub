import type { TourProgram } from "@/lib/booking/tour-program";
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
  /** Optional special need (diet, allergy, health): sensitive, at most MAX_PASSENGER_NOTE_LENGTH characters. */
  note?: string | null;
  /** Set on travellers read back from an order; staff pick them by it ("Hủy bớt khách"). */
  id?: string;
}

/** One change after booking (booking_changes): partial cancellation or date change. */
export interface BookingChange {
  at: string;
  type: string;
  summary: string;
  /** Money returned to the customer is negative. */
  amountDelta: number;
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
  /** Tours: the departure's status (guaranteed, in_progress, completed…); null otherwise or from an older API. */
  departureStatus: string | null;
  /** Hotels and ordinary flights confirmed by the partner: pay before this UTC instant; null otherwise. */
  paymentDueAt: string | null;
  /** Plan, collected, still owed and its deadline; null from an older API (then read as paid in full). */
  payment: BookingPayment | null;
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

/** POST /api/bookings/tours/quote: what the order would cost now, priced by the server like the order itself. */
export interface TourQuote {
  priceLines: PriceLine[];
  subtotal: number;
  discount: number;
  total: number;
  /** Free seats on the departure now. */
  seatsLeft: number;
  /** Set when "Đặt cọc" is offered; null otherwise (see depositRefusal). */
  deposit: DepositOffer | null;
  depositRefusal: string | null;
  /** The fare class this party gets now; null when seats are not sold by class. */
  fare: TourFare | null;
}

/** A fare class as the quote names it ("Siêu tiết kiệm · bán đến 12/01"). */
export interface TourFare {
  code: string;
  name: string;
  lastPurchaseDate: string | null;
}

export interface TourQuoteRequest {
  departureId: string;
  adultCount: number;
  childCount: number;
  infantCount: number;
  promotionCode: string | null;
}

export interface CancellationTier {
  minDaysBefore: number;
  feePercent: number;
}

export interface BookingDetail extends BookingSummary {
  /** Tours: the fare class bought ("Tiêu chuẩn" for orders before fare classes); null otherwise. */
  fareClassName?: string | null;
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
  /** canPay and the server allows simulated payment (off outside Development). */
  canPaySimulated: boolean;
  /** Full payment due and SePay configured on the server; false hides the SePay button (deposits never use it). */
  canPaySePay: boolean;
  /** Set only when cancelling costs a fee (a paid tour); the cancel request must echo its refund. */
  cancellationQuote: CancellationQuote | null;
  /** Ordered at a "giá ưu đãi, không hoàn hủy" rate. */
  nonRefundable: boolean;
  /** Set when the order was booked for someone else (đặt hộ). */
  contact: BookingContact | null;
  /** Company VAT invoice asked for on this order, and its number once staff issued it. */
  invoice: BookingInvoice | null;
  /** The booked tour, for "Đặt lại" after the hold ran out; null for hotels and flights. */
  tourId: string | null;
  /** Server clock (UTC) when the order was read: the payment countdown follows it, not the device clock. */
  serverNow: string | null;
  /** Hold length (minutes) for orders that hold seats, from the server setting; null otherwise. */
  holdMinutes: number | null;
  /** Tours: the program sold with the order (or today's on older orders); null otherwise. */
  program: TourProgram | null;
  /** Changes after booking ("Lịch sử thay đổi"); empty from an older API. */
  changes: BookingChange[];
  /** A confirmed deposit order still owing before its deadline: "Thanh toán phần còn lại". */
  canPayBalance: boolean;
  /** What the next payment asks for (deposit, total or balance); null when nothing is due. */
  amountDueNow: number | null;
  /** Every payment of the order (staff reads only); empty for customers. */
  payments: PaymentRecord[];
}

/** Company details for a VAT invoice (doanh nghiệp only). */
export interface BookingInvoiceInput {
  companyName: string;
  taxCode: string;
  address: string;
  email: string;
}

export interface BookingInvoice extends BookingInvoiceInput {
  /** Set by staff once issued; from then on the customer can no longer change the details. */
  invoiceNumber: string | null;
  issuedAt: string | null;
}

/** Đặt hộ: who SàiHành contacts about the order; null = the account holder. Email is optional. */
export interface BookingContactInput {
  fullName: string;
  phone: string;
  email: string | null;
}

/** The contact stored on an order booked for someone else (phone normalised by the server). */
export type BookingContact = BookingContactInput;

export interface TourBookingRequest {
  departureId: string;
  adultCount: number;
  childCount: number;
  /** Infants take no seat; each one needs a birth date in `passengers`. */
  infantCount: number;
  passengers: PassengerInput[];
  contact: BookingContactInput | null;
  /** Mã giảm giá checked with "Áp dụng"; the server checks it again. */
  promotionCode?: string | null;
  invoice?: BookingInvoiceInput | null;
  /** "deposit" asks for the deposit (refused with 400 when not allowed); default "full". */
  paymentPlan?: PaymentPlan;
  /** The class the quote showed; another class now answers 409 fare_class_changed with the new price. */
  fareClass?: string | null;
}

export interface HotelBookingRequest {
  roomTypeId: string;
  checkIn: string;
  checkOut: string;
  roomCount: number;
  guestCount: number;
  leadGuestName: string;
  contact: BookingContactInput | null;
  promotionCode?: string | null;
  invoice?: BookingInvoiceInput | null;
}

export interface FlightBookingRequest {
  offerId: string;
  passengers: PassengerInput[];
  contact: BookingContactInput | null;
  promotionCode?: string | null;
  invoice?: BookingInvoiceInput | null;
}

export type PaymentPlan = "full" | "deposit";
export type PaymentPurpose = "full" | "deposit" | "balance";

/** How an order is paid (mirrors BookingPaymentDto, migration 032). */
export interface BookingPayment {
  plan: PaymentPlan;
  depositAmount: number | null;
  /** Collected less refunds. */
  amountPaid: number;
  /** Still owed; 0 when paid in full. */
  balanceDue: number;
  /** UTC instant the balance becomes overdue (00:00 the day after the due day, Vietnam time). */
  balanceDueAt: string | null;
  /** The order's value after changes; null = the booked total. */
  orderValue: number | null;
}

/** One payment of the order (admin order page). */
export interface PaymentRecord {
  id: string;
  provider: string;
  purpose: PaymentPurpose;
  amount: number;
  status: string;
  paidAt: string | null;
  createdAt: string;
}

/** Offered by the quote when the departure allows a deposit. */
export interface DepositOffer {
  amount: number;
  balance: number;
  /** Last Vietnam day to pay the rest. */
  balanceDueDate: string;
}
