/**
 * Contact details shown on the site. ALL of them are simulated for the course project:
 * - The phone uses the old 0123 prefix, which Vietnam retired in 2018 (moved to 083), so it is not a working
 *   subscriber number today. It is never a tel: link, so nobody is called by mistake.
 * - The email uses the reserved ".example" domain (RFC 2606), which can never belong to anyone.
 * - The address names no real street or building.
 * Replace this file (and seeds/009) with real details only if the site is ever run by a real company.
 */
/**
 * DEMO Zalo link: zalo.me/<phone> with the retired 0123 hotline, which no Zalo account can hold (the prefix moved to
 * 083 in 2018), so it opens Zalo without reaching anyone.
 */
export const DEMO_ZALO_URL = "https://zalo.me/0123456789";
const ZALO_CHAT_LINK = /^https:\/\/zalo\.me\/[\w.-]+$/;

/** A zalo.me chat link as given, otherwise the demo link: a typo in .env.local never ships a broken button. */
export function zaloChatUrl(value: string | undefined): string {
  const link = value?.trim() ?? "";
  return ZALO_CHAT_LINK.test(link) ? link : DEMO_ZALO_URL;
}

/**
 * Next.js writes the value in at build time. Tests and the knowledge export load this file without `process`, so
 * they get undefined and use the demo link.
 */
function readZaloEnv(): string | undefined {
  try {
    return process.env.NEXT_PUBLIC_ZALO_URL;
  } catch {
    return undefined;
  }
}

export const SITE_CONTACT = {
  brand: "SàiHành",
  tagline: "Đi để cảm nhiều hơn",
  address: "Số 01 Đường Mô Phỏng, Phường Ví Dụ, TP. Hồ Chí Minh",
  email: "hotro@saihanh.example",
  hotline: "0123 456 789",
  hours: "08:00 – 22:00 hằng ngày",
  /** Footer hotline line, kept short so it stays on one line. */
  hoursShort: "08:00–22:00",
  /** Course-project notice: footer, printed confirmation, e-ticket. No licence or tax number exists. */
  projectNotice: "Đồ án chuyên ngành – sinh viên HUTECH. Dữ liệu tour, khách sạn, giá và thông tin liên hệ chỉ mang "
    + "tính minh họa.",
  simulatedNote: "Thông tin liên hệ mô phỏng của đồ án sinh viên, không phải số điện thoại, email hay địa chỉ thật.",
  githubUrl: "https://github.com/TuyetNhi-dev/DACN_TravelHub",
  /** Where the hotline button leads: the help page section that explains the simulated contact. */
  contactHref: "/tro-giup#lien-he",
  /** Opening hours shown next to the chat channels (Zalo popover). */
  supportHours: "8:00 – 22:00",
  /**
   * Zalo chat of the floating contact buttons: NEXT_PUBLIC_ZALO_URL from frontend/.env.local (kept out of git, so a
   * personal number never lands in the repo), else the demo link. Thay bằng Zalo OA khi triển khai.
   */
  zaloUrl: zaloChatUrl(readZaloEnv()),
  /**
   * Messenger has no safe demo address (a made-up m.me page could belong to someone), so it leads to the simulated
   * contact section. With a real page: https://m.me/<page>; it then opens in a new tab. "" hides the button.
   */
  messengerHref: "/tro-giup#lien-he",
} as const;
