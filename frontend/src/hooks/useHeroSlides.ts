"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { motionPlan, type MotionPlan } from "@/lib/home/hero-motion";

/** Root class on <html> while the banner's view transition runs (the page itself must not cross-fade). */
export const HERO_VT_CLASS = "hero-vt";
/** How long will-change stays on the moving layers after a slide change (the longest entrance is ~1.3s). */
const MOVING_MS = 1500;

/** Read at the moment of use, never during render: the server has no media queries. */
export function readMotionPlan(): MotionPlan {
  if (typeof window === "undefined") return { animated: false, parallax: false, viewTransition: false };
  return motionPlan({
    reducedMotion: window.matchMedia("(prefers-reduced-motion: reduce)").matches,
    finePointer: window.matchMedia("(pointer: fine)").matches,
    width: window.innerWidth,
    viewTransitions: typeof document.startViewTransition === "function",
  });
}

/** How the latest change is drawn: by the browser's view transition, by the CSS fallback, or not at all yet. */
export type SlideTransition = "vt" | "css" | null;

export interface SlideState {
  index: number;
  previous: number | null;
  transition: SlideTransition;
}

/** Current slide, the one leaving, and whether layers are moving (will-change on, removed after the motion). */
export function useHeroSlides(total: number) {
  const [state, setState] = useState<SlideState>({ index: 0, previous: null, transition: null });
  const [moving, setMoving] = useState(false);
  const timer = useRef<ReturnType<typeof setTimeout> | null>(null);

  useEffect(() => () => { if (timer.current) clearTimeout(timer.current); }, []);

  const go = useCallback((pick: (current: number) => number) => {
    const plan = readMotionPlan();
    const transition: SlideTransition = plan.viewTransition ? "vt" : "css";
    const apply = () => setState(current => {
      const index = ((pick(current.index) % total) + total) % total;
      return index === current.index ? current : { index, previous: current.index, transition };
    });
    if (plan.viewTransition) {
      const root = document.documentElement;
      root.classList.add(HERO_VT_CLASS);
      // The DOM must be updated inside the callback for the browser to snapshot the new state.
      const run = document.startViewTransition(() => flushSync(apply));
      void run.finished.finally(() => root.classList.remove(HERO_VT_CLASS));
    } else apply();
    if (!plan.animated) return;
    setMoving(true);
    if (timer.current) clearTimeout(timer.current);
    timer.current = setTimeout(() => setMoving(false), MOVING_MS);
  }, [total]);

  return { ...state, changed: state.transition !== null, moving, go };
}
