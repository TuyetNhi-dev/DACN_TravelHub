/** Seats-on-hold wording and countdown maths. Minutes come from the API (Booking:TourHoldMinutes), never typed. */

/** At or under this many seconds the countdown turns to a warning. */
export const HOLD_WARNING_SECONDS = 120;
const MS_PER_SECOND = 1000;

export function holdRuleText(minutes: number): string {
  return `Bấm "Xác nhận & thanh toán" là đơn được tạo và chỗ được giữ ${minutes} phút để bạn thanh toán; quá `
    + "thời gian, chỗ tự nhả và đơn hết hạn.";
}

export function holdButtonHint(minutes: number): string {
  return `Chỗ được giữ ${minutes} phút khi bạn xác nhận và thanh toán`;
}

/** The order page's cancel note; without the minutes (cart) it names the hold instead. */
export function cancelRuleText(minutes: number | null): string {
  const expiry = minutes === null ? "khi hết thời gian giữ chỗ" : `sau ${minutes} phút`;
  return `Đơn chưa thanh toán tự hết hạn ${expiry}, không mất phí; đơn đã thanh toán hủy theo bảng phí.`;
}

export function unpaidExpiryText(minutes: number): string {
  return `Đơn tour chưa thanh toán tự hết hạn sau ${minutes} phút; chỗ được trả lại, không mất phí.`;
}

/** Server time minus device time, from the serverNow of a response read at clientNowMs; 0 without serverNow. */
export function clockOffsetMs(serverNow: string | null, clientNowMs: number): number {
  const server = serverNow ? Date.parse(serverNow) : Number.NaN;
  return Number.isNaN(server) ? 0 : server - clientNowMs;
}

/** Whole seconds until the deadline as the server's clock sees it (device time + offset). */
export function secondsLeft(deadline: string, clientNowMs: number, offsetMs: number): number {
  return Math.max(0, Math.ceil((Date.parse(deadline) - (clientNowMs + offsetMs)) / MS_PER_SECOND));
}

export function isHoldWarning(seconds: number): boolean {
  return seconds > 0 && seconds <= HOLD_WARNING_SECONDS;
}

/**
 * What the polite live region says. It changes only when the state changes (warning, expired), so a screen
 * reader is told twice, not every second.
 */
export function holdAnnouncement(seconds: number | null): string {
  if (seconds === null) return "";
  if (seconds === 0) return "Hết thời gian giữ chỗ.";
  return isHoldWarning(seconds) ? "Còn dưới 2 phút giữ chỗ, vui lòng thanh toán ngay." : "";
}

/** "Đặt lại" goes back to the tour; orders without a tour (flight deals) go to the tour list. */
export function rebookHref(tourId: string | null): string {
  return tourId ? `/tour/${encodeURIComponent(tourId)}` : "/tour";
}
