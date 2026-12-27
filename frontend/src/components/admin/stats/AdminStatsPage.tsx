"use client";

import { useState } from "react";
import { useAdmin } from "@/components/admin/shell/AdminProvider";
import { ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { ApiError } from "@/lib/api-client";
import {
  changeText, defaultStatsFilter, PERIOD_PRESETS, percentText, presetRange, rangeDays, rangeError, SERVICE_OPTIONS,
} from "@/lib/admin/stats";
import { formatCurrency, formatDate, vietnamToday } from "@/lib/format";
import { getAdminStats } from "@/services/admin-stats";
import type { AdminStats, StatFigure, StatsFilter } from "@/types/admin-stats";
import {
  LowFillDepartures, OrdersByStatus, Outstanding, PaymentShares, RefundQueue, TopTours,
} from "./StatsBreakdowns";
import { UnderMinimumPanel } from "@/components/admin/departures/UnderMinimumPanel";
import { StatsRevenueChart } from "./StatsRevenueChart";

const FORBIDDEN = 403;
const REVENUE_HINT = "Tiền đã thu trong kỳ trừ tiền đã hoàn trong kỳ (theo ngày tạo khoản hoàn). Có thể âm khi kỳ "
  + "này hoàn nhiều hơn thu, ví dụ hoàn cho đơn đã thu từ kỳ trước.";

export function AdminStatsPage() {
  const { context, scope } = useAdmin();
  const allowed = context.capabilities.manageCatalog;
  const [filter, setFilter] = useState(() => defaultStatsFilter(vietnamToday()));
  const invalid = rangeError(filter);
  const stats = useResource(allowed && !invalid ? `admin:stats:${scope}:${JSON.stringify(filter)}` : null,
    signal => getAdminStats(filter, scope, signal));

  if (!allowed) {
    return <ErrorState error={new ApiError("Chỉ quản lý chi nhánh và quản trị viên xem được thống kê.", FORBIDDEN)} />;
  }
  const scopeLabel = context.scopeOptions.find(option => option.value === scope)?.label ?? "phạm vi của bạn";
  return <main id="main-content" className="sh-page adm-page adm-stats-page">
    <header className="sh-page-head">
      <h1>Thống kê kinh doanh</h1>
      <p>Số liệu theo phạm vi {scopeLabel}, tính theo chi nhánh bán đơn. Cập nhật mỗi phút.</p>
    </header>
    <StatsFilters filter={filter} onChange={patch => setFilter(current => ({ ...current, ...patch }))} />
    {invalid && <p className="sh-hint" role="alert">{invalid}</p>}
    {stats.state.status === "loading" && !invalid && <LoadingState label="Đang tính số liệu…" />}
    {stats.state.status === "error" && <ErrorState error={stats.state.error} onRetry={stats.retry} />}
    {stats.state.status === "ready" && !invalid && <StatsBody stats={stats.state.data} />}
  </main>;
}

function StatsFilters({ filter, onChange }: { filter: StatsFilter; onChange: (patch: Partial<StatsFilter>) => void }) {
  const today = vietnamToday();
  const days = rangeDays(filter);
  return <div className="sh-toolbar adm-stats-filters" role="group" aria-label="Kỳ thống kê">
    <div className="adm-stats-presets">{PERIOD_PRESETS.map(preset => {
      const pressed = filter.to === today && days === preset;
      return <button key={preset} type="button" className={pressed ? "btn btn-primary" : "btn btn-ghost"}
        aria-pressed={pressed} onClick={() => onChange(presetRange(preset, today))}>{preset} ngày</button>;
    })}</div>
    <label className="sh-field">Từ ngày<input type="date" value={filter.from} max={filter.to || undefined}
      onChange={event => onChange({ from: event.target.value })} /></label>
    <label className="sh-field">Đến ngày<input type="date" value={filter.to} min={filter.from || undefined}
      onChange={event => onChange({ to: event.target.value })} /></label>
    <label className="sh-field">Dịch vụ<select value={filter.serviceType}
      onChange={event => onChange({ serviceType: event.target.value as StatsFilter["serviceType"] })}>
      {SERVICE_OPTIONS.map(option => <option key={option.value} value={option.value}>{option.label}</option>)}
    </select></label>
  </div>;
}

function StatsBody({ stats }: { stats: AdminStats }) {
  return <>
    <p className="adm-note">
      Kỳ {formatDate(stats.from)} – {formatDate(stats.to)}, so với {formatDate(stats.previousFrom)} –{" "}
      {formatDate(stats.previousTo)}.
    </p>
    <StatsCards stats={stats} />
    <section className="adm-panel" aria-labelledby="stats-revenue-title">
      <div className="adm-panel-head"><div><h2 id="stats-revenue-title">Doanh thu thuần</h2>
        <p className="adm-note">Theo {stats.groupBy === "day" ? "ngày" : "tháng"}, giờ Việt Nam.</p></div></div>
      <StatsRevenueChart points={stats.revenue} groupBy={stats.groupBy} />
    </section>
    <div className="adm-stats-columns">
      <OrdersByStatus rows={stats.ordersByStatus} />
      <PaymentShares rows={stats.paymentsByProvider} />
    </div>
    <UnderMinimumPanel rows={stats.underMinimum} />
    <TopTours rows={stats.topTours} />
    <div className="adm-stats-columns">
      <LowFillDepartures rows={stats.lowFillDepartures} />
      <RefundQueue queue={stats.refundQueue} />
    </div>
    <Outstanding outstanding={stats.outstanding} />
  </>;
}

function StatsCards({ stats }: { stats: AdminStats }) {
  const { cards } = stats;
  const count = (figure: StatFigure) => (figure.value ?? 0).toLocaleString("vi-VN");
  return <section className="adm-metrics adm-stats-cards" aria-label="Chỉ số chính">
    <StatCard label="Doanh thu thuần" value={formatCurrency(cards.revenue.value ?? 0)} figure={cards.revenue}
      hint={REVENUE_HINT} />
    <StatCard label="Đơn mới" value={count(cards.orders)} figure={cards.orders} />
    <StatCard label="Đơn đã xác nhận" value={count(cards.confirmed)} figure={cards.confirmed} />
    <StatCard label="Tỉ lệ hủy" value={percentText(cards.cancelRate.value)} figure={cards.cancelRate}
      higherIsBetter={false} />
    <StatCard label="Giá trị TB đơn đã thanh toán"
      value={cards.averageOrder.value === null ? "—" : formatCurrency(cards.averageOrder.value)}
      figure={cards.averageOrder} />
  </section>;
}

function StatCard({ label, value, figure, hint, higherIsBetter = true }: {
  label: string; value: string; figure: StatFigure; hint?: string; higherIsBetter?: boolean;
}) {
  const change = changeText(figure, higherIsBetter);
  return <article className="adm-metric">
    <div><span>{label}</span><strong>{value}</strong>
      <small data-tone={change.tone}>{change.text}</small>
      {hint && <small className="adm-stats-hint">{hint}</small>}</div>
  </article>;
}
