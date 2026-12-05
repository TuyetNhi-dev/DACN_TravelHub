"use client";

import { Badge } from "@/components/ui/Badge";
import { Breadcrumb } from "@/components/ui/Breadcrumb";
import { ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { ACCOUNT_STATUS, CUSTOMER_LIST_HREF } from "@/lib/admin/customers";
import { formatDateTime } from "@/lib/format";
import { getAdminCustomer } from "@/services/admin-customers";
import type { AdminCustomerDetail } from "@/types/admin-customer";
import { CustomerBookingsTable } from "./CustomerBookingsTable";
import { CustomerLockPanel } from "./CustomerLockPanel";

export function CustomerProfilePage({ customerId }: { customerId: string }) {
  const { state, retry, replace } = useResource(`admin-customer:${customerId}`,
    signal => getAdminCustomer(customerId, signal));
  return (
    <main id="main-content" className="sh-page adm-page">
      <div className="sh-page-head">
        <Breadcrumb items={[{ label: "Khách hàng", href: CUSTOMER_LIST_HREF }, { label: "Hồ sơ khách hàng" }]} />
        <h1>{state.status === "ready" ? state.data.fullName : "Hồ sơ khách hàng"}</h1>
      </div>
      {state.status === "loading" && <LoadingState label="Đang tải hồ sơ…" />}
      {state.status === "error" && (
        <ErrorState error={state.error} onRetry={retry} backHref={CUSTOMER_LIST_HREF}
          backLabel="Danh sách khách hàng" />
      )}
      {state.status === "ready" && <Profile customer={state.data} onChanged={replace} />}
    </main>
  );
}

interface ProfileProps {
  customer: AdminCustomerDetail;
  onChanged: (customer: AdminCustomerDetail) => void;
}

function Profile({ customer, onChanged }: ProfileProps) {
  const status = ACCOUNT_STATUS[customer.status];
  return (
    <div className="adm-editor-main">
      <section className="adm-panel" aria-labelledby="customer-info-title">
        <h2 id="customer-info-title">Thông tin liên hệ</h2>
        <dl className="admin-dl">
          <dt>Email</dt><dd><a href={`mailto:${customer.email}`}>{customer.email}</a></dd>
          <dt>Số điện thoại</dt>
          <dd>{customer.phone ? <a href={`tel:${customer.phone}`}>{customer.phone}</a> : "Chưa có"}</dd>
          <dt>Đăng ký</dt><dd>{formatDateTime(customer.createdAt)}</dd>
          <dt>Đăng nhập Google</dt><dd>{customer.signsInWithGoogle ? "Có" : "Không"}</dd>
          <dt>Tài khoản</dt><dd><Badge tone={status.tone}>{status.label}</Badge></dd>
        </dl>
      </section>
      <section className="adm-panel" aria-labelledby="customer-orders-title">
        <h2 id="customer-orders-title">Đơn đặt chỗ ({customer.bookings.length})</h2>
        <p className="adm-note">Chỉ hiện đơn do chi nhánh trong phạm vi của bạn bán.</p>
        <CustomerBookingsTable bookings={customer.bookings} />
      </section>
      {customer.canLock && <CustomerLockPanel key={customer.status} customer={customer} onChanged={onChanged} />}
    </div>
  );
}
