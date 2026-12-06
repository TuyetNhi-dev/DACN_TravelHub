import Link from "next/link";
import { Icon } from "@/components/ui/Icon";
import { SITE_CONTACT } from "@/data/site-contact";

interface ContactLink {
  key: string;
  /** Accessible name and tooltip. */
  label: string;
  href: string;
  /** A letter badge for channels without an icon in the set (no third-party logos). */
  badge?: string;
}

const LINKS: ContactLink[] = [
  { key: "zalo", label: "Nhắn Zalo SàiHành", href: SITE_CONTACT.zaloHref, badge: "Zalo" },
  { key: "messenger", label: "Nhắn Messenger SàiHành", href: SITE_CONTACT.messengerHref, badge: "M" },
  { key: "hotline", label: `Hotline ${SITE_CONTACT.hotline} (${SITE_CONTACT.hoursShort})`,
    href: SITE_CONTACT.contactHref },
];

const isExternal = (href: string) => /^https?:\/\//.test(href);

/** Zalo, Messenger and hotline as small round buttons stacked above "Hỏi Hành", always visible. */
export function ContactLinks() {
  return (
    <ul className="contact-links" aria-label="Kênh liên hệ">
      {LINKS.map(link => (
        <li key={link.key}>
          <Link href={link.href} className={`contact-link is-${link.key}`} aria-label={link.label} title={link.label}
            {...(isExternal(link.href) ? { target: "_blank", rel: "noopener noreferrer" } : {})}>
            {link.badge ?? <Icon name="headphones" size={20} />}
          </Link>
        </li>
      ))}
    </ul>
  );
}
