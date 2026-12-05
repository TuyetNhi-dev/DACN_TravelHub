"use client";

import { useEffect, useRef } from "react";

/**
 * A form opened from a "Sửa" or "Thêm" button takes the focus on its first field, so keyboard and screen-reader
 * users land where the button sent them instead of staying on a button the form appeared far away from.
 */
export function useFocusFirstField<T extends HTMLElement>() {
  const ref = useRef<T>(null);
  useEffect(() => {
    ref.current?.querySelector<HTMLElement>("input, select, textarea")?.focus();
  }, []);
  return ref;
}
