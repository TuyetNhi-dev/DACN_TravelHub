"use client";

import { useState, type FormEvent } from "react";
import { Badge } from "@/components/ui/Badge";
import { Pagination } from "@/components/ui/Pagination";
import { EmptyState, ErrorState, LoadingState } from "@/components/ui/StateMessage";
import { useResource } from "@/hooks/useResource";
import { ApiError } from "@/lib/api-client";
import {
  describeDiscount, PROMOTION_SERVICES, PROMOTION_STATUS, promotionPageCount, usageText,
} from "@/lib/admin/promotions";
import { formatDate } from "@/lib/format";
import { getAdminPromotions, type PromotionFilter } from "@/services/admin-promotions";
import type { AdminPromotion, PromotionStatus } from "@/types/admin-promotion";
import { useAdmin } from "../shell/AdminProvider";
import { PromotionEditor } from "./PromotionEditor";

const FORBIDDEN = 403;
const FIRST_PAGE: PromotionFilter = { q: "", status: "", page: 1 };
const STATUS_FILTERS = Object.entries(PROMOTION_STATUS) as [PromotionStatus, { label: string }][];
/** "new" opens an empty editor, a promotion id opens that code, null closes it. */
type Editing = "new" | string | null;

export function AdminPromotionsPage() {
  const { context } = useAdmin();
  return (
    <main id="main-content" className="sh-page adm-page">
      <div className="sh-page-head">
        <h1>Mã giảm giá</h1>
        <p>Mã áp dụng toàn hệ thống. Khách nhập mã khi đặt; số tiền giảm do máy chủ tính lại trên từng đơn.</p>
      </div>
      {context.capabilities.viewNationwide ? <PromotionQueue canCreate={context.capabilities.manageNationwide} />
        : <ErrorState error={new ApiError("Chỉ nhân viên phạm vi toàn quốc được xem mã giảm giá.", FORBIDDEN)} />}
    </main>
  );
}

function PromotionQueue({ canCreate }: { canCreate: boolean }) {
  const [filter, setFilter] = useState<PromotionFilter>(FIRST_PAGE);
  const [editing, setEditing] = useState<Editing>(null);
  const { state, retry } = useResource(`admin-promotions:${JSON.stringify(filter)}`,
    signal => getAdminPromotions(filter, signal));
  const current = state.status === "ready" && editing !== "new"
    ? state.data.items.find(item => item.id === editing) : undefined;

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setFilter({ ...filter, q: String(new FormData(event.currentTarget).get("q") ?? ""), page: 1 });
  }

  return <>
    <PromotionFilters filter={filter} canCreate={canCreate} onSearch={search} onNew={() => setEditing("new")}
      onStatus={status => setFilter({ ...filter, status, page: 1 })} />
    {editing !== null && (editing === "new" || current) && (
      <PromotionEditor key={editing} promotion={current} onClose={() => setEditing(null)}
        onSaved={() => { setEditing(null); retry(); }} />
    )}
    {state.status === "loading" && <LoadingState label="Đang tải mã giảm giá…" />}
    {state.status === "error" && <ErrorState error={state.error} onRetry={retry} />}
    {state.status === "ready" && state.data.items.length === 0 && <EmptyState title="Chưa có mã giảm giá" />}
    {state.status === "ready" && state.data.items.length > 0 && (
      <>
        <PromotionTable promotions={state.data.items} onEdit={setEditing} />
        <Pagination page={filter.page} pageCount={promotionPageCount(state.data.total)} label="Trang mã giảm giá"
          onChange={page => setFilter({ ...filter, page })} />
      </>
    )}
  </>;
}

function PromotionFilters({ filter, canCreate, onSearch, onNew, onStatus }: {
  filter: PromotionFilter; canCreate: boolean; onSearch: (event: FormEvent<HTMLFormElement>) => void;
  onNew: () => void; onStatus: (status: PromotionStatus | "") => void;
}) {
  return (
    <form className="sh-toolbar" role="search" aria-label="Lọc mã giảm giá" onSubmit={onSearch}>
      <label className="sh-field">Mã hoặc tên chương trình
        <input name="q" type="search" defaultValue={filter.q} maxLength={100} />
      </label>
      <label className="sh-field">Trạng thái<select value={filter.status}
        onChange={event => onStatus(event.target.value as PromotionStatus | "")}>
        <option value="">Tất cả</option>{STATUS_FILTERS.map(([value, meta]) =>
          <option key={value} value={value}>{meta.label}</option>)}
      </select></label>
      <button className="btn btn-outline" type="submit">Tìm</button>
      {canCreate && <button className="btn btn-primary" type="button" onClick={onNew}>Thêm mã</button>}
    </form>
  );
}

// Header cells and the phone card labels (td[data-label]) share these names.
const COLUMNS = ["Mã", "Mức giảm", "Thời hạn", "Đã dùng", "Trạng thái", "Thao tác"] as const;
const [CODE, DISCOUNT, DATES, USED, STATUS, ACTIONS] = COLUMNS;
const serviceLabel = (value: string) => PROMOTION_SERVICES.find(service => service.value === value)?.label ?? value;

function PromotionTable({ promotions, onEdit }: { promotions: AdminPromotion[]; onEdit: (id: string) => void }) {
  const editable = promotions.some(promotion => promotion.canEdit);
  return (
    <div className="sh-table-wrap">
      <table className="sh-table sh-table--cards">
        <caption className="sr-only">Danh sách mã giảm giá</caption>
        <thead><tr>{(editable ? COLUMNS : COLUMNS.slice(0, -1)).map(c => <th key={c}>{c}</th>)}</tr></thead>
        <tbody>
          {promotions.map(promotion => (
            <tr key={promotion.id}>
              <td data-label={CODE}>{promotion.code}<small>{promotion.title}</small></td>
              <td data-label={DISCOUNT}>
                {describeDiscount(promotion)}
                <small>{promotion.serviceTypes.map(serviceLabel).join(", ")}
                  {promotion.tourCodes.length > 0 && `: ${promotion.tourCodes.join(", ")}`}</small>
              </td>
              <td data-label={DATES}>{formatDate(promotion.startDate)} – {formatDate(promotion.endDate)}</td>
              <td data-label={USED}>{usageText(promotion)}</td>
              <td data-label={STATUS}>
                <Badge tone={PROMOTION_STATUS[promotion.status].tone}>{PROMOTION_STATUS[promotion.status].label}</Badge>
              </td>
              {promotion.canEdit && (
                <td data-label={ACTIONS}>
                  <button type="button" className="btn btn-ghost btn-small" onClick={() => onEdit(promotion.id)}
                    aria-label={`Sửa mã ${promotion.code}`}>Sửa</button>
                </td>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
