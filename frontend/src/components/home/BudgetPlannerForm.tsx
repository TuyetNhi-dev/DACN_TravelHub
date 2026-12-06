"use client";

import type { FormEvent } from "react";
import { CountField } from "@/components/tours/TourChoiceFields";
import { Button } from "@/components/ui/Button";
import { vietnamToday } from "@/lib/format";
import {
  budgetDigits, budgetError, formatBudgetInput, MAX_TRAVELERS, monthOptions, QUICK_BUDGETS, type BudgetForm,
} from "@/lib/tours/budget";
import { regions, type Region } from "@/lib/tours/departure-region";

interface BudgetPlannerFormProps {
  form: BudgetForm;
  loading: boolean;
  onChange: (form: BudgetForm) => void;
  onSubmit: (form: BudgetForm) => void;
}

const BUDGET_ID = "budget-amount";

/** Total budget (grouped 10.000.000 as typed), party and optional filters. The server checks everything again. */
export function BudgetPlannerForm({ form, loading, onChange, onSubmit }: BudgetPlannerFormProps) {
  const error = budgetError(form.budget);
  const set = (patch: Partial<BudgetForm>) => onChange({ ...form, ...patch });

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!error) onSubmit(form);
  }

  return (
    <form className="budget-form" onSubmit={submit} noValidate>
      <div className="budget-amount">
        <label htmlFor={BUDGET_ID}>Tổng ngân sách cho cả nhóm</label>
        <div className="budget-amount-box">
          <input id={BUDGET_ID} inputMode="numeric" autoComplete="off" value={formatBudgetInput(form.budget)}
            onChange={event => set({ budget: budgetDigits(event.target.value) })}
            aria-invalid={error ? true : undefined} aria-describedby={`${BUDGET_ID}-hint`} />
          <span aria-hidden="true">₫</span>
        </div>
        <div className="budget-quick" role="group" aria-label="Chọn nhanh ngân sách">
          {QUICK_BUDGETS.map(item => (
            <button key={item.label} type="button" aria-pressed={form.budget === String(item.amount)}
              onClick={() => set({ budget: String(item.amount) })}>{item.label}</button>
          ))}
        </div>
        <p id={`${BUDGET_ID}-hint`} className={error ? "budget-hint is-error" : "budget-hint"}>
          {error ?? "Tổng tiền tính như khi đặt tour, chưa trừ mã giảm giá."}
        </p>
      </div>
      <PartyFields form={form} onChange={set} />
      <FilterFields form={form} onChange={set} />
      <Button type="submit" loading={loading} loadingLabel="Đang tìm tour…" disabled={Boolean(error)}>
        Gợi ý tour
      </Button>
    </form>
  );
}

function PartyFields({ form, onChange }: { form: BudgetForm; onChange: (patch: Partial<BudgetForm>) => void }) {
  return (
    <div className="budget-party">
      <CountField name="adults" label="Người lớn" min={1} max={MAX_TRAVELERS - form.children} value={form.adults}
        onChange={adults => onChange({ adults, infants: Math.min(form.infants, adults) })} />
      <CountField name="children" label="Trẻ em" min={0} max={MAX_TRAVELERS - form.adults} value={form.children}
        onChange={children => onChange({ children })} />
      <CountField name="infants" label="Em bé (dưới 2 tuổi)" min={0} max={form.adults} value={form.infants}
        onChange={infants => onChange({ infants })} />
    </div>
  );
}

function FilterFields({ form, onChange }: { form: BudgetForm; onChange: (patch: Partial<BudgetForm>) => void }) {
  return (
    <div className="budget-filters">
      <label className="sh-field">
        Khởi hành từ
        <select value={form.region} onChange={event => onChange({ region: event.target.value as Region })}>
          <option value="all">Tất cả điểm khởi hành</option>
          {regions.map(region => <option key={region.id} value={region.id}>{region.label}</option>)}
        </select>
      </label>
      <label className="sh-field">
        Tháng khởi hành
        <select value={form.month} onChange={event => onChange({ month: event.target.value })}>
          <option value="">Tháng nào cũng được</option>
          {monthOptions(vietnamToday()).map(month => (
            <option key={month.value} value={month.value}>{month.label}</option>
          ))}
        </select>
      </label>
    </div>
  );
}
