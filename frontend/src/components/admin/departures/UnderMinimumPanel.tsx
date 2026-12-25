import Link from "next/link";
import { EmptyState } from "@/components/ui/StateMessage";
import { UNDER_MINIMUM_ANCHOR } from "@/lib/admin/dashboard";
import { DEPARTURES_HREF, manifestHref } from "@/lib/admin/departures";
import { formatDate } from "@/lib/format";
import type { UnderMinimumDeparture } from "@/types/admin";

const STATUS_LABELS: Record<string, string> = { open: "Đang mở bán", closed: "Chốt danh sách / Ngừng bán" };

/**
 * "Lịch sắp đi chưa đủ khách": departures of the next 7 days whose confirmed guests are under the minimum. Nothing
 * is cancelled automatically; each row leads to the group list and to the tour's departures, where "Đảm bảo khởi hành"
 * and "Hủy chuyến" already live (with their own permission checks).
 */
export function UnderMinimumPanel({ rows }: { rows: UnderMinimumDeparture[] }) {
  return <section className="adm-panel" id={UNDER_MINIMUM_ANCHOR} aria-labelledby="under-minimum-title">
    <div className="adm-panel-head"><div><h2 id="under-minimum-title">Lịch sắp đi chưa đủ khách</h2>
      <p className="adm-note">7 ngày tới, chỉ đếm khách của đơn đã xác nhận. Hệ thống không tự hủy lịch.</p></div></div>
    {rows.length === 0 ? <EmptyState title="Mọi lịch 7 ngày tới đã đủ khách tối thiểu." icon="check" /> :
      <div className="sh-table-wrap"><table className="sh-table sh-table--cards">
        <caption className="sr-only">Lịch khởi hành 7 ngày tới chưa đủ khách tối thiểu</caption>
        <thead><tr><th>Ngày đi</th><th>Tour</th><th>Chi nhánh</th><th>Khách đã xác nhận</th><th>Xử lý</th></tr></thead>
        <tbody>{rows.map(row => <tr key={row.departureId}>
          <td data-label="Ngày đi">
            {formatDate(row.departureDate)}<small>{STATUS_LABELS[row.status] ?? row.status}</small>
          </td>
          <td data-label="Tour">{row.tourTitle}<small>{row.tourCode}</small></td>
          <td data-label="Chi nhánh">{row.branchName}</td>
          <td data-label="Khách đã xác nhận"><strong className="adm-warn">{row.confirmedGuests}/{row.minGuests}</strong>
            <small>tối thiểu · {row.capacity} chỗ</small></td>
          <td data-label="Xử lý"><div className="adm-under-minimum-links">
            <Link href={manifestHref(row.departureId)}>Danh sách đoàn</Link>
            <Link href={`${DEPARTURES_HREF}?tourId=${encodeURIComponent(row.tourId)}`}>
              Đảm bảo khởi hành / Hủy lịch
            </Link>
          </div></td>
        </tr>)}</tbody>
      </table></div>}
  </section>;
}
