import type {
  BookingDetail, BookingItemStatus, BookingSummary, PassengerInput, PassengerType, ServiceType,
} from "@/types/booking";

export const MAX_TOUR_TRAVELERS = 20;
const MIN_NAME_LENGTH = 2;
const MAX_NAME_LENGTH = 160;

export const SERVICE_LABELS: Record<ServiceType, string> = {
  tour: "Tour trọn gói",
  hotel: "Khách sạn",
  flight: "Vé máy bay",
};

export const PASSENGER_LABELS: Record<PassengerType, string> = {
  adult: "Người lớn", child: "Trẻ em", infant: "Em bé",
};
/** Same as BookingLimits.InfantMaxAgeYears: an infant is under this age on the departure date. */
export const INFANT_MAX_AGE_YEARS = 2;
/** Same limit as BookingLimits.MaxPassengerNoteLength (booking_passengers.note). */
export const MAX_PASSENGER_NOTE_LENGTH = 200;

export type StatusTone = "info" | "warning" | "success" | "danger" | "neutral";

/** Customer-facing wording: partner quotes are never presented as confirmed until they are. */
export const ITEM_STATUS: Record<BookingItemStatus, { label: string; tone: StatusTone; hint: string }> = {
  pending: {
    label: "Đang giữ chỗ, chờ thanh toán", tone: "info",
    hint: "Chỗ chỉ được giữ trong thời gian đếm ngược. Thanh toán trước khi hết giờ để xác nhận đơn.",
  },
  awaiting_supplier: {
    label: "Chờ đối tác xác nhận", tone: "warning",
    hint: "Giá hợp đồng đã ghi trên đơn. Đơn chỉ có hiệu lực khi đối tác xác nhận còn chỗ.",
  },
  awaiting_payment: {
    label: "Chờ thanh toán", tone: "info",
    hint: "Đối tác đã xác nhận còn chỗ. Vui lòng thanh toán để hoàn tất đơn.",
  },
  confirmed: { label: "Đã xác nhận", tone: "success", hint: "Dịch vụ đã được xác nhận." },
  completed: { label: "Đã hoàn thành", tone: "neutral", hint: "Dịch vụ đã sử dụng xong." },
  cancelled: { label: "Đã hủy", tone: "danger", hint: "Đơn đã hủy, chỗ giữ (nếu có) đã được trả lại." },
  failed: { label: "Đối tác từ chối", tone: "danger", hint: "Đối tác không còn chỗ ở mức giá này." },
};

export const ITEM_STATUS_OPTIONS = Object.entries(ITEM_STATUS)
  .map(([value, meta]) => ({ value: value as BookingItemStatus, label: meta.label }));

export function itemStatusMeta(status: string) {
  return ITEM_STATUS[status as BookingItemStatus] ?? { label: status, tone: "neutral" as const, hint: "" };
}

/**
 * Mirrors BookingLifecycle.HoldsSeats: tours, and flight deals (orders with a hold deadline), hold seats until
 * the payment deadline; hotels and ordinary flight quotes wait for the partner instead.
 */
export function holdsSeats(booking: Pick<BookingSummary, "serviceType" | "holdExpiresAt">): boolean {
  return booking.serviceType === "tour" || booking.holdExpiresAt !== null;
}

/** TOUR_CHECKOUT_STEPS (components/ui/Steps): Chọn tour, Điền thông tin, Xác nhận, Thanh toán, Hoàn tất. */
const TOUR_CHECKOUT_STEP_COUNT = 5;
const PAYMENT_STEP = 3;

/**
 * Index into the tour checkout steps (0 chọn tour … 4 hoàn tất; 5 = all done); null when the bar does not apply.
 * Flight deals also hold seats, but the step labels and trust notes speak of tours, so only tours get them.
 */
export function tourCheckoutStep(
  booking: Pick<BookingDetail, "serviceType" | "status" | "paidAt" | "canPay">,
): number | null {
  if (booking.serviceType !== "tour" || booking.status === "cancelled") return null;
  // Paid: every step is done, "Hoàn tất" included. Unpaid: "Thanh toán" (after "Xác nhận", which created it).
  if (booking.paidAt !== null || booking.status === "confirmed" || booking.status === "completed") {
    return TOUR_CHECKOUT_STEP_COUNT;
  }
  return booking.canPay ? PAYMENT_STEP : PAYMENT_STEP - 1;
}

