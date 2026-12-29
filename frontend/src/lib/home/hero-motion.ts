/** Pure rules of the home banner motion: no DOM access, so they run in node tests. */

/** Delay between two letters of the destination name as they rise in. */
export const LETTER_STEP_MS = 30;
/** Pointer parallax: share of the remaining distance covered per frame, and when it counts as settled. */
export const PARALLAX_SMOOTHING = 0.12;
export const PARALLAX_EPSILON = 0.002;
/** Below this width (or with a touch screen) there is no pointer depth or 3D tilt. */
export const DESKTOP_MIN_WIDTH = 768;

const COMBINING_MARK = /\p{M}/u;

/**
 * User-perceived characters, so a decomposed Vietnamese letter ("a" + "̆" + "̃") stays one animated span.
 * Intl.Segmenter when the runtime has it; otherwise code points with combining marks glued to the letter before.
 */
export function splitGraphemes(text: string): string[] {
  if (typeof Intl !== "undefined" && "Segmenter" in Intl) {
    const segmenter = new Intl.Segmenter("vi", { granularity: "grapheme" });
    return Array.from(segmenter.segment(text), part => part.segment);
  }
  const parts: string[] = [];
  for (const point of Array.from(text)) {
    if (COMBINING_MARK.test(point) && parts.length > 0) parts[parts.length - 1] += point;
    else parts.push(point);
  }
  return parts;
}

export interface MotionEnvironment {
  reducedMotion: boolean;
  finePointer: boolean;
  width: number;
  viewTransitions: boolean;
}

export interface MotionPlan {
  /** Letters rise, copy enters in order, slides wipe in (not on the first paint: LCP stays immediate). */
  animated: boolean;
  /** Pointer depth and card tilt. */
  parallax: boolean;
  /** document.startViewTransition for the backdrop wipe; otherwise the CSS fallback. */
  viewTransition: boolean;
}

/** prefers-reduced-motion turns every effect off; phones keep the entrance but lose depth and tilt. */
export function motionPlan(env: MotionEnvironment): MotionPlan {
  if (env.reducedMotion) return { animated: false, parallax: false, viewTransition: false };
  return {
    animated: true,
    parallax: env.finePointer && env.width >= DESKTOP_MIN_WIDTH,
    viewTransition: env.viewTransitions,
  };
}

export interface HeroState {
  /** The pause button. */
  stopped: boolean;
  /** Keyboard focus inside the banner: content must not change under the user. */
  focused: boolean;
  /** At least one slide change happened, so entrance motion may play. */
  changed: boolean;
}

/**
 * Root classes. "is-paused" freezes autoplay (the progress line drives it), the drifting outline text, the floating
 * badge and the decorative route: one state for the pause button and keyboard focus (WCAG 2.2.2).
 */
export function heroClassName(state: HeroState): string {
  return ["hero-immersive", state.stopped || state.focused ? "is-paused" : "", state.changed ? "is-animated" : ""]
    .filter(Boolean).join(" ");
}

/** Pointer position in the box as -1..1 on each axis (0 = centre), clamped. */
export function pointerOffset(clientX: number, clientY: number, box: { left: number; top: number; width: number;
  height: number }): { x: number; y: number } {
  const clamp = (value: number) => Math.max(-1, Math.min(1, value));
  return {
    x: clamp(((clientX - box.left) / box.width) * 2 - 1),
    y: clamp(((clientY - box.top) / box.height) * 2 - 1),
  };
}

/** One smoothing step toward the target; snaps once close enough so the frame loop can stop. */
export function smoothToward(current: number, target: number): number {
  const next = current + (target - current) * PARALLAX_SMOOTHING;
  return Math.abs(target - next) < PARALLAX_EPSILON ? target : next;
}
