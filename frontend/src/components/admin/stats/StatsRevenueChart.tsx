"use client";

import { useElementWidth } from "@/hooks/useElementWidth";
import { compactMoney } from "@/lib/admin/dashboard";
import { bucketLabel, valueScale } from "@/lib/admin/stats";
import { formatCurrency } from "@/lib/format";
import type { RevenuePoint } from "@/types/admin-stats";

// Drawn at the measured width (like the dashboard chart) so 11px labels stay 11px on a 390px phone.
const DEFAULT_WIDTH = 720;
const MIN_WIDTH = 260;
const HEIGHT = 240;
const LEFT = 58;
const RIGHT = 12;
const TOP = 12;
const BOTTOM = 30;
const LABEL_SPACING = 56;

interface Props {
  points: RevenuePoint[];
  groupBy: "day" | "month";
}

/** Net revenue per day or month as a line; a dashed zero line shows when refunds outweighed money in. */
export function StatsRevenueChart({ points, groupBy }: Props) {
  const { ref, width: measured } = useElementWidth<HTMLDivElement>(DEFAULT_WIDTH);
  const width = Math.max(measured, MIN_WIDTH);
  const scale = valueScale(points.map(point => point.revenue));
  const hasMoney = points.some(point => point.collected !== 0 || point.refunded !== 0);
  return (
    <div className="adm-chart-wrap" ref={ref}>
      {hasMoney ? <LinePlot points={points} groupBy={groupBy} width={width} scale={scale} />
        : <p className="adm-note">Chưa có tiền thu hay hoàn trong kỳ này.</p>}
      <details className="adm-stats-data">
        <summary>Xem bảng số liệu</summary>
        <RevenueTable points={points} groupBy={groupBy} />
      </details>
    </div>
  );
}

function LinePlot({ points, groupBy, width, scale }: Props & { width: number; scale: ReturnType<typeof valueScale> }) {
  const plotWidth = width - LEFT - RIGHT;
  const plotHeight = HEIGHT - TOP - BOTTOM;
  const span = scale.top - scale.bottom || 1;
  const x = (index: number) => LEFT + (points.length === 1 ? plotWidth / 2 : (index / (points.length - 1)) * plotWidth);
  const y = (value: number) => TOP + ((scale.top - value) / span) * plotHeight;
  const every = Math.max(1, Math.ceil(points.length / Math.max(plotWidth / LABEL_SPACING, 1)));
  const line = points.map((point, index) => `${x(index)},${y(point.revenue)}`).join(" ");
  return (
    <svg className="adm-chart" viewBox={`0 0 ${width} ${HEIGHT}`} role="img"
      aria-label="Doanh thu thuần theo thời gian; số liệu chi tiết trong bảng bên dưới">
      {scale.ticks.map(tick => <g key={tick}>
        <line x1={LEFT} x2={width - RIGHT} y1={y(tick)} y2={y(tick)}
          className={tick === 0 ? "adm-chart-zero" : "adm-chart-grid"} />
        <text x={LEFT - 8} y={y(tick) + 4} textAnchor="end" className="adm-chart-axis">
          {tick < 0 ? `−${compactMoney(-tick)}` : compactMoney(tick)}
        </text>
      </g>)}
      <polyline points={line} className="adm-stats-line" />
      {points.map((point, index) => <g key={point.bucket}>
        <circle cx={x(index)} cy={y(point.revenue)} r={3}
          className={point.revenue < 0 ? "adm-stats-dot negative" : "adm-stats-dot"}>
          <title>{`${bucketLabel(point.bucket, groupBy)}: ${formatCurrency(point.revenue)}`}</title>
        </circle>
        {index % every === 0 && <text x={x(index)} y={HEIGHT - 10} textAnchor="middle" className="adm-chart-axis">
          {bucketLabel(point.bucket, groupBy)}
        </text>}
      </g>)}
    </svg>
  );
}

function RevenueTable({ points, groupBy }: Props) {
  const unit = groupBy === "day" ? "Ngày" : "Tháng";
  return (
    <div className="sh-table-wrap"><table className="sh-table">
      <caption className="sr-only">Tiền thu, tiền hoàn và doanh thu thuần theo {unit.toLowerCase()}</caption>
      <thead><tr><th>{unit}</th><th>Đã thu</th><th>Đã hoàn</th><th>Doanh thu</th></tr></thead>
      <tbody>{points.map(point => <tr key={point.bucket}>
        <td>{bucketLabel(point.bucket, groupBy)}</td><td>{formatCurrency(point.collected)}</td>
        <td>{formatCurrency(point.refunded)}</td><td>{formatCurrency(point.revenue)}</td>
      </tr>)}</tbody>
    </table></div>
  );
}
