import {
  budgetDigits, budgetError, formatBudgetInput, MAX_TRAVELERS, QUICK_BUDGETS, type BudgetForm,
} from "@/lib/tours/budget";
import { SearchField } from "./SearchField";

interface BudgetSearchFieldsProps {
  form: BudgetForm;
  onChange: (form: BudgetForm) => void;
}

const HINT_ID = "budget-search-hint";

const counts = (min: number, max: number) => Array.from({ length: max - min + 1 }, (_, index) => min + index);

/** "Theo ngân sách" tab: amount and party; infants, departure and month are on the results page. */
export function BudgetSearchFields({ form, onChange }: BudgetSearchFieldsProps) {
  const set = (patch: Partial<BudgetForm>) => onChange({ ...form, ...patch });
  return (
    <>
      <SearchField icon="wallet" label="Ngân sách cả nhóm (₫)">
        <input name="budget" inputMode="numeric" autoComplete="off" value={formatBudgetInput(form.budget)}
          onChange={event => set({ budget: budgetDigits(event.target.value) })}
          aria-invalid={budgetError(form.budget) ? true : undefined} aria-describedby={HINT_ID}
          placeholder="10.000.000" />
      </SearchField>
      <SearchField icon="users" label="Người lớn">
        <select name="adults" value={form.adults} onChange={event => set({ adults: Number(event.target.value) })}>
          {counts(1, MAX_TRAVELERS - form.children).map(n => <option key={n} value={n}>{n}</option>)}
        </select>
      </SearchField>
      <SearchField icon="users" label="Trẻ em">
        <select name="children" value={form.children}
          onChange={event => set({ children: Number(event.target.value) })}>
          {counts(0, MAX_TRAVELERS - form.adults).map(n => <option key={n} value={n}>{n}</option>)}
        </select>
      </SearchField>
    </>
  );
}

/** Under the box: quick amounts, then the fine print or why the amount cannot be searched yet. */
export function BudgetSearchHint({ form, onChange }: BudgetSearchFieldsProps) {
  const error = budgetError(form.budget);
  return (
    <div className="search-message budget-search-quick">
      <span>Chọn nhanh:</span>
      {QUICK_BUDGETS.map(item => (
        <button key={item.label} type="button" aria-pressed={form.budget === String(item.amount)}
          onClick={() => onChange({ ...form, budget: String(item.amount) })}>{item.label}</button>
      ))}
      <span id={HINT_ID} aria-live="polite" className={error ? "is-error" : undefined}>
        {error ?? "Tổng tiền tính như khi đặt tour, chưa trừ mã giảm giá."}
      </span>
    </div>
  );
}
