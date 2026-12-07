"use client";

import { useEffect, useRef, type KeyboardEvent, type RefObject } from "react";
import { useQrImage } from "@/hooks/useQrImage";

interface ZaloPopoverProps {
  url: string;
  hours: string;
  /** The Zalo button: clicks on it toggle the popover instead of counting as "outside". */
  anchorRef: RefObject<HTMLElement | null>;
  onClose: (returnFocus: boolean) => void;
}

const TITLE_ID = "zalo-popover-title";

/**
 * Desktop Zalo: a QR of the chat link to scan with the phone, and "Mở Zalo" for Zalo PC or the web. Focus moves in
 * when it opens; Escape or a click outside closes it.
 */
export function ZaloPopover({ url, hours, anchorRef, onClose }: ZaloPopoverProps) {
  const panel = useRef<HTMLDivElement>(null);
  const qr = useQrImage(url);
  useCloseOnOutsidePointer(panel, anchorRef, onClose);
  useEffect(() => { panel.current?.focus(); }, []);

  function onKeyDown(event: KeyboardEvent<HTMLDivElement>) {
    if (event.key !== "Escape") return;
    event.preventDefault();
    event.stopPropagation();
    onClose(true);
  }

  return (
    <div ref={panel} className="zalo-popover" role="dialog" aria-labelledby={TITLE_ID} tabIndex={-1}
      onKeyDown={onKeyDown}>
      <h2 id={TITLE_ID}>Chat Zalo với SàiHành</h2>
      <div className="zalo-qr">
        {qr.status === "ready"
          // A data: URL drawn in the browser: next/image has nothing to optimise (as TicketQr).
          // eslint-disable-next-line @next/next/no-img-element
          ? <img src={qr.src} alt="Mã QR mở Zalo chat với SàiHành" width={160} height={160} />
          : <span>{qr.status === "error" ? "Chưa tạo được mã QR." : "Đang tạo mã QR…"}</span>}
      </div>
      <p>Mở Zalo trên điện thoại và quét mã</p>
      <a className="btn btn-primary" href={url} target="_blank" rel="noopener noreferrer"
        aria-label="Mở Zalo (mở tab mới)">Mở Zalo</a>
      <p className="zalo-hours">Giờ tư vấn: {hours}</p>
    </div>
  );
}

function useCloseOnOutsidePointer(panel: RefObject<HTMLElement | null>, anchor: RefObject<HTMLElement | null>,
  onClose: (returnFocus: boolean) => void) {
  const onCloseRef = useRef(onClose);
  useEffect(() => { onCloseRef.current = onClose; });
  useEffect(() => {
    const onPointerDown = (event: PointerEvent) => {
      const target = event.target as Node;
      if (!panel.current?.contains(target) && !anchor.current?.contains(target)) onCloseRef.current(false);
    };
    document.addEventListener("pointerdown", onPointerDown);
    return () => document.removeEventListener("pointerdown", onPointerDown);
  }, [panel, anchor]);
}
