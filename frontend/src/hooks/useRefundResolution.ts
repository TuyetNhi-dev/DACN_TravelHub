"use client";

import { useState } from "react";
import { ApiError } from "@/lib/api-client";
import { refundIssue } from "@/lib/admin/refunds";
import { resolveRefund } from "@/services/admin";
import type { BookingActivity, RefundOutcome } from "@/types/admin-ops";

/** Sends one refund resolution; the caller swaps in the activity the server returns. */
export function useRefundResolution(bookingId: string, onResolved: (activity: BookingActivity) => void) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function resolve(refundId: string, outcome: RefundOutcome, detail: string) {
    const issue = refundIssue(outcome, detail);
    setError(issue);
    if (issue) return;
    setBusy(true);
    try {
      onResolved(await resolveRefund(bookingId, refundId, outcome, detail.trim()));
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : "Không lưu được. Vui lòng thử lại.");
    } finally {
      setBusy(false);
    }
  }

  return { busy, error, resolve, clearError: () => setError(null) };
}
