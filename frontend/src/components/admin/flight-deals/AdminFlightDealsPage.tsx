"use client";

import { useState } from "react";
import { Pagination } from "@/components/ui/Pagination";
import { EmptyState, ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { ApiError } from "@/lib/api-client";
import { flightOfferPageCount, withOffer } from "@/lib/admin/flight-deals";
import { getAdminLookups } from "@/services/admin-catalog";
import { getAdminFlightOffers, type FlightOfferFilter } from "@/services/admin-flight-deals";
import { useAdmin } from "../shell/AdminProvider";
import { FlightDealPanel } from "./FlightDealPanel";
import { FlightOfferFilters } from "./FlightOfferFilters";
import { FlightOfferTable } from "./FlightOfferTable";

const FORBIDDEN = 403;
const FIRST_PAGE: FlightOfferFilter = {
  originId: "", destinationId: "", departFrom: "", departTo: "", cabin: "", kind: "deal", page: 1,
};

export function AdminFlightDealsPage() {
  const { context } = useAdmin();
  return (
    <main id="main-content" className="sh-page adm-page">
      <div className="sh-page-head">
        <span className="kicker">QUẢN TRỊ · SẢN PHẨM</span>
        <h1>Vé máy bay deal</h1>
        <p>
          Vé deal là báo giá có quỹ ghế theo hợp đồng: khách thanh toán trong hạn giữ chỗ là xác nhận ngay. Báo giá
          chưa có quỹ ghế luôn chờ đối tác xác nhận. Chỉ hiện chuyến chưa khởi hành.
        </p>
      </div>
      {context.capabilities.viewNationwide ? <FlightDealQueue /> : (
        <ErrorState error={new ApiError("Chỉ nhân viên phạm vi toàn quốc được xem vé máy bay.", FORBIDDEN)} />
      )}
    </main>
  );
}

function FlightDealQueue() {
  const [filter, setFilter] = useState<FlightOfferFilter>(FIRST_PAGE);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const lookups = useResource("admin:lookups", getAdminLookups);
  const { state, retry, replace } = useResource(`admin-flight-offers:${JSON.stringify(filter)}`,
    signal => getAdminFlightOffers(filter, signal));
  const selected = state.status === "ready" ? state.data.items.find(o => o.id === selectedId) : undefined;
  const change = (patch: Partial<FlightOfferFilter>) => setFilter(current => ({ ...current, ...patch, page: 1 }));

  return <>
    {lookups.state.status === "ready" &&
      <FlightOfferFilters filter={filter} airports={lookups.state.data.airports} onChange={change} />}
    {state.status === "loading" && <LoadingState label="Đang tải vé máy bay…" />}
    {state.status === "error" && <ErrorState error={state.error} onRetry={retry} />}
    {state.status === "ready" && state.data.items.length === 0 && <EmptyState title="Không có vé phù hợp" />}
    {state.status === "ready" && state.data.items.length > 0 && (
      <>
        {selected && (
          <FlightDealPanel key={selected.id} offer={selected} onClose={() => setSelectedId(null)}
            onSaved={saved => replace(withOffer(state.data, saved))} />
        )}
        <FlightOfferTable offers={state.data.items} selectedId={selectedId} onSelect={setSelectedId} />
        <Pagination page={filter.page} pageCount={flightOfferPageCount(state.data.total)} label="Trang danh sách vé"
          onChange={page => setFilter({ ...filter, page })} />
      </>
    )}
  </>;
}
