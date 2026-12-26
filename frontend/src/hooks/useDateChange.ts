"use client";

import { useState } from "react";
import { ApiError } from "@/lib/api-client";
import type { DateChangeOption } from "@/lib/admin/date-change";
import { changeDate, getDateChangeOptions } from "@/services/admin";
import type { BookingDetail } from "@/types/booking";

/**
 * "Đổi ngày khởi hành": loads the departures of the same tour, then moves the order to the chosen one. A 409
 * (price, seats or refund changed meanwhile) reloads the list so staff see the new quote before trying again.
 */
export function useDateChange(booking: BookingDetail, onChanged: (booking: BookingDetail) => void) {
  const [options, setOptions] = useState<DateChangeOption[] | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function load() {
    setOptions(await getDateChangeOptions(booking.id));
  }

  async function run(action: () => Promise<void>) {
    setBusy(true);
    setError(null);
    try {
      await action();
    } catch (failure) {
      if (!(failure instanceof ApiError)) throw failure;
      setError(failure.message);
      if (failure.status === 409 && options) await load().catch(() => setOptions(null));
    } finally {
      setBusy(false);
    }
  }

  const open = () => void run(load);
  const choose = (option: DateChangeOption) => void run(async () => {
    onChanged(await changeDate(booking.id, option.departureId, option.refund));
    setOptions(null);
  });

  return { options, busy, error, open, choose, close: () => setOptions(null) };
}
