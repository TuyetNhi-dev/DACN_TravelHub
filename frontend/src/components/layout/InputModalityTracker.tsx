"use client";

import { useEffect } from "react";
import { MODALITY_ATTRIBUTE, modalityOf } from "@/lib/ui/input-modality";

/** Writes <html data-input="keyboard|pointer"> for the search boxes' focus ring (see lib/ui/input-modality). */
export function InputModalityTracker() {
  useEffect(() => {
    const root = document.documentElement;
    const track = (event: KeyboardEvent | PointerEvent) => {
      const modality = modalityOf({ type: event.type, key: "key" in event ? event.key : undefined });
      if (modality) root.setAttribute(MODALITY_ATTRIBUTE, modality);
    };
    window.addEventListener("keydown", track, true);
    window.addEventListener("pointerdown", track, true);
    return () => {
      window.removeEventListener("keydown", track, true);
      window.removeEventListener("pointerdown", track, true);
    };
  }, []);
  return null;
}
