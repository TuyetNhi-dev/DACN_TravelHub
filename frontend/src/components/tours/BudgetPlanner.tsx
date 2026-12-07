"use client";

import { useState } from "react";
import { useBudgetTours } from "@/hooks/useBudgetTours";
import { BUDGET_PAGE, budgetError, budgetParams, type BudgetForm } from "@/lib/tours/budget";
import { BudgetPlannerForm } from "./BudgetPlannerForm";
import { BudgetPlannerResults } from "./BudgetPlannerResults";
import "@/styles/budget-planner.css";

interface BudgetPlannerProps {
  initialForm: BudgetForm;
  /** The link carried a budget (home search tab, shared link): search at once. */
  searchOnLoad: boolean;
}

/**
 * "/tour/ngan-sach": a total budget and party in, tours whose whole-party price fits (or is at most 10% over) out.
 * Each search writes its filters to the URL, so the page can be shared or reloaded.
 */
export function BudgetPlanner({ initialForm, searchOnLoad }: BudgetPlannerProps) {
  const [form, setForm] = useState<BudgetForm>(initialForm);
  const { state, search } = useBudgetTours(searchOnLoad && !budgetError(initialForm.budget) ? initialForm : undefined);
  const lastSearched = state.status === "done" ? state.form : form;

  function submit(next: BudgetForm) {
    window.history.replaceState(null, "", `${BUDGET_PAGE}?${budgetParams(next)}`);
    void search(next);
  }

  return (
    <main id="main-content" className="container budget-planner">
      <header className="budget-planner-head">
        <span className="ui-eyebrow">Gợi ý theo ngân sách</span>
        <h1>Đi đâu với ngân sách của bạn?</h1>
        <p>Nhập tổng số tiền cho cả nhóm, SàiHành tính giá từng lịch khởi hành còn chỗ cho đúng số người.</p>
      </header>
      <div className="budget-planner-card">
        <BudgetPlannerForm form={form} loading={state.status === "loading"} onChange={setForm} onSubmit={submit} />
      </div>
      <BudgetPlannerResults state={state} onRetry={() => void search(lastSearched)} />
    </main>
  );
}
