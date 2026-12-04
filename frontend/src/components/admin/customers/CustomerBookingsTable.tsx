import Link from "next/link";
import { StatusBadge } from "@/components/ui/StatusBadge";
import { SERVICE_LABELS } from "@/lib/booking/rules";
import { formatCurrency, formatDate, formatDateTime } from "@/lib/format";
import type { BookingSummary } from "@/types/booking";

// Header cells and the phone card labels (td[data-label]) share these names.
const COLUMNS = ["Mã đơn", "Dịch vụ", "Ngày sử dụng", "Tổng", "Trạng thái"] as const;
const [CODE, SERVICE, START_DATE, TOTAL, STATUS] = COLUMNS;

/** The admin order table without the customer column: every row belongs to the profile being shown. */
export function CustomerBookingsTable({ bookings }: { bookings: BookingSummary[] }) {
  if (bookings.length === 0) return <p>Chưa có đơn nào trong phạm vi của bạn.</p>;
  return (
    <div className="sh-table-wrap">
      <table className="sh-table sh-table--cards">
        <caption className="sr-only">Đơn của khách hàng</caption>
        <thead><tr>{COLUMNS.map(column => <th key={column}>{column}</th>)}</tr></thead>
        <tbody>
          {bookings.map(booking => (
            <tr key={booking.id}>
              <td data-label={CODE}>
                <Link href={`/admin/bookings/${encodeURIComponent(booking.id)}`}>{booking.code}</Link>
                <small>{formatDateTime(booking.createdAt)}</small>
              </td>
              <td data-label={SERVICE}>{booking.title}<small>{SERVICE_LABELS[booking.serviceType]}</small></td>
              <td data-label={START_DATE}>{formatDate(booking.startDate)}</td>
              <td data-label={TOTAL}>{formatCurrency(booking.total)}</td>
              <td data-label={STATUS}><StatusBadge status={booking.itemStatus} /></td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
