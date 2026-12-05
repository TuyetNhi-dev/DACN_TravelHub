"use client";

import { useRef, useState } from "react";
import { ApiError } from "@/lib/api-client";
import { postForm } from "@/lib/booking/post-form";
import { HOLD_EXPIRED, payBooking } from "@/services/bookings";
import { startSePayPayment, startVnPayPayment } from "@/services/payments";
import type { BookingDetail } from "@/types/booking";

/** Simulated payment (inline), VNPAY and SePay (leave the site) for one order, sharing one busy flag and error. */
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

  /** Both gateways leave the site; the order is settled by the gateway's signed callback, not by this page. */
  async function leaveFor(gateway: string, go: () => Promise<void>) {
    setBusy(true);
    setError("");
    try {
      await go();
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : `Không thể mở ${gateway}. Vui lòng thử lại.`);
      setBusy(false);
    }
  }

  const payWithVnPay = () => leaveFor("VNPAY", async () => window.location.assign(await startVnPayPayment(bookingId)));
  const payWithSePay = () => leaveFor("SePay", async () => {
    const checkout = await startSePayPayment(bookingId);
    postForm(checkout.url, checkout.fields);
  });

  return { busy, error, paySimulated, payWithVnPay, payWithSePay };
}
