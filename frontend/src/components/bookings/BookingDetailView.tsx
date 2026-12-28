import type { ReactNode } from "react";
import { Badge } from "@/components/ui/Badge";
import { departureStatusLabel } from "@/lib/booking/departure-status";
import { StatusBadge } from "@/components/ui/StatusBadge";
import { PASSENGER_LABELS, SERVICE_LABELS, itemStatusMeta } from "@/lib/booking/rules";
import { formatCurrency, formatDate, formatDateTime } from "@/lib/format";
import type { BookingContact, BookingCustomer, BookingDetail } from "@/types/booking";
import { ChangeHistory } from "./ChangeHistory";
import { TourProgramSection } from "./TourProgramSection";

interface BookingDetailViewProps {
  booking: BookingDetail;
  actions?: ReactNode;
}

export function BookingDetailView({ booking, actions }: BookingDetailViewProps) {
  return (
    <div className="sh-two-column">
      <div>
        <BookingOverview booking={booking} />
        {booking.customer && <CustomerPanel customer={booking.customer} />}
        {booking.contact && <ContactPanel contact={booking.contact} />}
        <section className="sh-panel">
          <h2>Danh sách khách ({booking.passengers.length})</h2>
          <ol className="sh-passengers">
            {booking.passengers.map((passenger, index) => (
              <li key={`${passenger.fullName}-${index}`}>
                {passenger.fullName} · {PASSENGER_LABELS[passenger.passengerType]}
                {passenger.birthDate && ` · sinh ngày ${formatDate(passenger.birthDate)}`}
                {passenger.note && <small className="sh-passenger-note-text">Ghi chú: {passenger.note}</small>}
              </li>
            ))}
          </ol>
        </section>
        {booking.nonRefundable && <Badge tone="warning">Giá ưu đãi · hủy không hoàn tiền</Badge>}
        {booking.terms && (
          <section className="sh-panel"><h2>Điều kiện</h2><p>{booking.terms}</p></section>
        )}
        <ChangeHistory changes={booking.changes} />
        {booking.program && <TourProgramSection program={booking.program} />}
      </div>
      <PriceBreakdown booking={booking}>{actions}</PriceBreakdown>
    </div>
  );
}

/** Đặt hộ: the person SàiHành calls about this order instead of the account holder. */
function ContactPanel({ contact }: { contact: BookingContact }) {
  return (
    <section className="sh-panel">
      <h2>Người liên hệ (đặt hộ)</h2>
      <dl className="sh-facts">
        <div><dt>Họ tên</dt><dd>{contact.fullName}</dd></div>
        <div><dt>Điện thoại</dt><dd>{contact.phone}</dd></div>
        {contact.email && <div><dt>Email</dt><dd>{contact.email}</dd></div>}
      </dl>
    </section>
  );
}

function BookingOverview({ booking }: { booking: BookingDetail }) {
  const meta = itemStatusMeta(booking.itemStatus);
  const trip = departureStatusLabel(booking.departureStatus, booking.itemStatus);
  const hotel = booking.serviceType === "hotel";
  return (
    <section className="sh-panel">
      <div className="sh-booking-meta">
        <StatusBadge status={booking.itemStatus} />
        {trip && <Badge tone={trip.tone}>{trip.text}</Badge>}
        <span>{SERVICE_LABELS[booking.serviceType]}</span>
        <span>Mã đơn <b>{booking.code}</b></span>
      </div>
      <h2>{booking.title}</h2>
      {booking.subtitle && <p>{booking.subtitle}</p>}
      <p className="sh-hotel-caption">{meta.hint}</p>
      <dl className="sh-facts">
        <div><dt>{hotel ? "Nhận phòng" : "Ngày sử dụng"}</dt><dd>{formatDate(booking.startDate)}</dd></div>
        {booking.endDate && (
          <div><dt>{hotel ? "Trả phòng" : "Ngày kết thúc"}</dt><dd>{formatDate(booking.endDate)}</dd></div>
        )}
        <div><dt>Ngày đặt</dt><dd>{formatDateTime(booking.createdAt)}</dd></div>
        {booking.supplierConfirmationCode && (
          <div><dt>Mã xác nhận</dt><dd>{booking.supplierConfirmationCode}</dd></div>
        )}
        {booking.fareClassName && <div><dt>Hạng giá</dt><dd>{booking.fareClassName}</dd></div>}
      </dl>
    </section>
  );
}

function CustomerPanel({ customer }: { customer: BookingCustomer }) {
  return (
    <section className="sh-panel">
      <h2>Khách hàng</h2>
      <dl className="sh-facts">
        <div><dt>Họ tên</dt><dd>{customer.fullName}</dd></div>
        <div><dt>Email</dt><dd>{customer.email}</dd></div>
        <div><dt>Điện thoại</dt><dd>{customer.phone ?? "Chưa cập nhật"}</dd></div>
      </dl>
    </section>
  );
}

/** The price lines and total, with the page's actions (pay, cancel…) underneath. */
function PriceBreakdown({ booking, children }: { booking: BookingDetail; children?: ReactNode }) {
  return (
    <aside className="sh-panel sh-sticky" aria-label="Chi tiết giá">
      <h2>Chi tiết giá</h2>
      <dl className="sh-summary">
        {booking.priceLines.map(line => (
          <div key={line.label}>
            <dt>{line.label} <small>({line.quantity} × {formatCurrency(line.unitPrice)})</small></dt>
            <dd>{formatCurrency(line.amount)}</dd>
          </div>
        ))}
        {booking.discountTotal > 0 && (
          <div><dt>Giảm giá</dt><dd>-{formatCurrency(booking.discountTotal)}</dd></div>
        )}
        <div className="sh-total"><dt>Tổng cộng</dt><dd>{formatCurrency(booking.total)}</dd></div>
      </dl>
      {children}
    </aside>
  );
}
