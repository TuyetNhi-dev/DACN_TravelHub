"use client";

import { useEffect, type RefObject } from "react";
import { pointerOffset, smoothToward } from "@/lib/home/hero-motion";
import { readMotionPlan } from "./useHeroSlides";

/** Class while the pointer drives the depth: will-change is on only then, removed once everything settles at 0. */
const TILTING = "is-tilting";

/**
 * Pointer depth for desktops with a mouse: --mx and --my (-1..1) written straight to the banner by one
 * requestAnimationFrame loop with smoothing, so React never re-renders and the loop stops when settled.
 */
export function useHeroParallax(ref: RefObject<HTMLElement | null>) {
  useEffect(() => {
    const root = ref.current;
    if (!root || !readMotionPlan().parallax) return;
    const current = { x: 0, y: 0 };
    const target = { x: 0, y: 0 };
    let frame = 0;

    const step = () => {
      current.x = smoothToward(current.x, target.x);
      current.y = smoothToward(current.y, target.y);
      root.style.setProperty("--mx", current.x.toFixed(3));
      root.style.setProperty("--my", current.y.toFixed(3));
      const settled = current.x === target.x && current.y === target.y;
      frame = settled ? 0 : requestAnimationFrame(step);
      if (settled && target.x === 0 && target.y === 0) root.classList.remove(TILTING);
    };
    const kick = () => { if (!frame) frame = requestAnimationFrame(step); };
    const move = (event: PointerEvent) => {
      if (event.pointerType !== "mouse") return;
      Object.assign(target, pointerOffset(event.clientX, event.clientY, root.getBoundingClientRect()));
      root.classList.add(TILTING);
      kick();
    };
    const leave = () => { target.x = 0; target.y = 0; kick(); };

    root.addEventListener("pointermove", move);
    root.addEventListener("pointerleave", leave);
    return () => {
      root.removeEventListener("pointermove", move);
      root.removeEventListener("pointerleave", leave);
      cancelAnimationFrame(frame);
    };
  }, [ref]);
}
