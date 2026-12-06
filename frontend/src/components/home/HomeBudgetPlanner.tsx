"use client";

import { useState } from "react";
import { useBudgetTours } from "@/hooks/useBudgetTours";
import { INITIAL_BUDGET_FORM, type BudgetForm } from "@/lib/tours/budget";
import { BudgetPlannerForm } from "./BudgetPlannerForm";
import { BudgetPlannerResults } from "./BudgetPlannerResults";
import "@/styles/budget-planner.css";

/**
 * Home "Đi đâu với ngân sách của bạn?": a total budget and party in, tours whose whole-party price fits (or is at
 * most 10% over) out. Separate from HomeTripPlanner, which is the lunar calendar and holidays.
 */
export function HomeBudgetPlanner() {
  const [form, setForm] = useState<BudgetForm>(INITIAL_BUDGET_FORM);
  const { state, search } = useBudgetTours();
  const lastSearched = state.status === "done" ? state.form : form;

  return (
    <section className="container budget-planner" aria-labelledby="budget-title">
      <div className="budget-planner-card">
        <div className="budget-planner-head">
          <span className="ui-eyebrow">Gợi ý theo ngân sách</span>
          <h2 id="budget-title">Đi đâu với ngân sách của bạn?</h2>
          <p>Nhập tổng số tiền cho cả nhóm, SàiHành tính giá từng lịch khởi hành còn chỗ cho đúng số người.</p>
        </div>
        <BudgetPlannerForm form={form} loading={state.status === "loading"} onChange={setForm}
          onSubmit={next => void search(next)} />
      </div>
      <BudgetPlannerResults state={state} onRetry={() => void search(lastSearched)} />
    </section>
  );
}
