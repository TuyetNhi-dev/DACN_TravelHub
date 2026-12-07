"use client";

import Image from "next/image";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { useRef, useState, type MouseEvent } from "react";
import { Icon } from "@/components/ui/Icon";
import { SITE_CONTACT } from "@/data/site-contact";
import { useDisclosureMenu } from "@/hooks/useDisclosureMenu";
import { contactButtons, ZALO_POPOVER_MEDIA, type ContactButton } from "@/lib/contact-links";
import { ZaloPopover } from "./ZaloPopover";

const CONTACT_LINKS_ID = "contact-links";
const BUTTONS = contactButtons(SITE_CONTACT);

/**
 * Round phone button above "Hỏi Hành": it slides the hotline, Messenger and Zalo out to its left and turns into a
 * close button (disclosure: Escape, a click outside or a page change closes it). The toggle shows at the right end
 * but comes first in the DOM (row-reverse), so Tab reaches the links right after it.
 */
export function ContactLinks() {
  const {
    open, wrapperRef, triggerRef, close, onTriggerClick, onTriggerKeyDown, onPanelKeyDown,
  } = useDisclosureMenu(usePathname());
  const [zaloOpen, setZaloOpen] = useState(false);
  const zaloRef = useRef<HTMLAnchorElement>(null);

  /** Phones follow the link (the Zalo app opens); wider screens show the QR popover instead. */
  function onZaloClick(event: MouseEvent<HTMLAnchorElement>) {
    if (!window.matchMedia(ZALO_POPOVER_MEDIA).matches) return close(false);
    event.preventDefault();
    setZaloOpen(current => !current);
  }

  function closeZalo(returnFocus: boolean) {
    setZaloOpen(false);
    if (returnFocus) zaloRef.current?.focus();
  }

  return (
    <div ref={wrapperRef} className="contact-row">
      <button ref={triggerRef} type="button" className={open ? "contact-toggle is-open" : "contact-toggle"}
        onClick={onTriggerClick} onKeyDown={onTriggerKeyDown} aria-expanded={open}
        aria-controls={CONTACT_LINKS_ID} aria-label={open ? "Đóng kênh liên hệ" : "Liên hệ SàiHành"}>
        <Icon name={open ? "close" : "phone"} size={24} />
      </button>
      <ul id={CONTACT_LINKS_ID} className="contact-links" hidden={!open} onKeyDown={onPanelKeyDown}>
        {BUTTONS.map(button => (
          <li key={button.key}>
            <ContactLinkButton button={button} ref={button.key === "zalo" ? zaloRef : undefined}
              popoverOpen={button.key === "zalo" ? zaloOpen && open : undefined}
              onClick={button.key === "zalo" ? onZaloClick : () => close(false)} />
          </li>
        ))}
      </ul>
      {open && zaloOpen && (
        <ZaloPopover url={SITE_CONTACT.zaloUrl} hours={SITE_CONTACT.supportHours} anchorRef={zaloRef}
          onClose={closeZalo} />
      )}
    </div>
  );
}

interface ContactLinkButtonProps {
  button: ContactButton;
  ref?: React.Ref<HTMLAnchorElement>;
  /** Zalo only: whether its QR popover is showing (aria-expanded). */
  popoverOpen?: boolean;
  onClick: (event: MouseEvent<HTMLAnchorElement>) => void;
}

function ContactLinkButton({ button, ref, popoverOpen, onClick }: ContactLinkButtonProps) {
  return (
    <Link ref={ref} href={button.href} className={`contact-link is-${button.key}`} aria-label={button.label}
      title={button.tooltip} data-menu-item onClick={onClick} aria-expanded={popoverOpen}
      aria-haspopup={popoverOpen === undefined ? undefined : "dialog"}
      {...(button.external ? { target: "_blank", rel: "noopener noreferrer" } : {})}>
      <ContactIcon contactKey={button.key} />
    </Link>
  );
}

/** Zalo uses its own logo (credited in docs/design/image-credits.md); the link carries the accessible name. */
function ContactIcon({ contactKey }: { contactKey: ContactButton["key"] }) {
  if (contactKey === "hotline") return <Icon name="headphones" size={22} />;
  if (contactKey === "messenger") return <Icon name="chat" size={22} />;
  return <Image src="/contact/zalo-logo.png" alt="" width={40} height={40} />;
}
