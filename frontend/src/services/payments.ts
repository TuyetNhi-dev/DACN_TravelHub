import { apiGet, apiPost } from "@/lib/api-client";
import { invalid, itemEnvelope, optStr, str, type Row } from "@/lib/decode";
import { VNPAY_RETURN_STATUSES, type VnPayReturnResult, type VnPayReturnStatus } from "@/types/payment";

const RESOURCE = "kết quả thanh toán";
const REDIRECT = "redirect";
const SECURE_URL_PREFIX = "https://";
/**
 * The only pages the browser may post a SePay checkout to: production and sandbox, the two values backend
 * SePay:CheckoutUrl takes (SePayOptions). Anything else in the response is treated as forged.
 */
export const SEPAY_CHECKOUT_ORIGINS = ["https://pay.sepay.vn/", "https://pay-sandbox.sepay.vn/"] as const;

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

export async function startSePayPayment(bookingId: string): Promise<{ url: string; fields: Record<string, string> }> {
  const value = await apiPost(`/api/bookings/${encodeURIComponent(bookingId)}/pay/sepay`);
  const data = itemEnvelope(value, row => {
    const url = str(row, "redirectUrl", RESOURCE);
    const rawFields = row.formFields;
    if (str(row, "type", RESOURCE) !== "form_post" || !SEPAY_CHECKOUT_ORIGINS.some(origin => url.startsWith(origin))) {
      return invalid(RESOURCE);
    }
    if (!rawFields || typeof rawFields !== "object" || Array.isArray(rawFields)) return invalid(RESOURCE);
    const fields = Object.fromEntries(Object.entries(rawFields).map(([key, field]) => {
      if (typeof field !== "string") return invalid(RESOURCE);
      return [key, field];
    }));
    return { url, fields };
  }, RESOURCE);
  return data;
}

/** Forwards VNPAY's signed return parameters; the server verifies them and confirms the order. */
export async function verifyVnPayReturn(query: string, signal?: AbortSignal): Promise<VnPayReturnResult> {
  return itemEnvelope(await apiGet(`/api/payments/vnpay/return?${query}`, signal), decodeReturn, RESOURCE);
}
