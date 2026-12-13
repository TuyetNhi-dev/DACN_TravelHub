import { contactFieldsIssue } from "@/lib/booking/contact";
import { EMPTY_INVOICE_FORM, type InvoiceForm } from "@/lib/booking/invoice";
import { parseBookingPrefill } from "@/lib/cart/rules";
import { normalizeVietnamesePhone } from "@/lib/phone-vn";
import { isResourceId } from "@/lib/route-params";
import type { BookingContactInput, PassengerInput } from "@/types/booking";
import type { TravelerCounts } from "@/types/tour";

/** The tour checkout page (/dat-tour): "Điền thông tin" then "Xác nhận", each step in the URL for Back. */
export const CHECKOUT_PATH = "/dat-tour";
export type CheckoutStep = "thong-tin" | "xac-nhan";
const STEP_PARAM = "buoc";
const REVIEW: CheckoutStep = "xac-nhan";

export interface CheckoutChoice extends TravelerCounts {
  tourId: string;
  departureId: string;
}

export function checkoutHref(choice: CheckoutChoice, step: CheckoutStep = "thong-tin"): string {
  const query = new URLSearchParams({
    tour: choice.tourId, departure: choice.departureId, adults: String(choice.adultCount),
    children: String(choice.childCount), infants: String(choice.infantCount),
  });
  if (step === REVIEW) query.set(STEP_PARAM, REVIEW);
  return `${CHECKOUT_PATH}?${query}`;
}

/** Reads the URL back with the cart's checks; null when the tour, departure or adult count is missing or bad. */
export function parseCheckout(params: Record<string, string>): { choice: CheckoutChoice | null; step: CheckoutStep } {
  const step: CheckoutStep = params[STEP_PARAM] === REVIEW ? REVIEW : "thong-tin";
  const counts = parseBookingPrefill(params);
  const tourId = params.tour ?? "";
  if (!isResourceId(tourId) || !counts.departureId || counts.adultCount === undefined) return { choice: null, step };
  return {
    step,
    choice: {
      tourId, departureId: counts.departureId, adultCount: counts.adultCount,
      childCount: counts.childCount ?? 0, infantCount: counts.infantCount ?? 0,
    },
  };
}

/** The order's contact: filled from the account, editable, for this order only (never saved on the account). */
export interface CheckoutContact {
  /** "Tôi đặt hộ người khác": the fields then name the traveller SàiHành should call. */
  forOther: boolean;
  fullName: string;
  phone: string;
  email: string;
}

export interface AccountContact {
  fullName: string;
  email: string;
  phone: string | null;
}

export function contactFromAccount(account: AccountContact): CheckoutContact {
  return { forOther: false, fullName: account.fullName, phone: account.phone ?? "", email: account.email };
}

/** Name and phone are always needed here: an account without a phone (Google sign-in) types one in. */
export const checkoutContactIssue = (contact: CheckoutContact) => contactFieldsIssue(contact);

/**
 * What the booking sends as `contact`: nothing when it is just the account's own details (the order then shows no
 * separate contact), otherwise the typed details, which apply to this order only.
 */
export function orderContact(contact: CheckoutContact, account: AccountContact): BookingContactInput | null {
  const phone = normalizeVietnamesePhone(contact.phone);
  const sameAsAccount = !contact.forOther && contact.fullName.trim() === account.fullName.trim()
    && phone !== null && phone === normalizeVietnamesePhone(account.phone ?? "")
    && contact.email.trim().toLowerCase() === account.email.trim().toLowerCase();
  if (sameAsAccount) return null;
  return { fullName: contact.fullName.trim(), phone: contact.phone.trim(), email: contact.email.trim() || null };
}

/** Everything typed on "Điền thông tin", kept in sessionStorage so a reload loses nothing. */
export interface CheckoutDraft {
  passengers: PassengerInput[];
  contact: CheckoutContact;
  invoice: InvoiceForm;
  promotionCode: string;
}

export function emptyDraft(account: AccountContact): CheckoutDraft {
  return { passengers: [], contact: contactFromAccount(account), invoice: EMPTY_INVOICE_FORM, promotionCode: "" };
}

/**
 * One draft per tour and per tab (sessionStorage), so picking another date (a nearby departure after "hết chỗ")
 * keeps what was typed; deleted once the order exists.
 */
export const draftKey = (tourId: string) => `sh-checkout:${tourId}`;

/** A stored draft, or null when there is none or it no longer has the expected shape. */
export function parseDraft(raw: string | null): CheckoutDraft | null {
  if (!raw) return null;
  try {
    const value = JSON.parse(raw) as Partial<CheckoutDraft>;
    const ok = Array.isArray(value.passengers) && typeof value.contact?.fullName === "string"
      && typeof value.contact.phone === "string" && typeof value.invoice?.wanted === "boolean"
      && typeof value.promotionCode === "string";
    return ok ? value as CheckoutDraft : null;
  } catch {
    // A draft from an older page version, or edited by hand: start a fresh one.
    return null;
  }
}
