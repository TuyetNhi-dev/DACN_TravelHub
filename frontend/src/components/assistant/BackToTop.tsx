"use client";

import { useEffect, useState } from "react";
import { Icon } from "@/components/ui/Icon";

/** Shown once the visitor is more than one screen down the page. */
const SHOW_AFTER_SCREENS = 1;

/** "Lên đầu trang" at the top of the floating dock: a long page (tour list, tour detail) back to the top at once. */
export function BackToTop() {
  const [visible, setVisible] = useState(false);
  useEffect(() => {
    const update = () => setVisible(window.scrollY > window.innerHeight * SHOW_AFTER_SCREENS);
    update();
    window.addEventListener("scroll", update, { passive: true });
    return () => window.removeEventListener("scroll", update);
  }, []);
  if (!visible) return null;

  function toTop() {
    const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    window.scrollTo({ top: 0, behavior: reduce ? "auto" : "smooth" });
  }

  return (
    <button type="button" className="back-to-top" onClick={toTop} aria-label="Lên đầu trang" title="Lên đầu trang">
      <Icon name="arrowUp" size={22} />
    </button>
  );
}
