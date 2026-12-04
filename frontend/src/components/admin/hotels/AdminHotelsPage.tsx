"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { Badge } from "@/components/ui/Badge";
import { ButtonLink } from "@/components/ui/Button";
import { Pagination } from "@/components/ui/Pagination";
import { EmptyState, ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { HOTEL_NEW_HREF, HOTEL_STATUS, hotelEditHref, hotelPageCount } from "@/lib/admin/hotels";
import { formatCurrency } from "@/lib/format";
import { getAdminHotels, type HotelFilter } from "@/services/admin-hotels";
import type { AdminHotelSummary, HotelStatus } from "@/types/admin-hotel";
import { useAdmin } from "../shell/AdminProvider";
import { HotelAccessDenied } from "./HotelAccessDenied";

const FIRST_PAGE: HotelFilter = { query: "", status: "", page: 1 };
const STATUS_FILTERS = Object.entries(HOTEL_STATUS) as [HotelStatus, { label: string }][];

export function AdminHotelsPage() {
  const { context } = useAdmin();
  return (
    <main id="main-content" className="sh-page adm-page">
      <div className="sh-page-head adm-page-head">
        <div>
          <span className="kicker">QUẢN TRỊ · SẢN PHẨM</span>
          <h1>Khách sạn</h1>
          <p>Giá hợp đồng với đối tác theo khoảng ngày. Đơn khách sạn luôn chờ đối tác xác nhận chỗ.</p>
        </div>
        {context.capabilities.manageNationwide && <ButtonLink href={HOTEL_NEW_HREF}>Thêm khách sạn</ButtonLink>}
      </div>
      {context.capabilities.viewNationwide ? <HotelQueue /> : <HotelAccessDenied action="xem" />}
    </main>
  );
}

function HotelQueue() {
  const [filter, setFilter] = useState<HotelFilter>(FIRST_PAGE);
  const { state, retry } = useResource(`admin-hotels:${JSON.stringify(filter)}`,
    signal => getAdminHotels(filter, signal));

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setFilter({ ...filter, query: String(new FormData(event.currentTarget).get("q") ?? ""), page: 1 });
  }

  return <>
    <form className="sh-toolbar" role="search" aria-label="Lọc khách sạn" onSubmit={search}>
      <label className="sh-field">Tên khách sạn
        <input name="q" type="search" defaultValue={filter.query} maxLength={100} />
      </label>
      <label className="sh-field">Trạng thái<select value={filter.status}
        onChange={event => setFilter({ ...filter, status: event.target.value as HotelStatus | "", page: 1 })}>
        <option value="">Tất cả</option>{STATUS_FILTERS.map(([value, meta]) =>
          <option key={value} value={value}>{meta.label}</option>)}
      </select></label>
      <button className="btn btn-outline" type="submit">Tìm</button>
    </form>
    {state.status === "loading" && <LoadingState label="Đang tải khách sạn…" />}
    {state.status === "error" && <ErrorState error={state.error} onRetry={retry} />}
    {state.status === "ready" && state.data.items.length === 0 && <EmptyState title="Không có khách sạn phù hợp" />}
    {state.status === "ready" && state.data.items.length > 0 && (
      <>
        <HotelTable hotels={state.data.items} />
        <Pagination page={filter.page} pageCount={hotelPageCount(state.data.total)} label="Trang danh sách khách sạn"
          onChange={page => setFilter({ ...filter, page })} />
      </>
    )}
  </>;
}

// Header cells and the phone card labels (td[data-label]) share these names.
const COLUMNS = ["Khách sạn", "Hạng sao", "Loại phòng", "Giá hợp đồng từ", "Trạng thái"] as const;
const [HOTEL, STARS, ROOMS, PRICE, STATUS] = COLUMNS;

function HotelTable({ hotels }: { hotels: AdminHotelSummary[] }) {
  return (
    <div className="sh-table-wrap">
      <table className="sh-table sh-table--cards">
        <caption className="sr-only">Danh sách khách sạn</caption>
        <thead><tr>{COLUMNS.map(column => <th key={column}>{column}</th>)}</tr></thead>
        <tbody>
          {hotels.map(hotel => (
            <tr key={hotel.id}>
              <td data-label={HOTEL}>
                <Link href={hotelEditHref(hotel.id)}>{hotel.name}</Link>
                <small>{hotel.locationName}</small>
              </td>
              <td data-label={STARS}>{hotel.starRating ? `${hotel.starRating} sao` : "Chưa xếp hạng"}</td>
              <td data-label={ROOMS}>{hotel.roomTypeCount}</td>
              <td data-label={PRICE}>
                {hotel.lowestNightlyPrice === null ? "Chưa có giá" : `${formatCurrency(hotel.lowestNightlyPrice)}/đêm`}
              </td>
              <td data-label={STATUS}>
                <Badge tone={HOTEL_STATUS[hotel.status].tone}>{HOTEL_STATUS[hotel.status].label}</Badge>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
