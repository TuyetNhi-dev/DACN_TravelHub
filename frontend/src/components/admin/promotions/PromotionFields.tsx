"use client";

import { FieldShell } from "@/components/services/ServiceFields";
import { PROMOTION_SERVICES, PROMOTION_STATUS, type PromotionForm } from "@/lib/admin/promotions";
import type { ServiceType } from "@/types/booking";

interface PromotionFieldsProps {
  form: PromotionForm;
  errorOf: (key: string) => string | undefined;
  onChange: (patch: Partial<PromotionForm>) => void;
}

/** Limits mirror AdminPromotionValidator; the server checks every one again. */
export function PromotionFields({ form, errorOf, onChange }: PromotionFieldsProps) {
  const text = (key: keyof PromotionForm, label: string, extra: { hint?: string; required?: boolean;
    type?: string; inputMode?: "numeric" } = {}) => (
    <FieldShell fieldKey={`promo-${key}`} label={label} required={extra.required ?? false} hint={extra.hint}
      error={errorOf(key)}>
      {a11y => <input {...a11y} type={extra.type ?? "text"} inputMode={extra.inputMode}
        value={form[key] as string} onChange={event => onChange({ [key]: event.target.value })} />}
    </FieldShell>
  );
  const percent = form.discountType === "percent";
  return (
    <div className="svc-grid">
      {text("code", "Mã", { required: true, hint: "4–30 chữ in hoa hoặc số, ví dụ TET2027" })}
      {text("title", "Tên chương trình", { required: true })}
      <Choice fieldKey="discountType" label="Kiểu giảm" value={form.discountType} options={DISCOUNT_TYPES}
        error={errorOf("discountType")} onChange={discountType => onChange({ discountType })} />
      {text("discountValue", percent ? "Giảm (%)" : "Giảm (VND)", { required: true, inputMode: "numeric" })}
      {percent && text("maxDiscountAmount", "Giảm tối đa (VND)",
        { inputMode: "numeric", hint: "Để trống: không giới hạn" })}
      {text("minOrderTotal", "Đơn tối thiểu (VND)", { inputMode: "numeric", hint: "Để trống: mọi đơn" })}
      {text("startDate", "Từ ngày", { required: true, type: "date" })}
      {text("endDate", "Đến hết ngày", { required: true, type: "date" })}
      {text("quota", "Tổng lượt dùng", { inputMode: "numeric", hint: "Để trống: không giới hạn" })}
      {text("perCustomerLimit", "Mỗi khách được dùng", { inputMode: "numeric", hint: "Để trống: không giới hạn" })}
      <Choice fieldKey="status" label="Trạng thái" value={form.status} options={STATUS_OPTIONS}
        hint="Chỉ mã Đang chạy và còn hạn mới dùng được" error={errorOf("status")}
        onChange={status => onChange({ status })} />
      <ServiceChoices value={form.serviceTypes} error={errorOf("serviceTypes")}
        onChange={serviceTypes => onChange({ serviceTypes })} />
      {form.serviceTypes.includes("tour") && text("tourCodes", "Chỉ áp dụng cho tour",
        { hint: "Mã tour cách nhau bằng dấu phẩy, ví dụ SH-MB-001, SEA001. Để trống: mọi tour" })}
    </div>
  );
}

const DISCOUNT_TYPES = [{ value: "percent", label: "Theo %" }, { value: "fixed", label: "Số tiền cố định" }];
const STATUS_OPTIONS = Object.entries(PROMOTION_STATUS).map(([value, meta]) => ({ value, label: meta.label }));

interface ChoiceProps {
  fieldKey: string;
  label: string;
  value: string;
  options: { value: string; label: string }[];
  hint?: string;
  error?: string;
  onChange: (value: string) => void;
}

function Choice({ fieldKey, label, value, options, hint, error, onChange }: ChoiceProps) {
  return (
    <FieldShell fieldKey={`promo-${fieldKey}`} label={label} required hint={hint} error={error}>
      {a11y => (
        <select {...a11y} value={value} onChange={event => onChange(event.target.value)}>
          {options.map(option => <option key={option.value} value={option.value}>{option.label}</option>)}
        </select>
      )}
    </FieldShell>
  );
}

function ServiceChoices({ value, error, onChange }: {
  value: ServiceType[]; error?: string; onChange: (value: ServiceType[]) => void;
}) {
  const toggle = (service: ServiceType) =>
    onChange(value.includes(service) ? value.filter(item => item !== service) : [...value, service]);
  return (
    <fieldset className="adm-choices">
      <legend>Áp dụng cho</legend>
      {PROMOTION_SERVICES.map(service => (
        <label key={service.value} className="sh-check">
          <input type="checkbox" checked={value.includes(service.value)} onChange={() => toggle(service.value)} />
          {service.label}
        </label>
      ))}
      {error && <p className="svc-field-error">{error}</p>}
    </fieldset>
  );
}
