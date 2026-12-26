"use client";

import Link from "next/link";
import { useState } from "react";
import { Pagination } from "@/components/ui/Pagination";
import { EmptyState, ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource, type Resource } from "@/hooks/useResource";
import { DEPARTURES_HREF, departurePageCount } from "@/lib/admin/departures";
import { DEPARTURE_STATUS } from "@/lib/admin/labels";
import { getAdminDepartures, getAdminLookups, type DepartureFilter } from "@/services/admin-catalog";
import type { Paged } from "@/types/admin";
import type { AdminDeparture, DepartureStatus } from "@/types/admin-catalog";
import { useAdmin } from "../shell/AdminProvider";
import { DepartureEditPanel } from "./DepartureEditPanel";
import { DepartureTable } from "./DepartureTable";
import { ForecastRecomputeButton } from "./ForecastRecomputeButton";

const STATUS_FILTERS = Object.entries(DEPARTURE_STATUS) as [DepartureStatus, { label: string }][];

/** `initialTourId` comes from ?tourId= (the "xem các lịch của tour" link on the tour editor). */
export function AdminDeparturesPage({ initialTourId, initialAtRisk = false }: {
  initialTourId: string;
  initialAtRisk?: boolean;
}) {
  return (
    <main id="main-content" className="sh-page adm-page">
      <div className="sh-page-head">
        <h1>Lịch khởi hành</h1>
        <p>Lịch do các chi nhánh trong phạm vi đang chọn điều hành. Thêm lịch mới trong trang sửa tour.</p>
      </div>
      <DepartureQueue initialTourId={initialTourId} initialAtRisk={initialAtRisk} />
    </main>
  );
}

function DepartureQueue({ initialTourId, initialAtRisk }: { initialTourId: string; initialAtRisk: boolean }) {
  const { scope } = useAdmin();
  const [filter, setFilter] = useState<DepartureFilter>(
    { tourId: initialTourId, from: "", to: "", status: "", branchId: "", page: 1, atRisk: initialAtRisk });
  const [editing, setEditing] = useState<AdminDeparture | null>(null);
  const list = useResource(`admin-departures:${scope}:${JSON.stringify(filter)}`,
    signal => getAdminDepartures(filter, scope, signal));
  const lookups = useResource("admin:lookups", getAdminLookups);
  const change = (patch: Partial<DepartureFilter>) => setFilter(current => ({ ...current, ...patch, page: 1 }));
  const saved = (next: AdminDeparture) => {
    if (list.state.status === "ready") {
      const items = list.state.data.items.map(item => (item.id === next.id ? next : item));
      list.replace({ ...list.state.data, items });
    }
  };

  return (
    <>
      <DepartureFilters filter={filter} onChange={change} onRefresh={list.retry}
        branches={lookups.state.status === "ready" ? lookups.state.data.branches : []} />
      <ForecastRecomputeButton onDone={list.retry} />
      {editing && lookups.state.status === "error" && (
        <ErrorState error={lookups.state.error} onRetry={lookups.retry} />
      )}
      {editing && lookups.state.status === "ready" && (
        <DepartureEditPanel key={editing.id} departure={editing} lookups={lookups.state.data}
          onSaved={next => { saved(next); setEditing(next); }} onClose={() => setEditing(null)} />
      )}
      <DepartureResults state={list.state} retry={list.retry} page={filter.page} onEdit={setEditing}
        onChanged={saved} onPageChange={page => setFilter(current => ({ ...current, page }))} />
    </>
  );
}

interface DepartureResultsProps {
  state: Resource<Paged<AdminDeparture>>;
  retry: () => void;
  page: number;
  onEdit: (departure: AdminDeparture) => void;
  onChanged: (departure: AdminDeparture) => void;
  onPageChange: (page: number) => void;
}

function DepartureResults({ state, retry, page, onEdit, onChanged, onPageChange }: DepartureResultsProps) {
  if (state.status === "loading") return <LoadingState label="Đang tải lịch khởi hành…" />;
  if (state.status === "error") return <ErrorState error={state.error} onRetry={retry} />;
  if (state.data.items.length === 0) return <EmptyState title="Không có lịch khởi hành phù hợp bộ lọc" />;
  return (
    <>
      <DepartureTable departures={state.data.items} onEdit={onEdit} onChanged={onChanged} />
      <Pagination page={page} pageCount={departurePageCount(state.data.total)} label="Trang lịch khởi hành"
        onChange={onPageChange} />
    </>
  );
}

interface FiltersProps {
  filter: DepartureFilter;
  onChange: (patch: Partial<DepartureFilter>) => void;
  onRefresh: () => void;
  branches: { id: string; name: string }[];
}

function DepartureFilters({ filter, onChange, onRefresh, branches }: FiltersProps) {
  return (
    <div className="sh-toolbar" role="search" aria-label="Lọc lịch khởi hành">
      <label className="sh-field">
        Từ ngày
        <input type="date" value={filter.from} onChange={event => onChange({ from: event.target.value })} />
      </label>
      <label className="sh-field">Chi nhánh<select value={filter.branchId}
        onChange={event => onChange({ branchId: event.target.value })}>
        <option value="">Tất cả trong phạm vi</option>{branches.map(branch =>
          <option key={branch.id} value={branch.id}>{branch.name}</option>)}
      </select></label>
      <label className="sh-field">
        Đến ngày
        <input type="date" value={filter.to} onChange={event => onChange({ to: event.target.value })} />
      </label>
      <label className="sh-field">
        Trạng thái
        <select value={filter.status} onChange={event => onChange({ status: event.target.value })}>
          <option value="">Tất cả</option>
          {STATUS_FILTERS.map(([value, meta]) => <option key={value} value={value}>{meta.label}</option>)}
        </select>
      </label>
      <label className="sh-check">
        <input type="checkbox" checked={filter.atRisk === true}
          onChange={event => onChange({ atRisk: event.target.checked })} />
        Nguy cơ thiếu khách (theo dự báo)
      </label>
      <button type="button" className="btn btn-outline" onClick={onRefresh}>Làm mới</button>
      {filter.tourId && (
        <p className="adm-note">Đang xem lịch của một tour. <Link href={DEPARTURES_HREF}>Xem tất cả</Link></p>
      )}
    </div>
  );
}
