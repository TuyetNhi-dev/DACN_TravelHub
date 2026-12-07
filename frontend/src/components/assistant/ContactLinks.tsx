"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { Icon } from "@/components/ui/Icon";
import { SITE_CONTACT } from "@/data/site-contact";
import { useDisclosureMenu } from "@/hooks/useDisclosureMenu";

const CONTACT_LINKS_ID = "contact-links";

interface ContactLink {
  key: string;
  /** Accessible name and tooltip. */
  label: string;
  href: string;
  /** Text badge for channels without an icon in the set (no third-party logos). */
  badge?: string;
}

/** Left to right in the opened row. The toggle shows at the right end but comes first in the DOM (row-reverse), so
 *  Tab reaches the links right after it. */
const LINKS: ContactLink[] = [
  { key: "hotline", label: `Hotline ${SITE_CONTACT.hotline} (${SITE_CONTACT.hoursShort})`,
    href: SITE_CONTACT.contactHref },
  { key: "messenger", label: "Nhắn Messenger SàiHành", href: SITE_CONTACT.messengerHref },
  { key: "zalo", label: "Nhắn Zalo SàiHành", href: SITE_CONTACT.zaloHref, badge: "Zalo" },
];

const isExternal = (href: string) => /^https?:\/\//.test(href);

/**
 * Round phone button above "Hỏi Hành": it slides the hotline, Messenger and Zalo out to its left and turns into a
 * close button (disclosure: Escape, a click outside or a page change closes it).
 */
export function ContactLinks() {
  const {
    open, wrapperRef, triggerRef, close, onTriggerClick, onTriggerKeyDown, onPanelKeyDown,
  } = useDisclosureMenu(usePathname());
  return (
    <div ref={wrapperRef} className="contact-row">
      <button ref={triggerRef} type="button" className={open ? "contact-toggle is-open" : "contact-toggle"}
        onClick={onTriggerClick} onKeyDown={onTriggerKeyDown} aria-expanded={open}
        aria-controls={CONTACT_LINKS_ID} aria-label={open ? "Đóng kênh liên hệ" : "Liên hệ SàiHành"}>
        <Icon name={open ? "close" : "phone"} size={24} />
      </button>
      <ul id={CONTACT_LINKS_ID} className="contact-links" hidden={!open} onKeyDown={onPanelKeyDown}>
        {LINKS.map(link => (
          <li key={link.key}>
            <Link href={link.href} className={`contact-link is-${link.key}`} aria-label={link.label}
              title={link.label} data-menu-item onClick={() => close(false)}
              {...(isExternal(link.href) ? { target: "_blank", rel: "noopener noreferrer" } : {})}>
              {link.badge ?? <Icon name={link.key === "hotline" ? "headphones" : "chat"} size={22} />}
            </Link>
          </li>
        ))}
      </ul>
    </div>
  );
}
