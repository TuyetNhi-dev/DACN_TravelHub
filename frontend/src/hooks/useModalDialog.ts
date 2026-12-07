"use client";

import { useEffect, type RefObject } from "react";

/**
 * Opens a native <dialog> as modal while the component is mounted: the browser traps focus, Esc closes it and
 * focus returns to the opener. Also stops the page behind from scrolling.
 */
export function useModalDialog(dialog: RefObject<HTMLDialogElement | null>) {
  useEffect(() => {
    const element = dialog.current;
    element?.showModal();
    // A modal dialog does not stop the page behind it from scrolling (touch scroll leaks through on phones).
    const root = document.documentElement;
    const previousOverflow = root.style.overflow;
    root.style.overflow = "hidden";
    return () => {
      root.style.overflow = previousOverflow;
      element?.close();
    };
  }, [dialog]);
}
