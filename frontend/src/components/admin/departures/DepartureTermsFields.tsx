"use client";

import { FieldShell } from "@/components/services/ServiceFields";
import { CHECKED, type TermsForm } from "@/lib/admin/forms";
import { MAX_CAPACITY } from "@/lib/admin/departures";
import { MAX_SALES_CLOSE_DAYS } from "@/lib/tours/sellable";
import { branchOptions } from "@/lib/admin/tours";
import type { AdminLookups } from "@/types/admin";

interface DepartureTermsFieldsProps {
  idPrefix: string;
  form: TermsForm;
  lookups: AdminLookups;
  /** The departure point is fixed once created, so the edit form hides it. */
  withLocation: boolean;
  errorOf: (key: string) => string | undefined;
  onChange: (key: keyof TermsForm, value: string) => void;
}

/** Group size and sales cut-off, after the branch; the hint explains the cut-off with an example. */
const GROUP_FIELDS: [keyof TermsForm, string, boolean, string | undefined][] = [
  ["capacity", "Số chỗ", true, `Từ 1 đến ${MAX_CAPACITY}`],
  ["minGuests", "Số khách tối thiểu", true, "Dưới số này, lịch được báo chưa đủ khách"],
  ["salesCloseDays", "Hạn chót nhận khách (ngày trước khởi hành)", true,
    `Từ 0 đến ${MAX_SALES_CLOSE_DAYS}; ví dụ 2: khởi hành ngày 10 thì nhận khách đến hết ngày 7`],
];

const PRICE_FIELDS: [keyof TermsForm, string, boolean, string | undefined][] = [
  ["adultPrice", "Giá người lớn (VND)", true, undefined],
  ["childPrice", "Giá trẻ em (VND)", false, "Để trống nếu bằng giá người lớn"],
  ["infantPrice", "Giá em bé dưới 2 tuổi (VND)", false, "Để trống nếu lịch không nhận em bé"],
];

/** Seats, minimum group and prices of a departure; shared by "thêm lịch" and "sửa lịch". */
export function DepartureTermsFields(props: DepartureTermsFieldsProps) {
  const { idPrefix, form, lookups, withLocation, errorOf, onChange } = props;
  const id = (key: string) => `${idPrefix}-${key}`;
  const number = (key: keyof TermsForm, label: string, required = true, hint?: string) => (
    <FieldShell key={key} fieldKey={id(key)} label={label} required={required} hint={hint} error={errorOf(key)}>
      {a11y => <input {...a11y} inputMode="numeric" value={form[key]} onChange={e => onChange(key, e.target.value)} />}
    </FieldShell>
  );
  return (
    <div className="svc-grid">
      {withLocation && (
        <FieldShell fieldKey={id("departureLocationId")} label="Điểm khởi hành" required
          error={errorOf("departureLocationId")}>
          {a11y => (
            <select {...a11y} value={form.departureLocationId}
              onChange={e => onChange("departureLocationId", e.target.value)}>
              <option value="">Chọn…</option>
              {lookups.departureLocations.map(item => <option key={item.id} value={item.id}>{item.name}</option>)}
            </select>
          )}
        </FieldShell>
      )}
      <FieldShell fieldKey={id("operatingBranchId")} label="Chi nhánh điều hành" required
        error={errorOf("operatingBranchId")}>
        {a11y => (
          <select {...a11y} value={form.operatingBranchId}
            onChange={e => onChange("operatingBranchId", e.target.value)}>
            <option value="">Chọn…</option>
            {branchOptions(lookups.branches, form.operatingBranchId)
              .map(branch => <option key={branch.id} value={branch.id}>{branch.name}</option>)}
          </select>
        )}
      </FieldShell>
      {[...GROUP_FIELDS, ...PRICE_FIELDS].map(([key, label, required, hint]) => number(key, label, required, hint))}
      <NonRefundableCheck id={id("isNonRefundable")} form={form} onChange={onChange} />
    </div>
  );
}

function NonRefundableCheck({ id, form, onChange }: {
  id: string; form: TermsForm; onChange: DepartureTermsFieldsProps["onChange"];
}) {
  return (
    <label className="sh-check" htmlFor={id}>
      <input id={id} type="checkbox" checked={form.isNonRefundable === CHECKED}
        onChange={e => onChange("isNonRefundable", e.target.checked ? CHECKED : "")} />
      Giá ưu đãi: khách hủy không được hoàn tiền
    </label>
  );
}
