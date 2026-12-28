"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { useAuth } from "@/components/auth/AuthProvider";
import { ApiError } from "@/lib/api-client";
import { PHONE_REQUIRED } from "@/types/auth";
import type { BookingDetail } from "@/types/booking";

/**
 * Submits a booking once, surfaces the server's message, then opens the new order, or hands it to
 * `onCreated` when the flow continues on the same page (the return leg of a round trip).
 */
export function useBookingSubmit() {
  const router = useRouter();
  const { refresh } = useAuth();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  /** HTTP status of the last failure (409: seats or the promotion ran out meanwhile), null otherwise. */
  const [errorStatus, setErrorStatus] = useState<number | null>(null);
  /** Problem JSON "code" of the last failure (e.g. fare_class_changed), null otherwise. */
  const [errorCode, setErrorCode] = useState<string | null>(null);

  async function submit(create: () => Promise<BookingDetail>, onCreated?: (booking: BookingDetail) => void) {
    if (busy) return;
    setBusy(true);
    setError("");
    setErrorStatus(null);
    setErrorCode(null);
    try {
      const booking = await create();
      if (onCreated) {
        setBusy(false);
        onCreated(booking);
        return;
      }
      router.push(`/don-hang/${encodeURIComponent(booking.id)}?created=1`);
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : "Không thể tạo đơn. Vui lòng thử lại.");
      setErrorStatus(failure instanceof ApiError ? failure.status ?? null : null);
      setErrorCode(failure instanceof ApiError ? failure.code : null);
      // The saved phone was removed elsewhere: reload the account so the contact block asks for it again.
      if (failure instanceof ApiError && failure.code === PHONE_REQUIRED) await refresh();
      setBusy(false);
    }
  }

  return { submit, busy, error, errorStatus, errorCode, setError };
}
