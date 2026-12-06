"use client";

import { useAuth } from "@/components/auth/AuthProvider";
import type { ContactForm } from "@/lib/booking/contact";
import { VIETNAMESE_PHONE_HINT } from "@/lib/phone-vn";
import { ContactPhoneField } from "./ContactPhoneField";

interface ContactDetailsProps {
  contact: ContactForm;
  onContactChange: (contact: ContactForm) => void;
}

/**
 * Contact block on every booking form, filled from the signed-in account. The phone is saved on the account,
 * so it is asked at most once and reused for every later booking. "Đặt hộ" adds the person SàiHành should call
 * instead; the account holder still owns and pays for the order.
 */
export function ContactDetails({ contact, onContactChange }: ContactDetailsProps) {
  const { session } = useAuth();
  if (!session) return null;
  const { fullName, email, phone } = session.user;
  return (
    <section className="sh-panel contact-details" aria-labelledby="contact-title">
      <h2 id="contact-title">Thông tin liên hệ</h2>
      <p className="sh-hotel-caption">
        {phone
          ? "Lấy từ tài khoản của bạn. SàiHành dùng số này để xác nhận đơn và hướng dẫn thanh toán."
          : "Thêm số điện thoại một lần, SàiHành sẽ dùng lại cho các lần đặt sau."}
      </p>
      <dl className="contact-list">
        <div><dt>Họ tên</dt><dd>{fullName}</dd></div>
        <div><dt>Email</dt><dd>{email}</dd></div>
        <div><dt>Điện thoại</dt><dd><ContactPhoneField key={phone ?? "none"} phone={phone} /></dd></div>
      </dl>
      <label className="sh-check">
        <input name="forOther" type="checkbox" checked={contact.forOther}
          onChange={event => onContactChange({ ...contact, forOther: event.target.checked })} />
        Tôi đặt hộ người khác
      </label>
      {contact.forOther && <OtherContactFields contact={contact} onContactChange={onContactChange} />}
    </section>
  );
}

/** Name and phone of the traveller SàiHành should call; email only if they want the confirmations too. */
function OtherContactFields({ contact, onContactChange }: ContactDetailsProps) {
  const field = (key: "fullName" | "phone" | "email") =>
    (event: { target: { value: string } }) => onContactChange({ ...contact, [key]: event.target.value });
  return (
    <fieldset className="sh-form-grid">
      <legend>Người liên hệ cho đơn này</legend>
      <label className="sh-field">
        Họ và tên
        <input name="contactFullName" value={contact.fullName} onChange={field("fullName")} autoComplete="off" required
          minLength={2} maxLength={160} />
      </label>
      <label className="sh-field">
        Điện thoại <small>({VIETNAMESE_PHONE_HINT})</small>
        <input name="contactPhone" type="tel" inputMode="tel" value={contact.phone} onChange={field("phone")}
          autoComplete="off" required />
      </label>
      <label className="sh-field">
        Email <small>(không bắt buộc, để người này cũng nhận email xác nhận)</small>
        <input name="contactEmail" type="email" value={contact.email} onChange={field("email")} autoComplete="off"
          maxLength={254} />
      </label>
    </fieldset>
  );
}

/** Booking buttons stay disabled until the account has a contact phone. */
export function useHasContactPhone(): boolean {
  const { session } = useAuth();
  return Boolean(session?.user.phone);
}

export function MissingPhoneHint() {
  return <p className="sh-hint" role="note">Lưu số điện thoại trong mục Thông tin liên hệ để tiếp tục.</p>;
}
