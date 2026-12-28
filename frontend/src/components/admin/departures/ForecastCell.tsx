import Link from "next/link";
import { Badge } from "@/components/ui/Badge";
import { PROTECTING_LABEL } from "@/lib/admin/fare-plan";
import { RISK_LABELS, forecastHref, forecastText } from "@/lib/admin/forecast";
import type { AdminDeparture } from "@/types/admin-catalog";

/** "6 khách (4–8)" with the risk label; the link opens the booking-curve chart. */
export function ForecastCell({ departure }: { departure: AdminDeparture }) {
  const forecast = departure.forecast ?? null;
  const risk = forecast?.risk ? RISK_LABELS[forecast.risk] : null;
  return (
    <>
      {forecastText(forecast)}
      {risk && <small><Badge tone={risk.tone}>{risk.label}</Badge></small>}
      {departure.protectingHighFares && <small><Badge tone="brand">{PROTECTING_LABEL}</Badge></small>}
      {forecast && <small><Link href={forecastHref(departure.id)}>Xem biểu đồ</Link></small>}
    </>
  );
}
