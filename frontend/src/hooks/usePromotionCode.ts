"use client";

import { useState } from "react";
import { ApiError } from "@/lib/api-client";
import { appliedFrom, codeToSend, normalizePromotionCode, type AppliedPromotion } from "@/lib/promotions";
import { checkPromotion } from "@/services/promotions";
import type { PromotionContext } from "@/types/promotion";

/** The "Mã giảm giá" field of a booking form: what was typed, what applies, and the code to book with. */
export function usePromotionCode(context: PromotionContext, initialInput = "") {
  const [input, setInput] = useState(initialInput);
  const [applied, setApplied] = useState<AppliedPromotion | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const code = codeToSend(applied, context.amount);

  async function apply() {
    const typed = normalizePromotionCode(input);
    if (!typed || context.amount === null) return;
    setBusy(true);
    setMessage(null);
    try {
      const check = await checkPromotion(typed, context);
      setApplied(appliedFrom(check, context.amount));
      setMessage(check.message);
    } catch (failure) {
      setApplied(null);
      setMessage(failure instanceof ApiError ? failure.message : "Không kiểm tra được mã. Vui lòng thử lại.");
    } finally {
      setBusy(false);
    }
  }

  function clear() {
    setInput("");
    setApplied(null);
    setMessage(null);
  }

  return {
    input, setInput, busy, message, apply, clear, code,
    discount: code ? applied!.discount : 0,
    /** Applied to another amount: guests or dates changed since, so it must be applied again. */
    stale: applied !== null && code === null,
  };
}

export type PromotionCodeState = ReturnType<typeof usePromotionCode>;
