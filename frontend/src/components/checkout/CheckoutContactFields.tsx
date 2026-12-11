"use client";

import { contactFromAccount, type AccountContact, type CheckoutContact } from "@/lib/booking/checkout";
import { VIETNAMESE_PHONE_HINT } from "@/lib/phone-vn";

interface CheckoutContactFieldsProps {
  contact: CheckoutContact;
  account: AccountContact;
  onChange: (contact: CheckoutContact) => void;
}

/**
 * Who SàiHành calls about this order: filled from the account and editable, for this order only. "Đặt hộ" empties
 * the fields for the traveller's own details; unticking puts the account's back.
 */
export function CheckoutContactFields({ contact, account, onChange }: CheckoutContactFieldsProps) {
  function toggleForOther(forOther: boolean) {
    onChange(forOther
      ? { forOther, fullName: "", phone: "", email: "" }
      : contactFromAccount(account));
  }
  return (
    <fieldset className="sh-panel contact-details">
      <legend>{contact.forOther ? "Người liên hệ cho đơn này" : "Thông tin liên hệ"}</legend>
      <label className="sh-check">
        <input name="forOther" type="checkbox" checked={contact.forOther}
          onChange={event => toggleForOther(event.target.checked)} />
        Tôi đặt hộ người khác
      </label>
      <ContactInputs contact={contact} onChange={onChange} />
      <p id="checkout-phone-note" className="sh-hint">
        Số này chỉ dùng cho đơn này, không đổi số trong tài khoản.
        {!account.phone && !contact.forOther && (
          <> Tài khoản của bạn chưa có số điện thoại, vui lòng nhập để SàiHành liên hệ.</>
        )}
      </p>
    </fieldset>
  );
}

/** Name, phone and email; browsers autofill them only for the account holder's own details. */
function ContactInputs({ contact, onChange }: Pick<CheckoutContactFieldsProps, "contact" | "onChange">) {
  const field = (key: "fullName" | "phone" | "email") =>
    (event: { target: { value: string } }) => onChange({ ...contact, [key]: event.target.value });
  return (
    <div className="sh-form-grid">
      <label className="sh-field">
        Họ và tên
        <input name="contactFullName" value={contact.fullName} onChange={field("fullName")} required minLength={2}
          maxLength={160} autoComplete={contact.forOther ? "off" : "name"} />
      </label>
      <label className="sh-field">
        Điện thoại <small>({VIETNAMESE_PHONE_HINT})</small>
        <input name="contactPhone" type="tel" inputMode="tel" value={contact.phone} onChange={field("phone")}
          required aria-describedby="checkout-phone-note" autoComplete={contact.forOther ? "off" : "tel"} />
      </label>
      <label className="sh-field">
        Email <small>{contact.forOther ? "(không bắt buộc, để người này cũng nhận email)" : ""}</small>
        <input name="contactEmail" type="email" value={contact.email} onChange={field("email")} maxLength={254}
          autoComplete={contact.forOther ? "off" : "email"} />
      </label>
    </div>
  );
}
