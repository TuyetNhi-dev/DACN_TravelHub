import { apiGet, apiPost } from "@/lib/api-client";
import { invalid, itemEnvelope, optStr, str, type Row } from "@/lib/decode";
import { VNPAY_RETURN_STATUSES, type VnPayReturnResult, type VnPayReturnStatus } from "@/types/payment";

const RESOURCE = "kết quả thanh toán";
const REDIRECT = "redirect";
const SECURE_URL_PREFIX = "https://";

function decodeRedirectUrl(row: Row): string {
  const url = str(row, "redirectUrl", RESOURCE);
  // Never send the browser anywhere but an https payment page, whatever the response says.
  return str(row, "type", RESOURCE) === REDIRECT && url.startsWith(SECURE_URL_PREFIX) ? url : invalid(RESOURCE);
}

function decodeReturn(row: Row): VnPayReturnResult {
  const status = str(row, "status", RESOURCE);
  if (!(VNPAY_RETURN_STATUSES as readonly string[]).includes(status)) return invalid(RESOURCE);
  return {
    status: status as VnPayReturnStatus,
    bookingId: optStr(row, "bookingId", RESOURCE),
    message: str(row, "message", RESOURCE),
  };
}

/** Asks the server for a signed VNPAY payment URL; the amount is computed server-side. */
export async function startVnPayPayment(bookingId: string): Promise<string> {
  const value = await apiPost(`/api/bookings/${encodeURIComponent(bookingId)}/pay/vnpay`);
  return itemEnvelope(value, decodeRedirectUrl, RESOURCE);
}

/** Forwards VNPAY's signed return parameters; the server verifies them and confirms the order. */
export async function verifyVnPayReturn(query: string, signal?: AbortSignal): Promise<VnPayReturnResult> {
  return itemEnvelope(await apiGet(`/api/payments/vnpay/return?${query}`, signal), decodeReturn, RESOURCE);
}
