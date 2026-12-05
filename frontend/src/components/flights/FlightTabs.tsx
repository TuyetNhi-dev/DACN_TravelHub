import Link from "next/link";

const TABS = [
  { key: "search", label: "Tìm chuyến bay", href: "/ve-may-bay" },
  { key: "deals", label: "Săn vé rẻ", href: "/ve-may-bay/san-ve-re" },
  { key: "sandbox", label: "Thử API sandbox", href: "/ve-may-bay/sandbox" },
] as const;

export type FlightTab = (typeof TABS)[number]["key"];

/** Flight search modes and the partner deal list share this navigation. */
export function FlightTabs({ current }: { current: FlightTab }) {
  return (
    <nav className="fd-tabs" aria-label="Vé máy bay">
      {TABS.map(tab => (
        <Link key={tab.key} href={tab.href} aria-current={tab.key === current ? "page" : undefined}
          className={tab.key === current ? "fd-tab is-active" : "fd-tab"}>
          {tab.label}
        </Link>
      ))}
    </nav>
  );
}
