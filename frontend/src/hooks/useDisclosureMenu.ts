"use client";

import {
  useEffect, useRef, useState, type Dispatch, type FocusEvent, type KeyboardEvent, type RefObject, type SetStateAction,
} from "react";
import { CLOSE_DELAY_MS, afterClick, nextItemIndex, triggerKeyAction } from "@/lib/disclosure-menu";

/** Hover-to-open only where there is a real pointer and the desktop header (the hamburger panel covers <= 1219px). */
const HOVER_DESKTOP = "(hover: hover) and (min-width: 1220px)";
const ITEM_SELECTOR = "[data-menu-item]";
const CLOSED = { open: false, pinned: false };

type MenuState = { open: boolean; pinned: boolean };
type Edge = "first" | "last";

const isHoverDesktop = () => window.matchMedia(HOVER_DESKTOP).matches;

/**
 * Disclosure navigation menu: hover opens (closing after a short delay), click pins it open, a click outside,
 * Escape or tabbing away closes it. Arrow keys, Home and End move between the links.
 */
export function useDisclosureMenu(pathname: string) {
  const [state, setState] = useState<MenuState>(CLOSED);
  const wrapperRef = useRef<HTMLDivElement>(null);
  const triggerRef = useRef<HTMLButtonElement>(null);
  const hover = useHoverOpen(state.pinned, setState);

  useCloseOnNavigate(pathname, setState);
  useCloseOnOutsidePointer(state.open, wrapperRef, () => setState(CLOSED));
  const focusAfterOpen = useFocusAfterOpen(state.open, wrapperRef);

  function close(returnFocus: boolean) {
    hover.cancel();
    setState(CLOSED);
    if (returnFocus) triggerRef.current?.focus();
  }

  function onTriggerClick() {
    hover.cancel();
    setState(afterClick);
  }

  function onTriggerKeyDown(event: KeyboardEvent<HTMLButtonElement>) {
    const action = triggerKeyAction(event.key, state.open);
    if (!action) return;
    event.preventDefault();
    if (action === "close") return close(true);
    const edge = action === "open-first" ? "first" : "last";
    if (state.open) return focusEdge(wrapperRef.current, edge);
    focusAfterOpen(edge);
    setState({ open: true, pinned: true });
  }

  const onPanelKeyDown = (event: KeyboardEvent<HTMLElement>) =>
    movePanelFocus(event, wrapperRef.current, () => close(true));

  /** Tabbing out of the menu closes it on desktop; in the mobile panel the group stays as the visitor left it. */
  function onBlur(event: FocusEvent<HTMLDivElement>) {
    const next = event.relatedTarget as Node | null;
    if (next && !wrapperRef.current?.contains(next) && isHoverDesktop()) close(false);
  }

  return {
    open: state.open, wrapperRef, triggerRef, close, onTriggerClick, onTriggerKeyDown, onPanelKeyDown,
    onPointerEnter: hover.onPointerEnter, onPointerLeave: hover.onPointerLeave, onBlur,
  };
}

/** Focus requested together with opening is applied once the panel is visible. */
function useFocusAfterOpen(open: boolean, wrapperRef: RefObject<HTMLElement | null>) {
  const pending = useRef<Edge | null>(null);
  useEffect(() => {
    if (!open || !pending.current) return;
    focusEdge(wrapperRef.current, pending.current);
    pending.current = null;
  }, [open, wrapperRef]);
  return (edge: Edge) => { pending.current = edge; };
}

/** Navigating to another page closes the menu (state adjusted during render, not in an effect). */
function useCloseOnNavigate(pathname: string, setState: Dispatch<SetStateAction<MenuState>>) {
  const [seenPath, setSeenPath] = useState(pathname);
  if (pathname !== seenPath) {
    setSeenPath(pathname);
    setState(CLOSED);
  }
}

/** Escape closes the panel; arrow keys, Home and End move between its links. */
function movePanelFocus(event: KeyboardEvent<HTMLElement>, wrapper: HTMLElement | null, closeMenu: () => void) {
  if (event.key === "Escape") {
    event.preventDefault();
    closeMenu();
    return;
  }
  const items = menuItems(wrapper);
  const index = nextItemIndex(items.indexOf(document.activeElement as HTMLElement), event.key, items.length);
  if (index === null) return;
  event.preventDefault();
  items[index]?.focus();
}

/** Pointer hover on desktop: open at once, close after CLOSE_DELAY_MS unless the menu was pinned by a click. */
function useHoverOpen(pinned: boolean, setState: Dispatch<SetStateAction<MenuState>>) {
  const timer = useRef<number | null>(null);
  useEffect(() => () => clearTimer(timer), []);
  return {
    cancel: () => clearTimer(timer),
    onPointerEnter() {
      if (!isHoverDesktop()) return;
      clearTimer(timer);
      setState(current => (current.open ? current : { open: true, pinned: false }));
    },
    onPointerLeave() {
      if (!isHoverDesktop() || pinned) return;
      clearTimer(timer);
      timer.current = window.setTimeout(() => setState(CLOSED), CLOSE_DELAY_MS);
    },
  };
}

/** A pointer press anywhere outside the menu closes it. */
function useCloseOnOutsidePointer(open: boolean, wrapperRef: RefObject<HTMLElement | null>, onClose: () => void) {
  const onCloseRef = useRef(onClose);
  useEffect(() => { onCloseRef.current = onClose; });
  useEffect(() => {
    if (!open) return;
    const onPointerDown = (event: PointerEvent) => {
      if (!wrapperRef.current?.contains(event.target as Node)) onCloseRef.current();
    };
    document.addEventListener("pointerdown", onPointerDown);
    return () => document.removeEventListener("pointerdown", onPointerDown);
  }, [open, wrapperRef]);
}

function focusEdge(wrapper: HTMLElement | null, edge: Edge) {
  const items = menuItems(wrapper);
  (edge === "first" ? items[0] : items[items.length - 1])?.focus();
}

function menuItems(wrapper: HTMLElement | null): HTMLElement[] {
  return wrapper ? Array.from(wrapper.querySelectorAll<HTMLElement>(ITEM_SELECTOR)) : [];
}

function clearTimer(timer: { current: number | null }) {
  if (timer.current !== null) window.clearTimeout(timer.current);
  timer.current = null;
}
