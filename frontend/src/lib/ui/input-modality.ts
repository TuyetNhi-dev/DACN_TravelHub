/**
 * How the visitor last moved focus, kept on <html data-input>. Text fields match :focus-visible even on a mouse
 * click (the browser expects typing), so CSS alone cannot tell a click from Tab there; this can. Only Tab counts
 * as keyboard navigation: typing into a field that was clicked must not bring the ring back.
 */
export type InputModality = "keyboard" | "pointer";

export const MODALITY_ATTRIBUTE = "data-input";

export function modalityOf(event: { type: string; key?: string }): InputModality | null {
  if (event.type === "keydown") return event.key === "Tab" ? "keyboard" : null;
  return event.type === "pointerdown" ? "pointer" : null;
}
