"use client";

import { useState, type FormEvent } from "react";
import { Icon } from "@/components/ui/Icon";
import { QuoteNotice } from "@/components/ui/QuoteNotice";
import { EmptyState, ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useHotelSearch } from "@/hooks/useHotelSearch";
import { EMPTY_HOTEL_FILTERS, type HotelFilters, type HotelSort } from "@/lib/hotels/filters";
import { stayParams, validateStay } from "@/lib/hotels/stay";
import type { HotelSummary, Stay } from "@/types/hotel";
import { HotelCard } from "./HotelCard";
import { HotelFiltersPanel } from "./HotelFiltersPanel";
import { StayFields } from "./StayFields";

export function HotelListPage({ initialStay, initialQuery }: { initialStay: Stay; initialQuery: string }) {
  const [stay, setStay] = useState(initialStay);
  const [query, setQuery] = useState(initialQuery);
  const [applied, setApplied] = useState({ stay: initialStay, query: initialQuery });
  const [error, setError] = useState<string | null>(null);

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const issue = validateStay(stay);
    setError(issue);
    if (issue) return;
    setApplied({ stay, query: query.trim() });
    const params = stayParams(stay);
    if (query.trim()) params.set("q", query.trim());
    window.history.replaceState(null, "", "/khach-san?" + params);
  }

  return (
    <main id="main-content" className="sh-hotels">
      <section className="sh-hotel-hero"><div className="container">
        <span className="kicker">SÀIHÀNH · LƯU TRÚ TRONG NƯỚC</span>
        <h1>Một nơi dừng chân,<br /><em>thêm nhiều trải nghiệm.</em></h1>
        <form className="sh-hotel-search sh-hotel-panel" role="search" onSubmit={search}>
          <label className="sh-hotel-destination">
            Bạn muốn nghỉ ở đâu?
            <input type="search" name="q" maxLength={100} value={query} placeholder="Thành phố hoặc tên khách sạn"
              onChange={event => setQuery(event.target.value)} />
          </label>
          <StayFields stay={stay} onChange={setStay} />
          <button className="btn btn-primary" type="submit"><Icon name="search" size={18} />Tìm khách sạn</button>
          {error && <p className="sh-hotel-error" role="alert">{error}</p>}
        </form>
      </div></section>
      <div className="container sh-hotel-body">
        <QuoteNotice service="hotel" />
        <HotelResults stay={applied.stay} query={applied.query} />
      </div>
    </main>
  );
}

/** The filter panel stays mounted while results reload, so a field being typed in keeps its focus. */
function HotelResults({ stay, query }: { stay: Stay; query: string }) {
  const [filters, setFilters] = useState<HotelFilters>(EMPTY_HOTEL_FILTERS);
  const { state, retry, loadMore, loadingMore } = useHotelSearch({ ...filters, query }, stay);

  function change<K extends keyof HotelFilters>(key: K, value: HotelFilters[K]) {
    setFilters(current => ({ ...current, [key]: value }));
  }

  return (
    <div className="sh-hotel-list-layout">
      <HotelFiltersPanel filters={filters} resultCount={state.status === "ready" ? state.data.total : null}
        onChange={change} onReset={() => setFilters(EMPTY_HOTEL_FILTERS)} />
      <section aria-label="Kết quả khách sạn" className="sh-hotel-results">
        <div className="sh-hotel-results-head">
          <div>
            <h2>Chọn nơi bạn muốn đến</h2>
            {state.status === "ready" && (
              <p role="status">{state.data.total} khách sạn có giá cho ngày bạn chọn</p>
            )}
          </div>
          <HotelSortSelect value={filters.sort} onChange={sort => change("sort", sort)} />
        </div>
        {state.status === "loading" && <LoadingState label="Đang tải danh sách khách sạn…" />}
        {state.status === "error" && <ErrorState error={state.error} onRetry={retry} />}
        {state.status === "ready" && (
          <HotelCards hotels={state.data.items} hasMore={state.data.items.length < state.data.total} stay={stay}
            loadingMore={loadingMore} onLoadMore={() => void loadMore(state.data.items)} />
        )}
      </section>
    </div>
  );
}

function HotelSortSelect({ value, onChange }: { value: HotelSort; onChange: (sort: HotelSort) => void }) {
  return (
    <label>
      Sắp xếp
      <select value={value} onChange={event => onChange(event.target.value as HotelSort)}>
        <option value="default">Phù hợp nhất</option>
        <option value="low">Giá tăng dần</option>
        <option value="high">Giá giảm dần</option>
        <option value="stars">Hạng sao cao nhất</option>
      </select>
    </label>
  );
}

interface HotelCardsProps {
  hotels: HotelSummary[];
  hasMore: boolean;
  stay: Stay;
  loadingMore: boolean;
  onLoadMore: () => void;
}

function HotelCards({ hotels, hasMore, stay, loadingMore, onLoadMore }: HotelCardsProps) {
  if (hotels.length === 0) {
    return (
      <EmptyState title="Chưa tìm thấy nơi lưu trú phù hợp">
        <p>Chưa có khách sạn nào có giá hợp đồng cho ngày và số khách này. Thử đổi ngày, địa điểm hoặc bộ lọc.</p>
      </EmptyState>
    );
  }
  return (
    <>
      <div className="sh-hotel-cards">
        {hotels.map(hotel => <HotelCard key={hotel.id} hotel={hotel} stay={stay} />)}
      </div>
      {hasMore && (
        <button className="btn btn-outline sh-hotel-more" onClick={onLoadMore} disabled={loadingMore}>
          {loadingMore ? "Đang tải…" : "Xem thêm khách sạn"}
        </button>
      )}
    </>
  );
}
