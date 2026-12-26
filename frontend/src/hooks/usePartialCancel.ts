"use client";

import { useState } from "react";
import { ApiError } from "@/lib/api-client";
import { toNumber } from "@/lib/admin/forms";
import { selectionProblem } from "@/lib/admin/partial-cancel";
import { getPartialCancelQuote, partialCancel } from "@/services/admin";
import type { PartialCancelQuote } from "@/types/admin-ops";
import type { BookingDetail } from "@/types/booking";

/** State of "Hủy bớt khách": the chosen travellers, the server's quote, the refund and reason staff enter. */
export function usePartialCancel(booking: BookingDetail, onChanged: (booking: BookingDetail) => void) {
  const [chosen, setChosen] = useState<string[]>([]);
  const [quote, setQuote] = useState<PartialCancelQuote | null>(null);
  const [amount, setAmount] = useState("");
  const [reason, setReason] = useState("");
  const { busy, error, setError, run } = useServerAction();

  function toggle(id: string) {
    setChosen(current => current.includes(id) ? current.filter(x => x !== id) : [...current, id]);
    setQuote(null);
    setError(null);
  }

  const loadQuote = () => {
    const problem = selectionProblem(booking.passengers, chosen);
    if (problem) return setError(problem);
    void run(async () => {
      const next = await getPartialCancelQuote(booking.id, chosen);
      setQuote(next);
      setAmount(String(next.policyRefund));
    });
  };

  const submit = () => {
    if (!quote) return;
    void run(async () => {
      onChanged(await partialCancel(booking.id, { passengerIds: chosen, refundAmount: toNumber(amount),
        expectedPolicyRefund: quote.policyRefund, reason }));
      setChosen([]);
      setQuote(null);
      setReason("");
    });
  };

  return { chosen, quote, amount, reason, busy, error, toggle, setAmount, setReason, loadQuote, submit };
}

/** One server call at a time; its Vietnamese error message is kept for the form (other failures propagate). */
function useServerAction() {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function run(action: () => Promise<void>) {
    setBusy(true);
    setError(null);
    try {
      await action();
    } catch (failure) {
      if (!(failure instanceof ApiError)) throw failure;
      setError(failure.message);
    } finally {
      setBusy(false);
    }
  }

  return { busy, error, setError, run };
}