function blankPassengers(passengerType: PassengerType, count: number): PassengerInput[] {
  return Array.from({ length: Math.max(0, count) }, () => ({ fullName: "", passengerType, birthDate: null }));
}

/** The green line after "Xác nhận & thanh toán" (?created=1); a reload after paying no longer asks to pay. */
export function createdNoticeText(
  booking: Pick<BookingDetail, "code" | "serviceType" | "holdExpiresAt" | "status" | "paidAt">,
): string {
  if (booking.paidAt !== null || booking.status === "confirmed" || booking.status === "completed") {
    return `Đơn ${booking.code} đã được thanh toán và xác nhận.`;
  }
  return holdsSeats(booking)
    ? `Đã tạo đơn ${booking.code} — thanh toán để xác nhận.`
    : `Đã tạo đơn ${booking.code} — yêu cầu đã được gửi tới đối tác; chúng tôi sẽ báo lại khi có xác nhận.`;
}

/** The payment line of the printed confirmation ("In phiếu xác nhận"). */
export function paymentStatusText(booking: Pick<BookingDetail, "paidAt" | "itemStatus">, paidAtLabel: string | null):
  string {
  if (booking.paidAt !== null) return `Đã thanh toán lúc ${paidAtLabel ?? booking.paidAt}`;
  if (booking.itemStatus === "cancelled" || booking.itemStatus === "failed") return "Đơn đã hủy, chưa thanh toán";
  return "Chưa thanh toán";
}

export function emptyPassengers(adults: number, children: number, infants = 0): PassengerInput[] {
  return [...blankPassengers("adult", adults), ...blankPassengers("child", children),
    ...blankPassengers("infant", infants)];
}

/** Keeps names already typed when the traveller counts change. */
export function resizePassengers(current: PassengerInput[], adults: number, children: number,
  infants = 0): PassengerInput[] {
  const pick = (type: PassengerType, count: number) => {
    const existing = current.filter(passenger => passenger.passengerType === type).slice(0, count);
    return [...existing, ...blankPassengers(type, count - existing.length)];
  };
  return [...pick("adult", adults), ...pick("child", children), ...pick("infant", infants)];
}

export function nameIssue(name: string): string | null {
  const length = name.trim().length;
  return length < MIN_NAME_LENGTH || length > MAX_NAME_LENGTH ? "Họ tên cần từ 2 đến 160 ký tự." : null;
}

export function passengersIssue(passengers: PassengerInput[]): string | null {
  const index = passengers.findIndex(passenger => nameIssue(passenger.fullName));
  if (index >= 0) return `Vui lòng nhập họ tên hợp lệ cho khách thứ ${index + 1}.`;
  const long = passengers.findIndex(passenger => (passenger.note?.trim().length ?? 0) > MAX_PASSENGER_NOTE_LENGTH);
  return long < 0 ? null : `Ghi chú của khách thứ ${long + 1} tối đa ${MAX_PASSENGER_NOTE_LENGTH} ký tự.`;
}

/**
 * Mirrors BookingRequestValidator.TourInfants so the customer learns before submitting: every infant needs a birth
 * date, no later than today and less than two years before the departure date. Dates are "yyyy-mm-dd", so plain
 * string comparison orders them.
 */
export function infantBirthIssue(passengers: PassengerInput[], departureDate: string, today: string): string | null {
  const [year, rest] = [Number(departureDate.slice(0, 4)), departureDate.slice(4)];
  const turnsTwo = `${year - INFANT_MAX_AGE_YEARS}${rest}`;
  const index = passengers.findIndex(passenger => passenger.passengerType === "infant"
    && (passenger.birthDate === null || passenger.birthDate <= turnsTwo || passenger.birthDate > today));
  return index < 0 ? null
    : `Khách thứ ${index + 1} là em bé: cần ngày sinh, và bé phải dưới ${INFANT_MAX_AGE_YEARS} tuổi `
      + "vào ngày khởi hành.";
}

export function trimPassengers(passengers: PassengerInput[]): PassengerInput[] {
  return passengers.map(passenger => ({
    ...passenger, fullName: passenger.fullName.trim(), note: passenger.note?.trim() || null,
  }));
}
