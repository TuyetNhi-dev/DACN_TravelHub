"use client";

import Image from "next/image";
import { CancellationTiersTable } from "@/components/bookings/CancellationTiersTable";
import { SITE_CONTACT } from "@/data/site-contact";
import { paymentStatusText } from "@/lib/booking/rules";
import { formatDateTime } from "@/lib/format";
import type { BookingDetail } from "@/types/booking";
import horizontalLogo from "../../../public/branding/saihanh-logo-horizontal.png";

/** "In phiếu xác nhận": the browser's own print dialog (Save as PDF works there too); no PDF library. */
export function PrintButton() {
  return (
    <button type="button" className="btn btn-outline no-print" onClick={() => window.print()}>
      In phiếu xác nhận
    </button>
  );
}

/** Top of the printed page only: logo, title and order code (the site header is hidden in print). */
export function PrintHeader({ booking }: { booking: BookingDetail }) {
  return (
    <div className="print-only print-header">
      <Image src={horizontalLogo} alt="SàiHành" className="print-logo" />
      <div>
        <h1>Phiếu xác nhận đặt chỗ</h1>
        <p>Mã đơn <b>{booking.code}</b></p>
      </div>
    </div>
  );
}

/** Bottom of the printed page only: payment status and the cancellation rules that apply to this order. */
export function PrintFooter({ booking }: { booking: BookingDetail }) {
  return (
    <section className="print-only sh-panel">
      <h2>Thanh toán</h2>
      <p>{paymentStatusText(booking, booking.paidAt ? formatDateTime(booking.paidAt) : null)}</p>
      {booking.serviceType === "tour" && (
        <>
          <h2>Chính sách hủy</h2>
          <p>
            {booking.nonRefundable
              ? "Lịch giá ưu đãi: hủy không được hoàn tiền."
              : "Đơn chưa thanh toán tự hết hạn, không mất phí. Đơn đã thanh toán hủy theo bảng sau:"}
          </p>
          {!booking.nonRefundable && <CancellationTiersTable />}
        </>
      )}
      <p className="sh-hint">In lúc {formatDateTime(new Date().toISOString())} · Hotline {SITE_CONTACT.hotline}</p>
    </section>
  );
}
