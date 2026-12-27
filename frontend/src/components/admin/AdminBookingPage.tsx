"use client";

import { BookingDetailView } from "@/components/bookings/BookingDetailView";
import { Breadcrumb } from "@/components/ui/Breadcrumb";
import { ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { canChangeDate } from "@/lib/admin/date-change";
import { canPartialCancel } from "@/lib/admin/partial-cancel";
import { canCancelPaid } from "@/lib/admin/refunds";
import { vietnamToday } from "@/lib/format";
import { getAdminBooking } from "@/services/admin";
import { AdminBookingActions } from "./AdminBookingActions";
import { AdminInvoicePanel } from "./AdminInvoicePanel";
import { BookingRefunds } from "./BookingRefunds";
import { DateChangePanel } from "./DateChangePanel";
import { PaidCancelPanel } from "./PaidCancelPanel";
import { PartialCancelPanel } from "./PartialCancelPanel";
import { ReminderPreviewPanel } from "./ReminderPreviewPanel";
import { AiDraftPanel } from "./assistant/AiDraftPanel";
import { PaymentHistory } from "./PaymentHistory";
import { useAdmin } from "./shell/AdminProvider";

export function AdminBookingPage({ bookingId }: { bookingId: string }) {
  return (
    <main id="main-content" className="sh-page adm-page">
      <div className="sh-page-head">
        <Breadcrumb items={[{ label: "Quản trị đơn", href: "/admin/bookings" }, { label: "Chi tiết đơn" }]} />
        <h1>Xử lý đơn đặt chỗ</h1>
      </div>
      <AdminBookingDetail bookingId={bookingId} />
    </main>
  );
}

function AdminBookingDetail({ bookingId }: { bookingId: string }) {
  const { capabilities } = useAdmin().context;
  const { state, retry, replace } = useResource(`admin-booking:${bookingId}`,
    signal => getAdminBooking(bookingId, signal));
  if (state.status === "loading") return <LoadingState label="Đang tải đơn…" />;
  if (state.status === "error") {
    return <ErrorState error={state.error} onRetry={retry} backHref="/admin/bookings" backLabel="Danh sách đơn" />;
  }
  return (
    <>
      <BookingDetailView booking={state.data}
        actions={<AdminBookingActions booking={state.data} onChanged={replace} />} />
      <AiDraftPanel target="booking" id={state.data.id} />
      <PaymentHistory booking={state.data} />
      {canChangeDate(state.data, vietnamToday(), capabilities) &&
        <DateChangePanel key={state.data.startDate} booking={state.data} onChanged={replace} />}
      {canPartialCancel(state.data, vietnamToday(), capabilities) &&
        <PartialCancelPanel key={state.data.passengers.length} booking={state.data} onChanged={replace} />}
      {canCancelPaid(state.data, vietnamToday(), capabilities) &&
        <PaidCancelPanel key={state.data.itemStatus} booking={state.data} onChanged={replace} />}
      <AdminInvoicePanel booking={state.data} onChanged={replace} />
      <ReminderPreviewPanel booking={state.data} />
      <BookingRefunds key={state.data.itemStatus} bookingId={bookingId} />
    </>
  );
}
