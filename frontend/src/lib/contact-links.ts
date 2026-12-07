/**
 * Which round buttons the floating contact row shows, from site-contact.ts. Pure, so it is unit tested: a channel
 * with an empty link is hidden.
 */

export type ContactKey = "hotline" | "messenger" | "zalo";

export interface ContactConfig {
  hotline: string;
  hoursShort: string;
  contactHref: string;
  messengerHref: string;
  zaloUrl: string;
}

export interface ContactButton {
  key: ContactKey;
  /** Accessible name. */
  label: string;
  /** Tooltip shown on hover. */
  tooltip: string;
  href: string;
  /** Opens in a new tab (another site). */
  external: boolean;
}

/** From this width the Zalo button shows a QR popover; below it the link opens Zalo directly. */
export const ZALO_POPOVER_MEDIA = "(min-width: 768px)";

export const isExternal = (href: string) => /^https?:\/\//.test(href);

/** Left to right in the opened row; channels without a link are left out. */
export function contactButtons(config: ContactConfig): ContactButton[] {
  const buttons: Omit<ContactButton, "external">[] = [
    { key: "hotline", label: `Hotline ${config.hotline} (${config.hoursShort})`,
      tooltip: `Hotline ${config.hotline}`, href: config.contactHref },
    { key: "messenger", label: "Nhắn Messenger SàiHành", tooltip: "Nhắn Messenger", href: config.messengerHref },
    { key: "zalo", label: "Chat Zalo với SàiHành", tooltip: "Chat Zalo", href: config.zaloUrl },
  ];
  return buttons
    .filter(button => button.href.trim() !== "")
    .map(button => ({ ...button, external: isExternal(button.href) }));
}
