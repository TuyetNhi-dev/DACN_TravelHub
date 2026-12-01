"use client";

import { useRef, useState } from "react";
import { ApiError } from "@/lib/api-client";
import { HOLD_EXPIRED, payBooking } from "@/services/bookings";
import { startVnPayPayment } from "@/services/payments";
import type { BookingDetail } from "@/types/booking";

/** Simulated payment (inline) and VNPAY (redirect) for one order, sharing one busy flag and error message. */
export function useBookingPayment(bookingId: string, onChanged: (booking: BookingDetail) => void,
  onReload: () => void) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  // One key per payment attempt: a retry after a network error reuses it, so the order is never paid twice.
  const attemptKey = useRef<string | null>(null);

  async function paySimulated() {
    attemptKey.current ??= crypto.randomUUID();
    setBusy(true);
    setError("");
    try {
      onChanged(await payBooking(bookingId, attemptKey.current));
      attemptKey.current = null;
    } catch (failure) {
      if (failure instanceof ApiError && failure.status !== undefined) attemptKey.current = null;
      if (failure instanceof ApiError && failure.code === HOLD_EXPIRED) onReload();
      setError(failure instanceof ApiError ? failure.message : "Không thể thanh toán. Vui lòng thử lại.");
    } finally {
      setBusy(false);
    }
  }

  async function payWithVnPay() {
    setBusy(true);
    setError("");
    try {
      // Leaves the site; the order is settled when VNPAY sends the customer back to /payment/result.
      window.location.assign(await startVnPayPayment(bookingId));
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : "Không thể mở VNPAY. Vui lòng thử lại.");
      setBusy(false);
    }
  }

  return { busy, error, paySimulated, payWithVnPay };
}
