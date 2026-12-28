import { PROTECTING_LABEL } from "@/lib/admin/fare-plan";
import { formatCurrency } from "@/lib/format";
import type { FareClassSummary } from "@/types/admin";

/** Only while seats are sold by class: departures keeping seats for dearer fares, and this month's revenue per
 * class. */
export function FareClassCard({ summary }: { summary: FareClassSummary | null }) {
  if (!summary) return null;
  return (
    <section className="adm-panel" aria-labelledby="fare-class-title">
      <h2 id="fare-class-title">Hạng giá</h2>
      <p>
        <strong className="adm-at-risk-count">{summary.protectingDepartures}</strong> lịch{" "}
        {PROTECTING_LABEL.toLowerCase()} (có hạng rẻ đóng vì chạm giới hạn).
      </p>
      <h3>Doanh thu tour tháng này theo hạng</h3>
      <ul className="adm-upcoming-list">
        {summary.revenueByClass.map(row => (
          <li key={row.code}><span>{row.name}</span><strong>{formatCurrency(row.revenue)}</strong></li>
        ))}
      </ul>
    </section>
  );
}
