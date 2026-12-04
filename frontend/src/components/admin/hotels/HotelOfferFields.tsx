"use client";

import { FieldShell } from "@/components/services/ServiceFields";
import type { OfferForm } from "@/lib/admin/hotels";

interface HotelOfferFieldsProps {
  /** Keeps ids unique when several price forms are open on the page. */
  idPrefix: string;
  form: OfferForm;
  errorOf: (key: string) => string | undefined;
  onChange: <K extends keyof OfferForm>(key: K, value: OfferForm[K]) => void;
}

/** Fields of one contract price range. Limits mirror AdminHotelValidator; the server checks them again. */
export function HotelOfferFields({ idPrefix, form, errorOf, onChange }: HotelOfferFieldsProps) {
  return <>
    <div className="svc-grid">
      <FieldShell fieldKey={`${idPrefix}-from`} label="Từ ngày" required error={errorOf("validFrom")}>
        {a11y => <input {...a11y} type="date" value={form.validFrom}
          onChange={event => onChange("validFrom", event.target.value)} />}
      </FieldShell>
      <FieldShell fieldKey={`${idPrefix}-to`} label="Đến ngày (đêm cuối)" required error={errorOf("validTo")}>
        {a11y => <input {...a11y} type="date" min={form.validFrom || undefined} value={form.validTo}
          onChange={event => onChange("validTo", event.target.value)} />}
      </FieldShell>
      <FieldShell fieldKey={`${idPrefix}-price`} label="Giá mỗi đêm (VND)" required hint="Lớn hơn 0"
        error={errorOf("nightlyPrice")}>
        {a11y => <input {...a11y} inputMode="numeric" value={form.nightlyPrice}
          onChange={event => onChange("nightlyPrice", event.target.value)} />}
      </FieldShell>
      <FieldShell fieldKey={`${idPrefix}-status`} label="Trạng thái" required error={errorOf("status")}>
        {a11y => (
          <select {...a11y} value={form.status} onChange={event => onChange("status", event.target.value)}>
            <option value="active">Đang áp dụng</option>
            <option value="disabled">Tắt (không dùng nữa)</option>
          </select>
        )}
      </FieldShell>
      <div className="svc-grid-wide">
        <FieldShell fieldKey={`${idPrefix}-terms`} label="Điều kiện" required={false} error={errorOf("terms")}>
          {a11y => <textarea {...a11y} rows={2} maxLength={2000} value={form.terms}
            onChange={event => onChange("terms", event.target.value)} />}
        </FieldShell>
      </div>
    </div>
    <label className="sh-check">
      <input type="checkbox" checked={form.isNonRefundable}
        onChange={event => onChange("isNonRefundable", event.target.checked)} />
      Giá ưu đãi, không hoàn hủy
    </label>
  </>;
}
