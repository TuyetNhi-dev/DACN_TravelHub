import Link from "next/link";
import type { KeyboardEvent } from "react";
import { Icon } from "@/components/ui/Icon";
import { SITE_CONTACT } from "@/data/site-contact";
import { ASSISTANT_TITLE } from "@/lib/assistant";

export const CONTACT_MENU_ID = "contact-menu";

interface ContactLink {
  key: string;
  label: string;
  detail: string;
  href: string;
  /** A letter badge for channels without an icon in the set (no third-party logos). */
  badge?: string;
}

const LINKS: ContactLink[] = [
  { key: "zalo", label: "Zalo", detail: "Nhắn tin với nhân viên", href: SITE_CONTACT.zaloHref, badge: "Z" },
  { key: "messenger", label: "Messenger", detail: "Nhắn qua Facebook", href: SITE_CONTACT.messengerHref, badge: "M" },
  { key: "hotline", label: `Hotline ${SITE_CONTACT.hotline}`, detail: SITE_CONTACT.hoursShort,
    href: SITE_CONTACT.contactHref },
];

const isExternal = (href: string) => /^https?:\/\//.test(href);

interface ContactMenuProps {
  open: boolean;
  onAssistant: () => void;
  onKeyDown: (event: KeyboardEvent<HTMLElement>) => void;
  onNavigate: () => void;
}

/** The channels behind the floating "Liên hệ" button: Hành first, then Zalo, Messenger and the hotline. */
export function ContactMenu({ open, onAssistant, onKeyDown, onNavigate }: ContactMenuProps) {
  return (
    <div id={CONTACT_MENU_ID} className="contact-menu" hidden={!open} onKeyDown={onKeyDown}>
      <ul>
        <li>
          <button type="button" className="contact-item is-assistant" data-menu-item onClick={onAssistant}>
            <span className="contact-badge"><Icon name="chat" size={18} /></span>
            <span><strong>{ASSISTANT_TITLE}</strong><small>Trả lời ngay về tour, chính sách</small></span>
          </button>
        </li>
        {LINKS.map(link => (
          <li key={link.key}>
            <Link href={link.href} className="contact-item" data-menu-item onClick={onNavigate}
              {...(isExternal(link.href) ? { target: "_blank", rel: "noopener noreferrer" } : {})}>
              <span className={`contact-badge is-${link.key}`} aria-hidden="true">
                {link.badge ?? <Icon name="headphones" size={18} />}
              </span>
              <span><strong>{link.label}</strong><small>{link.detail}</small></span>
            </Link>
          </li>
        ))}
      </ul>
      <p className="contact-note">Kênh liên hệ mô phỏng của đồ án.</p>
    </div>
  );
}
