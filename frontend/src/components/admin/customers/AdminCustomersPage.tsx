"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { Badge } from "@/components/ui/Badge";
import { Pagination } from "@/components/ui/Pagination";
import { EmptyState, ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { ACCOUNT_STATUS, customerHref, customerPageCount } from "@/lib/admin/customers";
import { formatDateTime } from "@/lib/format";
import { getAdminCustomers, type CustomerFilter } from "@/services/admin-customers";
import type { AccountStatus, AdminCustomerSummary } from "@/types/admin-customer";
import { useAdmin } from "../shell/AdminProvider";

const FIRST_PAGE: CustomerFilter = { q: "", status: "", page: 1 };
const STATUS_FILTERS = Object.entries(ACCOUNT_STATUS) as [AccountStatus, { label: string }][];

export function AdminCustomersPage() {
  return (
    <main id="main-content" className="sh-page adm-page">
      <div className="sh-page-head">
        <span className="kicker">QUẢN TRỊ · KHÁCH HÀNG</span>
        <h1>Khách hàng</h1>
        <p>Khách có đơn do chi nhánh trong phạm vi đang chọn bán; phạm vi toàn quốc thấy mọi khách.</p>
      </div>
      <CustomerQueue />
    </main>
  );
}

function CustomerQueue() {
  const { scope } = useAdmin();
  const [filter, setFilter] = useState<CustomerFilter>(FIRST_PAGE);
  const { state, retry } = useResource(`admin-customers:${scope}:${JSON.stringify(filter)}`,
    signal => getAdminCustomers(filter, scope, signal));

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setFilter({ ...filter, q: String(new FormData(event.currentTarget).get("q") ?? ""), page: 1 });
  }

  return <>
    <form className="sh-toolbar" role="search" aria-label="Tìm khách hàng" onSubmit={search}>
      <label className="sh-field">Tên, email hoặc số điện thoại
        <input name="q" type="search" defaultValue={filter.q} maxLength={100} />
      </label>
      <label className="sh-field">Tài khoản<select value={filter.status}
        onChange={event => setFilter({ ...filter, status: event.target.value as AccountStatus | "", page: 1 })}>
        <option value="">Tất cả</option>{STATUS_FILTERS.map(([value, meta]) =>
          <option key={value} value={value}>{meta.label}</option>)}
      </select></label>
      <button className="btn btn-outline" type="submit">Tìm</button>
    </form>
    {state.status === "loading" && <LoadingState label="Đang tải khách hàng…" />}
    {state.status === "error" && <ErrorState error={state.error} onRetry={retry} />}
    {state.status === "ready" && state.data.items.length === 0 && <EmptyState title="Không có khách hàng phù hợp" />}
    {state.status === "ready" && state.data.items.length > 0 && (
      <>
        <CustomerTable customers={state.data.items} />
        <Pagination page={filter.page} pageCount={customerPageCount(state.data.total)} label="Trang khách hàng"
          onChange={page => setFilter({ ...filter, page })} />
      </>
    )}
  </>;
}

// Header cells and the phone card labels (td[data-label]) share these names.
const COLUMNS = ["Khách hàng", "Liên hệ", "Số đơn", "Đặt gần nhất", "Tài khoản"] as const;
const [NAME, CONTACT, ORDERS, LAST, STATUS] = COLUMNS;

function CustomerTable({ customers }: { customers: AdminCustomerSummary[] }) {
  return (
    <div className="sh-table-wrap">
      <table className="sh-table sh-table--cards">
        <caption className="sr-only">Danh sách khách hàng</caption>
        <thead><tr>{COLUMNS.map(column => <th key={column}>{column}</th>)}</tr></thead>
        <tbody>
          {customers.map(customer => (
            <tr key={customer.id}>
              <td data-label={NAME}>
                <Link href={customerHref(customer.id)}>{customer.fullName}</Link>
                <small>Đăng ký {formatDateTime(customer.createdAt)}</small>
              </td>
              <td data-label={CONTACT}>{customer.email}<small>{customer.phone ?? "Chưa có số điện thoại"}</small></td>
              <td data-label={ORDERS}>{customer.bookingCount}</td>
              <td data-label={LAST}>{customer.lastBookingAt ? formatDateTime(customer.lastBookingAt) : "—"}</td>
              <td data-label={STATUS}>
                <Badge tone={ACCOUNT_STATUS[customer.status].tone}>{ACCOUNT_STATUS[customer.status].label}</Badge>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
