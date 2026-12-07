"use client";

import { useEffect, useState } from "react";
import { clockOffsetMs, secondsLeft } from "@/lib/booking/hold";

const TICK_MS = 1000;

/**
 * Seconds left until a server-provided UTC deadline, ticking every second; null when there is no deadline or
 * before the first tick. With serverNow (the server clock of the same response) the count follows the server's
 * clock, not the device's. Display only: the server re-checks the deadline on every payment.
 */
export function useCountdown(deadline: string | null, serverNow: string | null = null): number | null {
  const [left, setLeft] = useState<number | null>(null);

  useEffect(() => {
    if (!deadline) return;
    // Read once per answer: network delay makes it at most a second or two generous, never the device's error.
    const offset = clockOffsetMs(serverNow, Date.now());
    const tick = () => setLeft(secondsLeft(deadline, Date.now(), offset));
    tick();
    const timer = window.setInterval(tick, TICK_MS);
    return () => window.clearInterval(timer);
  }, [deadline, serverNow]);

  return deadline ? left : null;
}

/** 425 → "07:05". */
export function formatCountdown(seconds: number): string {
  const minutes = Math.floor(seconds / 60);
  return `${String(minutes).padStart(2, "0")}:${String(seconds % 60).padStart(2, "0")}`;
}
