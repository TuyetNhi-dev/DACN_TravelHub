"use client";

import { useElementWidth } from "@/hooks/useElementWidth";
import { forecastChart } from "@/lib/admin/forecast";
import type { DepartureForecastDetail } from "@/types/admin-forecast";

const DEFAULT_WIDTH = 640;
const MIN_WIDTH = 260;
const HEIGHT = 260;
const LABEL_GAP = 4;

/** Paid guests by days before departure: the real curve so far (solid), the forecast to the day it leaves
 * (dashed) with its 10–90% band, and the minimum and capacity lines. Drawn at the width shown. */
export function ForecastChart({ detail }: { detail: DepartureForecastDetail }) {
  const { ref, width: measured } = useElementWidth<HTMLDivElement>(DEFAULT_WIDTH);
  const width = Math.max(measured, MIN_WIDTH);
  const chart = forecastChart(detail, width, HEIGHT);
  const left = chart.x(chart.maxDays);
  const right = chart.x(0);
  const bottom = chart.y(0);
  return (
    <div className="adm-chart-wrap" ref={ref}>
      <svg className="adm-chart adm-forecast-chart" viewBox={`0 0 ${width} ${HEIGHT}`} role="img"
        aria-label={`Đường cong đặt chỗ lịch ${detail.tourCode}: thực tế và dự báo`}>
        <line x1={left} x2={right} y1={bottom} y2={bottom} className="adm-forecast-axis" />
        <line x1={left} x2={right} y1={chart.capacityY} y2={chart.capacityY} className="adm-forecast-capacity" />
        <text x={left} y={chart.capacityY - LABEL_GAP}>Sức chứa {detail.capacity}</text>
        <line x1={left} x2={right} y1={chart.minY} y2={chart.minY} className="adm-forecast-min" />
        <text x={left} y={chart.minY - LABEL_GAP}>Tối thiểu {detail.minGuests}</text>
        {chart.bandPath && <path d={chart.bandPath} className="adm-forecast-band" />}
        {chart.forecastPath && <path d={chart.forecastPath} className="adm-forecast-line" />}
        {chart.actualPath && <path d={chart.actualPath} className="adm-forecast-actual" />}
        <text x={left} y={HEIGHT - LABEL_GAP}>Còn {chart.maxDays} ngày</text>
        <text x={right} y={HEIGHT - LABEL_GAP} textAnchor="end">Ngày khởi hành</text>
      </svg>
      <ul className="adm-chart-legend" aria-label="Chú thích">
        <li><span className="adm-forecast-key-actual" />Đã thanh toán (thực tế)</li>
        <li><span className="adm-forecast-key-line" />Dự báo</li>
        <li><span className="adm-forecast-key-band" />Khoảng dự báo 10–90%</li>
      </ul>
    </div>
  );
}
