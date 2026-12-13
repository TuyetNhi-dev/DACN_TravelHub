"use client";

import { useState } from "react";
import { draftKey, parseDraft, type CheckoutDraft } from "@/lib/booking/checkout";

/**
 * The checkout draft of one tour, mirrored to sessionStorage (this tab only, gone when it closes) so a reload
 * or Back loses nothing. Personal details never go to localStorage. `clear` runs once the order exists.
 */
export function useCheckoutDraft(tourId: string, fresh: () => CheckoutDraft) {
  const key = draftKey(tourId);
  const [draft, setState] = useState<CheckoutDraft>(() =>
    (typeof window === "undefined" ? null : parseDraft(window.sessionStorage.getItem(key))) ?? fresh());

  function setDraft(next: CheckoutDraft) {
    setState(next);
    window.sessionStorage.setItem(key, JSON.stringify(next));
  }

  return { draft, setDraft, clear: () => window.sessionStorage.removeItem(key) };
}
