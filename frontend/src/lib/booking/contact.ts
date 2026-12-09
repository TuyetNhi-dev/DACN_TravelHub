import { nameIssue } from "@/lib/booking/rules";
import { normalizeVietnamesePhone, VIETNAMESE_PHONE_MESSAGE } from "@/lib/phone-vn";
import type { BookingContactInput } from "@/types/booking";

/** The "Đặt hộ người khác" block of a booking form; strings as typed. */
export interface ContactForm {
  forOther: boolean;
  fullName: string;
  phone: string;
  email: string;
}

export const EMPTY_CONTACT: ContactForm = { forOther: false, fullName: "", phone: "", email: "" };

const MAX_EMAIL_LENGTH = 254;
const EMAIL_SHAPE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

/** Mirrors BookingRequestValidator.Contact: name and Vietnamese phone required, email optional. */
export function contactIssue(form: ContactForm): string | null {
  return form.forOther ? contactFieldsIssue(form) : null;
}

/** The contact fields themselves, whoever they belong to (also the tour checkout's contact block). */
export function contactFieldsIssue(form: Pick<ContactForm, "fullName" | "phone" | "email">): string | null {
  const name = nameIssue(form.fullName);
  if (name) return `Người liên hệ: ${name}`;
  if (normalizeVietnamesePhone(form.phone) === null) return `Người liên hệ: ${VIETNAMESE_PHONE_MESSAGE}`;
  const email = form.email.trim();
  const badEmail = email !== "" && (email.length > MAX_EMAIL_LENGTH || !EMAIL_SHAPE.test(email));
  return badEmail ? "Email người liên hệ không hợp lệ." : null;
}

/** What the booking request sends: null keeps the account holder as the contact. */
export function contactRequest(form: ContactForm): BookingContactInput | null {
  if (!form.forOther) return null;
  return { fullName: form.fullName.trim(), phone: form.phone.trim(), email: form.email.trim() || null };
}
