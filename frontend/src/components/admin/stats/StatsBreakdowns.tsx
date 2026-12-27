import Link from "next/link";
import { EmptyState } from "@/components/ui/StateMessage";
import { percentText, providerShares, statusLabel } from "@/lib/admin/stats";
import { chartColor } from "@/lib/admin/dashboard";
import { formatCurrency, formatDate } from "@/lib/format";
import type { AdminStats } from "@/types/admin-stats";

/** Orders created in the period per status, as bars scaled to the largest count. */
export function OrdersByStatus({ rows }: { rows: AdminStats["ordersByStatus"] }) {
  const max = Math.max(1, ...rows.map(row => row.count));
  return <section className="adm-panel" aria-labelledby="stats-status-title">
    <div className="adm-panel-head"><h2 id="stats-status-title">Đơn theo trạng thái</h2></div>
    {rows.length === 0 ? <p className="adm-note">Chưa có đơn nào trong kỳ.</p> :
      <ul className="adm-stats-bars">{rows.map(row => <li key={row.key}>
        <span>{statusLabel(row.key)}</span>
        <span className="adm-stats-bar" aria-hidden="true">
          <span style={{ width: `${(row.count / max) * 100}%` }} />
        </span>
        <strong>{row.count.toLocaleString("vi-VN")}</strong>
      </li>)}</ul>}
  </section>;
}

/** Each payment channel's share of the money collected, as one stacked bar plus a legend with the figures. */
export function PaymentShares({ rows }: { rows: AdminStats["paymentsByProvider"] }) {
  const shares = providerShares(rows);
  return <section className="adm-panel" aria-labelledby="stats-provider-title">
    <div className="adm-panel-head"><h2 id="stats-provider-title">Tiền thu theo kênh thanh toán</h2></div>
    {shares.length === 0 ? <p className="adm-note">Chưa có khoản thanh toán nào trong kỳ.</p> : <>
      <div className="adm-stats-stack" aria-hidden="true">{shares.map((share, index) =>
        <span key={share.key} style={{ width: `${share.percent}%`, backgroundColor: chartColor(index) }} />)}
      </div>
      <ul className="adm-chart-legend adm-stats-legend">{shares.map((share, index) => <li key={share.key}>
        <span style={{ backgroundColor: chartColor(index) }} />
        {share.label}: {formatCurrency(share.amount)} ({percentText(share.percent)})
      </li>)}</ul>
    </>}
  </section>;
}

export function TopTours({ rows }: { rows: AdminStats["topTours"] }) {
  return <section className="adm-panel" aria-labelledby="stats-top-title">
    <div className="adm-panel-head"><h2 id="stats-top-title">Tour doanh thu cao nhất</h2></div>
    {rows.length === 0 ? <EmptyState title="Chưa có tour nào được thanh toán trong kỳ." icon="map" /> :
      <div className="sh-table-wrap"><table className="sh-table sh-table--cards">
        <caption className="sr-only">Tour theo tiền đã thu trong kỳ</caption>
        <thead><tr><th>#</th><th>Tour</th><th>Tiền đã thu</th><th>Số khách</th></tr></thead>
        <tbody>{rows.map((tour, index) => <tr key={tour.tourId}>
          <td data-label="Hạng">{index + 1}</td>
          <td data-label="Tour"><Link href={`/admin/tours/${encodeURIComponent(tour.tourId)}`}>{tour.tourTitle}</Link>
            <small>{tour.tourCode}</small></td>
          <td data-label="Tiền đã thu">{formatCurrency(tour.revenue)}</td>
          <td data-label="Số khách">{tour.guests.toLocaleString("vi-VN")}</td>
        </tr>)}</tbody>
      </table></div>}
  </section>;
}

export function LowFillDepartures({ rows }: { rows: AdminStats["lowFillDepartures"] }) {
  return <section className="adm-panel" aria-labelledby="stats-lowfill-title">
    <div className="adm-panel-head"><div><h2 id="stats-lowfill-title">Lịch 14 ngày tới lấp đầy dưới 30%</h2>
      <p className="adm-note">Không phụ thuộc kỳ đang chọn.</p></div>
      <Link href="/admin/departures">Lịch khởi hành</Link></div>
    {rows.length === 0 ? <EmptyState title="Không có lịch nào lấp đầy dưới 30%." icon="check" /> :
      <div className="sh-table-wrap"><table className="sh-table sh-table--cards">
        <caption className="sr-only">Lịch khởi hành sắp tới còn ít khách</caption>
        <thead><tr><th>Ngày đi</th><th>Tour</th><th>Chi nhánh</th><th>Đã đặt</th></tr></thead>
        <tbody>{rows.map(row => <tr key={row.departureId}>
          <td data-label="Ngày đi">{formatDate(row.departureDate)}</td>
          <td data-label="Tour">{row.tourTitle}<small>{row.tourCode}</small></td>
          <td data-label="Chi nhánh">{row.branchName ?? "—"}</td>
          <td data-label="Đã đặt">{row.reservedSeats}/{row.capacity} chỗ ({percentText(row.fillPercent)})</td>
        </tr>)}</tbody>
      </table></div>}
  </section>;
}

export function RefundQueue({ queue }: { queue: AdminStats["refundQueue"] }) {
  return <section className="adm-panel" aria-labelledby="stats-refund-title">
    <div className="adm-panel-head"><h2 id="stats-refund-title">Hoàn tiền đang chờ</h2>
      <Link href="/admin/refunds">Xử lý</Link></div>
    <p className="adm-stats-queue"><strong>{queue.count.toLocaleString("vi-VN")}</strong> khoản ·{" "}
      <strong>{formatCurrency(queue.amount)}</strong></p>
    <p className="adm-note">Tính tới hiện tại, không phụ thuộc kỳ đang chọn.</p>
  </section>;
}

/** "Còn phải thu": deposit balances still owed. Revenue counts each payment when it is collected, so a deposit is in
 * revenue already and its balance joins it when paid; this figure is not revenue. */
export function Outstanding({ outstanding }: { outstanding: AdminStats["outstanding"] }) {
  return <section className="adm-panel" aria-labelledby="stats-outstanding-title">
    <div className="adm-panel-head"><h2 id="stats-outstanding-title">Còn phải thu (đặt cọc)</h2>
      <Link href="/admin/bookings?balance=due_soon">Sắp đến hạn</Link></div>
    <p className="adm-stats-queue"><strong>{outstanding.orders.toLocaleString("vi-VN")}</strong> đơn ·{" "}
      <strong>{formatCurrency(outstanding.amount)}</strong></p>
    <p className="adm-note">Tính tới hiện tại, không phụ thuộc kỳ đang chọn; không cộng vào doanh thu.</p>
  </section>;
}
