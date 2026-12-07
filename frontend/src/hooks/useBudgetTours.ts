"use client";

import { useEffect, useRef, useState } from "react";
import { ApiError } from "@/lib/api-client";
import { budgetParams, type BudgetForm } from "@/lib/tours/budget";
import { getBudgetTours } from "@/services/tour-budget";
import type { TourBudget } from "@/types/tour";

export type BudgetState =
  | { status: "idle" }
  | { status: "loading" }
  | { status: "done"; result: TourBudget; form: BudgetForm }
  | { status: "error"; error: ApiError };

/**
 * One search at a time: a new one aborts the previous request. With `initial` (a shared or home-search link) the
 * page starts loading and searches once on mount.
 */
export function useBudgetTours(initial?: BudgetForm) {
  const [state, setState] = useState<BudgetState>(initial ? { status: "loading" } : { status: "idle" });
  const pending = useRef<AbortController | null>(null);
  const [firstSearch] = useState(initial);

  function begin() {
    pending.current?.abort();
    pending.current = new AbortController();
    return pending.current;
  }

  async function load(form: BudgetForm, controller: AbortController) {
    try {
      const result = await getBudgetTours(budgetParams(form), controller.signal);
      setState({ status: "done", result, form });
    } catch (caught) {
      if (controller.signal.aborted) return;
      const error = caught instanceof ApiError ? caught : new ApiError("Chưa tải được gợi ý. Vui lòng thử lại.");
      setState({ status: "error", error });
    }
  }

  // firstSearch never changes (kept from the first render), so this runs once.
  useEffect(() => {
    if (firstSearch) void load(firstSearch, begin());
    return () => pending.current?.abort();
  }, [firstSearch]);

  async function search(form: BudgetForm) {
    const controller = begin();
    setState({ status: "loading" });
    await load(form, controller);
  }

  return { state, search };
}
